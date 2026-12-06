using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Waves;
using UnityEngine;

namespace Heartforge.Demo3D
{
    // Stage 1's arena as 3D geometry, built from one of its real layout variants
    // (ArenaLayout_Stage1.asset, written by Tools/build_arena_layouts.py): the floor cut to the
    // outline, a wall along every outline edge, the landmark as a raised block, the lanes worn into
    // the floor, a gate frame at every gate node and the Core's plinth.
    public sealed class Demo3DArena
    {
        private const string GroundPath = "Assets/Art/Environment/Arena/stage1_ground_tileset.png";
        private const string BoundaryPath = "Assets/Art/Environment/Arena/stage1_boundary_set.png";
        private const string GatePath = "Assets/Art/Environment/Arena/stage1_spawn_gate.png";
        private const string SlotPath = "Assets/Art/Towers/tower_slot_marker.png";

        // shortcut: pixel rects measured in the 1113 x 607 atlases (2026-11-30); re-measure if the art is redrawn.
        private static readonly RectInt GroundCell = new RectInt(282, 156, 131, 144);
        private static readonly RectInt WallPanel = new RectInt(402, 465, 318, 107);
        private static readonly RectInt HazardStripe = new RectInt(35, 39, 507, 42);

        private const float TileWorldSize = 2.2f;
        private const float WallHeight = 1.3f;
        private const float WallThickness = 0.5f;
        private const float LandmarkHeight = 1.1f;
        public const float CoreRadius = 1.3f;

        public Vector2[] Outline { get; private set; }
        public Vector2[] Landmark { get; private set; }
        public ArenaLayoutVariant Variant { get; private set; }
        public Vector2 Core => Variant.CorePosition;
        public Transform CoreCrystal { get; private set; }

        public Transform Build(Transform parent, StageThemeData theme, ArenaLayoutVariant variant)
        {
            Variant = variant;
            Outline = ArenaGeometry.CounterClockwise(variant.Outline);
            Landmark = variant.Landmark.Length >= 3 ? ArenaGeometry.CounterClockwise(variant.Landmark) : null;

            var root = new GameObject("Arena3D").transform;
            root.SetParent(parent, false);
            var groundTexture = Demo3DVisuals.Crop(theme != null && !string.IsNullOrEmpty(theme.GroundTexturePath) ? theme.GroundTexturePath : GroundPath, GroundCell);
            var boundaryPath = theme != null && !string.IsNullOrEmpty(theme.BoundaryTexturePath) ? theme.BoundaryTexturePath : BoundaryPath;

            BuildFloor(root, groundTexture);
            BuildWalls(root, Demo3DVisuals.Crop(boundaryPath, WallPanel), Demo3DVisuals.Crop(boundaryPath, HazardStripe));
            BuildLandmark(root, variant.LandmarkTint);
            BuildLanes(root);
            BuildGates(root, theme != null && !string.IsNullOrEmpty(theme.SpawnGateTexturePath) ? theme.SpawnGateTexturePath : GatePath);
            BuildCore(root, theme != null ? theme.CoreTexturePath : null);
            return root;
        }

        private void BuildFloor(Transform root, Texture2D groundTexture)
        {
            var builder = new MeshBuilder();
            var triangles = ArenaGeometry.Triangulate(Outline);

            for (var index = 0; index + 2 < triangles.Length; index += 3)
            {
                var a = Outline[triangles[index]];
                var b = Outline[triangles[index + 1]];
                var c = Outline[triangles[index + 2]];
                builder.Triangle(Demo3DVisuals.World(a), Demo3DVisuals.World(b), Demo3DVisuals.World(c), Vector3.up,
                    a / TileWorldSize, b / TileWorldSize, c / TileWorldSize);
            }

            var floor = Demo3DVisuals.MeshObject(root, "Floor", builder.Build("Demo3D_Floor"), Demo3DVisuals.Lit(new Color(0.95f, 0.95f, 1f), groundTexture, 0.35f), false);
            floor.GetComponent<MeshRenderer>().receiveShadows = true;

            // Beyond the walls: the same floor, much darker, a little lower, so the view never ends in void.
            var outside = new MeshBuilder();
            var extent = 60f;
            outside.Quad(new Vector3(-extent, -0.05f, -extent), new Vector3(extent, -0.05f, -extent), new Vector3(extent, -0.05f, extent), new Vector3(-extent, -0.05f, extent),
                Vector3.up, new Vector2(-extent, -extent) / 4f, new Vector2(extent, -extent) / 4f, new Vector2(extent, extent) / 4f, new Vector2(-extent, extent) / 4f);
            Demo3DVisuals.MeshObject(root, "OutsideFloor", outside.Build("Demo3D_Outside"), Demo3DVisuals.Lit(new Color(0.22f, 0.24f, 0.3f), groundTexture, 0.1f), false);
        }

