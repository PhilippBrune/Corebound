# Towers and map - three layouts per stage, a gate plan and barricades, 2026-11-17 (reworked 2026-11-22)

**Owner requests:**
- Playtest 2026-11-17: *"Konzept für Türme und Karte im Einklang - machtlos, wenn ein Schuss auf den
  Kern geht; Türme wirken dahin geschmissen; die Karten sind nicht einzigartig."* Decided in Q29 and
  Q48-Q53.
- Playtest 2026-11-18, on the first version of this spec: *the maps look static and rectangular, and
  nothing strategic makes one run feel different from the next.* Decided in Q5 (A, B, C), Q6 and
  Q15-Q18; the owner accepted every recommendation on 2026-11-22.

**Status:** **built 2026-11-22** (owner: "implement as it is; for the open topics make
recommendations"). Section 6 holds the recommendations, section 7 what landed and where it differs.
The body-blocking part ("powerless when a shot goes for the Core") was built with Q28.

Evidence (fact pass, 2026-11-17): `TowerService` (slots from `StageArenaLayoutData.BuildableZones`,
build only in Intermission), `TowerSlotTrait` (rolled per run), `StageArenaArtPresenter`
(`ResolveCorePosition`: a random open cell >= 4.5 from every gate; maze and Core from one random),
`EnemyRuntimeController` (straight line to the target, 0.9-unit sidestep), `Tower_*.asset` (ranges),
`StageData._spawnPoints` (gates), `WaveManager` (every gate spawns in every wave).

---

## 1 · What is there

| Stage | Arena | Gates | Slots | Core | Map mechanic |
| --- | --- | --- | --- | --- | --- |
| 1 Foundry | 16 x 10 rectangle, maze | 2 | 4 | rolled per load | none |
| 2 Reactor Depths | 18 x 11 rectangle, corridors | 2 | 4 | rolled | none |
| 3 Salvage Fields | 20 x 12 rectangle, open field | 3 | 5 | rolled | none |
| 4 Cryo Vaults | 17 x 13 rectangle, perimeter | 2 | 4 | rolled | none |
| 5 Core Nexus | 22 x 12 rectangle, corridors | 4 | 6 | rolled | none |

Every arena is a rectangle filled with a random maze. Every gate spawns in every wave, enemies walk
straight at the Core, and towers reach 6-7 units, so a tower covers most of the arena from wherever
it stands. A run differs from the last only in its maze, and the maze makes no decision for you.

## 2 · The design

Three things change what a run is like: **where** you fight (the layout), **where they come from**
(the gate plan) and **which way they walk** (the barricades). The first version's pads, ranges and
stage features make the answer to those three a placement decision.

1. **Three layouts per stage, one rolled per run** (Q17). Each is built by hand: its own outline,
   gates, Core place, chokepoints, forks, pads and sockets - fifteen in all. The roll is per run and
   stage; a saved run keeps its layouts. Endless rolls again every round.
2. **Irregular arenas around a landmark** (Q6). Slanted and notched walls instead of a rectangle,
   and one landmark in the arena that blocks movement and that everyone walks around: a casting pit
   in the Foundry, a reactor shaft in Reactor Depths, a scrap mountain in the Salvage Fields, a
   frozen column in the Cryo Vaults, a conduit spire in the Core Nexus. Chokepoints come from that
   shape, not from grey blocks. Small cover is still rolled on top and never lands on a lane.
3. **Lanes become a small network** (Q16, from Q49). Each layout has waypoints with 2-3 forks. An
   enemy takes the shortest open way from its gate to the Core; an enemy the player hits or comes
   close to leaves it and fights as today. Bosses keep their own movement.
4. **The gate plan** (Q18). Not every gate is open in every wave. Stage 1 opens one gate per wave;
   Stages 2-5 open two or three of their three or four. The plan is rolled per run and shown one
   wave ahead: the intermission banner reads "Next wave: West + North", and the open gates glow.
   The boss always comes through the gate farthest from the Core.
5. **Barricades on fork sockets** (Q15). Every layout has a socket at 2-3 of its forks. Between
   waves you raise a barricade there with Interact and pay Scrap; lowering it and raising it on
   another socket costs nothing. At most 1 active barricade in Stages 1-2, 2 in Stages 3-4, 3 in
   Stage 5. Barricades cannot be destroyed. A raise that would leave a gate without any open way to
   the Core is refused with a notice. There is no free placement (Vision 7.2).

How they work together: the gate plan tells you where the next wave comes from, the barricades let
you send it past the pads you built, and the layout decides which of those choices exist. Towers
still stand for the whole stage, so a good spot has to serve more than one wave.

## 3 · Mockups

Schematic, top-down, in the game's colours. Orange: lanes; dots are forks. Cyan bars: barricade
sockets. Cyan hexagons: tower pads; amber hexagons: Core pads; the amber diamond is the Core.

![Stage 1 - three layouts](img/map2_stage1_layouts.jpg)

*Stage 1 - Foundry.* Three layouts of the same stage: Kiln Hall (two gates, a fork west of the
casting pit), Pour Line (three gates, the pour line splits the hall), Crucible Ring (two gates, the
Core tucked behind the crucible). The Forge (the stage feature) is in each of them.

![Stages 2-5](img/map2_stages.jpg)

*Stages 2-5,* one of the three layouts each, every one shaped around its landmark.

![Gate plan](img/map2_gateplan.jpg)

*The gate plan in an intermission.* The banner names the next wave's gates; those glow, the closed
one stays dark. Enough time to move a barricade or build on the right pad.

![Barricade](img/map2_barricade.jpg)

*A barricade on a fork socket.* Left: enemies from West take the short way south of the casting pit.
Right: with the south socket raised, the same enemies walk north, past the pad beside the pit.

## 4 · Decisions

| # | Rule |
| --- | --- |
| Q5 | A (layouts), B (gate plan) and C (barricades). D (unlocking pads) not; E (stage events) can come later. |
| Q6 | Irregular outlines and one landmark per stage; new wall pieces and landmarks, placeholders first, then prompts. |
| Q15 | Barricades on fixed sockets at forks, raised for Scrap between waves, moved for free; 1 active in Stage 1 up to 3 in Stage 5; indestructible; a gate is never cut off. |
| Q16 | Waypoint networks with forks; the shortest open way; aggro on the player as today. |
| Q17 | Three hand-built layouts per stage (15); rolled per run and stage; a saved run keeps them. |
| Q18 | Stage 1: one gate per wave; later stages 2-3 of 3-4; rolled per run, announced one wave ahead; the boss uses the farthest gate. |
| Q29, Q53 | All of it, for all five stages at once. |
| Q48 | A fixed skeleton - now per layout instead of per stage (Q17 replaces "the same every run"). |
| Q50 | Ranges about a third shorter (4-5 instead of 6-7), checked with the autopilot. |
| Q51 | Two pads per lane near its chokepoint plus one or two at the Core; traits still rolled per run; a foundation per stage. |
| Q52 | One feature per stage, acting on nearby towers (forge, vents, crane, frost conduits, power lines), placed per layout. |

### Numbers (proposed here, measured before they are fixed)

| Tower | Range today | Range new | Why |
| --- | --- | --- | --- |
| Ballista | 7 | **5** | the long single-target tower keeps the longest reach |
| Sentinel | 6.5 | **4.5** | fast fire, short reach - it holds a chokepoint |
| Support | 6.5 | **4.5** | its aura reaches the neighbouring pad |
| Mortar | 6 | **5** | artillery lobs over the chokepoint |

| Stage | Gates per layout | Open per wave | Sockets | Max barricades | Feature |
| --- | --- | --- | --- | --- | --- |
| 1 Foundry | 2-3 | 1 | 2 | 1 | Forge: the tower on its pad applies Burn |
| 2 Reactor Depths | 3 | 2 | 2 | 1 | Reactor vents: pulse every 15 s, towers within 2.6 fire 30 % faster for 5 s |
| 3 Salvage Fields | 3 | 2 | 3 | 2 | Magnet crane: kills of the tower on its pad give +1 Scrap |
| 4 Cryo Vaults | 4 | 2-3 | 3 | 2 | Frost conduits: towers within 1.5 slow what they hit by 25 % for 1 s |
| 5 Core Nexus | 4 | 3 | 3 | 3 | Power lines: linked pads +20 % range while the Core is above 50 % |

- **Barricade price:** 20 Scrap for each barricade raised beyond those already standing; lowering
  refunds nothing and costs nothing, so moving one is free. Measured against the tower prices with
  the autopilot before it is fixed.
- **Gate plan roll:** from the run seed, so a Continue gives the same plan. A gate is not closed for
  more than two waves in a row, so no lane goes unused for a whole stage.
- **Wave strength:** a wave keeps its enemy count when fewer gates are open; the bursts are split
  across the open gates.

## 5 · How it would be built

1. **Layout data:** `StageArenaLayoutData` gets three `ArenaLayout` entries per stage: the outline
   (polygon), the landmark (kind, polygon, sprite), the gates, the Core place, waypoint nodes and
   edges, sockets (an edge and a point on it), pads, Core pads and the feature's place. Authored in
   the five `ArenaLayout_StageN` assets; the dead `_towerSlotPositions` in the stage assets go.
2. **Run save:** `RunSaveData` gets the layout index per stage, the gate plan seed and the raised
   sockets of the current stage (appended fields). Endless rolls the layouts again per round.
3. **Arena:** `StageArenaArtPresenter` draws the outline from the stage's wall pieces (straight,
   45-degree, notch, corner), clips the floor to it and builds one `PolygonCollider2D` for the walls
   and one for the landmark. The maze carver keeps its rolled small cover, checked against a capsule
   around every lane edge. `ResolveCorePosition` reads the layout.
