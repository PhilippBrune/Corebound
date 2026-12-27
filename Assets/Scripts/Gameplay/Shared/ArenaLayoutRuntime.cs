using System.Collections.Generic;
using Heartforge.SaveSystem;
using UnityEngine;

namespace Heartforge.Gameplay.Shared
{
    // TOWERS_AND_MAP (reworked 2026-11-22): the layout this stage is played on, and everything that
    // follows from it - which gates the next wave opens (the gate plan, Q18), the barricades standing
    // (Q15), the lanes enemies walk (Q16) and the pads towers stand on. Static, because the arena,
    // the waves, the enemies, the towers and the HUD all ask it, and there is one arena at a time.
    // The choice is kept in the run save, so a Continue keeps its layout and its gate plan.
    public static class ArenaLayoutRuntime
    {
        public const int BarricadeCost = 20;

        // Editor only: the autopilot's `layoutN` variant plays layout N (1-3) instead of rolling.
        public const string DebugLayoutSessionKey = "Heartforge.Autopilot.Layout";

        // Editor only, beside it: 0 rolls the mirror bit, 1 forces plain (`layoutN`), 2 mirrored (`layoutNm`).
        public const string DebugMirrorSessionKey = "Heartforge.Autopilot.LayoutMirror";

        private static readonly List<int> RaisedSockets = new List<int>();
        private static readonly Dictionary<int, List<int>> OpenGatesByWave = new Dictionary<int, List<int>>();
        private static readonly Dictionary<int, List<int[]>> GateOrderByWave = new Dictionary<int, List<int[]>>();
        private static readonly Dictionary<int, List<Vector2>> PathByGate = new Dictionary<int, List<Vector2>>();
        private static int s_paidBarricades;
        private static int s_gatePlanSeed;
        private static int s_currentWave = 1;
        private static int s_currentBurst;
        private static IReadOnlyList<int> s_currentOpen;
        private static bool s_tutorial;
        private static int s_padFloor;
        private static StageArenaLayoutData s_activeData;
        private static int s_activeStage = -1;
        private static int s_activeRound = -1;
        private static int s_activeSeed;

        public static event System.Action Changed;

        // COOP_ONLINE: the host's run seed, sent when an online run starts (0 otherwise). The arena and
        // its gate plan are rolled from it - and the tower slots' traits (TowerService) - so every copy
        // plays the same map; in 0.2.2 each copy rolled its own.
        public static int SharedSeed { get; set; }

        private static int ActiveSharedSeed => Heartforge.Gameplay.Coop.Online.NetSession.IsRunning ? SharedSeed : 0;

        // ARENA_EVENTS: the arena events roll from it (read only, so no roll of the layout changes).
        public static int GatePlanSeed => s_gatePlanSeed;

        public static ArenaLayoutVariant Variant { get; private set; }

        public static int VariantIndex { get; private set; } = -1;

        // ARENA_LAYOUT_MIRROR (0.4.0): Variant is the authored layout reflected left-right.
        public static bool Mirrored { get; private set; }

        public static int StageIndex { get; private set; }

        public static StageFeatureKind FeatureKind { get; private set; }

        public static LaneGraph Graph { get; private set; }

        public static bool IsActive => Variant != null;

        public static bool BarricadesAvailable => IsActive && !s_tutorial && Variant.SocketCount > 0;

        // The arena, the tower slots and the spawns each call this when they set up a stage - in
        // whatever order their Awake runs; the first call activates, the others find it done.
        public static void EnsureFor(Heartforge.Gameplay.Waves.StageData stage)
        {
            var layoutData = stage != null && stage.ThemeData != null ? stage.ThemeData.LayoutData : null;
            var stageIndex = stage != null ? stage.StageIndex : 1;
            var saveManager = SaveManagerResolver.Resolve(null);
            var save = saveManager != null ? saveManager.LoadRunSaveData() : null;
            var round = save != null && save.IsEndless ? save.EndlessRound : 0;

            if (ReferenceEquals(layoutData, s_activeData) && stageIndex == s_activeStage && round == s_activeRound && ActiveSharedSeed == s_activeSeed)
            {
                return;
            }

            s_activeData = layoutData;
            s_activeStage = stageIndex;
            s_activeRound = round;
            s_activeSeed = ActiveSharedSeed;
            Activate(layoutData, stageIndex, save, saveManager, round);
        }

