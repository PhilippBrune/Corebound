# Open Topics — Heartforge

Restructured 2026-11-30 (previous single-list version: 2.26, 2026-11-24).

**Two files.** This file lists only what is still open, in three sections: **Du (Owner)** for things only
you can do, **Agents** for work an AI agent can do next, and **Wartet auf** for items blocked on something
(the entry names it). Finished work and every session log moved, unchanged, to `Docs/CLOSED_TOPICS.md`
(owner decision, 2026-11-30). That file has three parts: **§A** closed work by date, **§B** the session log,
**§C** the old sections 1-5 in full. Each entry points to its details, e.g. `(→ §A 2026-11-23)`.
Entries marked (prüfen) may already be done: check before acting.

`08_IMPLEMENTATION_BACKLOG.md` is the plan. This is the punch list. Points that need an owner decision are
marked **Decide**; where there is a suggestion it follows as "Suggestion:".

---

## Du (Owner)

### Decisions

- **3D or not — Decide.** `Specs/DIY/3D_EVALUATION_2026-11-30.md`: suggestion stay 2D (plus the fake depth decided
  2026-09-21), 3D only as a source for sprites; optional 1-2 day prototype on a branch for option D.

- **Run length — Decide.** Your first full run took about 30 minutes (2026-11-30); the vision aims at 60-70. (a) Keep 30
  and change the vision, (b) lengthen the run (more waves per stage, or a sixth stage in 0.6). (→ Vision §10, §20.1)
- **Stage 1 on a new profile — Decide when you have played.** Play Stage 1 once on a new profile; if still too hard,
  keep one burst per wave (`WaveManager.ResolveBurstCount`). (→ §C 1.11)
- **Class trees — Decide.** (a) Play the classes first, then decide per class what its tree is missing; (b) build the
  three bigger nodes now. Suggestion: (a). (→ §C 1.2)
- **Salvager chain floor on the first frame — Decide.** It reads tier 0 at the Combat transition and tier 1 seconds later
  (fourth round). If "from the first second" matters, `FactoryService` should evaluate the floor at wave start; otherwise
  close it. Suggestion: close (nobody can see the difference). (→ §B 2026-11-30 fourth round)
- **Stage 5 boss heal vs a weak build — Decide.** In a test with one Twin SMG and slow aim the player could not out-damage
  Core Siphon's heal; the boss sat at 80-86 % health for hours (twelfth round). A real player with a weak build can get a
  fight that never ends. (a) cap the heal (e.g. it cannot heal above its health at the start of the cast), (b) let the
  heal weaken with each cast, (c) keep it. Suggestion: (a). (→ §B 2026-12-05 twelfth round)
- **OmniRoute, optional providers.** Amazon Q and GitHub Copilot are not connected; connect them in the dashboard
  *Providers* only if wanted. (→ §C 1.9)

### Steam: builds, Steamworks, store

- **Upload the newest build.** SteamPipe > Web-Uploads, depot 5420921, set live on `default`. Newest:
  `Builds/Steam/heartforge_0.2.13_depot_5420921.zip` (2026-12-06, holds everything up to 0.2.13: relic choice, obstacle
  avoidance, the tower-upgrade save fix, new art and sounds, the seventh to fourteenth rounds). Patch notes
  `Docs/Steam/patch_notes/0.2.13.txt` (and 0.2.11 / 0.2.12 if not posted yet). (→ §B 2026-12-06 fifteenth round)
- **Save three Steamworks pages (prepared 2026-12-01, two Chrome tabs left open).** (1) Store page, Early Access tab:
  "current state" rewritten in English and German (88 cards, relics, Endless, Heat, co-op); Basic Info: *Co-op > LAN*
  ticked (Local was already on). Press **Save**, then the store Publish tab. (2) Content survey: a draft copied from the
  published answers, General Topics with *Online interactivity* and *In-game chat* ticked (the online chat is free
  text, unfiltered). Press **Save and Continue**, go through to **Publish Ratings**. (3) *Co-op > Online* and an
  "Online Co-Op" tag stay off until A1-A3 of `COOP_ONLINE` pass (W-6). (→ §B 2026-12-01 roadmap 0.3)
- **Publish the Steamworks settings and the store page.** Publish tab (diff: `common`, `config`, `depots`, `ufs`,
  `stats`) and the store Publish tab. Waiting for it: corrected Cloud rows, Leaderboards and HDR ticks, store and
  library art, icons. The pending diff lists Windows on the [Cross-Platform] Cloud row: check it first. (→ §C 1.5, 1.8, 3.0a)
