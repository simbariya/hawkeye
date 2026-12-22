# HANDOFF - CURRENT SESSION

Append-only running record. Write DURING the work, not after: a session that dies mid-batch is
resumed from here. The CHECKPOINT block at the END is the live state; everything above it is history.

## Session 2026-11-20 (first session)

- Studied the RATmeter app the owner used (logs, debug symbols, settings), then its GPL-3.0 source.
- Forked to `simbariya/AIon2-Dps-Meter` (public), cloned to `my-meter`, branch `skill-tracker`.
- Installed the .NET 10 SDK (10.0.404) with winget.
- Built the skill tracker; owner then asked for: closer layout, square corners, Deadshot drag fix,
  Cooldown/Buff mode per skill, rename and strip to meter + opacity + drag, ping/FPS/CPU/RAM with
  switches, a new logo, and this documentation system copied from Korathia.
- Name chosen by the owner: **Hawkeye**. Logo chosen: **option 2** (crosshair eye) from
  `C:\Users\Bison\Documents\Aion 2 DPS meter\icon-options\hawkeye-icon-sheet.png`.
- Spend: one gpt-image-2 image, $0.165, authorised by the owner ("use my openai credits").
  The key is read from the Korathia repo's `.env`; it was never copied into this repo.

## CHECKPOINT (2026-11-20, end of session 1)

- **Tree:** all v0.1.0 work is in the working tree of `my-meter` on branch `skill-tracker`.
  NOTHING IS COMMITTED. Git has no user name/email configured for this repo; the owner has not
  said which identity to use. Ask before the first commit. Push only on the owner's word.
- **Gates at this point:** `dotnet build Hawkeye.slnx` clean; `dotnet test` 5/5 pass; app launches,
  locks onto the game traffic, live ping shown; meter and icon visuals checked in the render
  harness; drag fix proven in the harness.
- **Open, needs the owner in game** (`hawkeye-validation-and-qa` section 3):
  1. DPS rows during a real fight (training dummy) vs the in-game damage numbers.
  2. A Ranger cooldown icon darkening and counting down after a cast.
  3. Marking Shot in Buff mode: does a buff/mark event arrive, with which id?
  4. FPS when Hawkeye is run as administrator.
  5. Drag an icon that existed before Settings opened (the Deadshot case) in the real app.
- **Known inherited weakness:** damage-message decode failures (see SYSTEMS section 2). Measure
  with `RecordPackets` on a dummy fight before trying to fix.
- **Owner preferences learned:** one look only, square corners, keep it simple, plain-language
  explanations, show visual choices as images.

## CHECKPOINT (2026-11-20, v0.1.1) - supersedes the one above

- Owner reported: Marking Shot buff icon never counted down; Hawkeye crashed twice.
- Crash (I8): Windows event log showed the WebView2-disposed error; reproduced in a harness and
  fixed (deferred close + logged safety net). Proven at the harness rung, not yet in the real app.
- Buff (I9): most likely cause is Hawkeye not knowing which entity is the owner when started
  mid-session. Fixed by identifying the owner from cast + cooldown echo, and accepting tracked buffs
  from anyone until known. Unit-tested (10/10). NOT yet proven in game.
- NEXT, with the owner in game: start Hawkeye, cast Deadshot once, then Marking Shot, then read the
  log for `[ME]`, `[TRACK] buff Marking Shot` and `[SEEN]` lines. If no `[TRACK] buff` line appears
  but a `[SEEN]` line does, Marking Shot's effect uses a different id: point the tracker at it.
- Still nothing committed; git identity still not given.

## CHECKPOINT (2026-11-21, v0.1.2) - supersedes the ones above

- Owner confirmed in game: v0.1.1 buff tracking and crash fix work.
- Owner reported: meter timer jumped between fights, another ranger shown as "you", Marking Shot
  (Buff mode) "also showing cooldown". One mechanism for all three: I10 (the I9 guess overrode the
  login identity). Fixed; 22/22 tests. NOT yet proven in game.
- Also built (owner requests): total damage and deaths switches (deaths per boss across pulls),
  dummy Timed 1/2/3 min and Start/Stop, coloured ping, clickable FPS restart-as-admin, cut-out logo
  over the frame corner, no resize grip (edge resize), tracker icons only in boss/dummy fights with
  an "Always show" switch. Confirmed by code + data: only bosses (1,344) and dummies (164) in
  mobs.json open a fight.
- The owner's Hawkeye was running during the build, so the normal output folder still holds
  v0.1.1. Verified build is in the session scratchpad. NEXT: owner closes Hawkeye, then
  `dotnet build Hawkeye.slnx` and relaunch.
- NEXT in game: exactly one `[ME]` line or none per run; meter stays on your fight; edge resize;
  FPS click; a wipe shows deaths; dummy START/STOP; icons appear on the first boss hit.
- Still nothing committed; git identity still not given.

## CHECKPOINT (2026-11-21, after packaging) - supersedes the v0.1.2 one

- Git identity given (repo-local): Simba. First commit `4702a6e` on `skill-tracker`, LOCAL ONLY,
  NOT pushed. The 3 Korathia-derived skills are kept out of git via `.git/info/exclude`.
- Friend zip: `C:\Users\Bison\Documents\Aion 2 DPS meter\release\Hawkeye-0.1.2-win-x64.zip`
  (69.7 MB, .NET bundled). Launch-tested: locked onto game traffic.
- "Logo too big" (owner, after restarting): they ran the Debug folder that could not be rebuilt
  while Hawkeye was open, so old meter markup met new CSS; `--logo-size` was undefined there and
  the image showed at its natural 128 px. Debug output rebuilt 00:43; awaiting the owner's look.
- GPL: before the zip goes beyond one friend, push the source so the README's source link holds.

## CHECKPOINT (2026-11-21, v0.1.3) - supersedes the ones above

- Owner: buff sometimes not renewing (I11, worked around, cause open), whole-second countdown,
  status line to the bottom, no scrollbar, meter a bit smaller. All done; 23/23 tests.
- Packages: `..\release\Hawkeye-0.1.3-small.zip` (11.8 MB, needs .NET 10 Desktop Runtime).
  Older 0.1.2 zips and folders are stale; the owner's running copy (elevated, pid 19572 at 00:47)
  is the 0.1.2 small build from `..\release\Hawkeye-small`.
- NEXT in game: after a session, grep the log for `[BUFF-SKIP]` and `[BUFF]` types near any
  recast that got no `[TRACK] buff` line, to decode the I11 variant.

## CHECKPOINT (2026-11-21, v0.1.4) - supersedes the ones above

- Owner asks done: no fight total/deaths line, fit height to group (5 rows max), cooldown sweep
  follows cuts, outlined countdown, DPS "138k/s". 26/26 tests. Visuals checked in harnesses.
- The owner was running the Debug build (pid 43316) during the build, so the Debug folder holds
  v0.1.3 DLLs; its wwwroot is served from source, so a restart WITHOUT a rebuild mixes old code and
  new CSS (the I-logo trap). NEXT: owner closes Hawkeye, then `dotnet build Hawkeye.slnx`.
  Meanwhile a clean 0.1.4 build is in `..\release\0.1.4\Hawkeye` (zip 11.4 MB).
- Not proven in game: fit height with a real party message, the cooldown sweep on a real cut.

## CHECKPOINT (2026-11-21, pushed) - supersedes the ones above

- PUBLISHED: https://github.com/simbariya/hawkeye (public, standalone, not a fork; branch `main`),
  pushed on the owner's word ("push to git, as long as it's a separate project"). CI green
  (build + 26 tests, run 44849994200). Remotes: origin = hawkeye, fork = old GitHub fork (not
  pushed to any more), upstream = RATmeter.
- Version label on the meter (beside the logo) and in Settings, from the csproj <Version>.
- Owner runs `..\release\0.1.4\Hawkeye\Hawkeye.exe` (elevated). Debug output rebuilt and current.
  Share zip: `..\release\Hawkeye-0.1.4-small.zip` (built from `..\release\0.1.4-share`, has the
  version label and the new source link).
- Pushing again: only on the owner's word each time (CLAUDE.md rule 5).

## CHECKPOINT (2026-11-21, v0.1.5) - supersedes the ones above