4. **Movement:** `EnemyRuntimeController` asks a small `LaneGraph` for the shortest open path from its
   gate's node to the Core (Dijkstra over at most a dozen nodes, cached per barricade state - it only
   changes between waves). Aggro and the sidestep stay as they are.
5. **Gate plan:** `WaveManager` rolls the next wave's open gates when an intermission starts and spawns
   only from those; the boss takes the farthest gate (already so since Q3). The intermission banner
   in `WaveStatePresenter` names them; a `GateMarker` on each gate glows while it is open next.
6. **Barricades:** a `BarricadeSocket` per socket with its own interact priority beside the tower
   slots (`PlayerInteractionPriorityResolver`), a `BarricadeService` that counts, charges Scrap
   through the wallet and refuses a raise that would cut a gate off (a reachability check on the lane
   graph). Raised only in an intermission, like a tower.
7. **Pads, ranges, features:** as in the first version - `TowerService` builds on the layout's pads,
   the four `Tower_*.asset` ranges change, one `StageFeature` per kind uses the existing hooks (status
   on hit, fire interval, Scrap on kill, range).
8. **Tutorial:** Stage 1 layout A, the West gate only, the sockets hidden - the guided run teaches
   towers first.
9. **Art:** placeholders cut from the existing stage sets first, then prompts in
   `GRAPHICS_ASSET_PROMPTS.md`: Assets 133-137 the five pad foundations (already planned), 138-142
   the five landmarks, 143-147 the wall pieces per stage, 148 the barricade (raised and lowered) with
   its socket. (128-132 are the 21:9 side panels.)
