using System.Collections.Generic;
using UnityEngine;

namespace Heartforge.Gameplay.Combat
{
    // PLAYTEST_2026-12-17 O5 / D9: an enemy's death as a short procedural animation, with no new art - a white
    // flash of its own sprite, then a shrink and tip-over with a fade, and sparks plus the old death burst in the
    // enemy's colour. The enemy object itself still goes inactive on the death event (EnemyRuntimeController),
    // so rewards, wave counts and the splitter are untouched; what lingers is a pooled copy of its look that has
    // no collider and no behaviour. 30+ deaths in a frame (Nova ring, mines, Stage 5) reuse pooled ghosts.
    public sealed class EnemyDeathGhosts : MonoBehaviour
    {
        public const float Seconds = 0.3f;
        public const float FlashSeconds = 0.08f;
        public const float EndScale = 0.35f;
        public const float PopScale = 1.12f;
        public const float TipDegrees = 70f;
        public const int MaxSparks = 6;
        private const int PrewarmCount = 32;
        private const int SilhouetteMaxSide = 64;
        private const float SparkSize = 0.16f;
        private const float SparkSpeed = 4.5f;
        private const float BurstSize = 0.62f;
        private const int BurstSortingOrder = 46;
        private const float BurstTintShare = 0.5f;

        private sealed class Ghost
        {
            public GameObject Root;
            public SpriteRenderer Body;
            public SpriteRenderer Burst;
            public SpriteRenderer[] Sparks;
            public Vector2[] SparkVelocity;
            public Sprite Real;
            public Sprite Silhouette;
            public Color Rest;
            public Color Tint;
            public Vector3 BaseScale;
            public float BaseAngle;
            public float TipSign;
            public float Intensity;
            public int SparkCount;
            public float Age;
        }

        private struct Look
        {
            public Sprite Silhouette;
            public Color Tint;
        }

        private static EnemyDeathGhosts s_instance;
        private static readonly List<Ghost> Active = new List<Ghost>();
        private static readonly Stack<Ghost> Free = new Stack<Ghost>();
        private static readonly Dictionary<Sprite, Look> Looks = new Dictionary<Sprite, Look>();
        private static Sprite s_burstSprite;
        private static Sprite s_sparkSprite;
        private static int s_frame = -1;
        private static int s_deathsThisFrame;

        // For the autopilot's per-stage line: deaths drawn, the most in one frame, what the busiest frame's
        // spawns cost, and how many ghosts the pool ever built.
        public static int DebugDeaths { get; private set; }
        public static int DebugPeakPerFrame { get; private set; }
        public static double DebugPeakFrameMs { get; private set; }
        public static int DebugCreated { get; private set; }
        public static int DebugActive => Active.Count;
        // The slowest silhouette build (once per enemy sprite, on its first death).
        public static double DebugSlowestLookMs { get; private set; }
        private static double s_frameMs;

        // ---- The curve, pure so the tests can read it ----

        public static bool IsFlashing(float age) => age < FlashSeconds;

        private static float FadeProgress(float age) => Mathf.Clamp01((age - FlashSeconds) / (Seconds - FlashSeconds));

        public static float ScaleAt(float age)
        {
            if (IsFlashing(age))
            {
                return Mathf.Lerp(1f, PopScale, age / FlashSeconds);
            }

            var progress = FadeProgress(age);
            return Mathf.Lerp(PopScale, EndScale, progress * (2f - progress));
        }

        public static float AlphaAt(float age)
        {
            var progress = FadeProgress(age);
            return 1f - progress * progress;
        }

        public static float TiltAt(float age)
        {
            var progress = FadeProgress(age);
            return TipDegrees * progress * progress;
        }

        // D6 of 0.3.1: Low (0) draws the flash, the fade and the burst; Medium half the sparks, High all.
        public static int SparkCountFor(int qualityLevel) => qualityLevel <= 0 ? 0 : qualityLevel == 1 ? MaxSparks / 2 : MaxSparks;

