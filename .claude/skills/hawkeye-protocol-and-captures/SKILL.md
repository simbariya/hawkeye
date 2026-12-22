---
name: hawkeye-protocol-and-captures
description: >
  Aion 2 network message reference for Hawkeye: framing, compression, the opcode table, the known
  byte layouts (damage, damage over time, buffs, cooldowns, casts, server time), what is still
  unknown, and how to record a fight and replay it offline to test a decoder. Load before touching
  anything in Hawkeye.Engine/PacketProcessing, when a number on the meter looks wrong, when adding a
  new decoded field, or when the owner asks "can it show X". Does NOT cover the app's windows
  (hawkeye-architecture-contract) or general debugging (hawkeye-debugging-playbook).
---

# Hawkeye Protocol and Captures

As of v0.1.0, 2026-11-20. All of this was reverse-engineered by RATmeter's author; Hawkeye inherited
it. Everything marked "unknown" in the code is genuinely unknown. Verify, never assume.

## 1. Transport

- Game server to client over TCP. The capture locks on the adapter and SOURCE port where the
  heartbeat bytes `0E 00 36` appear. The game is on 13328; locks on 443 and 80 in the owner's logs were
  web traffic holding the 3 bytes by chance (never read a message), so since v0.2.24 a lock must read a
  real keep-alive (the 11-byte `0E 00 36 ...` message, reached in step, not the one it synced on) within 45 s.
  NOTE: the log line "SYNCHRONIZED on pattern 06-00-36" prints the wrong bytes; the code
  (`CaptureDevice.HeartbeatPattern`, `PacketAccumulator`) uses `0E 00 36`.
- Only server-to-client traffic is captured (`tcp src port N`). Hawkeye sends nothing.
- No encryption seen. Bundles are LZ4-compressed (section 2).

## 2. Framing

- Each message: `varint length`, then `u16 opcode` (little-endian), then the body.
- The length is odd: the message spans `length + varintLength - 4` bytes from its first byte
  (`PacketProcessor.ScanFrames`). Do not "fix" the `- 4`; it is what the game does.
- Varints are 7 bits per byte, low first, high bit = more (`PacketReader.ReadVarInt`, max 5 bytes).
- Opcode `FF FF` = compressed bundle: optional flag byte `Fx` (not `FF`), then `FF FF`, then `u32`
  uncompressed size, then LZ4 block. Inside are more messages, possibly more bundles.
- `00` padding bytes between messages are skipped.

## 3. Opcode table (`Routing/PacketOpcodes.cs`)

| Opcode | Name | Hawkeye uses it for |
|---|---|---|
| `0x3804` | Damage | Every hit: meter rows |
| `0x3805` | DotDamage | Damage over time ticks |
| `0x3802` | SkillCast | Your casts: starts a cooldown timer |
| `0x3847` | SkillCdUpdate | Cooldown list from the server: cooldown timers |
| `0x382A`, `0x382B` | BuffEffectA/B | Buffs and debuffs: buff timers |
| `0x3603` | ServerTime | Ping on the status line |
| `0x3633`, `0x3645` | PlayerInfo, OtherPlayersInfo | Names, classes, who is you |
| `0x3620` | GlobalSessIdLinking | Ties ids together |
| `0x3641` | MobSummon | A mob or summon appearing: mob code, max HP, summons' owners. Two new bytes after the mask since Season 2 (2026-12-16), see section 4 |
| `0x3649` | PlayerStats | Your full stat table (login, zone change); see 4, Your stats |
| `0x364A` | (stat changes) | Your stats that changed, live (gear, titles, passives) |
| `0x8D00` | RemainHp | An entity's values: kind 2 = `[count]` x `[id][u64]`, id 0 current HP, id 7 max HP (mobs: always kind 2). Kinds 1 and 3 (4-byte values) are players'. Sent for every mob near you, target or not (2026-12-12) |
| `0x8D04` | EntityDeath | Deaths |
| `0x9702` | PartyInfo | Party members |
| `0x5100` | SkillList | Your skills with their levels (v0.2.34) |
| `0x5683`, `0x5684` | QuestList, QuestUpdate | Quest counters: the checklist's weekly columns (v0.2.65) |
| `0xE256`, `0xE23F` | SupplyBoard, SupplyReward | Abyss Supply Requests: tab ids; a full card handed in (v0.2.65) |

## 4. Known layouts (after length + opcode)

**Damage `0x3804`** (`DamagePacketProcessor.Parse`): `varint target`, `varint mask` (low 4 bits =
switch 4..7, `0x20` = has multi-hit list), `varint ?`, `varint actor`, `u32 skillCode`, `u8 ?`,
`varint damageType` (3 = critical), special block (switch 4: 8 bytes; else `u8 flags` (1 back,
2 parry, 4 perfect, 8 double), `u8 ?`, `u8 direction` (1 back, 2 front), then 8 bytes), `varint ?`,
`varint damage`, (mask `0x20`: `varint count` then that many varint hit amounts), then 2 tail bytes
not read. `damage` already includes the extra hits (proven 2026-12-22 on a 62,688,662 HP boss: hits
+ ticks = 100.3% of the HP lost; adding the extras would make 124.7%). damageType is 2 or 3 only;
a crit (3) is about 2x a normal hit, the double flag (8) about 2x again.
Fixed in v0.2.74: until then switch 4 read "one more varint" after the damage. For a plain switch-4
hit that is just the first tail byte, but in a switch-4 multi-hit (mask `0x24`) it is the extra-hit
count, so the list was read from the wrong byte, ran off the end and the whole hit was lost: the
"Error processing packet for opcode 0x3804" in every log, about 4% of all players' class-skill
damage on the night of 12-21/22. Mask 0 messages (no damage) are refused on purpose. Still open:
a PvP Poach hit with mask `0x36` whose special block does not fit (DebuffsPotionsPopUpTests).