        // Reuses the saved layout when the save names this stage (and Endless round); otherwise rolls
        // one and saves it.
        private static void Activate(StageArenaLayoutData layoutData, int stageIndex, RunSaveData save, ISaveManager saveManager, int round)
        {
            Variant = null;
            VariantIndex = -1;
            Mirrored = false;
            s_solidLandmark = null;
            StageIndex = Mathf.Max(1, stageIndex);
            FeatureKind = StageFeatureKind.None;
            Graph = null;
            RaisedSockets.Clear();
            OpenGatesByWave.Clear();
            GateOrderByWave.Clear();
            PathByGate.Clear();
            s_currentWave = 1;
            s_currentBurst = 0;
            s_currentOpen = null;

            if (layoutData == null || !layoutData.HasVariants)
            {
                Changed?.Invoke();
                return;
            }

            s_tutorial = save != null && save.IsTutorialRun;
            s_padFloor = save != null ? save.ArenaPadFloor : 0;
            var variants = layoutData.Variants;
            var index = save != null && save.ArenaLayoutStage == StageIndex && save.ArenaLayoutRound == round
                ? save.ArenaLayoutIndex
                : -1;
            bool mirrored;

            if (index < 0 || index >= variants.Length)
            {
                // The mirror bit is drawn after index and gate seed, so those two roll as they did in 0.3.0.
                index = s_tutorial ? 0 : Random.Range(0, variants.Length);
                s_gatePlanSeed = Random.Range(1, int.MaxValue);
                mirrored = !s_tutorial && Random.value < 0.5f;
#if UNITY_EDITOR
                var forced = UnityEditor.SessionState.GetInt(DebugLayoutSessionKey, 0);

                if (forced > 0)
                {
                    index = Mathf.Clamp(forced - 1, 0, variants.Length - 1);
                }

                var forcedMirror = UnityEditor.SessionState.GetInt(DebugMirrorSessionKey, 0);

                if (forcedMirror > 0 && !s_tutorial)
                {
                    mirrored = forcedMirror == 2;
                }
#endif
                s_paidBarricades = 0;

                if (s_activeSeed != 0)
                {
                    (index, s_gatePlanSeed, mirrored) = RollShared(s_activeSeed, StageIndex, round, variants.Length, s_tutorial);
                }

                if (save != null)
                {
                    save.SetArenaLayout(StageIndex, round, index, s_gatePlanSeed, mirrored);
                    saveManager.SaveRunSaveData(save);
                }
            }
            else
            {
                mirrored = save.ArenaLayoutMirrored && !s_tutorial;
                s_gatePlanSeed = save.GatePlanSeed;
                s_paidBarricades = save.PaidBarricades;

                foreach (var socket in save.RaisedSockets)
                {
                    RaisedSockets.Add(socket);
                }
            }

            // Co-op: the arena grows per side with the player count.
            var scale = Heartforge.Gameplay.Coop.CoopRules.ArenaScale;
            var variant = mirrored ? variants[index].Mirrored() : variants[index];
            Variant = scale > 1f ? variant.Scaled(scale) : variant;
            VariantIndex = index;
            Mirrored = mirrored;
            FeatureKind = layoutData.FeatureKind;
            Graph = new LaneGraph(Variant.Nodes, Variant.Edges);
            Graph.SetClosed(ClosedEdges(null));

            Debug.Log("[Arena] stage " + StageIndex + (round > 0 ? " round " + round : string.Empty) + ": layout " + (index + 1)
                + " '" + Variant.Name + "'" + (mirrored ? " mirrored" : string.Empty) + ", " + Variant.GateCount + " gates, " + Variant.SocketCount + " sockets, "
                + ActivePadCount + " pads");
            Changed?.Invoke();
        }

        // Editor wall walk test (playtest 2026-12-17 O3): the floor rule on one layout, without a run or a save.
        // Null clears it, and the next EnsureFor activates afresh.
        public static void DebugUse(ArenaLayoutVariant variant, int stage, bool mirrored)
        {
            Variant = variant;
            Mirrored = mirrored;
            StageIndex = Mathf.Max(1, stage);
            s_activeData = null;
            s_solidLandmark = null;
        }

        // Playtest 2026-12-17 O3 ("man klippt durch die mittel boundary"): since 2026-12-13 the landmark blocks with
        // the outline traced from its art, but the floor rule still tested the authored polygon. A player walking
        // into a polygon corner the round art leaves open was "off the floor" and put back toward the Core - across
        // the landmark (the wall walk test: all 30 layouts). The arena hands over the shape it built; the floor rule
        // follows it, and the polygon stays the shape when there is no art.
        private static Vector2[] s_solidLandmark;

