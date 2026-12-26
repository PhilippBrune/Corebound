# Helper spawns for every boss — proposal, 2026-12-09

**Roadmap 0.6:** *"Mehr Helfer-Spawns bei allen Bossen - heute ist nur Stage 3 um Adds gebaut"*
(Vision §20.1 point 3).

**Owner decision 2026-12-09:** every boss calls helpers at each phase start, plus small reinforcement
groups about every 20 s (a new rule); Stage 3 stays the summoner with the most.

Status: **proposal, refined for the build 2026-12-14** (code and assets read, nothing compiled), planned
for 0.4.0 (slice 18, package D).

## 1. Finding (checked in code, 2026-12-09)

- `BossPhaseData._helperSpawnGroups` (`SpawnGroupData[]`) is spawned **once**, when the phase starts
  (`BossRuntimeController.SpawnPhaseHelpers`, around the boss at a random angle).
- Boss fights take about 6-9 s at Heat 0 (OPEN_TOPICS §C 1.1) and much longer with Heat or enrage
  (3 min cap → enrage). Reinforcements only matter in the longer fights - which is where they belong.

## 2. Build facts (checked 2026-12-14)

### 2.1 Spawn path

- `BossRuntimeController.Initialize` (124-158) ends with `TriggerPhase(restored)` (157), so phase 1's
  helpers spawn during the engage delay. `TriggerPhase` (342-355) spawns helpers once per phase
  (`_helperPhaseTriggered`) and raises `PhaseChanged`; the phase advance is in `OnDamageTaken` (309-329).
- `SpawnPhaseHelpers` (357-390): `_enemyPool.Get()`, placed at `transform.position +
  ResolveHelperOffset(groupIndex, spawnIndex)` (986), then `enemy.Initialize(EnemyData, EliteModifierData,
  player, core, projectile prototype, parent)`. It reads only `EnemyData`, `EliteModifierData` and
  `Count` from the group - **`_initialDelaySeconds` and `_spawnIntervalSeconds` are ignored**; everything
  arrives at once.
- `FixedUpdate` (181-264) ticks enrage at 206; `IsEnraged` 116; the `[Boss] ENRAGE` log at 276.
- `EnemyRuntimeController.IsAlive` (154) tells whether a spawned helper still lives.

### 2.2 What the ten phases carry today (`Assets/ScriptableObjects/Gameplay/Bosses/`)

| Asset | GUID | Helpers today | Signature group |
| --- | --- | --- | --- |
| `BossPhase_01` (Stage 1 P1) | 07fb7d1dffb94828bf8a2e4b40e8a5f0 | none | - |
| `BossPhase_02` (Stage 1 P2) | d7d5da097f5f49d797e88f43b414dc2c | `SpawnGroup_BossHelperAnchor` | - |
| `BossPhase_Stage2_P1` | 5bc98249516b4fe19accf0e68174040e | none | - |
| `BossPhase_Stage2_P2` | cd2f9571323541b68b35fec58b8aa193 | none | - |
| `BossPhase_Stage3_P1` | 9faea2ccb26b4a1a850b7e0a955ebe89 | none | `SpawnGroup_BossHelperAnchor` (Junk Rain) |
| `BossPhase_Stage3_P2` | 7427ff5ca56b4bb79b0dddd267fc7895 | none | - |
| `BossPhase_Stage4_P1` | d7f416d99af941f8bd5ad4f2be628a1f | none | - |
| `BossPhase_Stage4_P2` | 383d0dcc46864064a9dc828a7f911527 | none | `SpawnGroup_S4W3_Bruiser` (2 Bruisers, Flash Freeze) |
| `BossPhase_Stage5_P1` | dae692518bef46bb8468f99abfbab5ec | none | - |
| `BossPhase_Stage5_P2` | ade79511b177492db53842a1d2f57710 | none | - |

**Correction:** `SpawnGroup_BossHelperAnchor` (guid 85d095963fbe46c88ca2ce590ad99a3f) is **one Bruiser
with the `EnemyElite_Anchor` modifier**, not "4 Chasers" as the first draft said.

