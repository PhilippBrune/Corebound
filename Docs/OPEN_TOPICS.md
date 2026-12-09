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

### Steam: builds, Steamworks, store

- **Upload the newest build.** SteamPipe > Web-Uploads, depot 5420921, set live on `default`. Newest: **0.3.0** in
  `Builds/Windows` (2026-12-08, release 0.3.0 = slice 17); not zipped yet - zip the folder as
  `Builds/Steam/heartforge_0.3.0_depot_5420921.zip` (no `steam_appid.txt` in it). Last zip:
  `heartforge_0.2.14_depot_5420921.zip`. Patch notes `Docs/Steam/patch_notes/0.3.0.txt` (and 0.2.14 / 0.2.13 / 0.2.12 /
  0.2.11 if not posted yet). Online friends need 0.3.0 too. (→ §B 2026-12-08 twenty-third round)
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

- **Listen to the 18 weapon cues (synthesized 2026-12-07).** Every weapon now has its own fire and crit sound
  (`Tools/synth_sfx.py`, `sfx_weapon_*`), volumes matched by measurement only. Play two or three weapons (SMG and Rapid
  repeat most): is one too loud, too quiet or tiring? Also look at the new muzzle flash and the coloured hit sparks.
  (`Specs/DIY/WEAPON_FEEL_2026-12-07.md`, → §B 2026-12-07 twenty-second round)

- **Listen to Audio 29-32 (synthesized 2026-12-05).** Core hit, card reveal Rare and Legendary, logo sting: made by
  `Tools/synth_sfx.py` and wired; nobody has heard them. What to listen for is in `AUDIO_ASSET_PROMPTS.md`; a real clip can
  replace each one in the same cue any time. (→ §B 2026-12-05)

### Play-checks: eyes, ears, hands, hardware

- **0.3.0 by hand (slice 17).** All numbers are starting values, seen only in autopilot runs:
  (a) the three Factory lines' share (11-15 % of a run's Scrap in god runs), War Chest beside Hoarder's Edge, Thermal Shock
  (+60 %) on the Scorcher, Cascade Failure stacked on the Catalyst's own contagion (both spread on one death), Heat Sink;
  (b) the HUD Factory counter "+N" and the tier pips under the Scrap feed read small, at 2560 × 1080 barely
  (`wide/stage1_pause_factory.png`); (c) the "Core untouched ×3 · +6 Scrap" notice sits over the shop's card titles
  (older placement, seen with four offers); (d) the Mortar shell is drawn a little large (~45 px mid-windup, 40 planned), the
  Saboteur at 1.6× with a -45° facing (`Temp/AutopilotShots/P12/`); (e) the next-goal line ignores Alloy upgrades, and with
  every tree full it can still name Skill Points; (f) online: Thermal Shock and a friend's fourth shop offer (Market
  Insider) never played; (g) quit after a quest or a first card, Continue, lose: the entry must be in "New this run".
  (→ §B 2026-12-08 twenty-third round)

- **Third-person 3D demo, round 2 - feel by hand.** *Heartforge > 3D Demo TP > Play* (or `play` in `Demo3DTPRequest.txt`):
  mouse (click the Game view to capture it; Esc frees it) and pad (right stick turns, RT fires all weapons, X reloads,
  Y builds, Back next wave; cards with A/D, D-pad or mouse). Check: card faces and shop by hand, the voxel enemies and boss,
  the x3 map's pace, the boss fight's fairness. The bot only proves the logic. (→ §B 2026-11-30 fifth round)
- **Controller, cursor, tutorial (0.2.0 fixes).** Controller feel after the latency changes; the hidden cursor with a real pad
  (screenshots cannot show the OS cursor); the tutorial order in a real guided run. (→ §A 2026-11-23 second round, §C 4)
- **Fire held through a menu (fix 2026-12-06, not yet in a build).** In a player build with a real pad: hold RT while a
  card reward, the shop and the loadout panel open and close - the weapons must fire again without letting go. The same with
  the left mouse button held. Then alt-tab out and back with RT held. Before the fix fire stayed off until a fresh press; the
  alt-tab case was only seen on the Editor's virtual pad. (→ §B 2026-12-06 seventeenth round)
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

- **Factory misses a New Run's first WaveStarted (found 2026-12-08, slice 17 P2).** Stage 1 wave 1's `WaveStarted`
  never reaches `FactoryService.OnWaveStarted`, so that wave's tier check waits for the first kill (the ledger does not rely on it; cause not
  looked for). Older than 0.3.0. (→ §B 2026-12-08 twenty-third round)
- **Editor hang on a D3D12 fence (again 2026-12-08).** During slice 17 P3's fourth autopilot run the Editor stopped
  (`d3d12: failed to wait for fence`), the third time since 2026-12-07 (twice that day); the owner restarted it. Driver side, not game code as far as seen;
  each time a long Play Mode run on DX12. Suggestion, if it repeats: start the Editor with `-force-d3d11`.
  (→ §B 2026-12-07 twentieth round)
- **Class end nodes, the rest (built 2026-12-06, sixteenth round).** Seen: Extra Foundation on Stages 1-4 (9 pads where 8
  open on Stages 3-4), Reroll Interest (mortal run; owner 2026-12-07: 2 less per 100 held, was 50), Toxic Conduction on the map
  (nineteenth round). Open: (a) the Engineer's extra pad adds nothing on Stage 5 (all eight lane pads open already) - the
  owner's call whether Stage 5 should get a pad outside the authored set; (b) both the extra pad and the paid reroll are off
  online; (c) the end nodes reuse card stat icons (Asset 149, no own art). (→ §B 2026-12-07 nineteenth round)