        public static void UseSolidLandmark(Vector2[] solid) => s_solidLandmark = solid;

        private static Vector2[] LandmarkShape => s_solidLandmark ?? Variant.Landmark;

        // COOP_ONLINE: every copy draws the layout, gate seed and mirror bit from the host's seed. The bit is
        // drawn last, so index and gate seed are what 0.3.0 rolled; the tutorial is never mirrored.
        public static (int index, int gatePlanSeed, bool mirrored) RollShared(int seed, int stage, int round, int count, bool tutorial)
        {
            var shared = new System.Random(seed ^ (stage * 7919) ^ (round * 104729));
            var index = tutorial ? 0 : shared.Next(count);
            var gatePlanSeed = shared.Next(1, int.MaxValue);
            var mirrored = shared.Next(2) == 1 && !tutorial;
            return (index, gatePlanSeed, mirrored);
        }

        // ---- Pads ------------------------------------------------------------------------------

        // Core pads, then the lane pads the stage opens - at least as many in all as the stage before
        // had, and never fewer than the towers already built.
        public static int ActivePadCount => IsActive ? Variant.CorePads.Length + ActiveLanePads(s_padFloor) : 0;

        // extraPads: the Engineer's Extra Foundation. It opens the layout's next unused lane pads and
        // stays out of the floor, so the bonus does not compound from stage to stage.
        public static Vector2[] ResolvePadPositions(int builtTowers, int extraPads = 0)
        {
            if (!IsActive)
            {
                return null;
            }

            s_padFloor = Mathf.Max(s_padFloor, builtTowers - extraPads);
            var lane = LanePadCount(Variant.Pads.Length, Variant.BasePadCount, Variant.CorePads.Length, s_padFloor, extraPads);
            var positions = new Vector2[Variant.CorePads.Length + lane];
            System.Array.Copy(Variant.CorePads, positions, Variant.CorePads.Length);
            System.Array.Copy(Variant.Pads, 0, positions, Variant.CorePads.Length, lane);

            // Kept in the run save, so the floor holds after a Continue too.
            var floor = Variant.CorePads.Length + ActiveLanePads(s_padFloor);
            s_padFloor = Mathf.Max(s_padFloor, floor);
            var saveManager = SaveManagerResolver.Resolve(null);
            var save = saveManager != null ? saveManager.LoadRunSaveData() : null;

            if (save != null && floor > save.ArenaPadFloor)
            {
                save.RaiseArenaPadFloor(floor);
                saveManager.SaveRunSaveData(save);
            }

            return positions;
        }

        private static int ActiveLanePads(int floor)
        {
            return LanePadCount(Variant.Pads.Length, Variant.BasePadCount, Variant.CorePads.Length, floor, 0);
        }

        // The stage's base lane pads, at least enough for the floor, plus extraPads - never more than
        // the layout authored (Stage 5 opens all eight, so there extraPads add nothing).
        public static int LanePadCount(int lanePads, int basePads, int corePads, int floor, int extraPads)
        {
            return Mathf.Min(lanePads, Mathf.Max(basePads, floor - corePads) + Mathf.Max(0, extraPads));
        }

        // ---- Gate plan (Q18) -------------------------------------------------------------------

        public static void BeginWave(int waveNumber)
        {
            s_currentWave = Mathf.Max(1, waveNumber);
            BeginBurst(0);
            Changed?.Invoke();
        }

        // Rolling gates (0.4.4): from this burst on one gate has closed and another opened.
        public static void BeginBurst(int burst)
        {
            s_currentBurst = burst;
            s_currentOpen = null;
        }

        public static IReadOnlyList<int> CurrentOpenGates => s_currentOpen ??= BurstGates(s_currentWave, s_currentBurst);

        // More than any wave has (Stage 5's four, one from Heat or Endless).
        private const int MaxBursts = 8;

