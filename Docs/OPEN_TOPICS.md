# Open Topics — Heartforge

Restructured 2026-11-30 (previous single-list version: 2.26, 2026-11-24).

**Two files.** This file lists only what is still open, in three sections: **Du (Owner)** for things only
you can do, **Agents** for work an AI agent can do next, and **Wartet auf** for items blocked on something
(the entry names it). Finished work and every session log moved, unchanged, to `Docs/CLOSED_TOPICS.md`
(owner decision, 2026-11-30). That file has three parts: **§A** closed work by date, **§B** the session log,
**§C** the old sections 1-5 in full. Each entry points to its details, e.g. `(→ §A 2026-11-23)`.
Entries marked (prüfen) may already be done: check before acting.

`ROADMAP.md` is the plan. This is the punch list. Old papers named here (`PLAYTEST_*`, `RELEASE_*`) are in git: `README.md`
says how to read them. Points that need an owner decision are marked **Decide**; where there is a suggestion it follows as "Suggestion:".

---

## Du (Owner)

### Decisions

- **0.4.4 is built (2026-12-26; it holds 0.4.0 to 0.4.3).** Plan, your decisions G1-G24 and what each package did:
  old paper RELEASE_0_4_4_2026-12-26. **Play it and judge:**
  - **Gates:** does the change at half a wave with 3 s warning end the camping? Backdraft is 2 damage every 2 s, the flanker pack 3-4
    Chasers from Stage 2, the cache comes with 60-90 % chance, at least 10 m away.
  - **Mines:** the 4 m throw, the 6 extra mines per copy, the four charge cards (50 % each, two copies are certain).
  - **Shop prices** at 1.5 x the last three waves' mean income (`ShopService.NormalCardIncomeShare`), and the own shop per player.
  - **Music by ear:** calm and combat go on where they stopped; loop points and the change at a boss.
  - **Agent defaults to confirm:** the Salvager starts with +20 % Salvage Cache Scrap; "8,000 Scrap in one run" took the place of the
    Factory tier 4 achievement (same Steam id `ACH_CHAIN_TIER4`, now "Scrap Rush / Schrottrausch").
  - **Six equal weapons** still need all six slots, so only a class with the slots unlocked can do it.
  (→ §A 2026-12-26 release 0.4.4)

- **From 0.4.3, still to judge:** Heat on shop prices (+5 % per level, `HeatRules.ShopPricePerLevel`, on top of Heat 4's +15 %), and
  whether the Editor hangs stay away on DX11 (shows only over days).

- **0.4.2 is built (Playtest 0.4.0, every point; 2026-12-26; it holds the unshipped 0.4.1).**
  The old paper PLAYTEST_2026-12-22 has every package's result and your decisions E1-E21. **Play it and judge:**
  - **The shop's small card text** at 1280 x 720 (cards are drawn at 0.56 to fit two rows).
  - **Feel:** the 0.25 m gap between twin shots (B10), the Cryo Lance's 72 % slow at Status Power rank 10, LT / RT for
    the Map's class row (LB / RB were taken), the Stage 2 and 3 bosses, the Ring / Spiral field and Tower Surge (hard
    to get out of), the hit-sound thinning (R2.2, by ear).
  - **0.4.1's Scrap curve** (still unplayed): solo with a full tree is meant to fall short of a full build.
  - **G1** by hand in the player build (cursor after a window switch), never on Profile 2.
  (→ §A 2026-12-26)

