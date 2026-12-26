using System.Collections.Generic;
using System.IO;
using Heartforge.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Heartforge.EditorTools
{
    // COMBAT_HUD_READABILITY_2026-10-20 (owner 2026-10-21: all recommendations): writes the new combat
    // HUD into HUDCanvas.unity - the old status box opened into four groups (Vitals top-left,
    // WaveBlock top-centre, Economy top-right, IntermissionBar bottom-centre), found by
    // CombatHudPresenter - and moves OverlayCanvas's notification strip and HUDCanvas's wave banner
    // below the wave block so the three never sit on each other (Open Topics 3.0). Layout stays
    // scene-driven: run once, then edit the scenes. Running it again re-applies these positions.
    //
    // The old labels (Currency, PlayerHealth, CoreHealth, Wave, StateInfo) stay as hidden children:
    // WaveStatePresenter binds them and the autopilot's HUD probe reads them. TowerInfo moves above
    // the intermission bar; WaveStatePresenter keeps it hidden under this layout (TOWERS_AND_MAP
    // P2-1 put its content beside the tower).
    //
    // Without a dialog: "apply" in HudLayoutRequest.txt. Logs [HudLayout].
    [InitializeOnLoad]
    public static class HudLayoutTool
    {
        private const string HudScenePath = "Assets/Scenes/HUDCanvas.unity";
        private const string OverlayScenePath = "Assets/Scenes/OverlayCanvas.unity";
        private const string RequestFilePath = "HudLayoutRequest.txt";

        private static readonly Color PlateColor = new Color(0.05f, 0.07f, 0.11f, 0.84f);
        private static readonly Color LabelColor = new Color(0.72f, 0.77f, 0.85f, 1f);
        private static readonly Color InkColor = new Color(0.97f, 0.95f, 0.9f, 1f);
        private static readonly Color TrackColor = new Color(0.03f, 0.04f, 0.07f, 0.9f);
        private static readonly Color ScrapColor = new Color(1f, 0.86f, 0.55f, 1f);

        private static readonly string[] HiddenLabels = { "Currency", "PlayerHealth", "CoreHealth", "Wave", "StateInfo" };

        private const float WaveBlockBottom = 64f;
        // The wave banner ("Wave 4", "Boss Defeated") stays at its old height, over the wave block
        // it repeats for the two seconds it shows; under the block it covered the Core in Stage 1
        // (capture 2026-10-21). The notification strip goes below the banner, so the two never
        // overlap (Open Topics 3.0).
        private const float BannerTop = 28f;
        private const float BannerHeight = 213f;
        private const float NotificationTop = BannerTop + BannerHeight + 10f;

        private static double _nextPoll;

        static HudLayoutTool()
        {
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
        }

        [MenuItem("Heartforge/UI/Apply Combat HUD Layout")]
        private static void ApplyFromMenu()
        {
            if (EditorUtility.DisplayDialog("Combat HUD Layout",
                    "Writes the combat HUD layout into HUDCanvas.unity and moves the notification strip in OverlayCanvas.unity. Positions you changed by hand there are replaced.",
                    "Apply", "Cancel"))
            {
                Debug.Log("[HudLayout] " + Apply());
            }
        }

        private static void Poll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.timeSinceStartup < _nextPoll)
            {
                return;
            }

            _nextPoll = EditorApplication.timeSinceStartup + 1.0;

            if (!File.Exists(RequestFilePath))
            {
                return;
            }

            string command;

            try
            {
                command = File.ReadAllText(RequestFilePath).Trim().ToLowerInvariant();
                File.WriteAllText(RequestFilePath, string.Empty);
            }
            catch (IOException)
            {
                return;
            }

            if (command != "apply")
            {
                return;
            }

            try
            {
                Debug.Log("[HudLayout] " + Apply());
            }
            catch (System.Exception exception)
            {
                Debug.LogError("[HudLayout] FAILED: " + exception);
            }
        }

        private static string Apply()
        {
            return EditScene(HudScenePath, LayoutHud) + "; " + EditScene(OverlayScenePath, LayoutOverlay);
        }

        private static string EditScene(string path, System.Func<Scene, string> edit)
        {
            var scene = SceneManager.GetSceneByPath(path);
            var openedHere = false;

            if (!scene.IsValid() || !scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                openedHere = true;
            }
            else if (scene.isDirty)
            {
                return Path.GetFileName(path) + ": SKIPPED, it has unsaved changes - save or discard them first";
            }

            try
            {
                var result = edit(scene);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                return Path.GetFileName(path) + ": " + result;
            }
            finally
            {
                if (openedHere)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static string LayoutHud(Scene scene)
        {
            var canvas = FindRoot(scene, "HUDCanvas");
            var hud = canvas != null ? canvas.Find("HUD") as RectTransform : null;

            if (hud == null)
            {
                return "FAILED, no HUDCanvas/HUD";
            }

            // The root now spans the screen; the groups sit in its corners.
            hud.anchorMin = Vector2.zero;
            hud.anchorMax = Vector2.one;
            hud.pivot = new Vector2(0.5f, 0.5f);
            hud.offsetMin = Vector2.zero;
            hud.offsetMax = Vector2.zero;
            hud.localScale = Vector3.one;

            // The old frame stays bound (WaveStatePresenter toggles its GameObject), only unseen.
            var frame = hud.Find("HUD_Frame_Panel");

            if (frame != null && frame.GetComponent<Image>() != null)
            {
                frame.GetComponent<Image>().enabled = false;
            }

            foreach (var name in HiddenLabels)
            {
                var label = hud.Find(name);

                if (label != null)
                {
                    label.gameObject.SetActive(false);
                }
            }

            var towerInfo = hud.Find("TowerInfo") as RectTransform;

            // Above the intermission bar, bottom-right: the bottom centre belongs to the build card
            // and its own hints in an intermission (first capture, 2026-10-21).
            if (towerInfo != null)
            {
                Place(towerInfo, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-22f, 98f), new Vector2(900f, 26f));
                StyleText(towerInfo.GetComponent<Text>(), 16, FontStyle.Normal, InkColor, TextAnchor.MiddleRight);
            }

            BuildVitals(hud);
            BuildWaveBlock(hud);
            BuildEconomy(hud);
            BuildIntermissionBar(hud);

            var banner = canvas.Find("WaveBanner") as RectTransform;

            if (banner != null)
            {
                PlaceTop(banner, BannerTop);
            }

            return "saved, four groups; wave banner top at " + BannerTop;
        }

        private static string LayoutOverlay(Scene scene)
        {
            var root = FindRoot(scene, "NotificationCanvas");
            var panel = root != null ? root.Find("NotificationPanel") as RectTransform : null;

            if (panel == null)
            {
                return "FAILED, no NotificationCanvas/NotificationPanel";
            }

            PlaceTop(panel, NotificationTop);
            return "saved, notification strip top at " + NotificationTop + " (under the wave banner)";
        }

        private static void BuildVitals(RectTransform hud)
        {
            var group = Group(hud, "Vitals", new Vector2(0f, 1f), new Vector2(22f, -18f), new Vector2(448f, 146f));
            Plate(group);
            Label(group, "PlayerLabel", new Vector2(0f, 1f), new Vector2(22f, -12f), new Vector2(240f, 24f), 17, FontStyle.Bold, LabelColor, TextAnchor.MiddleLeft, "PLAYER");
            Label(group, "PlayerValue", new Vector2(1f, 1f), new Vector2(-22f, -9f), new Vector2(140f, 30f), 23, FontStyle.Bold, InkColor, TextAnchor.MiddleRight, "100%");
            Bar(group, "PlayerBar", new Vector2(0f, 1f), new Vector2(22f, -40f), new Vector2(404f, 16f));
            Label(group, "CoreLabel", new Vector2(0f, 1f), new Vector2(22f, -64f), new Vector2(240f, 24f), 17, FontStyle.Bold, LabelColor, TextAnchor.MiddleLeft, "CORE");
            Label(group, "CoreValue", new Vector2(1f, 1f), new Vector2(-22f, -61f), new Vector2(140f, 30f), 23, FontStyle.Bold, InkColor, TextAnchor.MiddleRight, "100%");
            Bar(group, "CoreBar", new Vector2(0f, 1f), new Vector2(22f, -92f), new Vector2(404f, 16f));
            // Playtest 2026-12-09 D5: the stage and wave line lives here now; the top centre keeps the enemy bar.
            Label(group, "WaveTitle", new Vector2(0f, 1f), new Vector2(22f, -114f), new Vector2(404f, 24f), 17, FontStyle.Bold, InkColor, TextAnchor.MiddleLeft, "STAGE  ·  WAVE 1 / 6");
        }

        private static void BuildWaveBlock(RectTransform hud)
        {
            var group = Group(hud, "WaveBlock", new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(420f, WaveBlockBottom - 14f));
            Plate(group);

            // The title moved into Vitals (D5); a scene applied before that still carries it.
            var oldTitle = group.Find("Title");

            if (oldTitle != null)
            {
                Object.DestroyImmediate(oldTitle.gameObject);
            }

            Bar(group, "Bar", new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(380f, 10f));
            Label(group, "Left", new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(400f, 22f), 16, FontStyle.Normal, LabelColor, TextAnchor.MiddleCenter, "6 left");
        }

        private static void BuildEconomy(RectTransform hud)
        {
            var group = Group(hud, "Economy", new Vector2(1f, 1f), new Vector2(-22f, -18f), new Vector2(258f, 66f));
            Plate(group);
            var icon = EnsureChild<Image>(group, "ScrapIcon");
            Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(46f, 46f));
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            Label(group, "ScrapText", new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(170f, 50f), 36, FontStyle.Bold, ScrapColor, TextAnchor.MiddleRight, "0");

            // Under the counter, right-aligned to it, outside the plate.
            Label(group, "Feed0", new Vector2(1f, 0f), new Vector2(0f, -8f), new Vector2(460f, 24f), 17, FontStyle.Normal, InkColor, TextAnchor.MiddleRight, string.Empty, new Vector2(1f, 1f));
            Label(group, "Feed1", new Vector2(1f, 0f), new Vector2(0f, -32f), new Vector2(460f, 24f), 16, FontStyle.Normal, InkColor, TextAnchor.MiddleRight, string.Empty, new Vector2(1f, 1f));
        }

        private static void BuildIntermissionBar(RectTransform hud)
        {
            // Bottom-right: the bottom centre is the build card's in an intermission and the boss
            // panel's in a fight; the weapon strip owns bottom-left.
            var group = Group(hud, "IntermissionBar", new Vector2(1f, 0f), new Vector2(-22f, 24f), new Vector2(680f, 66f));
            Plate(group);
            var ring = EnsureChild<Image>(group, "Ring");
            Place(ring.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(34f, 34f));
            ring.color = new Color(1f, 0.82f, 0.48f, 0.9f);
            ring.raycastTarget = false;
            Label(group, "Glyphs", new Vector2(0f, 1f), new Vector2(62f, -6f), new Vector2(600f, 30f), 19, FontStyle.Normal, InkColor, TextAnchor.MiddleLeft, string.Empty).supportRichText = true;
            Label(group, "Factory", new Vector2(0f, 0f), new Vector2(62f, 6f), new Vector2(600f, 22f), 15, FontStyle.Normal, LabelColor, TextAnchor.MiddleLeft, string.Empty);

            // Shown by CombatHudPresenter during an intermission only.
            group.gameObject.SetActive(false);
        }

        private static RectTransform Group(RectTransform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var group = EnsureRect(parent, name);
            Place(group, anchor, anchor, position, size);
            return group;
        }

        private static void Plate(RectTransform group)
        {
            var plate = EnsureChild<Image>(group, "Plate");
            plate.transform.SetSiblingIndex(0);
            var rect = plate.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            plate.color = PlateColor;
            plate.type = Image.Type.Sliced;
            plate.pixelsPerUnitMultiplier = 1.4f;
            plate.raycastTarget = false;
        }

        private static void Bar(RectTransform group, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var track = EnsureChild<Image>(group, name);
            Place(track.rectTransform, anchor, anchor, position, size);
            track.color = TrackColor;
            track.raycastTarget = false;
            var fill = EnsureChild<Image>(track.rectTransform, "Fill");
            var rect = fill.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0f, 0.5f);
            rect.offsetMin = new Vector2(2f, 2f);
            rect.offsetMax = new Vector2(-2f, -2f);
            fill.color = Color.white;
            fill.raycastTarget = false;
        }

        private static Text Label(RectTransform group, string name, Vector2 anchor, Vector2 position, Vector2 size, int fontSize, FontStyle style, Color color, TextAnchor alignment, string text, Vector2? pivot = null)
        {
            var label = EnsureChild<Text>(group, name);
            Place(label.rectTransform, anchor, pivot ?? anchor, position, size);
            label.font = UIFontResolver.Resolve();
            label.text = text;
            StyleText(label, fontSize, style, color, alignment);
            return label;
        }

        private static void StyleText(Text text, int fontSize, FontStyle style, Color color, TextAnchor alignment)
        {
            if (text == null)
            {
                return;
            }

            text.fontSize = fontSize;
            text.fontStyle = style;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.resizeTextForBestFit = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;

            if (text.GetComponent<Shadow>() == null)
            {
                var shadow = text.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.75f);
                shadow.effectDistance = new Vector2(1.5f, -1.5f);
            }
        }

        // Keeps the element's pivot and puts its top edge at the given distance below the screen top.
        private static void PlaceTop(RectTransform rect, float top)
        {
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -top - (1f - rect.pivot.y) * rect.sizeDelta.y);
        }

        private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
        }

        private static RectTransform EnsureRect(RectTransform parent, string name)
        {
            var existing = parent.Find(name) as RectTransform;

            if (existing != null)
            {
                return existing;
            }

            var gameObject = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            gameObject.transform.SetParent(parent, false);
            return (RectTransform)gameObject.transform;
        }

        private static T EnsureChild<T>(RectTransform parent, string name) where T : Graphic
        {
            var rect = EnsureRect(parent, name);
            rect.gameObject.GetOrAdd<CanvasRenderer>();
            return rect.gameObject.GetOrAdd<T>();
        }

        private static Transform FindRoot(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == name)
                {
                    return root.transform;
                }
            }

            return null;
        }
    }
}