        // The gates open during one burst (0-based) of a wave, the newly opened one first. From the run's seed,
        // so the plan in the intermission, a Continue and an online follower agree. The guided run never rolls.
        public static IReadOnlyList<int> BurstGates(int waveNumber, int burst)
        {
            var first = OpenGates(waveNumber);

            if (first.Count == 0 || s_tutorial)
            {
                return first;
            }

            if (!GateOrderByWave.TryGetValue(waveNumber, out var order))
            {
                order = RollGateOrder(s_gatePlanSeed ^ (waveNumber * 15485863) ^ (StageIndex * 104729), Variant.GateCount, first, MaxBursts);
                GateOrderByWave[waveNumber] = order;
            }

            return order[Mathf.Clamp(burst, 0, MaxBursts - 1)];
        }

        // Each step the gate open longest closes and the one closed longest opens. With every gate open the order
        // just rotates, so the spawn groups change gates.
        public static List<int[]> RollGateOrder(int seed, int gateCount, IReadOnlyList<int> first, int bursts)
        {
            var random = new System.Random(seed);
            var open = new List<int>(first);

            for (var index = open.Count - 1; index > 0; index--)
            {
                var swap = random.Next(index + 1);
                (open[index], open[swap]) = (open[swap], open[index]);
            }

            var order = new List<int[]> { open.ToArray() };
            var lastOpen = new int[gateCount];

            for (var burst = 1; burst < bursts; burst++)
            {
                foreach (var gate in open)
                {
                    lastOpen[gate] = burst;
                }

                var next = open[open.Count - 1];
                var ties = 0;

                for (var gate = 0; gate < gateCount; gate++)
                {
                    if (open.Contains(gate) || (ties > 0 && lastOpen[gate] > lastOpen[next]))
                    {
                        continue;
                    }

                    ties = ties > 0 && lastOpen[gate] == lastOpen[next] ? ties + 1 : 1;

                    if (random.Next(ties) == 0)
                    {
                        next = gate;
                    }
                }

                open.RemoveAt(open.Count - 1);
                open.Insert(0, next);
                order.Add(open.ToArray());
            }

            return order;
        }

        // The next wave's plan as one line: its first gates, then the gate each later burst opens.
        public static string DescribeGateOrder(int waveNumber, int bursts)
        {
            var text = DescribeGates(OpenGates(waveNumber));

            for (var burst = 1; IsActive && !s_tutorial && burst < bursts; burst++)
            {
                text += " → " + GateName(BurstGates(waveNumber, burst)[0]);
            }

            return text;
        }

        // Per gate, the bursts (from 1) that come out of it: "1 · 3", empty for a gate that stays shut.
        public static string[] GateBurstLabels(int waveNumber, int bursts)
        {
            var labels = new string[IsActive ? Variant.GateCount : 0];

            for (var burst = 0; burst < bursts && labels.Length > 0; burst++)
            {
                foreach (var gate in BurstGates(waveNumber, burst))
                {
                    labels[gate] = string.IsNullOrEmpty(labels[gate]) ? (burst + 1).ToString() : labels[gate] + " · " + (burst + 1);
                }
            }

            return labels;
        }

        public static string GateName(int gate) => IsActive ? ArenaLayoutVariant.DirectionName(Variant.GatePosition(gate)) : string.Empty;

        // Stage 1 opens one gate per wave, later stages two or three; a gate is never closed for more
        // than two waves in a row. Rolled from the run's seed wave by wave, so the plan is the same
        // after a Continue.
        public static IReadOnlyList<int> OpenGates(int waveNumber)
        {
            if (!IsActive)
            {
                return System.Array.Empty<int>();
            }

            waveNumber = Mathf.Max(1, waveNumber);

            if (OpenGatesByWave.TryGetValue(waveNumber, out var cached))
            {
                return cached;
            }

            var gateCount = Variant.GateCount;
            var closedFor = new int[gateCount];
            List<int> open = null;

            for (var wave = 1; wave <= waveNumber; wave++)
            {
                if (!OpenGatesByWave.TryGetValue(wave, out open))
                {
                    open = RollOpenGates(wave, gateCount, closedFor);
                    OpenGatesByWave[wave] = open;
                }

                for (var gate = 0; gate < gateCount; gate++)
                {
                    closedFor[gate] = open.Contains(gate) ? 0 : closedFor[gate] + 1;
                }
            }

            return open;
        }

        private static List<int> RollOpenGates(int wave, int gateCount, int[] closedFor)
        {
            if (s_tutorial)
            {
                return new List<int> { WestmostGate() };
            }

            var random = new System.Random(s_gatePlanSeed ^ (wave * 7919) ^ (StageIndex * 104729));
            var perStage = StageIndex <= 1 ? 1 : StageIndex <= 3 ? 2 : StageIndex == 4 ? 2 + random.Next(2) : 3;
            return PickOpenGates(random, gateCount, Mathf.Clamp(perStage, 1, gateCount), closedFor);
        }