Enemy data GUIDs (`Gameplay/Enemies/`): Chaser 9c061785ab0041f1ba5b63011a3964d2, Ranged (Gunner)
030d7cf4ef604a11825a2663933c43e5, Support (Relay Warden) ba9032da71a140dbadcbe916f71a17f0, Bruiser
211e102329f949c7bed27392178e3990, Splitter fd6936081ff44f8a8cf3c2c1bd5448ee, Saboteur
7b715cc1e58d45beac2e5953a4dde077, AreaControl (Zone Denier / Mortar) 0e4c2df98f104b6b9c2eb88fe4f25927.
`SpawnGroupData` script GUID 00e2a1c4ce2f4891aa0a9b1355b5c013 (fields `_enemyData`, `_eliteModifierData`,
`_count`, `_initialDelaySeconds`, `_spawnIntervalSeconds`, `SpawnGroupData.cs:9-23`).

### 2.3 Scaling

- Health (Endless round, Heat, co-op) is applied inside `EnemyRuntimeController.Initialize` (239-240), so
  helpers already get it.
- Counts: waves multiply by `EndlessRules.CurrentCountMultiplier * CoopRules.CountMultiplier`
  (`WaveManager.cs:732`, 2463); **boss helpers are not multiplied at all today**. `CoopRules.CountMultiplier`
  is 1 / 1.7 / 2.3 for 1-3 players (`CoopRules.cs:27, 37`).

### 2.4 Gate placement

`WaveSpawnPlacement.cs:216-235` picks the open gate farthest from the player
(`ArenaLayoutRuntime.CurrentOpenGates` → `Variant.GatePosition` → `SpawnPointInsideGate`) inline. The boss
itself uses `PickBossGatePosition` (`WaveSpawnPlacement.cs:371`, farthest from Core and player).

### 2.5 Online and sound

- Only the host runs `BossRuntimeController`; `NetEnemyHost` proxies every host enemy by scanning
  (`NetEnemyHost.cs:26-55`), so new helpers sync with no network code.
- `BossAudioCuePlayer` plays `BossAudioCueData` clips (an `AudioClip` per moment with a volume, a
  `ProceduralToneFactory` tone when the clip is empty, `BossAudioCuePlayer.cs:111-125`) on `BossEvents`.
  There is no helper event; a client gets no boss event except defeat and enrage.

## 3. Proposal

### 3.1 Helper table

Twelve new dedicated groups, so tuning a wave never moves a boss fight:
`SpawnGroup_BossHelper_Chaser2`, `_Chaser3`, `_Chaser4`, `_Ranged2`, `_Support1`, `_Bruiser1`,
`_Bruiser2`, `_Splitter1`, `_Splitter2`, `_Saboteur1`, `_Saboteur2`, `_AreaControl1` (count = the
number; no elite modifier; delays 0).

| Boss | Phase 1 start | Phase 2 start | Reinforcement list (one group per step, rotating) |
| --- | --- | --- | --- |
| 1 Corebreaker Warden | Chaser3 | BossHelperAnchor (today) + Chaser2 | Chaser2 |
| 2 Reactor Sentinel | Ranged2 | Ranged2 + Support1 | Ranged2 |
| 3 Salvage Overseer | Chaser4 + Bruiser1 (signature stays) | Bruiser2 + Splitter2 | Chaser3, Bruiser1 |
| 4 Cryo Warden | Saboteur2 | Chaser2 (Flash Freeze group stays) | Saboteur2 |
| 5 Core Nexus Warden | AreaControl1 + Ranged2 | Bruiser1 + Splitter1 + Saboteur1 | AreaControl1, Ranged2, Bruiser1, Splitter1, Saboteur1 |

Stage 3 keeps the most: the largest phase starts plus Junk Rain's adds.

### 3.2 Reinforcement rule

New `BossPhaseData` fields: `_reinforcementGroups` (`SpawnGroupData[]`), `_reinforcementIntervalSeconds`
(default 20, 0 = off), `_reinforcementCap` (default 8). The decisions go into a static
`BossReinforcementRules` so tests need no scene:

