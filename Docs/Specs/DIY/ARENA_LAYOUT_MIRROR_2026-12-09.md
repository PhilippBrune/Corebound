# Mirrored arena layouts — proposal, 2026-12-09

**Roadmap 0.6:** *"Arena-Geometrie je Stage ausbauen - Labyrinth-Erzeugung ist noch auf Stage 1
zugeschnitten"* (Specs/Stages.md).

**Owner decision 2026-12-09:** close the card, correct Stages.md, and roll every layout mirrored as well
(30 variants instead of 15, no new art).

Status: **proposal, refined for the build 2026-12-14** (code read, nothing compiled), planned for 0.4.0
(slice 18, package A).

## 1. Finding (checked in code, 2026-12-09)

The roadmap card is out of date. Stages.md still describes the state of 2026-09-14
(`Docs/Specs/Stages.md:77`, "Asymmetrische Maps").

- Since TOWERS_AND_MAP (reworked 2026-11-22) every stage has **three hand-built layouts**
  (`ArenaLayoutVariant` in `ArenaLayout_StageN.asset`, written by `Tools/build_arena_layouts.py`):
  outline polygon, landmark, lane network with gates and Core, barricade sockets, pads, feature place.
- `StageArenaArtPresenter.TryBuildLayoutArena` draws a stage from its rolled layout. The maze path
  (`StageArenaMazeGenerator`) is only the fallback for a stage without layouts - none today.
- `ArenaLayoutRuntime.Activate` rolls the layout per run and stage, stores `RunSaveData.ArenaLayoutIndex`,
  and online every copy rolls the same one from `SharedSeed`.

So the geometry *is* per stage. What a player can still learn by heart is the 3 layouts of a stage.

## 2. Build facts (checked in code, 2026-12-14)

### 2.1 Every coordinate in `ArenaLayoutVariant` (`Gameplay/Shared/ArenaLayoutVariant.cs`)

| Field (line) | Holds | Mirror |
| --- | --- | --- |
| `_outline` (18) | wall polygon, arena-local | negate x, reverse order |
| `_landmark` (22) | landmark polygon | negate x, reverse order |
| `_nodes` (27) | lane nodes (gates, forks, Core) | negate x, order kept |
| `_edges`, `_gateNodes`, `_coreNode` (28-30) | node indices | unchanged |
| `_socketEdges`, `_socketAlong` (33-34) | edge index + share from the edge's first node | unchanged (edge direction follows the nodes) |
| `_pads`, `_corePads` (38, 40) | tower pads | negate x |
| `_featurePositions` (44) | forge / vents / crane / conduits / power-line pads | negate x |
| `_landmarkName`, `_landmarkTint`, `_name`, `_basePadCount` | no coordinates | unchanged |

Nothing else holds a position. `Scaled(float)` (48-58) already copies through `MemberwiseClone` and
rewrites exactly these six arrays - `Mirrored()` copies that shape (a `Mirror(Vector2[], bool reverse)`
helper beside `Scale`).

Derived values stay right without extra work: `CorePosition` (90), `GatePosition` (94),
`SocketPosition` (100-104) read the mirrored nodes. `SocketAcross` (107-112) flips its sign under a
mirror; a barricade is drawn as a symmetric bar rotated to that angle (`BarricadeSockets.cs:234`), so the
sign does not show. `DirectionName` (123-135) reads the position, so a mirrored west gate is announced
"East" with no change.

### 2.2 Does anything read `StageData` spawn points while a layout is active? **No.**

Every `StageData.SpawnPoints` reader has a layout branch first:
`WaveSpawnPlacement.ResolveGateForGroup` (`WaveSpawnPlacement.cs:67-73`), `CollectNearestGateIndex`
(158-176), `ResolveEnemySpawnPosition` (213-235, 260-265), `ResolveBossHelperSpawnPosition` (304-309),
`ResolveBossSpawnPosition` (324-345); `StageArenaArtPresenter.cs:705-713` (gate art) and 908-911 (Core).
The proposal's open point "spawn points in StageData" is closed: nothing to mirror there.

