# CLAUDE.md — Heartforge

Working rules for AI agents on this project. Everything here is load-bearing: each item exists because getting it wrong already cost a debugging session.

## What this is

HEARTFORGE — a singleplayer Windows/Steam action roguelite combining direct combat, deckbuilding, and tower defense (the Factory was removed in 0.4.4). Unity 6.3 LTS (6000.3.10f1), URP 2D, orthographic top-down. Solo developer (German, QWERTZ keyboard) working with AI agents.

**Authoritative documents**, in precedence order:

1. `Docs/00_PROJECT_VISION.md` — the product. Section 19 "Design Boundaries" overrides convenience.
2. `Docs/Specs/*.md` — per-system contracts, one file per system; `Docs/README.md` is the index.
3. `Docs/Specs/Proposals/*.md` — work not built yet. Once built, its rules move into the spec and the proposal is deleted.
4. `Docs/ROADMAP.md` — what each version shipped and the plan.
5. `Docs/OPEN_TOPICS.md` — the open items only, in three sections: Du (Owner), Agents, Wartet auf.
   Finished work and session logs go to `Docs/CLOSED_TOPICS.md` (owner decision 2026-11-30). Do not start
   any other report file.

Names such as `MULTIPLAYER`, `HEAT_LEVELS` or `PLAYTEST_2026-12-22 U4`, here and in code comments, are papers merged
into the specs on 2026-12-26: the table in `Docs/README.md` says where each went and how to read the original from git.

**Asset prompts and their delivery status** live in two registers, and both carry a per-asset
`**Status:**` line that says whether the file exists and whether anything references it:

- `Docs/AI/GRAPHICS_ASSET_PROMPTS.md` — every sprite, with its target path.
- `Docs/AI/AUDIO_ASSET_PROMPTS.md` — every music loop and SFX cue, same format.

Keep both current when art or audio is added, replaced or wired. A prompt with no status line, or a
status that disagrees with the disk, is how assets end up finished and unused — the 2026-09-27 audit
found 16 finished sprites and 4 finished boss loops that nothing referenced.

**Treat these docs as claims, not facts.** They have repeatedly drifted from the code in *both* directions — a 2026-09-17 audit found seven "still open" items that were fully implemented, and the vision still states targets the build has since passed or missed. Verify against code before acting on any status claim, and correct the doc when it is wrong.

## Testing

- **Test through `Assets/Scenes/MainMenu.unity` → New Run.** Opening `SampleScene.unity` directly hides a whole class of bug, because the Editor has already loaded the additive canvas scenes before Play starts. Several defects reproduced *only* via MainMenu.
- **Debug stage-select:** F9 / F10 in the Main Menu cycle which stage a New Run starts on. An on-screen label shows the current setting. Use it to reach Stage 2+ without playing through.
- **Agents can playtest now.** `Assets/Editor/DebugAutopilot.cs` plays a real run end to end. It is
  **off by default**: tick `Heartforge > Autopilot > Enabled`, or write `enable` into
  `AutopilotRequest.txt` in the project root. Writing a stage number into that file starts a run on
  that stage within a second; `disable` turns it back off. Progress goes to `Editor.log` behind
  `[Autopilot]`, including a `->` line for every wave-state transition, a stall report when nothing
  changes for 12s, and per-sample HUD, shop, arena and enemy-position state.
- **The autopilot only ever plays Profile 2.** The owner plays Profile 3. Since 2026-09-30 the
  autopilot switches to Profile 2 before it starts and switches back when Play Mode ends; before
  that, one god run paid into the owner's real save and had to be reconstructed by hand. Do not
  remove that guard, and never test on Profile 1 or 3. Profile 2 is a scratch profile: back up
  `%USERPROFILE%/AppData/LocalLow/Kratossos/Heartforge/Profile_02/` before a variant that wipes
  it (`campaign`).