- **Decide: points from the docs merge (2026-12-26), each with a suggestion.**
  - **D1 Support Tower.** Its text promises "Pulses resources and boosts the network"; it does neither (0.3 DPS, 18 Scrap, 20 Alloy
    unlock). Suggestion: make the text true with one effect that exists already: towers within its range fire 15 % faster, 25 % at MAX
    (the Overclock Beacon's aura code), and drop the resource claim. Alternative: remove the tower.
  - **D2 Knockback.** `HitReactionData._knockbackDistance` (0.26) is read by nothing; you asked for more on 2026-11-17 (Q10).
    Suggestion: build it small: Chasers, Gunners and Saboteurs only, at most once per 0.4 s per enemy, never bosses, elites or
    Bruisers, and stopped by walls, so that SMG and Beam cannot hold a wave in place.
  - **D3 Relic evolution.** Marksman's Trial evolves after 6 ranged kills, Adaptive Plating after 8 waves, and both count from the
    run's start: taken after the Stage 1 boss, the plating evolves two waves later. Suggestion: 20 and 18 as the paper said, and
    keep counting from the run's start.
  - **D4 Class power of local co-op guests.** Only P1's class power runs on one PC, so a guest's class is little more than its
    health and start weapon. Since 2026-12-26 guests get no class cards, because those did nothing. Suggestion: build class power per
    player (`CharacterEffects` from one static to one per seat), then give the class cards back. The largest item here: a release
    of its own.
  - **D5 Skill Points.** 232 can be earned, the trees cost 221 to 230, so 2 to 11 stay over. Suggestion: accept it. The catch is
    elsewhere, see D6.
  - **D6 Alloy for mastery.** 39 of the 232 SP need all 13 weapons fully upgraded. That costs 11,703 Alloy; one-time income is 4,050,
    a full clear pays 50 plus elites. Without mastery 193 SP exist and no tree can be filled. Suggestion: weapon tracks a third cheaper
    (base 3 to 2, Fire Speed 11 to 7), or mastery at half of the ranks.
  - **D7 Set bonus at three copies.** Ten of 13 weapons lose the +15 % damage of the 2-copy tier at three. Suggestion: keep the
    lower tier's damage in the higher ones.
  - **D8 Heat 4 and 8.** Heat 4 also raises weapon upgrades and repairs, its text names shop and towers. Heat 8 says "Healing is
    halved", but Field Dressing and the paid repair stay full. Suggestion: change the texts, not the numbers.
  - **D9 Upgrade card at the screen edge** (four mockups in `Specs/img/upgrade_card_edge/`). Suggestion: A, the card steps aside and
    never covers the HUD strip; it keeps every value readable.
  - **D10 Engineer's extra pad on Stage 5** adds nothing (all eight open). Suggestion: one authored ninth pad near the Core.
  - **D11 German words.** The game mixes Skillpunkte / Fertigkeitspunkte, Upgrades / Verbesserungen, Run / Lauf, Records /
    Aufzeichnungen / Statistik, Schrott / Ressourcen, Frost / Einfrieren / Verlangsamt, Turmplatz / Slot / Platz, Host / Gastgeber.
    Suggestion: Skillpunkte, Upgrades, Run, Rekorde, Schrott, Frost, Turmplatz, Gastgeber.
  - **D12 Shop names.** All five stages show "Foundry Exchange"; the names in `Shop_Stage2-5` never appear. Suggestion: show them.

- **Suggestions for the points above and below (2026-12-26).**
  - **Next version:** put the fixes under Agents into 0.4.5 and upload that one instead of 0.4.4: one upload, one set of patch notes.
  - **Steam order:** save the open Steamworks drafts, take the Factory out of the texts, press Publish, upload, then W-1 and W-2.
  - **One playtest instead of the long list:** about an hour on Profile 3. (1) Stage 1-2 with sound on: gates, mines, shop prices,
    music, weapon cues. (2) A Heat run to the Stage 3 boss: helpers, Tower Surge, Salvage Cache. (3) Ten minutes of co-op with real pads:
    lobby, shop columns, pause. Write down only what bothers you; everything you do not mention gets closed.
  - **Close the two "Unplayed backlog" entries** (Sep and Oct 2026): you have played six versions since, and the 2026-12-22 playtest
    covered those screens.
  - **Watch the Editor hangs until 2027-01-02**, then close if none came.
  - **0.4.x follow-ups:** drop what only an autopilot log would show (0.4.2 c, e, i; 0.4.0's mine life); do the footer overflow, "WAVE 7/6"
    and the guest's A reaching tower building in the pause with 0.4.5.

### Steam: builds, Steamworks, store

- **Upload the newest build.** SteamPipe > Web-Uploads, depot 5420921, set live on `default`. Newest: **0.4.4** in
  `Builds/Windows` (2026-12-26; it holds 0.4.0 to 0.4.3), zipped as `Builds/Steam/heartforge_0.4.4_depot_5420921.zip`. Patch notes
  `Docs/Steam/patch_notes/0.4.4.txt`; 0.4.0's to 0.4.3's cover the earlier changes. Online friends need the same version, and since
  0.4.4 the game refuses another one with a message. (→ §A 2026-12-26 release 0.4.4)
- **Take the Factory out of the Steam texts (0.4.4).** The store page still sells a Factory chain. Own texts naming it: `STEAM_PAGE.md`
  lines 165, 181, 206, 225, 258 and `Steam/STEAMWORKS_GUIDE.md` 233, 259, 269. Do it with the upload, not before.
- **Steamworks achievements changed in 0.4.4.** New name and text for `ACH_CHAIN_TIER4` (Scrap Rush / Schrottrausch: 8,000 Scrap in one
  run), new text for `ACH_UNLOCK_SALVAGER` (3,000 Scrap in one run); all in `Tools/achievements.json`, icons in
  `Steam/achievement_icons/`. Publish them with the upload.
- **Save three Steamworks pages (prepared 2026-12-01, two Chrome tabs left open).** (1) Store page, Early Access tab:
  "current state" rewritten in English and German (88 cards, relics, Endless, Heat, co-op); Basic Info: *Co-op > LAN*
  ticked (Local was already on). Press **Save**, then the store Publish tab. (2) Content survey: a draft copied from the
  published answers, General Topics with *Online interactivity* and *In-game chat* ticked (the online chat is free
  text, unfiltered). Press **Save and Continue**, go through to **Publish Ratings**. (3) *Co-op > Online* and an
  "Online Co-Op" tag stay off until A1-A3 of `Specs/Coop.md` (Still open) pass (W-6). (→ §B 2026-12-01 roadmap 0.3)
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

- **Listen to the 8 stage loops and the 33 new cues (0.4.0, slice 18 F1/F2).** Nobody has heard any of them. Loops
  (Audio 51-58, Calm and Combat for Stages 2-5, about 3 min each): the loop point, and whether each fits its stage. Cues
  (Audio 59-91, synthesized by `Tools/synth_sfx.py`, levels set by measurement only): tower fire / build / upgrade, every
  enemy's death and attack, boss eruption / enrage / helper call, stage change, event warning, and fire / crit of the four
  new weapons - in a crowded wave: too loud, too quiet, tiring? Death cues are throttled per cue (0.05 s, 6 per second).
  A Mine Layer burst has no sound of its own. (`Specs/Audio.md`)
- **Stage 3 boss Volley telegraph (Asset 98b, delivered 2026-12-15).** Wired; the game stretches its height to the
  wall's real width (art is 16:9). Open for you: the chevrons point inward from both ends, so
  the art does not show which way the wall flies - keep it, or regenerate with arrows only pointing away from the boss.

- **Listen to the 18 weapon cues (synthesized 2026-12-07).** Every weapon now has its own fire and crit sound
  (`Tools/synth_sfx.py`, `sfx_weapon_*`), volumes matched by measurement only. Play two or three weapons (SMG and Rapid
  repeat most): is one too loud, too quiet or tiring? Also look at the new muzzle flash and the coloured hit sparks.
  (`Specs/Weapons.md`, → §B 2026-12-07 twenty-second round)

- **Listen to Audio 29-32 (synthesized 2026-12-05).** Core hit, card reveal Rare and Legendary, logo sting: made by
  `Tools/synth_sfx.py` and wired; nobody has heard them. What to listen for is in `AUDIO_ASSET_PROMPTS.md`; a real clip can
  replace each one in the same cue any time. (→ §B 2026-12-05)

### Play-checks: eyes, ears, hands, hardware

- **0.4.1 by hand.** Shots in `Temp/AutopilotShots/`: `vfx_enemy_death_stage1-5`, `bullets_stage1-5`,
  `vfx_boss_death_stage1-5`, `coop_camera_spread`, `coop_upgrade_p2`, `coop_shop_p2`, `run_summary_damage`. By hand: the
  settings rows with the mouse (arrows and bar), the cache cue and the countdown ticks (agents cannot hear), the co-op
  weapon panels at 55 % (text size), the small figures at the widest co-op zoom (offer: a zoom limit), real pads in the
  lobby, shop, pause and undo, and the German co-op texts.

- **0.4.0 by hand (slice 18, built 2026-12-16).** Every number is a starting value, seen only in autopilot runs
  (details: old paper Slices/18_RELEASE_0_4_0_SLICE §6). Play and judge:
  (a) **Mirrored arenas:** do they feel different from the plain ones?
  (b) **Boss moments:** the eruption as a payoff (see the Decide above: it plays behind the card screen), the phase flash,
  the enrage pulse staying readable beside a telegraph, the stage-change wave.
  (c) **Boss helpers in a Heat run:** helpers each phase, reinforcements every 20 s (12 s enraged, cap 8). Hint: in one
  `strong3 tough mortal boss 1` run the autopilot topped the Core up 12 times in the Stage 1 boss fight against 3 without
  helpers (one run each); Stage 4's Saboteur helpers crowd the player when no towers stand.
  (d) **The four new weapons** (unlock them in Progression on Profile 3): are Glaive and mines fun? Hints: the **Glaive may
  now be too strong** - after the tuning it dealt 50 % of all weapon damage in one god run, with two copies and Twinned;
  **mines still mostly burst at the cap** (81 % of them, where the autopilot had walked away; the share should fall when
  enemies walk the floor); two Mine Layer copies share one cap of 6; the **Arc Caster's reach is short** (7 m; 15 hits in
  Stage 1 in one run).
  (e) **Each arena event once:** Slag Spill, Containment Breach, Scrap Rain, Whiteout (its frost rings are low contrast on
  the ice floor), Core Flux. They now start 3-6 s into a wave; whether real waves leave enough time is not measured.
  (f) **Online with a real friend:** all of the above was seen only with a local player-build client.
  Listening: see "Listen to the 8 stage loops and the 33 new cues" above.

- **0.3.1 by hand (playtest 2026-12-09).** Autopilot saw the rest (→ §B 2026-12-13); these need you:
  (a) the cursor after Alt+Tab, borderless at 3440 × 1440, brightness 50 / 150 % in menus and in a run (screenshots cannot
  show the OS cursor or real brightness); (b) "Show Hints Again" then Cancel undoes it; (c) Remote Play Together from a Steam
  start: guest crosshairs, a mouse P1 with pad guests on the card bands (hover, click, the 20 s timer), relics P1 → P2 → P3
  with each pad, a guest opening pause and LB/RB / LT/RT, three build menus at once, and the run end opening Steam's Remote
  Play window (only a Steam build with a live session can show it); (d) the online lobby on Steam staying open (needs W-6);
  (e) pad aim keeping its direction and aim assist at 0 % / 100 %; (f) the new tower numbers and the Heat death penalty in
  real runs (Ballista 4.48 / Support 0.30 DPS base, Mortar splash 1.4 m at 60 %: starting values); (g) the round-2 balance:
  bosses take 100 % from the Ballista and 35 % from other towers, weapons -10 % (towers 16 % / 38 % in two `mortal 1`
  runs, bosses of Stages 1-2 fell in 7-12 s); (h) the menu cursor, the combat ring as mouse cursor at 32 px and at
  64 px on a 1440 p screen (no screenshot shows the hardware cursor), and the Fused Round burst; (i) online relics with
  a real friend: each picks at the same time, a friend who waits 30 s gets the first offer.

- **0.3.0 by hand (slice 17).** All numbers are starting values, seen only in autopilot runs:
  (a) the three Factory lines' share (11-15 % of a run's Scrap in god runs), War Chest beside Hoarder's Edge, Thermal Shock
  (+60 %) on the Scorcher, Cascade Failure stacked on the Catalyst's own contagion (both spread on one death), Heat Sink;
  (b) the HUD Factory counter "+N" and the tier pips under the Scrap feed read small, at 2560 × 1080 barely
  (`wide/stage1_pause_factory.png`); (c) the "Core untouched ×3 · +6 Scrap" notice sits over the shop's card titles
  (fixed 2026-12-14: notices wait while the shop or a build menu is open); (d) the Mortar shell is drawn a little large (~45 px mid-windup, 40 planned), the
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