        // One band per outline edge: the inner face shows the stage's wall panel, the top its hazard stripe.
        private void BuildWalls(Transform root, Texture2D panel, Texture2D stripe)
        {
            var sides = new MeshBuilder();
            var tops = new MeshBuilder();
            var panelLength = WallHeight * WallPanel.width / WallPanel.height;
            var stripeLength = WallThickness * HazardStripe.width / HazardStripe.height;
            var travelled = 0f;

            for (var index = 0; index < Outline.Length; index++)
            {
                var from = Outline[index];
                var to = Outline[(index + 1) % Outline.Length];
                var along = (to - from).normalized;
                var outward = new Vector2(along.y, -along.x);
                var length = Vector2.Distance(from, to);

                // Run past both ends by half the thickness so neighbouring bands close the corner.
                var a = from - along * WallThickness * 0.5f;
                var b = to + along * WallThickness * 0.5f;
                var aOut = a + outward * WallThickness;
                var bOut = b + outward * WallThickness;
                var u0 = travelled / panelLength;
                var u1 = (travelled + length + WallThickness) / panelLength;
                var inward = Demo3DVisuals.World(-outward);

                sides.Quad(Demo3DVisuals.World(a), Demo3DVisuals.World(b), Demo3DVisuals.World(b, WallHeight), Demo3DVisuals.World(a, WallHeight), inward,
                    new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u1, 1f), new Vector2(u0, 1f));
                sides.Quad(Demo3DVisuals.World(aOut), Demo3DVisuals.World(bOut), Demo3DVisuals.World(bOut, WallHeight), Demo3DVisuals.World(aOut, WallHeight), -inward,
                    new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u1, 1f), new Vector2(u0, 1f));
                tops.Quad(Demo3DVisuals.World(a, WallHeight), Demo3DVisuals.World(b, WallHeight), Demo3DVisuals.World(bOut, WallHeight), Demo3DVisuals.World(aOut, WallHeight), Vector3.up,
                    new Vector2(travelled / stripeLength, 0f), new Vector2((travelled + length) / stripeLength, 0f),
                    new Vector2((travelled + length) / stripeLength, 1f), new Vector2(travelled / stripeLength, 1f));
                travelled += length;
            }

