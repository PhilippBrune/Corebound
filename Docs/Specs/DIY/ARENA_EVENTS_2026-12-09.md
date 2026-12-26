# Arena events — proposal, 2026-12-09

**Roadmap 0.6:** *"Stage-Ereignisse - 'Kann später kommen' (Option E)"* (TOWERS_AND_MAP_2026-11-17 Q5).

**Owner decisions 2026-12-09:** random arena events; **one per stage, rare** (about every third wave).

Status: **proposal, refined for the build 2026-12-14** (code read, nothing compiled), planned for 0.4.0
(slice 18, packages E1-E2).

## 1. Finding (checked in code, 2026-12-09)

- TOWERS_AND_MAP Q5 took A (layouts), B (gate plan), C (barricades); E (stage events) was left for later.
- What already changes a wave: the gate plan (`ArenaLayoutRuntime`), the arena objective
  (`ArenaObjectiveService`), the stage feature (`StageFeatureRuntime`: forge, vents, crane, frost
  conduits, power lines).
- Boss signatures already have the pieces an event needs: telegraphed circles (`BossArenaMarks`), a
  falling crate (Junk Rain), a frost slow, all synced online.

## 2. Build facts (checked 2026-12-14)

### 2.1 Pieces to reuse

| Need | Existing code |
| --- | --- |
| Telegraph circles | `BossArenaMarks.Disc(parent, centre, radius, color, order)` (25), `Outline` (34), `SetAlpha` (76), `Remove` (85-101); colours `Danger`, `Frost`, `Heat`, `Reactor`, `Siphon` (16-20). A disc is named `BossMarkDisc`. |
| Online sync of marks | **Free:** `NetBossMarks` copies every child named `BossMark*`, `BossJunkCrate`, `BossShapeTelegraph` under a boss's parent or `EnemyMarks.Root` (`EnemyMarks.cs:73-84`). Parent event marks to `EnemyMarks.Root` and nothing new is needed. |
| Hurt players (local + online) | `EnemyMarks.HitPlayersWhere(GameObject source, Func<Vector2,bool> caught, float damage, StatusEffectType? status, string what)` (`EnemyMarks.cs:91-128`) |
| Slow players (local + online) | `BossSignatureRunner.SlowPlayersWhere` (`BossSignatureRunner.Players.cs:82-115`, private: `ApplyStatusEffect(Freeze)` + `NetAvatar.SlowRpc`). Move it to a static `EnemyMarks.SlowPlayersWhere(caught, what)`; the runner calls the moved copy. |
| Hurt enemies in an area | `CoreShockwave.Release(source, centre, radius, damage, impulse, sourceId)` (`CoreShockwave.cs:14-54`); it always spawns a nova ring - add `bool showRing = true` for 0.5 s ticks |
| Status on enemies | `CombatHitReceiver.ApplyStatusEffect(StatusEffectType)` (`CombatHitReceiver.cs:69`) |
| Falling crate | `BossSignatureRunner.DropCrate` (695-727: disc + outline telegraph, `SpawnSplashBurst`, `HitPlayerWithin`, crate), `CreateCrate` (730-757: `BoxCollider2D`, name `BossJunkCrate`, sorting -6, **not breakable**), `FindFreeSpot` (1181-1198) |
| Scrap drop | `WaveManager.SpawnResourcePickup(int, Vector2)` (1676-1695, private, already sends `DrawPickupRpc` online) - make it `internal` |
| Tower rate | `TowerRuntimeController.cs:189` divides the cooldown by `RunCombatEffects.ResolveTowerAuraRateMultiplier(position)` (`CombatHitEffects.cs:128-149`) - multiply an event factor in there |
| Core damage | `CombatHitReceiver.cs:325-327` applies `RunCombatEffects.CoreDamageTakenMultiplier` only when `< 1`; multiply an event factor into the same check |
| Frost conduit reach | `StageFeatureRuntime.ConduitRadius = 1.5f` (23), used at 136 (0.25 s refresh) - read through a factor |

### 2.2 Corrections to the first draft

- The objective's fire-rate buff (`ArenaObjectiveService.cs:202-208`, `ApplyTimedFireIntervalBuff`) is a
  **player weapon** buff, not a tower buff; Containment Breach uses the tower path above.
- Freeze is **×0.6 move speed for 3 s** (`StatusEffect_Freeze.asset`), not 25 %, and it also triggers the
  frozen-crit cards. See owner question in slice 18.
- Enemies set `linearVelocity` every step (`EnemyRuntimeController.cs:404, 442, 449`) and have stuck
  detection (601-670); a pull cannot be a force - it needs a position step (below).

### 2.3 Wave hooks