10. **Autopilot:** a `towers` probe that photographs all fifteen layouts with lanes, pads and
    sockets drawn, logs the path length per gate with and without each barricade, tries a raise that
    would cut a gate off (it must be refused), and compares `mortal` runs per stage before and after.
11. **Docs:** `Specs/Towers.md`, `Specs/Stages.md`, Slice 15 and `TOWERS_AND_MAP_2026-10-22.md` get a
    line each that this replaces their placement rules.

## 6 · Open - with recommendations

- **Barricade price (20 Scrap, moving free) and "a gate is never closed more than two waves in a row"** -
  *recommendation:* keep both as built and read them off a played session; the autopilot cannot judge
  whether a barricade is worth 20 Scrap, only that the rules hold (section 7).
- **Real lane lengths around the walls** - *done:* the lanes are authored as polylines that bend
  around the walls and landmarks, and `Tools/build_arena_layouts.py` refuses a lane that leaves the
  walls or touches a landmark; the autopilot logs each gate's lane length (`LAYOUT` line).
- **The Salvage Cache spot** - *done:* arena objectives use the layout's open floor, which keeps clear
  of lanes, pads, sockets, the landmark and the Core.
- **Whether the gate plan surprises enough while towers stand all stage** - *recommendation:* play two
  runs on Stage 2-3 before changing anything; if it does not, the next dial is to roll the plan per
  wave from two gates on Stage 1 too, not a new system.