            Demo3DVisuals.MeshObject(root, "Walls", sides.Build("Demo3D_Walls"), Demo3DVisuals.Lit(new Color(0.85f, 0.9f, 1f), panel, 0.3f));
            Demo3DVisuals.MeshObject(root, "WallTops", tops.Build("Demo3D_WallTops"), Demo3DVisuals.Lit(new Color(0.7f, 0.7f, 0.7f), stripe, 0.2f));
        }

        // The casting pit: a block of the layout's tint with a molten top that lights the hall.
        private void BuildLandmark(Transform root, Color tint)
        {
            if (Landmark == null)
            {
                return;
            }

            var sides = new MeshBuilder();
            var top = new MeshBuilder();
            var travelled = 0f;

            for (var index = 0; index < Landmark.Length; index++)
            {
                var from = Landmark[index];
                var to = Landmark[(index + 1) % Landmark.Length];
                var along = (to - from).normalized;
                var outward = Demo3DVisuals.World(new Vector2(along.y, -along.x));
                var length = Vector2.Distance(from, to);
                sides.Quad(Demo3DVisuals.World(from), Demo3DVisuals.World(to), Demo3DVisuals.World(to, LandmarkHeight), Demo3DVisuals.World(from, LandmarkHeight), outward,
                    new Vector2(travelled, 0f), new Vector2(travelled + length, 0f), new Vector2(travelled + length, LandmarkHeight), new Vector2(travelled, LandmarkHeight));
                travelled += length;
            }

            var triangles = ArenaGeometry.Triangulate(Landmark);
            var centre = Vector2.zero;

            foreach (var point in Landmark)
            {
                centre += point / Landmark.Length;
            }

            // The molten pool sits inside a rim: the top is the footprint shrunk toward its centre.
            for (var index = 0; index + 2 < triangles.Length; index += 3)
            {
                var a = Vector2.Lerp(centre, Landmark[triangles[index]], 0.8f);
                var b = Vector2.Lerp(centre, Landmark[triangles[index + 1]], 0.8f);
                var c = Vector2.Lerp(centre, Landmark[triangles[index + 2]], 0.8f);
                top.Triangle(Demo3DVisuals.World(a, LandmarkHeight + 0.01f), Demo3DVisuals.World(b, LandmarkHeight + 0.01f), Demo3DVisuals.World(c, LandmarkHeight + 0.01f), Vector3.up, a, b, c);
            }

            var rim = new MeshBuilder();

            for (var index = 0; index + 2 < triangles.Length; index += 3)
            {
                var a = Landmark[triangles[index]];
                var b = Landmark[triangles[index + 1]];
                var c = Landmark[triangles[index + 2]];
                rim.Triangle(Demo3DVisuals.World(a, LandmarkHeight), Demo3DVisuals.World(b, LandmarkHeight), Demo3DVisuals.World(c, LandmarkHeight), Vector3.up, a, b, c);
            }

            // Dark iron with only a hint of the layout tint, so the molten top carries the colour.
            var metal = Demo3DVisuals.Lit(Color.Lerp(new Color(0.24f, 0.25f, 0.28f), tint, 0.35f), null, 0.45f);
            Demo3DVisuals.MeshObject(root, "LandmarkSides", sides.Build("Demo3D_LandmarkSides"), metal);
            Demo3DVisuals.MeshObject(root, "LandmarkRim", rim.Build("Demo3D_LandmarkRim"), metal);
            Demo3DVisuals.MeshObject(root, "LandmarkMolten", top.Build("Demo3D_LandmarkTop"), Demo3DVisuals.Glow(new Color(0.95f, 0.42f, 0.08f)), false);
            AddLight(root, "LandmarkLight", Demo3DVisuals.World(centre, LandmarkHeight + 1.2f), new Color(1f, 0.5f, 0.15f), 7f, 2.2f);
        }

        private void BuildLanes(Transform root)
        {
            var builder = new MeshBuilder();
            const float width = 0.6f;

            foreach (var edge in Variant.Edges)
            {
                var from = Variant.Nodes[edge.x];
                var to = Variant.Nodes[edge.y];
                var along = (to - from).normalized;
                var side = new Vector2(-along.y, along.x) * width * 0.5f;
                from -= along * width * 0.5f;
                to += along * width * 0.5f;
                builder.Quad(Demo3DVisuals.World(from - side, 0.015f), Demo3DVisuals.World(to - side, 0.015f), Demo3DVisuals.World(to + side, 0.015f), Demo3DVisuals.World(from + side, 0.015f),
                    Vector3.up, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            }

            Demo3DVisuals.MeshObject(root, "Lanes", builder.Build("Demo3D_Lanes"), Demo3DVisuals.Soft(new Color(0f, 0f, 0f, 0.28f)), false);
        }

        // The gate's inward direction: away from the nearest outline edge.
        public Vector2 GateInward(int gate)
        {
            var position = Variant.GatePosition(gate);
            var best = float.MaxValue;
            var inward = (Core - position).normalized;

            for (var index = 0; index < Outline.Length; index++)
            {
                var from = Outline[index];
                var to = Outline[(index + 1) % Outline.Length];
                var distance = ArenaGeometry.DistanceToSegment(from, to, position);

                if (distance < best)
                {
                    best = distance;
                    var along = (to - from).normalized;
                    inward = new Vector2(-along.y, along.x);
                }
            }

            return inward;
        }

        private void BuildGates(Transform root, string gatePath)
        {
            var gateSprite = Demo3DVisuals.LoadSprite(gatePath, 3.6f);
            var frame = Demo3DVisuals.Lit(new Color(0.22f, 0.26f, 0.32f), null, 0.55f);

            for (var gate = 0; gate < Variant.GateCount; gate++)
            {
                var position = Variant.GatePosition(gate);
                var inward = GateInward(gate);
                var across = new Vector2(inward.y, -inward.x);
                var yaw = Mathf.Atan2(inward.x, inward.y) * Mathf.Rad2Deg;
                var host = new GameObject("Gate_" + gate).transform;
                host.SetParent(root, false);

                foreach (var side in new[] { -1f, 1f })
                {
                    Demo3DVisuals.Box(host, "Pillar", Demo3DVisuals.World(position + across * side * 1.9f + inward * 0.1f, 1.25f), new Vector3(0.5f, 2.5f, 0.7f), frame, yaw);
                }

                Demo3DVisuals.Box(host, "Lintel", Demo3DVisuals.World(position + inward * 0.1f, 2.65f), new Vector3(4.3f, 0.35f, 0.7f), frame, yaw);

                // The gate art is drawn from above, so it lies on the floor in front of the frame, its
                // long side along the wall; upright, the side gates showed only as a sliver.
                var plate = Demo3DVisuals.Flat(host, "GateArt", gateSprite, 0f);

                if (plate != null)
                {
                    plate.SetLocalPositionAndRotation(Demo3DVisuals.World(position + inward * 0.75f, 0.025f),
                        Quaternion.Euler(0f, -Mathf.Atan2(across.y, across.x) * Mathf.Rad2Deg, 0f));
                }

                AddLight(host, "GateLight", Demo3DVisuals.World(position + inward * 1.6f, 1.6f), new Color(1f, 0.62f, 0.25f), 5f, 1.6f);
            }
        }

        private void BuildCore(Transform root, string corePath)
        {
            var core = Demo3DVisuals.World(Core);
            var metal = Demo3DVisuals.Lit(new Color(0.24f, 0.27f, 0.34f), null, 0.6f);
            Demo3DVisuals.Cylinder(root, "CorePlinth", core + Vector3.up * 0.2f, 2.8f, 0.4f, metal);
            Demo3DVisuals.Cylinder(root, "CorePlinthTop", core + Vector3.up * 0.5f, 2.1f, 0.25f, metal);
            Demo3DVisuals.Cylinder(root, "CoreGlowDisc", core + Vector3.up * 0.63f, 1.2f, 0.02f, Demo3DVisuals.Glow(new Color(0.75f, 0.42f, 1f)));

            var sprite = Demo3DVisuals.LoadSprite(string.IsNullOrEmpty(corePath) ? "Assets/Art/Environment/Arena/core_main_sprite.png" : corePath, 2.6f);
            var holder = new GameObject("CoreCrystal").transform;
            holder.SetParent(root, false);
            holder.localPosition = core + Vector3.up * 0.55f;
            Demo3DVisuals.Billboard(holder, "Sprite", sprite);
            CoreCrystal = holder;
            AddLight(root, "CoreLight", core + Vector3.up * 2.2f, new Color(0.75f, 0.4f, 1f), 9f, 2f);
        }

        public static Transform BuildPad(Transform parent, Vector2 position)
        {
            var pad = Demo3DVisuals.Flat(parent, "Pad", Demo3DVisuals.LoadSprite(SlotPath, 1.6f), 0.02f);

            if (pad != null)
            {
                pad.localPosition = Demo3DVisuals.World(position, 0.02f);
            }

            return pad;
        }

        private static void AddLight(Transform parent, string name, Vector3 position, Color color, float range, float intensity)
        {
            var host = new GameObject(name);
            host.transform.SetParent(parent, false);
            host.transform.localPosition = position;
            var light = host.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
        }
    }
}
