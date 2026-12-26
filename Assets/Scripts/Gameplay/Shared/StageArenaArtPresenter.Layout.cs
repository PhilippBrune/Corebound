using System.Collections.Generic;
using Heartforge.Gameplay.Waves;
using UnityEngine;

namespace Heartforge.Gameplay.Shared
{
    // TOWERS_AND_MAP (reworked 2026-11-22), Q6 and Q17: a stage with layout variants is drawn from
    // the rolled one - the floor cut to its outline, the stage's wall pieces along every edge, the
    // landmark everyone walks around, faint worn lanes, and small cover rolled on top that never
    // lands on a lane, a pad or a socket. The rectangle and maze path stays for a stage without.
    public sealed partial class StageArenaArtPresenter
    {
        private const float OutlineMaskPixelsPerUnit = 24f;
        private const float LaneWidth = 0.55f;
        private static readonly Color LaneTint = new Color(0f, 0f, 0f, 0.2f);
        private static readonly Color32 OutsideMassColour = new Color32(9, 10, 14, 255);

        private bool TryBuildLayoutArena(Transform visualsRoot, StageThemeData theme, StageArenaLayoutData layoutData, Vector2 arenaSize,
            float boundaryThickness, Texture2D groundTexture, Color groundTint, System.Random random)
        {
            ArenaLayoutRuntime.EnsureFor(ResolveStageData());

            if (!ArenaLayoutRuntime.IsActive)
            {
                return false;
            }

            var variant = ArenaLayoutRuntime.Variant;
            CreateBackdropTiles(visualsRoot, groundTexture, arenaSize, groundTint);
            CreateGroundTiles(visualsRoot, groundTexture, arenaSize, groundTint);
            CreateGroundVeil(visualsRoot, arenaSize, theme != null ? theme.GroundVeil : new Color(0.05f, 0.06f, 0.1f, 0.22f));
            CreateOutlineMask(visualsRoot, variant.Outline, arenaSize);
            CreateOutsideShade(visualsRoot, arenaSize);

            var boundaryTexture = ResolveTexture(_boundaryTexture, theme != null ? theme.BoundaryTexture : null, ref _runtimeBoundaryTexture,
                theme != null ? theme.BoundaryTexturePath : null, BoundaryTexturePath);
            CreateLayoutWalls(visualsRoot, boundaryTexture, variant.Outline, boundaryThickness,
                theme != null ? theme.BoundaryTint : new Color(0.12f, 0.16f, 0.22f, 0.95f));
            EnsureBoundaryColliders(visualsRoot, arenaSize, boundaryThickness);
            CreateLandmark(visualsRoot, variant);
            CreateLanePaths(visualsRoot, variant);

            var propTexture = ResolveTexture(_propTexture, theme != null ? theme.PropTexture : null, ref _runtimePropTexture,
                theme != null ? theme.PropTexturePath : null, PropTexturePath);
            CreateLayoutCover(visualsRoot, propTexture, theme != null ? theme.PropTint : Color.white, layoutData, variant, random);
            CollectLayoutWalkable(variant);
            CreateContactShadows(visualsRoot);
            CreateSpawnGateVisual(visualsRoot, theme);
            ApplyCoreVisual(
                ResolveTexture(_coreTexture, theme != null ? theme.CoreTexture : null, ref _runtimeCoreTexture, theme != null ? theme.CoreTexturePath : null, CoreTexturePath),
                arenaSize,
                theme != null ? theme.CoreScale : _coreScale,
                random);
            visualsRoot.gameObject.AddComponent<BarricadeSockets>();
            visualsRoot.gameObject.AddComponent<StageFeatureRuntime>();
            return true;
        }