### 2.3 Winding: what it is used for

- Outline mask (`StageArenaArtPresenter.Layout.cs:63-100`) and landmark block (173-239) test pixels with
  `ArenaLayoutVariant.Contains` (137-154), an even-odd test: **winding-independent**.
- Colliders: `EdgeCollider2D` on the walls (164-170), `PolygonCollider2D` on the landmark (228-239):
  **winding-independent**.
- Wall pieces: `CreateLayoutWalls` (127-171) computes `clockwise = SignedArea(outline) < 0` (131) and
  picks the band rotation from it (143-145), so the painted "outer side up" faces out **for either
  winding**.

Correction to the first draft: nothing *requires* one winding. Reversing both polygons is still
specified, because it keeps a mirrored layout identical in winding to its source (the test can compare
the sign) and costs one loop.

### 2.4 Sprites: flipX or mirrored geometry

- Floor tiles, outline mask, landmark block, lanes, walls: built from the polygons at runtime - mirrored
  geometry is all they need. Wall pieces are tiled along each edge; with reversed polygons the texture
  runs the other way along an edge, which does not read.
- **Landmark art** (`CreateLandmark`, 242-272): the painted sprite is stretched over the footprint and its
  *collider is traced from the sprite's alpha* (`TraceRadialOutline`, 259-272). `SpriteRenderer.flipX`
  would flip the picture but **not** that collider. Use a negative x scale on `LandmarkArt` instead:
  `artTransform.localScale = new Vector3(-sx, sy, 1)` when mirrored - it flips renderer and
  `PolygonCollider2D` together (2D colliders follow negative scale).
- Landmark shadow (offset down-right, 328) stays as it is: the light does not move with the room.
- Feature sprites (`StageFeatureRuntime`), barricades, gates: placed at mirrored positions, drawn
  upright; no flip. Check them in the shots.

### 2.5 Roll, save, online

- `ArenaLayoutRuntime.Activate` (`ArenaLayoutRuntime.cs:79-148`): saved index reused at 100-102; a fresh
  roll at 104-128: offline `Random.Range` (106) and gate seed (114); **online** (`s_activeSeed != 0`,
  i.e. `NetSession.IsRunning`) `new System.Random(SharedSeed ^ stage*7919 ^ round*104729)` (117-122)
  for index then gate seed. The mirror bit is drawn **after** both, from the same source
  (`shared.Next(2) == 1` online, `Random.value < 0.5f` offline), so existing indices and gate seeds do
  not move. Tutorial (`s_tutorial`): never mirrored - its beats and `WestmostGate` (289) assume layout 1
  as built.
- The variant is built at 140-141: `Mirrored()` first, then `Scaled(scale)` for co-op (they commute).
- `RunSaveData` (`SaveSystem/RunSaveData.cs`): fields `_arenaLayoutStage/_Round/_Index/_gatePlanSeed`
  (69-72), written only by `SetArenaLayout` (356-366), cleared in the reset (780-783), read only in
  `ArenaLayoutRuntime.cs:100-101`. Add `[SerializeField] private bool _arenaLayoutMirrored;`, a fifth
  parameter on `SetArenaLayout`, the reset line, and `ArenaLayoutMirrored` getter. Saves load through
  `JsonUtility.FromJson` (`JsonFileSaveStore.cs:104`): a missing field keeps its default `false`, so
  **no save-version bump** (`CurrentSaveFormatVersion` stays 2, line 12).
- New `public static bool Mirrored { get; private set; }` on `ArenaLayoutRuntime`, set in `Activate`.
- Online check: `NetCheck.cs:103` hashes `VariantIndex` into the mismatch string - append `Mirrored` so a
  disagreeing copy shows as `[Net] MISMATCH`. `NetSession.cs:592` (follower status line) gets
  `mirrored=`.
