# SYSTEMS - WHAT EACH DOES

Every live system in Hawkeye: what it does, which settings drive it, which files own it.
As of v0.1.2, 2026-11-21. Update a system's section IN THE SAME COMMIT as any change to how it works.

Settings live in `%AppData%\Hawkeye\settings.json`, shape defined in
`Hawkeye.Engine/Settings/HawkeyeSettings.cs`. Change them in code only through
`ISettingsService.Update(...)`, which saves and raises `Changed`.

## 1. Capture (finding and reading the game's traffic)

- **Does:** opens every network adapter through Npcap, watches for the game's regular heartbeat
  bytes, picks the adapter and port where they appear (prefers loopback, so VPNs and ping reducers
  work), then captures only server-to-you TCP on that port. Re-detects if the heartbeat stops for
  60 s. Since v0.2.24 a port must show the bytes 5 times within 10 s to win, and a lock must read a real
  game keep-alive (11-byte `0E 00 36` message, in step) within 45 s, or the port is dropped and skipped
  for 5 minutes (a web connection on port 443 won a lock on 2026-11-23 and kept the meter blank).
- **Settings:** none in the UI. `RecordPackets` (file only) also saves the raw stream to `%AppData%\Hawkeye\PacketLogs\`.
- **Files:** `Hawkeye.Engine/PacketCapture/CaptureDevice.cs`, `TcpStreamBuffer.cs`,
  `PacketAccumulator.cs`, `FilePacketWriter.cs`; replay: `FilePacketCaptureDevice.cs`.
- **Known weakness (inherited):** heavy fights log many `[TCP GAP]` warnings (missed segments),
  which can drop hits. Not yet measured in Hawkeye.

## 2. Decoding (bytes to game events)

- **Does:** splits the stream into messages (varint length, 2-byte opcode), unpacks LZ4 bundles
  (opcode `FF FF`), and routes each opcode to its processor. Processor list and message layouts:
  `hawkeye-protocol-and-captures`.
- **Files:** `Hawkeye.Engine/PacketProcessing/` (`PacketProcessor.cs`, `Routing/PacketOpcodes.cs`,
  `Processors/*.cs`, `Shared/PacketReader.cs`).
- **Damage message failures (inherited, fixed in v0.2.74):** the "Error processing packet for opcode 0x3804" in every
  log were switch-4 multi-hits (mask `0x24`) read from the wrong byte and thrown away, about 4% of all class-skill
  damage (3.4% of the owner's on 12-21/22, Deadshot and Drill Dart most). Read right since; a boss fight's hits + ticks
  now come to 100.3% of the HP it lost. Layout in `hawkeye-protocol-and-captures`.

## 3. Combat sessions (who did how much to what)

- **Does:** keeps one fight per target, picks the active target, attributes pet and summon damage
  to the owner, counts deaths, computes per-player damage, DPS and share.
- **Which fights count:** only mobs flagged as a boss (1,344) or a training dummy (164) in
  `mobs.json`. Trash mobs never open a fight. A boss added by a game patch and missing from
  `mobs.json` is NOT counted until the file is updated.
- **Which fight is shown:** the one you hit most recently, for as long as it is open (sticky, v0.1.2).
  Only when you have hit nothing open does it show the busiest fight.
- **Deaths:** counted per boss type (mob code) for players who hit that boss, this pull: a new fight on it (HP
  reset, idle, new entity) starts them again (v0.2.23; before, they added up over every pull), and so does
  a kill. Log line `[DEATH]`.
- **Training dummy:** `DummyMode` Timed (a run lasts `DummyMinutes`, 1 to 3; hits after that are
  dropped; a new run starts on a hit after a 10 s pause) or StartStop (`StartDummyRun` clears dummy
  fights and counts from your next hit, on that dummy only; `StopDummyRun` freezes it; pauses never
  end it). Log line `[DUMMY]`.
- **You, when the login message was missed (v0.2.23):** worked out from casts that start your cooldowns
  (`TryIdentifyCurrentPlayer`), and from tracked buffs that arrive with your own cooldown start
  (`SettleWaitingBuffs`, below). Then named from `characters.json`: the last character you played with that
  class (`EntityTracker.GuessUserName`, set by `OdyleTracker`).
- **Tracked buffs before you are known (v0.2.23):** counted only when your cooldown for that skill starts within
  4 s of the buff and exactly one player got it; others' casts never touch your icon. The buff message's caster
  field is not reliable (reads 162 for everyone), so the buff's target is what matters.
- **Known dummies (v0.2.23):** `EntityTracker.Dummies` (`Services/Entity/KnownDummies`, file
  `%AppData%\Hawkeye\known-dummies.json`, entity id -> mob code). Every dummy that appears is remembered; a mob met
  without its appear message (Hawkeye started next to it) gets its code back if its id is a known dummy, so the
  boss-only rule still opens the fight. Dummies keep their ids across days; bosses and trash do not, so only
  dummies are kept.
- **Hits and ticks (v0.2.74):** a skill's damage-over-time ticks (0x3805) are counted apart from its hits
  (`SkillStats.TickCount` / `TickDamage`, `EncounterSkill.Ticks`). Hits, every rate (crit, perfect, double, multi,
  front, back, parry), min, max and average are over real hits only; ticks stay in the damage. Before, ticks counted
  as hits while crits were counted on hits only, so a tick skill showed too many hits and too low a crit rate (the
  owner's Griffon Arrow showed 23.9% crit, really 52.7%). Fights saved before v0.2.74 keep their old numbers.
- **Settings:** `DummyMode`, `DummyMinutes` (UI); file only: `BossOnlyCapture` (default true),
  `GroupSummonDamage` (true).
- **Files:** `Hawkeye.Engine/Services/Session/` (`CombatSessionManager.cs`, `TargetEntry.cs`,
  `TargetCombatSession.cs`, `DamageStatisticsCalculator.cs`, `ActiveTargetResolver.cs`),
  `Services/Entity/EntityTracker.cs`.

## 4. The meter window

- **Does:** frameless, always on top, drag anywhere on it, resize from invisible strips on the right
  and bottom edges and the bottom-right corner (no grip). The cut-out logo
  (`wwwroot/images/hawkeye-emblem.png`, cut from `branding/hawkeye-logo.png`) sits over the
  panel's top-left corner, the version at the end of the status line, and a slim strip down the
  left side: Extras, History, PvP mode, Clear (v0.1.10, v0.2.7, v0.2.9; Extras first since v0.2.59, owner: "so it's
  always visible": `.meter-side ~ .meter` has a min-height for two slots, so Extras and the chevron always fit; v0.2.60:
  15px buttons 4px apart, the strip 2px under the logo, so that min-height costs less). Bottom padding 4px (9px until
  v0.2.60, owner: "bottom border to be thinner"). Rows keep their height and widen with the window (v0.2.60 made them grow taller; the owner meant wider, undone in
  v0.2.61; the widening itself was broken in v0.2.59 by an old auto-height rule, fixed in v0.2.60). On a window too short for
  all four, the ones that do not fit fold behind a small chevron; clicking it grows the window to
  show them (auto height: a CSS min-height the measure pass picks up; manual: `GrowTo`), clicking
  again folds them (v0.2.14; `hawkeyeSideSlots` / `hawkeyeSideNeed` in index.html, `SideSlots`,
  `SideExpanded`, `SideVisible` in MeterViewModel). Icons (v0.2.62): set A, hairline, chosen by the owner from three
  mocked sets (scratchpad `mock/buttons.html`): 1.25px lines, square ends, filled bits `.f`; Extras a 2 x 2 grid,
  History a list, PvP crossed blades, Clear a bin, Settings three sliders, Lock a square shackle; no text glyphs.
  Since v0.2.63 no close button (Settings > General > Close Hawkeye, `OverlayManager.QuitApp`, or the taskbar); hover comes from Windows' cursor position (`MeterHover`, MainWindow polls every 100 ms; CSS :hover stuck on after the mouse left) and the hidden buttons keep their space (`visibility`), a locked meter always shows its lock. The header's buttons (lock, settings, minimise) only show while the mouse is over the meter (owner chose
  "only on hover" from five mocked layouts; CSS `.shell:not(:hover):not(.alt-held)`), and on a locked meter while Alt
  is held (`alt-held` = `MeterViewModel.LockTip`). Header: boss name (blood red, one line), dummy START/STOP (Start/Stop mode only), fight
  timer ("ready" while waiting for your first hit), Settings, Minimise (v0.2.40: `MeterViewModel.Minimize`, to the taskbar;
  the stream page leaves the meter out while it is minimised), Close. Optional status line AT THE
  BOTTOM (v0.1.3). (The fight total / deaths summary line was removed in v0.1.4.) One row per player, sorted by damage, bar relative to the top
  player, eased so it glides; optional skull + deaths and total damage. Hover a row for exact damage,
  share and deaths.
- **Fit height to group** (`AutoHeight`, on): rows for max(group size from the party message
  `0x9702`, rows on the meter), 1 to 5; the page measures itself (`hawkeyeMeasure` in index.html)
  and sets the window height. Only the right edge resizes then. DPS shown short ("138k/s").
- **Combat power (v0.2.35):** "113k" in green after the name (v0.2.37) (`.meter-cp`, empty when unknown). Others' CP comes only from
  the group list `0x9702` (`PartyProcessor` -> `EntityTracker.RegisterOrUpdateGlobalPlayer`, linked to the damage
  row by name); yours also from `0x3633` and `0x3656` (`OwnCombatPowerProcessor`). `MeterRowData.CombatPower`.
- **Lock (v0.2.58):** a padlock left of Settings in the header (also Settings > Window > "Lock the meter",
  `MeterLocked`). Locked, the window is click-through (`ClickThrough.Set`, WS_EX_TRANSPARENT | WS_EX_NOACTIVATE), so
  clicks land in the game, and no drag or resize. `MainWindow.ApplyLock` polls Alt every 50 ms while locked
  (`MeterLock.AltDown`, GetAsyncKeyState: the game has the keyboard, so the page's own Alt flag would be false); while
  Alt is held the window takes clicks, CSS `.shell.is-locked` lets only the lock answer (`pointer-events`), and the
  tip "Alt + click the lock to unlock" shows under the header (`.lock-tip`). The lock acts on mouse down
  (`MeterViewModel.LockPressed`), so letting Alt go before the button comes up still unlocks. If Alt is not seen while
  the game is in front, clicking the desktop first and then Alt + click works. Checked: a locked test copy was
  click-through (WindowFromPoint found the window beneath). Not checked by hand: Alt + click and the tip.
- **Boss HP (v0.2.69):** under the boss name, small text "10.51M / 20.18M 52.1%", and a 2px line along the header's
  bottom edge filled to the percent (`.meter-title`, `.meter-hp-text`, `.meter-hp`; tooltip has exact numbers). From
  the fight's mob (`CombatSessionManager.GetActiveTargetInfo`) via `MeterData.Hp` / `BossHp.Of`: HpCurrent from
  `0x8D00` id 0, HpTotal from the spawn `0x3641`, raised by `0x8D00` id 7 (some bosses raise their max after they
  appear) or by any current HP above it. The game sends a mob's HP to everyone near it, so the line stays live while
  you are dead or target something else. Hidden until the first HP message of the fight, for dummies, history, PvP
  and Arena, and with the switch off. Not on the stream page.
- **Settings:** `Opacity`, `AutoHeight` (on), `ShowTotalDamage` (off), `ShowDeaths` (on), `ShowCombatPower` (on),
  `ShowBossHp` (on), `MeterLocked` (off), `WindowLeft/Top/Width/Height` (saved 1 s after you stop moving it).
- **Files:** `Hawkeye.App/Views/MainWindow.xaml(.cs)`, `Pages/MeterPage.razor` + `.razor.css`
  (all colours at the top of the css), `ViewModels/MeterViewModel.cs`, `Services/Windowing/MeterLock.cs`.

## 4b. Looks (v0.2.0)

- **Does:** `Settings.Look` (Monolith default, Aurora, Graphite) sets a `theme-*` class on the meter
  (`.shell`), the analysis, Settings, History and Extras roots, and on the stream meter.
  `Services/Looks.cs` maps look to class, name and meter row metrics (row height / gap, which
  "fit height to group" needs). Meter styles: `wwwroot/css/meter.css` (shared by the meter window and
  the stream page). Window palettes: `theme-*` blocks in `wwwroot/css/hawkeye.css` (variables
  `--w-*`, which each window's own colours fall back from). Per-look touches of the analysis window
  at the end of `Pages/DetailsPage.razor.css`.
- **Design principles** (owner, from the Korathia combat-card rounds, local only:
  the Korathia project's combat-card lessons file (kept outside this repo)):
  layered not flat (frames within frames, recessed wells with a lip); MATTE (flat velvety fills, no
  gloss lines, no hard 1px white highlights); soft rims (one soft border plus a fading halo, never
  hard double rings); emphasis as a seep glow, not a harder outline; a soft light source and a
  little texture rather than bare black. Monolith follows them since v0.2.3.

## 5. Status line (ping, FPS, CPU, RAM)

- **Where (v0.2.61):** the ping next to the fight timer in the header (.meter-ping, MeterViewModel.Ping); FPS, CPU
  and RAM, whichever are on, in a small tab hanging under the frame's bottom-right corner (.meter-tab, TabItems;
  the shell gets has-tab and grows by --tab-h, 15px, only then). Owner picked layout 6 of six mocks (scratchpad
  mock/mock.html): "the tab should appear if those values are selected, and by default only ping is displayed", so
  FPS, CPU and RAM are off for new installs (saved choices kept). Same on the stream page. History: v0.2.59 put all four
  in a 2 x 2 column right of the rows, v0.2.60 the ping alone there with the rest stacked when tall; the owner disliked
  both. Since v0.2.59 the line under the rows (.meter-status) only shows update notices (Notices) and the version
  is on the logo's tooltip and in Settings.
- **Does:** refreshes once a second.
  - Ping: from the game's server-time message (`0x3603`). Bigger and coloured: green under 30 ms,
    yellow up to 100 ms, red above (`MeterViewModel.PingCss`).
  - FPS: counts the frames `AION2.exe` hands to Windows (DXGI events, the same source PresentMon
    uses). Shows "FPS: admin" (v0.2.59; was "FPS: run as admin") unless Hawkeye runs as administrator; clicking it restarts
    Hawkeye elevated (one Windows prompt). "-- FPS" when the game is closed.
  - CPU and RAM: whole system.
- **Settings:** `ShowPing`, `ShowFps`, `ShowCpu`, `ShowRam`. Turning FPS off stops the frame counter.
- **Files:** `Hawkeye.App/Services/SystemStatsService.cs`.

## 6. Skill tracker

- **Does:** one window per tracked skill (max 10). Cooldown or Buff mode per skill (states in the
  changelog v0.1.0 and the `TrackerIconWindow` summary). Since v0.2.74 a buff is told apart at a glance: a cut corner
  top right (green / yellow ending / red down) and its time left as a line round the frame (`BuildDrain`, clockwise from
  12 o'clock) in place of the bottom bar; a cooldown keeps the plain frame and clock sweep. Same marks on the stream
  page (`stream.js drainPath`, `.corner`) and in the Settings list (`.hs-skill-icon.is-buff`). Edit mode while Settings is open: dashed outline, CD/BUFF tag, draggable,
  raised above everything. Otherwise click-through and never takes focus.
- **Same-named skills (v0.2.70):** a few names belong to two skills of one class (Explosive Arrow 14230000 /
  14360000, Cold Snap 15080000 / 15730000, Fury 12210000 / 12780000); the game only ever sends one. Once the game's
  skill list for the class is known (`SkillLevels`), `SkillLevels.YoursInstead` names yours: the picker leaves out the
  twin that is not yours, and a tracked twin gets a line "Not the ... you have" with "Switch to yours" (keeps mode,
  timing, sound and spot).
- **Where the timers come from:**
  - Cooldowns: the game's cooldown message (`0x3847`, a list of skill id + ms left) and your own
    skill casts (`0x3802`). 0 ms left clears the timer (cooldown reset).
  - Buffs: the buff messages (`0x382A`, `0x382B`) where you are the target OR the caster.
  - Both timer sets are `TimedEventTracker` instances, keyed `TimerKeys.Cooldowns` and `.Buffs`.
  - Charges (v0.2.74): a skill with charges (cast with cooldown 0, charges left and time to the next) goes to
    `Engine/Services/Timed/SkillCharges` instead, which works out the charges at any moment (they return one after
    another). The max is learned from the casts (left + 1) and, for Focused Block, from the skill level (3 at 20).
    The icon (cooldown mode) draws one square pip per charge along the bottom; the stream page gets `icons[].charges`.
- **Knowing who you are** (v0.1.2): from the login/zone message, which is final. Only if Hawkeye
  missed it: a guess from two of your casts that each START a cooldown within 3 s (2 s until v0.2.52) (the cooldown
  list is also re-sent regularly, so a plain update proves nothing: I10). Until known, buffs for
  tracked skills are accepted from anyone. Log lines: `[ME]`, `[TRACK]`, `[SEEN]`.
- **Recast fallback** (v0.1.3, I11): your cast of a skill whose buff was seen on you restarts the
  buff timer at its last seen length; the real buff message corrects it. Log `[TRACK] buff ...
  restarted from your cast`, `[BUFF]`, `[BUFF-SKIP]`.
- **Countdown:** whole seconds, one decimal in the last 2 s, white with a black outline
  (`Views/OutlinedText.cs`), yellow when ending.
- **Cooldown updates** (`TimedEventTracker.UpdateTimeLeft`, v0.1.4): a running cooldown keeps its
  full length and only the time left moves (cuts make the sweep jump forward). An update within
  1.5 s of the start sets the full length (the real cooldown; the cast only knows the base one).
- **Pop up (v0.2.38):** `TrackedSkill.PopUpSeconds` (0 = always; Settings > Skill tracker has a "Show" line under each
  skill since v0.2.42: Always, 2, 3, 5, 10 s since v0.2.51 (was 3, 5, 10, 15; the setter turns a saved 15 into 10), with
  "only N s before it is ready" / "before the buff runs out"). The same line has the skill's Sound button (v0.2.51,
  `TrackedSkill.Sound`, section 6j).
  `Engine/Services/Timed/PopUp.Visible`: shown from N s before the timer ends until `PopUp.Linger` (3 s) after.
  `PopUp.OnScreen` (v0.2.42): Settings open = all up; a pop-up icon follows only its own timing, fight or not (until
  v0.2.42 it also needed a boss fight, so in PvP it never came); other icons keep the boss-fight / Always show rule.
  `TrackerIconWindow.WantsShown`, applied every 250 ms by `OverlayManager.UpdateIconVisibility`; the stream page sends
  only visible icons.
- **Potions (v0.2.38):** `Engine/Services/Timed/PotionCooldowns` (Healing family 10 s, Life family 30 s, measured on
  recordings). Your potion cast (0x3802, cooldown field 0) starts the cooldown for the whole family
  (`SkillCastProcessor`). The skill picker lists class skills plus these potions.
- **Buff mode** reads only buffs ON you (until v0.2.38 the caster was misread as a fixed 161, so "by
  you" never matches). Your Marking Shot buff is 10 s; other rangers' are 15 s.
- **When the icons show:** by default only during a boss or dummy fight
  (`CombatSessionManager.IsInBossFight`: the shown fight is open, not a stopped dummy run, and was
  hit in the last 15 s), plus always while Settings is open, plus always when Always show is on for the character you
  are on (`HawkeyeSettings.AlwaysShowFor(TrackerCharacter)`, per character since v0.2.74: `TrackerAlwaysShowFor`, a
  character not in it follows `TrackerAlwaysVisible`). `OverlayManager` checks 4 times a second
  and hides or shows the icon windows (never taking focus). The timers keep running while hidden.
- **Settings:** `TrackerEnabled`, `TrackerAlwaysVisible` (false), `TrackerAlwaysShowFor` (per character, v0.2.74), `TrackerIconSize` (24 to 96),
  `TrackedSkills[]` (`SkillId`, `Character`, `Mode`, `Active`, `Left`, `Top`), `TrackerCharacter`.
- **Per character (v0.2.71;** owner: "per char layout for skill tracker ... when i switch to alts i dont see all the
  chosen skills on my ranger when im on a cleric"): each entry names its character; `HawkeyeSettings.TrackedFor` /
  `FindTracked(character, skillId)` are the only lookups (icons, stream page, Settings). `Engine/Services/Timed/
  TrackerLayouts` sets `TrackerCharacter` from `EntityTracker.CurrentUserNamed` (saved, so the last one shows at
  start-up) and hands entries with no character (tracked before v0.2.71) to the first character of the skill's class
  (`id / 1,000,000`, class from `OdyleTracker.Characters`), switched on; class-less ones (potions) go with the first
  that takes any. Up to `MaxPerCharacter` (10) each. `OverlayManager.SyncIcons` rebuilds every icon when the character
  changes; `TrackerIconWindow.Character`. Timers (`CombatSessionManager.RefreshTrackedIds`) still follow every
  character's active skills. Until a character is known, the entries with no character show, as before.
- `Active` (v0.2.15, default on; the
  tick box in Settings): off = no icon and no timers (`OverlayManager.SyncIcons`,
  `CombatSessionManager.RefreshTrackedIds`), mode and position kept.
- **Files:** `Hawkeye.App/Views/TrackerIconWindow.cs`, `Services/Windowing/OverlayManager.cs`,
  `Services/Windowing/ClickThrough.cs`, `Hawkeye.Engine/Services/Timed/`.
- **Proven in game (2026-11-21):** Deadshot cooldown and the Marking Shot buff (id 14090000). Not yet: every other Ranger skill.

## 6b. History and combat analysis (v0.1.5)

- **History:** `Hawkeye.Engine/Services/History/` (`EncounterSnapshot`, `EncounterBuilder`,
  `EncounterHistory`). A fight is saved when it ends if you took part (or you are not known yet):
  `CombatSessionManager.RecordEncounter`, called by `TargetEntry` on completion, by `StopDummyRun`,
  and by `CompleteActiveSessions` on exit (`TargetCombatSession.Recorded` stops doubles). Files:
  `%AppData%\Hawkeye\history\*.json` (newest 100 since v0.2.16, was 50; older files deleted) and `history\saved\*.json`
  (kept forever). They hold other players' names: never in git.
- **Which fight the meter shows:** your open fight; else, once you are known, your last fight from
  history (`IEncounterHistory.LastOwn`); someone else's fight never. Only before Hawkeye knows you
  does it fall back to the busiest fight.
- **Combat analysis:** `Pages/DetailsPage.razor` (+ `.css`), fed by `Services/DetailsState.cs`
  (live fight via `CombatSessionManager.BuildLiveSnapshot`, refreshed each second, or a history
  fight). Opened by clicking a meter row or a history entry. `Pages/HistoryPage.razor` lists kept
  and recent fights. Windows: `OverlayManager.OpenDetails/OpenHistory`.
- **Skill levels (v0.2.34):** `Engine/Services/Skills/SkillListParser` reads your skill list (0x5100, at login,
  every zone change and skill setup switch; `SkillListProcessor`); `SkillLevels` keeps the levels per class in
  `%AppData%\Hawkeye\skill-levels.json` and stamps your skills (`EncounterSkill.Level`, 0 = unknown) when a fight is
  saved or shown live (`CombatSessionManager`). Keyed by base id (`id / 10000 * 10000`, no specialisation digits).
- **Compare (v0.2.34):** History > Fights > Compare ticks fights; `Services/CompareState` holds them (oldest first),
  `Pages/ComparePage.razor` (+ `.css`) shows them, rows from `Engine/Services/History/FightComparison` (your skills,
  or the top player in fights from before Hawkeye knew you). `OverlayManager.OpenCompare`.
- **Resizable page windows (v0.2.34):** analysis, Compare and History open with `resizable: true`
  (`OverlayManager.OpenPage`); `Pages/Components/ResizeEdges.razor` puts the meter's invisible edges on the page and
  `OverlayManager.ResizePage` saves the size to `WindowSizes` (settings, by page name). The analysis scrolls as one
  (`.hd-scroll`, content at least 860 px wide).

## 6c. Streamer mode (v0.1.6)

- **Does:** with `StreamerMode` on, `Services/Streaming/StreamServer.cs` runs an `HttpListener` on
  `http://localhost:{StreamerPort}/` (localhost only; no admin needed). `/` is the page
  (`wwwroot/stream/index.html`, `stream.css`, `stream.js`), `/state` is JSON, anything else a file
  from `wwwroot` (logo, class icons). Page files are EMBEDDED in the exe (`hawkeye-web/...`
  resources, see the csproj), so Debug, publish and single-file builds all serve them.
- **State:** built on the UI thread every 100 ms (it reads the meter window and the icon windows)
  from the same `MeterSource` as the meter, plus the status line, icon positions (`IconLeft/Top`,
  WPF units) and timers; the HTTP thread hands out the last JSON. The page scales everything by
  `innerWidth / screen.width`, so the Browser Source must be the screen's aspect (resolution).
- **Look:** `stream.css` copies the meter CSS and the icon colours; keep it in step with
  `MeterPage.razor.css` and `TrackerIconWindow.cs`.
- **Hawkeye's windows** (v0.1.8): every open `BlazorWindow` (Settings, History, Extras, analysis;
  `OverlayManager.OpenPageWindows`) is captured as a PNG every 250 ms (`BlazorWindow.CaptureAsync`,
  WebView2 `CapturePreviewAsync`), served at `/window/<id>.png`; `/state` lists them with position,
  size and a version that only changes when the picture does. The page swaps pictures without flicker.
- **Self-reload:** `/state.instance` is new per Hawkeye run; the page reloads when it changes, because
  OBS keeps the first page it loaded.
- **Settings:** `StreamerMode` (off), `StreamerPort` (7777, file only), `StreamShowMeter`,
  `StreamShowIcons`, `StreamShowDetails` (= "Hawkeye windows on stream"; all on). ALERTS ON STREAM (v0.2.68; owner:
  "let the stream select what he wants to display on his overlay, just switches in that section"):
  `StreamShowTheostones`, `StreamShowShop`, `StreamShowShugo`, `StreamShowCube` (all on). An alert is on stream only
  while it shows on screen. Enemy Defiance is never on stream (v0.2.45).

## 6d. Odyle and Extras (v0.1.7)

- **Does:** `PacketProcessing/Processors/CountersProcessor.cs` reads `0x610B` with
  `Services/Odyle/OdyleParser.cs` (layout: protocol skill section 4). `OdyleTracker` holds the
  reading until `EntityTracker.CurrentUserNamed` fires (the name comes ~4 s later; 20 s window);
  a reading with no switch after it goes to the character you are on. Saved per character to
  `%AppData%\Hawkeye\characters.json` (name, class, current, pool, verified time).
- **Shows:** `Pages/ExtrasPage.razor` (button on the meter, `OverlayManager.OpenExtras`, 1180 x 420 to start since
  v0.2.71, resizable). Tabs: Weekly checklist (section 6i), History, Pets; local add-on sections sit under the
  checklist. v0.2.66 to v0.2.70 the checklist had an Odyle column and the header the next refill. **v0.2.71: Odyle
  energy is no longer shown anywhere** (owner, 2026-12-18: "no need to track Odyle energy anymore as they made it
  native in the game"). The reading, `characters.json` and `OdyleTracker` stay: they name the character you switch to
  (the quest list, Nightmare tickets, Daily Dungeon, Daily Duty wait on it) and give the class icons.
  `OdyleRefill` is unused by any screen. The Odyle order and hide below no longer have a screen.
- **Order and hide (v0.2.50):** the Odyle tab lists `OdyleTracker.Characters` in your order (drag the grip or name:
  `Move`, plain mouse events as on the checklist; x: `SetHidden`; "Show hidden"). Saved as `Order` (1 up) and
  `Hidden` in characters.json; a file with no order loads most Odyle first (refill estimate included), new
  characters go to the end.
- **Live changes** (v0.1.12): `0x610C` updates (cube loots and other spends) go straight to the
  character you are on (`OdyleTracker.OnUpdate`), only when the entry has Odyle's key.
- **Caps:** 840 / 2000 constants in `OdyleParser`.
- **Refill estimate** (v0.2.5): `Services/Odyle/OdyleRefill.cs`: +15 to current every 3 h on a
  global timer anchored at 2026-11-21 16:00 UTC, capped at 840. Extras shows estimates as "~N"
  until a reading confirms them. Whether the pool feeds the refill is NOT known (pool shown as read).
- **Local add-ons** (2026-11-26): `Services/LocalExtras.cs` finds `ILocalExtra` classes compiled into the build
  (none in public builds), starts them after start-up (`App.OnStartup`) and stops them first on exit. Each gets
  every message through `PacketDispatchService.Seen` (packet thread) and may put a section at the bottom of Extras
  (`ExtrasSection`, drawn with `DynamicComponent`; in the Odyle tab since v0.2.44). Builds with the `LOCAL_BUILD`
  constant skip auto-update. The owner's local add-ons and how to build them are documented outside the repo, on his PC.

## 6e. Clear and auto-update (v0.2.7)

- **Clear:** `MeterSource.Clear` completes all open fights (they go to History) and hides any fight
  started before the clear; the meter stays blank until your next fight.
- **Auto-update:** `Services/UpdateService.cs` (app) + `Engine/Services/Updates/` (`ReleaseInfo`:
  latest-release JSON, version compare, asset choice; `UpdateInstaller`: the install batch script).
  GitHub API `releases/latest`, User-Agent "Hawkeye-Updater", no personal data sent. Checked 20 s
  after start, then every 30 minutes while open (v0.2.16; was 6 hours); a newer release replaces a
  downloaded one that is not installed yet. Self-contained
  builds (compile constant SELF_CONTAINED, set by the csproj when `SelfContained` is true) fetch
  `Hawkeye-<ver>-win-x64.zip`, others `Hawkeye-<ver>-small.zip`: NEVER rename release assets.
  Downloads go to %LocalAppData%\Hawkeye\updates (older ones cleaned at start). Install: batch file
  waits for the PID to exit, robocopies the new folder over AppContext.BaseDirectory, optionally
  restarts. Needs a writable install folder (not Program Files). Works only while the repo is public.
- **Settings:** `AutoUpdate` (on).

## 6f. PvP mode (v0.2.9)

- **Does:** `Engine/Services/Pvp/` (`PvpParser`, `PvpTracker`). Kills: a death (0x8D04) whose
  killer is you (entity or name); deaths: you are the victim; AP gained: rises of the AP item count
  (0x561B, key 0x37703323 at offset 14, count at offset 18; until v0.2.25 it used the number at 6, which differs per character); rank points gained: changes of the 0xE273 total
  (offset 4), negative on death. Assists: someone else's kill followed within 3 s by an AP rise for
  you (inferred: each AP rise belongs to the latest kill within 1.5 s before it). Kills need a victim
  announced as a player (0x3645, `EntityTracker.IsIdentifiedPlayer`): Abyss mobs name the killer and
  give AP too. AP and rank totals are followed all the time; the first change after Hawkeye starts
  only sets the starting point (known gap). The bin button resets the count in PvP mode.
- **Shows:** meter panel instead of the rows (`MeterPage.razor`, `.meter-pvp` in `meter.css`); the
  stream page draws the same panel from `/state.meter.pvp`.
- **Sessions (v0.2.13):** End session (`PvpTracker.EndSession`) hands a `PvpSession` with its `PvpEvent`
  list (who each kill/death/assist was about) to `PvpHistory` (`%AppData%\Hawkeye\pvp-sessions.json`,
  temp-file save, flushed on exit). History window has Fights / PvP / Arena (v0.2.42, section 6h) tabs; the PvP tab's Select (v0.2.16) ticks sessions and deletes them
  with one save (`PvpHistory.Delete(ids)`). `PvpPage` lists the events
  for the live session or a saved one (`PvpView` says which). `ProfileWindow` shows a shugo.gg profile
  in its own web view with its own data folder (`%LocalAppData%\Hawkeye\ProfileBrowser`). Links:
  `Engine/Services/Pvp/ShugoLinks` (known server ids first, else the `PvpEnemyServer` setting turned
  into a slug like `eu-triniel`). Known ids (v0.2.41: 27 EU servers): global id = Korean id + 300; ids not
  listed show as "#id" with no link, and the arena log names opponents on them so they can be looked up. Streamer mode mirrors the popup too (`ICapturableWindow`).
- **First kill (v0.2.14):** `PvpTotalsStore` remembers AP and rank totals per character; the first
  change after a start compares with them within `PvpTracker.MaxApJumpFromMemory` /
  `MaxRankJumpFromMemory` / `MaxRankDropFromMemory`.
- **First kill exact (v0.2.16):** `PvpTracker.OnInventory` keeps the last 4 login inventories
  (0x5611); the first AP change carries AP's inventory key (`PvpParser.ParseApKey`), which finds the
  login total there (`FindCount`). Rank points start from your ranking line (0x8D57). A new character
  name (`EntityTracker.CurrentUserNamed`) clears the totals and rankings.
- **Rank line (v0.2.16):** `PvpRankingParser` reads your line (0x8D57) and the class top 500 (0x8D55);
  `PvpTracker.Standing` (cached until something changes) uses `RankMath.Standing`: your live points
  against the last table, ties not passed. `RankWords` makes the text for the meter (`.pvp-rank`) and
  the stream page (`standing`, `toNext` in `/state.meter.pvp`). Category 0 = overall, other = class.
  The game sends rankings only at login and when the in-game ranking window is opened (not at the
  hourly update, checked 2026-11-22), so past `NextUpdate` the line dims (`RankWords.IsOld`, `.is-old`).
  Since v0.2.17 the line is always there: `RankWords.Line` gives Unknown / Live / Old / Reached, the
  last three nudging "open Abyss Rank". The game sends the ranking once per hourly update (reopening the
  page in the same hour sends nothing), so since v0.2.18 the last one is kept per character in
  `pvp-totals.json` (`PvpTotalsStore.RememberRanking`) and loaded at start and on a character switch;
  "reached" shows "official at HH:mm" until the update.
- **Messages:** layouts in the protocol skill, `PvpParser` and `PvpRanking.cs`.

## 6g. Theostone alerts (v0.2.17, own window and debuffs v0.2.19, tiles and words v0.2.21, grades and crits v0.2.22)

- **Does:** `Engine/Services/Theostone/TheostoneAlerts`.
  - Procs: `DamagePacketProcessor` hands every hit with a Theostone skill code to `OnHit` before its
    own player check. Yours (actor is you) or on you (target is you) only; same stone and direction
    within 1.5 s merge; shown `TheostoneSeconds`. A debuff stone's hit does not mean the debuff landed.
  - No-damage procs (v0.2.38): a debuff stone's proc has mask low bits 0, which the damage layout refuses;
    `DamagePacketProcessor.NoDamageTheostone` reads actor, target and code first and calls `OnHit` with 0 damage.
  - Debuffs: `BuffPacketProcessor` reads Theostone ids and calls `OnDebuff(target, instance, name, ms, caster, id)`
    (layout, corrected v0.2.38: [id x10][u32 ms][4 bytes][u64 time][caster varint]; 0x382A has a u8 before the
    type, 0x382B does not). On you, or cast by you on an enemy. The tile
    stays until its time runs out or `BuffRemovedProcessor` (0x382C) brings a removal for that entity naming its
    instance (`OnRemoved`; each entry is [reason][instance varint], reason 0 ran out, 7 cleansed, a potion too).
  - Poison/Bleed ticks: `DotDamagePacketProcessor` (0x3805) calls `OnTick`, which only adds to a showing tile.
  - Debuffs on you (v0.2.38): any other buff message on you whose caster is not `EntityTracker.IsFriendly` (you,
    anyone named in a group list since start, their summons) goes to `OnStatus`. Since v0.2.42 only if the caster is
    fighting you: a hit (not a heal) between you and them in the last 10 min (`TheostoneAlerts.OnFight`, fed from
    every 0x3804 header by `DamagePacketProcessor`, `FoeFor`); buffs from your own side outside your group showed as
    debuffs in sieges before. Since v0.2.43 a player's skill on you counts only if its header carries damage (mask
    low bits 4 to 7): chanter mantras and cleric buffs come as hits with no damage (mask 0) and made the chanter a
    "foe" (`OnFight(..., hurt)`); anything you do to someone, and a monster's skill (below 11,000,000) on you, still
    count without damage. (1 s to 2 min; `Status` tiles,
    named after the skill; the game's unnamed general effects by what they do, `StatusKinds` (v0.2.39: Stun, Root,
    Knockdown, Knockback, Blind, Slow, Silence; other unnamed ones "Debuff")). Same instance or same name updates the tile. Setting
    `DebuffAlerts`.
  - At most 5 at once; plain hits make room first.
  - Words: `TheostoneKinds.Label(id, name)`: id / 10 = 300 F G SS (F family 0 damage / 1 debuff, G grade, SS slot).
    Debuff slots 07 Blind, 09 Silence, 10 Root, 11 Stun, 12 Paralyze, 13 Slow, 14 Attack Slow, 15 Poison,
    16 Bleed; damage slots 17 to 24 = "Damage N%" with the proc chance. Others keep the stone's name.
  - Grade (`TheostoneKinds.Grade`, the G digit): colours the word green / blue / gold. Crit and double come from
    the damage message (`IsCritical`, `IsDoubleDamage`) into `OnHit`; `TheostoneProc.Flags` = CRIT / DOUBLE /
    CRIT DOUBLE (any hit of a merged multi-hit).
- **Shows ("Scope" style, v0.2.23):** side by side, 178 px wide at size M: the Hawkeye eye in a ring (cyan yours,
  red someone else's; a debuff's ring runs down), then YOU or the attacker's name (ON YOU if unknown), the word in
  its grade colour, the damage or seconds left with orange CRIT / DOUBLE and the extra (damage so far or xN),
  over a shade that fades to the right. WPF draws the ring with `Arc()`; the meter and stream page with an SVG
  circle and `stroke-dashoffset`. `Views/TheostoneAlertWindow` (plain WPF, topmost,
  click-through; edit mode with Settings open = dashed box, samples, drag, saved to `TheostoneLeft/Top`), created
  by `OverlayManager.Start`. Or `.theo-alerts` over the meter (`MeterPage.razor`) when `TheostonePlace` is Meter.
  Stream page: `/state.theo` (where, position, scale, items: tag, name, amount, sub, bar, fade), drawn by
  `renderTheo`. Texts shared: `TheostoneAlertWindow.TagText / MainText / SubText`, `TheostoneProc.Word`.
- **Settings:** `TheostoneAlertsYours`, `TheostoneAlertsOnYou`, `DebuffAlerts`, `TheostonePlace` (Screen), `TheostoneScale`
  (1), `TheostoneSeconds` (3.5), in Settings > PvP.

## 6h. Arena mode (v0.2.26)

- **Does:** `Engine/Services/Arena/` (`ArenaParser`, `ArenaTracker`), processors in `ArenaProcessors.cs`, Defiance
  from `SkillCastProcessor` (0x3802, any caster). A match starts with the roster (0xE319: players as 8-byte keys
  [u32 character id][u16 0][u16 server], name, rating, team); kills (0xE325) give the score; the result (0xE328)
  gives your new rating (up = win). If the result is missed, the next standings (0xE32A, sent at every zone
  change: rating, wins, losses per arena mode) settle it. Your team is found by your arena key (0xE343 as you
  enter, or the result 0xE328; v0.2.28), else by your name.
  Defiance counts only during a match, only for players not on your team, with the cooldown from their cast
  (10 s to 5 min, else 60 s).
- **Shows:** the Arena tab of the PvP panel (`MeterPage.razor`, `.meter-arena`, `.pvp-tabs`, `.arena-*`,
  `.foe-*` in `meter.css`): score, opponents and ratings, session (Defiance only in its own box since v0.2.28); switched on by a match loading (`ArenaTracker.Showing`), off again when you leave
  if the match switched it on. Stream page: `/state.meter.arena` (`StreamServer.BuildArena`, `renderArena`).
- **Arena history (v0.2.42):** every arena match with a result (not a battlefield) is saved as it ends:
  `ArenaTracker.MatchEnded` (raised outside the lock) > `ArenaHistory.Add(ArenaRecord.From(match, your name))`, wired
  in `App.xaml.cs`; file `%AppData%\Hawkeye\arena-matches.json` (temp-file save, flushed on exit; outside the program
  folder, so updates keep it). History window > Arena tab: All / Today wins and losses, win rate, last rating; one row
  per match (result, opponents with profile links, mode from the opponent count, score, rating and change); Select
  deletes several.
- **Session:** wins, losses, rating change since Hawkeye started or the bin was pressed. Not saved (the history is). Wins and
  Losses open the PvP window's Arena list (v0.2.27, `PvpView.ShowArena`, `PvpPage.razor`): opponent, class (looked
  up when the match ends), rating, score, rating change.
- **Defiance in arena matches only (v0.2.42; v0.2.36 needed PvP mode on):** `ArenaTracker.DefianceTracked` = a
  running match that is not a battlefield. A battlefield sends the arena roster too; it is told apart by casters:
  more than `BattlefieldCasters` (20) different players casting skills in the match (`ArenaMatch.Casters`; the
  owner's 17 recorded 1v1s saw 3 to 8) sets `IsBattlefield`: Defiance timers dropped, its result is not counted or
  saved. Only enemies on the roster get a Defiance timer (strangers were added before).
- **Battlefield view (v0.2.51; owner: "doesn't switch to it when I am doing battlefield"):** until v0.2.51 the view
  went off when `IsBattlefield` was set (~45 s in; the owner's logs 2026-12-03/04: 21 casters each time). Now it stays:
  the arena tab shows "Battlefield" and your kills and deaths there (`ArenaTracker.OnDeath` from
  `EntityDeathProcessor`, the PvP kill rule: you killed an announced player; `ArenaMatch.YouKilled/YouDied`) instead of
  the score and foes (a battlefield's roster has 2 "enemies", you never in it: not the other side). A result message
  sets `ArenaMatch.Over` ("Battlefield over" until the zone change). Logged to learn the result later: `[ARENA]
  battlefield over (rating N ...)` and `[ARENA] battlefield won/lost (standings mode M ...)`. Stream: `/state.meter.arena.battlefield`.
- **Defiance box (v0.2.27):** `Views/DefianceAlertWindow.cs`, Theostone style with the Defiance icon (all classes'
  Defiance share ICON_CO_SKILL_002, loaded through `SkillIconCache`); shown during a running match. Settings:
  `DefianceAlert`, `DefianceLeft/Top`, `DefianceScale`. NOT on the stream page since v0.2.45 (owner: "move out the
  defiance arena feature out of the streamer overlay as it is a grey area and do not want trouble"): no
  `/state.defiance`, and the arena view's opponents are sent with name and rating only.
- **Not yet:** opponent CP and gear score (the RATmeter CP pair is in your own 0x3633 record, 112,790 / 115,866,
  but not in other players' 0x3645; waiting on ground truth).

## 6i. Weekly checklist (v0.2.44)

Owner, 2026-11-28: "a weekly checklist - this will track all important activities that need to be done by all
characters ... a manual tickbox exercise for now"; later "highlight if the manual tickbox doesn't match the activity"
(not built).
- **v0.2.45** (owner: "DRAGGING to rearrange characters doesnt work", corridors reset "only when the siege happens,
  which is 9pm UK time on Thursday and Saturday", Duty and commands "make it for the main only", "add daily 1million
  kinah cap per alt ... just a check box", "Don't over explain at the bottom, rather make the columns and their names
  clearer"): rows move with mousedown on the grip or name, mouseenter on another row (`Move`, live), mouseup or
  leaving the table to stop (HTML drag and drop never started in WebView2 here); group headings WEEKLY, ODYLE
  (WEEKLY), DAILY, MAIN ONLY, SIEGE, NIGHTMARE with their next reset; one Corridor box clearing at each siege
  (`ChecklistReset.Siege`, `ChecklistResets.SiegeStart`, UK time zone so summer time follows); Daily Duty, Commands
  and Abyss Commands only on the main's row (`WeeklyChecklist.IsMain`: starred, else the server's first row that is
  not hidden, shown with a faint star); a Kinah 1M daily box; the help text at the bottom removed.
- **v0.2.46 / v0.2.47:** Supply Requests count to 10 (daily and weekly); Daily Dungeon 14 a week. Nightmare tickets
  are read from the game at every login or switch (`NightmareParser`, counter 4 of `0x610B`; `CountersProcessor` >
  `OdyleTracker.OnReading(.., nightmare)` > `OdyleTracker.NightmareRead` (after the name is known) >
  `WeeklyChecklist.OnGameNightmare`), with the blue extra (`NightmareState.Extra`, mark `nightmare-extra`). Between
  readings +2 per daily reset to 14 (the extra is untouched). Right click = a run: one of the 14 first, then an extra
  (owner: "the game always uses the main tickets first"); click at 14 adds an extra. Since v0.2.48 a run takes its
  ticket off by itself: `0x610C` counter 4 (`NightmareParser.ParseUpdate`) > `CounterUpdateProcessor` >
  `OdyleTracker.OnNightmareUpdate` (the character you are on) > `NightmareRead` > the checklist.
- **v0.2.49** (owner: "daily dungeon is server wide, so count it across all characters"): `ChecklistScope.Shared`,
  one count per server (mark `s:{server}:daily-dungeon`) shown and stepped on every row of that server, goal 14 for
  the whole server. `Server` scope stays main-row only. A character whose server is not known yet keeps its own count.
- **Rows:** `Services/Checklist/WeeklyChecklist` keeps your characters in your order. Filled from the game's character
  list `0x3626` (`CharacterListParser`, `CharacterListProcessor`; your characters on the server you log into, with
  server id and level; layout in the protocol skill), plus every name `OdyleTracker` knows and the character you log
  into (`App.OnStartup`, `EntityTracker.CurrentUserNamed`), whose server is filled in when a list names them. Rows are
  dragged to a new place (HTML drag and drop, `Move`), hidden with the x (shown again from "Show hidden"), and one per
  server is starred as the main.
- **Columns:** `ChecklistActivities.All` (all but the commands and Corridor filled from the game: most since
  v0.2.65, Daily Duty since v0.2.68, Morph and Buy since v0.2.72, Kinah since v0.2.74): Ascension Trial 3 (from the game since v0.2.65; since v0.2.71 one
  count per server in MAIN ONLY, owner: "ascension trial became now server wide, so just need to do 3 times on the main"), Shugo event 9 (rewards at 3/6/9; from the game since
  v0.2.65), Transcendence 10
  (3/6/10; from the game), Field Bosses 5 (v0.2.71, for sync stones; from the game), Battlefield 3 wins (from the game), Daily Duty 5 (daily, per server; from the game since v0.2.68: `DailyDutyProcessor` reads the board 0x8D1C,
  `WeeklyChecklist.OnGameDailyDuty` skips an expired board and never lowers the day's count), Weekly commands 12 and Abyss commands 20 (per
  server), Morph Odyle and Buy Odyle 4 (20 on the main: the account's 16 extra; both read from the game since v0.2.72,
  the account's 16 since v0.2.73; a click is never lowered by the game on the main), Collect Odyle 30 (rewards at 10/20/30,
  read from the game since v0.2.65; a tick before),
  supply requests daily and weekly (10 each, counted since v0.2.46; a tick before),
  Corridor Thursday and Saturday; plus Nightmare tickets (`NightmareTickets`: set by hand, then +2 per daily reset,
  at most 14; amber at 12, red at 14).
- **Kinah 1M** (v0.2.74): bound Kinah gained today, 0xFFA7 `[u64 total][u64 ms]` at each gain (`BoundKinahParser`,
  `BoundKinahProcessor` > `OdyleTracker.OnBoundKinah`, which passes it on only when its whole percent moves, per
  character and game day) > quest id -1 (`Quests.BoundKinah`) > `OnGameQuests`. Goal 1,000,000 with
  `ChecklistActivity.Percent`: the box shows the percent, a click fills it and a right click clears it (`Step`), and
  `ChecklistHistory` scores it as one box done at the goal. Old ticks (1) became 1,000,000 once (`MigrateKinahLocked`).
- **Counts:** click +1, right click -1, between 0 and the goal. Each count is saved with the time it was set and reads
  as 0 once its reset has passed (`ChecklistResets`: daily 07:00 UTC, weekly Wednesday 07:00 UTC, from community
  guides; not checked in game). Server-wide counts are one value per server id (`s:<server>:<activity>`).
- **Saved:** `%AppData%\Hawkeye\checklist.json` (temp-file save, flushed on exit).
- **Shows:** `Pages/Components/ChecklistTable.razor` (+ `.razor.css`) in Extras.
- **History (v0.2.50):** `Data.History` in checklist.json, one `ChecklistDay` per game day (key `yyyy-MM-dd` of the
  07:00 UTC reset; kept 400 days): `Values` = each mark key's value at the end of that day (written by `Step`), and
  `Characters` = the rows shown then (not hidden; id, name, server, main), refreshed by Step, hide, main and a changed
  character list. Seeded once from `Marks` when History is empty. Scored by `ChecklistHistory.Weeks`: per character
  every Character-scope daily/weekly activity (the main's goals on the main), Server scope once on the main, Shared
  once per server; Siege (Corridor) and Nightmare left out. Daily activities count only that day's own value; weekly
  ones carry the latest value from earlier days of the same week. A day with no record uses the last earlier record's
  rows (0 daily done). Shown in Extras > History (`Pages/Components/ChecklistHistoryView.razor` + `.razor.css`).
  An older Hawkeye (0.2.49 or before) saving checklist.json drops the History it does not know.
- **From the game (v0.2.65)** (owner, 2026-12-10: "can we make it more automated to track certain activities? For example
  gather 30 odyle is a quest for abyss"; "ideally the tracker tracks 1 by 1"; "this quest is abyss only"): a column with
  `ChecklistActivity.QuestId` follows the game's own quest counter (protocol skill "Quest counters"). The list `0x5683`
  (`QuestListProcessor`) waits in `OdyleTracker.OnQuestList` for the character's name like the Odyle reading; a change
  `0x5684` (`QuestUpdateProcessor`, `OdyleTracker.OnQuestUpdate`) goes to the character you are on. Both raise
  `OdyleTracker.QuestsRead` > `WeeklyChecklist.OnGameQuests`, which stores the count with the game's time of the last
  change (`FromGame`), so last week's number reads as 0 after the reset; written to the history day of that time. Clicks
  still work and last until the next reading. The box tip says "From the game, <day time>". Every WEEKLY
  column but Supply Requests: Ascension Trial, Shugo Event, Transcendence, Battlefield wins, Collect Odyle. **Season 2
  (12-16) renumbered them** (2342xxxxx became 2344xxxxx, 2322xxxxx became 2324xxxxx; nothing was read from 12-16 until
  v0.2.71): the numbers live in `ChecklistActivities.Quests` (Ascension 234411200, Shugo 234411700, Transcendence
  232410900, Battlefield 234411600, Collect 234411300, Field Bosses 234411800). Buy Odyle (v0.2.72) is not a quest but the game's purchase limit 100339 (0x568E, `ShopLimitParser`;
  `ShopLimitProcessor` > `OdyleTracker.OnGameCounters`, which joins a waiting login quest list or goes to the character
  you are on), carried as quest id -100339 (`ChecklistActivities.ShopLimit`). Morph Odyle (v0.2.72) is morph recipe
  31070002's weekly count: 0x8D8B (a morph done, `MorphDoneProcessor`) and 0x8D8F (the morph window's counts,
  `MorphCountsProcessor`), `MorphParser`, carried as -31070002 (`ChecklistActivities.MorphRecipe`), same route. The main's 16 extra (v0.2.73) are the account's
  counters, limit 100340 and recipe 31070001 (`ChecklistActivity.AccountQuestId`, `ChecklistActivities.AccountCounter`):
  `OnGameQuests` keeps each account count once (key `game:account:<column>:count`) and each character's own count
  (`game:<character>:<column>:own`), and a main's column is own + account, from whichever character read it. A server column (Ascension) takes only the main's reading
  (`IsMainLocked` in `OnGameQuests`): the alts' lists carry the quest at 0. And Daily Dungeon, which is not a quest but counter 101 of
  0x610B/0x610C (white entries left, read like Nightmare's tickets: `CountersProcessor` > `OdyleTracker` pending reading
  or `OnDailyDungeonUpdate` > `DailyDungeonRead` > `WeeklyChecklist.OnGameDailyDungeon`, shown as 14 minus that, one
  count per server; blue ones only logged). Supply Requests daily and weekly count +1 for each FULL card handed in
  (reward 0xE23F; `SupplyRewardProcessor` > `WeeklyChecklist.OnGameDelivered`), placed on Emergency (daily) or Weekly
  by the tab ids the board 0xE256 last gave (`SupplyBoard`, `SupplyBoardProcessor`; until a board is seen after
  Hawkeye starts, a reward is only logged as `[SUPPLY] ... not counted`). A card counts once per character (every
  character gets the same cards each day; v0.2.69, before that alts' cards were taken for repeats). Cards done while Hawkeye was off are not
  known: clicks fill them. `ChecklistActivities.FromGame` says which columns the game fills. Old ticks (1) became 30 once (`Data.CollectCounts`). Logged as `[QUEST]` and `[CHECKLIST] ... from
  the game`.

## 6j. Sounds (v0.2.51)

Owner, 2026-12-05: "a sound feature, and allow users to enable it on or off for: when enemy uses defiance, when your
godstone or their godstone procs, when buff or cooldown is ready. Add a small library of sounds (like 3-5) and allow
players to preview them ... can we add our own sound by pointing to a file on the PC?"
- **Events** (`Engine/Services/Sounds/SoundEvent`): `EnemyDefiance` (`ArenaTracker.DefianceUsed`, raised where the
  Defiance timer starts: arena matches only), `TheostoneYours` / `TheostoneOnYou` (`TheostoneAlerts.Procced`, raised at
  the top of `OnHit` for any hit that is yours or on you, before the tile switch is checked), `SkillReady`
  (`TrackerIconWindow.Ready`, static, when an icon's timer goes from running to not running in the same mode: cooldown
  ready or buff ran out; skipped for a skill whose `TrackedSkill.Sound` is off). Wired in `App.OnStartup`.
- **Player:** `Hawkeye.App/Services/SoundService` (singleton). `Play(event)`: off unless `SoundAlert.On`; the same event
  again within a gap plays once (Theostone 1.5 s = `TheostoneAlerts.MergeWithin`, Defiance 0.5 s, skill ready 0.4 s).
  WPF `MediaPlayer` on the UI thread (wav, mp3, wma), volume `SoundVolume`; players kept in a list until MediaEnded.
  Errors and a missing own file are logged `[SOUND]` (a missing file falls back to Chime).
- **Library:** `SoundLibrary` makes 16-bit mono 44.1 kHz WAVs from tones (Chime, Ping, Bell, Alert, Drop), written to
  `%LocalAppData%\Hawkeye\sounds\<id>.wav` on first use (rewritten if the size differs). No sound files in the repo.
- **Settings:** `SoundVolume` (0.7), `SoundDefiance` (alert), `SoundTheostoneYours` (ping), `SoundTheostoneOnYou`
  (drop), `SoundSkillReady` (chime), `SoundPetShop` (bell, v0.2.53, section 6k): each a `SoundAlert` {On (false),
  Sound (id or "file"), File (path)}.
  Settings > Alerts (Sounds until v0.2.66; each sound row now sits under its alert, plus Shugo and cube sounds, 6l): toggle, sound buttons (a click selects and plays), "Your file" (`SoundService.PickFile`, WPF
  OpenFileDialog owned by the active window), play button, file name with Choose.

## 6k. Pets and Black Cloud Merchant (v0.2.53)

Owner, 2026-12-06: "a pet feature in extras, with an option to turn notifications on if the BCM shows a pet ... you
don't have". Pets level 1 to 3 with souls (level 2 needs 25, level 3 needs 75, a shop purchase gives 5); the
collection is shared by every character; each character has its own shop, refreshed on the hour.
- **Reading:** `Engine/Services/Pets/PetParser` (layouts in its summary and the protocol skill), processors in
  `PacketProcessing/Processors/PetProcessors.cs`: collection 0x9000 (login and zone change), souls gained 0x900D,
  souls now 0x900E, level 0x9010, shop tab 0x5691 (only when a tab is opened), purchase 0x5695.
- **Which pet a shop item gives (v0.2.54):** `PetItems`: pet items are 534,760,001 and up (`IsPetItem`); `Known(item)`
  = the checked table (`Checked`, from the owner's screenshots and purchases), else item - 534,758,999 when that is a
  real pet up to 1103, else unknown. Above 1103 the game's item order is not the pet order (no formula found; the
  public pet data has no item numbers). Learned links (`PetData.ItemPets`) win: a purchase (0x5695, then 0x900D
  within 5 s names the pet) or the user's pick (`PetTracker.Teach`). Fold learned links into `Checked` in releases.
- **Names:** `PetCatalog` (generated, 200 pets: number, English name, genus) from the public Global pet data
  (NotMeter-Pet manifest.json, 2026-11-02; scratchpad `notmeter-pet/gen.py`).
- **State:** `PetTracker` (singleton) in `%AppData%\Hawkeye\pets.json`: pets {Level, Souls}, when read, shops per
  character (the one you are on, "?" until named) with their pet items (Pet 0 = unknown), and learned item links. A
  tab from a new hour clears that character's old list; a purchase marks the offer Bought. On load, saved offers are
  relinked with the current table. `NeededPetOffered` fires once per (character, hour, listing) for a KNOWN pet not
  owned or below level 3; unknown ones never alert.
- **Alert:** `SoundEvent.PetInShop`, setting `SoundPetShop` (bell, off), gap 2 s; wired in `App.OnStartup`. Toggle on
  the Pets tab and in Settings > Sounds.
- **View:** Extras > Pets (`Pages/Components/PetsView.razor`): shops in the Odyle tab's order (hidden characters left
  out): known pets you need, "Which pet?" rows with a pick list of the 200 names, and your picks (`PetData.Picked`,
  changeable, "Not sure (clear)"), in card order with the card's place (`PetOffer.Slot`/`Count`: rank of the listing
  number in its tab = the game's layout, left to right, top row first; Pets tab six on top, four below). Then every
  pet below level 3 (missing ones as level 0, "none") sorted by souls missing. Buying a maxed pet sends no 0x900D, so
  only purchases of pets still gaining souls teach a link.
- **Card labels (v0.2.56):** `Hawkeye.App/Views/ShopOverlayWindow` (made by `OverlayManager.Start`, edit mode with
  Settings like the Defiance box). Ten card rectangles measured on the owner's 2000 x 1125 screenshots, relative to
  the frame at (270, 250), 1460 x 650; default place fitted to the main screen by height (the game's UI scales with
  height, centred). Shows the offers of `PetTracker.LastTab` (set by every 0x5691 and by a purchase) while the shop
  is still on screen (v0.2.57): 1.2 s after each new LastTab it keeps a 48 x 8 brightness grid (`Services/Windowing/
  ScreenSample`, GDI BitBlt of the desktop) of the static "Product list will refresh in" text (frame rect 580, -87,
  200 x 25) once two readings agree and have contrast; then every 0.5 s it compares (mean difference under 18 =
  same); two misses hide the labels, a match shows them again; 15 min without a match ends it. No usable reading in
  about 6 s: `ShopOverlaySeconds` timer instead. Stream page: `ShopOverlayWindow.Shown` as `/state.shop`, drawn by
  stream.js `renderShop`. A "?" shop opened this run moves to you when the game names you (`PetTracker.OnNamed`).
  Settings `ShopOverlay`, `ShopOverlaySeconds`, `ShopOverlayLeft/Top/Width`.
  Opening the shop also sends 0xE262/0xE261, and a tab click 0x5693 then 0x5691; closing sends nothing.
- **Not done:** skins (the Skins tab is read but ignored; owner: later), the odd extra byte before some shop items (skipped).

## 6l. Event alerts (v0.2.66)

Owner, 2026-12-10: "add Alerts tab which will include shugo alerts - allowed to enable disable and choose how many
minutes before the event it will appear. And let's add cube alerts there, but ditch the whole direction thing ... just a
visual cue".
- **Shugo:** `Engine/Services/Alerts/ShugoSchedule.At(nowUtc, lead)`: Soon from `ShugoAlertMinutes` (1/2/3/5/10)
  before each UTC hour, Open for the first 3 minutes of the hour. The sound (`SoundEvent.ShugoEvent`) plays as Soon
  starts, whether or not the tile is on. Neither tile nor sound while the game (process `AION2`, looked up every 5 s
  in `EventAlertWindow.GameRunning`) is not running (v0.2.70).
- **Cubes:** `CubeWatcher` (singleton) from `CubeProcessors`: 0x3634 object appeared with code in `CubeCodes`
  (1200039, and 1200041 under water since v0.2.67) = in view; 0x3635 / 0x363A / 0x8D6D for that entity = gone; nothing heard for 2 min = gone. `Appeared`
  (first cube in view) plays `SoundEvent.CubeNearby` (`App.OnStartup`). No position, distance or direction is read
  (the dev build's direction finder is retired).
- **Shows:** `Views/EventAlertWindow` (plain WPF, topmost, click-through, Theostone "Scope" tiles: ring, tag, word,
  main): Shugo amber "Starts in m:ss" with the ring running down, green "Open now m:ss to enter"; cube blue "Hidden
  cube / Look around". Edit mode (Settings > Alerts, `OverlayManager.EditArea.Alerts`) shows samples, drag saves
  `EventAlertLeft/Top`. Stream page since v0.2.68: `EventAlertWindow.Showing` as `/state.events`
  (`StreamServer.BuildEvents`), drawn by stream.js `renderEvents` (`.ev-*` in stream.css). The tiles are built once
  and only their countdown and ring are changed after (v0.2.70; rebuilding replayed the fade-in, a flicker), as are
  the Theostone tiles' fade, ring and time left in `renderTheo`.
- **Settings:** `ShugoAlert` (on), `ShugoAlertMinutes` (3), `CubeAlert` (on), `EventAlertScale` (1), `SoundShugo`
  (bell), `SoundCube` (ping).

## 7. Settings window

- **Does:** six tabs (v0.2.42; owner: "the settings menu is now very long, so split it into tabs"): General (LOOK,
  WINDOW: auto-update, opacity, lock, Close Hawkeye (v0.2.63), METER, TRAINING DUMMY, PING AND STATS), PvP (PROFILE
  LINKS: enemy server), Skill tracker, Pets (v0.2.63: shop card labels on/off and fallback timer), Alerts (v0.2.66, was
  Sounds: volume; SHUGO EVENT, HIDDEN CUBES (section 6l), THEOSTONES AND DEBUFFS, ARENA: ENEMY DEFIANCE, SKILL
  TRACKER AND PETS, each with its sound row, `SettingsPage.SoundRow`), Streaming. The tab is kept while Hawkeye runs
  (static field). Footer with the Twitch and Ko-fi links. Opens beside the meter, square, drag by its header.
- **Edit outlines per tab (v0.2.63,** owner: "let those appear only if specific tab is selected for those areas
  instead of all at once"): `OverlayManager.SetEditArea` (the page calls it on open and on each tab change); Skill
  tracker = tracker icons, Alerts = Theostone, Defiance and event alert boxes (v0.2.66; was PvP), Pets = shop card
  labels, other tabs none.
- **Files:** `Hawkeye.App/Pages/SettingsPage.razor`, `Pages/Components/`, styles in
  `wwwroot/css/hawkeye.css`, window in `Services/Windowing/BlazorWindow.xaml(.cs)`.

## 8. Game data

- **Does:** skill, class, mob names and icon ids (`Hawkeye.Core/GameData/Assets/*.json`); icons are
  downloaded from the game's public CDN on first use and cached in `IconCache/Skills/` next to the exe.
- **Files:** `Hawkeye.Core/GameData/`, `Hawkeye.Core/Data/SkillIconCache.cs`.