- **Watch: the Unity Editor hangs (owner 2026-12-22).** Hangs since 2026-12-07 on DX12, four of them from 2026-12-21 to 12-25: a D3D12 fence that was never
  signalled, no driver reset in Windows, twice the frame after a `ScreenCapture`. Since 2026-12-26 Editor and game run on DX11
  (old paper RELEASE_0_4_3_2026-12-26 §2 H1). Close this after a week of runs without one; if it comes back, keep
  `Editor-prev.log` and restore Profile 2 and `profile.json`.

- **Bugs for the next version.** Found by checking the specs against the code (2026-12-26), read in code, not tried in play.
  Confirmed by a second look:
  - **B1 Temper lost on a slot swap.** The paid Endless steps belong to slot and weapon (`EndlessMarket.TemperKey`), and `SwapSlots`
    does not move them.
  - **B2 Salvage Cache pays too little.** It counts one burst of the authored wave, without extra bursts, co-op or Endless
    (`ArenaObjectiveService.ResolveWaveScrapBudget`), and so also comes during the first burst.
  - **B3 Splitters do not split in boss fights** (`WaveManager.OnCombatantDied`, the boss branch). Stages 3 and 5 call them.
  - **B4 Forge Charge hits wider than its lane:** 1.1 to each side, drawn 0.8 (`BossSignatureRunner`).
  - **B5 Continue resets repair prices** and the Custodian's free repair: neither is in the run save.
  - **B6 Relics of a co-op partner do not evolve:** `WaveManager` tells P1's hand only.
  - **B7 The hint for the first Skill Point never shows** (`MetaRewardLedger`).
  Reported, not looked at again: B8 Core and boss warning sounds share the budget and can be dropped in a full fight; B9 Burn or Poison
  on the player restarts its tick timer with each hit; B10 the Splitshot Gunner's two bolts fly on top of each other; B11 Pour Line can
  keep a gate closed for three waves; B12 wrong key names in the New Run hint and the profile footer; B13 the tutorial
  says "Resources" for Scrap, the Sentinel speaks of armour, the Vanguard's text of "every" tier (the 2-copy tier needs two); B14 a friend
  still connected but in the menu makes the host's next solo run play at two-player difficulty (`NetSession.RemotePlayerCount`).
