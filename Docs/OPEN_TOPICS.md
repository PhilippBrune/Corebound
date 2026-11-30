# Open Topics — Heartforge

Version 2.26 · 2026-11-24 · **The single live list.** Closed topics are deleted, not archived — git
history holds what was fixed and why. Do not start a new report file; add here.

`08_IMPLEMENTATION_BACKLOG.md` is the plan. This is the punch list. Every open point carries a
suggestion; points that need an owner decision are marked **Decide**.

**Closed 2026-11-24, fourth round** (owner: the fallen rule - watch until the wave is beaten, then 10 % -
and the rest of the online list; asked back in two rounds):
- **Fallen rule** in local and online co-op; online a fallen player watches a teammate (`COOP_ONLINE` 11).
- **Online steps 6-8:** pause runs on online (reward and shop still wait), Endless online with a market
  each, friends restart towers, crates block everywhere, rejoin for players of the run, a mismatch check,
  three players tested.
- **Playtest 0.2.4 (owner list, same day; MP part played over Steam):**
  - Online client: the host's enemies and boss carry their sprites (`NetEnemy._sprite`, a project path),
    the boss bar reads `NetEnemy.BossHealth`, names are the Steam persona or the profile name
    (`NetAvatar.DisplayNameOrSeat`), remote players sit in the top team strip; the white square was the
    own avatar's name badge (`NetAvatar._badge` now only for others).
  - Arenas x1.5 (`Tools/build_arena_layouts.py` `GAME_SCALE`; Stage 1 24 x 15). Spawns, Scrap and the
    player are kept on open floor (`ArenaLayoutRuntime.InsideFloor`); bosses slide around blocked floor.
  - Boss base attacks: the marked field hits (`BossRuntimeController.HitMarkedField`), its shots spare
    players (`CombatProjectile.SparePlayers`); the aim locks when the windup starts, so a lance or
    volley mark no longer follows the player (`_windupAim`). Not yet seen landing in play: the mortal
    autopilot kept out of the Stage 2 ring.
  - After a boss: a build phase in the old stage (`WaveManager.IsBuildPhaseAfterBoss`), HUD "STAGE
    CLEARED".
  - Run lost: Try Again / Main Menu / Damage Split buttons, clicks only on buttons; Progression right
    click back; New Run shows weapon slots; Pause > Player lists active set effects.
  - Status effects twice as long; Status I (Burn, Freeze) and Status II (Poison, Bleed) gate the status
    weapons and cards (`UnlockDefinition._requiresUnlockId`). Full Kit focus from one copy.
  - Enemy rework: decided 2026-11-25 (E1-E7 with the new types), built for 0.2.6 - see below.
- **0.2.5 built:** `Builds/Steam/heartforge_0.2.5_depot_5420921.zip` (rebuilt 2026-11-25 with the final release
  notes), notes `Docs/Steam/patch_notes/0.2.5.txt`. Upload: owner.

**Closed 2026-11-25** (owner: set up the 24 agent-skills; more damage for test runs; implement ENEMY_REWORK;
the 0.2.5 rebuild had not happened):
- agent-skills: phase table in `CLAUDE.md` (Plugins and skills) and a memory.
- Autopilot `strongN` (player and tower hits xN) and SUMMARY `byEnemy[...]` / `rework[...]`.
- Enemy rework E1-E7 built (`ENEMY_REWORK_2026-11-24.md` section 7), notes `Docs/Steam/patch_notes/0.2.6.txt`.
  First run `strong2 mortal 3`: lineHits=5 lunges=45 shields=3 absorbed=9 sabotages=6, no exceptions; damage to
  the player ranged=4.8 boss=33 (no Chaser/Bruiser contact landed), Core took ~475 (topped up). **Not seen in play:**
  Mortar shells (Stage 2), Bruiser stun, Splitter (Stage 4+), the marks on a friend's PC. **Open:** E7 retune
  after the owner plays it; no "before" run was made.