- **Store and library art.** Drag `Docs/Steam/store_art/*.png` onto "Drop images here to upload" (Graphical Assets >
  *Update or View Base Store Assets*), store and library tabs. The agent's uploads were accepted but not processed. (→ §C 1.5, §C 2)
- **Approve the release-note texts.** `StreamingAssets/ReleaseNotes.json`: 0.1.0-0.1.5 (reconstructed) and 0.2.1
  (12 lines). (→ §A 2026-11-22 second round, §C 3.0a)
- **First test from Steam on Profile 3**, not Profile 2 (its god-mode achievements would unlock). (prüfen) (→ §C 1.4, 3.0a)
- **German achievements in Steamworks: press Really Publish.** Done and saved 2026-12-05: German enabled as an achievement
  language, all 55 German names and descriptions uploaded from `Tools/achievements.json`. The pending diff is only that
  (`common` languages + `stats` texts). The Publish tab has the code STEAMWORKS and a note typed in; the last click is yours.
  (→ §B 2026-12-05)
- **Trademark search and the GitHub repository.** Trademark search (EUIPO / TMview, USPTO) not run. The repository still
  says Corebound and is public. (→ §C 1.5)
- **Trailer (after the EA start; owner 2026-11-30: roadmap 0.9).** Still ends on the old logo (`Builds/Steam/corebound_trailer_roughcut.mp4`). Re-record with
  `trailer class catalyst arsenal god 1` while Unity keeps focus, then `python Tools/build_trailer.py`. (→ §C 1.5)

### Art and audio to deliver

- **Listen to Audio 29-32 (synthesized 2026-12-05).** Core hit, card reveal Rare and Legendary, logo sting: made by
  `Tools/synth_sfx.py` and wired; nobody has heard them. What to listen for is in `AUDIO_ASSET_PROMPTS.md`; a real clip can
  replace each one in the same cue any time. (→ §B 2026-12-05)

### Play-checks: eyes, ears, hands, hardware

- **Third-person 3D demo, round 2 - feel by hand.** *Heartforge > 3D Demo TP > Play* (or `play` in `Demo3DTPRequest.txt`):
  mouse (click the Game view to capture it; Esc frees it) and pad (right stick turns, RT fires all weapons, X reloads,
  Y builds, Back next wave; cards with A/D, D-pad or mouse). Check: card faces and shop by hand, the voxel enemies and boss,
  the x3 map's pace, the boss fight's fairness. The bot only proves the logic. (→ §B 2026-11-30 fifth round)
- **Controller, cursor, tutorial (0.2.0 fixes).** Controller feel after the latency changes; the hidden cursor with a real pad
  (screenshots cannot show the OS cursor); the tutorial order in a real guided run. (→ §A 2026-11-23 second round, §C 4)
- **Borderless with Windows HDR on (fourth try, 0.2.12).** Borderless Fullscreen is now a frameless window covering the
  monitor (the same SDR path as Frameless Window, which you saw bright); Unity's own HDR fullscreen is no longer used for
  it. Check: as bright as Frameless; Alt+Tab, the taskbar and a second monitor behave; Exclusive Fullscreen still uses
  HDR (not changed). `[Window] frameless W x H at X,Y` in Player.log. (→ §B 2026-11-30 third round)
- **Display modes.** Switch between them while the game runs (Frameless → Windowed), try Exclusive Fullscreen in the player,
  one pass through Settings in a build. (→ §C 4)
- **Real 21:9 / 32:9 monitor, and hit-stop feel.** (→ §C 4 Playtest 2026-11-17)
- **Naming and typing (0.2.11).** The game's own on-screen keyboard with a real pad (stick, A types, B/X delete, Y case,
  Start saves); a new profile asking for its name on Use; the first-start question (needs a PC with no profile used yet,
  e.g. a test `-saveroot` folder). (→ §B 2026-11-30 second round)
- **New in 0.2.11, by eye.** The Progression map with a real mouse (drag, wheel, hover, click) and LB/RB through the menu;
  the Unlocks/Upgrades card shelf in German and at 21:9; the premise page "The Core" on a fresh profile; the credits roll
  after a real win (skip by holding, music); the quit screen in the player build with Alt+F4, the window X and in the
  frameless window. (→ §B 2026-11-30 second round)