- `ShouldSpawn(elapsedInPhase, lastSpawnAt, interval, enraged, aliveHelpers, cap)`: the interval is 12 s
  while enraged (H1); nothing while `aliveHelpers >= cap`; the timer resets at each phase start.
- `NextGroupIndex(step, count)`: rotates through the list.
- `ScaledCount(count, coopMultiplier)`: `max(1, round(count × coopMultiplier))`; used for phase-start
  helpers too. Endless adds no count factor (health already scales).

In `BossRuntimeController`: keep a `List<EnemyRuntimeController>` of everything this boss spawned (phase
start and reinforcement), count those with `IsAlive`; tick the reinforcement in `FixedUpdate` while the
boss lives and is engaged. A reinforcement spawns at
`ArenaLayoutRuntime.FarthestOpenGateSpawn(playerPosition)` - the logic of `WaveSpawnPlacement.cs:223-235`
moved into `ArenaLayoutRuntime` and called from both places - with a small spread per enemy; without an
active layout it falls back to `ResolveHelperOffset` around the boss. Phase-start helpers keep spawning
around the boss as today.

Rewards: helpers drop what their enemy drops; no extra wave XP or Scrap (as today).

### 3.3 Call sound and logs

- `BossEvents.OnBossHelpersCalled` (`Action`) raised on the host at each phase start with helpers and each
  reinforcement; `NetAvatar.BossHelpersCalledRpc()` (`SendTo.NotServer`, like `BossEnragedRpc`) raises it
  on clients.
- `BossAudioCueData` gets `_helperCallClip` + `_helperCallVolume` (+ fallback tone fields like the
  others); `BossAudioCuePlayer` plays it. The clip is the synthesized `sfx_boss_helper_call.wav`
  (STAGE_AUDIO §3), set in `BossAudioCue_Default.asset`. Throttle 2 s (two calls in one phase start).
- Runtime log lines (they prove it in every run, autopilot or not):
  `[Boss] HELPERS phase=N spawned=K` and `[Boss] REINFORCE t=<s in phase> group=<name> spawned=K alive=A`.

## 4. Decisions

| # | Question | Answer |
| --- | --- | --- |
| H1 | Reinforcements in enrage faster? | **Yes, every 12 s** |
| H2 | A banner "Reinforcements"? | **No**, the helper-call sound and the gate arrow are enough |

## 5. Test

Edit Mode, `Assets/Editor/Tests/BossReinforcementTests.cs`:

- `ReinforcementWaitsForTheInterval`
- `ReinforcementStopsAtTheCap`
- `ReinforcementComesFasterWhenEnraged`
- `ReinforcementGroupsRotate`
- `ReinforcementTimerResetsOnPhaseChange`
- `CoopScalesHelperCounts`
- `EveryBossPhaseHasAHelperGroup` (loads the ten phase assets by path; each has at least one helper group
  and at least one reinforcement group)

Autopilot: `strong3 tough mortal boss 1` (all five bosses; `tough` gives four times the health so
reinforcements come, `strong3` keeps it finite). Proof: the `[Boss] HELPERS` and `[Boss] REINFORCE` lines,
the `BOSS END ... in Ns` times against the 0.3.0 runs (expect longer, not doubled), and the `MORTAL` lines
(the player survives). Co-op: `coop3 strong3 mortal boss 1` - spawned counts ×2.3 rounded.

## 6. Files

`BossPhaseData.cs`, `BossRuntimeController.cs`, new `BossReinforcementRules.cs`, `BossEvents.cs`,
`BossAudioCueData.cs`, `BossAudioCuePlayer.cs`, `NetAvatar.cs` (one RPC), `ArenaLayoutRuntime.cs`
(`FarthestOpenGateSpawn`), `WaveSpawnPlacement.cs` (call it), the ten `BossPhase_*.asset`, twelve new
`SpawnGroup_BossHelper_*.asset` (+ `.meta`), `BossAudioCue_Default.asset`, new
`BossReinforcementTests.cs`.