- **0.2.7 (same day, owner: plan and fix the four online code gaps):** Mortar aims at friends' avatars
  (`EnemyMarks.NearestPlayer`); a friend hears hits and kills (`NetShots.DrawHits` -> `AudioManager.PlayRemoteHitStatic`,
  one hit cue per 0.05 s); a friend's kill credits their own weapon quest (`DamageContext.RemoteOwner`, carried through
  status ticks, `NetAvatar.KillCreditRpc`) - seen: `[Net] kill credit 1 (last weapon_rapid)` on the client, 83/83 tests,
  mismatches=0. Built, `Builds/Steam/heartforge_0.2.7_depot_5420921.zip`. **Not seen:** a Mortar shell on a friend
  (the online run starts on Stage 1 whatever the number), the sound by ear. **Team cards online - built 2026-11-29 in 0.2.9 (phases 1+2 of the plan in one build, no separate 0.2.8):**
  `TeamPlay` (team cards active in local co-op or online with a friend), friends' avatars counted in `CoopPlayers`
  (`Friends()`, living/within/down/all-within, `NearestMate`), `NetTeamHands` (every copy sends its team-card values,
  `CardService.TeamSum` and the host's Covering Fire/Spotter/Crossfire/Core Bond read them), a host-relayed
  `NetAvatar.TeamEffect` channel (Heal, Shield, Refill, Hurt, Scrap) for Cheer, Phoenix Link, Supply Drop, Relay Ammo,
  Shared Plating, Guardian Angel and Bounty Split, `BannerRpc` for the Rally Banner, the host doing Tether (lane under
  EnemyMarks) and Last Light. Not offered online (`TeamPlay.OfferedOnline`): Swap Step, One Heart, Field Medic, Quick
  Hands, Echo Fire. Tests 85/85 (2 new, `OnlineTeamCardTests`). Online test with `-netteamcard`: the client took Cheer,
  the host logged `team totals from client 1: TeamCheer=0.05`, mismatches=0, no exceptions. **Not seen:** any effect
  firing (no elite died in Stage 1 waves 1-4), the C cards by hand, two friends. Depot
  `Builds/Steam/heartforge_0.2.9_depot_5420921.zip`, notes `Docs/Steam/patch_notes/0.2.9.txt`.
  **Online open list and decisions (2026-11-29):** `COOP_ONLINE_2026-11-23.md` section 13. Owner: no early
  stand-up by holding Interact, in local co-op either (only after the wave or boss); Echo Fire and Swap Step to be
  made online-ready, One Heart stays local-only; plan only, nothing built until asked.
  **Built 2026-11-29 evening in 0.2.10 (owner: "setze B, C und D um"):** section 13 B-D of `COOP_ONLINE`.
  - D13: no early stand-up (hold-Interact revive gone from `CoopDirector`, the autopilot's `coopN` guests, the team
    strip and the chat line). Field Medic = whoever fell stands up with +25 % (`StandUpHealth`, `TeamSum`), Quick
    Hands = whoever fell is untouchable for the first 3 s of the next wave, Rally = after a wave with a fall the team
    fires 20 % faster for the first 8 s of the next (`TeamCardDriver.OnWaveStarted`). Card assets re-valued.
  - D14: Swap Step online (`NetAvatar.TeamEffect.Swap` with a position), Echo Fire online (`NetAvatar.FiredRpc`, at
    most 10/s, `shortcut:` noted). `TeamPlay.OfferedOnline` hides only One Heart.
  - C8 tower requests of a stage that is over are refunded (`TowerService.SendOrRefundRequests`); C9 Endless catch-up
    by round (`NetAvatar.RunRound`); C10 Guardian Angel: one list on every copy (`GuardianUsedRpc`, keyed by the host's
    round and stage) - until now it was also never cleared per stage online; C11 Unity Transport disconnect timeout
    10 s (Steam's default is already 10 s, not checked in play). C12 ("(test)" off) waits for A1-A2.
  - B4: `online god N` starts the host and every client on stage N (`StartRunRpc` carries the stage).
    `-netgrant Card_A,Card_B` gives a test client cards at the run's start.
  - **Two bugs found by the B runs and fixed:** (1) `WaveManager` added `CoopDirector` (and so `TeamCardDriver`) only
    in local co-op - online **no** team effect that acts on its own ever fired in 0.2.9. (2) `RunPersistenceController`
    cleared the run save whenever this PC's player fell - in co-op and online that lost Continue, and an online
    client lost its Endless flag, seed and Heat (its Endless round-2 arenas rolled apart from the host's: 33
    `MISMATCH layout`). Now only the Core or the last player down clears it.
  - Seen in the B runs (Editor host + player-build clients, Profile 2 copies): stage 3 and 4 starts on both copies;
    enemy marks on a client (`bossMarks` up to 6 in waves, 52 in a boss); the Stage 1-5 bosses' signatures with
    two friends (FrostLanes, CoreSiphon, HammerAndSparks, ScrapGolems aimed at and hit a friend), a three-player run
    to Completed with mismatches=0 on both clients; a friend's Tether burning (940 ticks), Echo Fire (100+ echoes),
    Rally Banner, Supply Drop, Bounty Split Scrap, Cheer heal (`team Heal 0.05` on a client); Endless online to round 2
    with the market on both copies, mismatches=0 after fix (2). Tests 85/85.
  - **Not seen:** Swap Step and Guardian Angel firing online (the test client has no hands / nobody was near a
    lethal hit), Relay Ammo, Phoenix Link, the new Field Medic / Quick Hands / Rally in play, a rejoin into a later
    Endless round, the full wave-by-wave run with two friends (the three-player run skipped to the bosses).
  - **B7, fixed 2026-11-30 (owner: "analysiere plane und fixe"):** a client killed hard (Stop-Process) on localhost
    made the host stop receiving from **every** client (`flownForClients` frozen at 152); 10 s later both clients
    dropped. Cause, read in the package source: Unity Transport 2.6.0 `UDPNetworkInterface.ReceiveJob` skips a receive
    completion marked `Failed` without `ReceiveQueue.ReleaseBuffer`. On Windows every packet the host still sends to the
    dead port comes back as an ICMP "port unreachable", which fails one receive; the 128 receive buffers
    (`MaxPacketQueueSize`) leak within seconds and the host hears nobody. Unity Transport 2.7.5 (2026-11-09, changelog:
    "exhausting the receive queue, causing the server to not be able to receive anything anymore") adds the release;
    `com.unity.transport` 2.7.5 is now pinned in `Packages/manifest.json` (NGO 2.14 asks for >= 2.6.0). Rerun of
    `online3 god 1` crash: host noticed `client 2 disconnected`, stayed at 2 clients, `flownForClients` kept rising
    (429 -> 449), friend A stayed with mismatches=0. Tests 89/89. Not tested: two PCs over the LAN, the host closing
    the app (the Editor is the host), the Steam path (Steam Networking Sockets, never affected by this code).
    Drop the manifest pin when NGO itself requires >= 2.7.5.
  Earlier finding (kept for the record):
  online there are **no** team cards at all - `CoopLobby.LaunchOnline` starts no `CoopSession`, so `CoopSession.IsActive`
  is false, `CanOfferCard` never offers them and every team effect is gated off. Planned (owner approved, after the
  limit reset 2026-11-29): phase 1 (0.2.8) `TeamPlay.Active`, friends' avatars counted in `CoopPlayers`, shared hand
  totals (`NetTeamHands`), groups C/D hidden online; phase 2 (0.2.9) host-authority RPCs for group C. Card-by-card table
  and steps: `~/.claude/plans/gentle-beaming-whistle.md`.
- Online test client never connected (twice, 2026-11-24/25: "Failed to connect to server" while the Editor hosted).
  Likely cause: the player is built with `runInBackground` off, so a copy without focus stops ticking; `NetSession.Begin`
  now turns it on. Verified 2026-11-25 on the 0.2.6 build: the client joined, mismatches=0, proxies and the
  enemies' marks drawn on the client (`bossMarks=1` in a Stage 1 wave). Also: `online god boss 1` is not a valid request
  ("did not understand 'boss 1'") - use `online god 1`.

**Closed 2026-11-24, third round** (owner: the remote player was drawn far too big; "what are the next
steps for online?"; asked back: the size fix into 0.2.3, a "beta pack" next):
- **Remote player size fixed** and repacked into the 0.2.3 depot.
- **Beta pack in 0.2.4** (`COOP_ONLINE` section 10): boss warnings drawn on every PC, boss attacks aimed at
  and hitting every player (local guests too), a fallen online player down-not-out until the next wave,
  a friend leaving (host plays on), the host leaving (friends back to the menu with a message).
- **0.2.4 built:** `Builds/Steam/heartforge_0.2.4_depot_5420921.zip`, notes `Docs/Steam/patch_notes/0.2.4.txt`.

**Closed 2026-11-24, second round** (owner: "continue what's still open for online play"; asked back:
steps 4 and 5 fully, Scrap per player, freeze for all for now, 0.2.3 with depot and notes):
- **Online co-op steps 4-5 built** (`COOP_ONLINE` section 9): the host decides every hit, shots and hit
  feedback on every PC, Scrap per player (pickups pay whoever reaches them), towers and barricades owned
  by the host and requested by clients, the same arena on every copy (0.2.2 rolled one per copy), freeze
  for all with "Waiting for P2 ...", enemy bolts on remote players at the 5 % share (0.2.2: full).
- **Local co-op:** Scrap pickups fly to the nearest living player, not only to P1.
- **Autopilot:** the pause probe waits while the weapon menu is open (a pending weapon left the pause
  open for good).
- **0.2.3 built:** `Builds/Steam/heartforge_0.2.3_depot_5420921.zip`, notes `Docs/Steam/patch_notes/0.2.3.txt`.

**Closed 2026-11-24:** the landmark in the middle of each arena reads as solid - drawn as a raised block
(owner chose mockup A, `Specs/DIY/img/landmark_solid_mockup.jpg`) until the landmark art (Assets 138-142)
is delivered. In the 0.2.2 depot.

**Closed 2026-11-23, fourth round** (owner: COOP_TEAM_CARDS, the online steps for a beta test with a
friend, Steam names, progress per player, Kratossos, Steam Cloud, patch-notes files, a random class;
grilled in three rounds):
- **All 24 team cards built** (`COOP_TEAM_CARDS` section 7 lists where a card differs).
- **Online co-op steps 2-3 and the real lobby** as "Online (test)" in 0.2.2: Steam lobby, Steam names,
  chat, remote players, the host's waves and enemies on every copy (`COOP_ONLINE` section 8).
- **Local guests play from their own profile** (classes, skills, XP, class wins, Heat).
- **Random class** in New Run and the co-op lobby.
- **Company name Kratossos:** saves in `LocalLow/Kratossos/Heartforge`, a fresh start (owner); the old
  `DefaultCompany` folder stays on disk. Steam Cloud rows back to `Kratossos/Heartforge`, [Cross-Platform]
  kept (saved, not published).
- **Patch notes as a Steam event file** with every build: `Docs/Steam/patch_notes/0.2.2.txt`.

**Closed 2026-11-23, third round** (owner's playtest of 0.2.0 on Steam, COOP_CARDS, COOP_ONLINE, a team
cards spec, Steamworks; grilled in two rounds):
- **Co-op cards (`COOP_CARDS`) built:** every player has their own hand, all pick at the same time (guests
  in columns beside P1's screen, 20 s), weapon cards into the picker's loadout, a relic per player after a
  boss, the nine team cards. New spec **`Specs/DIY/COOP_TEAM_CARDS_2026-11-23.md`**: 24 more co-op-only
  cards across all rarities - **for you to pick from** (T1-T5).
- **Online co-op step 1 (`COOP_ONLINE`, hidden):** Netcode for GameObjects 2.14.0, a Steam transport
  (Steam Networking Sockets) and a Steam lobby in `SteamPlatform.Networking.cs`, Unity Transport for
  development; each copy sees the other's player as a ghost. Tested on this PC: the Editor hosting a run,
  the 0.2.1 player joining - connected, the host's ghost walked on the client. **Steam path not tested**
  (needs two Steam accounts): launch option `-netsteamhost`, then invite a friend. Steps 2-8 next.
- **Co-op lobby as mockup A** (class row with a marker per player, portraits, smaller) and **teammates'
  health** (bars over the players, P2/P3 rows in the HUD's top band - not on the map).
- **Playtest 0.2.0 fixes:** the Co-op row's text no longer runs under its chip; Settings scrolls six rows
  at a time (Accessibility's last row hit the hint bar); What's new has a tab per version; the cursor hides
  and hover stops while a gamepad leads (`PointerGate`); controller latency - XInput polled at 250 Hz
  instead of 60, one frame queued instead of two, a quick second D-pad tap no longer dropped; tutorial
  steps wait for their phase (towers between waves, combat steps in combat), reordered, the loadout key
  shown for the device in use; Records and the pause menu show only the leading device's keys.
- **Dark borderless fullscreen:** the HDR output now uses Windows' SDR white (280 nits on your
  AW3425DW, read through the DisplayConfig API) as its paper white instead of Unity's own default
  (`WindowsSdrWhite`, `DisplayOutput`).
- **Steamworks (saved, not published - your call):** the Cloud rows pointed at `LocalLow/Kratossos/
  Heartforge`, but the game saves to `LocalLow/DefaultCompany/Heartforge` - all five rows corrected;
  Steam Leaderboards and HDR available ticked; store capsules, page background and library art uploaded
  (the drop needed "Update or View Base Store Assets" first, and the agent's earlier file input was the
  game manuals'); shortcut and app icon from the game icon. The launch option already reads
  `Heartforge.exe`.

**Closed 2026-11-23, second round** (owner, after a grilling round: co-op menu into 0.2.0, Steamworks
Cloud / installer / Remote Play Together, Heat achievements, a co-op cards spec, this list's
recommendations):
- **Co-op in 0.2.0 as early access** - the main-menu row "Co-op" opens a lobby for 2-3 players
  (any pads, one keyboard), Remote Play Together invite, normal / Heat / Endless runs, Continue with
  the saved seats (`Specs/DIY/MULTIPLAYER_2026-11-22.md` section 8). Specs: `COOP_CARDS_2026-11-23.md`
  (picks for everyone and team cards), `COOP_ONLINE_2026-11-23.md` (real netcode, about 4-5 months).
- **Heat I-X achievements** (won on that level with every class) with drawn emblem icons; together
  with the five Endless ones entered in Steamworks (55 achievements now, saved, not published).
- **1.3 deleted:** the `Docs/AI` scaffold and `.continue/` (git), `.ollama/` and `Profile_01` (Recycle Bin).
- **1.7 done:** the build switches Unity Analytics, Insights, crash/performance reporting and engine
  diagnostics off; a start of 0.2.0 wrote no `Unity/` folder.
- **1.8 done in Steamworks:** the five Auto-Cloud rows (`meta/run/statistics/history.json` recursive,
  `profile.json` not) and Visual C++ 2022 - saved, not published.
- **3.0b done:** relic names and descriptions, wave plates and the history's "ended by" in German
  (3.0c was already done).
- **2 done:** the menu background's watermark un-blended (original `be_mainmenu_background.png`); the
  store capsules, Steam icons and the exe icon rebuilt from the delivered key art and game icon.
- **Store page:** Players now Single-player + Co-op (Local / Shared-Split Screen); Steam switched Remote
  Play Together on with it - saved, not published.

**Closed 2026-11-23** (owner: implement HEAT_LEVELS, STATUS_BALANCE, ENDLESS_SCRAP and MULTIPLAYER with
all recommendations, then build 0.2.0):
- **Status balance - built** (`Specs/DIY/STATUS_BALANCE_2026-11-22.md` section 7): ticks scale with the
  applying hit (Burn 6 %, Poison 4 %, Bleed 5 %, flat value as floor); burning enemies take +15 %,
  poisoned ones cannot heal, Bleed's closing hit adds 2 % of max health, frozen ones are crit about
  twice as often; towers the same.
- **Endless Scrap - built** (`Specs/DIY/ENDLESS_SCRAP_2026-11-22.md` section 7): the round market
  between rounds (Reforge, Overclock, Temper, Fortify) and the 4 : 1 XP bank at the run's end.
- **Heat - built** (`Specs/DIY/HEAT_LEVELS_2026-11-22.md` section 8): ten levels per class, the chip on
  New Run, HUD, summary, Records, +5 % XP a level.
- **Co-op - being built:** the whole spec over several rounds; hidden until complete, so 0.2.0 ships
  without it. Steps 1 (players) and 2 (scaling, down and revive) are built and played by the
  autopilot (`coopN`); step 3 (own economy) is next (`Specs/DIY/MULTIPLAYER_2026-11-22.md` section 8).
- **0.2.0:** the unreleased 0.1.5 became 0.2.0 (release notes with three new lines at the top).

**Closed 2026-11-22, second round** (owner: implement TOWERS_AND_MAP and LOGO_INTRO as they are,
recommend on their open points; a playtest list of 16 points):
- **Towers and map - built** (`Specs/DIY/TOWERS_AND_MAP_2026-11-17.md` section 7): three hand-built
  layouts per stage (`Tools/build_arena_layouts.py`), irregular walls around a landmark, lanes the
  enemies follow, the gate plan one wave ahead ("Next wave: West + North" and glowing gates),
  barricades on fork sockets (20 Scrap, moving free, a cut gate refused), pads that never shrink from
  stage to stage (Endless Stage 5 -> 1 included), ranges 4.5-5, one feature per stage. Recommendations
  for its open points are in its section 6.
- **Logo intro - built** (`Specs/DIY/LOGO_INTRO_2026-11-22.md` section 4): 2.5 s at game start, any key
  skips it without also pressing Start; a procedural hum until Audio Asset 32 is delivered.
- **Playtest 2026-11-22:** Focused Lens / Rapid Chamber and Volatile Payload / Overdrive Core no longer
  identical (a test now forbids identical cards); "FIRST FIND" on cards this profile never took; the
  boss's arrival holds every input and the boss turns solid when it ends; selling a weapon asks once;
  bosses from Stage 2 have 5x health; New Run shows the Upgrades' and skill tree's gain beside each
  start weapon; weapon upgrades cost base x2 x1.8^tier; Endless enemies +20 % per round (capped x4);
  the run end has a damage split (View / I: every slot, every tower, drones, status); Records >
  Endless has no "ended by"; new card Hoarder's Edge (+3 % weapon damage per 100 Scrap held, Rare).
- **Already built, asked again:** every recommendation of `BOSS_ATTACKS_2026-11-04` (built 2026-11-12)
  and `OTHER_MENUS_2026-11-03` (built 2026-11-04) - each spec's section 7.

**Closed 2026-11-22** (Q13-Q23 of the 2026-11-18 round, owner: all recommendations):
- **Weapons orbit per slot, glowing by set tier** (Q2, Q13): one icon per filled slot, copies side by
  side; a copy holding a Set Bonus tier glows in its weapon's accent colour, brighter from Paired to
  Perfected (`WeaponOrbitView`). Set tiers have no colour of their own, so the accent is the one the
  HUD's set pips use.
- **Enemy and boss bolts 1.5x as big** (Q3), hitbox included (`CombatProjectile.HostileDrawScale`).
- **"New this run" on the run-end screen** (Q11, Q22): classes, discovered weapons, the second slot,
  new cards (one chip with the count), Core Logs, achievements and quests with their reward; "+N more"
  when the row is full (`RunNews`). Achievement names EN/DE are in the game now
  (`AchievementNames`, generated by `Tools/build_achievement_names.py`).
- **Profiles can be renamed** (Q8): R / Y on a profile card, typed straight in; a gamepad in a Steam
  build gets Steam's on-screen keyboard; 16 characters, empty is "Profile N" again. Names live in
  `profile.json` beside the profile folders.
- **What's new** (Q7, Q19, Q20): a button left of the profile chip with a dot while the newest version
  is unread; View / I opens it too. The notes are `StreamingAssets/ReleaseNotes.json` - **your turn:
  read and approve the texts** (0.1.0-0.1.5, reconstructed from the commits and the Steamworks guide;
  0.1.5 has no date until it is built).
- **Screen hints** (Q10, Q21): a card the first time a profile opens New Run, Progression, Records,
  Settings, Profiles, the card reward, the shop, tower building, the weapon menu or pause. Confirm,
  Cancel or a click closes it. Settings > Controls: "Screen Hints" on/off and "Show Hints Again".
  Never in the tutorial run.
- **Dark borderless fullscreen** (Q12, Q23): the player outputs HDR when Windows HDR is on, tonemapped
  to Windows' white level, and Settings > Graphics has "Brightness" 50-150 % (`DisplayOutput`, Player
  Settings "Use HDR Display Output"). Post-processing is now on for every camera (the default volume is
  neutral, the picture unchanged in SDR).
- **Two specs to read:** `Specs/DIY/TOWERS_AND_MAP_2026-11-17.md` reworked (three layouts per stage,
  irregular arenas around a landmark, the gate plan, barricades on fork sockets; new mockups) and
  `Specs/DIY/LOGO_INTRO_2026-11-22.md` (the logo intro, Q14) - both are built after your go.

**Closed 2026-11-18:**
- **Enemy bolts on the player (old 1.10, Q44):** owner "erstmal die 5 %" - bolts deal 5 % to the
  player (`CombatProjectile.PlayerBoltDamageShare`); revisit after playing.
- **Endless Run - built** (`Specs/DIY/ENDLESS_RUN_2026-11-17.md` section 7, every recommendation, plus
  the Steam leaderboard of Q9): own menu row after the first won run, Stages 1-5 on a loop with the
  growth per round, round banner and HUD, its own summary, history and Records tab (your runs /
  Global / Friends), five achievements with icons. Autopilot `endless boss 1` played to round 22.

**Closed 2026-11-16:**
- **Burn, Poison, Bleed - built** (old 1.6; `Specs/DIY/STATUS_EFFECTS_2026-11-12.md` section 7, every
  recommendation): Burn jumps on death, Poison grows 5 % every 5 ticks up to +50 %, Bleed (new) ticks
  five times and hits double, Serrated Rounds as its source, a status row over every enemy.
- **Boss attacks played without god mode** (new autopilot variant `mortal`): damage, slows and the
  tower restart reach the player; what is still unseen is in section 4.
- **Steam rename, the parts that need no publish** - see 1.5.

**Closed 2026-11-12:**
- **New boss attacks - built** (old 1.6; `Specs/DIY/BOSS_ATTACKS_2026-11-04.md` section 7, every
  recommendation): one signature attack per boss phase beside its base pattern - Forge Charge,
  Hammer and Sparks, Containment Beam, Tower Surge, Scrap Golems, Junk Rain, Frost Lanes, Flash
  Freeze, Core Siphon, Echoes. All ten seen firing in `steam tough boss 1/4/5` (new variant `tough`:
  four times the boss's health). What god mode hides is in section 4.
- **OTHER_MENUS** (asked again 2026-11-11): already built 2026-11-04; one fix - leaving Play could
  throw in `RunOverlayView.Hide` because the overlay canvas was destroyed first.

**Closed 2026-11-09:**
- **The name is Heartforge** (old 1.5; `Specs/DIY/GAME_NAME_2026-10-26.md`): namespaces, menus, data,
  tools and docs, `productName` and the exe, a stand-in logo, rebuilt store images. The saves were
  copied once to `LocalLow/DefaultCompany/Heartforge` (the Corebound folder stays as it was); no
  migration in code, because nobody outside this machine has the game. A backup of the state
  before the rename: `refs/backup/pre-heartforge`.
- **OmniRoute** installed for this project only (`.omniroute/`, `Tools/omniroute.ps1`). Keyless free
  providers connected: DuckDuckGo and AI Horde answer (Horde only as `aihorde/<model>`; `horde/` gets
  a 401); UncloseAI's server refused connections; Cloudflare Playground needs Playwright and
  Chromium. Every other free tier needs the owner's account or key.

**Closed 2026-11-04:**
- **The pause menu, the end of a run, the relic reveal - built** (old 1.6;
  `Specs/DIY/OTHER_MENUS_2026-11-03.md`, all recommendations, mockups first). Pause in the
  route-panel frame with chips, perk wells and stat cards; its Settings tab is the main menu's
  Settings screen; **Confirm no longer leaves the run** - "Leave run…" asks once. A run's end is a
  summary (tiles, loadout, what it paid, the best run, the Core's last line) - a won run had no
  screen before. The relic shows as a card face; the ornate wave plate's messages live in the HUD's
  wave block.
- **Game terms renamed** (old 1.10): Overwatch → Vigil / Wache in all five trees and "Ballista Vigil
  Pulse"; Paragon → Temper / Härtung everywhere the player reads it. Paste the store texts in
  Steamworks when you next edit the page.
- **CLAUDE.md:** agents ask when a request is unclear instead of guessing (owner, 2026-11-03).

**Closed 2026-11-03:**
- **Main menu and its screens, built** (old 1.6; `Specs/DIY/MAIN_MENU_2026-10-26.md`, owner: all
  recommendations P1-1 … P6-1). Continue first with its run line, weapon icons and time; the other
  routes as a quiet column with live hints ("80 things to buy", "39 / 42 cards"); one profile chip
  (◄ ► switches the profile) instead of the pill and the Paragon medallion; the glyph bar; "Press
  Start" only on the attract screen. New Run with class and weapon cards and the selected weapon's
  numbers; three profile cards with a two-second held delete; Settings in the shared frame with
  sliders, on/off chips, defaults, a reset row and **German for every option**; a small Quit dialog;
  Records as tiles and a run table.
- **The boss's arrival** (owner, 2026-10-27: "more cinematic"): inside the boss's existing 5 s spawn
  window - letterbox bars, the camera pans and zooms to the boss, a title card (stage, name), the boss
  fades in and lands with a gold ring and a shake at 3.4 s, the camera returns and the boss bar fills.
  Any button skips to the return; notifications wait; pause holds it. `BossIntroDirector`.
- **Game terms checked** for other people's names (`Specs/DIY/GAME_TERMS_2026-11-03.md`); two
  decisions are 1.10.
- **Which menus are still old-style** answered (`Specs/DIY/OTHER_MENUS_2026-11-03.md`): 1.6.

**Closed 2026-10-26:**
- **Towers and the map, built** (old 1.5; `Specs/DIY/TOWERS_AND_MAP_2026-10-22.md`, owner: all
  recommendations). A level pill under every tower; in the intermission the reach of the tower or
  slot you stand at (now and after the upgrade) and the slot traits as badges; the upgrade card beside
  its tower with a Scrap chip; a calmer floor and contact shadows under everything solid; "×N to come"
  on the gates during a wave. **Shielded is now Overclocked** (+10 % fire rate) - Shielded did nothing,
  no enemy targets towers.
- **Weapon menu, built** (old 1.6; `Specs/DIY/WEAPON_MENU_2026-10-22.md`, all recommendations):
  icons and rarity frames on the slots; damage per second and six stat rows with the next rarity in
  green, from the shot's own resolvers; the upgrade as a card with price and result; the selected
  weapon's set as progress (a Vanguard's extra copy counts and shows as "(+1)"); a side-by-side view
  before replacing a weapon; scrim and glyph footer.
- **A brand-new profile offered "Continue"**: the first load of a profile without `run.json` seeded an
  *active* run from the bootstrap asset (a leftover from the scene-split pass of 2026-09-16), so every
  new player saw Continue before ever playing. Found by starting build 0.1.2 on an empty save folder;
  fixed in `LocalProfileSaveManager` and confirmed in build 0.1.3 on an empty folder (no Continue,
  default settings, Level 1, tutorial unseen). The owner's saves were moved aside and restored
  byte-identical for both tests.
- **The Quit panel told players about "the Unity Editor" and "Play Mode"** - now "This closes the game.
  Your progress is saved." (EN + DE).
- **Skills and plugins** (owner, 2026-10-25): ponytail, addyosmani agent-skills, graphify (a code graph
  in `graphify-out/`, git-ignored) and the prompt skills are installed and written into `CLAUDE.md`.
  OmniRoute is not set up (1.9).

**Closed 2026-10-22:**
- **Combat HUD readability, built** (old 1.5; `Specs/DIY/COMBAT_HUD_READABILITY_2026-10-20.md`, owner:
  all recommendations). Vitals top-left with a ring around the Core and an arc under the player, a
  wave block with an enemies bar (it steps aside while the wave banner shows), Scrap with its crystal
  and factory payouts as a merged feed under it, tier frames and a neutral reload sweep on the weapon
  strip, set chips and a glyph bar with a countdown disc in the intermission. Laid out by
  `HudLayoutTool` into `HUDCanvas`. Seen at 1080p and 720p; what was not seen is under 4.
- **Progression screen, built** (old 1.6; `Specs/DIY/PROGRESSION_SCREEN_2026-10-20.md`, all
  recommendations): currency chips, buyable counts on the tabs, one details column on every tab
  (next rank, tree total, price chip), stat icons on the tree's nodes with the active branch fitted
  whole, buyable unlocks first, shorter Ascension rows, a glyph footer, the main menu's hints hidden
  behind the panel. Its three bugs are fixed: links over node labels, the SP header wrap, and the
  **decimal comma** — fixed for the whole game (`GameCulture`, invariant culture at startup).
- **The wave banner under the notification strip** (old 3.0): the strip moved under the banner and
  factory payouts left it.
- **Asset 118, the stat icon sheet**, delivered and wired: card effect lines, skill-tree nodes, the
  Progression details and the Scrap crystal in the HUD and on price chips.
- **Achievement icons published** (owner, 2026-10-21).

**Closed 2026-10-20:**
- **Reward and Shop readability, built** (`Specs/DIY/REWARD_SHOP_READABILITY_2026-10-19.md`, owner:
  all recommendations P1-1 … P5-1). One `CardFace` prefab in both canvases: rarity ribbon and glow in
  grey / blue / violet / amber-gold, the main effect as a large number, up to three effect lines,
  tag chips lit by the build, NEW / ×n → ×n+1 / SET / REPLACES badges, a "your build: before → after"
  footer, a real price chip with "need N more" and a shake, a glyph bar; the panel art is off and the
  cards are a third larger. Rare and Legendary frames recoloured (stand-ins until the painted
  repaints), two reveal cues (procedural until recorded). Seen in two autopilot runs (EN 1080p,
  DE 720p, and EN again after the last fixes); what was not seen is under 4.
- **A shop weapon could arrive at another tier than its card showed** (found in the code review of the
  card faces): a reward's rolled weapon tier outlived the offer and applied to a later shop purchase of
  the same weapon. Rolls now belong to their offer.
- **All 40 achievement icons uploaded** to Steamworks (each pair replaced; the publish diff is the
  `stats` section, icons only). Publishing is yours (1.4).

**Closed 2026-10-18:**
- **God mode is off in release builds.** `DebugGodMode` compiles to "always off" outside the Editor and
  development builds, so F8 and every caller are dead in what goes to Steam. Checked in the 0.1.2 build:
  its `Assembly-CSharp.dll` no longer contains the switch, the Editor's still does (the autopilot's god
  variants keep working). F9/F10 stage select was already Editor/development-only.
- **Achievement icon prompts, one per picture:** `Docs/AI/AchievementIconPrompts/` (40 files and an
  index). The single Asset 117 prompt did not give the right pictures; each file now carries the full
  frame and style of the game icon and one concrete subject. `Tools/build_achievement_icons.py` takes a
  delivered `source/<API>.png` over the draft automatically.

**Closed 2026-10-13:**
- **Steamworks store checklist complete.** Release date 20 Jan 2027; languages, Early Access genre,
  system requirements, descriptions EN + DE, Early Access answers, support URL, controller and
  accessibility questionnaires, library header and logo position, content survey with published
  ratings (USK 12, Brazil 10), client icons, launch option, German depot language, Steam Cloud.
  Everything verified by re-reading the pages; the list is at the top of
  `Docs/Steam/STEAMWORKS_GUIDE.md` (v1.3). What is still open is 1.4 below.
- **Steam achievements and cloud saves.** All 40 achievements of `STEAM_PAGE.md` §1 unlock in the game
  (Steamworks.NET; `AchievementLedger`, `AchievementTracker`, `SteamPlatform`) and are set up in
  Steamworks with EN + DE text and draft icons; Steam Cloud is on for everyone. The store page ticks
  both features. Build 0.1.0 shows its version in the main menu and carries all of it.

**Closed 2026-10-12:**
- **Protecting the Core (old 1.1), decided P1-1, P2-1, P3-1, P4-1 and built:** threat lines, the
  Core's danger glow, an off-screen edge alert, a hit sound, a screen-edge pulse, two hurt lines,
  a Guard that charges a counter-pulse, intercept and untouched-wave Scrap, and the Core's health on
  the next stage's first banner — with a **Core Alerts** setting. Rules in `Specs/Core.md`,
  "Protecting the Core"; what was verified in `Specs/DIY/CORE_PROTECTION_FEEL_2026-10-07.md`,
  "As built".
- **Settings that never saved:** `SettingsSaveData.Clone()` skipped `_showRunTimer` and
  `_inputDeviceIndex`, so "Show Run Timer" and "Input Device" reverted on every Apply. Fixed.
- **Banners that wrapped under the plate:** a message longer than the plate's one line (German
  ones, "Core untouched +25 XP") now shrinks its font to fit instead of wrapping.
- **Window modes:** Settings → Display Mode now has Windowed (never larger than the screen),
  Borderless Fullscreen, Exclusive Fullscreen and a new **Frameless Window** (no title bar, centred,
  at the chosen resolution). Measured in a Windows player build (Settings.md).
- **Steam:** the Steamworks pages need your sign-in, so `Docs/Steam/STEAMWORKS_GUIDE.md` walks
  through both (App 5420920, store item 1372998) with paste-ready text and the SteamPipe script;
  draft capsules at every size are in `Docs/Steam/store_art/`; *Heartforge > Build > Windows Player*
  builds what gets uploaded.

**Closed 2026-10-07** (third session; details in the commits and the linked docs):
- **Assets 110–113 and a redrawn Asset 14** delivered and wired: all five classes wear their own
  sprite through one path (trimmed to the figure, mipmapped, the same on-screen size and hitbox).
  The art register is grouped by category, and Asset 14's prompt is rewritten in the class style.
- **1.1, as suggested:** a Paragon level costs **6,500 XP** (a); every weapon-rarity roll is logged
  (b, below); boss health and Stage 1 wait for a human run.
- **Legendary weapons fire.** `rollcheck` (200,000 rolls through the game's own function): Common
  61.84%, Rare 26.13%, Epic 10.03%, Legendary 1.99% against the configured 62/26/10/2. In play,
  every roll is logged (`ROLL` lines; `rolls[...]` in SUMMARY and CAMPAIGN): three runs rolled 15,
  18 and 31 times with **1, 2 and 0 Legendary** — 3 in 64. The earlier 0 in 44 had a 41% chance (0.98^44).
- **2.2:** the tower card's baked English is gone from both card sizes (the original is kept as
  `be_tower_info_card_frame.png`); the build card draws "Strong against / Weak against" itself, in
  English and German. The validator treats the five filled panel frames as panels.
- **3.1:** the route panel (`MainMenuRoutePanelPresenter`) is on `UIThemeData` — four presenters now.
- **Section 4, closed by counters and screenshots:** the Salvager's magnet (5.8) and chain floor
  (tier 1 at the first Reward with no tower built — only the floor gives that); Overclock Beacon
  (6 → 13 tower boosts over three waves); Core Aegis (regenerated 0.014 → 0.071, Core 88% → 96%);
  Target Painter stacking (mark bonus 0.15 → 0.30 with a second copy); health bars drain and flash
  after a probe hit; all seven tutorial beats photographed in their panel; German checked on screen.
- **Tutorial beats no longer cover the reward or shop.** The probe showed beats 6 and 7 opening on
  top of the card reward; a beat now waits until the reward and shop are closed. Re-run: both opened
  over the arena in the intermission.
- **German on screen:** the check found and fixed the main menu buttons, Factory node names, the
  reward title, "Kern" in the HUD and run-end text, three weapon names, "Schrott" for Scrap, and 46
  words spelled with ae/oe/ue instead of umlauts across 18 files (the menu footer read
  "Bestaetigen"; four were in code comments quoting the specs). Boss phases had internal ids on the bar ("ReactorSentinel P1"); all ten now have
  names in both languages (English seen on the bar in the trailer run: "Opening Volley",
  "Containment Sweep", "Reclamation", "Cold Watch").
- **Section 5, all (a):** the loadout HUD shows "x3 (+1)"; the skill-tree version is stored per
  class; Records shows the ten class cards in their own row, counted apart from the collection; the
  campaign spends Skill Points and Alloy between runs (greedy: cheapest node, then cheapest upgrade —
  `spendtest` bought 26 node ranks and 48 upgrades from 32 SP and 400 Alloy); Profile 3 keeps its
  repaired save.
- **Steam:** 40 achievement proposals, store text, the capsule list, ten 1920 × 1080 screenshots
  (`Docs/Steam/screenshots/`) and a 43-second rough-cut trailer (`Builds/Steam/`, not in git;
  `Tools/build_trailer.py` rebuilds it) — `Docs/STEAM_PAGE.md`.

---

## 1 · Decide

### 1.1 Balance still waiting for a human — **Decide when you have played**

- **Boss health from Stage 3 on.** Bosses die in 6–9 s with a collected build (5.0–8.0 s for Stages
  3–5 in the two 2026-10-07 god runs, six weapons each). (a) ×2 health for Stages 3–5. (b) Scale with filled weapon slots.
- **Stage 1 for a new player.** The autopilot never beat the Stage 1 boss without god mode. (a) Wait
  for your first run. (b) Soften waves 4–7 and the boss now.
**Suggestion:** both wait for one human full run; note the boss times you see.

### 1.2 Class trees are a first pass — **Decide**

Each class tree is the Vanguard's tree with one class keystone inserted; the concept's bigger nodes
(a fifth tower slot, reroll interest, "Shock arcs to poisoned enemies first") are not built.
(a) Play the classes first and decide per class what its tree is missing. (b) Build the three now.
**Suggestion:** (a).

### 1.3 Files to delete — **Done 2026-11-23** (all four, on your go; see the closed list)

- **`Docs/AI/` agent scaffold, 36 files:** `agents/`, `prompts/`, `Registry/`, `workflows/`,
  `MASTER_PROMPT.md`, `BOOTSTRAP.md`, `SESSION_START.md`, `system.md`, `rules.md`, `context.md`,
  `CREATE_SPEC_PROMPT`, `README.md`, `03_PROJECT_RULES.md`, `04_CODING_GUIDELINES.md`,
  `05_AI_AGENT_GUIDE.md.md`, `AGENT_ROLE_SELECTION.md`, `AGENT_WORKFLOW.md`. They describe a
  ten-agent setup from August (last touched 2026-09-16) that `CLAUDE.md` has replaced. The two asset
  registers, `ART_PIPELINE_AUTOMATION.md` and `Reward_Screen.md` stay.
- **`.continue/`** (Continue extension config, last touched 2026-08-02) and the untracked
  `.ollama/` folder, if you no longer use them.
- **`Profile_01`**, the old test profile (last written 2026-09-29).
**Suggestion:** delete the scaffold; your call on the other two.

### 1.5 Heartforge on Steam: publish, art, launch option — **Do** (only you)

**Done 2026-11-16 (agent, in the owner's Steamworks session):** Valve renamed the app (store Basic
Info and Steamworks name) on request; the three packages are **Heartforge**, **Heartforge for Beta
Testing**, **Heartforge Developer Comp** (saved, live); install folder `Heartforge`, depot 5420921
`Heartforge Content`, Steam Cloud path `DefaultCompany/Heartforge` (the row was set to
[Cross-Platform] after Steam asked to lock it to Windows for good; the pending diff still lists
Windows - check the row before publishing), achievement `ACH_BOSS_5` named
**Heartforge** (its German name falls back to the English one), and the short description and
"Why Early Access" in English and German say Heartforge - all **saved, not published**.
Still yours, in this order:

1. **Publish** the Steamworks settings (Publish tab; the diff lists `common`, `config`, `depots`,
   `ufs`, `stats`) and the store page (store Publish tab). The launch option still points at
   `Corebound.exe` on purpose, so publishing is safe for the builds already on Steam.
2. **Store and library art:** drag the files from `Docs/Steam/store_art/` onto "Drop images here to
   upload" (Graphical Assets → *Update or View Base Store Assets*), store and library tabs. The
   agent's uploads were accepted by the page but not processed; the beta store still shows the
   Corebound capsule.
3. **Build 0.1.4:** upload `Builds/Steam/heartforge_0.1.4_depot_5420921.zip` (guide 3.3), then change
   the launch option to `Heartforge.exe`, set the build live, publish - in one go, or Steam starts an
   exe that is not there.

**Also open:** the trailer still ends on the old logo (`Builds/Steam/corebound_trailer_roughcut.mp4`).
Re-record it with `trailer class catalyst arsenal god 1` while Unity keeps focus (`runInBackground` is
off, so the run stalls behind another window), then `python Tools/build_trailer.py`.
The logo is a stand-in (Asset 02, the old plate with new letters) - generate the real
one, then rerun `Tools/build_store_art.py`. The trademark search (EUIPO / TMview, USPTO) has not been
run. `DefaultCompany` stays in the save path until you name a company (`GAME_NAME` P3; one more copy
of the save folder then). The GitHub repository still says Corebound, and it is public.

### 1.7 The build sends Unity analytics — **Done 2026-11-23** (`PlayerBuildTool` switches it off)

Build 0.1.2 and 0.1.3, started on an empty save folder, wrote Unity Analytics and Insights events
(`LocalLow/.../Heartforge/Unity/<cloud project id>/Analytics`, `Insights/session_end_event`): the
build flips `UnityConnectSettings` `m_Enabled` to 1 (CLAUDE.md), the project is linked to a Unity
Cloud project, and engine diagnostics are on. Players' session data goes to Unity. **Suggestion:**
(a) switch it off for release builds - `PlayerBuildTool` forces `m_Enabled = 0` and engine
diagnostics off before building, and the build is checked for the `Unity/` folder on an empty save
path; or (b) keep it and name it in a privacy notice on the store page.

### 1.8 Steam Cloud also syncs `settings.json` — **Done 2026-11-23** (five rows saved; goes live with the next Publish)

Read on Steamworks 2026-11-16: the one Auto-Cloud row is `*.json` **recursive** (not non-recursive, as
this list said), so the saves in `Profile_0N/` do sync - but so do `settings.json` (resolution,
display mode, which Valve asks not to sync) and the old `Backups_2026-09-30` folder. The guide's five
rows (3.4) would keep those local. **Suggestion:** switch to the five rows when you next publish;
Redistributables: **Visual C++ 2022** only (3.1).

### 1.9 OmniRoute — running, two accounts connected

Owner, 2026-11-12: bounded subtasks go to OmniRoute first, Claude checks them (memory
`omniroute-first`). Antigravity (Gemini and Claude models) and Openference are connected by login;
`antigravity/gemini-3.8-flash-*` drafted the German status texts and reviewed the status-effect diff.
Thinking models need a high `max_tokens` or they answer empty. The daemon has stopped silently
overnight twice - `Tools/omniroute.ps1 serve --no-open --daemon` starts it. Connected without
an account: DuckDuckGo, AI Horde (default model set to one with live workers), Cloudflare Playground
(through the desktop Chrome - `CLOUDFLARE_PLAYGROUND_CHROME_PATH` in `.omniroute/data/.env`, because
Playwright's own headless shell cannot be downloaded here: a TLS-intercepting program on this machine
breaks the certificate chain), UncloseAI (its server refused connections on 2026-11-09). Not
connected: Amazon Q and GitHub Copilot (dashboard *Providers*, if wanted). Left out on purpose: Kiro
(its terms forbid proxy use), Freebuff (suspends free accounts used outside its own client), Qoder
(needs a local `qodercli`). Gemini is API-key only in this version. Prompts sent to the keyless
providers go to anonymous third parties - AI Horde's to volunteers' machines.

### 1.11 Stage 1 for a new profile after the playtest changes — **Decide when you have played**

A fresh-profile autopilot campaign (2026-11-18) lost both runs in Stage 1, waves 5 and 6: the
second half of Stage 1 now comes in two bursts (Q11) and enemy shots hit (Q28). The autopilot does
not dodge, and there is no older campaign to compare with; the campaign ran with bolts at 15 %, which
are 5 % since (closed above). **Suggestion:** play Stage 1 once on a new profile; if it is still too
hard, Stage 1 keeps one burst per wave (`WaveManager.ResolveBurstCount`).

### 1.4 Steam release — **Do** (only you can)

Both Valve checklists are complete (you published, priced at $10.00). 0.1.1 is on Steam (you reported
it uploaded, 2026-10-18). **Build 0.1.3** (2026-10-26, `Builds/Windows/`, not uploaded) adds the
new HUD, Progression, towers, weapon menu and the fresh-profile fix. **Build 0.1.2 was the release candidate:** god mode can no longer be switched
on in it (see Closed 2026-10-18). Left, in this order:
1. **Upload 0.1.2** — `Builds/Steam/heartforge_0.1.2_depot_5420921.zip` via SteamPipe → *Web-Uploads*, and
   set it live on `default`. The agent can upload it again once you sign in to the Steamworks window.
2. ~~Publish the 40 achievement icons~~ — done (owner, 2026-10-21). Later Steamworks changes need the
   same click; the agent's safety rule stops at it.
3. **First test from Steam on Profile 3** — not Profile 2, whose god-mode achievements would unlock
   on your account.
4. **Submit the store page for review** by mid-December (two weeks of "Coming soon" before 20 Jan).
**Suggestion:** 1–2 take a few minutes. Not yet seen in any test run: the set top tier, a Legendary
weapon, four tower types, a stage without towers and a boss kill with the Core below 5 % — the rules
are there, nothing proved them.

---

## 2 · Art and audio

- **Key art and game icon - done 2026-11-23** except the upload: the capsules, Steam icons and exe icon
  are rebuilt from them (`Tools/build_store_art.py`, `PlayerBuildTool.ApplyGameIcon`). **With you:**
  drag `Docs/Steam/store_art/*.png` into Steamworks (the agent's upload is never processed).
- `stage2/3/4/5_ground_tileset.png` are JPEG data behind a `.png` name. **Suggestion:** leave until
  one needs transparency, then re-export as real PNG.
- **Steam capsules** rebuilt from the key art (2026-11-23); upload as in the first point.
- **Audio 29, the Core-hit sound** (`AUDIO_ASSET_PROMPTS`): wired as a procedural low tone until the
  file exists. **Suggestion:** generate it; add the clip to `AudioCue_CoreHit`'s Clip Variations.
- **Core crack overlays** (Core protection A3, "cracks a little more"): no art, so the danger state
  is the glow alone. **Suggestion:** only if the glow reads too weak in your playtest.
- **The main-menu background's watermark - done 2026-11-23:** un-blended from `mainmenu_background.png`
  (original kept as `be_mainmenu_background.png`).
- **Steam key art, game icon, achievement icons** (Assets 114–117): delivered and used.

---

## 3 · Agreed work still open

### 3.0a Playtest 2026-11-17 — bugs, features, balance built; **two specs to read**

27 playtest points, decided in a grilling session (Q1-Q53, owner: "genau so implementieren"):
`Specs/DIY/PLAYTEST_2026-11-17.md`; its section 7 lists what landed (2026-11-17/18). Built: all bugs,
all small features, the additive damage pool, card values x1.5, rarity by stage.
Heat, status balance, the Endless market, co-op and its cards are built (closed above). **Still with
you - in this order:**
1. **Upload 0.2.5:** `Builds/Steam/heartforge_0.2.5_depot_5420921.zip` (built 2026-11-24; 0.2.1-0.2.4 are
   in it) on SteamPipe > Web-Uploads, depot 5420921, set it live on `default`, and post the notes not
   posted yet (`Docs/Steam/patch_notes/0.2.2.txt` ... `0.2.5.txt`) as Steam events (your voice profile is still a template - the text is plain; send me two or three of your own
   posts and I fill it).
2. **Publish** Steamworks settings and store page - the corrected Cloud rows, the two feature ticks, the
   new store and library art and the icons are saved and wait for it (owner, 2026-11-23: "save only").
3. the release-note texts (`StreamingAssets/ReleaseNotes.json`, 0.2.1 with 12 lines).
4. **Steam Cloud's last check is yours:** after the Publish, start through Steam, save once (play a wave),
   quit - Steam then marks "Files Saved to Steam Cloud" done.
- **Not done, your call:** Steam's achievement localization has English only ("Configure Languages") -
  the game shows German names, Steam's overlay English.
- **Your Steam test ran on a fresh Profile 1** (0 / 44 cards): the old `Profile_01` went to the Recycle
  Bin this morning, and `profile.json` still points at 1 - your own save is Profile 3, untouched.
**Endless on Steam, with the build that contains it:** the five `ACH_ENDLESS_*` achievements (texts
and both icons in `Docs/Steam/achievement_icons/`) are **not in Steamworks yet** on purpose - added
now they would go live with the pending publish of 1.5, before a build can earn them. The leaderboard
`ENDLESS_FURTHEST` creates itself on the first start through Steam; give it a display name then.
Art to deliver: Assets 120-127 (tower bases and heads), 128-132 (21:9 side panels), 133-137 (pads).

### 3.0c Tutorial steps have German fields — **Done** (filled before 2026-11-23)

Since 2026-11-17 `TutorialStepData` has `_promptTextDe`, `_beatTitleDe`, `_beatBodyDe`; only the new
Core Guard step has them filled, the other eight still show English in a German run.

### 3.0b German still missing — **Done 2026-11-23** (relics, wave plates, ended-by)

- **Wave plates** read "Wave 4", "Wave 5 Elite" in the German build: the encounter labels come from
  the wave assets with no German field.
- **Relic names and descriptions** are English-only (the relic assets have no German fields; the
  pause menu's Perks tab and the relic card show "Overdriven Barrel" in a German run).
- **Run history keeps "what ended it" in the language the run was played in** - Records shows "Kern
  zerstört" beside "Player died" (`RunHistoryEntry.EndedByLabel` is stored text).
**Suggestion:** store the cause as a key and resolve it when shown; the wave plates as a `_labelDe`
beside each label. (The Settings options are German since 2026-11-03.)

### 3.1 UI theme unification — **four presenters done**

`ProceduralUIBuilder` resolves `UIThemeData`; the skill graph, the Factory chain indicator, Records
and the route panel are on it. Eleven presenters still build through `ProceduralUIFactory`.
The menu screens built since October draw with `MenuKit` (wells, chips, glyphs) instead.
**Suggestion:** the pause overlay next (1.6) - it is the last parchment screen in every run.

---

## 4 · Verification debt — built, compiled, not proven

- **Playtest 0.2.0 fixes (2026-11-23), not seen:** the HDR brightness in borderless fullscreen (an agent
  sees no luminance - please compare fullscreen and windowed), the controller feel after the latency
  changes, the hidden cursor with a real pad, the tutorial's order in a real guided run.
- **Online test (2026-11-23, steps 4-5 on 2026-11-24), not seen:** a friend over Steam (lobby, invite,
  Valve's relay), a client playing with hands - building a tower, raising a barricade, pausing, the chat
  by hand, the drawn shots' and proxies' look on a client, hit sounds there (the client draws hits but
  plays no hit sounds of the host's simulation). Two clients. A client's kills count towards the host's
  weapon quests (shortcut, `COOP_ONLINE` section 9). Beta pack: Containment Beam, Frost Lanes, Flash
  Freeze, Junk Rain, Core Siphon and the Stage 2-4 bosses on a client (only Stage 1's two attacks seen);
  a friend's game crashing (30 s timeout); the host quitting the app instead of leaving the run.
- **Online, open after 0.2.5:** the Steam path with real friends (lobby, invite, Valve's relay, a rejoin
  through the friends list); a friend restarting a tower and walking into a crate by hand; team cards act
  on one PC only online; a friend's kills count towards the host's weapon quests. **Team cards and guest profiles:** most team cards in play, a guest's profile paying
  out after a real run.
- **Online step 1 (2026-11-23), not seen:** the Steam path - a lobby, the invite, a friend joining
  through Valve's relay (two Steam accounts needed).
- **Co-op cards (2026-11-23), not seen:** a guest picking with a real pad, the 20 s timer by hand, Shared
  Plating / Rally / Last Stand / Core Bond in play (the autopilot takes the first card), Continue of a
  co-op run with the guests' hands.
- **Co-op lobby (2026-11-23), not seen:** with real gamepads and a keyboard, the Remote Play Together
  invite from a Steam start, Continue of a saved co-op run, co-op Endless and its leaderboard upload,
  a co-op win's Heat unlock for every class.
- **Heat, status balance, Endless market (2026-11-23), not seen:** the Heat chip on New Run by hand
  (and a class without Heat), Heat 1-9 in a played run (the autopilot ran Heat 10 with boss skips),
  the Heat unlock after a real win, the market with a controller, Overclock (no tower reached its top
  level in the autopilot runs), status damage's share of the damage split on Stage 4-5 and bosses.

- **Towers and map (2026-11-22), not seen:** a barricade raised by a player at a socket (the autopilot
  raises it through the rules, not by walking there and pressing Interact), enemies walking around a
  raised barricade in a played wave, the five features' effects in numbers (Forge burns, vent pulses,
  crane Scrap, conduit slows, power-line range), the tutorial on layout 1, Continue keeping a layout,
  layouts 1 and 3 of Stages 2-5 in play (all fifteen are checked by tests and drawn), the landmark and
  wall art (stand-ins). **Logo intro:** seen by the autopilot (`hints`); its skip by a real key and the
  hum not yet checked.
- **Playtest 2026-11-22, not seen:** the FIRST FIND chip on a real reward, the sell confirmation and the
  New Run "+X" with real Upgrades bought, the boss intro's input lock by hand, the damage split with
  towers (the autopilot runs had one tower), Hoarder's Edge in a run.

- **Q13-Q23 (2026-11-22), not seen:** the HDR output itself (needs a display in Windows HDR mode -
  please look at borderless fullscreen with HDR on and off, and at Brightness), Steam's on-screen
  keyboard for renaming (a Steam build with a gamepad), typing a name by hand (synthetic keys do not
  reach the game), the tower-building hint card (the probe stood on a built tower), the run-end row
  with real unlocks (Profile 2 has them all; it was checked with nine samples), the German texts of
  the new cards and settings on screen, the bigger enemy bolts in a busy wave.

- **Endless (2026-11-18), not seen:** the Steam leaderboard at all (the Editor never starts Steam - it
  needs a build started through Steam, on your profile, never Profile 2), Continue of a saved Endless
  run, an Endless run without god mode or boss skips (waves, extra bursts and enemy damage in play),
  the German texts on screen, the locked row on a profile without a won run.

- **Playtest 2026-11-17, not seen:** the XP bar filling on a summary (the autopilot leaves at once),
  the low-health edge (probes play god mode or top up), the shield badge and its hint (no Reactive
  Plating in a probe yet), the Core Guard tutorial beat, the I-key player view over a reward or the
  shop, "Press Start" skipped on a return from a run, a class card clicked by hand, the hit-stop's
  feel, and **a real 21:9 / 32:9 monitor** (only the Editor's 2560 x 1080 Game view was checked; the
  32:9 clamp relies on Unity pillarboxing a 21:9 size in borderless fullscreen).
- **Boss signature attacks (2026-11-12), not seen:** the Core Siphon tether broken by standing in it,
  a golem's or a crate's landing hit, Flash Freeze freezing adds, Echoes without god mode, the crates'
  effect on enemy pathing. Seen without god mode (`steam tough mortal boss 1`, 2026-11-16): the slam's
  damage, the slows, the tower restart by Interact, Forge Charge's stagger.
- **Status effects (2026-11-16), not seen:** the status row in German or at 720p, three statuses on
  one enemy at once, a burn chaining through a line of enemies.

- **Run screens (2026-11-04), not seen on screen:** gamepad glyphs, more than six stat cards, a perk list long enough for four columns, the first win's ending followed by the summary.

- **Main menu (2026-11-03), not seen on screen:** ◄ ► switching the profile on the main menu and the
  held delete running out (both need a held key the autopilot does not press), the gamepad glyphs
  (`pad`), the Tutorial row and the "New class" chip. Seen: every screen in English at 1080p and in
  German at 720p.
- **Boss arrival (2026-11-03), not seen on screen:** a skip by a key press, the pause menu opened
  during it, Stages 4-5, German. Seen: Stages 1-3 at 1080p (title card, landing, return). **Changed on
  the way:** `CameraShake` no longer moves the camera itself - `CameraFollowController` adds its
  offset; before, both wrote the camera's position in `LateUpdate` in no set order, so whether a hit
  shook the view depended on which ran last. Whether hits now shake visibly was not checked.

- **Towers, map and weapon menu (2026-10-26), not seen on screen:** a tower at MAX, the reach circle
  of an empty traited slot, Stages 3-5 with the floor veil (they use the default strength), a
  Legendary copy in the weapon menu and an unaffordable upgrade's red chip.
- **HUD and Progression (2026-10-22), not seen on screen:** both in German (every new label has its
  German; no German capture yet), the wave block's boss state (boss name, phase and bar), and the
  gamepad glyphs on the intermission bar and the Progression footer (the captures show keyboard
  keys). **One `small` capture with German on Profile 2 settles the first.**
- **Card faces (2026-10-20), not seen on screen:** a price chip in its red "need N more" state and its
  shake (every shop in the runs was affordable; the state is unit-tested), a Legendary card and its
  flash and sting (none was offered), and the keyboard labels of the glyph bar (the autopilot plays on
  a virtual pad). The two reveal cues by ear.
  **Needs your first shop with little Scrap, and your ears.**

- **Class cards being offered** (Rare/Epic; none came up in the probes) and the class unlock
  announcement on a profile that really meets a condition. **Needs your first playtest of a class.**
- **The mark ring and poison tint** on screen: at capture scale they cannot be told from the impacts
  around them. **Needs your eyes.**
- **The victory sting and credits loop** by ear. **Needs your ears.**
- **Hardware cursor:** screenshots cannot capture the OS cursor. **Needs your eyes.**
- **The build card's "Strong against / Weak against" labels** are drawn but were not photographed
  in the build browser (the probe photographed the upgrade card, which hides them on purpose).
- **Salvager chain tier at wave start:** the floor is proven, but the autopilot's first Combat line
  is sampled before wave 1 starts, so "tier 1 from the first second" is reasoned, not seen.
- **Display modes:** switching between them while the game runs (Frameless → Windowed gives the
  frame back first) and Exclusive Fullscreen were not tried in the player — the test set each mode
  in the settings file before launch. **Needs one pass through Settings in a build.**
- **Core protection:** the hit sound by ear (procedural until Audio 29), the Core Alerts toggle
  turning the lines, marker and pulse off, and the second hurt line on screen (spoken per the
  counter, not photographed). The edge alert is proven only with the probe pretending the Core
  was off-screen — the arena camera never loses it. **Needs your ears and one Settings toggle.**

---

## 5 · Unplayed

Verified to compile and, where an autopilot run reaches it, to run — but not played by a human:
- **2026-10-12:** the whole Core-protection layer — whether the lines and the pulse help or clutter,
  whether 3/6 Scrap per untouched wave and +1 per intercept are worth chasing, and whether a Guard
  that charges a pulse makes guarding feel like a counter-attack.
- **2026-10-07:** the five class sprites; the "x3 (+1)" loadout readout; Records' class row; the
  per-class tree version (and its migration from the old single version); the localized boss phases.
- **2026-09-30 / 10-01:** all five classes and their ten cards; the New Run class picker and the
  per-class Progression screen; the Core's voice, the premise, the ending, Core Logs and credits; the
  relic reveal held behind the boss notice; the tutorial beat panel; the new main-menu frames.
- **2026-09-30 (overnight):** the ten new cards; the stage crossfade; tag-weighted offers and rolled
  weapon rarities; the canvases in `OverlayCanvas`; the sheet-driven projectiles and icons.
- **2026-09-29:** Alloy quests; the quest scroll fix; XP per wave; Core placement away from gates;
  the aim-jump fixes and the hardware cursor.
- **2026-09-27/28:** the enemy stuck-watchdog, tower projectiles, the 5-second spawn delay, the
  reward layout, relic text fitting, HUD scale in the pause menu, and the second attempt at the
  profile-swap Continue fix — worth a deliberate check, because the first attempt looked correct
  and was not.

---

## Session log

**2026-11-30 (repo audit, all six findings fixed).** Owner: `/ponytail-audit`, then "fix all findings".
Built: `JsonFileSaveStore.TryLoad` reads `.bak` even when the main file is gone (a failed `File.Replace`
left only the backup, and the profile reset), and keeps an unreadable file as `.broken` before the caller
writes defaults. `profile.json` goes through the same store (tmp + Replace, `.bak` fallback). Online: the
Steam socket accepts only members of the host's lobby (`SteamPlatform.IsLobbyMember`), `NetRoster.Approve`
refuses a fourth player ("session full"), `NetAvatar.TeamEffectRpc` checks the sender. Removed nine unused
packages (2D Animation, Aseprite, PSD Importer, SpriteShape, Tilemap + Extras, AI Inference, Timeline,
Visual Scripting). New `SaveSafetyTests` (level 70 = 161 SP, v2 migration pays once, `.bak` recovery,
`.broken` copy). Compiles; 89 Edit Mode tests pass. **Not yet proven:** the lobby check over real Steam
(a friend joining must still get in - watch for `[Net] refused ... not in the lobby`), and a player build
without the removed packages.
Second audit round, same day: `ProfileSelection.DeleteProfile` now deletes `*.json*` (the `.bak` left
behind would have brought a deleted profile back through the new fallback); a failed Endless-market
Reforge and the shop/tower fallback refunds go through `AddFlat` (they were scaled by Scrap-gain bonuses);
the unused `JsonFileSaveStore.Delete` is gone. 89 tests pass.

**2026-11-23 (third round).** Owner: playtest of 0.2.0 on Steam (12 points), COOP_CARDS and COOP_ONLINE
to implement, a spec for co-op-only cards, Steam Cloud, the store art, the Leaderboards/HDR ticks. Grilled:
online step 1 hidden (Netcode for GameObjects from Unity's registry), the nine team cards built and 24
more specced, the dark picture is borderless fullscreen with Windows HDR on, the pad delay everywhere;
lobby mockup A, team health off the map, Steamworks saved not published, 0.2.1 built at the end. Built:
`CoopRewardRows`, guest `CardService` hands, nine `Card_Team*` cards, `CoopTeamStrip`, head bars,
`PointerGate`, `WindowsSdrWhite`, the playtest fixes above. Steamworks: Cloud rows corrected
(Kratossos -> DefaultCompany), features ticked, art and icons uploaded (saved). 83 Edit Mode tests pass;
`coopmenu3`, `coop3` and `tutorial1` played by the autopilot (`COOP CARD` lines for every guest pick; the
tutorial's beats in their phases); online step 1 connected Editor and player; 0.2.1 built and packed.

**2026-11-23 (second round).** Owner: co-op menus (local and online) into 0.2.0, Steamworks Remote
Play Together / Cloud / installer, a co-op cards spec, the Heat achievements, OPEN_TOPICS with its
recommendations; every prompt from now on starts with a grilling round (memory `grill-first`). Grilled
in four rounds: co-op ships early with Remote Play Together, netcode as a spec; Heat I-X for every
class; co-op allows Heat (lowest ladder, the win counts for all) and Endless (own board); Continue with
saved seats; any pads plus one keyboard. Built: `CoopLobby` and the `Coop` route, co-op seats in the run
save, `ShowRemotePlayInvite` and the co-op Endless board in `SteamPlatform`, Heat I-X (`HighestHeatWon`,
`HeatId`, emblem icons), German relics / wave plates / ended-by, analytics and the exe icon in
`PlayerBuildTool`, the watermark, store art. Autopilot `coopmenuN` (the real lobby on virtual pads).
Steamworks (saved, not published): Cloud rows, Visual C++ 2022, co-op + Remote Play Together, 15
achievements. Build 0.2.0 rebuilt and packed. 83 Edit Mode tests pass.

**2026-11-23.** Owner: implement HEAT_LEVELS, STATUS_BALANCE, ENDLESS_SCRAP and MULTIPLAYER with all
recommendations, then make the build 0.2.0. Asked back once, when co-op's size came up (the spec
itself says weeks): the whole spec over several rounds, hidden until complete. Built: hit-scaled
statuses and their effects (`StatusEffectData`, `StatusEffectRuntime`, `CombatHitReceiver`, a frozen
crit roll in `PlayerCombatController`/`DamageContext`), the round market (`EndlessMarket`,
`EndlessMarketPresenter`, Reforge in `CardService`, the XP bank in `WaveManager`), Heat (`HeatRules`, the
ladder in `MetaProgressionSaveData`, the New Run chip, HUD, summary, Records, the dials in their
places). Autopilot: `heatN`, the market in `endless`. Runs on Profile 2: `heat10 boss 1`,
`endless boss 1`, `cards 1`. Build 0.2.0 (`Builds/Windows`, 278.6 MB). Then co-op steps 1-2 behind no
menu entry: `CoopSession`, `CoopPlayers`, `CoopDirector`, `CoopRules`, guests in `PlayerCombatController`
/ `PlayerController` / `HeartforgeInputReader`, P1 named explicitly in every "the player" lookup,
nearest-player targeting, the scaled layout, down and revive, no friendly fire; autopilot `coopN`
(`coop3 god 1`, `coop3 mortal boss 1`). 83 Edit Mode tests pass (12 new).

**2026-11-22 (second round).** Owner: implement TOWERS_AND_MAP and LOGO_INTRO as they are with
recommendations for their open points, a 16-point playtest list, four concepts (asked back: specs
first) and whether BOSS_ATTACKS / OTHER_MENUS are built (they are). Asked back once: boss health x5 from
Stage 2, slot count never shrinks, the Scrap card at +3 % per 100 (Rare), concepts as specs. Built: the
whole towers-and-map rework (`ArenaLayoutVariant`, `LaneGraph`, `ArenaLayoutRuntime`, the presenter's
`.Layout.cs`, `BarricadeSockets`, `StageFeatureRuntime`, lanes in `EnemyRuntimeController`, the gate
plan in `WaveManager`/`WaveSpawnPlacement`/HUD, pads in `TowerService`, `Tools/build_arena_layouts.py`
with fifteen layouts), the logo intro (`MainMenuLogoIntro`), and every playtest point (see Closed).
Found on the way: the stage's fixed player spots lay outside a slanted wall on Stage 4's Ice Gallery,
so the player could not reach the boss - the player now starts beside the Core on a layout; the lanes
drew as cyan bands (LineRenderer under the 2D renderer) - now quads; the release notes outgrew the
panel - they scroll by lines; the logo intro never showed (read the title's visibility before it was
set, and let one long loading frame run it out) - now decided in `Start` with a capped frame step.
Stage 4 and 5 bosses end on layout 2 (174 s, 188 s, god mode, one SMG). Written: HEAT_LEVELS, STATUS_BALANCE, ENDLESS_SCRAP, MULTIPLAYER, each
with a mockup; art prompts 138-148. Autopilot: `layoutN` with a barricade probe. Runs on Profile 2:
`steam layout1 lose 1`, `steam layout2 lose 1`, `steam layout3 lose 1`, `steam layout2 boss 1`,
`steam layout2 boss 4`. 71 Edit Mode tests pass (5 new).

**2026-11-22.** Owner: "continue" with Q13-Q23; asked back once, answer "all as recommended". Built:
orbit per slot with set glow, enemy bolts 1.5x, the run-end "New this run" row (`RunNews`,
`AchievementNames` and its generator), profile renaming (Steam keyboard on a gamepad), What's new
(`ReleaseNotes`, `StreamingAssets/ReleaseNotes.json`), screen hints (`ScreenHints`, `InputHold` - one
gate in the input reader holds Confirm/Cancel/Pause while a card shows), Brightness and HDR output
(`DisplayOutput`). Written: the reworked TOWERS_AND_MAP spec and the LOGO_INTRO spec with mockups.
Autopilot: variant `hints` (cards on, nine sample news entries with `lose`), a What's new step in the
menu script. Runs on Profile 2: `hints records 1`, `steam hints loadout lose 1`, `hints lose 1`,
`records 1`. 68 Edit Mode tests pass (2 new). The voice profile for player texts is still a template
(no samples of the owner's writing), so the release notes went through `anti-ai` only.

**2026-11-18 (Endless).** Owner: build the Endless spec with every recommendation, Q44 at 5 %, and a
second round of playtest points (Q1-Q12 answered, Q13-Q23 asked back). Built: Endless end to end
(`ENDLESS_RUN_2026-11-17.md` section 7) with the Steam leaderboard, the Records tab and five
achievements whose pictures came from OmniRoute's image model; bolts on the player at 5 %. Found on
the way: the menu row pointed at route 9 instead of 8, and `RunHistorySaveData.Clone` - which the
save manager runs on every save - dropped the Endless list, so no Endless run was ever written; both
fixed, the second with a test (66 Edit Mode tests pass). Autopilot variant `endless`; one run played
22 rounds in god mode (XP and boss times in the spec's section 6).

**2026-11-17/18.** Owner: a 27-point playtest list, grilled in 53 questions, then "genau so
implementieren". Built: every bug (tutorial end, Build-a-Tower timing, Press Start, class click,
relic order, weapon swap before the next stage, boss spawn at the far gate) plus a frozen start
gate after Stage 1's boss found on the way; every small feature (XP bar, low-health edge, ultrawide,
tower card cost, orbiting weapons, hit-stop and feel, bursts, turning towers, story timing, I-key
view, Sets tab, shields, shot hitboxes, 10 starting Scrap); the additive damage pool, card values x1.5,
rarity by stage. 61 Edit Mode tests. Two specs with mockups for the owner: Endless Run, towers and
map. New autopilot variants `wide`, `legacyhit`; `[Overlay]`, `LOADOUT HOLD`, `REWARD left`,
`[Waves] burst` and `NEWRUN sets` lines. Decisions back to the owner: 1.10, 1.11.

**2026-11-16.** Owner: OmniRoute first for subtasks (memory), test the boss attacks without god mode,
take over Steamworks in the open Chrome, build every STATUS_EFFECTS recommendation. Built: Bleed,
Burn jump, Poison growth, `StatusRowView`, Serrated Rounds, 8 Edit Mode tests (51 pass); autopilot
`mortal` (no god mode, top-ups, tower-restart probe) and status-rule shots in `cards`; god mode is now
set explicitly at every autopilot start. Steamworks: packages, install folder, depot, cloud path,
achievement and store texts renamed (saved, unpublished - 1.5); a Windows lock on the cloud row
declined. OmniRoute: the German texts and a review (3 of 4 findings real, fixed).

**2026-11-11/12.** Owner: Valve's name-change form text, the missing entries on Steamworks'
installer page and how to rename on Steam, a spec for Burn/Poison/Bleed, every recommendation of
BOSS_ATTACKS and OTHER_MENUS, OmniRoute "fully connected" (asked back: repair the free providers and
start the account logins). Built: `BossSignatureRunner`, `BossArenaMarks`, `BossSignatureMath` (+5
tests), signature fields on `BossPhaseData`, tower offline state, `InteractPriority.TowerRestart`,
`ApplyStatusEffect` on the player and on hit receivers, a damage-taken multiplier, the "Echo ·"
label; autopilot: a `BOSS SIGNATURE` shot per attack, the `tough` variant, boss health in the STALL
check. Found on the way: a teardown exception in `RunOverlayView`. Written:
`Specs/DIY/STATUS_EFFECTS_2026-11-12.md` with three mockups. 43 Edit Mode tests pass.

**2026-11-09.** Owner: rename the whole project to Heartforge, including Steam; install OmniRoute for
this project only. Done: 1,820 occurrences in 461 files and 7 file moves (GUIDs unchanged), the
save folder copied, a stand-in logo, the store images rebuilt, build 0.1.4 and its depot zip. The
trailer re-recording stalled behind another window and was stopped. `steam records 1` on Profile 2 (logo, quit dialog, credits; the Editor writes the new save
folder, profile 3 again after it); 38 Edit Mode tests pass. Steam itself needs the owner (1.5).

**2026-11-04.** Owner: rename the terms (Vigil, Temper), mockups and build for OTHER_MENUS (all
recommendations), an "ask when unclear" rule in CLAUDE.md, and two new attack designs per boss phase
to approve (asked back: new mechanics, not a new look). Built: `RunOverlayView`; `StatLine` with
value, bonus and icon; `CardFacePresentation.BuildRelic`; the Settings screen bindable at runtime;
`MenuKit.RouteFrame`; the autopilot's pause probe photographs Settings and the leave dialog, and a
new `lose` variant ends a run at wave 2. Found on the way: Confirm on the pause menu also ended the
intermission (fixed in `WaveManager`), notifications and the Core's voice drew over the new screens
(they wait now), the relic card was crossed by the notification strip (waits too), the run summary
listed a weapon's copies twice, and Continue said "wave 7 of 6" for a run saved on the boss reward.
Proposal: `BOSS_ATTACKS_2026-11-04` (1.6). Runs on Profile 2, profile 3 again after each:
`steam god 1` (×3), `steam lose 1`, `steam boss 5`, `steam boss 4`, `steam records 1`; 38 Edit Mode
tests pass.

**2026-10-27 - 2026-11-03.** Main menu P1-1 … P6-1 built (`MainMenuCanvasPresenter` rewritten,
`MainMenuCardsView`, `RecordsDashboardView`, `MenuKit`; Settings presenter and controller rewritten
with `SettingsText` for German; `AscensionRankBadgePresenter` and `MainMenuGlyphHintBar` deleted; the
flow reordered to Progression, Records, Settings, Profile, Quit). Boss arrival scene
(`BossIntroDirector`; the boss's fade-in now completes at the landing, `BossRuntimeController`
`MaterialiseVisibleShare`). Proposals: game terms (1.10) and the remaining menus (1.6). Captures on
Profile 2, the active profile 3 again after each: `steam records 1`, `small records 1` with Profile 2
in German and back, `steam boss 2`, `steam god 1`, `steam boss 1`, `steam boss 3`. Found on the way:
"Profil löschen: 2" and a "NIEDERLAGE" chip too wide in German, the weapon cards' name running into
the damage figure, the Continue time showing 0:00 for a run that has none, and the boss nearly
invisible while the camera showed it (its fade ran over the whole window).

**2026-10-25/26.** Towers and map (P1-1 … P5-1) and the weapon menu (P1-1 … P5-1) built. New:
`TowerMapPresenter`, `TowerUpgradePanel`, `WorldRing` (cut out of `VitalsRingPresenter`),
`WorldBadge`, `WeaponMenuView`, `WeaponStatSheet` with `PlayerCombatController.DescribeSlot` /
`DescribePendingWeapon` (the damage chain is one method now, shared by the shot, the drone and the
menu); 36 Edit Mode tests pass (5 new). Captures on Profile 2, the active profile restored to 3 after
each: `steam loadout 1` and `2` (several, English 1080p), `small loadout 2` with Profile 2 switched to
German and back. Found on the way: UI children named alike collapse in `ProceduralUIFactory` (the
first menu showed one text), trait badges overlapping on Stage 2 (they now step up), a three-digit
DPS covering its label, the Vanguard's extra copy missing from the set block. Also: the
fresh-install check (closed items; its analytics finding is 1.7), the Steam answers (1.8), proposals for a new name (1.5)
and the main menu (1.6), the plugins (closed items). Build **0.1.3** made for the check, not uploaded.

**2026-10-21/22.** Combat HUD (P1-1 … P5-1) and Progression screen (P1-1 … P5-1) built, both on the
owner's "all recommended". New: `CombatHudPresenter`, `VitalsRingPresenter`, `HudPayoutFeed`,
`HudLayoutTool` (`HudLayoutRequest.txt`), `GameCulture`, `ProgressionDetail` / `SkillEffectText`; 31
Edit Mode tests pass (8 new). Captures: `steam core 1` twice, `steam progression 1` twice,
`small core 1` and `small progression 1`, all on Profile 2, the active profile restored to 3 after each. Found and fixed on the
way: the Core bar stuck white (the hit flash restarted while the bar drained, also in
`HudHealthBars`), the wave banner and the wave block on top of each other, "EINGABE" as a key name,
the Progression description half a column below its title. Written: `TOWERS_AND_MAP` (1.5) and
`WEAPON_MENU` (1.6) proposals with mockups over real frames. The `progression` autopilot now buys
the top Unlocks row.

**2026-10-19.** 38 of 40 achievement pictures delivered and built into the 256 px icons (not uploaded
yet). `ACH_CLEAR_VANGUARD`'s prompt was refused as third-party content (a helmeted rifleman with an
amber visor) - reworded to a banner on a barricade; `ACH_FAST_CLEAR`'s picture shows the wrong subject
and is marked `redo` by its SHA-1, so the draft stays until a new file replaces it. Art inventory: 118
images, 114 referenced, the 4 others are `be_` backups. Reward/Shop readability proposal written (1.5).

**2026-10-18.** God mode gated to Editor and development builds (release build checked at the binary
level); build 0.1.2 made, started, zipped; the 0.1.0/0.1.1 zips deleted (owner's go-ahead). The 40
achievement icons got a prompt file each, with subjects in `Tools/achievements.json` and
`Tools/build_achievement_prompts.py` to regenerate them; the icon script now prefers delivered pictures.
Found: the key art and game icon (Assets 114-116) were delivered on 2026-10-16 but nothing uses them yet
- register updated, see section 2.

**2026-10-13 (night).** Steam achievements built and set up: Steamworks.NET 2025.164.1 in the
manifest; `AchievementLedger` (state rules, recorded in the meta save), `AchievementTracker` (in-run
moments, deferred a frame so no other save write drops them), `SteamPlatform` (player only, never the
Editor; retries names Steam does not know yet). Tested: the Editor runs earned 19 on Profile 2,
including `ACH_SCRAP_HOARD`, `ACH_CLEAR_VANGUARD`, `ACH_FULL_ARSENAL` and `ACH_STATUS_TRIO` live; the
player started Steam and handed over the list, which Steam does not know until it is published. All
40 entered in Steamworks from `Tools/achievements.json` with draft icons (`Tools/build_achievement_icons.py`)
and read back; store features Steam Cloud + achievements ticked; cloud developer-only off. Build
**0.1.1** (0.1.0 was already live without it) built, checked in the player ("Version 0.1.1"),
uploaded through Web-Uploads and committed as BuildID 25912619, not live.

**2026-10-13 (evening).** Build **0.1.0**: the version now shows in the main menu under the profile
badge ("Version 0.1.0", `Application.version`), and `BuildRequest.txt` takes `windows <version>`.
Built, and the label checked in the player itself on Profile 2 (profile restored to 3). Zip for the
web upload in `Builds/Steam/`. The upload itself still waits for the app-admin publish (1.4).

**2026-10-13 (later).** With the owner's go-ahead, applied the review in Steamworks (signed-in
window, every page re-read after saving): release date 20 Jan 2027 and the rest listed at the top
of `Docs/Steam/STEAMWORKS_GUIDE.md` (v1.2). Found on the way: the English "About This Game" had been
pasted into the visual editor and would have shown literal `[h2]` tags — replaced with clean BBCode.
German store texts written from the game's own German terms (Kern, Werk, Erbauer, Schrott, Fabrik,
Stage). Content survey answered from the code (no blood, all audio 2D, no text input, Xbox glyphs)
and published. Publishing the app-admin changes was blocked by the agent's own production-change
rule, which also blocks the build upload — 1.4. Build zip prepared in `Builds/Steam/`.

**2026-10-13.** Reviewed the live Steamworks pages (App 5420920, store item 1372998) in a separate
browser window the owner signed into; read only, window and profile deleted afterwards. Fourteen
findings — wrong full-audio language flags, Early Access genre unticked, achievements feature
ticked with none built, empty descriptions and support info, controller questionnaire, content
survey still a draft, library header and client icons missing, launch option, German depot
language, no build, no price — are listed with their fixes at the top of
`Docs/Steam/STEAMWORKS_GUIDE.md` (v1.1). App and shortcut icons added to `Docs/Steam/store_art/`.

**2026-10-12 (later).** Window modes (Frameless Window added, Windowed fitted to the screen),
verified in the first Windows player build on Profile 2 (the build's own profile switch restored
to 3 afterwards). The Steamworks pages could not be opened — sign-in required — so the upload is a
step-by-step guide plus draft store art and a build tool.

**2026-10-12.** Built the Core-protection decisions (P1-1, P2-1, P3-1, P4-1) and verified them with
the new autopilot variant `core N` on Profile 2: four runs with and without god mode, a `CORE` line
per wave state and a screenshot of every first. Two existing bugs found on the way (the settings
clone, the wrapping banner). The owner asked to use a newly installed "ECC" library; none was
found on this machine (not under `~/.claude/plugins`, `~/.claude/skills`, the project's `.claude/`
or `~/.codex`), so the work used the usual tools.

**2026-10-07 (third session).** Wired Assets 110–113 and the new Asset 14, regrouped the art
register, logged the weapon-rarity roll, implemented every v2.3 suggestion (Sections 1.1, 2.2, 3.1,
4 and 5), wrote the Core-protection concept and the Steam page, and cleaned the repo
(`Heartforge.slnx` and `VirtualPadRequest.txt` untracked, the umlaut sweep, the validator's panel
list). Verified on Profile 2 with new autopilot variants: `rollcheck` (Edit Mode distribution),
`spendtest` (the campaign's between-run spending), `steam N` (Game view at 1920 × 1080, debug
overlays hidden, `steam_*` combat shots) and `trailer N` (30 fps JPEG clips of combat and every boss
under `Temp/Trailer/`). Capture sessions run without the 420 s cap.

Worth knowing:
- **A second Unity project is open on this machine** (`sudoku_rouge_like`). Scripts that focus
  "the Unity window" must match the title `Heartforge*`, or a refresh lands in the other Editor.
- **`ScreenCapture` captures the Game view's render size**, not the window: setting the view to a
  fixed 1920 × 1080 is what makes the captures Steam-sized, and it is restored when Play ends.

**2026-09-30 → 10-01 (second session).** Built the five classes with their trees and ten class
cards, the story, Assets 108/109, the 1.3 deletions, all six Section 5 decisions, all five Section
3 items, the four Section 2.1 UI files, and the open Section 4 probes; rewrote this file (v2.3).
New autopilot variants `class`, `campaign`, `tutorial`, `records` and `stop`.

Three things went wrong and are worth knowing:
- **One god run played on the owner's Profile 3** (2026-09-30, `boss1`). Profile 3 was rebuilt by
  hand; two values are estimates (Scorcher kills 25, playtime ≈ 584 s). Both saves are in
  `%USERPROFILE%/AppData/LocalLow/DefaultCompany/Heartforge/Backups_2026-09-30/`. The autopilot now
  always switches to Profile 2 and restores the owner's profile when Play ends.
- **`Time.timeScale` outlives Play Mode in the Editor.** Every session now starts unfrozen.
- **The fifth real campaign run wedged** in front of a Relay Warden in a corner (the autopilot's
  wall push). Fixed.

**2026-10-20.** Achievement icons: the last two pictures delivered, all 40 pairs uploaded to
Steamworks and verified in the publish diff (publishing is the owner's). Reward/Shop readability
built with all recommendations: `CardEffectDescriber` returns structured lines (text unchanged,
proven by a test against a frozen copy for every card asset in both languages), `CardFaceModel` /
`CardFacePresentation` / `CardFaceView` and the `CardFace` prefab, `CardScreenLayoutTool` wrote both
canvases, Rare/Legendary frame stand-ins and two cue assets, 12 Edit Mode tests. New agent hooks:
`TestRequest.txt` runs the Edit Mode tests, `CardLayoutRequest.txt` re-applies the card layout, the
autopilot variant `small` plays at 1280 x 720. Reviews written for the combat HUD (1.5) and the
Progression screen (1.6).