        public static List<int> PickOpenGates(System.Random random, int gateCount, int count, int[] closedFor)
        {
            var open = new List<int>();

            // A gate closed for two waves comes first.
            for (var gate = 0; gate < gateCount && open.Count < count; gate++)
            {
                if (closedFor[gate] >= 2)
                {
                    open.Add(gate);
                }
            }

            while (open.Count < count)
            {
                // Every gate left closed for a second wave now must open next wave, and only `count` can (Pour Line opens
                // one of three): while more are waiting than that, only a waiting gate is picked.
                var waiting = 0;

                for (var index = 0; index < gateCount; index++)
                {
                    waiting += closedFor[index] >= 1 && !open.Contains(index) ? 1 : 0;
                }

                var gate = random.Next(gateCount);

                if (!open.Contains(gate) && (waiting <= count || closedFor[gate] >= 1))
                {
                    open.Add(gate);
                }
            }

            open.Sort();
            return open;
        }

        private static int WestmostGate()
        {
            var best = 0;

            for (var gate = 1; gate < Variant.GateCount; gate++)
            {
                if (Variant.GatePosition(gate).x < Variant.GatePosition(best).x)
                {
                    best = gate;
                }
            }

            return best;
        }

        public static string DescribeGates(IReadOnlyList<int> gates)
        {
            var names = new List<string>();

            for (var index = 0; IsActive && index < gates.Count; index++)
            {
                names.Add(GateName(gates[index]));
            }

            return string.Join("  +  ", names);
        }

        // ---- Lanes (Q16) -----------------------------------------------------------------------

        // The waypoints an enemy from this gate walks, after the gate and before the Core.
        public static IReadOnlyList<Vector2> GatePath(int gate)
        {
            if (!IsActive || gate < 0 || gate >= Variant.GateCount)
            {
                return System.Array.Empty<Vector2>();
            }

            if (PathByGate.TryGetValue(gate, out var cached))
            {
                return cached;
            }

            var nodes = Graph.ShortestPath(Variant.GateNodes[gate], Variant.CoreNode);
            var path = new List<Vector2>();

            for (var index = 1; index < nodes.Count - 1; index++)
            {
                path.Add(Variant.Nodes[nodes[index]]);
            }

            PathByGate[gate] = path;
            return path;
        }

        // The way from a gate to the lane node nearest a point, for enemies that hunt a player there.
        public static List<Vector2> PathToward(int gate, Vector2 point)
        {
            var nearest = 0;

            for (var node = 1; node < Variant.Nodes.Length; node++)
            {
                if ((Variant.Nodes[node] - point).sqrMagnitude < (Variant.Nodes[nearest] - point).sqrMagnitude)
                {
                    nearest = node;
                }
            }

            var path = new List<Vector2>();

            var nodes = Graph.ShortestPath(Variant.GateNodes[gate], nearest);

            for (var index = 1; index < nodes.Count; index++)
            {
                path.Add(Variant.Nodes[nodes[index]]);
            }

            return path;
        }

        // ---- Barricades (Q15) ------------------------------------------------------------------

        public static int MaxBarricades => StageIndex <= 2 ? 1 : StageIndex <= 4 ? 2 : 3;

        public static int RaisedCount => RaisedSockets.Count;

        public static bool IsRaised(int socket) => RaisedSockets.Contains(socket);

        // Scrap the next raise costs: free while a paid barricade stands lowered.
        public static int NextRaiseCost => RaisedSockets.Count < s_paidBarricades ? 0 : BarricadeCost;

        public enum RaiseRefusal
        {
            None,
            Limit,
            CutsGate
        }

        public static RaiseRefusal CanRaise(int socket)
        {
            if (!BarricadesAvailable || IsRaised(socket))
            {
                return RaiseRefusal.Limit;
            }

            if (RaisedSockets.Count >= MaxBarricades)
            {
                return RaiseRefusal.Limit;
            }

            var closed = ClosedEdges(socket);

            for (var gate = 0; gate < Variant.GateCount; gate++)
            {
                if (Graph.ShortestPath(Variant.GateNodes[gate], Variant.CoreNode, closed).Count == 0)
                {
                    return RaiseRefusal.CutsGate;
                }
            }

            return RaiseRefusal.None;
        }