- **Online with a friend, by hand (needs W-6).** Lobby, invite, Valve's relay, rejoin via the friends list; building a tower,
  raising a barricade, pausing, chat; shots and proxies on a client; a friend's hit sounds; a friend's crash (30 s timeout);
  the host quitting the app; a friend restarting a tower and walking into a crate. (→ §A 2026-11-25, §A 2026-11-23 fourth round, §C 4)
- **Team cards and guests by hand (needs W-6).** The C cards with two friends; most team cards in play; a guest's profile
  paying out after a real run. (→ §A 2026-11-25 0.2.9, §C 4)
- **Minimum requirements, measured (roadmap 0.3).** About 10 minutes of play (Stage 1 and a boss) in `Builds/Windows`, started on
  a copy of Profile 2 in its own `-saveroot` folder, without Steam, while the agent logs RAM, VRAM, CPU and FPS. Then
  STEAMWORKS_GUIDE §2.6 and the store page get real numbers. (→ §B 2026-12-01 roadmap 0.3)
- **Co-op cards with a real pad.** A guest picking, the 20 s timer by hand, Shared Plating / Rally / Last Stand / Core Bond in
  play, continue of a co-op run with the guests' hands. (→ §C 4 Co-op cards)
- **Co-op lobby with real hardware.** Real gamepads and keyboard; Remote Play Together invite from a Steam start; continue of a
  saved co-op run; co-op Endless with its leaderboard upload; a co-op win's Heat unlock for every class. (→ §C 4 Co-op lobby)
- **Towers and map by hand.** A barricade raised by a player at a socket (the autopilot raises it by rule); enemies walking
  around it in a played wave; the tutorial on layout 1; Continue keeping a layout. (→ §C 4 Towers and map)
- **Heat and Endless market by hand.** The Heat chip on New Run (and a class without Heat); Heat 1-9 in a played run; the Heat
  unlock after a real win; the market with a controller. (→ §A 2026-11-23, §C 4)
- **Endless by hand.** The Steam leaderboard (a build started through Steam, on Profile 3); Continue of a saved Endless run;
  the locked row on a profile without a won run. (→ §A 2026-11-18, §C 4)
- **Rewards and New Run by hand.** The FIRST FIND chip on a real reward; the sell confirmation; New Run "+X" with bought
  Upgrades; Hoarder's Edge in a run. (→ §A 2026-11-22 second round, §C 4)
- **Boss arrival.** A skip by key press, the pause menu during the intro, Stages 4-5 and German; whether hits now shake the
  view (`CameraShake` change, not checked). (→ §A 2026-11-03, §C 4)
- **Boss signature attacks by eye.** The Echoes and the crates' landing hit on a real screen; the Stage 2-5 signatures as the
  owner sees them. (Without-god-mode counts: Agents.) (→ §A 2026-11-12, §C 4)
- **Playtest 2026-11-17 by hand.** The XP bar filling on a summary; the I-key player view over a reward or the shop; "Press Start"
  skipped on return from a run; a class card clicked by hand; the Core Guard tutorial beat. (→ §C 4 Playtest 2026-11-17)
- **Main menu by hand.** ◄ ► switching profiles; the held delete running out; gamepad glyphs on the menu. (→ §A 2026-11-03, §C 4)
- **Card faces.** Your first shop with little Scrap (the red "need N more" price chip and its shake); a Legendary card's flash
  and sting. (→ §A 2026-10-20, §C 4)
- **Class offers and the unlock announcement.** Class cards offered (Rare/Epic) and the class unlock announcement on a real
  condition; needs your first playtest of a class. (→ §C 4)
- **Eyes and ears.** The mark ring and poison tint on screen; the victory sting and credits loop; the Core-hit sound (procedural
  until Audio 29); the Core Alerts toggle; the second hurt line on screen; the edge alert with the real Core off-screen. (→ §C 4 Core protection)
- **Core-protection feel.** Whether the lines and the pulse help or clutter; whether a Guard pulse feels like a counter-attack;
  whether the 3/6 Scrap and +1 per intercept are worth chasing. (→ §C 5, 2026-10-12)
- **Unplayed backlog, Oct 2026 (prüfen).** The five class sprites, the "x3 (+1)" readout, Records' class row, the per-class
  tree version, the localized boss phases. (→ §C 5, 2026-10-07)