        // The figure's colour: an alpha- and saturation-weighted mean pushed to full brightness, so a dark
        // sprite still gives a bright spark of its hue. White when nothing is opaque.
        public static Color VividAverage(Color32[] pixels)
        {
            float r = 0f, g = 0f, b = 0f, weight = 0f;

            for (var index = 0; index < pixels.Length; index++)
            {
                var pixel = (Color)pixels[index];
                var max = Mathf.Max(pixel.r, Mathf.Max(pixel.g, pixel.b));
                var min = Mathf.Min(pixel.r, Mathf.Min(pixel.g, pixel.b));
                var w = pixel.a * (0.15f + (max > 0f ? (max - min) / max : 0f));
                r += pixel.r * w;
                g += pixel.g * w;
                b += pixel.b * w;
                weight += w;
            }

            var peak = Mathf.Max(r, Mathf.Max(g, b));
            return weight <= 0f || peak <= 0f ? Color.white : new Color(r / peak, g / peak, b / peak, 1f);
        }

        // ---- Spawning ----

        public static void Configure(Sprite burstSprite, Sprite sparkSprite)
        {
            s_burstSprite = burstSprite;
            s_sparkSprite = sparkSprite;
        }

        // Builds the pool up front (scene load), so the first wave's deaths do not create GameObjects.
        public static void Prewarm()
        {
            EnsureRunner();

            while (Free.Count + Active.Count < PrewarmCount)
            {
                Free.Push(Create());
            }
        }

        public static void Spawn(SpriteRenderer source, Color restColor, Vector2 hitDirection, Color fallbackTint, float intensity, int qualityLevel)
        {
            if (source == null)
            {
                return;
            }

            var started = System.Diagnostics.Stopwatch.GetTimestamp();
            EnsureRunner();
            var ghost = Free.Count > 0 ? Free.Pop() : Create();
            var look = LookOf(source.sprite, fallbackTint);
            var sourceTransform = source.transform;

            ghost.Real = source.sprite;
            ghost.Silhouette = look.Silhouette;
            ghost.Rest = restColor;
            ghost.Tint = new Color(look.Tint.r * restColor.r, look.Tint.g * restColor.g, look.Tint.b * restColor.b, 1f);
            ghost.BaseScale = sourceTransform.lossyScale;
            ghost.BaseAngle = sourceTransform.eulerAngles.z;
            ghost.TipSign = hitDirection.x > 0.01f ? -1f : hitDirection.x < -0.01f ? 1f : (Random.value < 0.5f ? -1f : 1f);
            ghost.Intensity = intensity;
            ghost.SparkCount = SparkCountFor(qualityLevel);
            ghost.Age = 0f;

            ghost.Root.transform.position = sourceTransform.position;
            if (source.sharedMaterial != null)
            {
                ghost.Body.sharedMaterial = source.sharedMaterial;
            }

            ghost.Body.flipX = source.flipX;
            ghost.Body.flipY = source.flipY;
            ghost.Body.sortingLayerID = source.sortingLayerID;
            ghost.Body.sortingOrder = source.sortingOrder;
            ghost.Burst.sprite = s_burstSprite;
            ghost.Burst.enabled = s_burstSprite != null;
            var burstTint = Color.Lerp(Color.white, ghost.Tint, BurstTintShare);
            ghost.Burst.color = new Color(burstTint.r, burstTint.g, burstTint.b, intensity);

            var turn = Random.value * 360f;

            for (var index = 0; index < ghost.Sparks.Length; index++)
            {
                var spark = ghost.Sparks[index];
                var shown = index < ghost.SparkCount && s_sparkSprite != null;
                spark.enabled = shown;

                if (!shown)
                {
                    continue;
                }

                spark.sprite = s_sparkSprite;
                spark.transform.localPosition = Vector3.zero;
                var angle = (turn + 360f * index / ghost.SparkCount + Random.Range(-15f, 15f)) * Mathf.Deg2Rad;
                ghost.SparkVelocity[index] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (SparkSpeed * Random.Range(0.7f, 1.2f));
            }

            ghost.Root.SetActive(true);
            Animate(ghost);
            Active.Add(ghost);
            Count(System.Diagnostics.Stopwatch.GetTimestamp() - started);
        }