        public static void Raise(int socket, bool paid)
        {
            RaisedSockets.Add(socket);

            if (paid)
            {
                s_paidBarricades++;
            }

            OnBarricadesChanged();
        }

        public static void Lower(int socket)
        {
            if (RaisedSockets.Remove(socket))
            {
                OnBarricadesChanged();
            }
        }

        // COOP_ONLINE step 5: the host's barricades as "stage|paid|socket,socket", taken by a client's arena.
        public static string DescribeBarricades() => StageIndex + "|" + s_paidBarricades + "|" + string.Join(",", RaisedSockets);

        // False when the text is for another stage than this copy plays (it will come again).
        public static bool MirrorBarricades(string described)
        {
            var parts = (described ?? string.Empty).Split('|');

            if (!IsActive || parts.Length != 3 || !int.TryParse(parts[0], out var stage) || stage != StageIndex || !int.TryParse(parts[1], out var paid))
            {
                return false;
            }

            RaisedSockets.Clear();

            foreach (var socket in parts[2].Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                if (int.TryParse(socket, out var index) && index >= 0 && index < Variant.SocketCount)
                {
                    RaisedSockets.Add(index);
                }
            }

            s_paidBarricades = paid;
            OnBarricadesChanged();
            return true;
        }

        private static void OnBarricadesChanged()
        {
            Graph.SetClosed(ClosedEdges(null));
            PathByGate.Clear();
            var saveManager = SaveManagerResolver.Resolve(null);
            var save = saveManager != null ? saveManager.LoadRunSaveData() : null;

            if (save != null)
            {
                save.SetBarricades(RaisedSockets, s_paidBarricades);
                saveManager.SaveRunSaveData(save);
            }

            Changed?.Invoke();
        }

        private static HashSet<int> ClosedEdges(int? extraSocket)
        {
            var closed = new HashSet<int>();

            foreach (var socket in RaisedSockets)
            {
                if (socket >= 0 && socket < Variant.SocketCount)
                {
                    closed.Add(Variant.SocketEdge(socket));
                }
            }

            if (extraSocket.HasValue)
            {
                closed.Add(Variant.SocketEdge(extraSocket.Value));
            }

            return closed;
        }

        // ---- The player ------------------------------------------------------------------------

        // Where the player starts a stage and returns to after a reward: beside the Core, on open
        // floor. The stage assets' fixed spots belong to the old rectangle and lay outside a slanted
        // wall on Stage 4's Ice Gallery (autopilot, 2026-11-22: the boss could not be reached).
        public static Vector2 PlayerSpot()
        {
            var core = Variant.CorePosition;
            var towardCentre = core.sqrMagnitude > 0.01f ? -core.normalized : Vector2.down;
            var baseAngle = Mathf.Atan2(towardCentre.y, towardCentre.x);

            foreach (var radius in new[] { 1.8f, 2.4f, 3f })
            {
                for (var step = 0; step < 16; step++)
                {
                    var angle = baseAngle + (step + 1) / 2 * (step % 2 == 0 ? 1f : -1f) * Mathf.PI / 8f;
                    var point = core + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;

                    if (IsOpenFloor(point))
                    {
                        return point;
                    }
                }
            }

            return core + towardCentre * 1.8f;
        }

        private static bool IsOpenFloor(Vector2 point)
        {
            if (!ArenaLayoutVariant.Contains(Variant.Outline, point) || EdgeDistance(Variant.Outline, point) < 0.8f
                || ArenaLayoutVariant.Contains(LandmarkShape, point) || EdgeDistance(LandmarkShape, point) < 0.6f)
            {
                return false;
            }

            foreach (var pad in Variant.Pads)
            {
                if (Vector2.Distance(pad, point) < 1f)
                {
                    return false;
                }
            }

            foreach (var pad in Variant.CorePads)
            {
                if (Vector2.Distance(pad, point) < 1f)
                {
                    return false;
                }
            }

            return true;
        }

        // Playtest 0.2.4: enemies spawned outside Stage 3's map, Scrap lay outside the walls, a player
        // clipped out, and the Stage 2 boss walked over the landmark. One rule for all of them: open floor
        // is inside the outline, outside the landmark, `margin` away from both.
        public static bool IsOpenFloor(Vector2 point, float margin)
        {
            if (!IsActive)
            {
                return true;
            }

            return ArenaLayoutVariant.Contains(Variant.Outline, point) && EdgeDistance(Variant.Outline, point) >= margin
                && (LandmarkShape.Length < 3 || (!ArenaLayoutVariant.Contains(LandmarkShape, point) && EdgeDistance(LandmarkShape, point) >= margin));
        }

