# Waves and Arena

Current as of 0.4.4 (2026-12-26).

## What it is for

A run is five stages. Each stage is six waves and a boss in one arena. Waves set the rhythm of fight, reward and building; the arena decides where enemies come from, where towers can stand and where cover is. Layout, gates and events change from run to run, so no single position is right for a whole stage. Enemies are in [Enemies.md](Enemies.md), bosses in [Bosses.md](Bosses.md), Endless and Heat in [Endless_and_Heat.md](Endless_and_Heat.md).

## Rules

### Stages

Stages follow in a fixed line (`StageProgression_VerticalSlice`); winning Stage 5 ends the run. Sizes from `ArenaLayout_StageN.asset`, Scrap factor from `StageRewardData._scrapMultiplier`.

| Stage | Name (DE) | Arena | Tower pads | Barricades | Scrap factor | Intermission |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | Foundry (Gießerei) | 24 x 15 | 6 | 1 | 1.25 | 20 s |
| 2 | Reactor Depths (Reaktortiefen) | 27 x 16.5 | 6 | 1 | 1 | 20 s |
| 3 | Salvage Fields (Schrottfelder) | 30 x 18 | 8 | 2 | 0.7 | 20 s |
| 4 | Cryo Vaults (Kryo-Gewölbe) | 27 x 21 | 8 | 2 | 0.45 | 20 s |
| 5 | Core Nexus (Kern-Nexus) | 34.5 x 21 | 10 | 3 | 0.25 | 22 s |

In co-op the arena grows x1.25 (2 players) or x1.4 (3 players), enemy counts x1.7 / x2.3 (`CoopRules`). In Endless the Scrap factor is 1.

### Wave states

`Combat` -> `Reward` -> `Intermission` -> next `Combat`, and `BossCombat` after wave 6. `Failed` and `Completed` end the run.

- **Combat.** The first enemy comes 5 s after the start. The first wave of a stage also waits for the story line on arrival.
- **Clear beat.** After the last enemy 1.2 s pass (2.5 s or more after a boss) before the card opens. In that time players take no damage. The Core can only be damaged in Combat and BossCombat.
- **Reward.** Pickups fly to the player, the wave pays 2 Scrap extra (`WaveReward_Default`), then the card choice opens.
- **Intermission.** First the shop, then time to build. The timer stands while the shop, the weapon panel or a required tower action is open. Confirm starts the next wave early.
- Player or Core at zero ends the run.

### Wave contents

Counts per burst as authored in `Wave_*` / `SpawnGroup_*`. C Chaser, G Gunner, B Bruiser, M Mortar, W Warden, Sb Saboteur, Sp Splitter. Elites are named.

| Wave | Stage 1 | Stage 2 | Stage 3 | Stage 4 | Stage 5 |
| --- | --- | --- | --- | --- | --- |
| 1 | 3C | 3C 2G | 4C 1B | 4C 3G | 5C 3G 2B |
| 2 | 3C 2G | 6G | 5C 2B | 5C 2M 2Sb | 2B 2M 2Sp |
| 3 | 2G 1B | 3G 2M | 4B 2Sb | 4G 2B 2Sp | 7C 4G 2W 2Sb |
| 4 | 4C 2B 1M | 5C 4G 2M | 6C 4G 2B, 1 Relentless B | 7C 2M 2W 2Sb | 4B 2M 2Sp, 2 Relentless B |
| 5 | 2C 1W, 1 Relentless C | 4G 2M 2W, 1 Splitshot G | 4B 2W 2Sb | 5G 2B 2M 2Sp, 2 Anchor B | 8C 6G 3B 3W, 2 Relentless B |
| 6 | 2B 2M 1W, 1 Splitshot G | 8G 2M 2B, 1 Splitshot G | 7C 5G 4B, 1 Relentless B | 8C 6G 3B 3M, 2 Anchor B | 9C 6G 3B 3M 3W, 2 Relentless B |

- **Bursts.** A wave repeats its groups in bursts (`WaveManager.ResolveBurstCount`). Waves 1-3 / 4-6: Stage 1 one / two, Stage 2 two / two, Stage 3 two / three, Stage 4 three / three, Stage 5 three / four. Endless adds one from round 3, Heat 7 adds one from Stage 3. Elites come only in the last burst.
- The next burst is called when 3 or fewer enemies are alive (it comes after the 3 s gate warning), or 12 s after the last one finished spawning.
- A wave with one burst and at least 3 enemies is split into two halves, so it also gets a gate change.
- The Endless and co-op factors apply first, then counts vary by up to 25 % per group with the same average (`_spawnCountVariance`).
- Plain Chasers arrive in packs of 3 to 5, 0.15 s apart.
- Heat 1 adds one elite wave per stage: in the first wave from wave 2 on without an elite, the first enemy of the last burst becomes one.
- No enemy appears closer than 3.5 to a player; it uses another gate instead (`WaveSpawnPlacement`).