        private static void Count(long ticks)
        {
            if (Time.frameCount != s_frame)
            {
                s_frame = Time.frameCount;
                s_deathsThisFrame = 0;
                s_frameMs = 0d;
            }

            DebugDeaths++;
            s_deathsThisFrame++;
            s_frameMs += ticks * 1000d / System.Diagnostics.Stopwatch.Frequency;

            if (s_deathsThisFrame > DebugPeakPerFrame)
            {
                DebugPeakPerFrame = s_deathsThisFrame;
                DebugPeakFrameMs = s_frameMs;
            }
        }

        // ---- Animation ----

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        public static void Tick(float deltaTime)
        {
            for (var index = Active.Count - 1; index >= 0; index--)
            {
                var ghost = Active[index];

                // A scene unload can take the pool's objects with it in Edit Mode; drop those.
                if (ghost.Root == null)
                {
                    Active.RemoveAt(index);
                    continue;
                }

                ghost.Age += deltaTime;

                if (ghost.Age >= Seconds)
                {
                    ghost.Root.SetActive(false);
                    Active.RemoveAt(index);
                    Free.Push(ghost);
                    continue;
                }

                for (var spark = 0; spark < ghost.SparkCount; spark++)
                {
                    ghost.Sparks[spark].transform.localPosition += (Vector3)(ghost.SparkVelocity[spark] * deltaTime);
                }

                Animate(ghost);
            }
        }

        private static void Animate(Ghost ghost)
        {
            var age = ghost.Age;
            var flashing = IsFlashing(age) && ghost.Silhouette != null;
            ghost.Body.sprite = flashing ? ghost.Silhouette : ghost.Real;
            ghost.Body.color = flashing ? Color.white : new Color(ghost.Rest.r, ghost.Rest.g, ghost.Rest.b, AlphaAt(age));
            ghost.Body.transform.localScale = ghost.BaseScale * ScaleAt(age);
            ghost.Body.transform.localRotation = Quaternion.Euler(0f, 0f, ghost.BaseAngle + ghost.TipSign * TiltAt(age));

            var progress = Mathf.Clamp01(age / Seconds);
            var eased = 1f - (1f - progress) * (1f - progress);
            var burstScale = Mathf.Lerp(0.05f, BurstSize * ghost.Intensity, eased);
            ghost.Burst.transform.localScale = new Vector3(burstScale, burstScale, 1f);
            var burst = ghost.Burst.color;
            ghost.Burst.color = new Color(burst.r, burst.g, burst.b, ghost.Intensity * (1f - progress));

            var sparkScale = SparkSize * ghost.Intensity * (1f - 0.6f * progress);
            var sparkColor = new Color(ghost.Tint.r, ghost.Tint.g, ghost.Tint.b, ghost.Intensity * (1f - progress * progress));

            for (var index = 0; index < ghost.SparkCount; index++)
            {
                ghost.Sparks[index].transform.localScale = new Vector3(sparkScale, sparkScale, 1f);
                ghost.Sparks[index].color = sparkColor;
            }
        }

        // ---- Pool ----

        private static void EnsureRunner()
        {
            if (s_instance != null)
            {
                return;
            }

            // Ghosts built under a runner that is gone went with it.
            Active.Clear();
            Free.Clear();
            var runner = new GameObject("EnemyDeathGhosts");

            if (Application.isPlaying)
            {
                DontDestroyOnLoad(runner);
            }
            else
            {
                runner.hideFlags = HideFlags.DontSave;
            }

            s_instance = runner.AddComponent<EnemyDeathGhosts>();
        }

        private static Ghost Create()
        {
            DebugCreated++;
            var root = new GameObject("EnemyDeathGhost");
            root.transform.SetParent(s_instance.transform, false);
            root.SetActive(false);
            var ghost = new Ghost
            {
                Root = root,
                Body = Child(root, "Body", 0),
                Burst = Child(root, "Burst", BurstSortingOrder),
                Sparks = new SpriteRenderer[MaxSparks],
                SparkVelocity = new Vector2[MaxSparks],
            };

            for (var index = 0; index < MaxSparks; index++)
            {
                ghost.Sparks[index] = Child(root, "Spark", BurstSortingOrder);
            }

            return ghost;
        }