**DoT ticks `0x3805`** (`DotDamagePacketProcessor`): `varint target`, `u8 effect` (bit 2 = damage),
`varint actor`, `varint ?`, `u32 skill*100 + n` (Drill Dart's tick is 1405000022), `varint damage`,
then the skill that put it on. Since v0.2.74 a skill's ticks are counted apart from its hits
(`SkillStats.TickCount`); before, they counted as hits and watered down every rate.

**Cooldowns `0x3847`**: `u8 count`, then per entry `u32 skillId`, `varint msLeft`. `msLeft = 0`
clears the timer (reset).

**Buff `0x382A` (new) / `0x382B` (refreshed)**, checked on every buff message in the recordings 2026-11-26:
`varint entity` (who has it), `u8 ?` (0x382A only), `u8 type` (17 or 19), `varint instance` (0x382C removals name
it), `u32 buffId*10` (divide by 10), `u32 durationMs`, 4 zero bytes, `u64 time` (ms since 1970), `varint caster`.
Until v0.2.38 Hawkeye read the caster 8 bytes early (inside the time: always "161") and the Theostone path one
byte late. With the caster right: your own buffs on you are cast by you; enemies' debuffs on you by them.

**No-damage hits**: a debuff Theostone's proc is a 0x3804 whose mask low bits are 0 (all 96 in the recordings;
damage stones 4 or 6). Read up to the skill code like a damage hit; no damage follows in the same layout.

**Potions**: drinking one is a 0x3802 cast with cooldown field 0 (the varint before it is 10000 for every
potion, not the cooldown). 0x3847 never lists potions. Healing Potion 2020101 / Superior 2020102 (cleanse; shortest
gaps between uses 10.7 to 11.1 s) and Life Potion 2011101 / Superior 2011102 (10 s heal over time; 29.9 to 30.1 s).
Item use also sends 0x5613 (healing) / 0x5616 (life) `[u32 item][u32 key]` and an item count 0x561B: no cooldown.

**Cast `0x3802`**: `varint source`, `u8 mask`, `u32 skillId`, `u8 ?`, optional fields by mask,
target block, `varint ?`, `u8 ?`, optional varint, `varint cooldownMs`, optional autoload fields.
**Charges** (v0.2.74, `SkillCharges`): a skill with charges sends `cooldownMs = 0` with mask bit `0x08`; after
the cooldown come `u8 chargesLeft` (mask `0x04`; missing = 0 left) and `varint msToNextCharge` (mask `0x08`).
Charges return one after another, each the full recharge. Focused Block 19350030 at level 16 (2026-12-22): from full
"1 left, 9050"; 1.1 s later "0 left, 7950". Seen on ~20 skills of every class (Judgment 12241350 from full "4 left",
Healing Light 17100140 "2 left", Marking Shot 14090340 "1 left"). The `varint ?` before the cooldown is 10000 on
Focused Block (base recharge?) and on potions; not used. Until v0.2.74 these casts took the potion branch and were lost.

**Skill ids**: packets carry variant ids (`14010001`, `14010030`...). `SkillRepository.NormalizeSkillCode`
maps them to the base id the picker shows (`14010000` Deadshot). Ranger ids start `14`.

### Counters `0x610B` (Odyle), found 2026-11-21

Sent when you log in or switch character, about 4 s BEFORE `0x3633` names you. A list of entries
`[flags][entry no.][key varint][value varint if flags&0x04][extra varint if flags&0x08]`; the list
does not start at a fixed offset. **Entry 1 = Odyle**: value = current, extra = the "(+N)" refill
pool. Recognised by entry 2 following with the same key. Confirmed on four characters (fixtures in
`Hawkeye.Tests/Fixtures/counters-*.hex`). Caps are NOT sent: 840 current, 2000 pool, fixed.
The pool refill (+15) runs on a GLOBAL timer (same for every character); the next tick on
2026-11-21 was about 16:00 local; the interval is not confirmed yet. The character list (`0x3626`,
~10 KB, all names) arrives at the switch too but holds no Odyle. Opening the Change Character
window sends nothing.

**Character list `0x3626`** (read since v0.2.44 for the weekly checklist, 2026-11-28): your characters on the server
you log into. After the opcode `[00 00][count u8]`, a 12-char account string, then per character the 8-byte key
`[u32 character id][u16 0][u16 server id]` followed by `[u32 0][u64 ms since 1970]`, ~400 bytes of appearance, then
`[name len][UTF-8 name][u32 small][0x01][0x01|0x02][u8 level]`. Two recordings (2026-11-26) held 6 entries, 5 named;
the 6th entry runs to the end of the message with no name (unknown why; skipped). The u32 after the name is not the
class (ranger 14, templar 9, sorcerer 26, cleric 30, chanter 34). Tests use a made-up list in this layout.