- `WaveManager.StartCurrentWave` (658-703): `ArenaLayoutRuntime.BeginWave` 679, objective `BeginWave` 697,
  `RaiseWaveStarted` 701. **An online client runs `StartCurrentWave` too** (it follows the host's state),
  so both roll the same event from the same seed.
- `TickCombat` (981) runs on the host only; waves end at `EndWave` calls 556, 873, 1045.
- Seed: `ArenaLayoutRuntime`'s gate-plan seed (`s_gatePlanSeed`, set from the save at 133, shared online
  through `SharedSeed`, 37) - add a public `GatePlanSeed` getter.
- Banner: `WaveStatePresenter.OnWaveStarted` (2077-2103) builds the wave banner, shown by `ShowBanner`
  (2189).
- Gates: `WaveManager.IsTutorialRun` (222); `MetaProgressionSaveData.HasClearedAnyStage` (262);
  `HeatRules.ActiveLevel` (`HeatRules.cs:15`); **Endless forces Heat 0** (`WaveManager.cs:354`); elite:
  `WaveEncounterLabelResolver.ResolveEncounterIsElite(ResolveWaveData(stage, index))` (34-54). The boss
  wave runs `StartBossEncounter`, not `StartCurrentWave`.

## 3. Proposal

### 3.1 Rule

One event per stage. It rolls per wave with **30 %** chance, never in wave 1-2 of a stage, never in an
elite wave, never in the boss wave, never twice in a row. It is **announced at wave start** (a line in the
wave banner + the warning cue), starts 3-6 s into the wave (8-15 s until slice 18 T, 2026-12-16: every naturally
rolled event in E1/E2 was cut by the wave ending) and lasts 10-15 s.

The roll is a pure function, so a resumed run and every online copy get the same answer with no state:
`ArenaEventRules.Rolls(int seed, int stage, int round, int waveIndex, bool[] blockedWaves, float chance)`
- `blockedWaves[i]` is true for elite and boss waves; "twice in a row" is `Rolls(... waveIndex - 1 ...)`
called recursively. The hash is `seed`, stage, round and wave mixed with primes into a `System.Random`.
`ArenaEventRules.StartDelay(...)` picks the 3-6 s from the same hash. Chance: `chance × 0.5` at Heat 0
**outside Endless** (A1; Endless keeps the full chance), 0 in the tutorial, 0 in Stage 1 while
`HasClearedAnyStage` is false.

### 3.2 The five events

| Stage | Event (EN / DE) | What happens | Built from |
| --- | --- | --- | --- |
| 1 | **Slag Spill / Schlackefluss** | 3-4 pools (radius 1.2) on lane points, telegraphed 2 s, then 12 s: every 0.5 s Burn on enemies inside, a hit (2 dmg + Burn) on players inside | `Disc`/`Outline` (Heat), `ApplyStatusEffect(Burn)`, `HitPlayersWhere` |
| 2 | **Containment Breach / Eindämmungsbruch** | 10 s: towers fire 40 % faster (rate factor 1.4); 3 random circles (radius 1.4) telegraphed 1.2 s pulse 3 dmg on players and enemies, repeating | tower factor, `Disc` (Reactor), `HitPlayersWhere`, `CoreShockwave.Release(showRing: false)` |
| 3 | **Scrap Rain / Schrottregen** | 6 crates over 10 s on free spots, telegraphed 1.2 s; a landing hurts players (4 dmg) and enemies within 1 unit; a landed crate breaks after 3 player hits and drops 6 Scrap; it vanishes at wave end | the `DropCrate` pattern + new `ArenaEventCrate` |
| 4 | **Whiteout / Whiteout** | 12 s: every 2.5 s Freeze on every enemy and every player (×0.6, 3 s); frost conduits reach ×2 (1.5 → 3.0) | `ApplyStatusEffect(Freeze)`, `EnemyMarks.SlowPlayersWhere(_ => true)`, conduit factor |
| 5 | **Core Flux / Kernfluss** | 12 s: Core damage ×0.5; every 2 s enemies within 4 units of the Core (not bosses) step 1 unit toward it | Core factor, `EnemyRuntimeController.Displace` |

The one new mechanic is the pull: `EnemyRuntimeController.Displace(Vector2 delta)` sets
`_rigidbody2D.position` to the new point only if `ArenaLayoutRuntime.IsOpenFloor` (`ArenaLayoutRuntime.cs:528`)
says it is floor, and resets the stuck sample (`_stuckSampleTimer`, `_stuckSeconds`, 203-206).

