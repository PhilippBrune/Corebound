# Slice 18 — Release 0.4.0 build plan

Status: **built 2026-12-15/16 (all twelve packages, §6); build 0.4.0 and its depot zip made 2026-12-16 (H), not
committed, not uploaded.** Planned 2026-12-09, refined for the build 2026-12-14.

Implements the owner decisions of 2026-12-09 in `Docs/Specs/DIY/`: `ARENA_LAYOUT_MIRROR_2026-12-09.md`,
`TRANSITION_VFX_2026-12-09.md`, `NEW_WEAPONS_2026-12-09.md`, `BOSS_HELPERS_2026-12-09.md`,
`ARENA_EVENTS_2026-12-09.md`, `STAGE_AUDIO_2026-12-09.md` (decisions at the top of each; each has a
"Build facts" section with file:line references, checked 2026-12-14). Roadmap cards (all 0.6):
Arena-Geometrie, VFX Übergänge, Weitere Waffen, Mehr Helfer-Spawns, Stage-Ereignisse, Musik/SFX.

Plan written by reading the code (Grep/Read, nothing compiled). Rules for every package (CLAUDE.md):

- Profile 2 only, test from `MainMenu.unity`; focus the Heartforge window before a run; **no `.cs` edit
  while an autopilot run plays** (wait for `restored the active profile`).
- Edit Mode tests: `run <part of class name>` in `TestRequest.txt`, read `[Tests]` lines.
- New strings with `_xDe` and real German in the C# default; enums append-only; new assets as YAML with
  fresh 32-hex GUIDs and a `.meta`; `graphify update .` after adding classes; no commit unless the owner asks.
- **The working tree already holds many uncommitted changes from other sessions** (see `git status`):
  build on top of them, never revert or "clean up" a file you did not change.
- Every package ends with: compile clean (`Assembly-CSharp.dll` / `-Editor.dll` timestamps), its tests
  green, its autopilot line run and its proof lines found in `Editor.log`, then a CLOSED_TOPICS line.

---

## 0. Corrections (checked in code)

| Claim | Code |
| --- | --- |
| "Labyrinth-Erzeugung ist noch auf Stage 1 zugeschnitten" (Stages.md) | Out of date since 2026-11-22: 15 hand-built layouts. Card closes with package A. |
| "Atlanten ungenutzt" (Backlog §4) | All 13 VFX sprites are referenced. Missing: effects for four moments. |
| "Heute ist nur Stage 3 um Adds gebaut" | Stage 1 P2 calls one **Anchor Bruiser** (not 4 Chasers); Stage 3 P1 and Stage 4 P2 call adds through signatures; Stage 2 and 5 none. |
| Mirroring needs reversed polygons (winding) | Winding is not used: `Contains` is even-odd, `SignedArea` (`ArenaLayout*.cs:131`) only checks. Landmark art flips by negative x scale, not `flipX` (its collider is traced from the sprite). |
| Effects Intensity scales all VFX | Only the instance handlers; static helpers pass `1f` (`CombatVfxSpawner.cs:68-77`). |
| Boss events reach online clients | Defeat and enrage do; **phase change does not** (a follower has no `BossRuntimeController`, `WaveManager.cs:878-883`). `BossEventArgs` has no position. |
| Weapon rarities Uncommon / Rare | There is no Uncommon (`CardRarity` Common/Rare/Epic/Legendary): Rare / Epic. |
| C1 is "data only" | Plus one code line (crit arcs to 3) and an icon sheet asset. |
| Objective buff for Containment Breach | It is a *player* weapon buff; towers go through `ResolveTowerAuraRateMultiplier`. |
| Whiteout slows 25 % | The existing Freeze is ×0.6 for 3 s and triggers frozen-crit cards. |
| Tower sounds on build/upgrade/sell events | Towers have **no events and no sell action**. |
| Boss helper counts scale with co-op | Not today; only waves multiply counts (`WaveManager.cs:732`). |
| Five music files misnamed | **Seven** are `*.mp3.mp3`; loops are ~3 min, not 40-45 s. |

## 1. Packages in build order

One agent per package, one after another. Order unchanged: **F1, F2, A, B, D, C1, C2, C3, E1, E2, G, H**.

### F1 — Audio plumbing and stage music

- **Goal:** a per-cue throttle; tower, enemy and music hooks; the eight delivered loops playing per stage.
- **Spec:** STAGE_AUDIO §2, §3.1-3.3.
- **Steps:**
  1. Rename the seven `Assets/Audio/Music/*.mp3.mp3` files and their `.meta` (GUIDs stay; table in
     STAGE_AUDIO §2.1) - with the Editor closed or through a refresh, not half-renamed.
  2. `AudioThrottle.Allow` + `AudioCueData._minIntervalSeconds/_maxPerSecond`; `AudioManager.PlayCue` uses it.
  3. `MusicClipRules.Pick`; `MusicStateController._calmStageClips/_combatStageClips/_stageIndex`; the
     early return at 192 compares the resolved clip; a `[Music] stage= state= clip=` log line.
  4. Hooks: `TowerData._fireCue` played in `FireAt` (224-262); static `TowerService.TowerBuilt` (from
     `SpawnTowerAtSlot` 1258 when `persist`) and `TowerRuntimeController.Upgraded` (from `TryUpgrade`
     314-329); `EnemyData._deathCue/_attackCue` after `_splitCount` (27); `AudioManager.OnCombatantDied`
     (88-91) plays the victim's cue; `EnemyEvents.RaiseAttackStarted` at the six points (STAGE_AUDIO §2.3).
  5. Wire the eight clips in `SampleScene.unity` (`MusicStateController`, ~806-823).
  6. AUDIO_ASSET_PROMPTS Audio 51-58 status: delivered, wired.
- **Tests:** `AudioThrottleTests` (`CueInsideItsWindowIsSkipped`, `MaxPerSecondHolds`,
  `ZeroLimitsPlayEveryTime`, `SeparateCuesDoNotThrottleEachOther`); `MusicClipRulesTests`
  (`StageClipWinsOverShared`, `EmptyStageSlotFallsBackToShared`, `BossKeepsItsStageClip`,
  `NewStageSameStateStillSwitches`, `EveryStageLoopIsNamedRight`).
- **Autopilot:** `god 1` (all five stages). Proof: ten `[Music] stage=N state=Calm|Combat clip=music_*_stageN_loop`
  lines (stage 1 the shared loops); SUMMARY `AUDIO played[...] throttled=`.
- **Done:** tests green; every stage 2-5 shows its own calm and combat clip in the log.
- **Do not touch:** boss clips, `WeaponAudioCuePlayer`, Stage 1 loops.

### F2 — 33 synthesized cues

- **Goal:** the sounds of STAGE_AUDIO §3.4 on disk and wired for towers and enemies.
- **Steps:**
  1. `Tools/synth_sfx.py`: append the four weapons to the end of `WEAPONS` (265-275), then the 25 other
     cues after the weapon block in `SOUNDS` (328-340), so the seeds of the existing 22 stay. Re-run;
     compare the 22 old WAVs byte for byte (`git diff --stat` shows none of them).
  2. Hand-written `.meta` per new WAV (copy `sfx_core_hit.wav.meta`, fresh GUID).
  3. `AudioCue_Tower*`, `AudioCue_Enemy*` assets (template `AudioCue_CombatDeath.asset`), set on the four
     `Tower_*.asset`, the seven enemy data assets and the two shared tower cues on `AudioManager` in
     `SampleScene.unity`. Throttle defaults per STAGE_AUDIO §3.2.
  4. AUDIO_ASSET_PROMPTS: one block "Audio 59-91" with a status per cue (synthesized, wired / waiting
     for B, C, D, E).
- **Tests:** the script's own asserts (exit code 0); `AudioThrottleTests` still green.
- **Autopilot:** `towers god 1`, then `strong3 mortal boss 1`. Proof: SUMMARY `AUDIO played[...]` lists
  every tower and enemy cue at least once.
- **Done:** 33 new WAVs + metas, 22 old ones unchanged, tower/enemy cues counted.
- **Do not touch:** the 18 existing weapon WAVs' recipes.

### A — Mirrored layouts

- **Goal:** each stage plays its rolled layout plain or mirrored left-right, 50 %.
- **Spec:** ARENA_LAYOUT_MIRROR §2-§6 (every coordinate field, the roll order, the save field, online).
- **Steps:** `ArenaLayoutVariant.Mirrored()` (negate x of every coordinate field); `ArenaLayoutRuntime.RollShared`
  extracted, mirror bit rolled after index and gate seed; `RunSaveData._arenaLayoutMirrored` (no version
  bump); landmark art negative x scale; `NetCheck.cs:103` and `NetSession.cs:592` carry the bit; autopilot
  `DebugMirrorSessionKey` and `layoutNm`; `Docs/Specs/Stages.md` correction. Tutorial never mirrored.
- **Tests:** `ArenaLayoutMirrorTests` (`MirroredNegatesEveryCoordinate`, `MirroredKeepsGraphGatesAndSockets`,
  `MirroredKeepsAreaAndWinding`, `MirroringTwiceGivesTheLayoutBack`, `EveryMirroredLayoutHolds`,
  `SharedRollKeepsIndexAndGateSeed`); `ArenaLayoutTests` still green.
- **Autopilot:** `steam layout2m boss 1` (and `layout1m`, `layout3m` once each). Proof: `[Arena]` and
  `LAYOUT ... mirrored=true` lines on all five stages, `stageN_barricade` shots, `STUCK` counts not above
  the plain runs (`steam layout2 boss 1`).
- **Done:** tests green; 15 mirrored layouts seen; no enemy stuck in a wall.
- **Do not touch:** `Tools/build_arena_layouts.py` data and the 15 `ArenaLayout_Stage*.asset` values.

### B — Transition effects