### Gates

- Open gates per wave: Stage 1 one, Stages 2-3 two, Stage 4 two or three, Stage 5 three. No gate stays closed more than two waves in a row, Pour Line (three gates, one open) included. The plan is seeded and saved with the run.
- **Rolling gates.** With each later burst, the gate open longest closes and the one closed longest opens. A 3 s warning comes first: the gate glows and the HUD shows "West -> North". Enemies already out keep their lane.
- The intermission shows the whole order on the gates and in the HUD. In a fight each gate shows how many enemies are still to come.
- **Backdraft.** A player within 3.5 of an open gate gets a 1.2 s marker, then 2 damage, again every 2 s (`GateBackdraft`). Not in the guided run and not in boss fights.
- **Flankers.** From Stage 2, the last burst sends 3 of the wave's own Chasers (4 in Stages 4-5) from the gate farthest from the players, open or closed. They hunt the nearest player. The HUD warns "Flank: X". Waves without plain Chasers have none.
- The guided run uses the westmost gate only, layout 1, unmirrored, without rolling gates or barricades.

### Layouts

Each stage has three layouts. One is rolled per stage and run (per round in Endless), and mirrored left to right half of the time. Never top to bottom, because the Core sits low and the HUD high.

| Stage | Layouts (gates) | Landmark | Feature |
| --- | --- | --- | --- |
| 1 | Kiln Hall (2), Pour Line (3), Crucible Ring (2) | Casting pit, pour line, crucible | **Forge:** towers within 1.6 set enemies on fire |
| 2 | Shaft Gallery, Coolant Loop, Containment Hall (3 each) | Reactor shaft | **Vents:** every 15 s, towers within 2.6 fire 30 % faster for 5 s |
| 3 | Scrap Mountain, Breaker Yard, Sorting Floor (3 each) | Scrap mountain | **Magnet crane:** kills by towers within 1.6 pay +1 Scrap |
| 4 | Long Vault, Ice Gallery, Frozen Spine (4 each) | Frozen column | **Frost conduits:** towers within 1.5 freeze and lock enemies for 1 s |
| 5 | Central Dais, Nexus Cross, Spire Ring (4 each) | Conduit spire | **Power lines:** linked pads reach 20 % further while the Core is above 50 % |

Feature numbers are constants in `StageFeatureRuntime` and grow with the co-op arena. A pad count never falls below that of an earlier stage or below the number of towers built.

- Lanes run from each gate to the Core and are drawn as faint worn paths. Pads stand beside them.
- Small cover is rolled on top. It never lies on a lane, pad, socket, gate, the Core or the landmark.
- The player starts a stage beside the Core on open floor.

### Barricades

- At a socket beside a lane, Interact raises a wall (1.7 x 0.42) that enemies must walk around. Intermission only.
- Each new barricade, the first too, costs 20 Scrap (`ArenaLayoutRuntime.BarricadeCost`). Lowering one and raising it elsewhere is free. The limit per stage is in the first table; Stages 1-2 have two sockets, the others three.
- It is refused at the limit or if it would cut a gate off from the Core.
- Barricades stop bodies and shots, and stun a charging Bruiser. They are saved with the run.

### Arena events

One per stage (`ArenaEvent_*.asset`). The chance is 30 % per wave, half of that on Heat 0 outside Endless. The event starts 3 to 6 s into the wave. The wave banner names it; every effect is marked before it lands. There is no setting to turn events off.

Never in waves 1-2, elite or boss waves, two waves in a row, the guided run, or Stage 1 until the profile has cleared any stage.

| Event (DE) | Lasts | Effect |
| --- | --- | --- |
| Slag Spill (Schlackefluss) | 12 s after a 2 s warning | 3 or 4 pools of radius 1.2: 2 damage and Burn every 0.5 s; enemies burn too |
| Containment Breach (Eindämmungsbruch) | 10 s | Towers fire 40 % faster. Every 2 s three circles (radius 1.4, 1.2 s warning) deal 3 to players and enemies |
| Scrap Rain (Schrottregen) | 10 s | 6 crates (radius 1, 1.2 s warning) deal 4. Each is cover and pays 6 Scrap after 3 player hits |
| Whiteout | 12 s | Every 2.5 s all players and enemies freeze. Frost conduits reach twice as far |
| Core Flux (Kernfluss) | 12 s | The Core takes half damage. Every 2 s enemies within 4 are pulled 1 closer to it |

Event spots stay 2.5 from the Core, off the pads and away from gates. An event ends with its wave.