**Numbered counters at the start of `0x610B`** (2026-11-28, v0.2.47): right after [len][opcode][count u8], per
counter `[flags][u32 counter no.]` then a u64 if flags&1, a u64 if flags&2, a value varint if flags&4, an extra
varint if flags&8; numbered in order (1, 3, 4, 6, 7, 8, 9, 10 ...). **Counter 4 = Nightmare tickets**: value = the
tickets (refilled to 14), extra = the blue "(+N)" from extra content tickets. Proven with the owner reading the
Nightmare page: sorcerer "2(+3)/14" = 2 / 3, main "5/14" = 5, cleric "14/14" = 14 (2026-11-26 recording). Opening
the Nightmare page sends nothing. **A ticket used** (v0.2.48): counter update `0x610C` in the numbered form,
`[0x00][flags][u32 counter no.][value if 4][extra if 8][trailer]`, e.g. `0E0C610004040000000403` = counter 4 is now 4
(the owner's main after a run, 5 before; recorded on the instance's own connection, not the main one). The same
moment brought counter 12 = 14 (`...040C0000000E02`). Odyle's updates use the other entry form ([flags][entry u8]
[key varint]). A Nightmare run opens its own connections: record and parse every stream key in the file. Counters
10, 12, 14, 15 held 14 on several characters (not the Daily Dungeon: that is 101). Fixtures:
`Hawkeye.Tests/Fixtures/counters-nightmare-*.hex`.
**Counter 101 = Daily Dungeon entries, server wide** (2026-12-10, v0.2.65): value = white entries LEFT of the week's
14, extra = blue rechargeable ones. Owner "I am at 0(+18)/14": the login list read 0 (+18); after one blue run ("should
be now 0(+17)") `0E0C610008650000001103` = counter 101 is 0 (+17), at 16:18:49. The 2026-12-06 lists: the same value on
four characters at 21:05 to 21:09; blue 15 down to 3 over the day. White seen only at 0 so far: the first login after
a weekly reset should read 14 (`NightmareParser.DailyDungeonNo`, `ParseCounter`, `ParseCounterUpdate`). Counters 102
and 103 read 7 on every character and day: unknown. Counter 1 in the numbered form (not Odyle's keyed entry) went
3 (+24) to 2 (+24) right after a Shugo run (16:05:29): unknown.

**Counter update `0x610C`** (proven 2026-11-21, a double cube loot): `[0x00][one entry, same layout
as 0x610B][0x03]`, sent the moment a counter changes. Odyle = entry 1 WITH Odyle's key (51591 on all
the owner's characters; another counter's update also had entry 1 but key 0). Real example:
`100C61000C01879303A8052803` = 680 (+40).

How it was found: a side recorder saved raw TCP from the first byte of each connection (Hawkeye's
own reader only starts at the first heartbeat, so it misses logins), then the owner read out each
character's numbers and the stream was searched for them.

### PvP messages (found 2026-11-21, owner in live PvP calling out numbers)

- **Death 0x8D04:** `[victim varint][u32 ?][killer varint][u16 killer server id][killer name: len + UTF-8][legion: len + UTF-8]...`;
  global server ids seen: 1304 (owner's side), 2303 (enemies); not in `ServerMap` (Korean ids).
  Player announcements (0x3645) do NOT carry `[server][len][name]` like this (checked 11,579 of them).
  killer 0 and no names for non-player kills. Names can be non-ASCII (UTF-8).
- **Item count 0x561B** (44 bytes): the item's own number u32 at 6 (differs per character: AP is 0x1AC7C1 on
  the owner's main, 0x08E6C5 on his Chanter), the item type's key u32 at 14, new count u32 at 18. AP = key
  0x37703323 (since v0.2.25; the number at 6 missed all AP on the Chanter). The
  same message counts arrows going down while a Ranger shoots.
- **Rank points 0xE273** (12 bytes): total u32 at 4. Sent only on change.
- **Rank total in 0x3633** (candidate, one character only): u32 right after the 4 bytes `26 F4 CB 1F`,
  about 170 bytes from the end; resent at every respawn and zone change. Check on an alt before use.
- **Mob or player:** Abyss mobs killed by you carry your name as killer and give AP. Tell them apart by
  whether the victim was announced by 0x3645 (39 players / 35 mobs in the 2026-11-21 session, no overlap).
- **Your combat power 0x3656** (19 bytes): u64 current at 3, u64 highest at 11 (owner: 234,776 in the PvP
  set, 239,918 highest; current follows the gear you wear). Seen at a zone load, 2026-11-21. Read since v0.2.35.
- **Group members' combat power is in the group list 0x9702** (found 2026-11-26): `PartyProcessor`'s layout
  (inherited) reads each member's u64 `_combat_power`; on 114 real lists the owner's own entry equalled his 0x3656
  current value. Only your group: nobody else's CP was found in any message.
- **Name card 0x4106:** `[entity varint][u8 flag][u16 server id][name: len + UTF-8]` then, when flag is 12,
  more bytes and `[u16 server][legion: len + UTF-8]`. 417 cards in a home area, all server 1304.
- **Target's combat power: NOT FOUND yet** (2026-11-21, owner targeted players for ~3 min, 1.3M messages,
  no ground-truth numbers). Questlog shows it on target; it may come from the official character site
  rather than game traffic. Next try: one target's exact CP and gear score from the owner, then search.
- **Per-kill gains are NOT sent** (2026-11-21: 8 kills and 4 deaths, every message within 1 s searched for
  the AP and rank gained as u16/u32/u64/varint/signed: nothing). Only totals (0x561B, 0xE273). The login
  data probably holds the totals: record a login to find them.
- **Login totals (2026-11-22, recorded login, owner's screen as ground truth):**
  - **Inventory 0x5611** (26 KB at login): records `[..][u32 key][u64 count]..`, no item ids. AP's key
    (0x37703323 on the owner's main, same both days) is also in every AP item-count message at offset 14,
    right before the count. Login AP 362,815 found this way.
  - **Your ranking line 0x8D57:** `[len][op][00 00][u8 type][u8 category][row][u32 ?][u64 next update]`.
    type 1 = PvP (0x15 dungeon, 0x03 boss rankings use the same message with other text); category 0 =
    overall (owner 342), 4 = Ranger (owner 78). Sent ~7 s after loading in and again with the table.
  - **Ranking table 0x8D55** (59 KB): `[len][op][00 00][u8 type][u8 category][u16 ?][row x 500][u64 next
    update][u32 ?]`. Row: `[u32 rank][u32 ?][u16 0][u16 server id][name][legion][10 bytes][u8 class]
    [u64 rank points][len + {"kill_count":N,"death_count":N,"assist_count":N}][8 zero][u32 ?][u32 ?]`.
    Servers 1301 to 1323 in the EU Ranger table. Next update = ms since 1970 UTC (13:28 on the day: the
    hourly recalculation). NOT resent at the hourly update (recorded across 13:28 to 13:56, 2026-11-22:
    nothing). Sent at login and when the ranking window is opened (that window also sends type 0x15 / 0x03).
    Confirmed 14:13 the same day: opening the PvP ranking sent the class table plus both own lines
    (overall 343, Ranger 78, 5,007,520 points, deaths 948 after one death), next update 14:28.
    Owner, later that day: it is sent ONCE per hourly update; opening the page again in the same hour
    sends nothing (the client keeps it).
- **Theostone procs = damage hits (0x3804)** with a Theostone skill code (93 in skills.json, 30000171 to
  30012371; damage packets carry the 7-digit form, e.g. 3000018). Owner's PvP recording 2026-11-21: his own
  procced 10 times, enemies' hit him 16 times. The stones also appear in 0x3645 player announcements and
  some in 0x382B buffs (not used).
- **Theostone debuffs and buff removal (2026-11-22, owner's PvP recording):** a Theostone debuff on you is
  0x382A `[len][op][target varint][u8 1][u8 type 19][instance varint][u32 skill id x10][u32 ms][5 bytes]
  [u64 time ms][caster varint]...`. **0x382C** = buffs ending: `[len][op][entity varint][u8 count]` then per
  entry `[u8 reason][instance varint]...` (reason 0 ran out: 3 s debuff gone at 3.03 s; reason 7 cleansed:
  a 20 s one at 9.4 s, a 4 s one at 1.4 s, with 11 more bytes per entry). A death removed 6 at once.
- **Theostone kinds and ticks (2026-11-23):** skill id / 10 = 300 F G SS: F 0 damage / 1 debuff, G grade
  (0 Rare, 1 Epic, 2 Unique), SS slot (debuff 07 Blind, 08 unknown, 09 Seal, 10 Root, 11 Stun, 12 Paralyze,
  13 Move Slow, 14 Combat Slow, 15 Poison, 16 Bleed; damage 17-20 Fire/Water/Earth/Wind single, 21-24 area).
  A debuff stone sends a 0x3804 hit first; the 0x382A debuff only follows if it lands (3 Bleed and 1 Seal hits on
  the owner never did). Poison/Bleed ticks come as 0x3805 every ~2 s with the 7-digit code x100 (skill / 100).
  The owner's potion: 0x382C reason 7 naming the Poison's instance at 9.4 s of 20, ticks stopped.
- **Theostone crits and doubles (2026-11-23):** Theostone damage hits carry the usual damage type (3 = crit) and
  the double-damage flag: 67 of 147 hits in the owner's PvP recording were crits, 13 doubles, 7 both.
- **Mob types and dummy ids (2026-11-23):** a mob's code is only in its appear message 0x3641
  (`[len][op][entity varint][u16 mask][u8][u32 mob code]...`; **since the Season 2 patch of 2026-12-16:
  `[u16 mask][u16 0][u8][u32 mob code]`**, two new bytes, 00 00 in all 230 spawns of the first recording after it;
  everything after them unchanged. Until v0.2.70 the mob code was read 2 bytes early, so no mob was known and no
  boss fight opened); no other message carries it (searched all
  recordings for the dummy codes). Training dummies keep their entity ids: all 7 in login-1122 and target-run had
  the same ids on 2026-11-21 and 2026-11-22. Dummy max HP is small (50,540 and 119,700), so HP cannot spot them.
- **AP is never resent unasked:** searched a 30-minute session; the AP total appears only in 0x561B.
- **Arena (2026-11-23, owner's recorded 1v1, won 3-0, 1500 to 1525; scratchpad arena-1123):** a player is an
  8-byte key `[u32 character id][u16 0][u16 server id]`. **0xE319 roster** as the match loads: per player
  `[u8 team][u32 rating]...[key][u8 name length][name][u32 ?][u8 1][u32 level]...` (team 22 bytes before the key,
  rating 21; found by the key + name shape). **0xE325 kill** `[killer key][victim key]`. **0xE326** round score
  per player (not used). **0xE328 result** `[u8][u32 new rating][u8][u8][your key]...`. **0xE32A standings**
  (every zone change) `[u8 count]` then 14 bytes per mode `[u8 mode][u32 rating][u32 ?][u8 wins][u8 losses]
  [u16 ?][u8 ?]` (mode 1: 1500/0/0 to 1525/1/0; the owner's mode 3: 1532/9/7; the last byte 4 there is unknown).
  **0xE343** (as you enter and leave the arena) `[u8 count]` then per mode `[your key][u8 mode][u32 0][u64 time]`:
  your key (used since v0.2.28 to find you in the roster). 0xE31C / E31B / E31D / E33x / E34x also come with
  arena loading, not decoded.
- **Server ids on global (corrected 2026-11-23, v0.2.32):** in the arena roster, each player has TWO server
  ids: one inside the key and one 13 bytes after the name (`[u32 ?][u8 faction 1/2][u32 level][u32 0][u16
  server]`). The one after the name is the CURRENT server (an opponent: key 2318, after-name 2302, shugo.gg
  profile Zikel with matching class); the key's is likely where the character started. The Korean `ServerMap`
  codes (id - 300) do NOT name global servers (2302 is "SIE" there, Zikel on EU), so v0.2.28 to v0.2.31 named
  servers wrongly. Checked on real profiles (name + class): 1302 Nezekan, 1304 Kaisinel, 1305 Yustiel, 2301
  Israphel, 2302 Zikel, 2303 Triniel, 2304 Lumiel, 2311 Ludra. Unknown: 1303, 1311 (game shows "TAH"), 1313 (not
  on 15 EU servers tried; nathara, hithanya, atiel, munin untried). shugo.gg profile pages also show combat
  power and gear score (e.g. "gear score 3,270, combat power 243,206"). shugo.gg has no working search URL and no full server list in its pages.
- **Defiance** (every class's crowd-control breaker; skill name "Defiance", ids per class such as 14260000 Ranger,
  15240000 Sorcerer, 18200000 Chanter): an enemy's use is a **0x3802 cast whose cooldown field is their real
  cooldown** (51,300 ms in the recording; others in the Abyss 36,900 and 28,700 ms), then 0x3804 self-hits, a
  0x382A 5 s buff on themselves and 0x382C removals (the CC it broke).

### Skill list `0x5100` (found 2026-11-25)

Your own character's skills, sent at login, at every zone change / teleport (just before 0x3633 names you), and
when you switch skill setups (together with a 0x5105). `[varint count]`, then per skill
`[u8 flags][u32 id][u8 level][u8 learned][u8 bonus][u8 ?][u8 bonus][u8 bonus][u8 ?]`
`(flags & 2: varint cooldown ms left)[u32 ?](flags & 4: u8)(flags & 8: varint)`. The level is the one the game shows
and always equals learned + the three bonuses outside the arena; in the arena every skill reads 20. Ids carry the
chosen specialisations (14012450 = Deadshot with 2, 4, 5); entries below 10,000,000 are not class skills. All 59
lists in the owner's recordings parse to the last byte (scratchpad harness `skillreplay`). Not yet seen: whether
changing gear with a skill-level bonus re-sends the list without a teleport.

### Pets and the Black Cloud Merchant (found 2026-12-06)

Owner's recording with screenshots of the shop's Pets tab and the Pets window, and two purchases. Read since v0.2.53
(`Services/Pets/PetParser`).
- **Collection 0x9000** (5,841 bytes, at login and every zone change, identical on every character): after the opcode
  4 bytes (`E5 04 00 00`), `[varint n]` then n x `[u32 pet][u32 pet][u32 level 1..3]` (203 pets, numbers 1002 to 1299),
  `[varint m]` then m x `[u32 pet][u32 souls toward the next level]` (level 3 pets: 0), then ~1.4 KB not decoded.
  Matched the screenshot: "Lv. 2 (35/75)" = 35; the level-2 counts 65, 45 x3, 35 x2 all present.
- **Souls gained 0x900D** `[u8 count] (u32 pet, u32 added)`: +5 per shop purchase. **Souls now 0x900E** same layout;
  **level now 0x9010** `[u16 0][u8 count] (u32 pet, u32 level)`. A buy that finished a pet (73 + 5 at level 2) sent
  900D +5, 9014, 900E 75, 9010 level 3, 9011, 900E 3.
- **Shop tab 0x5691** (361 bytes, only when a tab is opened; tabs 0x65 Special, 0x68 Pets, 0x67 Skins):
  `[u8 tab][u8 count]` then per item `[u32 listing][u32 item][u64 quantity][u8 discount tier 0..3 = 10/20/30/50%]
  [u8 0x5D][u64 list price][u64 price]`, one stray byte (0x55, 0x75 or 0x05) before three of the ten items (not
  understood), then `[u64 refresh time, ms since 1970][u32 0]`. Opening a tab also sends 0x5693 `[u16][u8 tab]`.
- **Purchase 0x5695** `[u16 0][u8 tab][u32 listing]`, plus 0x561B item counts, then 0x900D naming the pet.
- **Item to pet (corrected 2026-12-06, v0.2.54):** item - 534,758,999 = pet only for the older pets (10 checked, up to
  1103). Above that the items are in another order: 534,760,110 = Parasite Swarm 1159, 534,760,143 = Kerubian 1170,
  534,760,207 = Elite Guardite 1206 (all three proven by the owner or a purchase). "Pets" 1024, 1111, 1150, 1151, 1224
  do not exist: those items are other pets. Table in `Services/Pets/PetItems.cs`. No names in the traffic; the 200
  names and numbers come from the public Global pet data (NotMeter-Pet manifest.json), which matches 0x9000's numbers.

### Quest counters `0x5683` / `0x5684` (found 2026-12-10, v0.2.65)

Owner gathering Odyle for the weekly Abyss quest and calling out the count (14, then 20 of 30, rewards at 10/20/30).
- **0x5683, the whole list** (~40 KB, 2,369 counters), at every login, switch and some zone changes, in the same instant
  as the counters 0x610B and just before it (so it is matched to the character the same way, `OdyleTracker`).
- **0x5684, one counter moved**, the moment it moves (one per Odyle gathered).
- Layout of both: `[len][opcode][record count varint]` then 17-byte records `[u32 quest id][u32 count]
  [u64 unix ms of the last change, 0 = never][u8 reward tiers claimed]`; the list has ~130 trailing bytes, not read.
  `Services/Checklist/QuestProgressParser.cs`.
- **Collect Odyle (Abyss, weekly) = 234211300.** Checked: the 2026-12-06 recording counts 1 to 30 one gather at a time on
  the main (claimed 0, 1 after the 10 reward, 2, then 3 in the next list); alts read 0 with time 0; 2026-12-10 updates 14
  to 20 match the owner's screen. The count is the game's own quest count, so Odyle gathered outside the Abyss should
  not move it (owner: "this quest is abyss only"); NOT yet seen: a gather outside the Abyss in a recording.
- **Shugo Event (weekly) = 234211700.** Owner, 2026-12-10: a run took it "from 0/3 to 1/3" (rewards at 3/6/9); the
  0x5684 came at 16:05:24 as the run ended. The 2026-12-06 recordings agree: every change at five past an hour (the
  event runs on the hour), the main 5 to 6, alts 4 and 3, one 9 with 3 claimed. After the weekly reset the list sends
  0 with time 0 (seen 2026-12-10), so the game clears these itself.
- **Ascension Trial (weekly) = 234210800.** Owner, 2026-12-10: "ascension trial is 0/3", then "1 trial completed": 0 to 1
  at 16:15:34 as it ended. In the same instant 234111300 went 8 to 9 (keeps its value across weeks: not the weekly one).
- **Transcendence = 232210900, Battlefield = 234211600** (weekly, both cleared to 0/0 in the 2026-12-10 lists). Found
  by matching the 2026-12-06 login lists (characters told apart by their Shugo and Odyle numbers) against the owner's
  own checklist ticks that week: Transcendence 10 with 3 claimed on four characters, last change on the very days
  ticked (main, two alts 12-03; a third alt 12-06 19:14, which read 0 earlier that day); Battlefield 3 with 3 claimed
  on three alts (12-03 18:46, 12-04 19:09, 12-04 19:41), all ticked 3 on 12-04, the main 0 (first battlefield ticked
  12-08). Not seen live. Whether a lost battlefield counts: not known (the column is wins).
- The weekly quests sit together: 2342109xx to 2342117xx (234210900 and 234211000 moved on the main with Abyss play
  on 12-06, not identified), plus 2322109xx to 2322112xx around Transcendence. Counters in 2321129xx to 2321134xx and
  2341113xx to 2341118xx keep their values across the weekly reset: not weekly.
- **0x568A** (23 to 28 bytes) arrives when a reward tier is claimed: `... E4C7F50D 01` at the 10 reward, `.. 02` at
  the 20 (2026-12-10 15:54:15 and 15:58:26). Not read; the next 0x5684/0x5683 carries the claimed number anyway.
- **Season 2 renumbering (patch of 2026-12-16; found 2026-12-18, v0.2.71).** Layouts unchanged (17-byte records), but
  the weekly quests got new numbers and the old ones left the list: 2342xxxxx became 2344xxxxx, 2322xxxxx became
  2324xxxxx. Collect Odyle 234411300 (counted 1 to 30 one gather at a time, 12-18 01:36 to 01:55), Shugo 234411700 (moves
  at five past each hour), Transcendence 232410900 (1 to 10 on 12-16), Battlefield 234411600 (in every list at 0, not
  seen moving). **Ascension**: 234210800 is gone and 234410800 does not exist; 234411200 is in every list, 1 on the main
  only (12-16 10:12:30), 0 never set on the alts; the owner says the trial is now server wide, 3 on the main. Likely the
  trial, not proven with a trial seen live. Also new on the main: 234411000 (1, 12-18 01:55:19): unknown.
  **Field Bosses = 234411800** (weekly, 5, one sync stone each): on the main 2, 3, 4 about 50 s before Hawkeye saved the
  fights with Kernon of the West, Neikel of the East, Rotten Kutar (mobs 2100050 / 2100003 / 2100040, 12-17 02:25 to
  02:31), 5 at 02:35; proven live 12-18: an alt 0 to 1 at 12:46:52, then 0x568A `...18D7F80D 01` (tier 1 claimed) at
  12:48:58 as the owner claimed "1 field boss that gave a sync stone". Per character. How it was found: scratchpad `scan/q.py` lists every 0x5684 id with
  its counts and every login list's records changed this week (`moves`, `ids`, `week`, `ids-in-lists` modes).
- **Buy Odyle = purchase limit 100339, message 0x568E** (v0.2.72). `[len][8E 56][00 00][count varint]` then 16-byte
  records `[u32 limit id][u32 bought][u64 unix ms of the next reset]`. The whole list (13 limits since Season 2: 1169,
  1172, 1254, 1262, 100242, 100339, 100340, 100345 to 100348, 100354, 100355) comes around a login but not at every one
  (once in three logins on 12-18); a purchase sends one record in 0x568E, the same in 0x568F `[id][total][reset]`, and
  0x568C `[00 00][id][number just bought]`. Proven 12-18 14:07:14: "just bought 4 character odyle from the shop", 100339
  0 to 4 in one message, reset Wed 12-23 07:00 UTC. The same week: one alt 4 at 12-17 23:30, another 4 at 12-18 03:13
  (per character). 100347 reads 28 in every character's list (bought 28 at once 12-16 12:11; account or server wide,
  unknown item). **The main's 16 = limit 100340, account wide** (v0.2.73, proven 12-18 16:14:27: 0 to 1 on the main,
  seconds after its own 100339 went 0 to 4; owner: "the 0/16 is the account wide").
- **Morph Odyle = morph recipe 31070002's weekly count** (v0.2.72, proven 12-18: "just morphed 4 on sorc"). 0x8D87
  is the request `[len][87 8D][00 00][01][u32 recipe][51 05][u32 recipe][u32 count][...][u32 weekly before]`, 0x8D8B
  the result, same 44 bytes with `50 05`: `[u32 made][u32 made][12 bytes][u32 account's weekly][u32 character's
  weekly]` (a recipe uses one of the two slots). 14:42:38: 31070002, 4 made, weekly 4.
  The same 4 on two alts at 12-17 23:42 and 12-18 03:13, each minutes after their 4 Odyle were bought. 0x8D8F, as the
  morph window opens: `[u32 0][varint n][n x (u32 recipe, u32 count)][varint m][m x ...]` (62 + 98 records: the
  account's recipes, then the character's; 31070002 in the second list: 4 after a morph, 0 before, 0 after the Wednesday reset); a 9-byte 0x8D8F as you pick a recipe. The
  earlier candidates 0x5641 / 0x8D5C / 0x5643 (12-18 01:07, 14:06:29) are something else. **The main's 16 = recipe
  31070001, account wide** (v0.2.73, proven 12-18 16:15:15: 1 made, 1 in the account's slot, 0 in the character's; in
  the first 0x8D8F list).
- **Bound Kinah gained today = 0xFFA7** (v0.2.74, proven 2026-12-19: the owner read 147603/1m off the game's
  tracker and the message read 147603 at 16:27:41; "it is now at 170113" and it read 170113 at 16:29:22). 16 bytes
  after the opcode: `[u64 total][u64 unix ms of the gain]`. Sent at each gain only (not at login), about once a second
  while farming; per character (starts again from a few hundred on each character farmed). The cap is 1,000,000.
  The value was found as u64 LE in the decoded messages (S2Scan `*` dump, then grep), not in the raw log: compressed.
- Other counters: 230111000 and 230210900 tick every minute online (play time?), 301100300 too; not used.
- Whether every character and faction uses the same quest id: the owner's alts (same account) do. Not checked: the other
  faction.

### Objects and hidden cubes `0x3634` / `0x3635` / `0x363A` / `0x8D6D` (found 2026-11-26, public since v0.2.66)

- **0x3634, an object comes into view**: `[len][op][entity varint][u16 0x0004][u32 object code][f32 x][f32 y][f32 z]...`.
  Hidden cube = code **1200039** (owner's recording 2026-11-26: it appeared 9 s before he opened it, the moment the game
  plays its cube sound; opened 5 more times in older recordings). The 2026-12-06 recording has one (21:05:44, entity
  20373). Hawkeye reads only entity and code (`CubeWatcher.ParseAppear`), never the position.
- **0x3635** `[entity][reason]`: 01 = out of view range, other = gone. **0x3638** `[object][who][01]` someone starts
  opening; **0x363A** opening finished (by anyone); **0x8D6D** `[entity]` used up.
- **Cube under water = code 1200041** (v0.2.67): owner "near one now, see it underwater" at 17:36, recording 2026-12-10
  17:36:20; in no earlier recording. Found by listing every 0x3634 code since 17:30 (scratchpad `qreplay/codes.py`).
  Other codes may exist (e.g. 1200040): the same method finds them.
- Other codes opened often in recordings (gathering etc.): 1100045, 1100046, 1100048, 1500000, 1590001, 1402033-35.

### Abyss Supply Requests `0xE256` / `0xE23E` / `0xE23F` (found 2026-12-10, v0.2.65)

Owner on a character at 5/10 daily and 2/10 weekly, handing in one of each, another daily, another weekly, with
screenshots of the Emergency and Weekly tabs; "you only get reward with full card".
- **0xE256, the board** (~1.7 KB), at every login, switch and zone change: 4 tabs, each `[u32 tab id][u8 place:
  1 Emergency (the daily 10), 2 Weekly, 3 Regular: Craft, 4 Regular: Boss][0x68 ...][0x67 ...][u8 card count]`, then
  12-byte cards `[u32 tab id][u32 card][u32 items delivered]`. Stray bytes sit between some records (as in the shop
  messages). Tab ids change each period (12-06: 5402115 / 5402121; 12-10: 5402212 / 5402221); Craft 5403141 and Boss
  5403131 did not. The delivered count does NOT say if a card is full: cards need 2 to 20 items (screenshots: 3/3, 2/2,
  20/20, 0/7, 4/10), and nothing in the message gives the need.
- **Every character gets the same cards** (2026-12-14: an alt's five rewards were cards the main handed in that
  morning, same tab id, same card numbers). So never de-duplicate by card alone: key on (character, tab, card).
- **0xE23E, a hand-in**: `[u16 0][u32 tab][u32 card][u32 items][01][u8 n][n x 13 bytes]`.
- **0xE23F, the reward, only for a full card**: `[u32 tab][u32 card][u32 0][u8 n][n x (u32 item, u32 amount)]`.
  Emergency Blacksmith Weapon paid 390 and 1,530 (card "390 / 1.5K"). Hawkeye counts these (`SupplyRequests.cs`).
- Not usable: counters 8 and 11 of 0x610B read 5 and 2 (the same as the supply counts) but did not change after
  three hand-ins and a switch; quest counters 300100500 (+1 per Emergency card), 300100600 (+1 per Weekly card) and
  300100800 are achievements capped at 300 / 60 / 100 (the main sits at the caps).
- 0xE262 (121 bytes) comes at login and as the board opens; it did not change with hand-ins.

### Daily Duty board (0x8D1C) - 2026-12-11, v0.2.68

- Sent at login and again after each Daily Duty taken or completed (1.4 to 1.7 KB): `[u32 accepted][u32 done]` right
  after the opcode, the quests in between (not decoded), and the board's expiry as a u64 Unix ms 17 bytes from the end
  (the next 07:00 UTC). Owner's recording 2026-12-11: login 15:09 "5, 5" expiring 12-11 07:00 (yesterday's board);
  taking 5 dailies moved accepted 0 to 6 (6, not 5: unexplained); completions at 15:16:03 and 15:17:07 made done 1, 2,
  each with a short 0x8D0F ([u16 0][u32 quest][u32 n]...). 0x8D1E (5 bytes) came before each board while taking.
  `DailyDutyParser`, fixtures `Hawkeye.Tests/Fixtures/daily-duty-1211-*.hex`.
- Not it: 0x5680/0x5681/0xE294 at 15:15:36 named quest 13010021 completed, but did not come with either completion.

### Your stats (0x3649 full table, 0x364A changes) - damage formula research, 2026-12-10

- 0x3649 (about 5 s after login, and after zone changes): `[u16 0][varint count]` then count x `[u16 stat id][i32
  value]` (137 entries for a level-capped Ranger). Percentages in hundredths (4706 = 47.06%; the stat page rounds).
- 0x364A: `[entity varint][varint count]` then count x `[u16 id][i32]`, then 8 zero bytes; sent the moment a stat
  changes (equip, title, passive); many arrive with count 0.
- Ids: `Hawkeye.Core/Data/StatIds.cs` (inherited) was confirmed by title, gear and passive swaps. Stat page formulas
  confirmed exactly: attack = (gear attack 317 + (min 33 + max 31) / 2 + bonus attack 19) x (1 + attack increase 425,
  which is might + destruction added), decimals cut off; crit = crit 128 x (1 + death 14 + precision 5, in tenths of a
  percent), decimals cut off. More ids, per-hit findings (perfect = top roll, crit multiplier, double x2, multi-hit),
  runs and tools: the owner's private research folder `..\research\damage-formula\FINDINGS.md` (holds a raw
  recording: never copy it into this repo).
- 0x3804 flags byte: 0x04 perfect, 0x08 double (0x80 set on every hit seen); damage type 3 = crit, 2 = normal.

## 5. Record a fight, replay it, test a decoder

1. Set `"RecordPackets": true` in `%AppData%\Hawkeye\settings.json`, start Hawkeye, fight.
   Raw stream (TCP payloads as received, LZ4 bundles still packed) lands in `%AppData%\Hawkeye\PacketLogs\` (since 2026-11-21; was next to the exe). Turn it off after. Captures NEVER go in git.
2. Write down what the game showed (damage numbers, cooldown seconds, buff durations).
3. Replay without the game: register `FilePacketCaptureDevice` (pointed at the file) instead of
   `CaptureDevice` in a harness or test.
4. Before running, WRITE the numbers you expect (project-discipline-and-methodology). A decoder
   change is accepted only if the replay matches the prediction and the in-game numbers.

## When NOT to use this skill

- Window, settings or threading questions: hawkeye-architecture-contract.
- "It shows nothing at all": hawkeye-debugging-playbook first (usually capture, not decoding).

## CHANGES

- 2026-11-20: written for v0.1.0 from the inherited decoder source and the owner's old meter logs.
- 2026-11-25: skill list 0x5100 (levels) added.
- 2026-11-26: group members' CP in 0x9702; 0x3656 read.
- 2026-11-26: buff message layout corrected (caster, 0x382B), no-damage Theostone procs, potions.
- 2026-12-06: pets and the Black Cloud Merchant (0x9000, 0x900D/E, 0x9010, 0x5691, 0x5695).
- 2026-12-10: objects and hidden cubes section (v0.2.66, the public cube alert).
- 2026-12-10: quest counters 0x5683 / 0x5684 (Collect Odyle 234211300, Shugo Event 234211700,
  Transcendence 232210900, Battlefield 234211600, Ascension 234210800), 0x568A seen.
- 2026-12-18: Season 2 quest numbers (2344xxxxx / 2324xxxxx, Ascension 234411200 likely); Morph and Buy candidates.
- 2026-12-18: purchase limits 0x568E / 0x568F / 0x568C; Buy Odyle = limit 100339 (proven).
- 2026-12-18: morphs 0x8D87 / 0x8D8B / 0x8D8F; Morph Odyle = recipe 31070002 weekly count (proven).
- 2026-12-18: the account's 16 Odyle: limit 100340 and recipe 31070001 (account's slot of 0x8D8B) (proven).
- 2026-12-19: bound Kinah gained today = 0xFFA7 (proven).
- 2026-12-22: 0x3804 switch-4 multi-hits (mask 0x24) read right; damage includes the extra hits (proven by boss HP).
- 2026-12-22: 0x3802 charge skills: charges left + time to next charge (proven on Focused Block).