- **Boss enrage, the rest (built 2026-12-06, sixteenth round).** Seen: the enrage, its banner, an enraged fight resolving
  (`steam small pad tough boss 5`, dead at 455.7 s) and the x1.5 landing on the player (`tough mortal boss 5`: 2.28 -> 3.42).
  Not seen: the banner on an online client, in Endless (`endless tough boss 1` played rounds 1-2, no boss past 105 s - needs
  a longer fight, e.g. `endless tough mortal boss 1` or a weaker loadout) and on the Stage 5 Echoes. (→ §B 2026-12-06
  sixteenth round, seventeenth round)
- **Team cards in local play, the rest.** Every effect seen (eighth round; Last Light and One Heart in the eighteenth).
  Open: (a) One Heart: in `coop3 grant Card_TeamOneHeart mortal 1` P3 once read 0.81 while P1 and P2 read 0.91 (the pool
  share), so some damage seems to skip the pool - likely status ticks (`TakeSharedDamage`/`ApplyStatusTickDamage` do not
  go through `TryAbsorbOneHeart`); not checked. (b) The "Last Light!" notice was not on the shot taken 0.6 s after it fired
  (the strip showed "+81 Scrap (stage start)" first). (c) The top-left down badges draw "P2"/"P3" over "DOWN"
  (`coop_lastlight_stage1.png`). (d) Tether with a guest standing farther from P1 (it burnt once in 420 s, guests hold a
  2 m ring round P1) - optional. (→ §B 2026-12-01 eighth round, 2026-12-06 eighteenth round)
- **A Mortar shell on a client, by eye.** Shells aimed at and hitting the client are seen in the log (eighteenth round), and
  the marks reach the client (gunner lanes on `net_client_*.png`). No client shot caught a shell disc yet: about 80 shots, a disc
  lasts 1.1 s, shots come every 5 s. Next, if wanted: `online mortarfriend god 2` with `net_test8.ps1` (it keeps every
  client shot in `scratchpad\net_r17_shots\all`) and a look at the wave 3+ shots. (→ §B 2026-12-06 eighteenth round)
- **Flash Freeze adds, by feel.** Crate landing hit and Flash Freeze freezing its adds seen (ninth round); Junk Rain
  crates are cover for the player only (owner 2026-12-05, closed). The two Bruisers stay: in `mortal boss 4` x3 each the
  Stage 4 boss took 216 / 174 / 135 s with them (mean 175) and 175 / 152 / 87 s without (mean 138), +27 % with ranges
  that overlap; the Core took more with them (Stages 4+5 together: 314 / 501 / 340 vs 144 / 122 / 243). Open: the owner
  playing it - if phase 2 drags, one Bruiser (`SpawnGroup_S3W1_Bruiser`, count 1) is the next step. (→ §B 2026-12-05 ninth round)
- **Three status icons, by eye.** Overclock and three statuses on one enemy are seen (eleventh round). Open: the icons are about
  15 px tall in the Game view (`Temp/AutopilotShots/status_three.png`) and hit VFX cover the counts; whether that reads in a
  fight is the owner's call. Freeze on top of the three was not caught (`frozen=False` both times). (→ §B 2026-12-05 eleventh round)
- **Run screens, the rest.** The stat-card window, the won-run tile and the German check are done (→ §B 2026-12-07 twentieth
  round). Left: on the ending a faint "Temper 85 - +1 Ascension Point" notice shows through above the title (seventeenth round).
- **Endless, enemy damage measured per hit.** Still not measured. `notowers endless mortal 1` (2026-12-07, before tower
  silencing) still had towers, because the intermission build gate places them: 1683 s, few hits, and no pair of the same
  enemy on the same stage across rounds. With towers silenced (`DebugGodMode.TowersSilenced`, built and compiled) the
  player alone needed 60 min for Stages 1-3 of round 1, and then the Editor hung (d3d12 fence). Next:
  `notowers endless strong3 mortal boss 1` - Stage 1 plays in full each round, later stages skip to the boss, and
  `endlessHits` keys are now `r<round> s<stage> <target> <enemy>`. (→ §B 2026-12-07 twentieth round)

---

## Wartet auf

- **W-1 Steam Cloud's last check.** Waits on the Publish (Du, Steamworks): start through Steam, save once (play a wave),
  quit; Steam then marks "Files Saved to Steam Cloud" done. (→ §C 3.0a item 4)
- **W-2 Endless Steam achievements.** The five `ACH_ENDLESS_*` (texts and icons in `Docs/Steam/achievement_icons/`) and the
  leaderboard `ENDLESS_FURTHEST`'s display name wait on the build with Endless being live. Added earlier, they would go live
  before a build could earn them. (→ §C 3.0a)
- **W-3 Steam event texts.** The voice profile is still a template; waits on two or three of your own posts (personal-voice). (→ §C 3.0a)
- **W-4 Core crack overlays.** Waits on a playtest verdict that the danger glow reads too weak; no art for them. (→ §C 2)
- **W-6 A friend with Steam.** Waits on a second Steam account: the Steam path of online co-op (lobby, invite, Valve's relay), the
  multi-friend runs, and the lobby check (`[Net] refused ... not in the lobby` must not block a friend). (→ §A 2026-11-23 third round, §B 2026-11-30)
- **W-7 Online "(test)" label off.** C12 waits on A1-A2 in `Docs/Specs/DIY/COOP_ONLINE_2026-11-23.md` section 13. (→ §A 2026-11-25 0.2.10)
- **W-8 Transport pin.** `com.unity.transport` 2.7.5 is pinned in `Packages/manifest.json`; drop the pin once NGO itself requires
  >= 2.7.5. (→ §A 2026-11-25 B7)
