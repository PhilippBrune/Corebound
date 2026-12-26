using System.Collections.Generic;
using Heartforge.Gameplay.Player;
using Heartforge.Gameplay.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Heartforge.EditorTools
{
    // Playtest 2026-12-17 O3 ("man klippt durch die mittel boundary"), Edit Mode, `walltest` in AutopilotRequest.txt.
    // Every layout of the five stages, plain and mirrored, is built as the game's colliders in a preview scene - the
    // outline wall, the landmark as StageArenaArtPresenter shapes it, every barricade raised - and a body the size of
    // the player's is pushed into each at full and doubled speed from five angles, under the player's own floor rule
    // (PlayerController.KeptOnFloor). A wall counts as crossed when one physics step or one put-back carries the
    // body's centre across any wall line.
    public static class WallWalkTest
    {
        private const string Tag = "[Autopilot] WALLTEST";
        private const float Step = 0.02f; // ProjectSettings' fixed timestep
        private const float StartDistance = 1f;
        private const float Travel = 2.5f;
        private const int BodyLayer = 2; // the walls' overlap check skips it
        private static readonly float[] Angles = { -60f, -30f, 0f, 30f, 60f };

        private sealed class Wall
        {
            public string Name;
            public readonly List<(Vector2 target, Vector2 into)> Pushes = new List<(Vector2, Vector2)>();
        }

        public static void Run()
        {
            var playerData = AssetDatabase.LoadAssetAtPath<PlayerData>("Assets/ScriptableObjects/Gameplay/Player/PlayerData_Default.asset");
            var radius = (playerData != null ? playerData.CollisionRadius : 0.35f) * 2f * PlayerController.TransformScale;
            var speed = playerData != null ? playerData.MoveSpeed : 5f;
            var speeds = new[] { speed, speed * 2f };
            var scene = EditorSceneManager.NewPreviewScene();
            var physics = scene.GetPhysicsScene2D();
            int layouts = 0, walls = 0, crossedWalls = 0, pushes = 0, crossings = 0, putBacks = 0, stepCrossings = 0;
            var crossedList = new List<string>();

            try
            {
                if (physics == Physics2D.defaultPhysicsScene)
                {
                    Debug.LogError(Tag + " the preview scene shares the default physics scene; not run");
                    return;
                }

                for (var stage = 1; stage <= 5; stage++)
                {
                    var data = AssetDatabase.LoadAssetAtPath<StageArenaLayoutData>("Assets/ScriptableObjects/Gameplay/Waves/ArenaLayout_Stage" + stage + ".asset");

                    if (data == null || !data.HasVariants)
                    {
                        Debug.LogWarning(Tag + " stage " + stage + ": no layout asset");
                        continue;
                    }

                    var art = DebugSpriteFactory.LoadProjectSpriteTrimmed(StageArenaArtPresenter.LandmarkArtPath(stage), 1f);

                    for (var index = 0; index < data.Variants.Length; index++)
                    {
                        foreach (var mirrored in new[] { false, true })
                        {
                            var variant = mirrored ? data.Variants[index].Mirrored() : data.Variants[index];
                            var traced = StageArenaArtPresenter.LandmarkSolidOutline(art, variant.Landmark, mirrored);
                            var solid = traced ?? variant.Landmark;
                            ArenaLayoutRuntime.DebugUse(variant, stage, mirrored);
                            ArenaLayoutRuntime.UseSolidLandmark(traced); // as StageArenaArtPresenter.CreateLandmark does
                            var barriers = new List<(Vector2, Vector2)>();
                            var rig = BuildRig(scene, variant, solid, barriers);
                            var body = BuildBody(scene, radius);
                            layouts++;

                            foreach (var wall in Walls(variant, solid))
                            {
                                var (wallPushes, wallCrossings, wallPutBacks, wallStepCrossings) = PushInto(physics, body, wall, speeds, radius, barriers);
                                walls++;
                                pushes += wallPushes;
                                crossings += wallCrossings;
                                putBacks += wallPutBacks;
                                stepCrossings += wallStepCrossings;

                                if (wallCrossings > 0)
                                {
                                    crossedWalls++;
                                    crossedList.Add("s" + stage + "l" + (index + 1) + (mirrored ? "m" : string.Empty) + ":" + wall.Name);
                                }

                                Debug.Log(Tag + " stage=" + stage + " layout=" + (index + 1) + " mirrored=" + (mirrored ? "yes" : "no")
                                    + " wall=" + wall.Name + " crossed=" + (wallCrossings > 0 ? "yes" : "no") + " pushes=" + wallPushes
                                    + " crossings=" + wallCrossings + " byStep=" + wallStepCrossings + " putBacks=" + wallPutBacks
                                    + (wall.Name == "landmark" ? " polygonArea=" + Area(variant.Landmark).ToString("0.00") + " solidArea=" + Area(solid).ToString("0.00")
                                        + " art=" + (traced != null ? "traced" : "none") : string.Empty));
                            }

                            LogGaps(stage, index, mirrored, variant, solid, radius);
                            Object.DestroyImmediate(rig);
                            Object.DestroyImmediate(body.gameObject);
                        }
                    }
                }
            }
            finally
            {
                ArenaLayoutRuntime.DebugUse(null, 1, false);
                EditorSceneManager.ClosePreviewScene(scene);
            }

            Debug.Log(Tag + " SUMMARY layouts=" + layouts + " walls=" + walls + " pushes=" + pushes + " crossedWalls=" + crossedWalls
                + " crossings=" + crossings + " byStep=" + stepCrossings + " putBacks=" + putBacks + " radius=" + radius.ToString("0.0000")
                + " speeds=" + speeds[0] + "/" + speeds[1] + " crossed[" + string.Join(" ", crossedList) + "]");
        }

        // The narrowest free passage between the landmark, each raised barricade and the wall (its 0.25 edge radius
        // taken off): narrower than the drawn player (FigureWorldSize) but wider than its collider reads as walking
        // through a wall. Every barricade raised at once, which the game never allows (3 at most), so it is the worst case.
        private static void LogGaps(int stage, int index, bool mirrored, ArenaLayoutVariant variant, Vector2[] solid, float radius)
        {
            var landmarkToWall = Gap(solid, variant.Outline) - 0.25f;
            var barricadeGap = float.MaxValue;

            for (var socket = 0; socket < variant.SocketCount; socket++)
            {
                var corners = BarricadeCorners(variant, socket);
                barricadeGap = Mathf.Min(barricadeGap, Mathf.Min(Gap(corners, variant.Outline) - 0.25f, Gap(corners, solid)));
            }

            var tight = Mathf.Min(landmarkToWall, barricadeGap);
            Debug.Log(Tag + " GAPS stage=" + stage + " layout=" + (index + 1) + " mirrored=" + (mirrored ? "yes" : "no")
                + " landmarkToWall=" + landmarkToWall.ToString("0.00") + " barricadeToWallOrLandmark=" + (barricadeGap < float.MaxValue ? barricadeGap.ToString("0.00") : "-")
                + " squeeze=" + (tight < PlayerController.FigureWorldSize && tight > radius * 2f ? "yes" : "no"));
        }

        // The least distance between two closed polygons' edges (vertex to edge both ways; enough for ones that do not cross).
        private static float Gap(Vector2[] first, Vector2[] second)
        {
            var best = float.MaxValue;

            foreach (var (points, edges) in new[] { (first, second), (second, first) })
            {
                foreach (var point in points)
                {
                    for (var edge = 0; edge < edges.Length; edge++)
                    {
                        best = Mathf.Min(best, StageArenaArtPresenter.DistanceToSegment(point, edges[edge], edges[(edge + 1) % edges.Length]));
                    }
                }
            }

            return best;
        }

        private static GameObject NewIn(Scene scene, string name, Transform parent)
        {
            var gameObject = new GameObject(name);
            SceneManager.MoveGameObjectToScene(gameObject, scene);

            if (parent != null)
            {
                gameObject.transform.SetParent(parent, false);
            }

            return gameObject;
        }

        // The same shapes the game builds: StageArenaArtPresenter.CreateLayoutWalls / CreateLandmark, BarricadeSockets.
        private static GameObject BuildRig(Scene scene, ArenaLayoutVariant variant, Vector2[] solid, List<(Vector2, Vector2)> barriers)
        {
            var rig = NewIn(scene, "WallWalkRig", null);
            var outline = variant.Outline;
            var points = new Vector2[outline.Length + 1];
            System.Array.Copy(outline, points, outline.Length);
            points[outline.Length] = outline[0];
            var edge = NewIn(scene, "Walls", rig.transform).AddComponent<EdgeCollider2D>();
            edge.points = points;
            edge.edgeRadius = 0.25f;
            AddLoop(barriers, outline);

            NewIn(scene, "Landmark", rig.transform).AddComponent<PolygonCollider2D>().SetPath(0, solid);
            AddLoop(barriers, solid);

            for (var socket = 0; socket < variant.SocketCount; socket++)
            {
                var across = variant.SocketAcross(socket);
                var barricade = NewIn(scene, "Barricade_" + socket, rig.transform);
                barricade.transform.SetPositionAndRotation(variant.SocketPosition(socket), Quaternion.Euler(0f, 0f, Mathf.Atan2(across.y, across.x) * Mathf.Rad2Deg));
                barricade.AddComponent<BoxCollider2D>().size = new Vector2(BarricadeSockets.BarricadeLength, BarricadeSockets.BarricadeThickness);
                AddLoop(barriers, BarricadeCorners(variant, socket));
            }

            return rig;
        }

        private static Rigidbody2D BuildBody(Scene scene, float radius)
        {
            var gameObject = NewIn(scene, "Player", null);
            gameObject.layer = BodyLayer;
            gameObject.transform.position = new Vector3(1000f, 1000f, 0f);
            var body = gameObject.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Dynamic;
            body.gravityScale = 0f;
            body.freezeRotation = true;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            gameObject.AddComponent<CircleCollider2D>().radius = radius;
            return body;
        }

        private static Vector2[] BarricadeCorners(ArenaLayoutVariant variant, int socket)
        {
            var centre = variant.SocketPosition(socket);
            var across = variant.SocketAcross(socket) * (BarricadeSockets.BarricadeLength * 0.5f);
            var lane = new Vector2(-variant.SocketAcross(socket).y, variant.SocketAcross(socket).x) * (BarricadeSockets.BarricadeThickness * 0.5f);
            return new[] { centre - across - lane, centre + across - lane, centre + across + lane, centre - across + lane };
        }

        private static IEnumerable<Wall> Walls(ArenaLayoutVariant variant, Vector2[] solid)
        {
            var outline = variant.Outline;

            for (var index = 0; index < outline.Length; index++)
            {
                var a = outline[index];
                var b = outline[(index + 1) % outline.Length];
                var normal = new Vector2(-(b - a).y, (b - a).x).normalized;

                // Pointing out of the arena, into the wall.
                if (ArenaLayoutVariant.Contains(outline, (a + b) * 0.5f + normal * 0.05f))
                {
                    normal = -normal;
                }

                var wall = new Wall { Name = "outline" + index };

                foreach (var share in new[] { 0.2f, 0.5f, 0.8f })
                {
                    wall.Pushes.Add((Vector2.Lerp(a, b, share), normal));
                }

                yield return wall;
            }

            // The authored corners and edge middles (where the polygon and the drawn art part) and the traced outline.
            var centre = Vector2.zero;

            foreach (var point in solid)
            {
                centre += point / solid.Length;
            }

            var landmark = new Wall { Name = "landmark" };
            var polygon = variant.Landmark;

            for (var index = 0; index < polygon.Length; index++)
            {
                landmark.Pushes.Add((polygon[index], (centre - polygon[index]).normalized));
                var middle = (polygon[index] + polygon[(index + 1) % polygon.Length]) * 0.5f;
                landmark.Pushes.Add((middle, (centre - middle).normalized));
            }

            for (var index = 0; index < solid.Length; index += 4)
            {
                landmark.Pushes.Add((solid[index], (centre - solid[index]).normalized));
            }

            yield return landmark;

            for (var socket = 0; socket < variant.SocketCount; socket++)
            {
                var across = variant.SocketAcross(socket);
                var lane = new Vector2(-across.y, across.x);
                var wall = new Wall { Name = "barricade" + socket };

                foreach (var side in new[] { -1f, 1f })
                {
                    foreach (var offset in new[] { -0.6f, 0f, 0.6f })
                    {
                        wall.Pushes.Add((variant.SocketPosition(socket) + across * offset - lane * side * BarricadeSockets.BarricadeThickness * 0.5f, lane * side));
                    }
                }

                yield return wall;
            }
        }

        private static (int pushes, int crossings, int putBacks, int stepCrossings) PushInto(PhysicsScene2D physics, Rigidbody2D body, Wall wall, float[] speeds, float radius,
            List<(Vector2, Vector2)> barriers)
        {
            int pushes = 0, crossings = 0, putBacks = 0, stepCrossings = 0;
            var wallsOnly = ~(1 << BodyLayer);

            foreach (var speed in speeds)
            {
                var steps = Mathf.CeilToInt(Travel / (speed * Step));

                foreach (var (target, into) in wall.Pushes)
                {
                    foreach (var angle in Angles)
                    {
                        var direction = (Vector2)(Quaternion.Euler(0f, 0f, angle) * into);
                        var start = target - direction * StartDistance;

                        // A start inside another wall or off the floor is no push.
                        if (!ArenaLayoutRuntime.IsOpenFloor(start, radius + 0.05f) || physics.OverlapCircle(start, radius + 0.05f, wallsOnly) != null)
                        {
                            continue;
                        }

                        pushes++;
                        body.position = start;
                        body.linearVelocity = Vector2.zero;
                        var crossed = false;
                        var crossedByStep = false;

                        for (var step = 0; step < steps; step++)
                        {
                            var kept = PlayerController.KeptOnFloor(body.position);

                            if (kept != body.position)
                            {
                                putBacks++;
                                crossed |= Crosses(body.position, kept, barriers);
                                body.position = kept;
                            }

                            var before = body.position;
                            body.linearVelocity = direction * speed;
                            physics.Simulate(Step);
                            crossedByStep |= Crosses(before, body.position, barriers);
                        }

                        crossings += crossed || crossedByStep ? 1 : 0;
                        stepCrossings += crossedByStep ? 1 : 0;
                    }
                }
            }

            body.position = new Vector2(1000f, 1000f);
            physics.Simulate(Step);
            return (pushes, crossings, putBacks, stepCrossings);
        }

        private static void AddLoop(List<(Vector2, Vector2)> barriers, Vector2[] polygon)
        {
            for (var index = 0; index < polygon.Length; index++)
            {
                barriers.Add((polygon[index], polygon[(index + 1) % polygon.Length]));
            }
        }

        private static bool Crosses(Vector2 from, Vector2 to, List<(Vector2 a, Vector2 b)> barriers)
        {
            foreach (var (a, b) in barriers)
            {
                if (Side(a, b, from) * Side(a, b, to) < 0f && Side(from, to, a) * Side(from, to, b) < 0f)
                {
                    return true;
                }
            }

            return false;
        }

        private static float Side(Vector2 a, Vector2 b, Vector2 point) => (b.x - a.x) * (point.y - a.y) - (b.y - a.y) * (point.x - a.x);

        private static float Area(Vector2[] polygon)
        {
            var area = 0f;

            for (var index = 0; index < polygon.Length; index++)
            {
                var a = polygon[index];
                var b = polygon[(index + 1) % polygon.Length];
                area += a.x * b.y - b.x * a.y;
            }

            return Mathf.Abs(area) * 0.5f;
        }
    }
}