### Salvage Cache

- Chance per wave 60 % in Stage 1, +10 points per stage, at most 90 %. Not in boss waves (`ArenaObjective_SalvageCache`).
- It appears when half of the wave's enemies have spawned, all bursts and extra co-op and Endless enemies counted, at least 10 from every living player (else at the farthest free spot) and never within 3.5 of a gate. It stays about as long as the walk there needs (x1.6 + 4 s, at least 6 s).
- Walking over it (radius 0.75) claims it. It pays 40 % of the Scrap of the wave's enemies, all of them counted, into the wallet, and the player who claimed it fires about 35 % faster for 20 s.
- Any player can claim it, an online friend too. An unclaimed cache is lost.

### Online

The host decides layout, mirroring, gates, events, crates, barricades and the cache. Clients get the shared seed and draw the host's marks. See [Coop.md](Coop.md).

## Where it lives

- `Assets/Scripts/Gameplay/Waves/WaveManager.cs` - state machine, bursts, rewards, stage change. `WaveSpawnPlacement.cs` - where something spawns.
- `StageData`, `WaveData`, `SpawnGroupData`, `WaveModifierData`, `StageRewardData`, `StageThemeData` (same folder) - asset types.
- `GateBackdraft.cs`; `Assets/Scripts/Gameplay/Shared/SpawnGateVisuals.cs` - gate glow and counters.
- `ArenaEventRules.cs` (when), `ArenaEventRuntime.cs` (what), `ArenaEventCrate.cs`.
- `Assets/Scripts/Gameplay/Shared/ArenaLayoutRuntime.cs` - active layout, gates, floor rule, pads. `ArenaLayoutVariant.cs`, `LaneGraph.cs` - its data.
- `StageArenaArtPresenter.cs` (+ `.Layout.cs`) - draws floor, walls, landmark, lanes and cover. `StageFeatureRuntime.cs`, `BarricadeSockets.cs`.
- `ArenaObjectiveService` - Salvage Cache.
- `Assets/ScriptableObjects/Gameplay/Waves/` and `Arena/` - stages, waves, layouts, events, cache.
- `Tools/build_arena_layouts.py` - writes and checks the fifteen layouts.
- Tests: `WaveBurstTests`, `RollingGateTests`, `ArenaLayoutTests`, `ArenaLayoutMirrorTests`, `ArenaEventRollTests`, `ArenaFloorRuleTests`, `ArenaObjectiveClaimTests`, `ClearBeatTests`.

## Decisions

- 2026-07-28: Six waves and one boss per stage, no branches. Intermission 20 s, can be ended early.
- 2026-11-22: Three authored layouts per stage instead of random mazes. A run must feel different, but every layout has to be checked.
- 2026-11-22: Gate plan, barricades and pads beside lanes. Free tower placement and buying extra pads were rejected; the game keeps fixed pads.
- 2026-12-09: Mirror layouts left to right half of the time. Twice the variety without new layouts.
- 2026-12-09: One arena event per stage that helps and hurts, none in the first waves.
- 2026-12-15: Whiteout uses the normal Freeze on everyone. Freeze cards profit from it, and the player pays the same price.
- 2026-12-17: A short beat between the end of a wave and its card, so the end of the wave can be seen.
- 2026-12-21: Whoever reaches the cache first gets its buff.
- 2026-12-26: Against camping at a gate: rolling gates, backdraft, flankers and a cache far away, all four together.
- 2026-12-26: The game stays 2D, top-down. 3D is closed: nearly all art would have to be made again.

## Limits and traps

- A wave ends only when every enemy is dead. An enemy outside the walls hangs the run; stuck recovery in [Enemies.md](Enemies.md) exists for this.
- Layouts are generated data. Change `Tools/build_arena_layouts.py`, not the asset. The tool draws the as-built pictures into `Docs/Specs/img`.
- The mirrored landmark is flipped by a negative x scale, not by `flipX`; `flipX` would leave the collider unmirrored.
- The landmark blocks along the outline of its art. The outline is one ray per angle, so hollow or C-shaped art would block wrongly.
- Without the landmark outline, the floor rule moved players across the landmark.
- `ArenaEventRules` uses its own random generator. The roll must depend on the seed only, or online copies disagree.
- Marks and crates must keep their `BossMark` / `BossJunkCrate` names, or online friends do not see them.
- The last enemy can die from an event's own hit. That ends the wave inside the event's code, so read the event data before dealing damage.
- Loading a canvas scene or destroying an object takes effect at the end of the frame; stage rebuilds must rename the old root first.
- Stage features are still drawn as simple glowing discs. There is no art for them.
- Balance of gate change, backdraft, flankers and cache distance has not been judged in a real play session yet.