- **Autopilot variants** (write into `AutopilotRequest.txt`; each starts stage N afterwards and
  combines with the others, e.g. `class custodian god 2`): `loadoutN` fills all six weapon slots
  (3 Rapid, 2 Spread, 1 Beam), `arsenalN` six different ones; `progressionN` grants test currency
  and buys a scripted set of nodes, upgrades and the top Unlocks row (buyable rows sort first)
  through the Progression screen, photographing every tab; on the Map it clicks each class chip of the class row
  (`MAP class=<id> unlocked= switched= shown= nodes= owned= tree=`, shot `progression_map_class_<id>`; a locked class is not
  switched), presses a locked key node of the Custodian's tree (`MAP refused node= reason= bought=False cue=`) and shoots
  its shake pinned 0.07 s in (`MAP refused shot ...`, `map_refused`; the press's own Editor frame outlasts the 0.25 s
  shake), then puts the class back (`MAP class=<id> (restored)`; 0.4.2 B1);
  `ascensionN` fills the tree and buys an Ascension rank; `godN` turns on god mode; `bossN` is god
  mode plus a skip to every stage's boss, logging each phase (`BOSS END ... in Ns`) and each
  signature attack (`BOSS SIGNATURE`, a `stageN_signature_*` shot); `tough` before it (`steam tough
  boss 1`) gives bosses four times their health so every phase's signature comes round (and drops Junk Rain's first
  crate on the target, so its landing hit shows); `mortal`
  before `boss` (`steam tough mortal boss 1`) keeps god mode off - the player is topped up below 85 %
  and the Core below 50 % (`MORTAL` lines), `[Boss] … hit/slowed the player` lines show what landed (`[Boss] base <Shape> hit`
  for a base attack's marked field, `[Boss] <signature> shot hit the player for N` for a signature's bolt, 0.4.2 A6),
  `[Boss] VOLLEY windup= moved= hit= halfWidth=` per Volley (the boss's walk during the windup, 0 since 0.4.2 A6),
  `[Boss] RING attack=Ring|Spiral|TowerSurge windup= moved= radius= needed= hit=` per ring (0.4.3 R1; `needed` = seconds from its middle
  to its rim at P1's current speed; `moved` 0 for Ring and Spiral, Tower Surge's boss walks on while its ring stays),
  and a tower the boss shut down is walked to and restarted (`TOWER RESTART`); `cardsN` applies
  the ten NEW_CARD_MECHANICS cards and logs what they did per wave (with `scrap=` / `weaponDmg=`),
  and puts Hoarder's Edge into slot 0 of the first reward, which the autopilot takes; `recordsN` photographs the
  Records tabs; `padN` plays through a virtual gamepad; `class <id> N` plays that class, unlocked or
  not, and logs a `CLASS` line per wave state; `campaignK` wipes Profile 2 and plays K real runs
  from Stage 1 back to back, one `CAMPAIGN` line per run (XP, Alloy, SP, boss times, weapon
  rarities offered). Without `class`, a run plays the Vanguard. Writing `stop` ends a run that is
  already playing. `tutorialN` starts the guided run from Settings > Controls (`TUTORIAL settings row`, shot `settings_tutorial`) with a shot per beat; `rollcheck` (Edit Mode)
  rolls the weapon rarity 200,000 times per Stage 1 wave and per later stage through the game's own function (`ROLLCHECK stage= wave= legendary=`, 0.4.2 R1.2); `walltest` (Edit Mode, seconds) pushes a
  player-sized body into every wall, landmark and barricade of the 15 layouts, plain and mirrored, under the player's
  floor rule (`WALLTEST ... wall= crossed=yes|no` per wall, a `GAPS` line per layout, a `SUMMARY`); `spendtest` grants SP and
  Alloy and runs the campaign's between-run spending, then stops. `steamN` and `trailerN` are
  capture sessions: the Game view is fixed at 1920 × 1080, debug overlays are hidden, the 420 s run
  cap is lifted, and the view is restored when Play ends; `steam` adds `steam_*` combat shots,
  `trailer` records 30 fps JPEG clips of combat and every boss under `Temp/Trailer/<time>/`.
  `quality` right after `steam` (`steam quality god 1`) freezes one combat frame with 14+ hit sparks and muzzle
  flashes, hides the HUD and shoots it at High, Medium and Low (`quality_preview_*`, assets 158-160; Medium and Low
  hide the share of those bursts their effect density never spawns; `QUALITY waiting` / `QUALITY SHOTS` lines).
  `strongN` goes before `tough`/`mortal`/`boss` (`strong3 mortal boss 2`): the player's and the towers'
  hits on enemies and bosses count N times (default 3), so a mortal test ends in reasonable time;
  **Keep probes short (owner 2026-12-26):** `capN` right after `fastN` (`fast5 cap90 god 1`) ends the run after N real seconds with
  its SUMMARY (without it a god run plays the full 420 s); pick the shortest that shows the point, and check several packages in
  one run. Agents work in parallel, each in its own git worktree, and compile with `python Tools/compile_offline.py <folder>` (7 s, no Editor); tests,
  probes and the build run once after the merge.
  `fastN` goes first of all (`fast steam boss 1`): the game runs N times as fast (default 3, max 5) while the run plays
  (`GameplayTimeScaleGuard.BaseScale`; combat steps on fixedDeltaTime, so it plays the same). A `boss 1` run took 166 s
  instead of 330-390 s (2026-12-15). Use it for every probe run; leave it off for runs that must be won (`mortal`
  without `strong`), because the autopilot reacts N times slower in game time. A fight that stays frozen for 60 s
  logs `STALL ABORT` and ends the run with its SUMMARY instead of waiting out the cap; SUMMARY
  adds `byEnemy[...]` (damage to the player per enemy type), `rework[...]` (ENEMY_REWORK counters, ending in
  `offFloorRescues=`: enemies put back on the floor after 1 s outside it) and `AUDIO played[cue=n ...] throttled=n`
  (every cue and weapon clip played, and the plays the per-cue throttle and the shared one-shot budget skipped; a line
  after it, `AUDIO hitPlays/s= peakPerTenth= musicVirtual=N/Mframes voicesPeak= hitEvents= hitPlays= throttled=`, gives the
  most hit-cue plays in one real second and tenth, the frames the playing music was culled, and the most SFX one-shots
  sounding at once by the shared budget's own count, cap 24; 0.4.2 A5), and `coreHitsAfterBoss= coreHitsAfterClear=
  coreHitsIgnored=` (enemy hits that landed on the Core between fights, each with a `CORE HIT between fights` line, and those the
  0.4.2 guard dropped, each a `[Core] ignored` line; R1.5).
  **0.4.0 lines in every run:** `[Music] stage= state= clip= from= playMs=` (`from`: seconds the loop resumes at, 0.4.4) and `[Music] clip= at=` 1 s later;
  `HITCH boss_death stage= worstFrameMs= over= ... shotFrameMs= steps[...]` (1 s after a boss death; a ScreenCapture frame costs about
  150 ms by itself and counts only in `shotFrameMs`, 0.4.3); `[Vfx] boss_death|phase|enrage|stage_change at (x, y)`
  with a `vfx_<moment>_stageN` / `vfx_stage_change_N` shot; `[Vfx] enemy_death stage= deaths= pool= peakPerFrame=` with a
  `vfx_enemy_death_stageN` shot at each stage's first enemy death (0.4.1 O5); `[Boss] HELPERS phase= spawned=` and `[Boss] REINFORCE t=
  group= spawned= alive= at= fromPlayer=`; `[Event] roll stage= wave= chance= -> <id>|none` (a follower's adds `(host's)`),
  `[Event] start/end ... after Ns`, `crate broken`, and `not started` when the wave ended first; `[Arena] CACHE spawned at /
  claimed by P<n> / buff on P<n>` (Salvage Cache, 0.4.1 C1) with an `[Autopilot] CACHE ... viewport=` line and a
  `cache_spawn_stageN` shot (`CACHE shot arrow=` says whether the edge arrow showed); in co-op the guest nearest the cache walks to it.
  Every refocus of the game window (Editor and player, `Player.log`) logs `[Cursor] reapplied after focus state=menu|reticle|hidden
  visible= lock=` 0.1 s later (0.4.2 G1).
  0.4.2 A4: SUMMARY `BURN ticks= whileHit= reapplied= dmg= perTick=` (burn ticks on enemies, those on a target re-burned in the
  last 0.5 s, burns re-applied while still running, their damage); on the New Run screen, before the Sets view, `NEWRUN
  weapon= magazine= reload= crit= status=` (the start weapon with the Progression upgrades and skills) and the shot `newrun_weapon`.
  0.4.2 B10: once per weapon per wave state `AIM weapon= shots= onLine= maxOffAtAim= aimDist=` (P1's volley: shots on the aim
  line, the widest a shot within 30° passes beside it where the aim ends - the target's distance, 5 m without one; two
  shots fly parallel 0.25 m apart, so 0.13 is right); `AIM FAULT` when no shot is on the line and one passes more than
  0.135 m off; SUMMARY `AIM[weapon=onLine/volleys maxOff ...] aimFaults=`.
  0.4.2 B6: once per reward and per shop, `OFFER reward|shop ids=[...] sources=<Burn,Freeze,Poison,Bleed,Shock|None>
  statusCards=[...]` (the offered card ids, the statuses the hand can apply, and which cards that need a status,
  `CardData._needsStatuses`, it may be offered now); the reward line keeps its per-card detail after `|`.
  0.4.4: `[Gates] stage= wave= burst=1/2 A -> B spawns= alive= playerDistance=` per burst, `[Gates] flankers`, `[Gates] backdraft gate= damage=`;
  once a run, from wave 2, the player is put into an open gate for 5 s (`GATE CAMP`, shot `gate_backdraft`); `GATES order` / `GATES warning` with
  `gate_order_stageN` / `gate_warning_stageN`. `newarms`' Mine Layer line has `thrown= throwDist= offFloor=` (offFloor must be 0); `AIM` skips thrown
  weapons. `resume shop N` / `resume reward N` quit there and continue (`SHOP RESUME` / `CARD RESUME ... (same)`, `next fight: wave= expected=`).
  `recordsN` opens a card full size and filters (`RECORDS card= open= filter= shown=`); `progressionN`'s Upgrades is a list (`PROGRESSION upgrades items=`).
  With `_hasSeenPremise` and `_hasSeenTutorial` false in Profile 2's `meta.json` the first New Run asks for the guided run (`GUIDED question`).
  A profile switch logs `[Settings] reloaded for profile N window=kept|applied`. A run on Profile 2 as the active profile never logs
  `restored the active profile`: wait for `RUNSAVE after end` instead.
  0.4.2 B7: the first time Reactive Plating (`Card_RelayOverclock`) recharges, `SHIELD recharging copies= left= full=` and
  the shot `hud_shield_recharging` (needs a `mortal` run: god mode drops hits before the shield).
  `smallN` is an ordinary run with the Game view fixed at 1280 × 720 (restored on Play end), for
  checking that screens laid out for the 1920 × 1080 reference still fit; it goes first or after
  `steam` (`small god 1`). `wideN` does the same at 2560 × 1080 (21:9). `legacyhit` before `mortal`
  (`legacyhit mortal 1`) plays with the hitboxes from before 2026-11-17 (tiny enemy bolts, the small
  player hitbox) for a before/after count; SUMMARY shows `player=` and `playerHitN=` per stage.
  `endless` goes first (`endless boss 1`): the run starts from the Endless menu row (Profile 2 needs
  a won run), logs a `ROUND` line per round (enemy health and damage factor, extra bursts, bosses
  beaten, XP) with an `endless_roundN` shot and an `ENDLESS WAVE` line per wave (its bursts and the enemy
  damage factor; SUMMARY `endlessHits[...]` = each enemy's mean hit on Core and player per round), and ends
  with a hit on the Core once round 3's first wave is played, so the Endless summary and history get
  written; the 420 s cap is lifted (60 min). A plain `endless mortal 1` took 1705 s (2026-12-05). Between rounds the round
  market (ENDLESS_SCRAP) is photographed (`endless_market_roundN`), bought out and closed (`MARKET`).
  `heatN` after `layoutN` (`heat10 boss 1`) starts the run on Heat N whatever the class's ladder says,
  with a `HEAT` line per stage listing every dial (HEAT_LEVELS).
  `coopN` after `heatN` (`coop3 god 1`, `coop3 mortal boss 1`) plays co-op with N = 2 or 3 players
  (MULTIPLAYER, hidden in the game until finished): the guests sit on virtual gamepads, hold a spot
  beside P1, shoot the enemy nearest to them and walk to a downed teammate to hold Interact; a `COOP`
  line per wave state (each player's health, place, damage taken, weapon, the scaling, revives) and a
  `coop_*` shot per combat state; every guest takes the first card of their own reward column
  (`COOP CARD P2=... P3=...`, COOP_CARDS); once a run P2 picks, undoes with Cancel and picks again, and that one
  reward is then left to run out on its 20 s clock (`COOP UNDO`, `[Coop] COUNTDOWN tick=5..1`, shots
  `coop_reward_undo_before/_after`; 0.4.1 T6/T7); once a run, in an Intermission, P2 and P3 open their own weapon panel
  with their pad (Select), upgrade slot 0 from the shared wallet (A) and close it (`UPGRADE P2 weapon= tier a->b scrap
  before->after`, shots `coop_upgrade_p2/_p3`; a guest's panel that a waiting weapon opened is placed and closed, `COOP
  PENDING`; 0.4.1 T2); once a run, after P1's shop shot, P2 and then P3 move their own shop cursor (d-pad) to a weapon
  and then an other offer and buy each with A, P1 waiting (`SHOP P2 bought=<card> scrap before->after holder=P2` per buy,
  `SHOP P2 bought weapon= other=`; shots `coop_shop_p2/_p3[_other]`, each guest in its own column with 4 own offers (0.4.4), P2 rerolls once (`SHOP P2 price`, `SHOP P2 REROLL`); `SHOP P2 no buy` when
  nothing fits, retried at the next shop; 0.4.1 T1), then P2 presses on a second weapon, which must be refused (`SHOP P2
  second weapon= refused=True reason=`, shot `coop_shop_refused`; one weapon and one other per seat, 0.4.2 C2); once a run, in a Stage 1 combat wave from wave 2, P1 pauses and the guests confirm on their pads (P2 Start, A
  to take it back, Start; P3 A), the game staying paused until P1's Resume (`PAUSE confirm P2 ... paused=`, `PAUSE confirm
  P1 P2 P3 -> resume after Ns`, `[Pause] confirm` lines; shots `coop_pause_open` / `coop_pause_waiting`; 0.4.1 C5, D2: a
  local co-op pause resumes only when every seat with a live pad has confirmed); once a run, in a combat wave after that
  (Stage 1 from wave 3, any wave on a later start stage), P2 and P3 push into opposite arena corners for 10 s game time while
  P1 stands still (`CAMERA ortho= cap= players-in-view=3/3 maxOutside=` lines, `CAMERA spread end worst ...`, shot
  `coop_camera_spread`; 0.4.1 C6, D4). The virtual pads are removed when the run ends.
  `grant Card_A,Card_B` after `coopN`/`onlineN` (`coop3 grant Card_TeamTether,Card_TeamRelayAmmo god 1`) gives every guest
  (online: P1) those cards from the start; a `TEAM` line per wave state counts each team effect (`TeamCardDriver.Count`), and
  a driven Swap Step holder presses Interact every 10 s of a fight. With `Card_TeamLastLight` in local co-op P1 holds it too
  and both guests are put down once a stage (`LAST LIGHT` line, `coop_lastlight_stageN` shot). `mortarfriend` after
  `onlineN`/`grant` (`online mortarfriend god 2`) keeps P1 2 m behind the friend while a Mortar lives, so it aims at the
  friend (`[Net] Mortar shells aimed at ...`). `coopmenuN` (same
  place) starts the run through the real lobby instead: every seat - P1 too - a virtual pad that
  presses A to join and Start to be ready (`coop_lobby_*` shots); before Ready P2 steps its start-weapon row with RT
  once and P3 twice (`LOBBY WEAPON P1= P2= P3=`, `coop_lobby_weapons`), and the run's first wave state logs
  `START WEAPONS` from the real slot 0s.
  **0.3.0 probes.** `grant` works solo too (`towers grant Card_WarChest,Card_Reinvestment god 2`, `grant Card_MarketInsider pad god 1`;
  after `onlineN`/`coopN`, before `class`/`pad`/`arsenal`/`lose`/`god`): P1 holds them (`GRANT P1 <id>: held`) and the
  `CARDS` line runs per wave state; it now also counts `brittleCrits thermalShocks plagueArcs haemorrhageTicks cascades
  contagionSpreads`, `warChest= eliteCaches= refunds= refundScrap= towerSpend=`, `expiryBursts=N[<weapon>=n ...]` and
  `slotMods[weapon:vVolleys/rRings spd p spr ramp<set>+<card> ring<All|N> exp0|exp1|no exp]` (`no exp`: a status weapon
  holding Fused Rounds, which never bursts there, 0.4.2 B5; `grant Card_FusedRounds arsenal god 1` puts a Scorcher and a
  Cryo Lance beside it). Every run logs
  per completed stage, `SCRAP stage=
  earned= flat= spent= left=` (`flat` = refunds and fixed grants, `unfinished` when the run ended inside the stage; the
  autopilot buys little, so `left` is far above a player's; 0.4.1 D1) `unscaled= historyEarned=` (0.4.1 D2: income before the
  stage and co-op factor, so `earned / unscaled` is the factor in force, 1 in Endless; what the run history stores)
  `cardGain=` (0.4.1 D2b: the summed Scrap-gain bonus of every hand at the stage's end; the Core's and crane's Scrap and
  Bounty Split are in `earned`, on the curve without it); SUMMARY adds
  `scrapCards[id=amt ...] walletGain=` (the three Scrap cards, before wallet factors; also in `CARDS`) and `rewards[source=XP/Alloy/SP ...]
  rewardXp= runXp=` (equal when right); a `lose` run's summary
  `run_summary_damage` (opened with RB from the tab row; `DAMAGE P1[slot:weapon=dmg(hit/crit/burn/poison/bleed/shock) ...] P2[...] shared[...]`, the type split each row's thin bar shows, 0.4.2 D3),
  `run_summary_rewards`, and the Editor logs `[RunEnd] next goal: ...`; every run ends with `RUNSAVE after end active=` (False after a lost or won run; `lose` hits P1 once after the loss to test it, R1.6). The shop probe steps the
  selection (`SHOP NAV pad= offers= path=`, `stageN_shop_slot3`); every shop logs `SHOP price stage= wave= earnedLastWave=
  meanIncome3= seats= heat= wallet= offers= weapons= other= price[id=base>final ...]` (0.4.3: price = base/36 x 1.5 x mean Scrap
  income of the last three waves / seats, x (1 + 0.05 x Heat); `meanIncome3=-1` = no income on record, the 0.4.2 wave formula), the
  run's first shop is rerolled twice (`SHOP REROLL n price= scrap before->after offers=`, ` REFUSED` when short; shot `shop_reroll`) and every shop's close `SHOP P1 bought weapons= other= extra=` (0.4.2 C2). `resume` just before `lose`
  (`resume god 1`) leaves the run in Stage 1 wave 2 for the main menu, continues it and logs `NEWS` / `REWARDS before quit`
  and `after resume: ... kept|LOST`; after `coopmenu3` (`coopmenu3 resume boss 1`) it leaves at P2's relic turn instead,
  continues through the Continue lobby and logs `RELIC RESUME ... (same offer|DIFFERENT offer)`. `endrun` in the same place (`endrun god 1`) calls `WaveManager.EndRunVoluntarily()` (what the pause menu's "End run" confirms) at wave 2
  (`ENDRUN` line; history `endedBy = "abandoned"`, no death malus); a lost run on Heat N logs `[Heat] death penalty -N XP`.
  Every run logs one `CORE STACK` line per stage: every renderer within 2.5 units of the Core (found the square behind the
  Core, 2026-12-13), and one `START TOWERS class= built=[...] hand=[...]` line at its first fight (the class's kit tower
  and the Engineer Start Package, which since 0.4.2 builds and deals only in Engineer runs); the `STUCK` line also carries `nudges= respawns= wallRespawns= maxStuck=`. `steam` runs shoot the first Saboteur, Splitter and Mortar shell of a stage well inside
  the view (`ART <kind>` line with rotation and drawn width, `p12_s<N>_<kind>`), and once a stage (boss fights too) a frame
  with an enemy shot and two or more own see-through shots in view (`BULLETS` line with each enemy shot's screen
  point, `bullets_stageN`; D10).
  `hints` goes first (`hints records 1`, `hints lose 1`): the first-open screen cards and the logo
  intro, which every other autopilot run keeps off, stay on and are photographed, and the once-per-profile
  shield hint replays (`hints cards 1`: `SHIELD HINT` line, `cards_shield_hint` shot); with `lose` the
  run-end "New this run" row gets nine in-memory sample entries. `layoutN` after `steam` and `hints`
  (`steam layout2 boss 1`) plays layout N (1-3) of every stage instead of rolling one, and at the first
  intermission raises a barricade and tries a second (`LAYOUT` / `BARRICADE` lines, a
  `stageN_barricade` shot). `layoutNm` (`steam layout2m boss 1`) plays it mirrored, plain `layoutN` forces it
  unmirrored; `LAYOUT` carries `mirrored=`. Every run logs a `STUCK` line per wave state (where enemies' stuck bursts began) and a
  `stageN_waveM_stuck` shot of a knot, with the last stuck enemy's lane, target and steer. `towers` after `layoutN` (`layout1 towers god 1`): once a run the tower
  just built is raised to MAX with granted Scrap (net zero), with `TOWER MAX` lines and the shots
  `stageN_upgrade_unaffordable` (the red chip) and `stageN_tower_max`; `loadoutN` makes its first
  Rapid copy Legendary. `event` after `towers` (`fast steam layout2 event god 1`) forces each stage's arena event into
  wave 3, 1 s in, holds the wave until it ends, shoots crates first and walks into the nearest event disc when idle
  (holds fire during Core Flux); shots `event_banner_<id>_stageN` and `event_<id>_stageN`, and after the SUMMARY one
  `EVENT <end line>` per event and `EVENT total= crateDrops=`. `newarms` in `arsenal`'s place (`fast steam newarms god 1`)
  fills the six slots with Arc Caster, Shredder, Glaive, Mine Layer, Rapid and Spread; after the SUMMARY a `WEAPON <id>
  hits= arcs= bleeds= dmg=` line each (Arc Caster `critArcs=`, Glaive `returns= caught= outHits= backHits=`, Mine Layer
  `mineBursts= touch= expired= capped= laid= armed= peakAlive= youngestTouch=`); capture sessions log `GLAIVE AIR` /
  `MINES ARMED` with the shots `weapon_glaive_air` / `weapon_mines_armed`. Their offers need the four
  `unlock_weapon_*` ids in Profile 2's `meta.json` (added by hand; a `campaign` wipe removes them). The fifteen layouts themselves are data written by
  `Tools/build_arena_layouts.py` (run it after changing one; it checks every layout and redraws
  `Docs/Specs/img/map2_as_built_stageN.jpg`).
  `coreN` probes the Core-protection layer: a `CORE` line per wave state (hits, hit sounds, edge
  pulses, threat lines, danger state, hurt lines, guard charge and pulses, intercepts,
  untouched-wave bonus and streak) and `core_*` screenshots of each first; it raises the Guard in
  waves 2-4, pretends the Core is off-screen in waves 3-4, and lowers the Core to 48 % / 27 % in
  waves 4-5 (a restore, not a hit). With `god` the Stage 1 boss sets it to 74 % for the carry banner. Screenshots of gates, reward, shop, build browser, loadout panel, pause, boss
  telegraphs, premise and ending go to `Temp/AutopilotShots/` at the moment each state is reached;
  a won run (not `campaign`) then confirms the ending, waits out the credits and saves `run_summary_won`,
  then presses RB and saves `run_summary_won_damage` with a `DAMAGE` line (0.4.2 B8); the credits log
  `[Story] CREDITS slides own=N shipped=M` (the run's own in-memory pictures, two combat waves per stage and each boss;
  the shipped `credits_0N.jpg` only when the run has none)
  (the first win's ending needs `"_hasSeenEnding": false` in Profile 2's `meta.json`, set by hand). `ScreenCapture` keeps only the last capture of a frame, so two shots in one frame lose the first.
- **Windows player build without a dialog:** write `windows` into `BuildRequest.txt` (or
  *Heartforge > Build > Windows Player*); it syncs the art mirror, builds `Builds/Windows/` and logs
  `[Build] Succeeded/Failed`. `windows 0.1.1` sets the version first (shown in the main menu; raise
  it for every Steam upload). The build also rewrites `UnityConnectSettings.asset` (`m_Enabled`
  to 1, or since 2026-12-08 `InsightsSettings.m_EngineDiagnosticsEnabled` to 0) — revert that file
  afterwards, it is not a change anyone made. The request is read on an Editor
  tick but the build itself is a `delayCall`, which a background Editor may not run for minutes:
  if only `[Build] version set` appears, focus the Heartforge window (the Ctrl+R refresh does it).
- **Steam (since 2026-10-13):** Steamworks.NET is in the manifest; `SteamPlatform` is the only class
  that touches it and starts **only in player builds** - the Editor and every autopilot run never talk
  to Steam, so they cannot unlock achievements on the owner's account. Achievements are still
  *recorded* in the profile's meta save (`[Achievements] earned ...` in the log) and reach Steam on
  the next start through Steam. Hence: **never play the Steam build on Profile 2** - its god-mode
  achievements would unlock for real. A player test outside the Steam client needs
  `steam_appid.txt` (5420920) next to the exe; remove it afterwards, it must not be uploaded.
  SteamAPI reads that file from the **working directory**: start the exe with `Builds/Windows` as
  its working directory, or it picks up the project root's `steam_appid.txt`, which Steamworks.NET
  writes as 480 (Valve's Spacewar) - harmless, our names do not exist there, but it is not a test. Anything behind `#if UNITY_STANDALONE_WIN && !UNITY_EDITOR` (the
  frameless window) only compiles and runs there. The player reads the **active profile** from
  `LocalLow/Kratossos/Heartforge/profile.json` like the Editor does - set it to 2 before
  launching a test build and restore it afterwards; its log is `Player.log` in the same folder.
- **Online co-op (COOP_ONLINE, "Online (test)" since 0.2.2):** `NetRequest.txt` takes `prefab` (Edit Mode:
  writes `Resources/Net/NetAvatar.prefab` and `NetEnemy.prefab`), and in Play Mode `host`, `join <address>`,
  `stop`, `status` - Unity Transport on port 7777; a player build takes `-nethost` / `-netjoin <address>`,
  `-netpause` (the client pauses once from wave 2; 0.4.4: an online pause freezes the run for all until everyone confirms, `[Net] pause`), `-netversion <v>`
  (pretends another version: `[Net] version: refused client`; Editor and client build need the same version), `-netautoready` (confirms pauses after 2 s; a client readies itself, and takes its card, skips the shop, declines a pending weapon and
  moves past "boss defeated" by itself), `-netautofire` (it fires at the nearest host enemy, and jumps onto a
  Salvage Cache 1.5 s after it appears: `[Net] CACHE shown at`, `[Net] CACHE claimed by P<n> mine=`, 0.4.3) and `-netshots`
  (a follower screenshot every 5 s into the save folder), `-netgrant Card_TeamCheer,Card_TeamTether` (that copy's
  player holds those cards from the run's start, to prove a team effect online; the 0.3.0 cards too, e.g.
  `-netgrant Card_ReclaimerRig,Card_ThermalShock`, host line `[Net] Scrap card <id>: N Scrap to client C`), `-netgod` (that client's own player takes no
  damage while it follows a host - release builds too, so a test client stays up as a target; the process earns no
  achievements, its follower line says `netgod`), and `-saveroot <folder>` (its saves and player
  id there - give every test client its own folder holding a copy of `Profile_02` and a `profile.json`
  set to 2, plus `-logFile <folder>/Player.log`; then no client shares the Editor's Profile 2). Autopilot
  `online3` waits for two clients, `online endless` sets the lobby to Endless. A client's log line carries
  `mismatches=` (`[Net] MISMATCH` lines: a field of the host's run that differs on the client), `mirrored=` and
  `freezesDrawn=` (Freeze bursts drawn on the host's enemies); a slowed client logs `[Net] the host slowed this player`
  (`(netgod: ignored)` under `-netgod`). Lines behind `[Net]`. Autopilot `online god 1` hosts from the lobby and waits up to 120 s for
  a client (`ONLINE` lines); the number is the start stage, which the clients take over (since 0.2.10); start the player then, with Profile 2 active (the run makes it so).
  The Steam path (a Steam lobby, Steam Networking Sockets) lives in `SteamPlatform.Networking.cs` and runs
  only in a build started through Steam. **Packages:** `add <name>` in `PackageRequest.txt` installs one
  through the Package Manager (`[Packages]` lines).
- **Validate Art Pipeline without a dialog:** write `validate` (or `sync`) into
  `ArtPipelineRequest.txt` in the project root; the report goes to `Editor.log` behind
  `[ArtPipeline]`. It checks the StreamingAssets mirror, every `StageThemeData` path, every
  `SpriteSheetData` cell against its image, and flags frames with an opaque centre.
- **Edit Mode tests without the Test Runner window:** write `run` (or `run <part of a class name>`)
  into `TestRequest.txt`; every test in `Assets/Editor/Tests` reports `[Tests] PASS/FAIL` and a
  `[Tests] N passed, M failed, K skipped` line. It calls the NUnit methods itself, because the test
  framework's assemblies are not referenced by the single compilation unit; parameterised and
  `[UnityTest]` tests get a `SKIP` line and need the Test Runner window.
- **Reward/Shop card layout:** `Assets/Prefabs/UI/CardFace.prefab` is every card face on both screens
  (edit it once). `apply` in `CardLayoutRequest.txt` (or *Heartforge > UI > Apply Card Screen Layout*)
  re-writes the slot and plate positions into `RewardCanvas`/`ShopCanvas` - replacing hand edits
  there; `rebuild` also rebuilds the prefab from `CardFaceBuilder`.
- **Combat HUD layout:** `apply` in `HudLayoutRequest.txt` (or *Heartforge > UI > Apply Combat HUD
  Layout*) writes the four groups (`Vitals`, `WaveBlock`, `Economy`, `IntermissionBar`) into
  `HUDCanvas.unity` and the notification strip's place into `OverlayCanvas.unity`, replacing hand
  edits there. The old status-box labels stay in the scene, hidden: `WaveStatePresenter` still writes
  them and the autopilot's HUD probe reads them.
- **Quit screen preview:** `show` in `QuitScreenRequest.txt` (Play Mode) plays `QuitScreen` without closing the game
  and saves `Temp/AutopilotShots/quit_screen_sweep.png` / `_saved.png`. The real screen runs on Quit, the window X and
  Alt+F4 through `Application.wantsToQuit`. The autopilot's `progression` variant walks the tabs Unlocks · Upgrades ·
  Map · Ascension · Quests (since 0.2.11 the four skill branches are one Map; `N<branch>,<key>,<sub>` picks a node).
- **Three rules the autopilot had to learn the hard way.** It must call `DebugSetUsingGamepad(true)`,
  because `PlayerAimResolver` reads `Aim` as a *screen position* in mouse mode, so a world direction
  aims every shot at a screen corner and looks exactly like "projectiles do no damage". It must bind
  to the `HeartforgeInputReader` in the *player's* scene, since MainMenu and SampleScene each carry
  one. And periodic sampling is not enough to prove a UI state never happened: Reward and
  Intermission are routinely shorter than the sample interval, so transitions must be logged.
  A held virtual-pad trigger needs a fresh press after a map re-enable or a pad reset (Editor focus loss): PrimaryFire
  has `initialStateCheck` for the first, `VirtualGamepadDriver` releases for a frame after the second; pad runs must never
  write the reader's fire directly (2026-12-06, `FIRE` line).
- **Watch for single-frame event consumption.** `ConfirmPressed` has multiple subscribers, and a
  handler that *opens* something synchronously can have that same press consumed by the thing it just
  opened. This has now caused three separate bugs (intermission gate, shop never showing, build
  intermission skipped). Anything opened from inside an input-event handler needs a
  `Time.frameCount` guard.
- **`Assets/Editor` compiles into `Assembly-CSharp-Editor.dll`**, not `Assembly-CSharp.dll`. When
  verifying a build by DLL timestamp, check the one that actually contains your file.
- **A second Unity project may be open on this machine** (`sudoku_rouge_like`). Anything that
  focuses "the Unity window" to refresh or click must match this project's window title (it starts with the project folder's name), or the
  keystroke lands in the other Editor. Both Editors write the **same** `Editor.log`, interleaved, and
  the other one truncates it when it starts - grep for Heartforge's own tags.
- **No `.cs` edit while an autopilot run plays.** The Editor recompiles in Play Mode as soon as it regains focus
  (which the focus keeper does every 20 s); the domain reload mid-run throws NullReferenceExceptions
  (`BarricadeSockets`, `WeaponHudPresenter`) and voids the run (2026-11-30, twice). Edit after `restored the active profile`.
- **A background Editor does not enter Play Mode.** An autopilot request is picked up, then the run
  sits at "god mode on" until the Heartforge window has focus once; focus it before starting a run.
- **The asset watcher ignores same-size rewrites.** A refresh that logs
  `RefreshV2(NoUpdateAssetOptions)` picked up nothing. Changing the file's *length* (not just its
  mtime) reliably wakes it; `SetForegroundWindow` alone is not enough, and Windows' foreground lock
  needs `AttachThreadInput` to beat while the user is active.
- **Synthetic *OS* input does not reach Unity's Input System, but a virtual device does.**
  `SendInput`/`keybd_event` drive Editor UI (Play button, menus, Hierarchy) and never reach
  `Keyboard.current`. A **virtual gamepad** does: `Heartforge > Virtual Gamepad > Add` creates a real
  device via `InputSystem.AddDevice<Gamepad>()`, and `QueueStateEvent` feeds it state that runs the
  whole binding path - actions, control schemes, device detection. Verified 2026-09-25 by
  `Heartforge > Virtual Gamepad > Self Test` (Confirm, Cancel, Previous, Next all fired,
  `IsUsingGamepad` flipped) and by the autopilot variant `padN`, which plays a whole run with
  movement, aim and fire coming from the virtual stick instead of the reader's debug surface.
  Write `test` into `VirtualPadRequest.txt` to run the self test while already in Play Mode.
  Keyboard input still has no synthetic path; anything needing a *key* press needs the user.
- Agents cannot hear audio. Do not guess at audio bugs; ask which sounds.

## Engine gotchas that have already caused bugs

- **`SceneManager.LoadScene(..., Additive)` is not synchronous.** Unity defers it to end of frame, so the new scene's objects do not exist when the call returns — and not during the requesting frame's `Start()` either. Canvas presenters must bind from `AdditiveCanvasSceneLoader.CanvasSceneReady`, never from `Start()` alone.
- **`Destroy()` is deferred; the object stays findable by name for the rest of the frame.** Rebuilding anything resolved via `GameObject.Find` must rename/deactivate the old object first, or the new content gets parented under the doomed one. Edit Mode uses `DestroyImmediate` and will not reproduce this.
- **Runtime art is read as raw bytes from `Assets/StreamingAssets/Art/` first**, falling back to `Assets/Art/` *only inside the Editor*. An unmirrored or stale file therefore looks perfect in the Editor and ships broken. After adding or replacing any art, run **`Heartforge > Validate Art Pipeline`**.
- **`StageThemeData` stores texture paths as plain strings.** A renamed file is a silent null, not a broken reference the Editor flags. The same validator checks these.
- **Canvas layout is scene-file-driven.** `RewardCanvas`/`ShopCanvas`/`HUDCanvas`/`OverlayCanvas` (boss HUD, notifications, relic reveal - since 2026-09-30) own their own positions; presenters must only *find* elements and repair missing sprites, never reassert anchors, positions or sizes. Several HUD Images intentionally carry no sprite in the scene and receive one at runtime — a partial re-init that skips `CreateRuntimeSprites()` leaves them rendering plain white.
- **`Time.timeScale` survives the end of Play Mode in the Editor.** Stopping Play while a pause,
  reward or tutorial beat holds the freeze used to start the next session - main menu included - at
  0. `GameplayTimeScaleGuard` now resets it at every session start; anything new that freezes time
  must go through that guard.
- **Never `GetComponent<T>() ?? AddComponent<T>()` on a Unity object.** In the Editor a missing
  component is a fake-null that `??` treats as present, so nothing is added; it broke a stage change
  on 2026-09-30. Use `gameObject.GetOrAdd<T>()` (`ComponentUtility`), which compares with `!= null`.
- **Avoid `[`/`]` and other layout-dependent keys.** `Keyboard.leftBracketKey` addresses a US *physical* position, which on the QWERTZ keyboard in use is `ü`. Function keys are safe everywhere.

## Code conventions

- Gameplay data lives in ScriptableObjects; systems talk through events and stay loosely coupled.
- **Single compilation unit** — the project has no `.asmdef`. Everything under `Assets/Scripts` is `Assembly-CSharp`. Introducing assembly definitions is a deliberate restructuring, not a side effect.
- Controller-first is binding for gameplay, menus and build flows.
- Localization: add a `_xDe` sibling field and resolve via `LocalizationService.Resolve(en, de)`. Put real German in the **C# field default**, not only in the asset — fields added after an asset was last saved deserialize empty and silently fall back to English.
- Comments explain *why*, especially non-obvious constraints. Do not narrate what the code already says.
- Prefer fixing the root cause over adding a workaround, and say plainly when something is unverified.

## Workflow

- **Ask when the owner's message is unclear** (owner, 2026-11-03). When a request can be read more
  than one way, or leaves open something that changes what gets built, ask first - one short
  question with concrete options (`AskUserQuestion`) - and build what you are sure of in the
  meantime. A guess built in full costs more than the question.
- **Every build gets a Steam patch-notes file** (owner, 2026-11-23): `Docs/Steam/patch_notes/<version>.txt`,
  Steam BBCode, English and German, written with `personal-voice` then `anti-ai`.
- Commit messages: what changed and **why**, in prose. Reference the playtest report or spec that motivated it.
- Open items stay in `Docs/OPEN_TOPICS.md` (Du / Agents / Wartet auf); finished work and session logs go to
  `Docs/CLOSED_TOPICS.md` (owner decision 2026-11-30). Keep both current.
- Do not delete the user's files (including `be_*` art backups) without asking.
- Never claim something is verified if it was only reasoned about. Distinguish "compiles" from "runs" from "plays correctly".

## ECC (Everything Claude Code)

ECC ([affaan-m/ECC](https://github.com/affaan-m/ECC), v2.2.3) is installed user-wide in `~/.claude` (agents, skills, commands, rules; no hooks), source checkout in `~/.claude/ecc-source`. Use it in this project where it fits:

- Agents: `planner` / `architect` before larger features or a new slice, `csharp-reviewer` and `code-reviewer` on a change before committing, `security-reviewer` for save, Steam and platform code, `build-error-resolver` for compile errors.
- Skills: `verification-loop` before calling work done, `dotnet-patterns`, `intent-driven-development` for vague requests, `council` for real trade-offs.
- Precedence: this file and `Docs/` win over ECC's generic rules. Unity components and run state are mutable by design (ignore "never mutate"); verification is the Unity Test Runner plus the DebugAutopilot (not xUnit; no fixed coverage target); the single-assembly rule and the Profile 2 rule stay binding.
- Hooks stay off. Enable them only on request (`configure-ecc`): GateGuard denies the first edit of every file and config-protection blocks linter/formatter changes.

## Plugins and skills (since 2026-10-25)

- **ponytail** (plugin; its own hooks switch it on per session) shapes every code change: the
  smallest complete change, and a known limit gets a `shortcut: <limit>, <when to upgrade>` comment.
  Before a commit, `/ponytail-review` runs beside `csharp-reviewer`.
- **graphify**: a code graph of `Assets/Scripts`, `Assets/Editor` and `Tools` lives in
  `graphify-out/` (git-ignored). Answer "where is / what calls / what breaks if" with
  `graphify query`, `explain` or `affected` before grepping; after adding or moving classes, refresh
  it with `graphify update .`. The CLI is `~/.local/bin/graphify.exe` - a VS Code window opened
  before 2026-10-25 lacks it on PATH, so call it by that path.
- **agent-skills** (plugin `agent-skills:*`, 24 skills; owner 2026-11-25: use them for every
  development prompt). After the grill round, pick by phase and say which one runs:
  | Phase | Skill |
  | --- | --- |
  | new feature or change without a spec | `spec-driven-development` (the spec is a proposal, `Docs/Specs/Proposals/<NAME>_<date>.md`) |
  | decided proposal → build order | `planning-and-task-breakdown` |
  | writing code | `incremental-implementation` (one slice, compile, test, next); `doubt-driven-development` for boss, net and save code |
  | tests | `test-driven-development` (Edit Mode tests via `TestRequest.txt`, play checks via the autopilot) |
  | a bug whose cause is not obvious | `debugging-and-error-recovery` |
  | before calling it done | `code-review-and-quality`, then `code-simplification` on what grew |
  | Steam build and upload | `shipping-and-launch` |
  | docs, decisions | `documentation-and-adrs` (decisions go into `OPEN_TOPICS` / the proposal, not a new ADR folder) |
  This file, `Docs/` and the Profile 2 / no-commit rules win over the skills' generic steps (no
  browser tests, no CI here; commits only when the owner asks).
- **OmniRoute** (since 2026-11-09) is installed for this project only: programme and data live in
  `.omniroute/` (git-ignored). `Tools/omniroute.ps1` starts the gateway and dashboard on port 20128;
  `Tools/omniroute.ps1 run claude --model <id>` opens Claude Code through it, in that window only. A
  normal Claude Code session never touches it. Provider keys are entered by the owner in its
  dashboard, and a gateway session means a different model does the work.
- **Text that leaves the project under the owner's name** (Steam store page and announcements,
  Discord, emails): `personal-voice` first, then `anti-ai`.