- **The co-op Endless leaderboard is shown nowhere.** Suggestion: a third view in Records > Endless, once online leaves "(test)" (W-7);
  until then hardly anyone has an entry.

- **0.4.4, the rest.** (a) 0.4.3 and older cannot play online with 0.4.4 (another mine message). (b) A co-op run continued with a different
  player count draws new shop offers; what a seat bought and its reroll price still count. (c) A guest whose pad is unplugged in the shop
  is done with that shop, also when the pad comes back.

- **0.4.2 follow-ups (noticed by the package agents, left alone).** (a) done in 0.4.3. (b) done in 0.4.4. (c) The pause perk list shows a D2 per-card legendary's per-card value, not its current total
  (`DescribePerkLines` totals only Reactive Plating). (d) Legendary cards come rarely (weight 1 to Common 10, from Stage
  3): no D2 card face was seen on screen. (e) The co-op shop probe's `SHOP P2 second weapon` line reads `refused=False`
  when P2 holds Market Insider (right by E15; the line does not say so). (f) A three-line shop footer runs slightly over
  its plate. (g) No real pad up / down press over the two shop rows was driven (Edit Mode test only). (h) Online co-op
  with D1 / D2 cards only reasoned about; the `online god 1` probe (0 mismatches) had none of them and played the new
  shop on the host only. (i) The crit gold in the damage bars is close to the solo rows' gold fill.