        // `point` when it is open floor, else the first open floor on the way to the Core.
        public static Vector2 InsideFloor(Vector2 point, float margin)
        {
            if (!IsActive || IsOpenFloor(point, margin))
            {
                return point;
            }

            const int Steps = 24;
            var core = Variant.CorePosition;

            for (var step = 1; step <= Steps; step++)
            {
                var candidate = Vector2.Lerp(point, core, step / (float)Steps);

                if (IsOpenFloor(candidate, margin))
                {
                    return candidate;
                }
            }

            return core;
        }

        private static float EdgeDistance(Vector2[] polygon, Vector2 point)
        {
            var best = float.MaxValue;

            for (var index = 0; index < polygon.Length; index++)
            {
                best = Mathf.Min(best, StageArenaArtPresenter.DistanceToSegment(point, polygon[index], polygon[(index + 1) % polygon.Length]));
            }

            return best;
        }

        // ---- Spawning ----------------------------------------------------------------------------

        // A spawn just inside the gate, along its first lane, with a little spread.
        private const float SpawnMargin = 0.5f;
        private const float SpawnInset = 1.1f;

        // This close to an open gate the Backdraft burns a player (GateBackdraft); nothing worth walking to
        // (Salvage Cache, arena event) is placed inside it, whichever gate opens next.
        public const float GateDangerRadius = 3.5f;

        // A spawn inside the open gate farthest from `from` (boss reinforcements); null without a layout or an
        // open gate.
        public static Vector2? FarthestOpenGateSpawn(Vector2 from)
        {
            var farthest = FarthestGate(new[] { from }, true);
            return farthest >= 0 ? SpawnPointInsideGate(farthest) : (Vector2?)null;
        }

        // The gate whose nearest player is farthest away; -1 without a gate.
        public static int FarthestGate(IReadOnlyList<Vector2> players, bool openOnly)
        {
            var best = -1;

            for (var gate = 0; IsActive && gate < Variant.GateCount; gate++)
            {
                if (openOnly && !Contains(CurrentOpenGates, gate))
                {
                    continue;
                }

                if (best < 0 || NearestDistance(players, Variant.GatePosition(gate)) > NearestDistance(players, Variant.GatePosition(best)))
                {
                    best = gate;
                }
            }

            return best;
        }

        // Where an enemy comes out when a player stands in its gate: the open gate farthest from everyone, or -
        // with a player in every open gate (Stage 1 opens one) - any gate.
        public static int GateAwayFrom(IReadOnlyList<Vector2> players, float minDistance)
        {
            var open = FarthestGate(players, true);
            var isClear = open >= 0 && NearestDistance(players, Variant.GatePosition(open)) >= minDistance + SpawnInset;
            return isClear || s_tutorial ? Mathf.Max(0, open) : FarthestGate(players, false);
        }

        public static bool NearAnyGate(Vector2 point)
        {
            for (var gate = 0; IsActive && gate < Variant.GateCount; gate++)
            {
                if ((Variant.GatePosition(gate) - point).sqrMagnitude < GateDangerRadius * GateDangerRadius)
                {
                    return true;
                }
            }

            return false;
        }

        public static float NearestDistance(IReadOnlyList<Vector2> points, Vector2 from)
        {
            var best = float.MaxValue;

            for (var index = 0; index < points.Count; index++)
            {
                best = Mathf.Min(best, Vector2.Distance(points[index], from));
            }

            return best;
        }

        private static bool Contains(IReadOnlyList<int> gates, int gate)
        {
            for (var index = 0; index < gates.Count; index++)
            {
                if (gates[index] == gate)
                {
                    return true;
                }
            }

            return false;
        }

        public static Vector2 SpawnPointInsideGate(int gate)
        {
            var origin = Variant.GatePosition(gate);
            var path = GatePath(gate);
            var inward = path.Count > 0 ? (path[0] - origin).normalized : (Variant.CorePosition - origin).normalized;
            return InsideFloor(origin + inward * SpawnInset + Random.insideUnitCircle * 0.45f, SpawnMargin);
        }
    }
}
