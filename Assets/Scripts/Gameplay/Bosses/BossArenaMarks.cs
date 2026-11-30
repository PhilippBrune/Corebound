using Heartforge.Gameplay.Shared;
using UnityEngine;

namespace Heartforge.Gameplay.Bosses
{
    // The world marks the signature attacks draw: filled discs, outlines, lanes and lines. One-unit
    // quads and the shared disc sprite, the same default sprite material WorldRing relies on, so
    // nothing needs a shader found by name (URP 2D).
    public static class BossArenaMarks
    {
        // The arena floor and props sit at -10..-6 and the boss shape telegraph just under the boss;
        // lingering zones go under the telegraphs, both under every projectile (WeaponLoadout.md).
        public const int ZoneOrder = -5;
        public const int TelegraphOrder = -4;

        public static readonly Color DangerColor = new Color(1f, 0.32f, 0.2f, 1f);
        public static readonly Color FrostColor = new Color(0.82f, 0.94f, 1f, 1f);
        public static readonly Color HeatColor = new Color(1f, 0.55f, 0.18f, 1f);
        public static readonly Color ReactorColor = new Color(0.45f, 0.85f, 1f, 1f);
        public static readonly Color SiphonColor = new Color(1f, 0.82f, 0.3f, 1f);

        private static Sprite _unitSprite;
        private static Sprite _discSprite;

        public static SpriteRenderer Disc(Transform parent, Vector2 centre, float radius, Color color, int order = TelegraphOrder)
        {
            var renderer = CreateRenderer("BossMarkDisc", parent, ResolveDisc(), color, order);
            var size = renderer.sprite.bounds.size.x;
            renderer.transform.position = centre;
            renderer.transform.localScale = Vector3.one * (size > Mathf.Epsilon ? radius * 2f / size : radius * 2f);
            return renderer;
        }

        public static Transform Outline(Transform parent, Vector2 centre, float radius, Color color, bool dashed, int order = TelegraphOrder)
        {
            var count = Mathf.Clamp(Mathf.RoundToInt(radius * 9f), 16, 72);
            var ring = WorldRing.Build("BossMarkOutline", radius, 0f, 360f, count, 0.07f, 0, order, out var segments, dashed ? 0.5f : 0.92f);
            ring.SetParent(parent, false);
            ring.position = centre;
            SetColor(segments, color);
            return ring;
        }

        // An arc of the circle around centre, from startDegrees anticlockwise over spanDegrees.
        public static Transform Arc(Transform parent, Vector2 centre, float radius, float spanDegrees, Color color, int order = TelegraphOrder)
        {
            var ring = WorldRing.Build("BossMarkArc", radius, 0f, spanDegrees, Mathf.Max(4, Mathf.RoundToInt(spanDegrees / 9f)), 0.08f, 0, order, out var segments, 0.55f);
            ring.SetParent(parent, false);
            ring.position = centre;
            SetColor(segments, color);
            return ring;
        }

        // A rectangle that starts at from and runs length along direction.
        public static SpriteRenderer Lane(Transform parent, Vector2 from, Vector2 direction, float length, float width, Color color, int order = ZoneOrder)
        {
            var renderer = CreateRenderer("BossMarkLane", parent, ResolveUnit(), color, order);
            PlaceLane(renderer, from, direction, length, width);
            return renderer;
        }

        public static void PlaceLane(SpriteRenderer renderer, Vector2 from, Vector2 direction, float length, float width)
        {
            if (renderer == null)
            {
                return;
            }

            direction = direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector2.down;
            var t = renderer.transform;
            t.position = from + direction * (length * 0.5f);
            t.rotation = Quaternion.Euler(0f, 0f, BossSignatureMath.AngleOf(direction));
            t.localScale = new Vector3(Mathf.Max(0.01f, length), width, 1f);
        }

        public static void SetAlpha(SpriteRenderer renderer, float alpha)
        {
            if (renderer != null)
            {
                var color = renderer.color;
                renderer.color = new Color(color.r, color.g, color.b, alpha);
            }
        }

        public static void Remove(Component mark)
        {
            if (mark != null)
            {
                Remove(mark.gameObject);
            }
        }

        // Deactivated first: Destroy is deferred to the end of the frame (CLAUDE.md).
        public static void Remove(GameObject mark)
        {
            if (mark != null)
            {
                mark.SetActive(false);
                Object.Destroy(mark);
            }
        }

        public static Sprite ResolveUnit()
        {
            return _unitSprite != null ? _unitSprite : (_unitSprite = DebugSpriteFactory.CreateSquare(DebugSpriteFactory.UnitPixelsPerUnit));
        }

        // A one-unit disc with a hard rim: the soft shadow disc fades out long before its edge, and a
        // telegraph has to show exactly where the hit lands.
        public static Sprite ResolveDisc()
        {
            if (_discSprite != null)
            {
                return _discSprite;
            }

            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            var centre = (size - 1) * 0.5f;

            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var distance = Mathf.Sqrt((x - centre) * (x - centre) + (y - centre) * (y - centre)) / centre;
                    var alpha = Mathf.Clamp01((1f - distance) / 0.06f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            texture.hideFlags = HideFlags.DontSaveInEditor;
            _discSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
            _discSprite.hideFlags = HideFlags.DontSaveInEditor;
            return _discSprite;
        }

        private static SpriteRenderer CreateRenderer(string name, Transform parent, Sprite sprite, Color color, int order)
        {
            var renderer = new GameObject(name).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent, false);
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = order;
            return renderer;
        }

        private static void SetColor(SpriteRenderer[] segments, Color color)
        {
            for (var index = 0; index < segments.Length; index++)
            {
                segments[index].color = color;
            }
        }
    }
}