- **Unplayed backlog, Sep 2026 (prüfen).** The five classes and ten cards, the class picker, per-class Progression, Core's voice,
  premise, ending, Core Logs, credits, the relic reveal, the tutorial beat panel, the ten new cards, the stage crossfade, tag-weighted
  offers, OverlayCanvas, the second profile-swap Continue fix. (→ §C 5, 2026-09-27 to 2026-10-01)
- **Logo intro.** Its skip by a real key, and whether the synthesized sting (Audio 32, 2026-12-05) lands on the logo's flare.
  (→ §A 2026-11-22 second round)
- **Q13-Q23 on screen.** The tower-building hint card (the probe stood on a built tower), the run-end row with real unlocks,
  the bigger enemy bolts in a busy wave. (→ §A 2026-11-22, §C 4)

---

## Agents

- **Crash report in a player build, the rest (roadmap 0.3).** Seen 2026-12-05 in `Builds/Windows` with `-saveroot`: a killed
  process leaves `session.lock`, the next start writes `CrashReports/crash_*.txt` (version, OS, GPU, RAM). Not seen: the
  main-menu notice (it waits until "Press Start" is passed, which needs a real key), A/Enter opening the folder, the
  `Player-prev.log` copy (a `-logFile` start has none; needs a start without it), and the lock being deleted on a clean
  quit (WM_CLOSE to an unfocused frameless player did nothing in 55 s). (→ §B 2026-12-05)
- **Team cards online, the rest.** Swap Step, Relay Ammo, Rally (eighth round) and Quick Hands on a client (ninth round) seen
  online. Not seen: Swap Step and Relay Ammo held by a client (a test client has no hands: it never reloads or presses
  Interact). (→ §B 2026-12-05 ninth round)
- **Team cards in local play, the rest.** Seen in `coop3 grant` runs (eighth round): every effect but Last Light (needs both
  guests down at once) and One Heart (not granted); Tether burnt only once in 420 s, because the guests hold a 2 m ring
  round P1 and enemies rarely cross so short a beam. (→ §B 2026-12-01 eighth round)
- **A Mortar shell on a client.** "Mortar" is the Stage 2+ *enemy* (E3), not the tower. Ninth round, two `online god 2` runs:
  the host logs `[Net] Mortar shells aimed at ...` / `[Net] Mortar shell hit ... (online)` - both 0; gunner lines hit the
  friend 8 and 11 times (`[Net] an enemy mark hit Profile 2 (online)`, same code path), enemy marks are drawn on the client
  (`bossMarks=1-4`). Why not: after the first fall a client stands up at 10 % and drops on its next hit, so it is down for
  most of each wave, and a Mortar only aims at a living player within 11 m. `-netgod` (in the code since the ninth round,
  not yet in a player build) keeps a client up. **Next, with the 0.2.13 build:**
  `& "C:\Users\Philipp\AppData\Local\Temp\claude\a64675460cfdc2ca\84c0b3a1-1362-4e4a-8d59-a02bd2089a06\scratchpad\net_test7.ps1"
  -Variant "online god 2" -PlaySeconds 300 -NetGod` (`-NetGod` adds `-netgod` to each client's arguments); look for `netgod` in the client's follower lines and
  `[Net] Mortar shells aimed at Profile 2 (online)` / `[Net] Mortar shell hit Profile 2 (online)` in Editor.log, plus a
  shell disc on a `net_client_*.png`. Kill credit on a client seen (`[Net] kill credit 1`, `hitsDrawn=911`); the
  sound itself not heard. (→ §B 2026-12-05 ninth round)
- **Flash Freeze adds, by feel.** Crate landing hit and Flash Freeze freezing its adds seen (ninth round); Junk Rain
  crates are cover for the player only (owner 2026-12-05, closed). The two Bruisers stay: in `mortal boss 4` x3 each the
  Stage 4 boss took 216 / 174 / 135 s with them (mean 175) and 175 / 152 / 87 s without (mean 138), +27 % with ranges
  that overlap; the Core took more with them (Stages 4+5 together: 314 / 501 / 340 vs 144 / 122 / 243). Open: the owner
  playing it - if phase 2 drags, one Bruiser (`SpawnGroup_S3W1_Bruiser`, count 1) is the next step. (→ §B 2026-12-05 ninth round)
- **Enemies stuck behind a barricade, Stage 3 layout 1.** `layout1 towers god 3` (tenth round): the probe's barricade turned the
  West lane from 16.1 to 38.0 and SUMMARY read `stuckBursts=172` (`layout3 loadout god 3`, whose barricade changed no lane: 2;
  other runs that day 1-34). Not looked at by eye; Stage 3 took the whole 412 s in both runs, so the barricade is not the only
  reason that stage is slow. Next: a `layout1 god 3` shot or `[Autopilot]` sample of where the stuck enemies stand. (→ §B 2026-12-05 tenth round)
- **Three status icons, by eye.** Overclock and three statuses on one enemy are seen (eleventh round). Open: the icons are about
  15 px tall in the Game view (`Temp/AutopilotShots/status_three.png`) and hit VFX cover the counts; whether that reads in a
  fight is the owner's call. Freeze on top of the three was not caught (`frozen=False` both times). (→ §B 2026-12-05 eleventh round)
- **Run screens, the rest.** Seen (twelfth round, 1080p and 720p): six stat cards plus "+1 more", four perk columns, a perk
  list past 28 that now scrolls with the selection, the first win's ending then the credits then the summary, pad glyphs on
  pause and both run-end screens. Open: (a) the 7th stat card ("+1 more", the Set effects card with six weapons) cannot be
  reached - no paging; (b) the ending's "A Continue" with a pad (the pad win run stalled, see the next item); (c) the summary
  tile "Run completed / ended by" reads oddly on a won run. (→ §B 2026-12-05 twelfth round)
- **`pad` runs lose their fire.** In `steam small pad arsenal god 5` (twelfth round) no weapon fired at all (every magazine
  full, enemies 1.5-2.7 m away) after the pause and loadout-panel probes; in `steam small pad boss 5` only the SMG fired and
  the god-mode player could not out-damage Core Siphon's heal (boss hp 0.80-0.86 for hours; `alive=0` counts adds only, the
  boss was there). `steam pad arsenal cards god 2` took 2266 s, weapons 17 % of the damage (no pad: 771 s, 67-83 %). Not
  found yet whether it is focus (the Input System drops device input when the Game view loses focus) or the probes leaving
  fire released. Next: a `pad god 1` with the focus kept, a `FIRE` sample of the pad's trigger and `_padFire`. (→ §B 2026-12-05 twelfth round)