`ArenaEventCrate : MonoBehaviour, ICombatHitReceiver` (`ReceiveHit(GameObject, DamageContext)`): counts
`DamageSourceType.Player` hits only, then calls `WaveManager.SpawnResourcePickup` and removes itself.
`CombatProjectile` already finds `ICombatHitReceiver` on what it touches (187-188, 215-216). Name its
object `BossJunkCrate` so `NetBossMarks` draws it on clients; clients cannot hit it (their shots are
harmless locally and reach the host as the host's hits), so breaking works online through the host.

### 3.3 Data and runtime

`ArenaEventData` (ScriptableObject, `Gameplay/Waves/`): `_eventId`, `_displayName`/`_displayNameDe` (new
assets, so the German goes into each asset; the test checks it is filled),
`_kind` (`ArenaEventKind { None = 0, SlagSpill = 1, ContainmentBreach = 2, ScrapRain = 3, Whiteout = 4,
CoreFlux = 5 }`, append-only), `_chance` (0.3), `_startWindowMin/Max` (3 / 6; 8 / 15 until 2026-12-16), `_durationSeconds`,
`_count`, `_radius`, `_damage`, `_intervalSeconds`, `_telegraphSeconds`, `_strength` (rate / slow / pull /
Core factor), `_scrapPerCrate`, `_warningCue` (`AudioCueData`). Five assets `ArenaEvent_*.asset`; each
`Stage_0N.asset` gets `_arenaEvent`.

`ArenaEventRuntime` (static, like `ArenaLayoutRuntime`): `BeginWave(WaveManager, StageData, waveIndex)`
called before `RaiseWaveStarted` (701) on every copy - sets `Announced` (the data or null), plays the
warning cue; `Tick(dt)` from `TickCombat` (host only) runs Idle → Telegraph → Active → Ended; `EndWave()`
from the three `EndWave` calls clears marks, crates and factors; also cleared on stage change and run end.
Factors are static floats read by the three hooks: `TowerRateFactor`, `CoreDamageFactor`,
`ConduitReachFactor` (all 1 when idle). `WaveStatePresenter.OnWaveStarted` appends
`ArenaEventRuntime.Announced` 's name to the banner text.

Online: the host decides damage, drops, the pull and the Core factor; marks and crates sync through
`NetBossMarks`, slows through `SlowRpc`; the banner and cue come from each copy's own `BeginWave`.
Endless: the same events, `round` in the hash.

Logs: `[Event] start <id> stage=N wave=M` and `[Event] end <id> hits=H enemyHits=E drops=D pulls=P`.

## 4. Decisions

| # | Question | Answer |
| --- | --- | --- |
| A1 | Can the player switch events off? | **No** setting; Heat 0 halves the chance outside Endless (Endless runs at Heat 0 by force) |
| A2 | Achievement for surviving each event | Later, with the next achievement batch |

## 5. Test

Edit Mode, `Assets/Editor/Tests/ArenaEventRollTests.cs`:

- `NeverInTheFirstTwoWaves`
- `NeverInEliteOrBossWaves`
- `NeverTwiceInARow`
- `ChanceHoldsOverManySeeds` (30 % ± 3 over 10,000 seeds, with the blocks counted out)
- `HeatZeroHalvesOutsideEndless`
- `TutorialAndFirstRunStageOneRollNothing`
- `SameSeedSameRoll` (resume and online)
- `EveryStageHasItsEvent` (five `Stage_0N` assets, kinds 1-5 in order, German name filled)

Autopilot: a new token `event` after `towers` and before `heatN` forces the stage's event in wave 3
(`ArenaEventRuntime.DebugForceWave = 3`): `steam layout2 event god 3` per stage 1-5; `event mortal 2` for
the player's side. Proof: the `[Event] start/end` lines, an `EVENT <id> hits= enemyHits= drops= pulls=`
line in the SUMMARY, and the shot `event_<id>_stageN` 0.5 s after the start. Online: `online event god 2`
with a player-build client (`-netautoready -netautofire -netshots`): marks and crates in the client's
follower shots.

## 6. Build order

E1: data, roll, banner line, tests, Slag Spill, Containment Breach, Whiteout (all on existing pieces).
E2: Scrap Rain (crate), Core Flux (pull), the online check.

## 7. Files

New `ArenaEventKind.cs`, `ArenaEventData.cs`, `ArenaEventRules.cs`, `ArenaEventRuntime.cs`,
`ArenaEventCrate.cs`, five `ArenaEvent_*.asset` (+ `.meta`), `ArenaEventRollTests.cs`. Edited:
`StageData.cs` + `Stage_01..05.asset`, `WaveManager.cs` (`BeginWave` call, `EndWave` calls,
`SpawnResourcePickup` internal), `WaveStatePresenter.cs`, `ArenaLayoutRuntime.cs` (`GatePlanSeed`),
`EnemyMarks.cs` (+`SlowPlayersWhere`), `BossSignatureRunner.Players.cs` (call the moved method),
`CoreShockwave.cs` (`showRing`), `CombatHitEffects.cs`, `CombatHitReceiver.cs`, `StageFeatureRuntime.cs`,
`EnemyRuntimeController.cs` (`Displace`), `DebugAutopilot.cs`.