        // The ground tiles and the veil show only inside the outline. Inside the arena rectangle but
        // outside the outline (corner chamfers, wall bumps) is solid wall mass, not floor: playtest
        // 2026-12-09 (D2) - a backdrop-floor strip behind a wall read as reachable floor. Past the
        // rectangle the darker backdrop and side panels stay.
        private void CreateOutlineMask(Transform parent, Vector2[] outline, Vector2 arenaSize)
        {
            var width = Mathf.CeilToInt(arenaSize.x * OutlineMaskPixelsPerUnit);
            var height = Mathf.CeilToInt(arenaSize.y * OutlineMaskPixelsPerUnit);
            var texture = new Texture2D(width, height, TextureFormat.Alpha8, false);
            var pixels = new Color32[width * height];
            var massTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var massPixels = new Color32[width * height];
            var clear = new Color32(0, 0, 0, 0);

            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var point = new Vector2((x + 0.5f) / OutlineMaskPixelsPerUnit - arenaSize.x * 0.5f, (y + 0.5f) / OutlineMaskPixelsPerUnit - arenaSize.y * 0.5f);
                    var floor = ArenaLayoutVariant.Contains(outline, point);
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)(floor ? 255 : 0));
                    massPixels[y * width + x] = floor ? clear : OutsideMassColour;
                }
            }

            massTexture.SetPixels32(massPixels);
            massTexture.Apply();
            massTexture.hideFlags = HideFlags.DontSave;
            var massObject = EnsureChild("OutsideMass", parent);
            massObject.localPosition = Vector3.zero;
            var massRenderer = massObject.gameObject.GetOrAdd<SpriteRenderer>();
            massRenderer.sprite = TrackSprite(Sprite.Create(massTexture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), OutlineMaskPixelsPerUnit));
            // Over the floor and the lanes (-18), under the wall bands (-9) that rim it.
            massRenderer.sortingOrder = -17;

            texture.SetPixels32(pixels);
            texture.Apply();
            texture.hideFlags = HideFlags.DontSave;
            var sprite = TrackSprite(Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), OutlineMaskPixelsPerUnit));
            var maskObject = EnsureChild("OutlineMask", parent);
            maskObject.localPosition = Vector3.zero;
            var mask = maskObject.gameObject.GetOrAdd<SpriteMask>();
            mask.sprite = sprite;
            mask.alphaCutoff = 0.5f;

            // Only the floor layers (-20 tiles, -19 veil) answer to this mask.
            mask.isCustomRangeActive = true;
            mask.frontSortingOrder = -18;
            mask.backSortingOrder = -21;

            foreach (var rootName in new[] { "GroundTilesRoot", "GroundVeil" })
            {
                var root = parent.Find(rootName);

                if (root == null)
                {
                    continue;
                }

                foreach (var renderer in root.GetComponentsInChildren<SpriteRenderer>())
                {
                    renderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
                }
            }
        }

        // One tiled band of the stage's wall piece per outline edge, turned so its outer face points
        // out of the arena, plus one edge collider around the whole outline.
        private void CreateLayoutWalls(Transform parent, Texture2D boundaryTexture, Vector2[] outline, float boundaryThickness, Color tint)
        {
            var wallRoot = EnsureChild("LayoutWallsRoot", parent);
            var wallHeight = boundaryThickness * 0.9f;
            var clockwise = SignedArea(outline) < 0f;

            // Assets 143-147: the stage's own wall piece, whole and untinted (it is painted in the
            // stage's colours, outer side up); the boundary sheet's tinted wall crop while it is missing.
            var wallPiece = DebugSpriteFactory.LoadProjectSprite("Assets/Art/Environment/Arena/stage" + ArenaLayoutRuntime.StageIndex + "_wall_set.png");
            var pieceTexture = wallPiece != null ? wallPiece.texture : null;

            for (var index = 0; index < outline.Length; index++)
            {
                var from = outline[index];
                var to = outline[(index + 1) % outline.Length];
                var along = to - from;
                var rotation = clockwise
                    ? Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg
                    : Mathf.Atan2(-along.y, -along.x) * Mathf.Rad2Deg;

                if (pieceTexture != null)
                {
                    CreateTiledBoundaryBand(wallRoot, pieceTexture, Color.white, "Wall_" + index, (from + to) * 0.5f, along.magnitude + wallHeight * 0.6f, wallHeight, rotation,
                        new Rect(0f, 0f, pieceTexture.width, pieceTexture.height));
                }
                else if (boundaryTexture != null)
                {
                    CreateTiledBoundaryBand(wallRoot, boundaryTexture, tint, "Wall_" + index, (from + to) * 0.5f, along.magnitude + wallHeight * 0.6f, wallHeight, rotation);
                }
                else
                {
                    CreateBoundaryVisual("Wall_" + index, wallRoot, (from + to) * 0.5f, new Vector2(along.magnitude, wallHeight), tint);
                    wallRoot.Find("Wall_" + index).localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg);
                }
            }

            var collider = wallRoot.gameObject.GetOrAdd<EdgeCollider2D>();
            var points = new Vector2[outline.Length + 1];
            System.Array.Copy(outline, points, outline.Length);
            points[outline.Length] = outline[0];
            collider.points = points;
            collider.edgeRadius = 0.25f;
        }

        // The landmark (Q6): a filled shape in the stage's tint with a darker rim, solid to movement
        // and shots, with the stage's painted landmark (Assets 138-142) drawn over it.
        private void CreateLandmark(Transform parent, ArenaLayoutVariant variant)
        {
            var polygon = variant.Landmark;

            if (polygon.Length < 3)
            {
                return;
            }

            var min = polygon[0];
            var max = polygon[0];

            foreach (var point in polygon)
            {
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }

            var footprintCentre = (min + max) * 0.5f;
            var footprintSize = max - min;

            // Room for the shadow it casts down and to the right.
            min += new Vector2(0f, LandmarkShadowOffset.y - LandmarkShadowSoftness);
            max += new Vector2(LandmarkShadowOffset.x + LandmarkShadowSoftness, 0f);

            const float pixelsPerUnit = 48f;
            var width = Mathf.CeilToInt((max.x - min.x) * pixelsPerUnit) + 2;
            var height = Mathf.CeilToInt((max.y - min.y) * pixelsPerUnit) + 2;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixels = new Color32[width * height];
            var tint = variant.LandmarkTint;
            var noise = new System.Random(variant.Name.GetHashCode());

            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var point = min + new Vector2((x + 0.5f) / pixelsPerUnit, (y + 0.5f) / pixelsPerUnit);
                    pixels[y * width + x] = ArenaLayoutVariant.Contains(polygon, point)
                        ? LandmarkBlockColour(polygon, point, tint, (float)(noise.NextDouble() - 0.5) * 0.06f)
                        : LandmarkShadowColour(polygon, point);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            texture.hideFlags = HideFlags.DontSave;
            var sprite = TrackSprite(Sprite.Create(texture, new Rect(0f, 0f, width, height), Vector2.zero, pixelsPerUnit));
            var landmark = EnsureChild("Landmark", parent);
            landmark.localPosition = min;
            var renderer = landmark.gameObject.GetOrAdd<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = -8;

            // Assets 138-142: the painted landmark over the block, stretched to the footprint's bounds.
            // The block is the stand-in when the file is missing.
            var art = DebugSpriteFactory.LoadProjectSpriteTrimmed(LandmarkArtPath(ArenaLayoutRuntime.StageIndex), 1f);

            // Playtest 0.3.0 (owner, 2026-12-09): the block's corners showed past the round art as a square "behind
            // the Core". With the art present, only the art is drawn and its own outline blocks, so what looks
            // solid is exactly what blocks; without it the block and its polygon stay the stand-in.
            var solid = LandmarkSolidOutline(art, polygon, ArenaLayoutRuntime.Mirrored);
            ArenaLayoutRuntime.UseSolidLandmark(solid);
            var shape = solid ?? polygon;
            var collider = landmark.gameObject.GetOrAdd<PolygonCollider2D>();
            var local = new Vector2[shape.Length];

            for (var index = 0; index < shape.Length; index++)
            {
                local[index] = shape[index] - min;
            }

            collider.pathCount = 1;
            collider.SetPath(0, local);
            renderer.enabled = solid == null;

            var artTransform = EnsureChild("LandmarkArt", landmark);
            var artRenderer = artTransform.gameObject.GetOrAdd<SpriteRenderer>();
            artRenderer.sprite = art;
            artRenderer.sortingOrder = -7;

            if (art != null)
            {
                artTransform.localPosition = footprintCentre - min;
                // A mirrored layout flips the art by a negative x scale, as LandmarkSolidOutline flips its outline.
                var flip = ArenaLayoutRuntime.Mirrored ? -1f : 1f;
                artTransform.localScale = new Vector3(flip * footprintSize.x / art.bounds.size.x, footprintSize.y / art.bounds.size.y, 1f);
            }
        }

        public static string LandmarkArtPath(int stage) => "Assets/Art/Environment/Arena/stage" + stage + "_landmark.png";

        // The landmark's solid shape in arena space: the outline traced from the art's own alpha (the runtime-made
        // sprite carries no physics shape, seen 2026-12-13), stretched to the polygon's bounds and flipped in a
        // mirrored layout exactly as the art is drawn. Null without readable art: then the polygon blocks.
        public static Vector2[] LandmarkSolidOutline(Sprite art, Vector2[] polygon, bool mirrored)
        {
            var outline = art != null && polygon.Length >= 3 ? TraceRadialOutline(art) : null;

            if (outline == null)
            {
                return null;
            }

            var min = polygon[0];
            var max = polygon[0];

            foreach (var point in polygon)
            {
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }

            var centre = (min + max) * 0.5f;
            var scale = new Vector2((mirrored ? -1f : 1f) * (max.x - min.x) / art.bounds.size.x, (max.y - min.y) / art.bounds.size.y);
            var solid = new Vector2[outline.Length];

            for (var index = 0; index < outline.Length; index++)
            {
                solid[index] = centre + Vector2.Scale(outline[index], scale);
            }

            return solid;
        }

        // shortcut: one ray per angle from the sprite's centre to its last opaque pixel - right for the round,
        // single-mass landmark art (Assets 138-142); a hollow or C-shaped piece would need a real contour trace.
        private static Vector2[] TraceRadialOutline(Sprite sprite, int rays = 64, byte alphaThreshold = 64)
        {
            var texture = sprite.texture;

            if (texture == null || !texture.isReadable)
            {
                return null;
            }

            var rect = sprite.textureRect;
            var pixels = texture.GetPixels32();
            var centre = rect.center;
            var maxRadius = Mathf.Max(rect.width, rect.height) * 0.5f;
            var points = new Vector2[rays];
            var opaqueRays = 0;

            for (var ray = 0; ray < rays; ray++)
            {
                var direction = new Vector2(Mathf.Cos(ray * Mathf.PI * 2f / rays), Mathf.Sin(ray * Mathf.PI * 2f / rays));
                var reach = 0f;

                for (var step = 0f; step <= maxRadius; step += 1f)
                {
                    var pixel = centre + direction * step;
                    var x = Mathf.FloorToInt(pixel.x);
                    var y = Mathf.FloorToInt(pixel.y);

                    if (x < rect.xMin || y < rect.yMin || x >= rect.xMax || y >= rect.yMax)
                    {
                        break;
                    }

                    if (pixels[y * texture.width + x].a > alphaThreshold)
                    {
                        reach = step;
                    }
                }

                opaqueRays += reach > 0f ? 1 : 0;
                points[ray] = direction * reach / sprite.pixelsPerUnit;
            }

            return opaqueRays >= rays / 2 ? points : null;
        }

        // Playtest 0.2.1 (owner): "make it clearer that the block in the middle cannot be walked through".
        // Until the landmark art (Assets 138-142) exists, the stand-in is drawn as a block standing on
        // the floor (mockup A, landmark_solid_mockup.jpg): a lighter top with plate seams and a bright
        // rim, a darker wall band along its lower side, a soft shadow on the floor. Everything but the
        // shadow stays inside the collider's footprint, so what looks solid is exactly what blocks.
        private const float LandmarkWallDepth = 0.5f;
        private const int LandmarkWallSamples = 8;
        private const float LandmarkSeamSpacing = 1.6f;
        private static readonly Vector2 LandmarkShadowOffset = new Vector2(0.3f, -0.4f);
        private const float LandmarkShadowSoftness = 0.3f;

        private static Color LandmarkBlockColour(Vector2[] polygon, Vector2 point, Color tint, float grain)
        {
            // The wall: the band along the footprint's lower edge, where the raised top no longer
            // reaches - darkest at the floor.
            for (var sample = 1; sample <= LandmarkWallSamples; sample++)
            {
                var reach = LandmarkWallDepth * sample / LandmarkWallSamples;

                if (!ArenaLayoutVariant.Contains(polygon, point + Vector2.down * reach))
                {
                    var wall = 0.3f + 0.26f * (reach / LandmarkWallDepth) + grain;
                    return new Color(tint.r * wall, tint.g * wall, tint.b * wall, 1f);
                }
            }

            var rim = DistanceToEdges(polygon, point);
            var shade = rim < 0.07f ? 1.45f
                : rim < 0.18f ? 0.95f
                : 1.12f + grain;

            // Plate seams across the top.
            if (Mathf.Repeat(point.x + point.y * 0.35f, LandmarkSeamSpacing) < 0.05f)
            {
                shade *= 0.8f;
            }

            return new Color(Mathf.Min(1f, tint.r * shade), Mathf.Min(1f, tint.g * shade), Mathf.Min(1f, tint.b * shade), 1f);
        }

        private static Color LandmarkShadowColour(Vector2[] polygon, Vector2 point)
        {
            var caster = point - LandmarkShadowOffset;

            if (!ArenaLayoutVariant.Contains(polygon, caster))
            {
                return new Color(0f, 0f, 0f, 0f);
            }

            var soft = Mathf.Clamp01(DistanceToEdges(polygon, caster) / LandmarkShadowSoftness);
            return new Color(0f, 0f, 0f, 0.5f * soft);
        }

        // The lanes as faint worn paths, so a player can read where a wave will walk. Quads, like
        // everything else here: a LineRenderer's colour did not survive the 2D renderer (cyan bands).
        private void CreateLanePaths(Transform parent, ArenaLayoutVariant variant)
        {
            var root = EnsureChild("LanePathsRoot", parent);
            var sprite = TrackSprite(DebugSpriteFactory.CreateSquare(DebugSpriteFactory.UnitPixelsPerUnit));

            for (var index = 0; index < variant.Edges.Length; index++)
            {
                var edge = variant.Edges[index];
                CreateStrip(root, "Lane_" + index, sprite, variant.Nodes[edge.x], variant.Nodes[edge.y], LaneWidth, LaneTint, -18);
            }
        }

        public static void CreateStrip(Transform parent, string name, Sprite sprite, Vector2 from, Vector2 to, float width, Color color, int sortingOrder)
        {
            var strip = new GameObject(name);
            strip.transform.SetParent(parent, false);
            var along = to - from;
            strip.transform.SetPositionAndRotation((from + to) * 0.5f, Quaternion.Euler(0f, 0f, Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg));
            strip.transform.localScale = new Vector3(along.magnitude + width, width, 1f);
            var renderer = strip.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = sortingOrder;
        }

        // Outside the walls the backdrop is darkened further, so the arena's own shape reads at once.
        // Under the floor tiles (-20), which cover it inside the outline.
        private void CreateOutsideShade(Transform parent, Vector2 arenaSize)
        {
            CreateSpriteVisual(parent, "OutsideShade", TrackSprite(DebugSpriteFactory.CreateSquare(DebugSpriteFactory.UnitPixelsPerUnit)),
                Vector2.zero, arenaSize * 3f, -25, new Color(0.01f, 0.015f, 0.03f, 0.62f), 0f, false);
        }

        // Small cover from the stage's prop cells, rolled on top: never on a lane, a pad, a socket,
        // a gate, the Core or the landmark.
        private void CreateLayoutCover(Transform parent, Texture2D propTexture, Color tint, StageArenaLayoutData layoutData, ArenaLayoutVariant variant, System.Random random)
        {
            _layoutCover.Clear();

            if (propTexture == null)
            {
                return;
            }

            var pool = layoutData != null && layoutData.HasPropPlacements
                ? System.Array.ConvertAll(layoutData.PropPlacements, placement => placement.AtlasCell)
                : MazeBlockerCells;
            var root = EnsureChild("MazeBlockersRoot", parent);
            var wanted = 3 + ArenaLayoutRuntime.StageIndex;
            var size = new Vector2(1.05f, 1.05f);

            for (var attempt = 0; attempt < 400 && _layoutCover.Count < wanted; attempt++)
            {
                var point = RandomPointInBounds(variant.Outline, random);

                if (!IsClearSpot(variant, point, 1.3f) || !FarFrom(_layoutCover, point, 1.8f))
                {
                    continue;
                }

                var cell = pool[random.Next(pool.Length)];
                var childName = "LayoutCover_" + _layoutCover.Count;
                CreateSpriteVisual(root, childName, CreatePropSprite(propTexture, cell), point, size, -7, tint, cell.RotationDegrees);
                EnsureObstacleCollider(root.Find(childName), size * 0.85f);
                _layoutCover.Add(point);
            }
        }

        private readonly List<Vector2> _layoutCover = new List<Vector2>();

        // Where an arena objective may stand: open floor off the lanes.
        private void CollectLayoutWalkable(ArenaLayoutVariant variant)
        {
            _walkableInteriorPositions.Clear();

            for (var y = -20f; y <= 20f; y += 1f)
            {
                for (var x = -20f; x <= 20f; x += 1f)
                {
                    var point = new Vector2(x, y);

                    if (IsClearSpot(variant, point, 1.1f) && FarFrom(_layoutCover, point, 1.3f))
                    {
                        _walkableInteriorPositions.Add(point);
                    }
                }
            }
        }

        private static bool IsClearSpot(ArenaLayoutVariant variant, Vector2 point, float laneClearance)
        {
            if (!ArenaLayoutVariant.Contains(variant.Outline, point) || DistanceToEdges(variant.Outline, point) < 1.1f
                || ArenaLayoutVariant.Contains(variant.Landmark, point) || DistanceToEdges(variant.Landmark, point) < 0.9f)
            {
                return false;
            }

            for (var index = 0; index < variant.Edges.Length; index++)
            {
                var edge = variant.Edges[index];

                if (DistanceToSegment(point, variant.Nodes[edge.x], variant.Nodes[edge.y]) < laneClearance)
                {
                    return false;
                }
            }

            if (!FarFrom(variant.Pads, point, 1.4f) || !FarFrom(variant.CorePads, point, 1.4f) || !FarFrom(variant.FeaturePositions, point, 1.2f))
            {
                return false;
            }

            for (var socket = 0; socket < variant.SocketCount; socket++)
            {
                if (Vector2.Distance(point, variant.SocketPosition(socket)) < 1.4f)
                {
                    return false;
                }
            }

            return Vector2.Distance(point, variant.CorePosition) >= 2f;
        }

        private static bool FarFrom(IReadOnlyList<Vector2> points, Vector2 point, float distance)
        {
            for (var index = 0; index < points.Count; index++)
            {
                if (Vector2.Distance(points[index], point) < distance)
                {
                    return false;
                }
            }

            return true;
        }

        private static Vector2 RandomPointInBounds(Vector2[] polygon, System.Random random)
        {
            var min = polygon[0];
            var max = polygon[0];

            foreach (var point in polygon)
            {
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }

            return new Vector2(min.x + (float)random.NextDouble() * (max.x - min.x), min.y + (float)random.NextDouble() * (max.y - min.y));
        }

        private static float SignedArea(Vector2[] polygon)
        {
            var area = 0f;

            for (var index = 0; index < polygon.Length; index++)
            {
                var a = polygon[index];
                var b = polygon[(index + 1) % polygon.Length];
                area += a.x * b.y - b.x * a.y;
            }

            return area * 0.5f;
        }

        public static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            var along = b - a;
            var t = along.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(point - a, along) / along.sqrMagnitude) : 0f;
            return Vector2.Distance(point, a + along * t);
        }

        private static float DistanceToEdges(Vector2[] polygon, Vector2 point)
        {
            var best = float.MaxValue;

            for (var index = 0; index < polygon.Length; index++)
            {
                best = Mathf.Min(best, DistanceToSegment(point, polygon[index], polygon[(index + 1) % polygon.Length]));
            }

            return best;
        }
    }
}
