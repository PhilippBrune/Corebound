using UnityEngine;

namespace Heartforge.UI.Cards
{
    // The few soft shapes the card face needs that no art file provides: a rounded plate (ribbon,
    // badge, chips, price chip, footer), a rounded outline (selection), a glow behind the card and a
    // shimmer band. Drawn once into small textures and 9-sliced, so they stay crisp at any size.
    public static class CardFaceSprites
    {
        private const int PlateSize = 64;
        private const float PlateRadius = 18f;
        private const int GlowSize = 128;
        private const float GlowInset = 46f;

        private static Sprite _plate;
        private static Sprite _outline;
        private static Sprite _glow;
        private static Sprite _band;

        public static Sprite Plate => _plate != null ? _plate : _plate = Create(DrawRounded(PlateSize, PlateRadius, 0f), 22f);

        public static Sprite Outline => _outline != null ? _outline : _outline = Create(DrawRounded(PlateSize, PlateRadius, 4f), 22f);

        public static Sprite Glow => _glow != null ? _glow : _glow = Create(DrawGlow(), GlowInset + 2f);

        public static Sprite Band => _band != null ? _band : _band = Create(DrawBand(), 0f);

        // A filled circle, for radial-fill countdowns (the intermission ring on the HUD).
        public static Sprite Disc => _disc != null ? _disc : _disc = Create(DrawRounded(PlateSize, PlateSize * 0.5f, 0f), 0f);

        private static Sprite _disc;

        // ringWidth 0 fills the shape; otherwise only a ring of that width along the edge.
        private static Texture2D DrawRounded(int size, float radius, float ringWidth)
        {
            var texture = NewTexture(size, size);
            var pixels = new Color32[size * size];

            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var distance = RoundedRectDistance(x + 0.5f, y + 0.5f, size, size, radius);
                    var alpha = Mathf.Clamp01(0.5f - distance);

                    if (ringWidth > 0f)
                    {
                        alpha *= Mathf.Clamp01(distance + ringWidth + 0.5f);
                    }

                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        // A soft falloff around a rounded rectangle inset by GlowInset, so the 9-slice centre is
        // fully lit and the borders carry the fade.
        private static Texture2D DrawGlow()
        {
            var texture = NewTexture(GlowSize, GlowSize);
            var pixels = new Color32[GlowSize * GlowSize];
            var inner = GlowSize - GlowInset * 2f;

            for (var y = 0; y < GlowSize; y++)
            {
                for (var x = 0; x < GlowSize; x++)
                {
                    var distance = RoundedRectDistance(x + 0.5f - GlowInset, y + 0.5f - GlowInset, inner, inner, 14f);
                    var t = Mathf.Clamp01(distance / (GlowInset - 2f));
                    var alpha = distance <= 0f ? 1f : (1f - t) * (1f - t);
                    pixels[y * GlowSize + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static Texture2D DrawBand()
        {
            const int width = 32;
            const int height = 8;
            var texture = NewTexture(width, height);
            var pixels = new Color32[width * height];

            for (var x = 0; x < width; x++)
            {
                var u = (x + 0.5f) / width * 2f - 1f;
                var alpha = Mathf.Exp(-u * u * 4f);

                for (var y = 0; y < height; y++)
                {
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        // Signed distance to a rounded rectangle spanning (0,0)-(width,height): negative inside.
        private static float RoundedRectDistance(float x, float y, float width, float height, float radius)
        {
            var qx = Mathf.Abs(x - width * 0.5f) - (width * 0.5f - radius);
            var qy = Mathf.Abs(y - height * 0.5f) - (height * 0.5f - radius);
            var outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
        }

        private static Texture2D NewTexture(int width, int height)
        {
            return new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
        }

        private static Sprite Create(Texture2D texture, float border)
        {
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }
    }
}