- Built on request: combat analysis window (click a meter row; layout from the game's own window),
  history of the last 50 fights + kept-forever folder, and "someone else's fight never replaces
  yours" (meter shows your last fight from history between fights). 31/31 tests; analysis window
  checked in a render preview. NOT yet seen in game.
- Odyle tracking is designed but waits on a recording session with the owner (steps in the chat:
  close Hawkeye, set RecordPackets, relog/zone, search the unpacked stream for 360 and 2000).
- Local commits after the last push: not pushed. Push only on the owner's word.
- Packages: `..\release\Hawkeye-0.1.5-small.zip`. Owner runs `..\release\0.1.4\Hawkeye\Hawkeye.exe`.

## CHECKPOINT (2026-11-21, v0.1.6) - supersedes the ones above

- Streamer mode built (OBS Browser Source at http://localhost:7777/). Page verified in headless Edge
  with fake state; HttpListener on localhost verified without admin. NOT yet seen in OBS or with the
  real app running (avoided popping a test copy over the owner's game).
- Odyle recording session still pending. Pushes pending since 032bff4: ask the owner.

## CHECKPOINT (2026-11-21, v0.2.4) - supersedes the ones above

- LOOKS SETTLED: owner on Monolith v0.2.4: "ok that's a winner". Monolith = matte warm charcoal,
  faint grain, soft corner light, rows in a recessed well, tone-on-tone bands (no hairlines),
  compact 21 px rows. Aurora and Graphite & Vermilion stay as backups in Settings > Look.
  Owner's taste, in order: MINIMAL first, then matte and layered (Korathia card lessons), warm,
  readable; no lines-for-the-sake-of-lines, no neon, no clutter.
- Odyle: login, switch and live spends (0x610C) read; refill estimate WAITING on the owner:
  the cleric's full "695 (+?)" and the refill countdown/interval (refill adds 15 to CURRENT).
- Not pushed since 032bff4 (many local commits). Push only on the owner's word.
- Latest package: ..\release\0.2.4 and Hawkeye-0.2.4-small.zip.

## CHECKPOINT (2026-11-21, v0.2.6 RELEASED) - supersedes the ones above

- PUBLISHED on the owner's word: GitHub release v0.2.6 (https://github.com/simbariya/hawkeye/releases/tag/v0.2.6)
  with Hawkeye-0.2.6-win-x64.zip (.NET included, 68.5 MB) and Hawkeye-0.2.6-small.zip (needs the
  .NET 10 Desktop Runtime, 12.5 MB). CI green. Built from ..\release\0.2.6-github (fresh folder).
- Release recipe: publish small (--self-contained false) and full (--self-contained true
  -p:IncludeNativeLibrariesForSelfExtract=true), single file, DebugType=None; drop the WebView2 xml
  files; add LICENSE.txt and packaging/READ ME FIRST.txt ({VERSION} replaced); zip the Hawkeye folder;
  `gh release create vX.Y.Z` with both zips. Asset names must stay Hawkeye-<ver>-win-x64.zip and
  Hawkeye-<ver>-small.zip (the planned auto-updater will look for them).
- NEXT (owner asked): Clear button on the left strip; auto-update from GitHub releases.
- Local branch backup-before-scrub holds the pre-scrub history (character names): never push it.

## CHECKPOINT (2026-11-21, v0.2.7 built, NOT released)

- Clear button and auto-update built; 53/53 tests (the install script is run for real by a test).
- Local zips in ..\release\0.2.7-github. NOT pushed, NOT released: needs the owner's word.
- 0.2.6 has no updater: the owner installs 0.2.7 by hand once; from then on releases arrive by
  themselves. The first real end-to-end update proof comes with the release after 0.2.7.

## CHECKPOINT (2026-11-21, v0.2.11) - supersedes the ones above

- Live on GitHub: v0.2.11 (latest). PvP mode (crossed swords on the left strip): kills, deaths,
  assists (inferred), AP and rank points gained. SYSTEMS 6f; messages in the protocol skill.
- v0.2.9 and v0.2.10 are BROKEN (no meter window, I15) and still listed as releases. Anyone on them
  must unzip 0.2.11 by hand once. Owner was offered deleting them; not asked for yet.
- I14 is a wrong diagnosis on record; the 3 s restart waits it added are harmless.
- Open: confirm an assist against a called-out one; owner to run 0.2.11 from
  `..\release\0.2.11-github\full\Hawkeye` (his old folders hold broken 0.2.9).
- Release gate now includes starting the packaged exe (build-and-run skill, step 4).
- This checkpoint commit is local only (its push was not part of the owner's "PUSH").

## CHECKPOINT (2026-11-21 evening, v0.2.15 live) - supersedes the ones above

- Live on GitHub: v0.2.14. PvP mode complete: kills/deaths/assists (mob kills ignored), AP and rank,
  End session + History > PvP tab, who-was-it lists, shugo.gg profile popup (on stream too),
  Settings > PvP > Enemy server, remembered totals for the first kill.
- v0.2.15 (tracked skill tick box) released on the owner's word ("push latest to github"), with the
  full documentation pass (START HERE, SYSTEMS 4/6/7, changelog, protocol skill).
- Next session, needs the game running:
  1. First kill exact: start the recorder BEFORE the owner logs in (or goes to character select and
     back); search the login data for his AP total (0x561B values) and rank total.
  2. Target combat power / gear score: the owner targets one player and gives the exact numbers
     Questlog shows; search for them. May be an online lookup instead (official character site).
- Flaky once: UpdateInstallerTests failed in one full run right after a build, passed 6 times after.
  If it fails again, capture which assertion.

## CHECKPOINT (2026-11-22 midday, v0.2.15 live, 0.2.16 local) - supersedes the ones above

- Local, NOT pushed: 0.2.16 = rank line in the PvP panel (class rank, RP to the next rank, hover:
  overall rank, lifetime K/D/A, next update) + exact first-kill AP/rank from the login data; fight
  history 100 (was 50); History > PvP > Select to delete several sessions. 86 tests.
  Parsers replayed against the owner's recorded login (scratchpad `login-1122`, never in git): every
  number matched. Not yet seen live in the app: needs a login with 0.2.16 running.
- Checked: the game does NOT resend the ranking at the hourly update (recording `rank-hour` spans
  13:28 to 13:56: only rank point totals came). The line dims after the update time and says to open
  the PvP ranking in game. Confirmed 14:13: opening the PvP ranking sends 0x8D55 type 1 (class top
  500) and both 0x8D57 lines (recording `rank-open`).
- Still open: target combat power / gear score (needs one target's exact numbers).

## CHECKPOINT (2026-11-22 afternoon, v0.2.16 live) - supersedes the ones above

- v0.2.16 released on the owner's word ("push it"): PvP rank line (dims after the hourly update; open
  the PvP ranking in game to refresh), exact first-kill AP/rank from login data, fight history 100,
  History > PvP > Select, update check every 30 min while open. Packaged exe started clean before
  release (only the expected streamer-port warning from the owner's running copy). 86 tests.
- Not yet seen live in the app: the rank line and first-kill numbers with 0.2.16 itself running at a
  login (the parsers were replayed against recordings with every number matching).
- Still open: target combat power / gear score (needs one target's exact numbers).

## CHECKPOINT (2026-11-22 afternoon, v0.2.16 live, 0.2.17 local) - supersedes the ones above

- Local, NOT pushed: 0.2.17 = Theostone alerts (yours / hitting you, Settings > PvP) + rank line always
  shown with "open Abyss Rank" nudges. Also the unpushed docs commit about `gh release -R`. 90 tests.
- Not seen live: the alerts in a real fight (the decode path is the one that already credits Theostone
  damage in fights; the recording shows both directions).
- Flaky: UpdateInstallerTests.WaitsForTheAppToExit failed again right after a build ("old exe" still
  there); passed on rerun. Its wait is too tight for a busy disk: widen it if it fails a third time.
- Still open: target combat power / gear score; Theostone alerts on the stream page.

## CHECKPOINT (2026-11-22 afternoon, v0.2.17 live) - supersedes the ones above

- v0.2.17 released on the owner's word ("push it"): Theostone alerts + rank line always shown. Packaged
  exe started clean (streamer-port warning only, from the owner's running copy). 90 tests.
- The owner's copy is on 0.2.16, so it should offer 0.2.17 within 30 minutes (first live use of the
  new periodic check).
- Not seen live yet: Theostone alerts in a fight; the rank line with 0.2.17 at a login.
- Still open: target combat power / gear score; Theostone alerts on the stream page.

## CHECKPOINT (2026-11-22 afternoon, v0.2.17 live, 0.2.18 local) - supersedes the ones above

- Local, NOT pushed: 0.2.18 = ranking remembered per character across restarts (the game sends it once
  per hourly update), "reached" shows "official at HH:mm". 91 tests. Plus the docs commit "v0.2.17
  released".
- Not seen live yet: Theostone alerts in a fight; the remembered rank after a restart.
- Still open: target combat power / gear score; Theostone alerts on the stream page.

## CHECKPOINT (2026-11-22 15:00, v0.2.18 released) - supersedes the ones above

- v0.2.18 released on the owner's word ("yep push it"): ranking remembered across restarts. Packaged
  exe started clean apart from the known item below. 91 tests.
- Known, OLD (not from 0.2.16 to 0.2.18): damage messages 0x3804 sometimes fail to parse ("Need 1 bytes
  but only 0 remain" in DamagePacketProcessor.Parse, the inherited reader): 141 in one log on
  2026-11-21, 36 today in the owner's copy. Those hits are skipped. Next: capture a few failing
  messages and see which layout the reader does not know.
- Still open: target combat power / gear score; Theostone alerts on the stream page.

## CHECKPOINT (2026-11-22 afternoon, v0.2.18 live, 0.2.19 local) - supersedes the ones above

- Local, NOT pushed: 0.2.19 = Theostone alerts in their own draggable box (default; or on the meter),
  size and duration settings, debuffs on you stay until they end (0x382C removal), all on the stream
  page. 94 tests; the window rendered off-screen with the harness (scratchpad `theorender`).
- Not seen live yet: the alert box in game, a real cleanse ending an alert, the stream page drawing it.
- Known OLD: damage message parse errors (see the v0.2.18 checkpoint).
- Still open: target combat power / gear score.

## CHECKPOINT (2026-11-23, v0.2.19 live)

- v0.2.19 released (GitHub release v0.2.19, both zips; packaged exe smoke-started: locked on, synced, remembered rank loaded, no errors).
- Still not seen live: the alert box in a real fight, a cleanse ending an alert, the stream page drawing it.

- 0.2.20 local, not pushed: Settings footer Support button now opens the owner's Ko-fi (Branding.SupportUrl).
- v0.2.20 released 2026-11-23 (Ko-fi Support button); packaged exe smoke-started clean.
- 0.2.21 local, NOT pushed: Theostone tiles with words (Silence, Damage 1%...), Poison/Bleed ticks on the tile,
  your debuff on an enemy counts down; 100 tests; WPF tiles rendered (scratchpad theorender) and the CSS tiles
  in headless Edge (scratchpad meterpreview/tiles.html). Not seen live yet.
- v0.2.21 released 2026-11-23 (Theostone tiles); packaged exe smoke-started clean.
- 2026-11-23 cleanup (owner asked): release folder down to 0.2.21-github\full (running copy); old RATmeter
  install folder and all bin/obj deleted (6.65 GB to 218 MB); GitHub releases v0.2.6 to v0.2.20 and their tags
  deleted, v0.2.21 is the only one. New release routine in hawkeye-build-and-run section 4.
- 0.2.22 local, NOT pushed: tiles say YOU, word coloured by grade (green/blue/gold), CRIT / DOUBLE tags; 102 tests;
  rendered both versions (theorender, meterpreview/tiles.html).
- 0.2.22 also: the attacker's name is the tile's top line instead of ON YOU (bottom line no longer shows it).
- v0.2.22 released 2026-11-23 (YOU / attacker name, rarity colours, CRIT / DOUBLE); smoke start clean; GitHub v0.2.21
  deleted (only v0.2.22 left). Owner runs release\0.2.21-github\full (updates in place); release\0.2.22-github\full
  is a spare copy.
- 0.2.23 local, NOT pushed: dummies remembered by entity id (known-dummies.json; owner's file seeded with 10 from
  recordings), so a restart next to a dummy still records it. Cause found from the logs: last dummy fight saved
  22nd 15:23, update restarts mid-game on the 23rd. Owner now runs release\0.2.22-github\full (he started it by
  hand at 12:29), so that folder must stay; 0.2.21-github is the spare now.
- 0.2.23 also: tracked buffs before you are known need your own cooldown start (crowd Marking Shot fix); you are
  named from characters.json after a mid-game restart; meter loop survives a bad frame, EntityTracker maps are
  concurrent. 109 tests. Not seen live yet.
- 0.2.23 also: Theostone alerts in the "Scope" style (owner picked C of 4 mock-ups, scratchpad
  meterpreview/theo-styles.html); boss deaths per pull; details header opaque. 110 tests. Not released.
- v0.2.23 released 2026-11-23 13:13; smoke start clean; GitHub v0.2.22 deleted (only v0.2.23). Local: release\0.2.22-github (owner's install, updates in place) and 0.2.23-github (spare).
- 0.2.24 local, NOT pushed, NOT released: capture no longer sticks on a wrong port (owner switched to a ranger,
  Hawkeye locked onto port 443 at 14:10 and stayed blank). 10 s hit window, 45 s keep-alive proof, 5 min skip;
  resync searches inside the data. 113 tests; replayed raw-copy*.txt recordings (scratchpad syncreplay). The
  owner's install now runs from release\0.2.23-github\full (log 13:14), so 0.2.22-github is the spare. The 0.2.23
  log showed `[DUMMY]` recall working live (entities 31692 and 27610 at 13:14 to 13:15).
- v0.2.24 released 2026-11-23 15:08; smoke start locked 13328 and synced (only the old 0x3804 "Need 1 bytes"
  errors); GitHub v0.2.23 deleted (only v0.2.24). Local: release\0.2.23-github (owner's install, running since
  13:14, updates in place) and 0.2.24-github\full (spare); 0.2.22-github deleted. Awaiting in-game proof of I16.
- 0.2.25 local, NOT pushed: AP found by key 0x37703323 (offset 14), not the per-character number at 6 (Chanter
  farming AP never counted). 114 tests.
- ARENA MODE requested (owner 2026-11-23): opponent CP/GS on load, enemy Defiance cooldown tracker, session
  wins/losses/rating like PvP mode, maybe combat record. Recording scratchpad arena-1123 (1v1 vs a Sorcerer, won
  3-0). Decoded: E319 roster (name, server, rating), E325 kill (killer key, victim key), E326 score per round,
  E328 result + new rating, E32A your rating/wins/losses per arena mode at each zone change; Defiance = skill
  XX26xxxx etc. named "Defiance" (Sorcerer 15240000): 0x3802 cast + 0x382A 5 s buff + 0x382C cleanse.
  WAITING on the owner: CP/GS ground truth, Defiance cooldown, what "combat record" means.
- v0.2.25 released 2026-11-23 15:3x (AP by key); smoke start clean; GitHub v0.2.24 deleted.
- 0.2.26 local, NOT pushed, NOT released: ARENA MODE built (Arena tab in the PvP panel, auto on match load,
  opponent + rating, Defiance countdown from the cast's own cooldown, score, session W/L/rating, stream page).
  Replayed arena-1123 through it (scratchpad arenareplay): right score, Defiance 51.3 s, win +25. Preview:
  scratchpad meterpreview/arena.png. 120 tests. Still waiting on the owner for CP/GS ground truth; "combat
  record" meaning not answered (session W/L/rating built; no saved history yet).
- v0.2.26 released 2026-11-23 16:1x (arena mode); smoke start clean; GitHub v0.2.25 deleted.
- I17: the 0.2.26 cleanup deleted the files of release\0.2.25-github while the owner's Hawkeye ran from it (since
  15:44); restored from the 0.2.26 package the same minute. Local now: 0.2.23-github (old, not running),
  0.2.25-github (owner's install, running), 0.2.26-github\full (spare). Check the newest log before deleting.
- 0.2.27 local, NOT pushed: arena Wins/Losses list (PvP window, Arena mode), enemy Defiance box (draggable,
  Theostone style; render scratchpad defrender/*.png). Owner runs release\0.2.26-github\full since 16:12.
  Recorder running into scratchpad select-1123 (30 min from ~16:25): owner asked to select players whose CP/GS
  questlog shows, to find where CP/GS arrive (not in the arena recording: no message about the opponent holds it).
- v0.2.27 released 2026-11-23 16:2x; smoke start clean; GitHub v0.2.26 deleted. Owner: release and push by default from now on (CLAUDE.md rule 5).
- 0.2.28: arena finds you by key (E343 / result), not name (a 3-2 win read "lost 0-5" after a restart); shugo
  links from each player's server id (EU = ServerMap id + 300); Arena view without Defiance rows. 127 tests.
- 0.2.29: arena profile links only from a known server slug (no Settings fallback); server code shown in the
  list. Unknown on shugo: TAH 1311, PER 1313, BAB 2318 (ask the owner for their shugo.gg server names).
- 0.2.30: one-letter arena names (opponent "X" was missed). 130 tests.
- 0.2.31: 2318 = eu-zikel; server shown by name/code/#id; [ARENA] log has server ids. Recorder arena-1723 running 60 min from 17:2x.
- 0.2.32: arena server = the one after the name (current); only profile-checked servers named; Korean codes dropped (wrong for global).
- 0.2.33: servers 1302 Nezekan, 2304 Lumiel. Unnamed: 1303, 1311, 1313.
- 0.2.34 (2026-11-25): skill levels from 0x5100 stamped into history fights; Compare window (History > Fights >
  Compare); analysis / Compare / History resizable with remembered size, analysis scrolls both ways. 146 tests.
  Renders: scratchpad meterpreview/compare.png. NOT verified: whether a gear change (skill-level bonus) re-sends
  0x5100 without a teleport; the live windows were not clicked through (no scripted input), only rendered.
- v0.2.34 released 2026-11-25 15:29 UTC; smoke start clean (LOCKED, SYNCHRONIZED); GitHub v0.2.33 deleted (final
  downloads: full 2, small 1, one full was the owner's own update). The 0.2.33 small asset was misnamed
  `-win-x64-small.zip` (updater wants `-small.zip`), so small-package users skipped 0.2.33; 0.2.34 is named right.
  Owner runs release\0.2.28-github (updated in place, PID started 23 Nov 19:19). Spare: 0.2.34-github\full.
- 0.2.35 (2026-11-26): CP after each name on the meter (and stream page). Group CP from 0x9702 (already parsed,
  never shown), own CP also from 0x3656. Checked by replaying odyle-spend (scratchpad partyreplay): group members'
  rows got their CP; the owner's matched 0x3656. Render: scratchpad meterpreview/cp.png. Arena opponents and
  strangers: still no CP in any message. 151 tests.
- 0.2.36 (2026-11-26): enemy Defiance tracked only with PvP mode on (battlefield sends the arena roster E319, 2
  "enemies", you not found, then every Defiance caster was added). A battlefield still switches the meter to the
  arena view by itself (not asked to change). 153 tests.
- 0.2.37 (2026-11-26): CP green without the "CP" word; DPS bold in all three looks. Render: scratchpad meterpreview/cp.png.
- 0.2.38 (2026-11-26): pop-up tracker icons (At 3/5/10/15 s), debuffs on you in the Theostone box, potion
  cooldowns (Healing 10 s, Life 30 s, measured), debuff Theostone procs fixed (mask 0 hits; buff caster misread).
  166 tests. Replay harness: scratchpad debuffreplay (pvp-run: ~150 debuff tiles in 30 min). NOT verified in game:
  the pop-up timing on screen, the potion lengths against the game's tooltip, debuffs in PvE. Unnamed general
  effects 10000020..10000080 show "Debuff": ask the owner what they are when seen. Still open: opponent rankings
  (General / Marshal titles): not looked into yet.
- 2026-11-26 (after 0.2.38): local add-on hook (LocalExtras / ILocalExtra, PacketDispatchService.Seen, LOCAL_BUILD
  skips auto-update), not released yet: it rides the next version. The owner's own local add-ons are documented on
  his PC outside the repo (see the local memory note). Every new version: the public release as always AND a local
  build for the owner; before zipping the public one, confirm it holds no local add-on classes. 166 tests.

- 0.2.39 (2026-11-27): debuffs on you classified (owner: "can debuff on you be classified? instead of just
  debuff"). The unnamed general effects are now named by what they do: `StatusKinds` (Engine/Services/Theostone).
  Found by reading the causing skill from the buff message ([caster][u8][u32 skill]) on every general effect in the
  pvp-run and arena recordings, then the skills' effects on metabot.gg; lengths match (Poach Root 2 s = 2000 ms,
  Smoke Bomb Blind 5 s = 5000 ms, Shadowstrike Stun 3 s = 3000 ms). 10000080 = Silence is the one LIKELY guess
  (Shadowstrike's Seal 5 s). pvp-run replay: 0 "Debuff" tiles left (26 now Stun/Root/Knockdown/Slow/Blind/Silence).
  Rides with the local add-on hook above. 170 tests.
- 0.2.39 released 2026-11-27 12:02 UTC (smoke start clean: LOCKED, SYNCHRONIZED, no UI errors; public exe checked
  free of local add-on classes); GitHub v0.2.38 deleted. I17 HAPPENED AGAIN: the cleanup deleted
  release\0.2.38-github, which the owner had started Hawkeye from at 11:40; restored at once from the 0.2.39
  package (29 files, wwwroot/GameData unchanged since 0.2.38), no errors in his log. He runs
  release\0.2.38-github\full\Hawkeye (public, will update itself to 0.2.39 on restart). Spare: 0.2.39-github\full.
- 0.2.40 (2026-11-27): minimise button on the meter header (owner: "can we add a minimise button next to X").
  `MeterViewModel.Minimize` sets the main window Minimized (it has a taskbar button: WS_EX_APPWINDOW); stream page
  omits the meter while minimised. Checked: test copy minimised and restored from outside (ShowWindow), screenshot
  after restore drew normally (scratchpad min_after.png); UI Automation cannot reach buttons inside the web view, so
  the click itself was not scripted. 170 tests.
- 0.2.41 (2026-11-27): arena profile links for 19 more EU servers (owner: "no link, because the server is seen as
  #xxxx"). 1316 Bakarma and 2305 Marchutan checked on real profiles; the rest from global id = Korean id + 300,
  each EU name checked to exist at shugo.gg/leaderboard/global/eu-<name> (an unknown slug shows the generic board).
  No EU server for TAH, PER, NEM, HAD; Atiel, Kochi, Zemurru exist but match no code for sure. Next: read
  "(unknown, ...)" in the [ARENA] match log lines, look the names up, add the ids. 175 tests.
- 0.2.42 (2026-11-27), five asks in one: (1) arena history: `ArenaHistory` (arena-matches.json) fed by
  `ArenaTracker.MatchEnded`, History > Arena tab; (2) debuffs on you only from a caster fighting you
  (`TheostoneAlerts.OnFight` from every 0x3804 header; pvp-run: 124/124 real debuffs kept, buff_types.py showed the
  type byte (19) is the same for allies' buffs and debuffs, so it cannot tell them apart); (3) Defiance only in arena:
  >20 casters in a match = battlefield (`BattlefieldCasters`), PvP-mode rule and `WorldPvpOn` removed, strangers never
  added; replays: arena-1723 W5 L5, select-1123 W4 L2, arena-1123 W1 L0, Defiance still tracked; (4) pop-up icons
  ignore the boss-fight rule (`PopUp.OnScreen`), "Show" line per tracked skill; (5) Settings tabs. Render:
  scratchpad meterpreview/ui42.html. NOT verified in game: a battlefield (no recording has one; the 20-caster line is
  a guess from 1v1 numbers, a 3v3 may come closer), a siege, pop-up icons live. 183 tests.
- 0.2.43 (2026-11-28): mantras and cleric buffs showed as debuffs: they are 0x3804 with mask 0 from the chanter, and
  0.2.42's OnFight took any non-heal hit as a fight. Now a player's skill on you needs mask 4 to 7 (`hurt`); yours and
  monsters' count always. Checked with scratchpad mantra_scan.py, foe_rule.py, debuffreplay (old vs new build):
  pvp-run 196 = 196, arena-1123 102 to 0, odyle-spend 134 to 90. Header, not Parse: Parse throws on some real hits
  (pvp-run 19:25:35 Poach, mask 0x36). Owner's "debuff pop up when there's no debuff": most likely the same (ally buffs
  named "Earth Punishment" etc.); not confirmed. Still shown and unverified: a monster effect with no name in the game
  data (Odyle, id 1606870, 5 to 20 s) as "Debuff". 186 tests.
- 0.2.44 (2026-11-28): weekly checklist in Extras (SYSTEMS 6i). Character list 0x3626 decoded (protocol skill);
  scratchpad listcheck/ reads the owner's two recorded lists right (5 named of 6 entries; the 6th has no name).
  Render: scratchpad meterpreview/make_checklist.py -> checklist.png. Assumptions to confirm with the owner/in game:
  reset 07:00 UTC (daily) and Wednesday (weekly); Nightmare +2 at the daily reset; Duty/Commands/Abyss per server;
  Morph/Buy weekly. Not verified live: clicks, drag and drop inside WebView2, a login filling the rows. Next asked
  for: highlight when a tick does not match what the game shows (automation).
- 0.2.45 (2026-11-28): drag fixed with mouse events (HTML DnD never starts in WebView2 here); proven LIVE with the
  debug-port method now in hawkeye-validation-and-qa section 2 (scratchpad dragtest.py, dragtest.png): order changed,
  click +1, right click -1, headings fit. Corridor = one box, siege reset Thu/Sat 21:00 UK. Duty/Commands/Abyss on
  the main's row only (IsMain: starred or first row of the server). Kinah 1M daily. Defiance removed from the stream
  page (StreamServer, stream.js). App keeps WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS already set. 196 tests.
- 0.2.46 (2026-11-28): Supply Requests daily and weekly count to 10. Recording switched on (RecordPackets) for the
  owner to open the Nightmare page on characters with known ticket counts: find the ticket count in the capture
  (next step: Nightmare tickets read from the game instead of set by hand).
- 0.2.47 (2026-11-28): Nightmare tickets = counter 4 of 0x610B (value + blue extra), proven on 3 characters the owner
  read out (scratchpad nm-1128/, counters_scan.py); read at every login/switch into the checklist. Daily Dungeon 14 a
  week. Live screenshot of the real window: scratchpad extras_live.png (test copy of checklist.json, restored).
  RecordPackets is still ON (owner's settings): next, a Nightmare run while recording, to find the ticket-use message
  and take tickets off by itself; then switch recording off (close Hawkeye first, see scratchpad record_off.ps1).
- 0.2.48 (2026-11-28): run found: 0x610C counter 4 (numbered form) at the end of the owner's run (5 -> 4), on the
  instance's own connection (Client:56108; parse every stream key). Replay: scratchpad `listcheck nightmare
  nm-1128/msg-56108.txt` gives 5 then 4. Recording to be switched off when the owner next closes Hawkeye.
- Recording switched off 18:40 (owner closed Hawkeye). Stream check on 0.2.48: /state has `theo`, no `defiance`.
- 0.2.49 (2026-11-28): Daily Dungeon shared per server (`ChecklistScope.Shared`). Not seen in game whether the
  game's own 14 really is per server (owner's word). One test run in nine had one failure that did not repeat
  (name not caught); watch for a flaky test. Live (packaged 0.2.49, debug port, scratchpad dd_live.py): two clicks
  on one character's box showed 2/14 on all four rows of that server; checklist.json restored after.

## CHECKPOINT (2026-12-01, v0.2.50) - supersedes the ones above

- 0.2.50: Extras > History (checklist kept per game day, daily % per day, weekly % line and column, per character by
  week; `ChecklistHistory`, `ChecklistHistoryView`) and Odyle tab reorder/hide (`OdyleTracker.Move/SetHidden`, Order and
  Hidden in characters.json). 209 tests. Rendered off-screen with real component markup from COPIES of the owner's
  files: scratchpad `hist/` (harness = Blazor HtmlRenderer console app referencing Hawkeye.App; `shoot.py` wraps the
  fragment in the real CSS bundle and screenshots it with headless Edge). Reusable for any Razor page; needs no test
  instance, so it is safe while the owner plays.
- Smoke start of packaged 0.2.50 clean (LOCKED, SYNCHRONIZED, 0 UI errors; only the streamer-port clash with the
  owner's copy). Public exes checked free of CubeExtra; dev build `release\dev-0.2.50\Hawkeye` has it.
- IMPORTANT for the owner: he runs `release\dev-0.2.49` (no auto-update). Until he switches to `dev-0.2.50`, that old
  build will drop the History block from checklist.json on its next save (it does not know the field), and its Odyle
  tab ignores the new order. Counts themselves are safe either way.
- NOT verified live: dragging and hiding on the Odyle tab in the real window; the History tab clicking a week open.
- Open (unchanged): checklist mismatch highlight (next asked feature), reset times 07:00 UTC / Wednesday unconfirmed.

## CHECKPOINT (2026-12-05, v0.2.51) - supersedes the ones above

- 0.2.51, four asks: (1) pop-up steps 2/3/5/10 (saved 15 loads as 10); (2) sounds, SYSTEMS 6j (SoundService,
  SoundLibrary, Settings > Sounds, per-skill Sound button); (3) a battlefield keeps the arena view, with your kills and
  deaths (SYSTEMS 6h); (4) enemy rank titles: NOT found (below). 215 tests. Settings rendered off-screen from a copy of
  the owner's settings: scratchpad `setshot/` (harness + shoot.py; pin `.hs` to 420 px, headless Edge has a minimum
  window width wider than that). NOT verified live: sounds actually playing (MediaPlayer in the real app), the
  battlefield view in a real battlefield, the file picker dialog.
- Owner's logs 2026-12-03/04: every battlefield logged "2 enemies (you not found)" then "21 players cast skills" about
  45 s in; no result line (Settle returned silently for battlefields). Now logged, so the next battlefield shows what
  the result message and standings carry for it.
- Rank titles (owner: "can we see their rank in the kills/deaths ... general, officer etc"): scratchpad `rankscan/`
  (C# replay of the raw recordings through TcpStreamBuffer + PacketProcessor via reflection, then stable.py,
  anchor.py, field.ps1). 20,067 0x3645 announcements, 10 ranking tables (4,500 rows), 955 ranked players announced.
  The u16 right before `0x17 [len][name]` (hi byte 1/3/5/7) looked promising but the same player shows 1 and 5 at
  different times: a state, not a rank. Fixed offsets after the name drift (varints), and the two ~3.3M varints before
  the legion block are the same for rank 1 and rank 450 players. Next: ground truth (record a few enemies whose title
  the owner can read in game), or check the name card 0x4106 (flag 12 carries more bytes).
- UpdateInstallerTests.WaitsForTheAppToExit failed once in a full run, passed alone: timing, watch it.
- Released 2026-12-05 (commit 2cac40d, GitHub v0.2.51, both zips). Smoke run of the packaged full exe (scratchpad
  smoke051.ps1 + smoke051.py, debug port 9333): LOCKED, SYNCHRONIZED, 0 errors; Settings > Sounds opened in the real
  window, its play button wrote alert.wav and played with no [SOUND] warning (not heard: no one listening). A second
  instance logs to `hawkeye-<date>_001.txt`, not the owner's file. LESSON: opening Settings in a test instance SAVES
  settings.json (the first run changed WindowHeight 190 to 98; fixed by hand); smoke051.ps1 now backs it up and puts
  it back. Dev build: `release\dev-0.2.51\Hawkeye` (owner runs dev-0.2.50, no auto-update; that build drops the new
  sound fields on save, harmless, they are defaults).
- 0.2.52 (2026-12-05): owner said Marking Shot no longer pops up 2-3 s before the buff ends. Cause: he restarted
  Hawkeye mid-session (17:54) to switch builds; you unknown; buffs need your cooldown start while unknown and Marking
  Shot has no cooldown message; the cast-vote identity needed 2 votes within EchoWindow 2 s and one Deadshot echoed at
  2.2 s. EchoWindow now 3 s (scratchpad echolag.py over 1-4 Dec logs: median 0.9 s, 20% over 2 s, 12% over 3 s).
  Quick fix for the owner in any version: change zone or teleport. Possible next step if it recurs: remember your
  entity id across a Hawkeye restart within the same game session.

## CHECKPOINT (2026-12-06, v0.2.53) - supersedes the ones above

- 0.2.53: Extras > Pets with the Black Cloud Merchant alert (SYSTEMS 6k, protocol skill "Pets and the Black Cloud
  Merchant"). Skins skipped at the owner's word ("lets skip skins for now cuz its not as important").
- Ground truth: recording `PacketLogs\packets_20261206_143605.txt` (RecordPackets turned ON for it by me at 14:33 with
  Hawkeye closed; settings backed up in the scratchpad as settings-backup-petrec.json). TURN IT OFF when the owner next
  closes Hawkeye. Owner's screenshots: the shop's Pets tab (owner's main, refresh 00:24:46) and the Pets window (Pretor Veil
  Administrator Lv. 2 35/75). Purchases: 15:45:56 pet 1082 (70,000), 15:49:21 Phantasmal Lakshmi = pet 1093 on the
  Chanter (90,000), which took it to level 3 (owner confirmed "that also upgraded him to max").
- Scratchpad tools: `shopscan/` (timeline + hex of every non-combat message), `souls.py` (finds a set of numbers at any
  stride), `petreplay/` (the recording through PetParser + PetTracker), `petshot/` (Extras > Pets rendered off-screen
  from the replay, made-up character names).
- Names: none in the traffic; the wiki pet list was rate-limited (429) and games.gg only lists examples. Owner agreed to
  name pets in Hawkeye as they turn up; fold his names into `PetTracker.KnownNames` in a later release.
- Unconfirmed: pets missing from the collection (1024, 1150, 1151, 1224 seen in shops) shown as "not owned"; the stray
  byte before three shop items; 0x9014 / 0x9011 not decoded.
- 221 tests. The owner now runs the public `release\0.2.52-github\full\Hawkeye` (auto-update on), not a dev build.

## CHECKPOINT (2026-12-06, v0.2.54) - supersedes the one above

- 0.2.53's item-to-pet formula was wrong above pet 1103 (owner: "pet 1111 not owned ... I own both"; "pet 1144 ... only
  one at 80k is Kerubian which I have maxed"). Fixed in 0.2.54: `PetItems` table + rule below 1103 + learning from
  purchases and picks; names for all 200 pets from the public pet data (owner: no credit needed, "it's available data
  for everyone"). NotMeter checked at the owner's request: its public repos (NotMeter-Pet manifest, NotMeter-Web game
  data, NotMeter-Cache) hold no shop item numbers; the app is one closed exe, not unpacked.
- Purchases in the 0.2.53 log (16:07 to 16:14) gave four links; all agreed with the table (two new ones added).
- RecordPackets is ON again (turned on 16:17 for the owner's alt-switch test; recording packets_20261206_161801.txt
  holds that alt's shop tabs at 16:23 to 16:25, no purchases). Turn it OFF when the owner closes Hawkeye.
- Next: fold the owner's picks (`ItemPets` in his pets.json) into `PetItems.Checked` in a later release.
- 0.2.55 (same day): card places in the shop rows (listing order = the game's layout, proven 10/10 on the screenshot),
  picks changeable (`Picked`), four more checked links (Congealed Drana, Elite Dratona, Faded Mutant). Owner's unverified
  picks still in his pets.json: items 534760115 (Zelophi), 534760152 (Young Slink), 534760197 (Brax). Listing numbers
  are fixed per item across shops (Pets tab 120000 + n: n = the pet's rank by number up to Drana Swarm, then not).
- 0.2.56 (same day): card labels over the shop (`ShopOverlayWindow`, SYSTEMS 6k). Checked off-screen over the owner's
  16:56 screenshots (scratchpad `overlayshot/`: renders the window's content with RenderTargetBitmap, never shown, and
  compose.py lays it on the screenshot). Four more links from those screenshots. NOT checked in game.
- 0.2.57 (same day): card labels follow the shop on screen (`ScreenSample` strip test, SYSTEMS 6k), labels on the stream
  page, "?" shop moved to you when named (`PetTracker.OnNamed`), four more links. LESSON from the 0.2.56 smoke run:
  restoring pets.json while the owner's Hawkeye runs is pointless (it rewrites the whole file from memory) and could
  briefly drop his picks; back it up but only restore if his Hawkeye is closed.
- 0.2.58 (same day): lock button on the meter (owner's request; SYSTEMS 4 "Lock"). Locked = click-through, Alt held =
  clickable with the tip, Alt + click on the lock unlocks. Checked: a locked test copy was click-through (WindowFromPoint
  under its middle found the owner's meter beneath). NOT checked by hand: Alt + click and the tip.
- 0.2.59 (same day): ping/FPS/CPU/RAM moved to a two-line column right of the rows (meter + stream page), status line
  only for update notices, version on the logo tooltip; Extras first in the side strip and always visible (min-height
  for two slots). Checked on screenshots of a locked test copy in all three looks (scratchpad `looktest.ps1`: sets the
  look and a clear spot in settings.json, restores it after).
- 0.2.60 (2026-12-07): owner did not like the 2x2 stats. Now ping only beside the rows, FPS/CPU/RAM stacked only when
  the rows are tall enough for all (zero-height column, `hawkeyeStatRoom`); bottom padding 4px; strip buttons 15px/4px;
  rows grow up to 2x into spare height. Screenshots of a locked test copy (`looktest.ps1 -Look X -Tall N`). Stream page
  not checked (port 7777 taken by the owner's Hawkeye).
  Flaky, pre-existing: UpdateInstallerTests.WaitsForTheAppToExit_ThenCopiesEverythingOver failed 1 run in 5 (timing); not touched by this change.
- 0.2.61 (2026-12-07): owner chose layout 6 of six mocks (scratchpad `mock/mock.html`, rendered with headless Edge to
  `mock/layouts.png`): ping in the header, FPS/CPU/RAM in a tab under the bottom-right corner only when on (off by
  default for new installs). Rows back to fixed height. Next: owner wants the top-right buttons decluttered and the
  icons less "AI": mock options and let him choose.
- 0.2.62 (2026-12-07): icon set A (hairline) and header buttons only on hover (owner's picks from scratchpad `mock/buttons.html`). Hover not checked by hand. RecordPackets switched OFF at 10:25 while the owner's Hawkeye was closed (backup `settings-before-recoff.json`).
- 0.2.63 (2026-12-07): header hover from Windows' cursor position (MeterHover; :hover stuck on), buttons keep their space, lock always shown when locked, X removed (Settings > Close Hawkeye), Settings edit outlines per tab (new Pets tab for the shop card labels). Not checked by hand: hover hiding, per-tab outlines (the owner was active, so no test window was put under the cursor).
- 0.2.64 (2026-12-07): shop card labels stay closed after the shop closes (CHANGELOG). Released.

## CHECKPOINT (2026-12-10, v0.2.65) - supersedes the ones above

- 0.2.65: the checklist's Ascension (234210800), Shugo (234211700), Transcendence (232210900), Battlefield
  (234211600) and Collect Odyle (234211300, now 0/30, rewards 10/20/30) fill in from the game's quest counters 0x5683
  (list at login/switch) / 0x5684 (each change); Daily Dungeon from counter 101 of 0x610B/0x610C (white entries left;
  14 minus that, per server). Protocol skill "Quest counters" and "Counter 101", SYSTEMS 6i "From the game".
  Transcendence and Battlefield were matched to the owner's own ticks of the 12-02 week, not seen live; Daily Dungeon's
  white seen only at 0 (check the first login after Wednesday's reset reads 14 left = 0/14).
- Supply Requests: +1 per full card's reward 0xE23F, Emergency/Weekly told apart by the tab ids of the last board
  0xE256 (protocol skill "Abyss Supply Requests"). Base counts from before Hawkeye ran are NOT readable (the board has
  items delivered, not items needed); possible next step: learn each card's need from the public game data, or count
  cards whose delivered count equals a need seen at a reward. Owner's ground truth: Collect 14 then 20 (recording
  `PacketLogs\packets_20261210_155323.txt`), Shugo 0 to 1 at 16:05. Replay harness: scratchpad `qreplay/` (real
  TcpStreamBuffer + PacketProcessor + QuestProgressParser over the recordings) and `qreplay/all.py` (every counter that
  moved, list-to-list diffs; drop the minute tickers). The same method maps any other checklist column: the owner
  does it once and calls out the count, then diff the counters.
- Packaged 0.2.65 built (`release\0.2.65-github`, zips 70.9 / 13.0 MB, no CubeExtra; dev build `release\dev-0.2.65`)
  and smoke-started: LOCKED, SYNCHRONIZED, settings restored; checklist.json backed up in the scratchpad.
- RecordPackets is ON (turned on 15:53 with Hawkeye closed; backup scratchpad `settings-before-odylerec.json`). TURN IT
  OFF when the owner next closes Hawkeye (or when the update restarts it: check settings.json after).
- NOT verified: a gather outside the Abyss (owner says the quest is Abyss only; expected no 0x5684), the boxes in the
  real window, the other faction's ids.
- FOUND, not fixed: `Error processing packet for opcode 0x3804` (DamagePacketProcessor.Parse, "Need 1 bytes but only 0
  remain (offset 33)") thousands a day since 2026-12-07 (0 in the 12-07 first log, 1,882 in the third, 8,313 on 12-10).
  Some damage messages are shorter than the parser expects: possibly a game patch. Next: find those messages in the
  12-10 recording, check whether hits are lost from the meter.
- Next asked features: more checklist columns from the game (Ascension, Transcendence, battlefield, supply requests,
  Daily Duty, commands); the checklist mismatch highlight is mostly moot for columns the game fills.
- UpdateInstallerTests.WaitsForTheAppToExit failed 2 of 3 runs alone while the game ran (timing, pre-existing).

## CHECKPOINT (2026-12-10 evening, v0.2.66 built) - supersedes the ones above

- 0.2.65 RELEASED (GitHub v0.2.65, pushed). The v0.2.64 GitHub release was NOT deleted (the delete was refused by the
  permission check); harmless, auto-update reads the latest.
- 0.2.66 (CHANGELOG): Settings > Alerts (was Sounds; Theostone/Defiance moved from PvP), Shugo alert, public "Cube
  nearby" alert (owner chose public, no direction: the dev build and the cube-finder direction tool are RETIRED, see
  cube-finder READ ME), Extras without the Odyle tab (Odyle column + total in the checklist), owner's 106 pet links
  built in. Rendered off-screen: scratchpad `shot/` (Extras + Settings from copies, HtmlRenderer + headless Edge) and
  `alertshot/` (the WPF tiles via RenderTargetBitmap).
- OPEN: underwater cubes (owner: "fix that cubes underwater have not been showing before"): code unknown; needs the
  owner near one with RecordPackets on (it is still ON since 15:53: turn it OFF when done).
- OPEN: the 0x3804 damage parse errors (thousands a day since 12-07).
- 17:10: the owner runs the NOT-YET-RELEASED 0.2.66 from `release\0.2.66-github\full\Hawkeye` (never delete that
  folder while he runs it); its log is `hawkeye-20261210_001.txt`. After a teleport the quest columns filled ("ok all
  updated, looks good"). Lesson: after Hawkeye starts mid-session, nothing is read until the first zone change or switch.
- NEXT (owner): Daily Duty "tomorrow" (2026-12-11) and the weekly commands after the next reset (Wed 2026-12-16), the
  same way: record, the owner does one and calls out the count, diff the quest counters (`qreplay/all.py`).
- 0.2.66 commit ccce1af is local only: push and publish on the owner's word.
- 0.2.66 RELEASED (pushed, GitHub v0.2.66). 0.2.67: underwater cube code 1200041 (owner near one at 17:36:20).
  RecordPackets still ON: turn it OFF when the owner next closes Hawkeye (he is done with the cube).
- 0.2.67 RELEASED (pushed, GitHub v0.2.67). START HERE.md refreshed. Not done (refused by the permission check, needs
  the owner's explicit word for deletions): deleting the GitHub releases v0.2.64 to v0.2.66, and the old local release
  folders (9.1 GB: 0.2.28 to 0.2.65 public and every dev-* folder). Keep `release\0.2.66-github` (the owner runs it; it
  updates in place) and `0.2.67-github`.


## CHECKPOINT (2026-12-10 late, damage formula research) - supersedes the ones above

- Owner's goal: a formula accounting for every stat, then an overlay showing what each stat gives ("+1 = +x% damage /
  worth N attack", ranked); asked whether "if a formula is selected" means a PvE / Boss / PvP switch (not answered).
- Done so far (5 dummy runs with one skill, title / gear / passive swaps): stat messages decoded (protocol skill,
  "Your stats"), stat page attack and crit formulas exact, perfect = top roll, crit damage boost +1% = +0.01 crit
  multiplier, PvE damage boost measured, attack and penetration estimated. Everything, with run times, open questions
  and next runs: `..\research\damage-formula\FINDINGS.md` (private, outside the repo; holds the recording and tools).
- The parked stat efficiency calculator (`PARKED IDEAS.md`) is the obvious home for the overlay; `PlayerStatsProcessor`
  already parses 0x3649 (not 0x364A yet).
- RecordPackets still ON: turn it OFF when the owner is done with the research runs.

## CHECKPOINT (2026-12-11, v0.2.68 built, not released) - supersedes the ones above

- Daily Duty fills itself (CHANGELOG v0.2.68; protocol skill "Daily Duty board"). 248 tests pass. Not released: push
  and publish on the owner's word. Open: does an alt's board show the server's count (the count never goes down in a
  day, so it is safe either way); why "accepted" reached 6 after taking 5.
- Recording: the owner's RecordPackets is still ON. There is no switch in the UI: flip it in settings.json only while
  Hawkeye is CLOSED (it saves its settings and would write it back). The owner agreed to switching it off.
- BUG to fix: with RecordPackets on, a wrong capture lock (09:34 to 09:52 on 12-11, port 443, someone else's download)
  wrote 4 to 6 GB per 45 s until "not the game" let go, four times (19 GB, deleted on the owner's word). Write a
  recording only once the game is confirmed, or cap its size.
- Users: no telemetry; GitHub downloads are 2 to 8 per release (one is the owner's updater), so about 1 to 4 others.
- Fix before the owner ran it: the board at a login comes before the character name, so it now waits for the name
  like the quest list (`OdyleTracker.OnDailyDutyBoard`, `DailyDutyRead`). 249 tests pass. Local package
  `release\0.2.68-github` built for the owner to try (not published). The owner now runs `release\0.2.67-github`.
- Daily Duty CONFIRMED in the app (owner ran the local 0.2.68 at 15:45: 3, 4, 5 of 5 logged; an alt's board from
  12-08 ignored, so boards look per character). Added to 0.2.68: Settings > Streaming ALERTS ON STREAM switches
  (Theostones, pet shop, Shugo, cube; Shugo and cube new on the stream page). Defiance stays off (v0.2.45).
- 0.2.68 RELEASED (pushed, GitHub v0.2.68 from `release\0.2.68-github-b`). Lesson: `gh release create` without
  `--repo` targeted the UPSTREAM fork parent (Kuroukihime/AIon2-Dps-Meter) and failed with a misleading "workflow
  scope" message; `gh repo set-default simbariya/hawkeye` is now set, and always pass `--repo simbariya/hawkeye`.
- The owner runs `release\0.2.68-github\full` (started 15:45); RecordPackets still ON (flip only while closed).

## CHECKPOINT (2026-12-12, v0.2.69 built, not released) - supersedes the ones above

- Boss HP line on the meter (CHANGELOG v0.2.69; SYSTEMS "Boss HP"; protocol skill 0x8D00 row). 0x8D00 decoded
  properly (`RemainHp.Parse`: kind 2, id 0 current, id 7 max). 251 tests pass; replay of three recordings clean;
  header rendered (scratchpad `hpshot/`). Not checked: live in a boss fight. Not on the stream page (offer it).
- Not released: push and publish on the owner's word. RecordPackets still ON (flip only while Hawkeye is closed).
- Local test package built: `release\0.2.69-github` (full + small zips). The owner still runs `release\0.2.68-github\full`.
- 2026-12-14: Supply Requests did not count on the owner's chanter: the dedup in `SupplyBoard` was by card only, and
  every character gets the same cards. Now per (character, tab, card). In CHANGELOG v0.2.69. The owner runs the
  0.2.69 test copy (`release\0.2.69-github`, started 12-13 15:03), so the rebuild goes to `release\0.2.69-github-b`.
- RecordPackets still ON. 12-14 01:04 the wrong-lock bug struck again: an 800 MB recording in one minute.

## CHECKPOINT (2026-12-16, v0.2.70 built, not committed or released) - supersedes the ones above

- v0.2.69 was pushed 12-14 (commit 0e40ae6) but never released on GitHub.
- Season 2 patch (12-16): 0x3641 got two new bytes after the mask (protocol skill section 4), so no mob was known and
  boss-only fights never opened. Fixed in `MobPacketProcessor` (now public, for `MobSpawnTests`). Damage, player info,
  CP and stats messages checked unchanged on the 12-16 recording (scratchpad `s2scan`, `s2parse`).
- Shugo on the stream: tile flicker (stream.js rebuilt it on every countdown change) and the alert showed with the game
  closed. Both fixed (CHANGELOG v0.2.70). Theostone stream tiles changed the same way, not run.
- Package: `release\0.2.70-github` (full + small zips). The owner runs `release\0.2.69-github-b\full` (started 12-16 10:15).
- RecordPackets still ON (flip only while Hawkeye is closed). One unexplained test failure in 6 runs (did not repeat).
- 2026-12-16 later: tracked Explosive Arrow showed no cooldown: the owner tracked 14230000, a same-named twin the game
  never sends (theirs is 14360000). Picker now drops twins that are not yours (`SkillLevels.YoursInstead`), tracked
  twins get "Switch to yours". In CHANGELOG v0.2.70. The owner now runs `release\0.2.70-github\full` (started 11:52),
  so the rebuild went to `release\0.2.70-github-b`. Settings page line built, not looked at.

## CHECKPOINT (2026-12-18, v0.2.71) - supersedes the ones above

- v0.2.71 = the uncommitted v0.2.70 work (Season 2 mob fix, stream tiles, skill twins) plus: Season 2 quest numbers
  (checklist read nothing from the game since 12-16), Ascension server wide on the main (MAIN ONLY, quest 234411200,
  likely, not proven by a live trial), Odyle energy column and refill countdown removed. CHANGELOG v0.2.71.
- Verified: 254 tests; quest replay of the 12-16 to 12-18 recordings; live read on an alt by the packaged build at
  12:05; Extras screenshot from the packaged build. Package `release\0.2.71-github` (full + small). The owner still runs
  `release\0.2.70-github-b\full` (started 12-17 17:49) until it updates.
- Supply Requests: owner said not tracking; recordings and log show every full card counted since 12-16. Asked the
  owner what they saw (character, time). No code change.
- OPEN, next: Morph and Buy Odyle from the game. Not quest counters. Candidates in the protocol skill (0x5641 /
  0x5643 / 0x561B near the 12-18 01:07 morph tick). Needs the owner to Morph once and Buy once while recording
  (RecordPackets is still ON) with the time and the in-game count.
- Seen, not looked into: 12-17 03:xx and 08:xx, 160,000 TCP GAP warnings while Hawkeye was locked onto port 443 (not the
  game; packet logs of 1 GB and 7.5 GB). The 45 s "not the game" check released it.
- Test-instance caution confirmed: a test copy and the owner's copy both write checklist.json; the owner's copy wins at
  its next save (it does not reload). Do not restore a backup taken after a test copy ran.
- Later 12-18: Field Bosses column added (owner: "5 field bosses on each character - need this for sync stones"),
  quest 234411800, proven live (alt 0 to 1 at 12:46:52, claim 12:48:58). 255 tests. Package moved to
  `release\0.2.71-github-b` (the first 0.2.71-github folder deleted, never run by the owner). Commit and push: see git;
  push was refused by the auto-mode check earlier today, so the owner has to allow it.
- A packet log's size and time in Explorer/Get-ChildItem lag while Hawkeye holds it open: read its last line to see
  whether it is still being written (it was, 12:50).
- Owner will Morph later today while recording: then find Morph / Buy (candidates above and in the protocol skill).
- Later 12-18: skill tracker layouts per character (`TrackerLayouts`, SYSTEMS section 6). 258 tests; dry run of the
  sorting on a copy of the owner's settings (6 Ranger skills to the main, 3 to the class 15 alt, 1 to the class 17
  alt); Settings tab drawn before any character is known. NOT seen: icons swapping on a real switch in game; ask the
  owner after the update. A test copy writes the shared settings.json: back it up and put it back (done 13:01).
- 13:06 the owner started `release\0.2.71-github-c\full` themselves (pid 14528); it read field bosses live on an alt
  (1 at 14:06:03, 2 at 14:10:01). Its log is `logs\hawkeye-20261218_001.txt` (the earlier instance held the main file).
- v0.2.72: Buy Odyle from the game = purchase limit 100339 in 0x568E (proven: owner bought 4 at 14:07:14, 0 to 4).
  Main keeps goal 20, the game fills 4, the 16 server-wide extra are clicked and never lowered by the game (not found).
  261 tests. Morph still OPEN: the 0x5641 + 0x8D5C + 0x5643 trio came again at 14:06:29, 45 s before the purchase:
  ask the owner whether they morphed then.
- v0.2.72 also: Morph Odyle from the game = recipe 31070002's weekly count (0x8D8B on a morph, 0x8D8F as the morph
  window opens), proven 14:42:38 ("just morphed 4 on sorc"). 262 tests. OPEN: the main's 16 server-wide extra for
  Morph and Buy (clicked for now); whether the columns fill live (ask the owner after the update).
- v0.2.73: the owner updated to 0.2.72 (16:13) and the character's 4 filled in live. The 16 extra are ACCOUNT wide
  (owner): limit 100340 (1 bought 16:14:27) and morph recipe 31070001 (1 made 16:15:15, account's slot p+33 of 0x8D8B,
  first 0x8D8F list). Main's Buy/Morph = own + account (`AccountQuestId`). 263 tests. One unexplained "Strings differ"
  failure in a single test run (not reproduced in 14 more; which test was not captured): a flaky test somewhere.
  A main whose own 4 was saved by 0.2.72 has it seeded from the column (`SeedOwnLocked`). Built
  `release\0.2.73-github` (full + small zips), smoke OK (locked, no new errors; the 0x3804 damage parse errors are in
  every log today, 0.2.71 included). The owner runs `release\0.2.72-github-b\full` (pid 41372): never delete it.
  Owner said "yep push it": committed a83fe9c, pushed (0e40ae6..a83fe9c), GitHub release v0.2.73 published with both
  zips (latest; notes cover everything since 0.2.68, the last release). OPEN: the main's Buy/Morph moving live.
- 2026-12-19: the owner runs 0.2.73 (`release\0.2.73-github\full`, pid 43804, started 12-18 23:43). Its log shows the
  account counts read on the main (-100340 = 3, -31070001 = 16). v0.2.74: Kinah 1M from the game as a percent:
  0xFFA7 = bound Kinah gained today (owner read 147603 then 170113 off the game; the message matched both). Goal
  1,000,000, `Percent` flag (box shows %, click fills, right click clears, history one box), old ticks migrated.
  266 tests. Commit, push and release wait for the owner's word.
- 2026-12-21: owner asked for Always show per character and a buff look apart from cooldowns ("still needs to be
  stylish"). Folded into the unreleased 0.2.74: `TrackerAlwaysShowFor` + `AlwaysShowFor` (unset follows the old
  switch); buffs get a cut corner top right and a drain round the frame (square corners kept, house rule). Rendered
  with a scratch harness (TrackerIconWindow content to PNG, real icons from the running copy's IconCache) and the
  stream page in headless Edge. 267 tests. Commit, push and release still wait for the owner's word.
  The owner now runs the FIRST 0.2.74 build (`release\0.2.74-github\full`, pid 44144, started 12-19 16:39): never
  delete it. The new build is `release\0.2.74-github-b` (full + small zips); its smoke run (12:13:58 to 12:14:3x,
  log `hawkeye-20261221_001.txt`, 0 errors) saved the meter's WindowHeight as 96 over the owner's 135, so settings.json
  was put back from the backup taken just before (identical after). Smoke runs write settings.json: always back it up
  and put it back. Kinah reset confirmed: the main read 408 at 12:14 on 12-21.
- 2026-12-22: owner: another ranger's Drill Dart shows triple the owner's hits, "fix that ... check for other skills ... check
  that crit rate is correct too". Found and fixed in the unreleased 0.2.74: (1) DoT ticks counted as skill hits while
  crits were counted on hits only (Griffon Arrow 23.9% shown, 52.7% real); now `TickCount`/`TickDamage` apart.
  (2) 0x3804 mask 0x24 multi-hits thrown away (the 0x3804 errors in every log), ~4% of all damage. Proven against
  boss HP (0x8D00) on the 00:43 Solemn Valkan fight: 100.3% after, 98.7% before; damage includes extra hits. Crit
  flag (type 3) checked by damage ratio. Scratch scripts: scan\hpcheck.py, scan\dd.py. 270 tests. Commit, push and
  release still wait for the owner's word.
- 2026-12-22 (later): owner, brawler: Focused Block should show uses left (max 3 at level 20) and each use's cooldown.
  Found: charge skills' 0x3802 casts have cooldown 0 and were dropped as potions; they carry charges left + ms to the
  next charge (layout in the protocol skill). New `SkillCharges` (Engine/Services/Timed), pips on the icon and the
  stream page, 5 tests on the real casts (275). Applies to ~20 skills of every class. The owner's brawler is at
  Focused Block level 16 (2 charges). The owner now runs `release\0.2.74-github-c` (started 12-22 01:12, not started
  by Claude): never delete it; the next build goes in a new folder.
