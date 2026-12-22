# HAWKEYE - CHANGELOG

Add a new top entry for every batch of changes. Do not edit past entries except to correct a factual
error. Format and rules: `hawkeye-docs-and-writing` section 3.

## v0.2.74 (2026-12-22)

Fixed:
- **About 4% of damage was lost, for every class** (owner: "check for other skills that might be wrong also"). A
  multi-hit sent in the damage message's short form (mask 0x24) was read from the wrong byte and thrown away: the
  "Error processing packet for opcode 0x3804" in every log. On the night of 12-21/22 that was 3.4% of the owner's
  class-skill damage, 3.7% of the other ranger's in the group and 4% of everyone's, Deadshot and Drill Dart the most.
  Read right now: on a 113 s boss fight the hits and ticks come to 100.3% of the 62,688,662 HP the boss lost (98.7%
  before).
- **Damage-over-time ticks no longer count as hits** (owner: "we do similar damage, but the dps meter counts for drill
  dart his is triple of mine"; "fix that cuz it makes inaccurate ... check that crit rate is correct too"). The other
  ranger's Drill Dart showed 157 hits: 69 hits and 88 ticks of about 600. Crits were counted on hits only but divided by hits and
  ticks, so every skill with ticks showed a crit rate (and perfect, double, multi-hit, front, back rates) far too low:
  the owner's Griffon Arrow 23.9% for a real 52.7%, the other ranger's Drill Dart 25.4% for 55.3%. Hits, rates, min,
  max and average are now over real hits; the ticks keep their damage and show as "+N ticks" by the skill in combat
  analysis (and "+ N ticks" by Total Hits). The per-player crit rate already left ticks out. Fights saved before keep
  their old numbers.
Checked: the crit flag itself is right (damage type 3; a crit is about 2x a normal hit on Drill Dart and Griffon Arrow,
the double flag about 2x again); the meter's damage already includes multi-hits' extra hits (adding them would make
124.7% of the boss's HP). The other ranger's Drill Dart puts a damage-over-time on the boss every time and the owner's
did not once that night (it did on 12-18): the game does not say why.
- **Skills with charges count down on the tracker, with their uses left** (owner, on the brawler: "when tracking focused
  block, i want to see how many uses there is left as there are max 3 uses, and if lvl 20, and needs to track cooldown
  of each use as well intuitively"). Such a skill's cast message has no cooldown (0): it was taken for a potion and
  dropped, so the icon never moved. Its cast says instead how many charges are left and when the next one comes back;
  charges come back one after another, each taking the full recharge (Focused Block at level 16: 2 charges, 9,050 ms
  each, in the 12-22 recording). About 20 skills in every class work this way (Judgment 5 charges, Healing Light 3,
  Marking Shot 2, Ruinous Blow...). The icon now shows one square pip per charge along the bottom: lit for each use
  you have, the one coming back filling from the left, the seconds to it in the middle. With some left the icon stays
  bright under a light sweep; at none it takes the normal cooldown look. Each charge back flashes orange; the ready
  sound plays when it is usable again. The max is learned from the casts, and Focused Block has 3 at level 20 (from
  the game's skill list). The stream page shows the same pips.

Changed:
- **Skill tracker: Always show is per character** (owner: "can the always show skill tracker be also per alt so i have
  it always on for some chars and not for others?"). The switch in Settings > Skill tracker now reads "Always show on"
  the character you are on, and sets it for that character only (`TrackerAlwaysShowFor`). A character never set
  follows the one switch of before, so nothing changes until you flip it on a character.
- **A buff looks different from a cooldown** (owner: "Can cd and buff be somehow distinguished so i dont get confused
  which one im tracking is a cd and which one a buff. But still needs to be stylish"). Corners stay square. A buff
  icon now always wears a cut corner, top right (green, yellow in the last 3 seconds, red when down), and its time
  left runs round the frame clockwise from 12 o'clock over a faint track, in place of the thin bar along the bottom.
  A cooldown is as before: plain frame, dark clock sweep inside. The skill list in Settings and the stream page show
  the same marks.
- **Kinah 1M is read from the game and shown as a percent** (owner: "there is an actual tracker in game for 1mil bound
  kinah daily gain limit ... think we can make that automatic also showing the % instead of the tickbox?"). The game
  sends the bound Kinah gained today at each gain (message 0xFFA7: the total and the time); it read 147,603 at
  16:27:41 and 170,113 at 16:29:22, as the owner read those numbers off the game. One count per character (it starts
  again from a few hundred on each character farmed). The box shows the whole percent of the 1 million cap (17%); a
  click fills it, a right click clears it. It is passed on only when its percent moves, so the checklist saves about
  a hundred times a day, not at every gain. In the history it still counts as one box, done at the cap, and the ticks
  from before are the full million, so past days score as they did.
Checked: the parser on the real 13:09:30 (303, the day's first) and 16:29:22 (170,113) messages; all 527 of 0xFFA7
recorded on 12-18 and 12-19 have the layout, each total at or above the last on the same character; 275 tests pass
(one new for Always show per character, kept across a restart; three for hits, ticks and the 0x24 multi-hit, on the
real messages; five for charges, on real Focused Block casts); the tracker icons rendered in every cooldown, buff
and charge state with real skill icons (no game), and the stream page and Settings list in headless Edge.
The game's count does start over at the daily reset: on 12-21 the main's first reading was 408 at 12:14, after
170,113 and more on 12-19. The packaged build smoke-started next to the owner's copy (locked, read the main's Kinah,
no errors).
Not checked: the icons and the Always show switch in the running app with the game; the box moving on screen; the
game sends nothing at login, so a character shows its count only after its first gain of the day while Hawkeye runs.

## v0.2.73 (2026-12-18)

Fixed:
- **The main's 16 extra Odyle are read from the game** (owner: "when i bought the server wide one it didnt count
  towards"; "each character gets 0/4 for both buy and morph, but the 0/16 is the account wide"). The game keeps them
  as account-wide counters of their own: purchase limit 100340 (went 0 to 1 at 16:14:27 on the main, seconds after its
  own 4 under 100339) and morph recipe 31070001 (1 made at 16:15:15; a morph's result carries the account's count in
  the slot before the character's, which v0.2.72 did not read). The main's Buy and Morph now show its own 4 plus the
  account's count, out of 20, whichever character bought or morphed. Clicks still work; the game's count never lowers
  what was clicked this week.
Checked: the parsers on the real 16:14:27 purchase and 16:15:15 morph; in the morph window's list 31070001 is in the
first list (the account's) and 31070002 in the second (the character's); 263 tests pass.
Not checked: the main's column moving live; whether an account count bought on an alt reaches the main at once (it
should: it is kept once and added to every main).

## v0.2.72 (2026-12-18)

Added:
- **Buy Odyle is read from the game** (owner: "I also want to track morphs and buys of odyle"; "just bought 4 character
  odyle from the shop"). The game keeps a weekly purchase limit per character (limit 100339, message 0x568E); it went
  0 to 4 at 14:07:14 as the owner bought 4, resetting Wednesday 07:00 UTC. The same limit showed 4 bought on two other
  characters earlier this week. On the main the column's goal stays 20: the game fills the 4, and the 16 server-wide
  extra are still clicked (not found in the game's messages yet); the game's count never lowers what was clicked there.
  The game sends the list around a login, not at every one, so a character's count may show only after a later login
  or its next purchase.
- **Morph Odyle is read from the game** (owner: "just morphed 4 on sorc"). A morph's result (0x8D8B) carries the
  recipe and its count this week: recipe 31070002, 4 made, 4 this week at 14:42:38. The same 4 were morphed at 12-17
  23:42 and 12-18 03:13 on two alts, each minutes after their 4 Odyle were bought. Opening the morph window (0x8D8F)
  sends every recipe's count too, so a character's Morph fills in when you open it. On the main, as for Buy, the
  game fills the 4 and the 16 extra are clicked.
Changed: a count read from the game that has not changed this week is no longer saved again at every reading.
Checked: the parsers on the real messages (13-limit login list, the 14:07:14 purchase, the 14:42:38 morph, a morph
window listing 160 recipes with 31070002 = 4); every 0x568E recorded since 11-21 (122) and every 0x8D8F list (29) and
0x8D8B (37) since 12-06 fit the layouts; 262 tests pass.
Not checked: the columns filling in live in the packaged build. The main's 16 extra for Morph and Buy are not found.

## v0.2.71 (2026-12-18)

Added:
- **Field Bosses, 5 a week on each character** (owner: "5 field bosses on each character - need this for sync stones"),
  under WEEKLY next to Transcendence, read from the game's own counter (quest 234411800). Found in the 12-17 recording:
  the main's count went 2, 3, 4 about 50 s before Hawkeye saved its fights with Kernon of the West, Neikel of the East
  and Rotten Kutar (field bosses), then 5. Confirmed live on 12-18: an alt's count went 0 to 1 at 12:46:52 and the reward
  claim for it came at 12:48:58, as the owner claimed a field boss sync stone. Still 5 on the main after the daily reset,
  so it clears weekly.
- **Skill tracker layouts per character** (owner: "per char layout for skill tracker? So for example when i switch to
  alts i dont see all the chosen skills on my ranger when im on a cleric"). Each character has its own tracked skills
  (up to 10 each, was 10 in all) with their own mode, timing, sound and icon spots; switching character swaps the icons.
  Settings > Skill tracker edits the character you are on ("Skills for ..., Others: ..."). The last character is
  remembered, so its icons show at start-up before the game names you. Skills tracked before this version go to the
  first character of their class (a skill id's first two digits are its class), switched on, spots kept; potions go
  with the first character that takes any. On the owner's list: the 6 Ranger skills to the main, the 3 class 15 skills and
  the class 17 one to the two alts of those classes (dry run on a copy of the settings).
Fixed:
- **The checklist stopped filling Shugo, Transcendence, Collect Odyle and Ascension from the game** (owner: "the tracker
  seems to have broken. Not tracking supply requests, transcendence or shugo anymore"; "Odyle gather in abyss didnt
  track either"). Root cause: the Season 2 patch (12-16) renumbered the weekly quests. The third digit went from 2 to 4
  (Collect Odyle 234211300 is now 234411300, Shugo 234211700 is 234411700, Transcendence 232210900 is 232410900,
  Battlefield 234211600 is 234411600), and the old numbers are gone from the game's list, so nothing matched from 12-16.
  The messages themselves did not change. The last reading from the game in the logs was 12-15 23:40.
Changed:
- **Ascension Trial is one count for the server, on your main** (owner: "ascension trial became now server wide, so
  just need to do 3 times on the main"). It moved to the MAIN ONLY group, 3 a week. The old trial quest no longer exists;
  the new one (234411200) is in every character's list, at 1 on the main (set 12-16 10:12) and 0 on the alts, so only
  the main's reading counts and an alt's 0 never clears it.
Removed:
- **Odyle energy** (owner: "no need to track Odyle energy anymore as they made it native in the game"): the Odyle column
  and its total in the checklist, and the "Odyle +15 in ..." countdown in the Extras header.
Checked: every quest message in the recordings from 12-16 to 12-18 (154 login lists) replayed through the new code:
Collect Odyle 60 updates (1 to 30, twice), Shugo 20, Transcendence 20, Ascension 1 on the main and 0 on the alts,
Battlefield 0 (no battlefield played since the patch). Live: the packaged build, started at 12:05 while the owner
switched to an alt, read "transcendence 10, collect 30, battlefield 0, shugo 5" from the game and left the alt's Ascension
alone. The Extras window drawn from the packaged build (screenshot): Odyle column gone, Ascension under MAIN ONLY.
Tests now use real Season 2 messages (Collect, Shugo, Field Bosses, the main's Ascension record) and check that an
alt's list does not clear the main's Ascension; tracker layouts: sorting the old list by class, the 10 cap, a switch
between two characters and the saved last character; 258 pass. Settings > Skill tracker drawn from the build (before
any character is known: the old list and the line asking to log in). Field Bosses in the replay: 6 updates (1 to 5 on the main,
today's 1 on the alt). The final package drawn again: Field Bosses column in place, started cleanly and locked on.
Supply Requests: no fault found. Every full card handed in from 12-16 to 12-18 (the recordings and the log) was
counted, 7 daily and 6 weekly on the main today; nothing logged as "not counted" since 12-15.
Not checked: the tracker swapping icons on a real character switch in game (the logic is tested, the screen is not);
that 234411200 is the trial (no trial seen live: fits the owner's one tick this week and "server wide");
a battlefield win after the patch. Not done yet: Morph and Buy Odyle from the game (the messages are not found yet:
needs one of each while recording).

## v0.2.70 (2026-12-16)

Fixed:
- **No fights on the meter after the Season 2 patch** (owner: "game updated to season 2 with big changes and all dps
  meters stopped working"). Root cause: the game's "a mob appears" message (0x3641) got two new bytes after its
  flags, so Hawkeye read every mob's code two bytes early. No mob was known, none was a boss, and with "boss only" on
  (the default) no fight opened. Some spawns also threw errors (83 in the log of 12-16). Damage itself still read
  correctly. Now the two bytes are skipped.
- **The Shugo tile flickered on the stream** (owner: "shugo overlay is flashing on the stream while not in the game").
  Root cause: the stream page rebuilt the tile each time its countdown or ring moved, several times a second, and each
  rebuild replayed its fade-in. Now the tile is built once and only its countdown and ring change. The Theostone tiles
  on the stream did the same with a debuff's time left; fixed the same way.
- **The Shugo alert showed while the game was closed.** It runs on the clock, so it came every hour with or without
  the game. Now neither the tile nor its sound comes unless the game is running (on screen and on the stream).
- **A tracked Explosive Arrow never showed its cooldown** (owner: "got two explosive arrows and they dont track
  cooldown for some reason"). Root cause: two Ranger skills in the skill data are named Explosive Arrow (14230000 and
  14360000), and the picker showed both. The game lists 14360000 as the owner's (level 20) and sent it 338 cooldowns
  and 579 hits on 12-16; 14230000 is in no recording at all, and that was the one tracked. Now the picker leaves out
  a same-named skill that is not yours (once the game has sent your skill list for that class), and a tracked one
  shows "Not the Explosive Arrow you have" with a "Switch to yours" button that keeps its settings and spot. The
  same happens for Cold Snap (Sorcerer) and Fury (Templar).
Checked: the first recording after the patch (12-16, 10:15 to 11:01) through the decoders: all 230 spawns read with
no errors (before: 83 errors, 0 known mobs); 7 bosses and dummies found, among them the world boss "Executor of the
Magical Sword" at 10:33:39 with 180,000,000 HP, which about 20 players hit from 10:33:42 to 10:33:59. Every player
skill hit in it still has a known skill and class; player names, combat power and stats messages are unchanged. New
tests with two real spawns (they fail without the fix) and one for same-named skills; 255 pass. The stream page in headless Edge with a fake
countdown: the old page replaced the Shugo tile at each change, the new one keeps the same tile.
Not checked: a fight in the running app after the patch; the Theostone tile change on the stream (same pattern, not
run); the Skill tracker settings page with the new line (built, not looked at).

## v0.2.69 (2026-12-12)

Added (owner: "a boss total hp line and a % left currently, somehow very thin and not impactful ... as sometimes you
die and dont have him in target but still wanna know how your team is doing"):
- **Boss HP on the meter.** Under the boss name, in small text: HP left, total HP and the percent, with a 2px line
  along the bottom of the header filled to the percent. Hover it for the exact numbers. It stays live while you are
  dead or have something else in target: the game sends a boss's HP to everyone near it (in the owner's recordings a
  mob he never hit got 188 HP updates while others fought it). Settings > Meter > Boss HP switches it off.
Fixed:
- **Bosses that raise their max HP after they appear.** Root cause: the HP message (0x8D00) carries several values,
  and Hawkeye read the first one as current HP whatever it was. Some bosses appear with one max (17,544,000) and a
  moment later the game sends a new max (20,175,600) as a separate value, which was taken as current HP. Now current
  HP and max HP are read by their ids, and players' other values in the same message are no longer misread as HP.
  Any current HP above the known max now raises the max (some small mobs appear with a lower max than they get).
  A boss that appeared before Hawkeye started has no known max, so the line stays hidden for it rather than wrong.
- **Supply Requests did not count on alts** (owner: "daily supply requests dont count on chanter for some reason").
  Root cause: every character gets the same supply cards each day, and Hawkeye, to never count a card twice,
  remembered the cards counted for all characters together. The chanter's five cards at 12:08 on 12-14 were the same
  five the main handed in at 11:11, so they were taken for repeats. Now a card counts once per character. Hawkeye
  knew it was on the chanter at the time (log), so these would have counted. Cards lost before this fix need a click.
Checked: replayed three recordings (12-11 and 12-12): all 91,244 mob HP messages read, none refused; unit tests with
the real messages (252 pass, with a test for the same card on two characters). The header rendered in all three looks from sample data in headless Edge: the name
keeps its room, no extra height in Monolith and Aurora, about 1px in Graphite.
Not checked: the line in the running app during a real boss fight.

## v0.2.68 (2026-12-11)

Added (owner, 2026-12-10: "we can automate daily duty tomorrow"; 2026-12-11: "implement the daily auto fill"):
- **Daily Duty fills itself.** The game resends its Daily Duty board each time you take or complete one, with the
  count completed today. The checklist's Daily Duty column (5 a day, one count for the server) now takes that count,
  marked "From the game". The board sent at login still shows yesterday's count until you open today's; it carries its
  own expiry time, so it is ignored. The count never goes down within a day, in case an alt's board shows only its own.
- **Stream overlay: you choose which alerts are on it** (owner: "let the stream select what he wants to display on
  his overlay, just switches in that section"). Settings > Streaming has a new ALERTS ON STREAM section with a switch
  each for Theostones and debuffs, the pet shop labels, the Shugo Event and Cube nearby. Shugo and the cube tile are
  new on stream, in the same look as on screen. An alert is on stream only while it shows on your screen. Enemy
  Defiance stays off stream (v0.2.45).
Checked: Daily Duty in the owner's app (3, 4, 5 of 5 as he completed them; an alt's board from 12-08 ignored); unit
tests with his real boards. The stream tiles rendered from sample data in headless Edge.
Not checked: whether an alt sees the server's Daily Duty count (an alt's board had its own expiry, so probably not);
the stream tiles and the new switches in the real app and OBS.

## v0.2.67 (2026-12-10)

Fixed (owner: "fix that cubes underwater have not been showing before"; then "near one now, see it underwater"):
- **Cubes under water now show "Cube nearby" too.** Root cause: an underwater cube is a different game object (code
  1200041, next to the usual 1200039), and only the usual code was known. It came into view at 17:36:20 in the
  owner's recording, the moment he called it out, and appears in no earlier recording.
Checked: unit test with that real message. Not checked: the tile on screen at an underwater cube.

## v0.2.66 (2026-12-10)

Added and changed (owner: "tidy up Extras, let's display total odyle in the checklist, and let's add Alerts tab which
will include shugo alerts - allowed to enable disable and choose how many minutes before the event it will appear.
And let's add cube alerts there, but ditch the whole direction thing, let's just notify the user that a cube is nearby
instead of directions, that way it's fair and equal to the sound a user hears, just a visual cue ... Let's move other
alerts like godstones, defiance etc all into the alerts"; "check if i mostly filled all the pets, so others get my list
instead of having unknown"):
- **Settings > Alerts** (was Sounds): every alert with its look and its sound together: Shugo Event, hidden cubes,
  Theostones and debuffs, enemy Defiance, skill ready, pet in the shop. The PvP tab keeps only the profile links.
- **Shugo Event alert**: a tile counting down to the event (every hour on the hour) from 1, 2, 3, 5 or 10 minutes
  before, then green while the 3 minutes to enter are open. On/off, how early, its own sound.
- **Cube nearby**: a tile while a hidden cube is in view, from the moment the game plays its own cube sound until it
  leaves view or someone opens it. Nothing about where it is: just the visual cue for the sound. On/off, own sound.
  Both tiles sit in one new alert box you drag on the Alerts tab, in the Theostone style, with a size choice.
- **Extras is three tabs**: the Odyle tab is gone; each character's Odyle (with the extra pool, ~ when refills were
  added since) is a column on the weekly checklist, with the total of all shown characters in its heading, and the
  next refill in the window's header. Extras opens wide enough for the whole checklist. Pets follow the checklist's
  order and hidden rows.
- **Shop pets known to everyone**: 106 shop items the owner linked (60 by purchases, 46 picks) are now built in, so
  195 of the 200 pets have a known item (missing: Drana Slime, Drana Mutant Brute, Lesser Earth Spirit, Silver Blade
  Rotan, Agrint). Drana Mutant has two items (a purchase proved the second).
Checked: unit tests (Shugo times, the real cube message from a recording, the pet table); Extras and Settings rendered
off-screen from copies of the owner's files; the alert tiles drawn off-screen. Not checked: the cube tile in game,
cubes under water (not shown before: their object code is not known yet), the Shugo tile at a real hour, the alert
box on the stream page (it is not there).

## v0.2.65 (2026-12-10)

Added (owner: "on the weekly checklist - can we make it more automated to track certain activities? For example gather
30 odyle is a quest for abyss"; "ideally the tracker tracks 1 by 1"; "this quest is abyss only"; Shugo "should go from
0/3 to 1/3. The missions go in 3 batches /3 /6 and /9"; "let's do the other events too ... transcendence is 0/3-6-10,
battlfield wins are probably all trackable the same way"; "1 trial completed"; "also let's track daily dungeon - it is server wide ... we wanna track only the white, not
the +(blue rechargeable ones)"; "on cleric i am currently at 5/10 done daily and 2/10 done weekly"; "you only get
reward with full card"):
- **Ascension Trial, Shugo Event, Transcendence, Battlefield wins, Daily Dungeon and Collect Odyle fill in by
  themselves.** Daily Dungeon counts only the 14 white entries (the blue rechargeable ones are left out), one count for
  the server, read at every login and after every run.
- **Supply Requests count each full card as you hand it in**: Emergency tab on the daily column, Weekly tab on the
  weekly one. Cards done while Hawkeye was closed are not known (the game does not say which cards are full): click
  those as before. Right after Hawkeye starts, change zone once so it learns the board. Hawkeye reads the game's own quest counters: the whole
  list at every login and character switch (`0x5683`), and each change the moment it happens (`0x5684`, one per Odyle
  gathered, one at the end of a Shugo run). Because it is the game's count, Odyle gathered outside the Abyss does not
  move it. Clicking still works and lasts until the next reading; the box tip says when the game last set it.
- **Collect is a count to 30** with rewards at 10, 20 and 30 (it was a single tick). Ticks saved before count as 30,
  so past weeks still score as done. In History, Collect now weighs 30 in the week's total instead of 1.
Checked: unit tests; the owner's recordings replayed through the new reader: 2026-12-06 Collect 1 to 30 one gather at a
time on the main, alts 0; 2026-12-10 14 to 20 as the owner called them out; Shugo 0 to 1 at the end of today's run, and
the 12-06 runs (5 to 6, alts 4, 9 with all three rewards); Transcendence and Battlefield matched to the owner's own
ticks of the 12-02 week on four and three characters; Ascension 0 to 1 at the end of the owner's trial; Daily Dungeon 0 (+18) at login and 0 (+17) after the owner's blue
run, as called out; Supply Requests 5 to 7 daily and 2 to 4 weekly from the four real full-card messages, matching
the owner's screenshots of both tabs. Not checked: Daily Dungeon's white entries other than 0 (the first login after Wednesday's reset
should show 0/14), Transcendence and Battlefield live, a gather outside the Abyss (expected: no
change), the other faction's quest numbers, the boxes in the real window.

## v0.2.64 (2026-12-07)

Fixed (owner: "the pet layour wont go away on the cleric now - the overlay is annoying", "its randomly appearing on
screen every few sec"):
- **The shop card labels no longer pop back up after the shop closes.** Once closed, any near match of the "Product
  list will refresh in" strip brought them back, and on some game scenes that happened every few seconds. Now a closed
  shop only comes back within 15 s (a cancelled purchase pop-up) and only on a firm match twice in a row; after that it
  stays closed until the next tab opens or purchase.

## v0.2.63 (2026-12-07)

Fixed and changed (owner: "they appear on hover, but dont disappear after. Let's lose the X button ... add another
button in settings to fully close the app also. Also when the buttons appear everything shifts, make it static or at
least lock button static and always visible if it is used. Also settings show all overlay including the pet cards, let
those appear only if specific tab is selected for those areas instead of all at once"):
- **The header buttons hide again when the mouse leaves.** CSS :hover stayed on (the page is not told the mouse left
  for the game); Hawkeye now asks Windows where the cursor is ten times a second (`MeterHover`).
- **Nothing shifts**: the buttons keep their place while hidden. A locked meter always shows its lock.
- **No close button on the meter.** Settings > General > "Close Hawkeye" quits; so does Close window on the taskbar.
- **Settings only shows the overlays of the tab you are on**: Skill tracker tab = tracker icons, PvP tab = Theostone
  and Defiance boxes, new **Pets** tab = the shop card labels (with their on/off and fallback timer).
Checked: unit tests; a locked test copy (lock shows, the other buttons hidden in place); the six Settings tabs fit the
window (rendered). Not checked by hand: buttons hiding on mouse-out, the per-tab outlines.

## v0.2.62 (2026-12-07)

Changed (owner: "the top right corner with buttons is getting pretty cluttered now, and the icons are overall too AI";
after mocks of five button layouts and three icon sets: "go with set A and only on hover"):
- **New icons** on the meter: thin lines with square ends to match the square corners. Settings is three sliders
  (no more cog), History a list, Close and Settings no longer text characters.
- **The header buttons only show while your mouse is over the meter.** Away from it the header is the boss name, the
  fight timer and the ping, so long names fit. A locked meter shows them while Alt is held.
Checked: unit tests; screenshots of a locked test copy (buttons hidden, new strip icons). Not checked by hand: the
buttons appearing on hover (hover itself already works on this window: row tooltips).

## v0.2.61 (2026-12-07)

Changed (owner, after six mocks: "let's go with 6, but the tab should appear if those values are selected, and by
default only ping is displayed"; on v0.2.60's taller rows: "looks ugly, I meant more like the height should stay same but
width to expand if it is dragged to the right"):
- **Ping next to the fight timer.** FPS, CPU and RAM (whichever are on) sit in a small tab hanging under the meter's
  bottom-right corner; with none on there is no tab and the meter is as short as it gets. FPS, CPU and RAM are off for
  new installs; saved choices are kept. Settings: the section is now "Ping and stats". Same on the stream page.
- **Rows keep their height** again (v0.2.60's growing rows undone); they widen with the meter.
Checked: unit tests; screenshots of a locked test copy in all three looks with the tab, and Monolith with ping only.
The stream page not checked (its port is taken by the owner's running Hawkeye).

## v0.2.60 (2026-12-07)

Changed (owner: "not liking that, have just latency ms there, and the others should appear vertically only if the meter
is expanded. I also want bottom border to be thinner so it doesnt take so much space"; "and the actual dps bar should
expand as the meter is increased in size"):
- **Just the ping on the right**, centred beside the rows. FPS, CPU and RAM stack under it, one per line, only when the
  meter is tall enough for all of them (two rows, or dragged taller). Same on the stream page.
- **Thinner bottom**: 4px under the rows instead of 9px, and the left strip's buttons are a touch smaller (15px, 4px
  apart) so Extras and the chevron still fit. A one-row meter is now 81px tall (98 in v0.2.58).
- **The bars grow with the meter**: spare height goes to the rows, up to twice their normal height.
- Fixed: since v0.2.59 an old auto-height rule could squeeze the rows to their content width beside the new column.
Checked: unit tests; screenshots of a locked test copy in all three looks at normal size and two taller sizes. The
stream page not checked (its port is taken by the owner's running Hawkeye).

## v0.2.59 (2026-12-06)

Changed (owner: "move the latency/fps/cpu/ram to the right side somehow tastefully? So that we win more space"; "have
extras as the first icon so it's always visible"):
- **Ping, FPS, CPU and RAM sit in a small two-line column on the right of the rows** (ping over FPS, CPU over RAM),
  in all three looks and on the stream page. The line under the rows is gone except for update notices; the version
  is on the logo's tooltip and in Settings. "FPS: run as admin" is now "FPS: admin" (same click, same tooltip).
  Saves a line: 7 px on a one-row meter (it keeps room for two side buttons), about 19 px with more rows.
- **Extras is the first side button** and always shows, even on a one-row meter (with the chevron under it).
See SYSTEMS 4 and 5.
Checked: unit tests; screenshots of a locked test copy in Monolith, Aurora and Graphite (column, Extras + chevron).

## v0.2.58 (2026-12-06)

Added (owner: "the lock button - the one that locks onto aion 2 and becomes click through transparent so cant
accidentally press on it ... To unlock it a user should hold alt + click on the lock again, and that message should
appear as a tip if user is holding alt only"):
- **Lock button** on the meter's header, left of Settings (and a "Lock the meter" switch in Settings > Window).
  Locked, the meter stays put and every click goes through it to the game. Hold Alt and the tip "Alt + click the lock
  to unlock" shows; Alt + click on the lock unlocks. Remembered across restarts (`MeterLocked`). See SYSTEMS 4.
Checked: unit tests; a locked test copy was click-through (the window under its middle was the one beneath it) and
showed the closed padlock. Not checked by hand: Alt + click and the tip.

## v0.2.57 (2026-12-06)

Changed and fixed (owner: "can cards stay while the page open and close when i close it? Also make it part of the
stream overlay. Also it got bugged, im on ranger and it says new list not checked"):
- **Card labels follow the shop on screen.** The game sends nothing when the shop closes (13 shop visits in today's
  recordings: no message follows every visit). As a tab opens, Hawkeye keeps a 48 x 8 brightness grid of the static
  "Product list will refresh in" text above the cards (`ScreenSample`, a screen read like a screenshot, never touching
  the game, nothing saved); while the screen there still matches, the labels stay; two misses in a row (1 s) and they
  go, and they come back if it matches again (a pop-up over it). On the owner's screenshots: Special vs Pets tab differ
  by 0.4, shop vs no shop by 32 (cut 18). If Windows cannot show the game's picture (flat grid), the timer decides
  as before ("fallback timer" in Extras > Pets). Screen read checked on the owner's PC: not black.
- **Card labels on the stream page** (`/state.shop`, same look).
- **A shop opened before Hawkeye knew your character** (started mid-game, e.g. after an update) went to "Unknown
  character" and your own row kept the old list ("new list, not checked"). It now moves to you when the game names you
  (zone change or teleport). The owner's 17:06 shop stays under "Unknown character" until the next hour.
- Four more checked links from the owner's purchases at 17:01-17:02 (Flame Stone Guardian Statue, Furious Feruk,
  Elite Poisonous Spore Fungen, Ashen Agrint).
Checked: unit tests (226); the strip test on the owner's screenshots. Not checked in game.

## v0.2.56 (2026-12-06)

Added (owner: "can we make an overlay on the screen, since you can tell positions top/bottom 1-6 etc so when on that
page it displays over each one?"):
- **Card labels over the Black Cloud Merchant.** While a tab is open, each pet card gets a label: the pet's name and
  "NEED: Lv 2, 24/75" (green), "ONE BUY TO MAX" (orange), "MAX" (grey), "NEW: not owned", "bought", or "Unknown pet,
  pick it in Extras". Special and Pets tabs share one layout (owner's screenshots at 16:56: ten cards in an arc, six
  on top, four below, in listing order; both tabs matched 10 of 10). The game sends nothing when the shop closes, so
  the labels go 15 s / 30 s (default) / 1 m / 2 m after the last tab opened or purchase (Extras > Pets). Click-through;
  fitted to the main screen by default, moved and sized while Settings is open (dashed card outlines, corner grip).
- Four more checked links from the same screenshots: Superior Earth Spirit, Duduka Worker, Eternal Coradon, Faded
  Predator; the rule for the older pets held on all eight others in them.
Checked: unit tests (225); the overlay drawn off-screen over the owner's two screenshots with the shop Hawkeye recorded
at that moment: every label sits on its card and names the pet on it. Not checked: in game (screen sizes other than
the owner's 16:9, edit mode by hand).

## v0.2.55 (2026-12-06)

Fixed (owner: "i cant distinguish which is which when they cost the same. Also selecting wrong you cannot fix anymore
like I picked Ashen Dionae when it should be Congealed Drana"):
- **Each shop row says where its card is** ("Pets, top 3", "Pets, bottom 2", "Special, card 4"). The game lays the
  cards out in the order of the listing number in the shop message: the owner's Pets tab screenshot matched it 10 of 10
  (six on top, four below). A saved Pets tab is numbered on load; Special tab rows get their place when next opened.
- **A pick can be changed or cleared**: picked rows keep their pick list (marked "your pick"), also when the pet is
  maxed, with "Not sure (clear)" at the top. A link checked since replaces an old pick of the same item on load.
- Four more links checked: Congealed Drana (owner), Elite Dratona and Faded Mutant (purchases). Buying a maxed pet sends
  no souls message, so it teaches nothing (the owner's purchases at 16:28 and 16:35).
Checked: unit tests (224), the owner's pets file rendered off-screen. The "Unhandled UI error" lines at 16:32 are the
old window-closing error (ObjectDisposedException in WebView2; 21 on 4 December), not the pets tab.

## v0.2.54 (2026-12-06)

Fixed (owner: "got a message pet 1111 not owned", "i own both pets why it says not owned?", "tells me to buy pet 1144 at
80k seeing it as 24/75 but only one at 80k is Kerubian which I have maxed"):
- **Shop pets were matched to the wrong pets.** 0.2.53 took shop item minus 534,758,999 as the pet's number. That holds
  for the older pets (up to Pretor Veil Administrator, 1103; ten checked), but above that the game numbers its shop
  items in another order: item 534,760,110 is Parasite Swarm (1159), not "pet 1111" (no such pet), and 534,760,143 is
  Kerubian (1170, maxed), not "1144 at 24/75". Now a table of links checked on the owner's screenshots and six
  purchases, the rule only below 1103, and otherwise "Unknown pet" with no alert. Hawkeye learns an item for good when
  you buy it (the souls message names the pet) or when you pick the pet from the list in that row.
- **Pet names for all 200 pets** (`PetCatalog`, from the public Global pet data). No more typing names; "not owned" now
  means really missing from your collection (the owner's 203 entries hold all 200 pets).
Checked: unit tests (222), the owner's own pets file rendered off-screen. Not checked: a pick in the real window.

## v0.2.53 (2026-12-06)

Added (owner: "build a pet feature in extras, with an option to turn notifications on if the BCM shows a pet or a skin
you don't have"; skins left for later at his word):
- **Extras > Pets.** Every character's Black Cloud Merchant as last opened with Hawkeye running (the shop is different
  on each character and refreshes on the hour): the pets in it you still need (not owned, or below level 3) with your
  level and souls, price and discount, "one buy to max" when a purchase of 5 souls finishes it, and "bought" after you
  buy. A shop from an earlier hour shows "new list, not checked". Below that, every pet under level 3 with a souls bar
  and the purchases still needed, closest first. The collection is read at every login and zone change.
- **Alert.** "Alert on" on the Pets tab (and "Pet in the shop" in Settings > Sounds, sound Bell by default) plays a
  sound when a shop tab you open has a pet you still need, once per pet per shop round.
- **Pet names.** The game sends numbers, not names: click a name ("Pet 1161") and type it; it is kept. Two are known
  from the owner's screens (Phantasmal Lakshmi, Pretor Veil Administrator).
- Found in the owner's recording 2026-12-06 with his screenshots and two purchases (protocol skill, pets section):
  collection 0x9000, souls gained 0x900D, souls now 0x900E, level 0x9010, shop tab 0x5691, purchase 0x5695; a shop
  item is its pet number plus 534,758,999.
Checked: unit tests (221; real shop tab and purchase messages), the whole recording replayed through the new code (203
pets, 118 at level 3, Lakshmi to level 3 after the buy, every tab 10 items), the tab rendered off-screen.
Not checked: "not owned" pets (four shop pets are missing from the collection; read as not owned, not yet confirmed
on the owner's screen), the sound in game.

## v0.2.52 (2026-12-05)

Fixed (owner: "the buff second tracker broke - marking shot not showing ... 2 or 3 seconds before the buff expires"):
- **Hawkeye finds out who you are sooner after a restart mid-session.** Root cause: the owner restarted Hawkeye in game
  (to switch to 0.2.51), so the login message that names you was missed. Until Hawkeye knows you, a tracked buff only
  counts if your cooldown for that skill shows up with it (so other rangers' Marking Shot cannot start your icon), and
  the game sends no cooldown message for Marking Shot: every one was dropped (log: "you known: False" on all four).
  Hawkeye works out who you are from casts whose cooldown starts within a short window; one of the owner's two
  Deadshots echoed after 2.2 s, outside the 2 s window, so it never got there. The window is now 3 s: in the owner's
  logs of 1-4 December (1,436 casts) the echo came after 0.9 s at the median and later than 2 s for 20% of casts,
  later than 3 s for 12%. Not a change from 0.2.51 itself: any restart mid-session did this. A zone change or
  teleport still fixes it at once (that message names you).
Checked: unit tests (215). Not replayed: no recording starts mid-session with Deadshots like the owner's.
## v0.2.51 (2026-12-05)

Added and changed (owner: "on the buff display cooldown, instead of 3-5-10-15 sec, let's have 2-3-5-10 sec"; "add a
sound feature ... when enemy uses defiance, when your godstone or their godstone procs, when buff or cooldown is
ready ... a small library of sounds ... preview them ... our own sound by pointing to a file"; "fix that Arena mode only
triggers for solo arena, and doesnt switch to it when I am doing battlefield"):
- **Pop-up steps are 2, 3, 5 and 10 s** (were 3, 5, 10, 15). A skill set to 15 s becomes 10 s.
- **Sounds (Settings > Sounds).** Four alerts, each off until you switch it on: Enemy Defiance (arena matches only,
  like the box), Theostone yours, Theostone on you, Skill ready (a tracked cooldown ends or a buff runs out; each
  skill has its own Sound button on the Skill tracker tab, on by default). Five built-in sounds (Chime, Ping, Bell,
  Alert, Drop), made by Hawkeye from plain tones, so no sound files are shipped; clicking one plays it. "Your file"
  picks any wav, mp3 or wma on your PC and plays it from there. One volume for all. A multi-hit Theostone plays once
  (1.5 s, as its tile), several skills ready together play once. Theostone sounds work even with the tiles off.
- **Battlefield keeps the arena view.** Until now the view a battlefield switched on went off again once Hawkeye saw
  it was a battlefield (more than 20 players casting, about 45 s in). It now stays, titled Battlefield, with your
  kills and deaths there (the roster's two "opponents" and the 0 - 0 score are not shown: a battlefield's roster is
  not the other side). Still no Defiance timers and no arena wins, losses or history for it. When it ends it reads
  "Battlefield over" until you leave. Its result message and the standings change are now logged ([ARENA]
  battlefield ...), so a later version can show the win or loss. Stream page the same.
Looked into, not added: enemy rank titles (General, Officer...) in kills and deaths. 20,067 player announcements
(0x3645) in the owner's recordings were lined up against 4,500 ranked players from 10 ranking tables: no field
follows rank, and a rank 1 player's messages differ from one another, so a blind search will not settle it. Needs
ground truth: a recording with a few enemies whose title is known.
Checked: unit tests; Settings > Sounds and Skill tracker rendered off-screen from a copy of the owner's settings.
Not checked live: sounds playing in the real window, a battlefield with the new view.
215 tests (6 new, 1 changed: a battlefield keeps the view on). UpdateInstallerTests failed once in a full run and
passed alone (timing under load): watch it.
## v0.2.50 (2026-12-01)

Added (owner: "the tracker that we have - could you make it have a history also, and like % wise day completions so I
can kinda track my effort"; "the odyle page, allow to rearrange characters and hide some like in the tracker"):
- **Extras > History.** Every game day of the checklist is kept (a year). One row per week (Wednesday reset to
  Wednesday), one cell per day: the number is that day's daily activities done (Kinah, Supply Requests, Daily Duty on
  the main), shaded greener as it fills and solid green at 100%; the thin blue line under it is how far the weekly
  activities had got by the end of that day. The last column is the week's weekly %. Click a week for each
  character (the current week opens by itself). Along the top: today, this week, this week's daily average, last week.
  Not counted: Nightmare tickets (a stock, not a task) and the Corridor (it clears at each siege, not with the day or
  week). Root cause it needed new data: counts were stored once and read as 0 after their reset, so the past was lost;
  now each change is also written under its day, with the characters shown that day (hiding an alt later does not
  rewrite earlier days). On the first start the counts already saved are put under the day they were set, so this
  week shows straight away (only each count's latest value existed, so earlier steps are not known).
- **Odyle tab: drag to reorder, x to hide**, "Show hidden" to bring them back, as on the checklist. The order and
  hidden rows are kept in characters.json. A file from before starts in the old order (most Odyle first, refills
  included); new characters go to the end. It no longer re-sorts by Odyle.
Checked: unit tests; both tabs rendered off-screen from copies of the owner's files and a made-up three-week history
(Blazor HtmlRenderer + headless Edge). Not checked live: dragging and hiding on the Odyle tab in the real window.
209 tests (4 new, 1 changed: the Odyle list is in your order now, not most Odyle first).
## v0.2.49 (2026-11-28)

Changed (owner: "daily dungeon is server wide, so count it across all characters"):
- **Daily Dungeon is one count for the server.** The 14 entries are shared by all your characters on a server: a
  click on any of their rows adds to the same count, and every row shows it. It was a separate count per character
  (v0.2.47). New scope `Shared` (shown on every row), beside `Server` (main row only, for Duty and commands). No
  existing Daily Dungeon marks needed moving (the owner's file had none).
205 tests (one extended).
## v0.2.48 (2026-11-28)

Added (owner: "when you do complete nightmare it should deduct from the total"):
- **A Nightmare run takes its ticket off by itself.** The game sends the new ticket count the moment a run ends; the
  checklist now takes it for the character you are on. Found with the owner doing a run on their main while recording
  (5 before, the game sent 4 at the end); replayed through Hawkeye's own code: 5 at entry, 4 after the run. Any
  other change the game reports (a refill, an extra content ticket) is taken the same way.
205 tests (4 new).
## v0.2.47 (2026-11-28)

Added (owner: "you also get 2 nightmare tickets per day, so the tracker needs to count that, and when you do complete
nightmare it should deduct from the total. Additionally, you can recharge nightmare with the extra content ticket
which adds that + value in blue, but the game always uses the main tickets first"; "add another checklist item -
daily dungeon which is 14/14 entries renewed every week"):
- **Nightmare tickets are read from the game** every time you log in or switch character, the blue extra included
  (shown as "2 +3"). Found with the owner reading the Nightmare page out on three characters: sorcerer 2 (+3),
  main 5, cleric 14; the game sent exactly those numbers at the switch. Between readings the count goes up 2 a day
  to 14 (shown with ~). Right click after a run takes one off: from the 14 first, then from the blue extra. Click
  adds one (an extra one once the 14 are full).
- **Daily Dungeon:** 14 entries a week per character, in the Weekly group.
Not done yet: a run taking a ticket off by itself (what the game sends when a ticket is used is not recorded yet).
201 tests (5 new).
## v0.2.46 (2026-11-28)

Changed (owner: "on the supply requests - there are always 10 daily and 10 weekly. Might do some throughout the
week/day so let's instead of the checkmark have a tracker for 0/10 on both of those"):
- **Supply Requests** (daily and weekly) count 0/10 instead of a single tick: click for each one done, right click
  to take one off.
196 tests.
## v0.2.45 (2026-11-28)

Fixed (owner: "DRAGGING to rearrange characters doesnt work"):
- **Rows can be dragged.** The browser's own drag and drop never starts inside Hawkeye's windows. Rows now follow
  the mouse: hold a row's name (or the dots) and move up or down, let go where you want it. Tried in the real
  window through its debug port: the first row moved to third; a click added one, a right click took it off.

Changed (owner: "The corridors don't reset every wednesday - only when the siege happens, which is 9pm UK time on
Thursday and Saturday"; "Duty and Command and Abyss command you can only do per server ... make it for the main
only"; "add daily 1million kinah cap per alt farmed ... just a check box"; "Don't over explain at the bottom, rather
make the columns and their names clearer"):
- **Corridor:** one box per character that clears at each siege, Thursday and Saturday at 21:00 UK time (summer time
  followed).
- **Daily Duty, Commands, Abyss Commands:** only on your main's row. With no main starred, the first character on
  that server counts as it (faint star).
- **Kinah 1M:** a daily tick per character.
- **Clearer table:** group headings (WEEKLY, ODYLE (WEEKLY), DAILY, MAIN ONLY, SIEGE, NIGHTMARE) with when each
  resets, and full column names (Ascension Trial, Shugo Event, Battlefield Wins, Supply Requests ...). The help text
  under the table is gone. Extras opens wider (1010 px).

Changed (owner: "move out the defiance arena feature out of the streamer overlay as it is a grey area and do not
want trouble"):
- **Enemy Defiance is no longer on the stream page.** The Defiance box shows only on your own screen; the arena view
  on stream shows opponents' names and ratings only.
196 tests (2 new).
## v0.2.44 (2026-11-28)

Added (owner: "a weekly checklist - this will track all important activities that need to be done by all characters
that the user has ... It should be placed in extras ... a manual tickbox exercise for now"; "Allow user to drag the
character rows to reposition them how they like"; "Morph 4 Odyle on each alt + 16 extra on the main and buy 4 odyle
from the shop on each alt and 16 extra that is server wide on the main"):
- **Weekly checklist** in Extras (now two tabs: Weekly checklist and Odyle; the window can be resized). One row per
  character, filled by itself from the character list the game sends when you log in or switch character (your
  characters on that server, with their server and level). One box per activity: Ascension Trial 3, Shugo event 9
  (rewards at 3, 6, 9), Transcendence 10 (3, 6, 10), Battlefield 3 wins, Daily Duty 5, Weekly commands 12, Abyss
  commands 20, Morph Odyle 4, Buy Odyle 4, Collect 30 Odyle (owner: "collect 30 odyle on each alt"; weekly assumed),
  supply requests (daily and weekly), Corridor Thursday and Saturday. Click
  adds one, right click takes one off; a box turns green when done, a green outline marks a reward step.
- Daily Duty, Weekly commands and Abyss commands are shared by your characters on a server (gold headings): one
  count, shown on each of them. Star one character per server as your main: its Morph and Buy Odyle go to 20.
- **Nightmare tickets** per character: set it to what you see in game; it then counts up 2 a day by itself (shown
  "~"), amber at 12, red at 14 (full: new tickets are lost).
- Counts clear by themselves at the reset: daily ones every day at 07:00 UTC, the rest on Wednesday at 07:00 UTC
  (times from player guides; not yet checked against the game). Drag a row to move it; hide a character with the x.
- Saved in its own file (`checklist.json` next to your settings), so updates keep it.
Checked: the character list read from the owner's two recordings (five characters, server and level right); the
table drawn from the real styles and looked at. Not checked live: clicking and dragging in the real window, a real
login filling the list, the reset times.
194 tests (8 new).
## v0.2.43 (2026-11-28)

Fixed (owner: "sometimes you seem to get a debuff pop up when there's no debuff on you, and also sometimes it counts
chanter mantra buffs as debuffs"):
- **Buffs from your side no longer show as debuffs.** A chanter's mantras (Undefeated Mantra, Sprint Mantra,
  Protection Circle, Power of the Storm) and a cleric's buffs (Light of Protection, Light of Regeneration, Earth
  Punishment) reach you as a "hit" with no damage in it. Since v0.2.42 any hit between you and a player made them
  "someone fighting you", so those buffs showed as debuffs. Now a player's skill on you only counts as fighting if it
  does damage. What you do to someone still counts (a miss too), and so does a monster's skill on you. Replayed on the
  owner's recordings: arena 102 tiles down to 0 (all mantras and cleric buffs), Odyle 134 down to 90 (Light of
  Protection, Light of Regeneration, Earth Punishment gone, monsters' debuffs kept), the 30-minute PvP recording the
  same 196 tiles as before.
186 tests (3 new).
## v0.2.42 (2026-11-27)

Added (owner: "Add Arena history, that autosaves into a separate tab, so after a version update I do not lose my
stats of the arena"):
- **Arena history.** Every arena match you finish is saved as it ends, in a file next to your settings, so updates
  and restarts keep it. History window > **Arena** tab: wins and losses overall and today, win rate, your last
  rating, and one row per match (result, opponents with profile links, 1v1 / 2v2, score, rating and change). Select
  deletes several at once. Matches from before this version were not saved anywhere, so the list starts now.

Fixed (owner: "ensure debuffs on you work properly and only on me as during the big siege I was seeing random
debuffs of a bunch of different people"):
- **Debuffs on you: only from someone fighting you.** Players on your side who were not in your group put their
  buffs on you (heals, protection), and Hawkeye took every effect from outside your group for a debuff. Now an
  effect counts only if its caster hit you, or you hit them, in the last 10 minutes. Checked on the owner's
  30-minute PvP recording: every real debuff on him (124) came from someone who had hit him or been hit by him
  first; replayed, it still shows the same 151 tiles.

Fixed (owner: "ensure defiance only works in arena and not in battlefield as I don't wanna see defiance for 12 other
people"):
- **Defiance in arena matches only.** A battlefield loads with the same message as an arena match. Hawkeye now tells
  them apart by how many players cast skills: more than 20 makes it a battlefield (the owner's 17 recorded 1v1
  matches saw 3 to 8, counting summons). Then no Defiance is shown, the arena view it switched on goes off, and its
  result does not count as an arena win or loss. Players not on the match list are never added any more. In a real
  arena match Defiance is now tracked whether or not PvP mode is on.

Fixed (owner: "timing of skills appearing 3-5 sec before the end does not work properly, the skill icons do not
appear, and the buffs should work the opposite, i.e 3-5 sec before it ends. Make it clear in the menu"):
- **Pop-up icons appear.** An icon set to pop up also needed a boss or dummy fight (or Always show), so in PvP and
  out of combat it never came. It now follows only its own timing: a cooldown icon comes up N seconds before the
  skill is ready, a buff icon N seconds before the buff runs out, and each hides 3 s after.
- **Clear in the menu.** Under each tracked skill a "Show" line: Always, 3 s, 5 s, 10 s, 15 s, followed by what it
  means ("only 3 s before it is ready", "only 5 s before the buff runs out"), with a fuller tooltip.

Changed (owner: "The settings menu is now very long, so split it into tabs"):
- **Settings in tabs:** General (look, window, meter, training dummy, status line), PvP (profile links, Theostone and
  debuff alerts, arena Defiance), Skill tracker, Streaming. The tab you were on stays picked while Hawkeye runs.
Rendered: Settings (Skill tracker and PvP tabs) and History > Arena drawn from the real styles and looked at.
183 tests (8 new).
## v0.2.41 (2026-11-27)

Fixed (owner: "in the arena mode some of the players are still not displaying profile correctly, there is no
link, because the server is seen as #xxxx"):
- **More arena opponents get a profile link.** Hawkeye knew 8 EU servers; it now knows 27. Two more were checked
  on real opponents' shugo.gg profiles (Bakarma, Marchutan). With those, all ten checked servers follow one rule:
  the global server number is the Korean one plus 300, same server. The rest were added from that rule, only where
  the Korean short name clearly matches a server shugo.gg lists for EU (Siel, Vaizel, Ariel, Fregion, Meslamtaeda,
  Hithanya, Nania, Daminu, Tiamat, Azphel, Ereshkigal, Beritra, Ulgorn, Odar, Kromede, Baba, Indnath). Servers
  that do not match yet (for example 2310, whose Korean name Hadeath is not an EU server) still show "#2310" with
  no link rather than a wrong one; the log now names opponents on them so they can be looked up and added.
175 tests.
## v0.2.40 (2026-11-27)

Added (owner: "can we add a minimise button next to X please"):
- **Minimise button** on the meter, between Settings and the X. The meter goes to the taskbar; click Hawkeye there
  to bring it back, in the same place. Hawkeye keeps running: tracker icons and alert boxes stay on screen. While
  minimised the meter is left off the stream page too. Checked on a test copy: minimised, restored, and the meter
  drew normally with the fight timer still running.
170 tests.
## v0.2.39 (2026-11-27)

Changed (owner: "can debuff on you be classified? instead of just debuff"):
- **Debuffs on you say what they are.** The game's general effects that have no name in the game data used to
  show as "Debuff" (or the wrong "HP Absorption effect"). They now show as **Stun**, **Root**, **Knockdown**,
  **Knockback**, **Blind**, **Slow** or **Silence**. Worked out from the owner's PvP and arena recordings: each
  message also names the skill that caused it (Shadowstrike, Poach, Doom Shield, Smoke Bomb...), and those skills'
  effects and lengths match (Poach roots for 2 s, Smoke Bomb blinds for 5 s). Silence is the one not fully certain.
  In the 30-minute PvP recording no tile says "Debuff" any more; 26 tiles now name the effect. Debuffs that have a
  skill name (Fire Mark, Ice Chain...) keep it.

Added (owner asked for a personal build of his own next to the public one):
- **Local add-ons.** A build made on one PC can add its own code (`Hawkeye.App/Services/LocalExtras.cs`,
  `ILocalExtra`): it gets every game message (`PacketDispatchService.Seen`) and may add a section to the bottom of
  the Extras window. Public builds have none, so nothing changes for anyone else. Builds made with the
  `LOCAL_BUILD` constant do not auto-update, because a release would replace them with the public build.
170 tests (4 new).

## v0.2.38 (2026-11-26)

Added (owner: "pop up meaning the skill tracker, so can configure that it only appears when x seconds left until
buff expires or cd almost ready. Debuff mode meaning if you have something negative on you, like blind, heal
reduction or whatever it shows it"; "GREATER HEALING POTION COOLDOWN CHECK"):
- **Pop-up tracker icons.** Each tracked skill has a new button next to Cooldown / Buff: "Always" (as before) or
  "At 3s", "At 5s", "At 10s", "At 15s". Then the icon only appears that many seconds before the cooldown is ready or
  the buff runs out, and stays 3 seconds after. While Settings is open every icon shows, to place them.
- **Debuffs on you.** Anything put on you by someone outside your group (an enemy player or a monster) shows in the
  Theostone box with its name, who did it and its time left, until it ends or you cleanse it (Settings > PvP >
  "Debuffs on you", on by default). Effects shorter than 1 second (knock-backs) are left out. The game's general
  effects that have no name in the game data (2 to 5 s, likely stuns and knock-downs) show as "Debuff". In the
  owner's 30-minute PvP recording this would have shown about 150 debuffs: Fire Mark, Defense Break, Ice Chain,
  curses, poisons. The box now holds 5 at once.
- **Potion cooldowns in the tracker.** Healing Potion and Superior Healing Potion (10 s, shared) and Life Potion and
  Superior Life Potion (30 s, shared) can be added to the tracker in Cooldown mode. The game sends no cooldown for
  potions, so the lengths were measured on the recordings: the shortest gap between two uses, across every player.
  The owner's "greater" healing potion is the Superior one (id 2020102). Potions have no icon in the game data, so
  their icon shows a letter.

Fixed (owner: "godstone when you proc it doesnt seem to show always when using non damage godstones"):
- **Debuff Theostones (Blind, Silence, Poison...) now show when they proc.** Their proc is a hit with no damage,
  which the damage reader refused, so nothing showed unless the debuff landed. And when it landed on an enemy, the
  buff reader took the wrong bytes for who cast it, so your own never counted as yours. Both fixed: all 96 such
  procs in the recordings now reach the box. The name of whoever put a Theostone debuff on you shows too now.
- Buff messages: who cast a buff is now read right (it read part of the time stamp, which is why it was always
  "161"), and refreshed buffs (0x382B) are read with their own layout. Buff mode still follows only the buff on you,
  as proven in game.
166 tests (13 new).

## v0.2.37 (2026-11-26)

Changed (owner: "can we also have CP shown in green and without the CP word, maybe also make the DPS number
standout a bit more, try bold or something"):
- Combat power after the name is green and just the number ("113k"), in all three looks and on the stream page.
- DPS is bold: Monolith and Aurora from light (300) to bold (700) and a touch bigger; Graphite's serif from 600 to
  700 and a touch bigger.

## v0.2.36 (2026-11-26)

Fixed (owner: "WHEN IM DOINg battlefield it tracks everyone's defiance - instead if pvp mode is off dont track
defiance"):
- **Enemy Defiance only with PvP mode on.** A battlefield loads with the same roster message as an arena match, so
  Hawkeye took it for one and added every player who cast Defiance (66 casts in the owner's first battlefield).
  Defiance is now tracked and the Defiance box shown only while you have PvP mode on: the World tab, or the Arena
  tab picked by hand. A match switching the meter to the arena view by itself no longer counts.
153 tests (2 new).

## v0.2.35 (2026-11-26)

Added (owner: "can you make it so it shows CP of a person next to the name when the dungeon loads?"):
- **Combat power on the meter.** Each row shows "CP 113k" right after the name (full number when you hover the row),
  in all three looks and on the stream page. The game sends combat power only for you and your group: the group
  list (0x9702) carries every member's, which the inherited decoder already read but never showed. Checked on 114
  real group lists: the owner's own entry matched his own combat power message exactly, and group members' numbers
  reached their meter rows. Other players (open world, arena opponents) have none, so their rows show no CP.
- Your own CP now follows 0x3656 (sent at zone loads and when it changes, e.g. a gear swap), not only the login
  record. Settings > Meter > Combat power (on) turns it off. Fights saved to history keep the CP they had.
151 tests (5 new).

## v0.2.34 (2026-11-25)

Added (owner: "a comparison mode when testing dps between two skills ... which is better at lvl 20 if can have only
one ... it needs to track the level of the skill, and also make the combat log detail resizable"):
- **Skill levels.** The game sends your whole skill list (0x5100) at login, at every teleport and zone change, and
  when you switch skill setups. Each skill has the level the game shows (learned + three bonuses), found in the
  owner's recordings and checked on all 59 lists in them. Hawkeye keeps the levels per class
  (`skill-levels.json`) and every fight saved to history now carries your level per skill. The arena sends 20 for
  every skill. Other players' levels are never sent.
- **Compare.** History > Fights > Compare: tick two or more fights, press Compare. The Compare window puts them
  side by side (A, B, C... oldest first): your DPS per fight and the difference against A, the best fight marked,
  then every skill with its DPS, share, level and specialisations in each fight. Skills whose level or
  specialisations differ are marked and listed. Click a fight to open its combat analysis.
- **Resizable windows.** The combat analysis, Compare and History windows resize from their right and bottom edges
  like the meter and remember their size. In the combat analysis everything below the header scrolls as one, both
  ways, and each skill shows your level.
146 tests (11 new).

## v0.2.33 (2026-11-23)

Added:
- Two more servers named for arena profile links, from opponents' real shugo.gg profiles: 1302 Nezekan and 2304
  Lumiel. Still unnamed: 1303, 1311, 1313 (shown as their number, no link).
135 tests (2 new).

## v0.2.32 (2026-11-23)

Fixed (owner: "something not right with servers, they are shown wrong for people I'm facing, like SIE is shown for
a Zikel player"):
- **The wrong server was read and named.** Two mistakes in 0.2.28 to 0.2.31: (1) the server came from inside the
  player's key, but the roster also gives the server after the name, and that one is where they play now: an
  opponent with 2318 in his key had 2302 after his name, and his shugo.gg profile (name and class) says Zikel;
  three Zikel opponents all read 2302 there. (2) Servers were named by the Korean server list (id - 300), which
  does not hold for global: 2302 is "SIE" there but Zikel on EU. Now the current server is read, and only servers
  checked on real profiles are named (Kaisinel 1304, Yustiel 1305, Israphel 2301, Zikel 2302, Triniel 2303,
  Ludra 2311); others show their number (e.g. #1311) and get no link.
133 tests (2 new).

## v0.2.31 (2026-11-23)

Fixed (owner: "Zikel server is not shown either"):
- **Zikel** (server 2318) now has profile links: an opponent's real shugo.gg profile shows it is Zikel on EU,
  though the Korean list calls 2318 "BAB". Servers checked on real profiles are now listed by their id.
- The arena list shows each opponent's server by name when known, else the game's code, else its number
  (e.g. "#1322"), so no server is blank; the log line `[ARENA] match` now gives each opponent's server id, to name
  new ones.
- Still unknown: 1311 (shown in game as TAH) and 1313 (PER).
131 tests (1 new).

## v0.2.30 (2026-11-23)

Fixed (owner: "just had a fight vs templar X and the meter didn't show any stats"):
- **An opponent with a one-letter name was not read.** The roster reader skipped names under 2 letters, so the
  arena view showed no opponent for a player called "X" (log: "match: 0 enemies"; the result still counted, lost
  0-3, 1924 to 1912). One letter is now allowed; the other checks (key shape, rating in range) keep out misreads.
  Replayed both recordings: one opponent per match as before.
130 tests (1 new).

## v0.2.29 (2026-11-23)

Fixed (owner: "STILL getting page not found from some opponents"):
- **Arena profile links never guess any more.** Opponents whose server Hawkeye could not name got a link to the
  server set in Settings (your own), so shugo.gg said page not found. Arena opponents now get a link only when their
  server's shugo.gg name is known; the list shows each opponent's server code next to their rating (e.g. TAH).
- Checked on shugo.gg: 1304 Kaisinel, 1305 Yustiel, 2301 Israphel, 2311 Ludra are right. "eu-tahabata" (TAH,
  1311) does not exist there, so it is dropped; PER (1313) and BAB (2318) are not named yet. Added Hithanya,
  Fregion and Munin (names shugo.gg uses that match the game's codes).
129 tests (2 new).

## v0.2.28 (2026-11-23)

Fixed (owner: "I just won an arena but it counts 0-5 lost"; "shugo gg also doesn't give the correct profile,
because the server is always different, see if you get their server from loading"):
- **A win counted as a loss 0-5.** Hawkeye found you in the arena roster by your name; after the update restart
  at 16:28 it did not know your name yet, so you were put on the enemy team and every kill counted for them (the
  match was a 3-2 win, 1876 to 1903). You are now found by your arena key, which the game sends as you enter the
  arena (0xE343) and again in the result; if only the result has it, the teams and score are redone then.
  Replayed both recordings with your name unknown: 3-0 win +25, 1-3 loss -27, 3-2 win +27.
- **shugo.gg profile links use each player's own server.** A player's key carries their server id, and on EU it is
  the Korean id in ServerMap plus 300 (1304 Kaisinel is the owner's, 1311 Tahabata showed in game as "TAH", 2301
  Israphel, 2303 Triniel). 18 EU servers named from shugo.gg's leaderboard; other regions still fall back to
  Settings > Enemy server. Also fixes PvP-mode kill links.

Changed (owner: "lose their defiance from the main window and just have it displayed on the draggable place; no
need for that text"):
- The Arena view no longer shows the Defiance rows (the Defiance box does that) or the waiting text; it shows the
  score, each opponent with their rating, and the session.
127 tests (7 new).

## v0.2.27 (2026-11-23)

Added (owner, after his first arena win with 0.2.26: "I wanna click on wins and see who they are same as in pvp
mode style. Also defiance ready/cd I want to drag it out like we do with godstones and be in same style, just a
defiance icon instead"):
- **Arena Wins / Losses are clickable:** the PvP list window opens on an Arena list with Wins and Losses tabs:
  time, class icon, opponent (profile link when the server is known), their rating, the score and your rating
  change.
- **Enemy Defiance box:** its own draggable, click-through window in the Theostone "Scope" style, the Defiance
  icon in the ring. One tile per enemy during a match: a full red ring and "Ready" while it can break your stun, a
  green ring running down with the seconds left while it is on cooldown. Placed and sized like the Theostone box
  (Settings open = dashed outline to drag; Settings > "Arena: enemy Defiance" on/off and size). Same spot on the
  stream page.
- The 0.2.26 live test: the owner's first win was recorded (3-0, 1845 to 1876); his opponent did not use Defiance.

## v0.2.26 (2026-11-23)

Added (owner: "an arena mode, something that will on load show your opponent ... and track when they use defiance,
so I know when it's on cooldown and I can use my stun skills"; "kinda like pvp mode that tracks your rank
wins/losses in a session"):
- **Arena view:** the PvP panel has two tabs, World and Arena. An arena match loading switches the meter to Arena
  on its own (and back to what you had when you leave the arena). It shows the score (kills, your team first),
  each opponent with their arena rating, and their **Defiance**: red "Ready" (it would break your stun), or a
  green bar counting down while it is on cooldown (stun now). The countdown uses the cooldown the game sends with
  their cast (51.3 s for the Sorcerer in the owner's match; 60 s if none is sent). Below: wins, losses and rating
  change this session, and your arena rating. The bin starts the session again. Same on the stream page.
- Read from the owner's recorded 1v1 (won 3-0, 1500 to 1525): roster 0xE319, kills 0xE325, result 0xE328,
  standings 0xE32A; Defiance from the cast 0x3802. Replayed through the new code: same score, the opponent's
  Defiance at 15:18:55 with its 51.3 s, the win and +25.
- Not yet: the opponent's CP and gear score (waiting for the numbers the game showed, to find them in the data);
  a saved arena history.
120 tests (6 new).

## v0.2.25 (2026-11-23)

Fixed (owner: "farming mobs on chanter now in abyss in pvp mode - it doesn't count the kills which is right, but
it should count the AP gain from mobs"):
- **AP on every character.** PvP mode found AP by the number at offset 6 of the item-count message (0x1AC7C1 on
  the owner's main). That is the item's own number and differs per character: on his Chanter it was 0x08E6C5, so
  no AP counted there at all (8,192 to 22,672 AP in 10 minutes of farming, none counted; not PvP kills either).
  AP is now found by its key at offset 14 (0x37703323), the same on both characters in all three recordings.
114 tests (1 new).

## v0.2.24 (2026-11-23)

Fixed (owner: "something is off, I logged onto a ranger, and damage training dummy nothing registers"):
- **The meter went blank for good after a character switch.** At 14:06 the game connection went quiet (the
  switch); Hawkeye went back to looking for it, and 4.5 minutes later a web connection (port 443) had shown the
  game's 3 detection bytes 5 times by chance, so Hawkeye locked onto it. Any traffic on the locked port kept the
  watchdog happy, so it never looked again, while the game was back on its usual port 13328. In every one of the
  owner's logs, the 26 locks on 13328 were real and the 2 on 443 / 80 were false.
  Now a port must show the bytes 5 times within 10 seconds (the game gives 40+ in 2), and a lock must read a real
  game keep-alive within 45 s, or Hawkeye drops it, skips that port for 5 minutes and looks again (log
  `[CAPTURE] port N sent no game message ... not the game`).
- **Reading the stream from the right place (inherited from RATmeter):** when it lost step, the reader searched
  for the game's sync bytes past the end of the data instead of inside it, so it re-synced on whatever chunk came
  next. It worked because the game's chunks mostly start on a message. Replaying 4 raw recordings: same messages
  after the fix, plus the 6 to 45 at the start that the old search threw away.
113 tests (3 new).

## v0.2.23 (2026-11-23)

Fixed (owner: "why is the meter not recording when I am dpsing the dummy anymore ... it used to capture dummies
before, but doesn't now", and three more found on the way):
- **Dummy fights after a restart next to the dummy.** A mob's type only comes in the message that makes it appear.
  Since the updater restarts Hawkeye mid-game (several times on 2026-11-23), Hawkeye came back next to a dummy it
  never saw appear, took it for trash, and the boss-only rule dropped every hit (last dummy fight saved
  2026-11-22 15:23; a boss fight at 12:14 on the 23rd was fine). Dummies are fixed NPCs that keep their entity id
  (all 7 in the owner's recordings had the same ids on the 21st and the 22nd), so Hawkeye now remembers every
  dummy it sees in `%AppData%\Hawkeye\known-dummies.json` and recognises it after a restart (log `[DUMMY] entity
  N is a dummy seen before`). Only dummies; an id that belongs to a known player is never taken for one.
  The owner's file was seeded with the 10 dummies from his recordings.
- Until then (or for a dummy never seen): walk away until it leaves your screen and come back, or change zone.
- **Several dummies:** the same cause made only the dummy that came into view after the restart count; hits on
  the others were dropped, so switching dummy did not move the number (owner: "it only records one and the
  number doesn't change if I choose a different one").
- **Other rangers' Marking Shot reset your tracker icon** (owner: "on the boss other rangers attack it with
  Marking Shot, it kept resetting the buff as if I got it ... it should count only my buffs"). Until Hawkeye
  knows which character is you it took a tracked buff from anyone, and in a crowd it never found out (several
  rangers cast the same skills at once, so no cast was clear evidence). Now, while you are unknown, a tracked
  buff counts only if YOUR cooldown for that skill starts within 4 s of it (the cooldown list holds only your
  skills) and only one player got it; each such match is also evidence of who you are, so a crowd no longer
  keeps you unknown. Once known, only buffs on you count, as before. (The buff message's caster field reads
  162 for everyone, so it cannot tell whose buff it is.)
- **Your name after a restart mid-game:** the meter said "Player_9377". Hawkeye now names you from your
  remembered characters: the one you played last with that class (log `[ME] named you ...`).
- **The meter could freeze:** at 11:49 one refresh failed ("Collection was modified": the player list was read
  while the game data changed it) and that stopped the meter's update loop for good. The lists are now safe to
  read from both sides, and a failed refresh skips one frame instead of ending the loop.
- **Boss deaths count per pull:** a wipe and re-pull now starts the deaths from zero (owner: "when a team wipes
  and restarts the boss, the deaths count continues instead of resetting"). They used to add up over every pull
  until the boss died.
- **Skill breakdown header:** scrolling the skill list in the fight details no longer shows the numbers through
  the Crit / Perf header row (its background was see-through in Monolith and Aurora).

Changed (owner: "can godstone alerts be a bit more stylish, not just a box but something minimalistic and uneven,
maybe our Hawkeye logo somewhere ... make a few options and let me choose"; he chose C "Scope" of four mock-ups):
- **Theostone alerts in the "Scope" style:** no box; the Hawkeye eye sits in a ring (cyan for yours, red for
  someone else's), and for a debuff the ring runs down like a clock; the name, the word in its rarity colour and
  the number trail off to the right over a fading shade. Same on screen, on the meter and on the stream page.
110 tests (9 new).

## v0.2.22 (2026-11-23)

Changed (owner: "instead of yours can it just say You, and can the name Damage/Silence etc be of a colour of
rarity? Green/Blue/Gold? Also if damage godstone crits or doubles, can that be represented also, i.e.
crit/crit double/double tags? something small"):
- Tiles say **YOU** instead of YOURS, and **the attacker's name** instead of ON YOU (owner: "instead of ON YOU
  make the person's name in there and save space on the other bit"); the bottom line no longer repeats it.
  ON YOU stays only when the name is not known.
- **The word is coloured by the stone's grade:** green Rare, blue Epic, gold Unique (from the skill id).
- **CRIT, DOUBLE or CRIT DOUBLE** in small orange letters on the tile's bottom line when the hit was one (a
  multi-hit keeps it if any hit was). From the damage message's own flags; in the owner's recording 67 of 147
  Theostone hits were crits, 13 doubles, 7 both, his own Traufnir's Courage included.
102 tests (2 new).

## v0.2.21 (2026-11-23)

Changed (owner: "instead of those big names, just call it Silence/Blind/Paralyze etc. Damage ones should be
Damage 1%, Damage 2% depending on the type. Instead of line message, a box that takes less space but taller,
like a button that appears. When using a pot it should disappear, so it should match the status effects"):
- **Theostone alerts are tiles now**, side by side: YOURS or ON YOU, what it does in a word, then the damage, or
  for a debuff its seconds left with a bar running down, and who it came from. Same on the meter and on stream.
- **Words instead of stone names:** Blind, Silence, Root, Stun, Paralyze, Slow, Attack Slow, Poison, Bleed.
  Damage stones say "Damage N%", N being their proc chance, which is what tells them apart (Fire 1%, Water 2%,
  Earth 5%, Wind 10%; their area versions 2%, 4%, 10%, 20%). Worked out from the skill id; checked against all
  51 stones in the public tables and the 4 debuffs in the owner's recording (Paralyze 3 s, Poison 20 s,
  Silence 4 s and 3 s, all matching).
- **Poison and Bleed** ticks add their damage to the tile; a potion ends it the moment the game says so
  (recording: the owner's potion cleansed a 20 s Poison at 9.4 s).
- **Your own debuff on an enemy** (if your stone is a Blind, Silence...) counts down on its tile until it ends on
  that enemy.
- Note from the recording: a debuff stone's hit comes first and does not mean the debuff landed (three Bleed hits
  and one Silence hit on the owner never became a debuff), so a hit alone stays a short tile.
100 tests (6 new: every published stone gets its word, Poison ticks and a real potion cleanse, your debuff on an
enemy, ticks never make their own tile, someone else's debuff stays hidden).

## v0.2.20 (2026-11-23)

Added (owner: "fetch my kofi link from salsa manga project and insert in the meter"):
- **Support button works:** the "Support (soon)" button at the bottom of Settings is now "Support"
  and opens the owner's Ko-fi page (https://ko-fi.com/X3N527KYCV) in the browser.

## v0.2.19 (2026-11-23)

Added (owner: "make Theostone pop out customizable and draggable ... make sure all of that is
capturable by the overlay"; "Theostones that do a negative debuff, like blind for 6 sec, should remain
as a popup until the effect is gone, either naturally or by potting it"):
- **Theostone alerts in their own box, anywhere on screen** (default). While Settings is open it
  shows a dashed outline with two sample alerts: drag it, the spot is saved. Click-through
  otherwise. Settings > PvP: where (Anywhere / On meter), size (S, M, L, XL), how long a proc
  alert stays (2, 3.5, 5 s).
- **Debuffs on you stay until they end:** a Theostone debuff (silence, blind...) shows its time
  left and a red bar running down, and goes the moment the game says it ended: ran out or cleansed
  (a potion). The hit that brought it merges into the same alert.
- **On stream:** streamer mode draws the alerts at the same spot (or over the meter), same look,
  same countdown.

How it was found (owner's PvP recording, 2026-11-21): a Theostone debuff on you is a buff message
(0x382A, type 19) with its duration and an instance number; the removal message 0x382C names that
instance: a 3 s debuff removed at 3.03 s (reason 0, ran out), a 20 s one at 9.4 s and a 4 s one
at 1.4 s (reason 7, cleansed). Hawkeye's buff reader used to drop these (not tracker skills).
94 tests (3 new, with the real messages: no names in them).

## v0.2.18 (2026-11-22)

Fixed (owner: "game sends updated rank details only once it has updated every hour, doesn't send it
after that when you open again"):
- **Rank remembered across restarts.** The game sends your ranking once per hourly update, so a
  Hawkeye restarted mid-hour (an update install, say) showed "Rank unknown" and opening Abyss Rank
  could not help. The last ranking is now kept per character (`pvp-totals.json`) and shown at start
  (the last character played until the game names you).
- **"Rank reached" says when it becomes official** ("official at 15:28") instead of asking you to
  open Abyss Rank, which sends nothing until the next update. After that time it asks again.
- 91 tests (1 new: the ranking survives a restart).

## v0.2.17 (2026-11-22)

Added (owner: "a subtle pop up when Theostone procs ... and same when it procs on me"):
- **Theostone alerts:** a small strip over the top of the meter for 3.5 s. "THEOSTONE Tassin's
  Command 12.4K" when yours procs; a red "HIT BY Mahisha's Wrath from Bravo 8.1K" when someone's hits
  you. A multi-hit proc is one alert ("x2"); at most 3 at once. Settings > PvP: two switches, both on.
  Procs are ordinary damage hits with a Theostone skill code; in the owner's recorded PvP session his
  own procced 10 times and enemies' hit him 16 times (12 different stones). Damage-free Theostones
  (pure buffs, if any) do not alert.

Changed (owner: "have the line always there"):
- **Rank line always shown in PvP mode.** No ranking yet: "Rank unknown | open Abyss Rank". After
  the hourly recalculation: "Ranger rank 78 | open Abyss Rank" (points to the next rank move to the
  hover). Your points passed the one above since the ranking came: "Ranger rank 77 reached | open
  Abyss Rank", in the accent colour.
- 90 tests (4 new). The update installer test failed once more straight after a build (copy slower
  than its wait) and passed on the rerun.

## v0.2.16 (2026-11-22)

Added (owner: "xx rank points until next rank, display current rank"):
- **Rank line in the PvP panel:** your class rank and the rank points still needed to pass the
  player above, e.g. "Ranger rank 78" and "21 RP to 77". It moves with every kill and death. When
  your live points already beat the one above it says "(next 77)" and aims at the next one. Hover
  for overall rank, lifetime kills / deaths / assists and when ranks update next. Also on the
  stream page.
- **First kill exact:** the AP you logged in with is read from the login inventory, the rank
  points from your ranking line, so the first kill after logging in counts exactly. The remembered
  totals from v0.2.14 stay as the fallback (Hawkeye started after logging in).
- A different character starts its totals and ranking over.
- **Fight history keeps 100 fights** (was 50; owner asked). Kept-forever fights are unchanged.
- **Updates found while Hawkeye is open:** it now checks every 30 minutes (was every 6 hours), and
  a newer release replaces one already downloaded but not installed yet (owner asked).
- **History > PvP > Select:** tick sessions (or Tick all) and delete them together, for clearing
  test sessions. The ✕ on each row still deletes one.

How it was found (recorded login, 2026-11-22, checked against the owner's screen): the game sends
your ranking line (0x8D57: rank, rank points, lifetime K/D/A as text, server, next update time) for
the overall and the class ranking, and the whole class top 500 (0x8D55) about 30 s after loading
in. Every row and the owner's own numbers matched (row 78 = him, 5,008,920 points, 1459 / 947 /
1730). The login inventory (0x5611) files AP under a key, not an item id; the AP change message
carries the same key right before the count, so the first AP change finds the login total.
Checked across the 13:28 update (recording to 13:56): the game does NOT resend the ranking by itself.
It comes at login and when you open the ranking window (confirmed: opening the PvP ranking sent the
class top 500 and both of your lines, with your new rank and points). So once the hourly update time passes, the
rank line dims and its hover says to open the PvP ranking in game to refresh it. Dungeon and boss rankings use the same messages and are skipped.
86 tests (9 new, made-up names).

## v0.2.15 (2026-11-21)

Added:
- Skill tracker: a tick box per tracked skill. Unticked skills keep their place, mode and icon
  position but show no icon and run no timers (for playing another character without deleting them).
  Older settings files load with every skill ticked. 77 tests.

Checked: the game does not send the AP or rank gained per kill (8 kills, 4 deaths searched within a
second: no gain amount in any message). It sends only new totals; the game's own "+X AP" is worked out
from the total it got at login. Next: record a login to read those totals.

## v0.2.14 (2026-11-21)

Fixed / added (owner, in PvP):
- **First kill after starting Hawkeye now counts.** Your AP and rank totals are remembered per character
  (`%AppData%\Hawkeye\pvp-totals.json`); the first change compares with them. A remembered total is only
  trusted for a jump one kill can explain (up to 12,000 AP, -1,000 to +25,000 rank); anything bigger was
  earned while Hawkeye was closed and is not counted.
- **Profile links for every kill:** a kill made before Hawkeye had seen the enemy server got no link
  (a player called Ullr). Earlier rows now get the server once it is learned; else the Enemy server
  setting is used.
- **Profile popup on stream:** streamer mode now mirrors it too (the page, without its header bar).
- **Side strip on a short meter:** buttons that do not fit fold behind a small chevron; clicking it
  grows the window to show them all, clicking again folds them.
- 76 tests.

## v0.2.13 (2026-11-21)

Added (PvP mode, owner's asks):
- **End session** button under the PvP numbers: saves the session (kills, deaths, assists, AP, rank
  points, and who each one was about) to the new **PvP** tab in History, then starts a fresh count.
  Saved in `%AppData%\Hawkeye\pvp-sessions.json`, kept until you delete a session.
- Kills, deaths and assists are clickable, live and in saved sessions: a PvP window lists who it was
  (time, class icon when they used a skill in view, name, legion for killers, combat power when known).
- **Profile** opens a player's shugo.gg page in a popup inside the overlay, with Open in browser.
  The game sends server ids, not names. Built in, confirmed on shugo.gg: 1304 = Kaisinel EU,
  2303 = Triniel EU (same ids for every player). For anyone else: Settings > PvP > Enemy server
  ("Triniel EU", "Siel NA East", ...); everyone in a PvP list is an enemy, so that one is enough.
- Death messages now keep the killer's server id; victims of your kills and assists get the enemy
  server learned from enemy killers.

Not yet: other players' combat power (their announcements are laid out differently; yours reads
right, it follows the gear you wear). 63 tests.

## v0.2.12 (2026-11-21)

Fixed (PvP mode, from the owner's live session):
- Mob kills no longer count as kills. Abyss mobs name you as killer and give AP too; a kill now needs
  a victim the game announced as a player. In the session: 39 player kills, 35 mobs, cleanly split.
- Assists: an AP rise now belongs to the latest kill just before it (the game sends AP about 0.1 s
  after the death). The old rule hid an assist that came 0.4 s after the owner's own kill.
- Replay of 19:41 to 19:49: 13 kills, 4 deaths, 2 assists, 19 mob kills ignored.

Known gap: the first AP and rank change after starting Hawkeye mid-session is not counted (the game
sends totals only when they change). Your rank total is also in the 0x3633 "you" message, sent at every
respawn; not used yet until checked on another character.

## v0.2.11 (2026-11-21)

Fixed:
- 0.2.9 and 0.2.10 started with no meter window, every time (I15): the new PvP tracker had two
  constructors and the app could not pick one. Now one, with a test that builds it the way the app
  does. Checked by starting the packaged exe before release.

## v0.2.10 (2026-11-21)

- Added a 3 s wait before an updated copy restarts, against a suspected WebView2 timing race. That
  diagnosis was wrong (I14); the real fault was I15. The wait is harmless and stays.

## v0.2.9 (2026-11-21)

Added:
- **PvP mode** (crossed swords on the left strip): kills, deaths and assists, AP gained and rank points
  gained since you switched it on; the bin starts the count again. Shows on stream too.
  Found live with the owner in PvP calling out his numbers, and every number matched to the point:
  kills and deaths come from the death message (0x8D04 carries victim and killer), AP is an item
  count (0x561B, item 0x1AC7C1), rank points a total (0xE273). Two kills (+5600/+2200 RP,
  +3780/+2100 AP), three deaths (-280 RP each) and a +8800 RP / +5250 AP kill all replayed exactly.
- Assists are inferred: an enemy killed by someone else and your AP rising within 3 s. Not yet
  confirmed against a called-out assist.
- 4 new tests (57 total), built from the session's real messages with names replaced.

## v0.2.8 (2026-11-21)

- After the updater installs a new version, the bottom line says "Updated to x.y.z" for a minute.
  (Released together with 0.2.7 as the owner's first end-to-end update test: 0.2.7 -> 0.2.8.)

## v0.2.7 (2026-11-21)

Added:
- **Clear button** (third button on the left strip): closes any fight in progress (saved to History
  first) and blanks the meter until your next boss or dummy fight.
- **Auto-update from GitHub.** At start and every 6 hours Hawkeye checks the latest release; if it is
  newer it downloads the zip that matches this copy (full or small) and unpacks it in
  %LocalAppData%\Hawkeye\updates. "Update x.y.z ready" then shows on the bottom line: click it to
  restart into the new version, or close Hawkeye and it installs on exit. Settings, History and Odyle
  (in %AppData%) are never touched. Switch: Settings > Auto-update. Off in Debug builds.
- 8 new tests (53 total), including one that runs the real install script against temporary folders.

Fixed before release:
- The install script's "wait for Hawkeye to exit" used plain `find`, which resolved to Git's find.exe
  in testing, so it copied without waiting. All Windows tools are now called by their System32 path
  (I13).

## v0.2.6 (2026-11-21)

First public release on GitHub (Releases page): a full zip with .NET included and a small one.
- Fix: Odyle list could freeze (deadlock between saving and storing a reading); found when the
  test run hung before any release.
- README and the zip's READ ME FIRST rewritten in plain words; the read-me now lives in
  `packaging/` and every package uses it.

## v0.2.5 (2026-11-21)

- **Odyle refills counted automatically.** The game adds +15 to current Odyle (up to 840) on a
  global timer every 3 hours (anchor 16:00 UTC, from the owner's countdowns; confirmed by AltB
  250 -> 265 across the 16:00 refill). Extras now adds those refills to each character since its
  last reading, shown as "~265" (dimmed) until a login confirms it; verified numbers show plain.
  "next +15 in ..." at the top of the list.
- Extras note shortened to: "Log in with each alt to get its latest verified Odyle. Current values
  may not be fully accurate."
- 3 new tests (45 total).
- **Fix: a fight could be lost from History when closing Hawkeye.** History and the Odyle list are
  written in the background; Hawkeye now waits for those writes before exiting. Found by GitHub's
  test run (slower machine: 23 of 50 history files written when the test looked).

## v0.2.4 (2026-11-21)

- **Monolith tighter** (owner: "taking a bit too much space ... the goal is minimalism"): rows
  21 px (were 26), thinner well, tighter header and bottom line; about a fifth shorter.
- **Monolith bars:** the hairline under each name is gone; each row now has a soft tone-on-tone
  band that grows with damage, yours a faint matte cyan with a soft edge.

## v0.2.3 (2026-11-21)

- **Monolith made matte and layered** (owner: "more matte ... layering to make it more human", with
  the Korathia combat-card lessons as the reference): warm charcoal with a faint grain instead of
  cold glass, a soft light from the logo corner, the rows sunk into a recessed well (a frame within
  the frame), a soft rim and fading halo instead of hard hairline boxes, warm whites, a matte cyan,
  and your line glowing gently instead of neon. Settings, History, Extras and the breakdown share
  the same surface in Monolith.
- **Class icons in Extras:** each character's class is filled in as soon as Hawkeye knows it.

## v0.2.2 (2026-11-21)

- Timer a little smaller in every look and never italic (a fight from history is just dimmed).
- Graphite & Vermilion: total damage brighter still.

## v0.2.1 (2026-11-21)

- Total damage easier to read in all three looks (was too faint in Monolith).
- Class icons keep their colours in every look (Monolith and Graphite had greyed them).

## v0.2.0 (2026-11-21)

New look, chosen by the owner from two rounds of mock-ups (11 designs):
- **Three looks, switchable in Settings > Look:**
  - **Monolith** (default): a black glass slab, bars reduced to a hairline under each name (yours
    glows cyan), big thin numerals; the breakdown opens with one huge DPS figure.
  - **Aurora**: deep glass, bars fading in to a glowing edge, a slow light drifting along the top.
  - **Graphite & Vermilion**: charcoal, hairline rules, a vermilion accent, serif numerals.
  The look covers the meter, the breakdown, Settings, History and Extras, and the stream page.
- **Death marker** is a plain skull (no crossbones).
- **Version** now sits at the end of the bottom line, always inside the frame.
- **RAM** shown as a percentage (exact GB on hover).
- Built so the meter and the stream share one stylesheet (`wwwroot/css/meter.css`); the old
  "Classic" style is gone.

## v0.1.12 (2026-11-21)

Added:
- **Odyle follows spending live.** Looting a cube (40 single, 80 double) makes the game send a
  one-counter update (`0x610C`); Hawkeye now reads it, so the Extras list stays right while you
  play, not only at login. Proven on the owner's double loot: cleric 760 (+40) became 680 (+40),
  exactly what the update carried. Other counters use the same update, so it only counts when the
  entry carries Odyle's own key (learned from the login message).
- 4 new tests (42 total) with the real update.

## v0.1.11 (2026-11-21)

Changed (owner: "more stylish and elegant"):
- **Boss name** in Palatino small caps, soft shadow instead of the hard outline (option A of three
  shown; B Constantia and C thin spaced capitals are one CSS block away).
- **DPS** calmer: no backing box, no heavy outline, medium weight, smaller "/s"; pale mint on your
  own green bar so it stays readable. Same on the stream page.

## v0.1.10 (2026-11-21)

Changed (owner: "buttons a bit cramped at the heading"):
- **History and Extras** moved out of the header into a slim vertical strip down the left side,
  under the logo; the version label sits just under the logo. Header: boss name, timer, Settings,
  Close (and START/STOP in dummy Start/Stop mode).
- **Boss name** bigger (15 px, bold) in blood red, one line ("..." if too long; full name on hover).
- **Total damage** set apart from the DPS.
- **DPS** on a dark backing with a heavy black outline, readable on the green "you" bar.
- Same look on the stream page.

## v0.1.9 (2026-11-21)

Fixed:
- **History and Extras never showed on stream; closed windows kept running (I12).** Closing a
  Hawkeye window left the page inside it running (closed analysis windows refreshed themselves
  every second into nothing: about 2,000 logged errors). A window closing while its picture was
  being taken stalled streamer mode's picture loop for good, so windows opened later never reached
  the stream. Pages now shut down with their window, and each picture has a 1 s limit. Proven in a
  test harness (0 errors after closing).

## v0.1.8 (2026-11-21)

Fixed:
- **Stream showed none of Hawkeye's windows, and still no breakdown after updating.** Two causes:
  OBS keeps the page it first loaded, so after an update it kept running the old stream page; and
  only the combat analysis had ever been rebuilt for the stream. Now:
  - the stream page reloads itself whenever Hawkeye restarts or updates (a per-run id in `/state`);
  - every open Hawkeye window (Settings, History, Extras, combat analysis) is shown on stream as a
    live picture taken about 4 times a second, exactly as on screen, scroll position included.
    Replaces the hand-built analysis panel. Switch: "Hawkeye windows on stream" (on).
  - Layering as on screen: windows above the meter, skill icons above everything.
- Window pictures proven with an off-screen test window; not yet seen in OBS.

## v0.1.7 (2026-11-21)

Added:
- **Odyle on every character.** Hawkeye reads Odyle from the game when you log into or switch to a
  character (message `0x610B`, found and confirmed on four of the owner's characters: 760 (+40),
  250 (+345), 480 (+295), 60 (+360), all exact) and remembers it per character in
  `%AppData%\Hawkeye\characters.json`.
- **Extras window** (new four-squares button on the meter): each character's Odyle as
  "current (+pool) / 840" with a bar and "verified ... ago", the one you are on highlighted.
- Not possible: showing it on the game's Change Character window itself; opening that window sends
  nothing over the network, so Hawkeye cannot know it is open.
- Next: estimate alts' pool between logins from the global refill timer once its interval is known.
- 5 new tests (37 total) using the real messages.

## v0.1.6 (2026-11-21)

Added:
- **Streamer mode** (Settings > Streamer mode, off by default). Hawkeye serves a page at
  `http://localhost:7777/` (this PC only) for an OBS **Browser Source**: the meter and the skill
  icons, drawn where they are on your screen, in the same style, with real transparency, live
  countdowns and icons that come and go with fights. One source instead of a Window Capture per
  window, and no black corners. Settings shows the link (Copy button), whether it is running, the
  three OBS steps, and switches for meter / icons on stream. Port in settings.json
  (`StreamerPort`) if 7777 is taken.
- **Combat analysis on stream** (v0.1.6, owner request): while the breakdown window is open on your
  screen, the stream shows it too, same place and look, live; it goes when you close it. Switch
  "Breakdown on stream" (on).
- The stream page was checked in a headless browser against test data (transparent background,
  meter, cooldown sweep, buff up/down, ending colours). Not yet seen inside OBS.

## v0.1.5 (2026-11-21)

Added:
- **Combat analysis window.** Click any player on the meter. Laid out like the game's own Combat
  Analysis: battle time, DPS, total damage; hits, critical, perfect, double, multi-hit, front,
  back, parry (count and %), share of the fight, deaths; then every skill with HIT, CRI, PERF,
  DOUB, FRNT, BACK, MULT, PARR, DPS, AVG, MAX and total damage (%), with a bar behind the name.
  Tabs switch between the players in the fight. A running fight refreshes every second.
  Not shown, because Hawkeye cannot read them yet: accuracy, block, invincible, endurance,
  regeneration, heal.
- **History.** The last 50 fights you took part in are saved when they end (idle, new pull, STOP on
  a dummy run, or closing Hawkeye), with their full breakdown, in `%AppData%\Hawkeye\history\`.
  The clock button on the meter opens the list; click a fight to open its analysis. The star keeps a
  fight forever (`history\saved\`, never deleted by Hawkeye), for comparing a great run later.

Changed:
- **Someone else's fight never replaces yours.** Once Hawkeye knows who you are, the meter only
  switches to fights you are in. Between fights it shows your last fight from history (timer in
  grey italics). Fixes "someone else started on the dummy and my number got overwritten".
- Clicking a row opens its breakdown; holding and moving still drags the meter.
- 5 new tests (31 total).

## v0.1.4 (2026-11-21)

Fixed:
- **Deadshot's clock sweep went wrong when another skill cut its cooldown.** Every cooldown update
  from the game restarted the timer from full with the new time left, so a 1 s cut made the sweep
  jump back to the start of a shorter cooldown. Now a running cooldown keeps its full length and
  only the time left moves, so the sweep jumps forward by the second that was cut. The full length
  is taken from the game's first update after the cast (the cast message only knows the base
  cooldown: 16.75 s for Deadshot, about 15.7 s in practice with gear). If that update arrives before
  the cast message, the cast no longer overwrites it.
- **Countdown hard to read on bright icons** (Marking Shot: white number on a white icon). The
  number now has a solid black outline like the game's own timers, not a soft shadow.

Changed:
- **DPS as "138k/s"** instead of "137,985/s" ("9.8k" under 10k, "1.24M" from a million).
- **Fight total and total deaths line removed** (took space). Each player's total damage and
  skull/deaths stay, behind their switches.
- **Meter fits your group** (new switch "Fit height to group", on by default): the window makes
  room for everyone in your group, up to 5 rows, and follows it by itself (group size from the
  party message, or the rows on the meter if more). Only the width is dragged by hand then; switch
  it off to size the window yourself.
- 3 new tests (26 total).
- **Version shown** small beside the logo on the meter, and in the Settings title and footer (read
  from the build, so it is always right).
- **Own GitHub repo:** https://github.com/simbariya/hawkeye (public, standalone; branch `main`).

## v0.1.3 (2026-11-21)

Fixed:
- **Marking Shot sometimes did not renew on recast (I11).** The log showed 8 recasts in a row
  (00:48:58 to 00:50:01) where the game sent no buff message Hawkeye could read, then they came
  back. Every other recast was followed by a 15 s buff. Root cause of the gap not yet known: buff
  messages that do not fit the expected layout are dropped silently. Fix now: when you cast a
  skill whose buff Hawkeye has seen on you, the buff icon restarts at that buff's last length; the
  real buff message, when it comes, restarts it with the exact value. Plus `[BUFF-SKIP]` log lines
  (raw bytes) for any dropped buff message holding a tracked skill id, and `[BUFF]` lines with the
  message type for tracked buffs, so the next session shows the variant.

Changed:
- **Countdown shows whole seconds** ("8", "7"...) and one decimal only in the last 2 seconds.
- **Status line moved to the bottom** of the meter.
- **Meter a little smaller:** rows 20 px (were 22), names and DPS 13.5 px (were 15), smaller
  header, buttons, summary and logo (40 px, was 46).
- **No scrollbar on the meter** (the rows still scroll with the mouse wheel). Settings has a thin
  dark scrollbar instead of the Windows one.
- 1 new test (23 total).

## v0.1.2 (2026-11-21)

The owner's second session: buffs and the crash fix confirmed working in game ("those work just
fine"). New report: the meter jumped between fight timers and showed another ranger as "you".

Fixed:
- **Another ranger became "you", and the timer jumped between fights (I10).** Caused by v0.1.1's
  "work out who you are" rule. The log showed Hawkeye knew you correctly from the login message,
  then switched "you" between you and two other rangers 12 times. The rule assumed the server only
  sends your cooldown list after you cast. In fact it re-sends the whole list regularly (with
  "0 ms left" for ready skills), so another ranger casting a skill you also have looked like proof.
  Because the meter follows "your" fight, it jumped to whatever that ranger was hitting. The same
  bug fed their 15 s Marking Shot buffs into your icon (yours lasts 10 s), so the icon restarted on
  their casts and looked like a cooldown. Fix:
  - what the server says about who you are is final; a guess never overrides it;
  - a guess only happens when the server has not said, and needs two of your casts that each START
    a cooldown (ready to counting), with no rival close behind;
  - when the server names you later, nobody else stays marked as you.
- **The meter sticks to your fight.** It follows the target you hit most recently for as long as
  that fight is open. Before, 5 s without a hit from you handed it to the busiest fight nearby.
- **Timed dummy runs:** hits after the time limit no longer count (one stray hit used to slip in),
  and the result stays on screen while you keep hitting. A new run starts when you hit again after
  a 10 s pause. Before, the result was wiped 10 s after the limit even if you never paused.

Added:
- **Ping stands out**, bigger and coloured: bright green under 30 ms, yellow up to 100 ms, red above.
- **FPS "run as admin" is clickable**: it restarts Hawkeye as administrator (one Windows prompt).
- **Total damage** switch (Settings > Meter, off by default): each player's total beside their DPS,
  plus the fight's total.
- **Deaths** switch (on by default): a red skull and count on each player who died on this boss,
  added up over every pull (wipes included) until the boss is killed; the fight's total deaths too.
- **Training dummy** section in Settings:
  - **Timed** mode with a 1, 2 or 3 minute run (replaces the fixed one minute);
  - **Start/Stop** mode: a START button on the meter clears the dummy numbers and counts from your
    next hit; STOP freezes the numbers. Only your hit starts a run; pauses never end it.
- **New frame**: the logo is cut out of its square and sits over the panel's top-left corner, as in
  the owner's reference; slight top shading and a drop shadow; status line spread across the width.
- **No resize grip.** Resize from the right edge, the bottom edge or the bottom-right corner.
- **Skill tracker icons only show in a boss or dummy fight** (new default): they appear on the first
  hit and hide 15 s after the last one, and after a dummy run is stopped. They always show while
  Settings is open. New switch Settings > Skill tracker > "Always show" (`TrackerAlwaysVisible`).
- **Credits footer in Settings**: "Hawkeye by Simba", a Twitch button (twitch.tv/drake22x) and a
  Support button placeholder. Fill `Branding.SupportUrl` with the Ko-fi link to switch it on.
  Also in the README.
- **Shareable zip** (`Hawkeye-0.1.2-win-x64.zip`, outside the repo in `..\release\`): .NET bundled,
  with a plain "READ ME FIRST.txt" for a friend and the GPL licence. Recipe in
  `hawkeye-build-and-run` section 4.
- 13 new tests (22 total): the I10 bug, deaths across pulls, the sticky meter, both dummy modes,
  when a boss fight counts as on.

Not yet proven in the real app: resizing from the edges, the restart as administrator, deaths in a
real wipe.

## v0.1.1 (2026-11-20)

The owner's first real session: two crashes, and Marking Shot's buff icon never lit up.

Fixed:
- **Hawkeye crashed (twice in a session).** Root cause: the Settings close button lives inside the
  window's own web view. Closing the window in the click destroyed the web view while the page was
  still handling that click; the redraw that follows then hit the destroyed control and the error
  killed the process. Same risk on the meter's close button. Fix: both now close AFTER the click
  finishes. Plus a safety net: any unexpected UI error is logged at ERR and Hawkeye keeps running.
  Reproduced in a harness: old close = 3 x "CoreWebView2 members cannot be accessed after the
  WebView2 control is disposed"; new close = 0 errors (I8).
- **Marking Shot (Buff mode) never counted down.** Root cause (most likely, not yet confirmed in
  game): Hawkeye only learns which character is you from the login/zone message. Started
  mid-session it never saw it, so every buff looked like someone else's and was dropped. Your casts
  were dropped the same way. Fix: Hawkeye now works out who you are from your own casts (a cast
  followed within 2 s by the server's cooldown update for that skill can only be yours), and until
  it knows, a buff for a TRACKED skill is shown from anyone rather than ignored (I9).

Added:
- **Tracker evidence in the log** (`%AppData%\Hawkeye\logs`): `[ME]` when you are identified,
  `[TRACK]` for every cast, cooldown update and buff of a tracked skill (with who, on whom, how long),
  `[SEEN]` for every buff you cast, with its id. If an icon still does nothing, these lines show why.
- 5 new tests for the identification and buff rules (10 total).

## v0.1.0 (2026-11-20)

First version. Forked from RATmeter v1.11.7 (GPL-3.0), renamed Hawkeye, cut down to the meter and
a skill tracker, and restyled to the owner's reference screenshot.

Added:
- **Skill tracker.** Each tracked skill is its own small, square, always-on-top icon. While
  Settings is open you drag the icons anywhere; when Settings closes they lock and become
  click-through. Each skill is tracked as either:
  - **Cooldown**: bright when ready, dark clock sweep and countdown while cooling, yellow for the
    last 2 s, short orange flash when ready again.
  - **Buff**: bright with a green frame, countdown and a time-left bar while up, yellow for the last
    3 s, dimmed with a pulsing red frame when it has run out (time to reapply). Counts buffs on you
    and effects you put on others (e.g. a mark on the boss).
  "Test timers" in Settings fakes a timer on every icon to check the look without fighting.
  Lives in `Hawkeye.App/Views/TrackerIconWindow.cs` and `Services/Windowing/OverlayManager.cs`.
- **Status line** under the meter header: ping (from the game's own server-time message), game FPS
  (Windows' frame events for `AION2.exe`, needs administrator), system CPU and RAM. Each one has
  its own switch in Settings. `Hawkeye.App/Services/SystemStatsService.cs`.
- **New settings file** `%AppData%\Hawkeye\settings.json` (`Hawkeye.Engine/Settings/`). Saved
  through a temp file so a crash mid-save cannot corrupt it; a corrupt file falls back to defaults.
- **Hawkeye logo and app icon**: option 2 (crosshair eye) of six gpt-image-2 concepts generated in
  one image ($0.165). Master at `branding/hawkeye-logo.png`.

Changed:
- **The meter look** now follows the owner's screenshot: square panel `#21232E` with a tan border,
  logo, grey bold target name and timer, 22 px bars with 6 px gaps, orange `#DE893A` bars with a
  lighter edge, teal `#3FB292` for you, class icon inside the bar, outlined white name, exact DPS
  in outlined green `#58FF77` ("137,985/s"). Bars are relative to the top player.
- **Settings** cut to: opacity, the four status-line switches, and the tracker (on/off, icon size,
  tracked skills with a Cooldown/Buff switch each, add by name, Test timers).
- Logs moved to `%AppData%\Hawkeye\logs`, kept 7 days.
- All names, namespaces, window titles and the .exe are Hawkeye now. `LICENSE` keeps the original
  copyright line and the README credits RATmeter, as GPL-3.0 requires.

Removed (see `PARKED IDEAS.md`):
- Combat history and its SQLite database, player details window, stat efficiency calculator,
  auto-updater and update checker (it pointed at the upstream releases), the What's New window,
  the old buff overlay bar, the old Standard and Compact layouts and the layout picker, the
  show/hide hotkey, nickname hiding, class colours, row size.

Fixed:
- **An icon that existed before Settings opened could not be dragged** (the owner reported it on
  Deadshot). Root cause: icons and Settings are all always-on-top windows, and among those the most
  recently activated one is drawn on top. Deadshot's default spot was under where Settings opens,
  so Settings covered it. Icons added while Settings was already open were created later and sat on
  top, which is why only the older one failed. Fix: entering edit mode lifts every icon above all
  other windows without taking focus, and clicking into Settings lifts them again. Proven in the
  harness: before, "icon above settings = False"; after, "True" (`hawkeye-failure-archaeology` I1).
- **Adding a cooldown skill closed the wrong picker** (upstream bug): it reset the buff picker's
  flag instead of the cooldown picker's. Gone with the settings rewrite.
- **Status line items ran together** ("18 ms FPS admin CPU 34%"). Root cause: the items were joined
  with runs of spaces, which HTML collapses to one. Fix: each item is its own element with a 12 px gap.
