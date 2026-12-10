# START HERE - Hawkeye, cold pickup

Updated 2026-12-10 evening (v0.2.67). If this date looks old, trust `HAWKEYE - CHANGELOG.md` and the
CHECKPOINT at the end of `HANDOFF - CURRENT SESSION.md` over it.

## What this is

Hawkeye is the owner's own Aion 2 damage meter: a small always-on-top meter window plus draggable
skill and buff timer icons. It reads the game's network traffic through Npcap and never touches
the game. Built in C# on .NET 10 (WPF windows, the meter and settings drawn as web pages inside
them). Repo: `C:\Users\Bison\Documents\Aion 2 DPS meter\my-meter`.

The owner streams Aion 2 on Twitch and plays a Ranger. Requests come in plain language, often
several at once; treat a list as one batch. Explain results without jargon.

## Where things stand (2026-12-10 evening, v0.2.67)

- **Released on GitHub, public:** https://github.com/simbariya/hawkeye. Latest release v0.2.67, two zips (full with
  .NET, small without); copies update themselves from GitHub. Since v0.2.66 there is NO dev build: the cube finder's
  direction tool is retired, replaced by a public, direction-free "Cube nearby" alert (owner's choice).
- **What it does now:** DPS meter (boss and dummy fights, group fit, deaths), three looks, skill tracker, fight
  history + combat analysis, streamer mode, auto-update, PvP and arena modes, Theostone/debuff alerts, sounds, pets
  and the Black Cloud Merchant (card labels), and Extras: a weekly checklist that fills itself in from the game
  (Ascension, Shugo, Transcendence, Battlefield, Daily Dungeon, Supply Requests, Collect Odyle) with each character's
  Odyle, plus History and Pets. Settings > Alerts: Shugo Event countdown, Cube nearby, Theostones, Defiance, sounds.
- **Verified:** 246 unit tests; every release is started from its packaged exe before publishing.
- **Open:** Daily Duty and the weekly commands from the game (owner will do one while recording); thousands of
  0x3804 damage parse errors a day since 2026-12-07 (not looked into yet). See the HANDOFF checkpoint.

## The files that matter, in reading order

1. `CLAUDE.md` - operating rules, the skill table, the rules that cannot bend.
2. `HANDOFF - CURRENT SESSION.md` - the CHECKPOINT block at the END is the live state.
3. `HAWKEYE - CHANGELOG.md` - what shipped, newest first, with root causes.
4. `SYSTEMS - WHAT EACH DOES.md` - every live system, its settings and its owning files.
5. `PARKED IDEAS.md` - removed or not-yet-built features. Build nothing from it unasked.
6. `.claude/skills/` - the playbooks; `hawkeye-change-control` first.

## Hard rules that burn people

- Three owner-chosen looks only, square corners, no em/en dashes in UI text (CLAUDE.md "Rules").
- Push, publish, spend: only on the owner's explicit word.
- The GitHub repo is public: no names (character names included), emails, keys, captures or settings in commits.
- Keep `LICENSE` and the README credit line (GPL-3.0).
- Write files with the Write tool, not Bash heredocs (backslashes get eaten).