- Log: the `[Arena] stage N: layout K '...'` line (145-147) gets ` mirrored` when it is.

### 2.6 Autopilot token

`layoutN` is parsed in `DebugAutopilot.cs:390-400` (after `steam`, `small`, `wide`, `tutorial`,
`hints`; before `towers` 404 and `heatN` 412) into `ArenaLayoutRuntime.DebugLayoutSessionKey`, reset at
790; the forced index is applied in `ArenaLayoutRuntime.cs:107-113`. Add `DebugMirrorSessionKey`
(int: 0 roll, 1 force plain, 2 force mirrored): `layoutN` = layout N plain (keeps today's meaning for
before/after runs), `layoutNm` = layout N mirrored (`contents[7] == 'm'`, then `Substring(8)`). The
`LAYOUT '...'` line (`DebugAutopilot.cs:3348`) gets `mirrored=true|false`.

## 3. Proposal

Roll a second bit with the layout: **mirrored or not** (left-right). A mirrored layout is the same
layout with every x coordinate negated, which doubles the variety at zero art cost.

- `ArenaLayoutVariant.Mirrored()`: §2.1 table; both polygons reversed.
- `ArenaLayoutRuntime`: roll after index and gate seed (§2.5), save, `Mirrored` property, log line.
- Landmark art flipped by negative x scale (§2.4); nothing else flips.
- Autopilot `layoutNm` (§2.6); `NetCheck` and the follower line carry the bit.

Docs: Stages.md "Asymmetrische Maps" (line 77) and Open Questions get a dated correction (the 15 layouts
replaced it, 2026-11-22; mirrored since 0.4.0); the roadmap card is ticked.

## 4. Decisions

| # | Question | Recommendation |
| --- | --- | --- |
| L1 | Mirror chance | **50 %** per stage, independent of the layout roll |
| L2 | Also mirror top-bottom? | **No** - the Core sits low in several layouts and the HUD covers the top edge |
| L3 | Tutorial mirrored? | **No** - the tutorial forces layout 1 and its westmost gate |

## 5. Test

Edit Mode, new `Assets/Editor/Tests/ArenaLayoutMirrorTests.cs` (make `ArenaLayoutTests.Check` and
`CheckBorder` `internal static` to reuse them):

- `MirroredNegatesEveryCoordinate` - each array of §2.1 has `-x, y` per point (polygons in reverse).
- `MirroredKeepsGraphGatesAndSockets` - edges, gate nodes, Core node, socket edges and shares equal.
- `MirroredKeepsAreaAndWinding` - `|area|` equal, sign of the signed area equal.
- `MirroringTwiceGivesTheLayoutBack`.
- `EveryMirroredLayoutHolds` - all 15 assets, `Mirrored()` through `Check` and `CheckBorder`.
- `SharedRollKeepsIndexAndGateSeed` - extract the online roll (117-122 plus the new bit) into
  `ArenaLayoutRuntime.RollShared(seed, stage, round, count, tutorial)`; same seed, same triple; index and
  gate seed equal to the 0.3.0 two-value roll; tutorial never mirrored.

Autopilot: `steam layout2m boss 1` (and `layout1m`, `layout3m`) - walls, landmark, barricade sockets, pads
in place on all five stages (`stageN_barricade` shots), `LAYOUT ... mirrored=true`, `STUCK` counts in line
with `steam layout2 boss 1`.

## 6. Files

`ArenaLayoutVariant.cs`, `ArenaLayoutRuntime.cs`, `RunSaveData.cs`, `StageArenaArtPresenter.Layout.cs`
(landmark art scale only), `NetCheck.cs`, `NetSession.cs` (one status field), `DebugAutopilot.cs`,
`ArenaLayoutTests.cs` (two methods made internal), new `ArenaLayoutMirrorTests.cs`, `Docs/Specs/Stages.md`.