- **Goal:** boss eruption, phase change, enrage pulse, stage-change wave, with their sounds, online too.
- **Spec:** TRANSITION_VFX §2-§6.
- **Steps:** `CombatVfxBurstRuntime` start size + velocity; four static spawns on `CombatVfxSpawner` using
  `s_live.EffectsIntensityScale`; `BossEventArgs.Position` (optional ctor parameter) filled in
  `CreateBossEventArgs` (2417-2440); `NetEnemy.BossBody/LastBossPosition`; `NetAvatar.BossPhaseChangedRpc`;
  the stage-change call after `StageArenaArtPresenter.cs:292`; three cue fields on `CombatVfxSpawner` in
  `SampleScene.unity` (F2's `sfx_boss_eruption`, `sfx_boss_enrage`, `sfx_stage_change`); `[Vfx]` log lines.
- **Tests:** `BossEncounterTests.BossEventArgsCarriesPosition`; the existing `BossEncounterTests` stay green.
- **Autopilot:** `steam boss 1` (shots `vfx_boss_death_stageN`, `vfx_phase_stageN`, `vfx_stage_change_N`),
  `steam tough boss 1` (`vfx_enrage_stageN`). Proof: `[Vfx] <moment> at (x, y)` per moment and stage.
- **Done:** 20 shots that show the effect at the boss / Core; owner judges the look.
- **Do not touch:** `ArenaStageCrossfade.cs`, `BossIntroDirector`, the 13 VFX sprites.

### D — Boss helpers

- **Goal:** every phase calls helpers; reinforcements every 20 s (12 s enraged), capped at 8.
- **Spec:** BOSS_HELPERS §2-§6 (phase GUIDs, the 12 new groups, the table).
- **Steps:** twelve `SpawnGroup_BossHelper_*.asset`; ten `BossPhase_*.asset` filled; `BossPhaseData` fields;
  `BossReinforcementRules`; `BossRuntimeController` spawn list + tick + co-op count;
  `ArenaLayoutRuntime.FarthestOpenGateSpawn` (moved from `WaveSpawnPlacement.cs:223-235`, both call it);
  `BossEvents.OnBossHelpersCalled` + `NetAvatar.BossHelpersCalledRpc`; `BossAudioCueData._helperCallClip`
  set in `BossAudioCue_Default.asset`; `[Boss] HELPERS` / `[Boss] REINFORCE` lines.
- **Tests:** `BossReinforcementTests` (seven names in BOSS_HELPERS §5).
- **Autopilot:** `strong3 tough mortal boss 1`, then `coop3 strong3 mortal boss 1`. Proof: the two log
  lines per phase, `BOSS END ... in Ns` against the 0.3.0 times in CLOSED_TOPICS (longer, not doubled),
  `MORTAL` lines.
- **Done:** every boss logs helpers in both phases and at least one reinforcement in a `tough` run.
- **Do not touch:** wave `SpawnGroup_*` assets, signature spawn groups, `PickBossGatePosition`.

### C1 — Arc Caster and Shredder

- **Goal:** two complete status weapons in shop, cards, catalog and unlocks.
- **Spec:** NEW_WEAPONS §2.1-§2.4, §3.1, §3.4.
- **Steps:** the seven assets per weapon (table §2.1) with innate effects (Shock 1.0 / Bleed 0.35) and the
  set bonuses; `SpriteSheet_WeaponIcons2.asset`; entries in `WeaponCatalog_Default`, `CardPool_Default`,
  `ShopOfferTable_Stage1`, `MetaProgressionDefinition_Default` (`unlock_weapon_arc_caster`, 40;
  `unlock_weapon_shredder`, 40); the crit-arc rule in `CombatHitReceiver.ChainShock` (441-490); F2's
  fire/crit WAVs on the presentations; GRAPHICS register Asset 153 status.
- **Tests:** `NewWeaponRuleTests` (`ArcCasterCritArcsToThree`, `ShredderBleedChanceComesFromItsInnateEffect`,
  `NewWeaponsAreCompleteData` for these two).
- **Autopilot:** `newarms god 1` (new token in the `arsenal` place). Proof: `WEAPON weapon_arc_caster
  hits= arcs=` and `WEAPON weapon_shredder hits= bleeds=` with non-zero counts.
- **Do not touch:** the nine existing weapons' assets and numbers.

### C2 — Returning projectile and Glaive

- **Steps:** `ProjectileData._returnsToOwner/_spinDegreesPerSecond`; `ProjectileFlightRules`; the return
  rules in `CombatProjectile` (NEW_WEAPONS §3.3, all reset in `LaunchAs` 335-409); Glaive assets (Epic,
  unlock 55 requiring Arc Caster); `player_glaive_blade.png` on the projectile; Asset 154 status.
- **Tests:** `ReturningBladeTurnsAtHalfLifetime`, `ReturningBladeIsCaughtNearItsOwner`, `TurnClearsTheHitList`.
- **Autopilot:** `steam newarms god 1`. Proof: `WEAPON weapon_glaive returns=` > 0, shot `weapon_glaive_air`.
- **Done:** blades come back and are released; other projectiles behave as before (`arsenal god 1` damage
  per weapon within 10 % of a pre-change run).

### C3 — Stationary projectile and Mine Layer

- **Steps:** `_stationary/_armSeconds/_maxAlive/_burstRadius/_armedSheetCell`; arming, cap with the
  oldest bursting, burst on touch and expiry, drawn mines only show the burst; Mine Layer assets (Epic,
  unlock 55 requiring Shredder); `player_mine.png` cells; Asset 155 status.
- **Tests:** `MineDoesNotCollideBeforeArming`, `SeventhMineBurstsTheOldest`, `NewWeaponsAreCompleteData` (all four).
- **Autopilot:** `steam newarms god 1`, `newarms strong3 mortal boss 2`. Proof: `mineBursts=` > 0, shot
  `weapon_mines_armed`.
- **Do not touch (C2, C3):** the pool (`CombatProjectile` stays pooled; no new component).

### E1 — Arena events: core, Slag Spill, Containment Breach, Whiteout

- **Goal:** the roll, banner, warning cue and the three events built only from existing pieces.
- **Spec:** ARENA_EVENTS §2-§7.
- **Steps:** `ArenaEventKind`, `ArenaEventData`, `ArenaEventRules`, `ArenaEventRuntime`; five assets and
  `StageData._arenaEvent` on `Stage_01..05`; `ArenaLayoutRuntime.GatePlanSeed`; `BeginWave` before
  `WaveManager.cs:701`, `Tick` from `TickCombat` (981), `EndWave` at 556/873/1045; banner text in
  `WaveStatePresenter.OnWaveStarted`; `EnemyMarks.SlowPlayersWhere` moved from
  `BossSignatureRunner.Players.cs:82-115`; `CoreShockwave.Release(showRing)`; tower and conduit factors;
  F2's `sfx_event_warning` on the five assets; autopilot token `event` (after `towers`, before `heatN`).
- **Tests:** `ArenaEventRollTests` (eight names in ARENA_EVENTS §5).
- **Autopilot:** `steam layout2 event god 1` to `5` for the three kinds (stages 1, 2, 4), `event mortal 1`.
  Proof: `[Event] start/end` lines, SUMMARY `EVENT`, shot `event_<id>_stageN`.

### E2 — Scrap Rain, Core Flux, online

- **Steps:** `ArenaEventCrate`; `WaveManager.SpawnResourcePickup` internal; `EnemyRuntimeController.Displace`;
  Core damage factor at `CombatHitReceiver.cs:325-327`.
- **Autopilot:** `steam layout2 event god 3` and `5`; `online event god 3` with a player-build client.
  Proof: `drops=` > 0 (Stage 3), `pulls=` > 0 and no rise in `STUCK` (Stage 5); client shots show marks
  and crates.
- **Do not touch (E1, E2):** `ArenaObjectiveService`, Junk Rain's own crate, `StageFeatureRuntime` logic
  beyond the reach factor.

### G — Online pass

Player build as client (`-netautoready -netautofire -netshots`, `-saveroot` per client, `-logFile`):
`online god 2`, `online newarms god 2`, `online event god 3`, `online strong3 mortal boss 1`. Check:
`[Net] MISMATCH` count 0 (mirror bit included), eruption, phase flash and enrage in the client's shots,
helpers arrive, Glaive returns to the client's avatar, mines burst, events on both copies.

### H — Docs, version, build, patch notes

Backlog, OPEN_TOPICS (owner checks), CLOSED_TOPICS round, roadmap cards, CLAUDE.md probe paragraph
(`layoutNm`, `newarms`, `event`), `ReleaseNotes.json`, `windows 0.4.0`, revert `UnityConnectSettings.asset`,
depot zip, `Docs/Steam/patch_notes/0.4.0.txt` (EN+DE, personal-voice then anti-ai). Check that both
asset registers' status lines match the disk.

## 2. Owner work

**All assets are delivered** (checked 2026-12-14):

- Eight music loops (Audio 51-58) are in `Assets/Audio/Music/` - seven need the rename in F1. They run
  about 3 min instead of the asked 40-45 s.
- Weapon icon sheet 2, glaive blade and mine (Asset 153-155) are in `Assets/Art/` and mirrored into
  `StreamingAssets`, with real alpha and filled cells; no processing needed.
- Both registers still say OPEN; F1, C1, C2, C3 update them.

What is left for the owner is **listening and playing**:

| What | When |
| --- | --- |
| The eight loops: loop points, stage character | after F1 |
| The 18 weapon cues and the 33 new ones, in a crowded wave | after F2, again after C3 |
| Mirrored arenas feel different | after A |
| The eruption reads as a payoff; the enrage pulse stays readable | after B |
| Reinforcements in a Heat run | after D |
| Glaive and mines are fun | after C3 |
| Each event once | after E2 |

## 3. Shared files (never two packages at once)

| File | Packages |
| --- | --- |
| `DebugAutopilot.cs` | every package - append lines, keep the CLAUDE.md token order |
| `SampleScene.unity` | F1 (music clips), F2 (tower cues on `AudioManager`), B (`CombatVfxSpawner` cues) |
| `WaveManager.cs` | B (`CreateBossEventArgs`, `OnBossPhaseChanged`), E1 (`BeginWave`/`EndWave`), E2 (`SpawnResourcePickup`) |
| `CombatProjectile.cs`, `ProjectileData.cs` | C2, C3 |
| `NetAvatar.cs` | B, D (one RPC each) |
| `ArenaLayoutRuntime.cs` | A, D (`FarthestOpenGateSpawn`), E1 (`GatePlanSeed`) |
| `EnemyRuntimeController.cs` | F1 (attack calls), E2 (`Displace`) |
| `CombatHitReceiver.cs` | C1 (crit arc), E2 (Core factor) |
| `BossRuntimeController.cs` | D (and B reads its tint override) |
| `AudioManager.cs` | F1, F2 |
| `EnemyMarks.cs`, `BossSignatureRunner.Players.cs` | E1 |

## 4. Risks

| Risk | Mitigation |
| --- | --- |
| Mirroring breaks wall pieces or landmark colliders | negative x scale for landmarks; `EveryMirroredLayoutHolds`; shots on all five stages |
| Enemy death cues stack into noise | per-cue throttle (F1); owner listens |
| Reinforcements make long fights longer still | cap 8, every 20 s; measured against 0.3.0 boss times |
| Returning/stationary projectiles keep stale state in the pool | every new field reset in `LaunchAs`; mines leave the live list in `OnDisable` |
| Core Flux pull fights the enemy steering | 1-unit step only onto open floor, stuck sample reset; `STUCK` line watched |
| Events + reinforcements + new weapons make runs harder | starting values; a `campaign2` before release |
| Agents cannot hear | all audio unheard until the owner listens |

## 5. Questions for the owner

**Answered 2026-12-15:** Q1 drop the tower sell cue (33 cues); Q2 keep Freeze for Whiteout. End of the
release (owner 2026-12-14): build 0.4.0, patch notes EN+DE and depot zip; no commit, no upload.

**Answered 2026-12-16 (tuning package T, between G and H):** yes to all three - (1) the Glaive gets a blade-sized
hitbox and more reach (C2: 104 hits from 2187 throws, pinpoint hitbox, 5.4 m); (2) mines lie longer (C3: 89 % burst
by the cap after 5-7 s, 5 hits from 1909); (3) arena events start 3-6 s into a wave instead of 8-15 s (E1/E2: every
naturally rolled event was cut by the wave ending).

| # | Question | Recommended answer |
| --- | --- | --- |
| Q1 | The decision lists a **tower sell** sound, but towers cannot be sold (only weapons, `PlayerCombatController.TrySellSlot` 1622). Add tower selling, or drop the cue? | **Drop the cue** (33 cues); selling towers is a design change of its own |
| Q2 | Whiteout uses the existing Freeze: ×0.6 speed (not 25 %) on enemies and players, and it triggers the frozen-crit cards on every enemy. Keep Freeze, or a new plain slow? | **Keep Freeze** - the crit synergy is the event's upside for a frost build, and the player gets the same slow |

## 6. As built

### F1 — 2026-12-15

- **Built as planned:** the seven loops were renamed with their `.meta` files, so the GUIDs from STAGE_AUDIO §2.1 are kept.
  `AudioThrottle.Allow(object cue, now, minInterval, maxPerSecond)` is called from `AudioManager.PlayCue`, with a
  1-second fixed window per cue. `MusicClipRules.Pick` and `_calmStageClips` / `_combatStageClips` (index 0 empty)
  are wired in `SampleScene.unity`. `SwitchToState` now compares the resolved clip. The `[Music]` line is logged on
  every switch, in player builds too. Hooks: `TowerData._fireCue` is played in `FireAt`. The static events
  `TowerService.TowerBuilt` (`persist` only) and `TowerRuntimeController.Upgraded` (`TryUpgrade` only, not on
  resume) drive `AudioManager._towerBuildCue/_towerUpgradeCue`. `EnemyData._deathCue/_attackCue`; the victim's
  death cue plays, falling back to the shared one. `EnemyEvents.RaiseAttackStarted(EnemyRuntimeController)`
  is called at the six points. The SUMMARY adds `AUDIO played[cue=n ...] throttled=n`.
- **Deviations / findings:**
  - Stage N+1 does not open with an intermission. After the boss, Calm still plays the finished stage's loop,
    and the new stage starts straight in Combat. The stage's own Calm loop starts at its first intermission
    (after wave 1). Stage 5 shows the same-state switch: `[Music] stage=0 Calm music_calm_loop` is followed by
    `stage=5 Calm music_calm_stage5_loop`.
  - `PlayCueStatic(null)` now returns before searching for the `AudioManager`, because towers call it on every shot.
  - The MainMenu `MusicStateController` logs `stage=0`; its stage arrays stay empty.
  - Every throttle value is still 0, so `throttled=0`. The default limits from §3.2 go on the F2 cue assets.
    No tower or enemy cue is assigned yet, so SUMMARY lists only the shared cues.
- **Proof:** `steam god 1` (another session stopped it in stage 4) and `god 5`. Both stages 2-5 log both lines:
  `[Music] stage=N state=Calm clip=music_calm_stageN_loop` and `state=Combat clip=music_combat_stageN_loop`.
  Stage 1 uses `music_calm_loop` / `music_combat_loop`. Boss lines are `music_boss_loop` and
  `music_boss_stage2_loop` / `music_boss_stage3_loop`. SUMMARY of `god 5`: `AUDIO played[AudioCue_CombatHit=1141
  AudioCue_ObjectiveSpawn=5 AudioCue_CombatDeath=313 AudioCue_ObjectiveClaimed=1 AudioCue_ObjectiveLost=4 ]
  throttled=0`. Tests: `AudioThrottleTests` 4/4, `MusicClipRulesTests` 5/5, full run `252 passed, 0 failed,
  1 skipped`.
- **Not heard:** nobody has listened to the loops or their loop points yet (owner).

### F2 — 2026-12-15

- **Built as planned:** `Tools/synth_sfx.py` appends the four new weapons to the end of `WEAPONS` and adds a
  `CUES` block of 25 recipes after the weapon block, so the old seeds stay. A re-run left the 22 old WAVs
  byte-identical (md5 before and after). The script's checks cover all 55 files: exit 0, 0 clipped, edge 0,
  |DC| < 0.0003, lengths within 0.01 s, new crit pings ×9-×55 over the shot. There are 33 WAVs with
  hand-written `.meta` files. The 20 cue assets are `AudioCue_Tower{Ballista,Mortar,Sentinel,Support}Fire`,
  `AudioCue_TowerBuild/Upgrade` and `AudioCue_Enemy<Id>Death/Attack`. They are set on the four `Tower_*.asset`
  and seven `Enemy_*.asset`, and build and upgrade on `AudioManager` in `SampleScene.unity`. Throttles follow
  §3.2: tower fire 0.08 s, deaths 0.05 s with 6/s, attacks 0.15 s. The register has Audio 59-91. The weapon,
  boss, transition, helper and event cues are only generated; their status lines name B, C1-C3, D and E1.
- **Deviations / findings:**
  - Volume rule: volume = 10^((target − loudest 50 ms) / 20). Targets: −45 dB tower fire, which is 6 dB under
    the weapons (about −39); −39 build, upgrade and enemy deaths; −42 enemy attacks. Every file peaks at −3 dBFS,
    so the cue volume alone sets the level.
  - `DebugAutopilot.cs`: with `towers`, the build probe presses Next Tower Type until it reaches a type it has
    not built yet (`_probeBuiltTowerTypes`). Before, it always built the default Ballista, so the Mortar and
    Sentinel fire cues never played.
  - Enemy attack cues are rare in god runs: the towers kill most enemies before they charge, shell, shield or
    sabotage.
  - The attack cues for Mortar (shells), Warden (shield) and Saboteur stay rare or absent in god runs, because
    the enemies die before they act. This was confirmed by the counters, not by a hook bug: `steam towers god 4`
    logged `coreShells=0 shields=0`, and `mortal 5` logged `coreShells=36 shields=12`. The slice's `strong3
    mortal boss 1` was replaced by `mortal 5`, because boss runs skip the waves.
- **Proof** (Profile 2, all from MainMenu, 0 exceptions). SUMMARY `AUDIO played[...]` over three runs shows
  all 20 tower and enemy cues:
  - `towers god 1`: Ballista/Support fire, build 6, upgrade 6, all seven deaths minus Splitter, Chaser/Gunner
    attacks. `throttled=160`.
  - `steam towers god 4`: the probe built support, mortar, sentinel; `TowerMortarFire=79 TowerSentinelFire=591`,
    Bruiser 2 / Saboteur 5 / Splitter 5 attacks, Splitter death 26. `throttled=311`.
  - `mortal 5`: `EnemyAreaControlAttack=34 EnemySupportAttack=9 EnemyBruiserAttack=35`. `throttled=164`.
  - Tests: `AudioThrottleTests` 4/4; full run `252 passed, 0 failed, 1 skipped` (as after F1).
- **Not heard:** none of the 33 cues; the owner listens in a crowded wave (§2).

### A — 2026-12-15

- **Built as planned:** `ArenaLayoutVariant.Mirrored()` uses the same `MemberwiseClone` shape as `Scaled`. It negates x
  in all six coordinate arrays and reverses the outline and landmark, so the winding stays. Node order, edges, gates
  and sockets are unchanged. `ArenaLayoutRuntime.RollShared(seed, stage, round, count, tutorial)` is the extracted
  online roll; the mirror bit is drawn after index and gate seed (offline: `Random.value < 0.5f`, also after both).
  `Mirrored` property; `[Arena] ... 'Name' mirrored` line; `Mirrored()` runs before `Scaled()`.
  `RunSaveData._arenaLayoutMirrored` is a fifth `SetArenaLayout` parameter, reset with the others, no version bump.
  The landmark art gets a negative x scale. `NetCheck` appends `m` to the layout field, so a disagreeing copy logs
  `[Net] MISMATCH layout`; the follower line has `mirrored=`. Autopilot: `DebugMirrorSessionKey` (0 roll, 1 plain,
  2 mirrored), `layoutN` forces plain, `layoutNm` mirrored; the `LAYOUT` line carries `mirrored=true|false`.
  `ArenaLayoutTests.Check/CheckBorder` are `internal`.
- **Deviations / findings:**
  - Tests: the six named ones plus `SaveWithoutTheBitLoadsPlain` (JSON without the field loads `false`; a
    round trip keeps `true`). `SharedRollKeepsIndexAndGateSeed` checks 200 seeds against the 0.3.0 two-value roll,
    the same triple twice (host and client), the tutorial never mirrored, and 60-140 of 200 mirrored.
  - The forced debug mirror sits beside the forced index, before the online roll, so online the host's seed wins on
    every copy (as the forced index already did).
  - The barricade probe (`LAYOUT` line, `stageN_barricade` shot) runs once per run, not per stage, so `boss` runs log
    it once (stage 1) and shoot stage 2. The proof that all five stages are mirrored is the `[Arena]` line per stage.
  - `boss` runs skip the waves and logged no `STUCK` line, plain or mirrored. The STUCK comparison therefore uses a
    wave run on the old hotspot (Stage 3 layout 1): `layout1m god 3` gave 1 burst (max 1.6 s, `wallRespawns=0`),
    `layout1 god 3` gave 10 (max 2.6 s).
  - `Tools/build_arena_layouts.py` was not run: no layout data changed.
  - The Stages.md roadmap card is not ticked here (package H does the roadmap cards).
- **Proof** (Profile 2, from MainMenu, 0 exceptions): `steam layout2m boss 1`, `steam layout1m boss 1`, `steam
  layout3m boss 1` - 15 `[Arena] stage N: layout K '...' mirrored` lines. `LAYOUT 'Pour Line' mirrored=true ... lanes
  North=10.8 East=20.6 South=15.9` against plain `steam layout2 boss 1` `mirrored=false ... North=10.8 West=20.6
  South=15.9` (same lengths, West becomes East). Stage 1 Core at x = -6.3 (plain +6.3). In the shots, landmark art,
  Core, pads, towers, gates and barricades are reflected; wall bands face out on every edge, including slanted corners.
  Tests: `ArenaLayout` 9/9; full run `259 passed, 0 failed, 1 skipped`.
- **Not checked:** online (host and client rolling the same bit) only by the test, not by a player-build client (package G).

### B — 2026-12-15

- **Built as planned:** `CombatVfxBurstRuntime.Initialize(startSize, targetSize, lifetime, frames, velocity)`; the old
  overloads pass 0.05 and zero. The base `SpawnBurst` takes optional `startSize`, `velocity` and `alpha` (defaults draw
  what every older caller drew). `CombatVfxSpawner` subscribes `BossEvents.OnBossDefeated/OnBossPhaseChanged/OnBossEnraged`
  and has `SpawnBossEruption`, `SpawnBossPhaseChange`, the enrage pulse and `SpawnStageChangeWave`. Each one runs on the
  live spawner (`s_live`) and reads its `EffectsIntensityScale`, which scales size, alpha and spark speed. The nova ring
  got a private overload with size and intensity, and `SpawnNovaRing(position)` is unchanged. `BossEventArgs.Position` is
  an optional last ctor parameter. `CreateBossEventArgs` fills it from the host's boss, or from `NetEnemy.LastBossPosition`
  on a follower. `NetEnemy.BossBody/LastBossPosition`. `NetAvatar.BossPhaseChangedRpc(Vector2)` is sent from
  `WaveManager.OnBossPhaseChanged` after the event, and only draws (it does not raise the event on the client). The stage
  wave is called right after `ArenaStageCrossfade.Begin`. Three new cues: `AudioCue_BossEruption` (0.086),
  `AudioCue_BossEnrage` (0.032) and `AudioCue_StageChange` (0.068), set by F2's loudest-50 ms rule at −33 / −36 / −36 dB
  (6 and 3 dB over the weapons). They sit on the spawner in `SampleScene.unity`. `[Vfx] boss_death|phase|enrage|stage_change
  at (x, y)`. Autopilot `TickTransitionVfxShot` shoots `vfx_<moment>_stageN` / `vfx_stage_change_N`.
- **Deviations / findings:**
  - No white tint on the boss at a phase change. A sprite boss's idle colour is already white, so the tint would not
    show, and clearing the override afterwards would cancel an Echoes or Stagger tint. A 1.6-unit white flash at the boss
    replaces it. The first tuning (0.15 s flash, 4→1 ring over 0.35 s) was gone at 0.3 s. A 4.5-unit flash then covered a
    quarter of the screen and a lance telegraph. As built: 1.6-unit flash 0.35 s, ring 6→1.5 over 0.6 s, nova ring 6 units
    at 0.3 s.
  - **The eruption plays under the card reward screen.** §2.4 assumed the reward opens later. In fact `Reward` and the
    card screen open in the same frame as the defeat, and that screen dims the arena without freezing time. In every
    `vfx_boss_death_stageN` shot the eruption is visible but dimmed behind the cards. The fix belongs to the reward flow
    (a short delay before the card screen) and is an owner decision. It is not part of B.
  - The eruption shot is taken at 0.45 s, not 0.3 s, because the ring and sparks follow the three staggered bursts at 0.36 s.
  - Stage-change core flare: 1.3 units (2.2 hid the Core). In `boss` runs the boss intro starts in the same frame, so the
    stage-change shots have the intro letterbox.
  - `steam tough boss 1` did not reach the enrage: the bosses died in 46-182 s and the enrage needs 180 s of fight. The
    enrage was proved with `steam pad tough boss 5` (stopped after the shot) and showed up in `steam boss 4`.
  - Fresh-context review of the boss/net path found nothing to change. Its notes: a host never runs the
    `LastBossPosition` fallback (the controller is never nulled). A client draws its eruption at the proxy's last
    smoothed position. A client whose boss proxy is not spawned yet would skip the enrage ring, but enrage comes after
    180 s, so this cannot happen in play.
- **Proof** (Profile 2, from MainMenu, 0 exceptions): `steam boss 1`: 15 `[Vfx]` lines, phase and boss_death on stages 1-5
  and stage_change on 2-5, with 14 shots. SUMMARY `AudioCue_BossEruption=5 AudioCue_StageChange=4`. `steam tough boss 1`:
  the same 14 lines. `steam pad tough boss 5`: `[Boss] ENRAGE ... after 180 s` → `[Vfx] enrage at (1.1, -7.6)`,
  `vfx_enrage_stage5`. `steam boss 4`: phase, enrage, death on stages 4-5 with the final phase tuning. Shots: the phase
  ring and flash sit on the boss, under the HUD and the "Phase Shift" banner. The stage ring spreads from the Core in the
  new stage's gate colour (purple, orange, blue). The enrage ring is a faint red circle at the boss; the lance telegraph
  beside it stays readable. Tests: `BossEncounterTests` 6/6 (new `BossEventArgsCarriesPosition`); full run `260 passed, 0 failed, 1 skipped`.
- **Not checked:** online. A client's eruption, phase RPC and enrage ring are built but not played (package G). Effects
  Intensity Low/Medium is reasoned from code, not shot; the slice asks for no `quality` run. Nothing has been heard.

### D — 2026-12-15

- **Built as planned:** twelve `SpawnGroup_BossHelper_*.asset` (no elite, delays 0) and the ten `BossPhase_*.asset` filled
  per BOSS_HELPERS §3.1 (both phases of a boss carry the boss's reinforcement list). `BossPhaseData._reinforcementGroups /
  _reinforcementIntervalSeconds (20) / _reinforcementCap (8)`. `BossReinforcementRules.ShouldSpawn / NextGroupIndex /
  ScaledCount` (enraged: `min(interval, 12 s)`). `BossRuntimeController` keeps a list of everything it called, counts the
  living ones against the cap, and scales phase-start and reinforcement counts by `CoopRules.CountMultiplier`.
  `ArenaLayoutRuntime.FarthestOpenGateSpawn(from)` is the old inline loop of `WaveSpawnPlacement`, which now calls it.
  `BossEvents.OnBossHelpersCalled` + `NetAvatar.BossHelpersCalledRpc` (`SendTo.NotServer`). Log lines `[Boss] HELPERS
  phase=N spawned=K` and `[Boss] REINFORCE t= group= spawned= alive= at=(x, y) fromPlayer=d`.
- **Deviations / findings:**
  - The call sound is an `AudioCueData` (`AudioCue_BossHelperCall`, fresh GUID, volume 0.067 = −36 dB by F2's loudest-50 ms
    rule, `_minIntervalSeconds` 2) on `BossAudioCueData._helperCallCue`, played through `AudioManager.PlayCueStatic`, so the
    2 s throttle is F1's `AudioThrottle` and the SUMMARY counts it. There is no clip/volume/tone triple as §3.3 drafted.
  - Phase-start helpers spawn on the boss's first engaged physics step, not in `TriggerPhase`: phase 1 used to fall into the
    arrival scene, where the camera is on the boss and the helpers would reach the player unseen. A phase change in a fight
    spawns one step later than before. The phase clock (`t=`) counts engaged steps.
  - A reinforcement whose gate spawn lies within 3.5 units of the player (the only open gate is the one the player stands
    in) spawns around the boss instead (checks the player nearest the boss only, a `shortcut:` comment).
  - A lost or abandoned run: `WaveManager` now clears `BossEncounterState` where it sets `Failed` (two places), and the
    boss reinforces only while it is set. Boss death already despawns every helper (`DespawnRemainingEnemies`).
  - The cap is checked before a group spawns, so a group can overshoot it: seen `alive=9` solo and `alive=12` in co-op
    (Saboteur2 × 2.3 = 5). Pooled enemies are pruned once a step; an add that reuses a just-dead helper in the same step
    would count as a helper (not seen).
  - Fresh-context review (csharp-reviewer, adversarial) found the run-lost and player-in-gate gaps above; both fixed.
    Cross-model review skipped (non-interactive).
  - **Core pressure in Stage 1:** with `strong3 tough mortal boss 1` the autopilot topped the Core up 12 times during the
    Stage 1 boss, against 3 in the same run without the D assets (stages 2-5: 2/1/1/1 against 8/0/1/2). Chaser3 + the
    Anchor Bruiser + Chaser2 go for the Core. One run each, so this is a hint for tuning, not a measurement.
  - **Stage 4 Saboteurs** fall back to the player when there are no towers (boss-skip runs build none): in `tough mortal
    boss 4` they stood on the player and dealt 280 damage; the starting weapon barely hurt the boss (hp 0.99 after 180 s).
    In a real run towers draw them off; worth a look in the owner's Heat run.
- **Proof** (Profile 2, from MainMenu, 0 exceptions in every run):
  - `tough boss 1`: HELPERS in both phases on all five bosses; REINFORCE on Stage 1 (Chaser2), 2 (Ranged2), 3 (Chaser3 in
    both phases). Bosses 51/45/56/31/27 s.
  - `strong3 tough mortal boss 1`: bosses 51.4/32.1/23.5/26.6/17.8 s, run 327.5 s. Baseline with the 0.3.0 phase assets
    restored for one run (same code): 33.3/105.9/18.4/19.3/21.7 s, run 369.7 s. CLOSED_TOPICS 0.3.0: 266 s, bosses 21-36 s.
    Longer on Stage 1, not doubled overall. `MORTAL` lines, `byEnemy[boss=14.1 other=0.1]`, `AudioCue_BossHelperCall=11`.
  - `tough mortal boss 4`: Saboteur2 every 20 s up to `alive=9` (t=20-80), held at the cap until t=300, then every 12 s
    enraged; `at=(-12.5, 2.1) fromPlayer=22-26`.
  - `coop3 tough boss 4`: `spawned=5` per Saboteur2 group (×2.3), reinforcements at both far gates, `fromPlayer=25-29`.
  - `boss 5`: the five-group rotation in order, 12 s after the enrage, the phase-2 timer starting over (`t=12` enraged).
  - Shots `boss_helpers_stage1..5`: the phase-1 helpers next to the boss, the player clear of them.
  - Tests: `BossReinforcementTests` 7/7; full run `267 passed, 0 failed, 1 skipped`.
- **Not checked:** online (the RPC and helpers on a client, package G); the slice's `coop3 strong3 mortal boss 1` was
  replaced by `coop3 tough boss 4`, because strong3 fights end before the first 20 s reinforcement. Nothing heard.

### Owner additions 2026-12-15 (built between D and C1, by the coordinating session)

- **Autopilot `fastN`** (test speed): `GameplayTimeScaleGuard.BaseScale` (Editor: SessionState key, else 1) replaces
  the three `Time.timeScale = 1f` writes; `fastN` sets it for one run, Play end resets it. `STALL ABORT` ends a run
  frozen 60 s in a fight; the stall timer counts wall time while the game runs. `fast boss 1`: 166 s, 0 exceptions.
- **No relic after the last boss:** `WaveManager.GrantBossDefeatRelic` returns when `ShouldEndRunOnCompletion()`
  (last stage, guided run). `fast god 1`: `RELIC CHOICE` on Stages 1-4, none on Stage 5. Side effect: a standard
  run now grants at most four boss relics; ACH_RELICS_FIVE still needs a fifth from the Starting Relic skill,
  relic cards or Endless.
- **Emergency rule for enemies off the floor:** `EnemyRuntimeController.RescueIfOffFloor` - an enemy outside the
  outline or inside the landmark for 1 s is put on `ArenaLayoutRuntime.InsideFloor` (margin 0.5) with a pulse;
  SUMMARY `rework[... offFloorRescues=N]`. `fast god 1`: `offFloorRescues=9`, `stuckRespawns=0`. Where those nine
  came from (spawn path, split, knockback) is not logged.
- **Asset 98b** (Stage 3 boss Volley telegraph, redraw) prompt in GRAPHICS_ASSET_PROMPTS, status OPEN.
- Tests: `267 passed, 0 failed, 1 skipped`.

### C1 — 2026-12-15

- **Built as planned:** seven assets per weapon with fresh GUIDs (`Weapons/Weapon_`, `WeaponAttackPattern_`,
  `WeaponPresentation_` `ArcCaster`/`Shredder`; `Combat/Projectile_Player*`, `Combat/DamageProfile_Player*`;
  `Cards/Card_Weapon_*`; `Shop/ShopOffer_Weapon_*`) with the §3.1 numbers. Innate Shock 1.0 and Bleed 0.35, five set
  tiers each in the Railgun shape (only the highest tier applies, so tiers 4-5 repeat tier 3). Both are Rare, cost 20 in
  the shop, unlock 40 (`unlock_weapon_arc_caster`, `unlock_weapon_shredder`). They are listed in `WeaponCatalog_Default`,
  `CardPool_Default`, `ShopOfferTable_Stage1` and `MetaProgressionDefinition_Default`. `SpriteSheet_WeaponIcons2.asset`
  (2×2, all four cells) is on both presentations. The crit arc is `RunCombatEffects.ShockTargetsFor(DamageContext)`
  (Arc Caster crit = 3) and is used in `ChainShock`. The projectiles are the Rapid bolt tinted cyan and the SMG splinter
  tinted red, both through `_debugColor`.
- **Deviations / findings:**
  - **Weapon cues are clips on the presentation, not `AudioCueData`.** `WeaponAudioCuePlayer` plays
    `_fireClip`/`_criticalClip` at `_fireVolume`/`_criticalVolume`, as for the nine older weapons, so no cue assets were
    made. The volumes follow the loudest-50 ms rule: fire −39 dB (Arc Caster 0.069), Shredder −41 dB (0.040), because fast
    weapons sit lower (SMG −44, Scorcher −42); crits −34.2 dB, the level of the nine older crits (0.119 / 0.083).
    `WeaponAudioCuePlayer.PlayCue` now counts into `AudioManager.DebugPlays` by clip name, so SUMMARY `AUDIO played[...]`
    lists every weapon cue (all weapons, not only the new ones).
  - Autopilot `newarms` (in the `arsenal` place) fills slots with Arc Caster, Shredder, Rapid and Spread; C2/C3 add
    Glaive and Mine Layer to `NewArmsIds`. A `WEAPON <id> hits= arcs= bleeds= dmg=` line follows the SUMMARY, and the
    Arc Caster line adds `critArcs=` (`CombatHitReceiver.DebugCritArcs`, chains that struck a third enemy).
  - Profile 2 had neither unlock. Both ids were added to its `meta.json` by hand (backup taken first), so they can be
    offered. C2/C3 need the same for theirs.
  - The autopilot swaps a pending weapon into slot 0, so the Arc Caster left the loadout at Stage 2 wave 1 and its counts
    cover about Stage 1 only. Reach is short by the §3.1 numbers: Arc Caster 7 m (14 × 0.5), Shredder 4.9 m. In the god run
    the Arc Caster landed 15 hits in Stage 1, a hint for tuning, not a measurement.
- **Proof** `fast newarms god 1` (Profile 2, from MainMenu, 0 exceptions, 420 s cap): `loadout test applied: [arc_caster
  shredder rapid spread - -]`; `OFFER | Shredder ... FIRST-FIND` (Stage 1 wave 5, Stage 2 wave 6) and `OFFER | Arc
  Caster Rare ... FIRST-FIND` (Stage 4 boss reward); `WEAPON weapon_arc_caster hits=15 arcs=19 bleeds=0 dmg=99
  critArcs=1`, `WEAPON weapon_shredder hits=352 arcs=0 bleeds=26 dmg=1151`; `AUDIO played[sfx_weapon_arc_caster_fire=21
  sfx_weapon_arc_caster_critical=13 sfx_weapon_shredder_fire=785 sfx_weapon_shredder_critical=213 ...]`. Shots:
  `stage1_loadout_panel` (both icons centred in their slots and the HUD strip, Arc Caster set bonus text),
  `stage1_wave5_reward` (Shredder card, "Bleed chance +35%"), `stage4_wave7_reward` (Arc Caster card, "Chance to arc
  +100%"). Validate Art Pipeline: mirror up to date, 19 sprite sheets resolve. Tests: `NewWeaponRuleTests` 3/3; full run
  `270 passed, 0 failed, 1 skipped`.
- **Not checked:** the shop card face (offers are not logged by name; no shop shot caught one); the cues unheard; online.

### C2 — 2026-12-16

- **Built as planned:** `ProjectileData._returnsToOwner` / `_spinDegreesPerSecond` (default off); static
  `ProjectileFlightRules` (`OutboundSeconds` = half the lifetime, `IsCaught` within `max(0.4, radius, step)`, `ReturnTarget` =
  owner, or the launch point when the owner is null or inactive). `CombatProjectile`: the way out is half the lifetime; the turn
  clears `_hitTargets`, restores the pierce count and gives the way back the whole lifetime again; a wall on the way out starts
  the return; ExplodeOnImpact bursts without releasing; caught = released without a burst (W2). All new fields are set in
  `LaunchAs`; nothing new runs unless the data flag is set. No new component, the pool is unchanged.
- **Glaive assets** (fresh GUIDs, `Weapon_`, `WeaponAttackPattern_`, `WeaponPresentation_Glaive`, `Projectile_PlayerGlaive`,
  `DamageProfile_PlayerGlaive`, `Card_Weapon_Glaive`, `ShopOffer_Weapon_Glaive`) with the §3.1 numbers and set bonuses; Epic,
  shop 24, `unlock_weapon_glaive` 55 with `_requiresUnlockId: unlock_weapon_arc_caster`; listed in catalog, card pool, shop
  table, unlocks. Blade: `_projectSpritePath` to `player_glaive_blade.png`, white, 900 °/s. Icon cell `glaive` on sheet 2.
  Clips: fire 0.077 (−37 dB, the level of the other slow weapons, Launcher −36.9 / Railgun −35.9), crit 0.081 (−34.2 dB).
- **Online (only reasoned about, G tests it):** no new sync. The host flies a client's blade with the avatar as owner, so it
  returns to the avatar; a drawn blade has no owner and returns to its launch point, so on a client the host's blade comes back
  to where it was thrown, not to the host's player (cosmetic).
- **Release:** every blade ends within 1.5 × its lifetime (0.6 s out, at most 1.2 s back), caught or not, so owner death, run
  end and stage change need no extra path; a destroyed or inactive owner turns the target into the launch point.
- **Autopilot:** `newarms` adds the Glaive (loadout arc_caster, shredder, glaive, rapid, spread); `WEAPON` lines now also for
  Rapid and Spread, the Glaive line adds `returns= caught= outHits= backHits=` (`CombatProjectile.Debug*`). In a capture
  session the first blade inside the view logs `GLAIVE AIR` and shoots `weapon_glaive_air`.
- **Proof** `fast steam newarms god 1` (Profile 2, `unlock_weapon_glaive` added to its `meta.json` by hand after a backup
  `Profile_02_backup_C2_20261215_232405`; from MainMenu, 472 s, won, 0 exceptions): `WEAPON weapon_glaive hits=104 dmg=2739
  returns=2187 caught=1970 outHits=92 backHits=32`; `WEAPON weapon_rapid hits=341 dmg=3974`, `weapon_spread hits=620
  dmg=3804`, `weapon_shredder hits=1271`, `weapon_arc_caster hits=34 arcs=34 critArcs=2`; `AUDIO played[sfx_weapon_glaive_fire=310
  sfx_weapon_glaive_critical=126 ...]`; `peakProjectiles=60/60` (as in earlier runs). Shots: `weapon_glaive_air` (blades by the
  player, Glaive icon in HUD slot 3), `stage4_wave3_shop` (Glaive card, Epic, offered for 17). Validate Art Pipeline: mirror up
  to date, 19 sheets resolve. Tests: `NewWeaponRuleTests` 6/6 (`ReturningBladeTurnsAtHalfLifetime` also checks a one-way shot
  still releases at its lifetime); full run `273 passed, 0 failed, 1 skipped`.
- **Deviations / findings:**
  - The catch is checked on the way back only; on the way out the blade flies away faster than the player walks.
  - The way back has the whole lifetime (1.2 s), not half, so it can reach an owner who kept moving.
  - **The Glaive hits rarely:** 104 hits from 2187 throws. Its reach is 5.4 m (9 × 0.6), and like every player shot its hitbox is
    the radius in sprite-local units (about 0.024 world for the 1024 px blade, Rapid about 0.03), so the drawn 0.7 blade passes
    over enemies it does not hit. Tuning for the owner after C3 (speed/lifetime or a hitbox at drawn size for this projectile).
  - The no-regression check is one run, not the planned `arsenal god 1` comparison: Rapid and Spread hit counts have no
    pre-change baseline in a line of their own (C1 logged only the new weapons). The old path's behaviour is covered by the test
    above and by the code gate.
  - The card face lists "Pierce 99".
- **Not checked:** the cues unheard; online; a blade's catch by eye (only counted).

### C3 — 2026-12-16

- **Built as planned:** `ProjectileData._stationary / _armSeconds (0.4) / _maxAlive (6) / _burstRadius / _armedSheetCell` (default
  off) and `ResolveArmedSprite`. `CombatProjectile`: a stationary shot has speed 0, lies upright, its collider is off until the arm
  time, then on with the armed cell; an enemy touching it, the end of its lifetime, or a new mine over the cap makes it burst
  (`SetSplash(burstRadius, 1)` + `Explode`, release); a drawn mine only shows the splash. A static `LiveMines` list (per owner and
  data, oldest first) holds the cap; entries leave in `OnDisable`, on relaunch and by pruning inactive ones. `ReleaseMines()` takes
  every mine off the floor without a burst, called from `WaveManager.CompleteStage` and both lost-run paths. The collider is set
  again on every launch, so a pooled object that was a mine flies as an ordinary shot. No new component, the pool is unchanged.
- **Mine Layer assets** (fresh GUIDs: `Weapon_`, `WeaponAttackPattern_`, `WeaponPresentation_MineLayer`, `Projectile_PlayerMine`,
  `DamageProfile_PlayerMine`, `Card_Weapon_MineLayer`, `ShopOffer_Weapon_MineLayer`, and `Art/SpriteSheet_PlayerMine` 2 × 1) with
  the §3.1 numbers and set bonuses (Paired, Stocked, Primed, Shaped Charge, Minefield); Epic, shop 24, `unlock_weapon_mine_layer`
  55 requiring `unlock_weapon_shredder`; listed in catalog, card pool, shop table and unlocks. Icon cell `mine_layer` on sheet 2.
  Clips: fire 0.042 (−37 dB), crit 0.075 (−34.2 dB).
- **Trigger radius:** no pinpoint problem. A mine's collider is set to its drawn size (0.3 world, as hostile bolts since Q28), not
  the sprite-local radius that makes the Glaive miss; the burst is an `OverlapCircle` of 1.6 world. The test checks the 0.3.
- **Never set off by** the owner or other players (`IsFriendlyFire`), towers and walls (no hit receiver), or the Core (skipped
  by its `CoreAnchor` name); player and enemy bolts are triggers without a receiver and pass through.
- **Online (only reasoned about, G tests it):** no new sync, as W1 says. The host's copy decides every burst; a client draws the
  mine from the launch and pops it on its own touch or expiry, so the drawn burst can come at another moment than the host's.
  Drawn mines all have owner null and share one cap of 6 on a client (`shortcut:` comment) - cosmetic.
- **Autopilot:** `newarms` now fills all six slots (arc_caster, shredder, glaive, mine_layer, rapid, spread); the Mine Layer's
  `WEAPON` line adds `mineBursts= touch= expired= capped= laid= armed= peakAlive= youngestTouch=`; in a capture session three
  armed mines in view log `MINES ARMED` and shoot `weapon_mines_armed`.
- **Proof** `fast steam newarms god 1` (Profile 2, `unlock_weapon_mine_layer` added to its `meta.json` after a backup
  `Profile_02_backup_C3_20261216_162820`; from MainMenu, 415.6 s, won, 0 exceptions): `WEAPON weapon_mine_layer hits=5 dmg=166
  mineBursts=1901 touch=2 expired=198 capped=1701 laid=1909 armed=1901 peakAlive=6 youngestTouch=1.06s`; `MINES ARMED in view=3
  drawn=0.60`; Mine Layer offered in the Stage 4 shop (Epic, 17), bought, and at the end in two slots (`mine_layerx2(+4)=Minefield`);
  `AUDIO played[sfx_weapon_mine_layer_fire=234 sfx_weapon_mine_layer_critical=197 ...]`. Other weapons in the same run:
  `weapon_rapid hits=305 dmg=7835`, `weapon_spread hits=149 dmg=2969`, `weapon_shredder hits=527`, `weapon_glaive hits=83
  returns=1220`, `weapon_arc_caster hits=21 critArcs=1`; `peakProjectiles=67/60`. Shots: `weapon_mines_armed` (Stage 1 wave 1,
  three red armed mines on the floor, Mine Layer icon in HUD slot 4), `stage4_wave7_shop` (Mine Layer card: Damage 6.53, Fire
  interval 0.72 s, Magazine 6 / 2 s). Validate Art Pipeline: mirror up to date, 20 sheets resolve. Tests: `NewWeaponRuleTests` 8/8
  (`MineDoesNotCollideBeforeArming`, `SeventhMineBurstsTheOldest` also checks another owner's mine and `ReleaseMines`); full run
  `275 passed, 0 failed, 1 skipped`.
- **Deviations / findings:**
  - **Mines rarely hit:** 5 hits from 1909 mines. Mines are laid every 0.8 s at the player's feet and the cap of 6 bursts each one
    after about 5-7 s, so 89 % burst by the cap, where the autopilot had already left and enemies were not; only 2 were set off
    by a touch. The mechanics hold (cap, arming, release); the numbers are for the owner after a played session (longer
    interval, a larger cap, or no burst on the cap).
  - Mines hold 6 of the 60 player projectile slots for their whole life (§3.3 accepts it). The `newarms` loadout reaches the
    budget (`peakProjectiles=67/60`), so other weapons lose shots while mines lie; Spread fell to 149 hits (620 in C2), its damage
    less so (2969 / 3804). Different cards each run, so this is a hint, not a measurement.
  - A mine's burst has no sound of its own (only the shared splash VFX); the fire clip plays when it is laid.
  - Ring Discharge on mines: the cap counts per launch, so a full ring bursts its own first mines on the spot (§3.3, `shortcut:`).
  - `Explode`'s 24-collider buffer is shared with the Launcher; a burst among many colliders can miss an enemy. Not changed.
- **Not checked:** the cues unheard; online; a touch burst by eye (only counted).

### E1 — 2026-12-16

- **Built:** the core plus Slag Spill, Containment Breach and **Scrap Rain**. The coordinating session moved Scrap Rain into E1 and
  Whiteout into E2. `ArenaEventKind` (all five kinds, append-only), `ArenaEventData`, `ArenaEventRules` (`Chance`, `Rolls`,
  `StartDelay`, `Draws`), the static `ArenaEventRuntime` (`BeginWave` / `Tick` / `EndWave`, `Announced`, `TowerRateFactor`) and
  `ArenaEventCrate`. Three `ArenaEvent_*.asset` with the §3.2 numbers (Breach: a pulse round every 2 s), on `Stage_01..03._arenaEvent`.
  Stages 4-5 stay empty until E2. `ArenaLayoutRuntime.GatePlanSeed` is a read-only getter. `BeginWave` runs before
  `RaiseWaveStarted`, `Tick` after the objective's `TickCombat`, and `EndWave` wherever the objective ends (wave end, boss start,
  abandoned run, lost run), plus `CompleteStage` (stage end, Endless round) and `OnDestroy`. Other hooks: the banner line in
  `WaveStatePresenter.OnWaveStarted`, the tower factor in `TowerRuntimeController`, `CoreShockwave.Release(showRing)`, and
  `WaveManager.SpawnResourcePickup` now `internal`. `AudioCue_EventWarning` (0.030 = −36 dB by the loudest-50 ms rule, 2 s
  throttle) is on all three assets.
- **Roll:** `Draws` puts seed, stage, round and wave through a 32-bit mixer before `System.Random`. A plain sum would tie neighbouring
  waves, because the legacy seeding is nearly affine; the adversarial review caught this. Nothing reads `UnityEngine.Random` or the
  gate plan's generator. The mask also blocks the wave Heat makes elite (`WaveManager.HeatEliteWaveIndex`). Spots are lane nodes
  (no gate or Core node), jittered, away from Core and pads, all from the event's draws.
- **Deviations / findings:**
  - **Events often miss the wave.** Plain `fast god 1` (Heat 0, chance 0.15): 2 of the 12 eligible waves in Stages 1-3 rolled. Slag
    Spill was `not started: the wave ended after 1.7s, before 8.8s`; Scrap Rain started at 14.4 s and was cut after 1.1 s
    (1 crate). God-mode waves are short; whether real waves outlast the 8-15 s start is unmeasured. Tuning for the owner: a shorter
    window, or start measured from the wave's spawns.
  - The autopilot `event` forces the stage's event into wave 3, starting 1 s in. `ArenaEventRuntime.DebugHoldsWave` (Editor only)
    keeps that wave open until the event ends; without it, god mode ended Stage 1 wave 3 after 5 s. With `event`, the player shoots
    crates first, and walks into the nearest event disc when idle.
  - Spec §5 `EveryStageHasItsEvent` checks stages 1-3 now; stages 4-5 are skipped while empty (`shortcut:` until E2).
    `OldRollsUnchanged` replaces nothing in §5; it is the extra test the package asked for.
  - The first-run rule (`HasClearedAnyStage`) and Heat are read from each copy's own profile. A fresh online client could announce
    less than the host plays (`shortcut:`; package G).
  - Crates are solid on lane nodes until wave end. `crateSteers=5`, `stuckBursts=0` in the proof run; worth watching.
  - Breach and Scrap Rain damage enemies through `CoreShockwave` (counted as Core damage, as for the Custodian); `enemyHits` stayed
    0 in every run, because the enemies were dead before the landings. Only Slag Spill's Burn on an enemy was seen in play.
  - `STALL` fired once during a held wave (no enemies, 12 s); expected from the hold.
- **Proof** (Profile 2, from MainMenu, 0 exceptions):
  - `fast steam layout2 event god 1` (won, 494.8 s): `[Event] start/end` for `slag_spill` (14.0 s, `pools=4`), `containment_breach`
    (10.0 s, `rounds=5`) and `scrap_rain` (9.6 s, `crates=6`, 6 `crate broken -> 6 Scrap`). SUMMARY `AudioCue_EventWarning=3`,
    `EVENT total=3 crateDrops=6`, `stuckBursts=0`.
  - Shots:
    - `event_banner_containment_breach_stage2`: "Wave 3 · CONTAINMENT BREACH".
    - `event_slag_spill_stage1`: four orange pools.
    - `event_containment_breach_stage2`: three dashed blue circles, one on the player.
    - `event_scrap_rain_stage3`: a telegraph disc and a landed crate.
    - In all four the HUD is clear and nothing covers the marks.
  - `fast steam event mortal 2` (stopped after Stage 3's event): Breach `hits=1` (a pulse on the player), Scrap Rain 6/6 crates
    broken. An earlier cut run showed Slag Spill `enemyHits=1`.
  - Tests: `ArenaEventRollTests` 9/9 (the eight of §5 plus `OldRollsUnchanged`). That test checks `RollShared` triples for three fixed
    seeds against values from a port of .NET `System.Random`, and that `UnityEngine.Random` does not move. Full run `284 passed,
    0 failed, 1 skipped`.
- **Not checked:** online (marks and crates on a client, client shots breaking crates); the cue unheard; a slag/landing hit on a
  player outside the probe; whether real (non-god) waves last long enough for an event to start.

### E2 — 2026-12-16

- **Built:** Whiteout and Core Flux, so all five stages now have their event. Scrap Rain and its crate were already done in E1.
  - **New assets:** `ArenaEvent_Whiteout` and `ArenaEvent_CoreFlux` (fresh GUIDs, chance 0.3, start 8-15 s, warning cue) on
    `Stage_04` / `Stage_05._arenaEvent`.
  - **Whiteout:** 12 s. Every 2.5 s it puts the existing Freeze (owner Q2) on every living enemy and, through the moved
    `EnemyMarks.SlowPlayersWhere`, on every player: local players, and on the host the friends' avatars via `SlowRpc`.
    `ConduitReachFactor` (2) widens the frost conduits from 1.5 to 3.0 (times `ArenaScale`). Each widened reach is drawn as a
    frost ring under `EnemyMarks.Root`.
  - **Core Flux:** 12 s. `CoreDamageFactor` 0.5 goes into the Core Aegis check (`CombatHitReceiver`; the card value is
    still only counted below 1). Every 2 s, `EnemyRuntimeController.Displace` steps each enemy within 4 units 1 unit
    towards the Core. Bosses are not `EnemyRuntimeController`. A dashed ring of radius 4 marks the Core.
  - **Factors:** all three are reset in `Finish`, `EndWave` and at session start.
- **The pull (`Displace`)** went through two adversarial review cycles.
  - It casts the body along the step and stops 0.05 short of the first hit that faces it. Contacts beside or behind the
    body do not count, so a crowd can still be pulled.
  - A full hit buffer refuses the pull.
  - Every quarter of the way must be open floor (`IsOpenFloor`, margin 0.5) and leave the body's inner circle free of
    anything solid except walking enemies. This catches the corner a sideways-touching wall hides from the cast.
  - It refuses steps under 0.2 units.
  - It resets `_stuckSampleTimer`, `_stuckSeconds`, `_stuckEpisodeSeconds` and the burst timer, and re-picks the lane
    waypoint as after a fight.
  - It returns the distance moved. `PullLength` is pure and tested.
- **Deviations:**
  - New field `_coreDamageFactor`. `_strength` is the conduit reach for Whiteout and the pull step for Core Flux, so the
    Core factor needed its own number.
  - The end line adds `pulses=` / `conduitRings=` (Whiteout), `rounds= pullUnits= blocked= coreHitsEased=` (Core Flux),
    and in the Editor `offFloorRescues+N stuckBursts+N` for the event's own time.
  - Autopilot: with `event`, the player holds fire while Core Flux runs, so enemies come within the pull.
  - The old boss slow log is now "slowed the player (N slowed)"; online the line is `[Net] boss <attack> slowed ...`.
- **Online (spec §3.3, no new message):** the host alone ticks the event, so the freezes, the pull and both factors happen
  only there. Enemy positions and enemy Freeze reach clients through `NetEnemy`, the rings through `NetBossMarks`
  (`BossMarkOutline` under `EnemyMarks.Root`), and the slows through `SlowRpc`. Banner and cue come from each copy's own
  `BeginWave`. E1's first-run shortcut stays as it was: `HasClearedAnyStage` is read from each copy's own profile, so it
  only affects Stage 1. Heat is already the lobby's.
- **Proof** (`fast steam layout2 event god 4`, Profile 2, from MainMenu, stopped after Stage 5 wave 3, 0 exceptions):
  - `[Event] end whiteout stage=4 wave=3 hits=5 enemyHits=21 pulses=5 conduitRings=2 offFloorRescues+0 stuckBursts+0 after 12.0s`.
  - `[Event] end core_flux stage=5 wave=3 pulls=3 rounds=6 pullUnits=3.0 blocked=1 coreHitsEased=0 offFloorRescues+0 stuckBursts+1 after 12.0s`.
    STUCK for that wave: 2 bursts, 0 nudges, 0 respawns.
  - **Shots:**
    - `event_whiteout_stage4`: two frost rings round the conduits; low contrast on the ice floor.
    - `event_core_flux_stage5`: the dashed gold ring round the Core.
    - `event_banner_core_flux_stage5`: "Wave 3 · CORE FLUX".
    - In all of them the HUD is clear and the marks are uncovered.
  - Natural rolls (chance 0.15 at Heat 0): Stage 4 waves 4-6 rolled none, so 0 of 3. No `not started` line. E1's start-window
    point stays open for the owner.
  - Tests: `ArenaEventRollTests` 10/10. `EveryStageHasItsEvent` now checks all five stages; new
    `PullStopsShortOfWhatIsInTheWay`. Full run `285 passed, 0 failed, 1 skipped`.
- **Not checked:**
  - **The Core factor in play:** `coreHitsEased=0`, because no enemy hit the Core during the event.
  - A pull into a wall corner: only 3 pulls happened, none near a wall.
  - Players are never pulled; the spec pulls enemies only.
  - Online; the cue unheard.
- **G must check online** (`online event god 4` with a player-build client, `-netautoready -netautofire -netshots`):
  1. Both logs roll `whiteout` / `core_flux` in the same wave, and the client shows the banner.
  2. The client's shots show the frost rings (Stage 4) and the Core Flux ring (Stage 5).
  3. The host logs `[Net] whiteout slowed <client> (online)` every 2.5 s, and the client's player is slowed.
  4. Client enemies show the Freeze tint (NetEnemy has no removal; E1's known cosmetic shortcut).
  5. Pulled enemies move on the client without crossing walls, and `[Net] MISMATCH` stays at 0.
  6. The client's Core bar matches the host's during Core Flux.
  7. Stage 1 with a fresh client profile against a host that has cleared a stage (E1's `HasClearedAnyStage` shortcut).

### G — 2026-12-16

- **Runs** (player-build client `-netjoin 127.0.0.1 -netautoready -netautofire -netgod -netshots`, own `-saveroot` and
  `-logFile`, started from `Builds/Windows`, no `steam_appid.txt`): `steam event online tough god 4` (client: a copy of
  Profile_02; won, 885 s) and `steam event online newarms god 1` (client: a fresh profile; stopped after Stage 4 wave 3).
  `fast` was left out: only the host would run faster, and the client would play at normal speed. `steam` was kept because
  it lifts the 420 s cap. Both copies logged 0 exceptions. The client's follower line showed `mismatches=0` on all 317 lines.
- **Fixed: the event roll online.** Before the fix, each copy rolled the event itself. A fresh client therefore rolled
  `chance=0.00` in Stage 1 and showed no banner, while the host played the event (E1's `HasClearedAnyStage`
  shortcut). The Editor's `event` force also stayed on the host. Now the host writes the wave of its announced event
  into `NetAvatar._runEventWave`. That value goes out in `SetRunState`, so it arrives in the same delta message as the
  wave. `ArenaEventRuntime.BeginWave` on a follower takes it, checking stage, wave and round, and logs `(host's)`. The
  shortcut comment in `WaveManager` is gone.
  - Single-model self-review only (nested reviewer not available to this agent; cross-model skipped, non-interactive).
- **Test aids:**
  - `SlowRpc` logs `[Net] the host slowed this player` and adds `(netgod: ignored)` when the client runs with `-netgod`.
  - The follower line adds `freezesDrawn=`.
  - An announced event moves the follower's next line and shot to 0.5 s into the wave, so the client's shot catches
    the 1.85 s banner.
- **E2 checklist:**
  1. Passed after the fix. Both logs show the same roll for every wave. Client banner shots: "Wave 3 · SLAG SPILL"
     (fresh profile), "CONTAINMENT BREACH", "SCRAP RAIN" and "WHITEOUT".
  2. Passed. Client shots show both frost rings (Stage 4, layout 1) and the dashed Core Flux ring. On the mirrored
     layout 2, the second ring lay outside the client's camera.
  3. Partly passed. The host logs `whiteout slowed Profile 2 (online)` 5 times per event, and the client logs
     5 `slowed this player`. The slow itself is not reachable with `-netgod`, because `ApplyStatusEffect` returns
     under god mode by design.
  4. Passed. `freezesDrawn` rose from 29 to 61 during the 12 s of Whiteout, against 1-2 per 5 s otherwise. A Freeze
     shows as the status burst; Freeze has no sprite tint on the host either (only Frost Lock tints).
  5. Passed as far as the logs go: `pulls=6 pullUnits=4.6 blocked=1`, `stuckBursts+0`, 0 mismatches. A pull next to
     a wall was not seen by eye.
  6. Passed, but without load: both bars stayed at 100 %, because no hit reached the Core during Core Flux
     (`coreHitsEased=0`).
  7. Fixed (see above).
- **Other packages:**
  - **A:** the client's follower line matched the host's `[Arena]` line on every stage. `mirrored=True` on stage 4
    (run 1) and stages 1-2 (run 2); `False` on stages 5, 3 and 4. 0 mismatches.
  - **B:** the client logged `[Vfx] phase`, `boss_death` and `stage_change` at the host's positions for all five
    bosses. Enrage was not reached: the bosses died in 10-60 s even with `tough`.
  - **D:** the boss proxy count rose to boss + 3 (Stage 4 and 5). The client shots show helpers next to the bosses
    of Stage 1 and Stage 5.
  - **C2:** the host's Glaive blades are drawn round the host in the client shots. Their return to the throw point
    cannot be seen in a still.
  - **C3:** the client draws the host's red armed mines, at most six in one shot.
  - **E1:** the client shots show the four slag pools, three Breach circles, and a Scrap Rain disc with a crate.
- **Open:**
  - One client shot (`180451`, Stage 3) shows a blue disc cut off along a vertical edge, beside a mine burst. The
    cause is unknown; it is not in the next shot.
  - The empty attack name in `[Boss]  hit Profile 2 (online)` (an older log line) was not changed.
- **Files changed:** `NetAvatar.cs`, `NetSession.cs`, `NetEnemy.cs`, `WaveManager.cs` and `ArenaEventRuntime.cs`.
  Two `windows` builds, with `UnityConnectSettings.asset` reverted after each. Tests: full run
  `285 passed, 0 failed, 1 skipped`, the same as the baseline.

### T — 2026-12-16 (tuning, owner's three answers of §5)

- **Glaive:** new `ProjectileData._hitsAtDrawnSize` (default off; on only for `Projectile_PlayerGlaive`). `CombatProjectile.LaunchAs`
  then sizes the collider to the drawn radius, as it already did for hostile shots and mines: 0.35 world instead of ~0.024.
  Speed 9 → 12.5, so the reach is 12.5 × 0.6 = 7.5 m (was 5.4; Spread 8.6, Arc Caster 7, Launcher 6.8). Lifetime, turn and
  catch radius unchanged.
- **Mine Layer:** fire interval 0.8 → 2.2 s, reload 2.0 → 2.5 s, lifetime 12 → 16 s, damage 4.5 → 10. Cap stays 6, so mines hold
  no more projectile slots than before. One base magazine now takes 5 × 2.2 + 2.5 = 13.5 s for 6 mines (was 6 s), so a mine
  lies ~13.5 s before the cap pops it. Nominal damage per second 4.5 → 4.4. With Profile 2's skills (magazine 13 instead of 6) the
  cycle is 12 × 2.2 + 2.5 = 28.9 s for 13 mines, ~13 s each (C3: 11.6 s for 13, ~5.4 s each). That figure comes from the formula;
  no line measures a mine's life.
- **Events:** `_startWindowMin/Max` 8 / 15 → 3 / 6 on all five `ArenaEvent_*.asset` and the field defaults. `ArenaEventRules` and the roll
  are unchanged (`ArenaEventRollTests` pass; its own `StartDelay` checks use literal 8 / 15 bounds).
- **Online:** nothing new. The flag is on the shared asset; damage is the host's (`LaunchForRemotePlayer` uses the same data), and a
  drawn blade on a client hits nothing (pierce 99, `_drawnOnly`).
- **Proof** (Profile 2, from MainMenu, 0 exceptions):
  - `fast steam newarms god 1` (won, 464.9 s):
    - Glaive: `hits=495 dmg=11184 returns=2418 outHits=556 backHits=123`, so 0.20 hits per throw (C2 104 / 2187 = 0.048).
      Two copies from Stage 2 on (`glaivex2(+3)=Twinned`, it replaced the Arc Caster), so the per-throw rate is the fair number.
    - Mine Layer: `hits=18 dmg=1098 mineBursts=746 touch=6 expired=138 capped=602 laid=753` (C3: 5 hits, 166 dmg, 1701 of 1909
      capped = 89 %; now 602 of 746 = 81 %).
    - The other weapons: `weapon_rapid hits=260 dmg=3944` (C2 3974), `weapon_spread hits=238 dmg=1807`, `weapon_shredder hits=763`,
      `weapon_arc_caster hits=5`, which held its slot only until Stage 2.
    - `peakProjectiles=68/60` (C3 67/60).
    - The run had no `event` token, and three natural events started 3.0-4.5 s into their waves:
      - `slag_spill` S1W4, cut after 4.5 s;
      - `scrap_rain` S3W3, 9.0 s, 6 crates;
      - `scrap_rain` S3W5, 9.6 s.
  - `fast god 1` (stopped at Stage 4): 1 of 18 waves in Stages 1-3 rolled. `[Event] start slag_spill stage=1 wave=4 after 5.5s`,
    `end ... after 11.0s` (E1: `not started ... before 8.8s`, and Scrap Rain cut after 1.1 s).
  - Tests: new `NewWeaponRuleTests.OnlyTheGlaiveHitsAtDrawnSize` checks that only the Glaive asset carries the flag, and that a
    player shot without it keeps its sprite-local radius. Full run `286 passed, 0 failed, 1 skipped`.
- **For the owner:**
  - The Glaive now deals 50 % of all weapon damage in this run: 11184 of 22578, with two copies and Twinned. Watch it in play.
  - 81 % of mines still burst by the cap, because a god-mode autopilot kites away from them. The share would only fall in a
    played run where enemies walk the floor.
  - Two Mine Layer copies share one cap of 6 (C3), which halves the time each mine lies.
- **Not checked:** a mine's actual life (no log line); online; the feel.

### H — 2026-12-16

- **Docs:** backlog (0.4.0 lines), OPEN_TOPICS ("0.4.0 by hand", the eruption decision, listening, the agents' rest),
  CLOSED_TOPICS (release entry), CLAUDE.md probe paragraph (`layoutNm`, `event`, `newarms`, the 0.4.0 log lines),
  `ReleaseNotes.json` 0.4.0 (EN + DE), `Docs/Steam/patch_notes/0.4.0.txt`. Both registers match the disk.
- **Build:** `windows 0.4.0` → `[Build] Succeeded in 28 s, 328.9 MB, 0 errors, 13 warnings`; `UnityConnectSettings.asset`
  reverted; no `steam_appid.txt` in `Builds/Windows`. Depot `Builds/Steam/heartforge_0.4.0_depot_5420921.zip`: 365 files,
  244.9 MB, `Heartforge.exe` at the top, no `.pdb`, no BurstDebugInformation folder.
- **Tests:** 286 passed, 0 failed, 1 skipped.
- **Not done:** the roadmap cards (they are not in the repository); the build was not started as a player.