        private static SpriteRenderer Child(GameObject root, string name, int sortingOrder)
        {
            var child = new GameObject(name);
            child.transform.SetParent(root.transform, false);
            var renderer = child.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = sortingOrder;
            return renderer;
        }

        // Test hook: drops the pool and its counters.
        public static void DebugReset()
        {
            if (s_instance != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(s_instance.gameObject);
                }
                else
                {
                    DestroyImmediate(s_instance.gameObject);
                }
            }

            s_instance = null;
            Active.Clear();
            Free.Clear();
            DebugCreated = 0;
            DebugDeaths = 0;
            DebugPeakPerFrame = 0;
            DebugPeakFrameMs = 0d;
            DebugSlowestLookMs = 0d;
        }

        // ---- Silhouette and colour, once per sprite ----

        // The enemy bullet's rims (B2b) reuse the white figure: a multiplied tint of the red art cannot draw a light edge.
        public static Sprite SilhouetteOf(Sprite sprite)
        {
            return LookOf(sprite, Color.white).Silhouette;
        }

        // A white copy of the figure for the flash (a multiplied tint cannot turn a sprite white), drawn at
        // up to 64 px - it shows for 0.08 s - with the same pivot and world size, and the figure's colour.
        // Needs a readable texture, which every runtime-loaded art file is; anything else skips the flash.
        // shortcut: built on a sprite's first death (2.4 ms at most in a 5-stage probe, 2026-12-17), so each new
        // enemy art costs one frame that much once; build it when the enemy spawns if a profile shows that frame.
        private static Look LookOf(Sprite sprite, Color fallbackTint)
        {
            if (sprite == null)
            {
                return new Look { Tint = fallbackTint };
            }

            if (Looks.TryGetValue(sprite, out var cached))
            {
                return cached;
            }

            var started = System.Diagnostics.Stopwatch.GetTimestamp();
            var look = new Look { Tint = fallbackTint };
            var texture = sprite.texture;

            if (texture != null && texture.isReadable && !sprite.packed)
            {
                var rect = sprite.rect;
                var scale = Mathf.Min(1f, SilhouetteMaxSide / Mathf.Max(rect.width, rect.height));
                var width = Mathf.Max(1, Mathf.RoundToInt(rect.width * scale));
                var height = Mathf.Max(1, Mathf.RoundToInt(rect.height * scale));
                var samples = new Color32[width * height];
                var white = new Color32[width * height];

                for (var y = 0; y < height; y++)
                {
                    for (var x = 0; x < width; x++)
                    {
                        var u = (rect.x + (x + 0.5f) / width * rect.width) / texture.width;
                        var v = (rect.y + (y + 0.5f) / height * rect.height) / texture.height;
                        var pixel = (Color32)texture.GetPixelBilinear(u, v);
                        samples[y * width + x] = pixel;
                        white[y * width + x] = new Color32(255, 255, 255, pixel.a);
                    }
                }

                var silhouette = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = sprite.name + "_flash", hideFlags = HideFlags.DontSave };
                silhouette.SetPixels32(white);
                silhouette.Apply(false, true);
                var pivot = new Vector2(sprite.pivot.x / rect.width, sprite.pivot.y / rect.height);
                look.Silhouette = Sprite.Create(silhouette, new Rect(0f, 0f, width, height), pivot, sprite.pixelsPerUnit * width / rect.width, 0u, SpriteMeshType.FullRect);
                look.Silhouette.hideFlags = HideFlags.DontSave;
                look.Tint = VividAverage(samples);
            }

            Looks[sprite] = look;
            var milliseconds = (System.Diagnostics.Stopwatch.GetTimestamp() - started) * 1000d / System.Diagnostics.Stopwatch.Frequency;
            DebugSlowestLookMs = System.Math.Max(DebugSlowestLookMs, milliseconds);
            return look;
        }
    }
}