## 7 · As built (2026-11-22)

![The fifteen layouts as built - Stage 1](img/map2_as_built_stage1.jpg)

`map2_as_built_stage2.jpg` ... `stage5.jpg` show the other twelve.

- **Data:** `ArenaLayoutVariant` (outline, landmark, lane nodes and edges, gates, Core node, sockets,
  pads in priority order, Core pads, feature places) - three per stage in `ArenaLayout_StageN.asset`,
  written by **`Tools/build_arena_layouts.py`**. The script holds the fifteen layouts in the mockups'
  coordinates, places the pads and feature spots by rule (off the lanes, inside the walls, clear of the
  landmark), checks every layout (lanes inside, every gate reaches the Core, no single socket cuts a
  gate, ten pads) and draws `img/map2_as_built_stageN.jpg`. Stage 4 is now 18 x 14 and Stage 5 23 x 14.
- **Runtime:** `ArenaLayoutRuntime` - the layout of the current stage (rolled per run and stage, per
  round in Endless; kept in the run save with the gate plan's seed and the barricades), the gate plan,
  the lanes (`LaneGraph`, Dijkstra), the barricade rules and the pads. Arena, towers and spawns each
  call `EnsureFor(stage)`; whichever Awake runs first activates it.
- **Arena:** `StageArenaArtPresenter` (partial `.Layout.cs`): the floor masked to the outline, the
  outside darkened, the stage's wall strip tiled along every edge with one edge collider, the landmark
  as a filled polygon with its collider, the lanes as faint worn strips, small cover rolled off lanes,
  pads and sockets; the gates turned toward their lanes; the Core at the layout's place.
- **Lanes:** `EnemyRuntimeController.SetLanePath` - an enemy heading for the Core walks its gate's
  lane waypoint by waypoint; past the last one, or while it fights the player, it behaves as before.
  Bosses keep their movement.
- **Gate plan:** `WaveManager` begins each wave with its open gates; spawn groups take turns on them,
  each spawn a step inside the gate along its lane. Through the intermission the HUD's wave line reads
  **"Next wave: West + North"** and those gates glow. The boss lands a step inside the gate farthest
  from the Core.
- **Barricades:** `BarricadeSockets` - two glowing posts per socket; between waves, standing at one
  shows "E Raise barricade · 20 Scrap · 0/1" (or "Lower (free)", "All barricades stand", "A gate would
  have no way left"); a raised barricade is a solid slab across the lane and closes that edge. Interact
  priority `Barricade` sits below the tower slot, so a press on a pad still builds.
- **Pads:** the layout's Core pads plus its first lane pads; **a stage never offers fewer slots than
  the stage before nor than the towers built** - the count is kept in the run save, so Endless
  Stage 5 -> Stage 1 keeps all ten, and a Continue keeps it too (owner, 2026-11-22).
- **Ranges:** Ballista 5, Sentinel 4.5, Support 4.5, Mortar 5.
- **Features:** `StageFeatureRuntime` - Forge (Burn), Reactor vents (pulse every 15 s, +30 % fire
  rate for 5 s within 2.6), Magnet crane (+1 Scrap per kill, paid by `WaveManager`), Frost conduits,
  Power lines (+20 % range on four linked pads while the Core is above half). Placeholders: a glowing
  disc in the feature's colour, power lines as thin strips from the Core.
- **Tutorial:** layout 1, only the westmost gate, no sockets.
- **Art:** prompts as Assets 138-142 (landmarks), 143-147 (wall pieces), 148 (barricade); 133-137 (pad
  foundations) were already there.
- **Tests:** `ArenaLayoutTests` (the lane graph; every layout as Unity loads it). **Autopilot:** `layoutN`
  plays layout N of every stage, and at the first intermission raises a barricade and tries a second
  (`LAYOUT` / `BARRICADE` lines).

**Deviations:** the Frost conduits use the existing Freeze status (-40 % for 1.5 s) instead of a new
25 % / 1 s slow; the gate plan is the HUD's wave line rather than a separate banner; pads and feature
spots are placed by the script's rules rather than by hand.