- **Endless, enemy damage measured per hit.** `endless mortal 1` (twelfth round, 1705 s) played rounds 1-3 in full waves: the
  extra burst and the x1.25 / x1.50 damage factor are seen in the `ENDLESS WAVE` lines, the market and the run end work. Open:
  the factor as a measured hit - SUMMARY `endlessHits[...]` caught only 13 enemy hits in the whole run (fortified Ballistas keep
  enemies off), one in round 2 and none in round 3, so no same-enemy pair across rounds. Needs a run where enemies land hits
  (e.g. `endless legacyhit mortal 1`, or towers off). (→ §B 2026-12-05 twelfth round)

---

## Wartet auf

- **W-1 Steam Cloud's last check.** Waits on the Publish (Du, Steamworks): start through Steam, save once (play a wave),
  quit; Steam then marks "Files Saved to Steam Cloud" done. (→ §C 3.0a item 4)
- **W-2 Endless Steam achievements.** The five `ACH_ENDLESS_*` (texts and icons in `Docs/Steam/achievement_icons/`) and the
  leaderboard `ENDLESS_FURTHEST`'s display name wait on the build with Endless being live. Added earlier, they would go live
  before a build could earn them. (→ §C 3.0a)
- **W-3 Steam event texts.** The voice profile is still a template; waits on two or three of your own posts (personal-voice). (→ §C 3.0a)
- **W-4 Core crack overlays.** Waits on a playtest verdict that the danger glow reads too weak; no art for them. (→ §C 2)
- **W-5 Stage 2-5 ground tilesets.** JPEG data behind `.png` names; waits on a need for transparency, then re-export as real PNG. (→ §C 2)
- **W-6 A friend with Steam.** Waits on a second Steam account: the Steam path of online co-op (lobby, invite, Valve's relay), the
  multi-friend runs, and the lobby check (`[Net] refused ... not in the lobby` must not block a friend). (→ §A 2026-11-23 third round, §B 2026-11-30)
- **W-7 Online "(test)" label off.** C12 waits on A1-A2 in `Docs/Specs/DIY/COOP_ONLINE_2026-11-23.md` section 13. (→ §A 2026-11-25 0.2.10)
- **W-8 Transport pin.** `com.unity.transport` 2.7.5 is pinned in `Packages/manifest.json`; drop the pin once NGO itself requires
  >= 2.7.5. (→ §A 2026-11-25 B7)