- **0.4.1 follow-ups (noticed by the package agents, left alone).** (a) Card texts state base Scrap ("every elite pays
  25 Scrap", Factory cards) and now drift from what arrives under the curve. (b), (c) done in 0.4.4.
  (d) In the co-op pause a guest's A still reaches tower building. (e) Stage
  2 layout 2 keeps a 0.46 m gap at a barricade end; the random cover props are not in `walltest`. (f) Boss bursts draw
  22 px; the HUD showed "WAVE 7/6" during a boss clear beat; Stages 2-5 hitch at the boss death under `fast`. (g) done in 0.4.4. (h) Online tests: `-netgod` blocks new achievements,
  but those already recorded in a copied profile would still go to Steam: empty that list in every scratch copy.

- **0.4.0, the rest (slice 18 §6).** Not seen in play: the Core Flux damage factor under load (`coreHitsEased=0` in every
  run), a Core Flux pull next to a wall corner, a boss enrage on an online client (bosses died in 10-60 s), a mine's actual
  life (no log line; ~13.5 s from the formula). One online client shot (`180451`, Stage 3) shows a blue disc cut off along a
  vertical edge beside a mine burst, cause unknown. The empty attack name in `[Boss]  hit Profile 2 (online)`.

- **Playtest 0.3.0, the rest after 0.3.1 (built 2026-12-13).** Everything in the old paper PLAYTEST_2026-12-09 is built
  and rounds 2-3 (2026-12-14). Open, small: a guest's upgrade card stepping aside for another seat's browser is proven
  by the sweep test only (no autopilot shot caught both at once); a card that steps aside keeps 16 px from the screen
  edge, not the usual 130, so near the top it can sit over the HUD - four mockups for the owner's choice in
  `Docs/Specs/img/upgrade_card_edge/` (today, A sideways and the HUD strip barred, B a compact card, C the HUD under
  the card dims).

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
  (a) One Heart and (c) the DOWN labels: done in 0.4.4 (seen in play). Open: (b) The "Last Light!" notice was not on the shot taken 0.6 s after it fired
  (the strip showed "+81 Scrap (stage start)" first). (d) Tether with a guest standing farther from P1 (it burnt once in 420 s, guests hold a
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
- **W-2 Endless Steam achievements.** The five `ACH_ENDLESS_*` (rounds 3, 5, 10, 15, 20 since 0.4.4) (texts and icons in `Docs/Steam/achievement_icons/`) and the
  leaderboard `ENDLESS_FURTHEST`'s display name wait on the build with Endless being live. Added earlier, they would go live
  before a build could earn them. (→ §C 3.0a)
- **W-3 Steam event texts.** The voice profile is still a template; waits on two or three of your own posts (personal-voice). (→ §C 3.0a)
- **W-4 Core crack overlays.** Waits on a playtest verdict that the danger glow reads too weak; no art for them. (→ §C 2)
- **W-6 A friend with Steam.** Waits on a second Steam account: the Steam path of online co-op (lobby, invite, Valve's relay), the
  multi-friend runs, and the lobby check (`[Net] refused ... not in the lobby` must not block a friend). (→ §A 2026-11-23 third round, §B 2026-11-30)
- **W-7 Online "(test)" label off.** C12 waits on A1-A2 in `Docs/Specs/Coop.md`, "Still open". (→ §A 2026-11-25 0.2.10)
- **W-8 Transport pin.** `com.unity.transport` 2.7.5 is pinned in `Packages/manifest.json`; drop the pin once NGO itself requires
  >= 2.7.5. (→ §A 2026-11-25 B7)

---

## Ideas never built

Kept from the papers merged on 2026-12-26. Nobody decided for or against them; take one up as a proposal, or strike it.

Suggestion, in this order: (1) stage relic pools with the three new relics, more variety per run for little code; (2) Endless barricade
spikes and the hired drone, Scrap has little use late; (3) co-op pings, small and needed online; (4) the Custodian's end node, the other
classes have one; (5) achievements per arena event and for a co-op win, both cheap. Strike: Core repair in a fight and the Gunner's line hitting
towers (both add chores), own tower pads per player (the pads are already few), the second co-op boss (helpers fill that role since 0.4.0).

- **Co-op:** a second boss at 60 / 80 % health; own tower pads per player; pings; class combos of two players; a co-op tab in Records;
  achievements for a co-op win and two-player Endless round 10; class tower pads and the Arc Caster set bonus online.
- **Endless:** barricade spikes (80 Scrap), a hired Sentry Drone (200 Scrap, up to three).
- **Classes and weapons:** Vanguard "every sixth volley is a full ring" or "reload refunds on kill"; an end node for the Custodian (Core
  regeneration, or the shockwave as a big node); a passive that rewards empty slots; Poison taking a share of a boss's maximum health.
- **Relics:** pools per stage; Overclocked Core, Scavenger's Contract, Twin Chamber.
- **Bosses:** a projectile sprite per boss; designs not picked: Slag Lob, Crucible Spill, Pulse Nodes, Overload Grid, Magnet Pull, Grinder
  Sweep, Ice Mirrors, Glacier Spikes, Lock Grid, Overclocked Lances.
- **World:** the Core grows with the run; Core repair in a fight; the Gunner's line hits towers; art for forge, vents, crane, conduits and power
  lines; icons for pad traits and for Magazine and Reach; one achievement per arena event.
- **Other:** recorded weapon sounds instead of synthesized ones; a second ending after the first Ascension rank; the "next goal" line naming
  Alloy upgrades; watching a first-time player in the guided run.
