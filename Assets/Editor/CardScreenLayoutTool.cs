using System.Collections.Generic;
using System.IO;
using Heartforge.Gameplay.Shop;
using Heartforge.UI;
using Heartforge.UI.Cards;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Heartforge.EditorTools
{
    // REWARD_SHOP_READABILITY_2026-10-19, P4-1: writes the new reward and shop layout into
    // RewardCanvas.unity and ShopCanvas.unity - one frame less (the panel art is switched off), the
    // cards about a third larger and further apart, a CardFace prefab in every slot, a header plate,
    // a footer plate for the build preview and a glyph bar. Layout stays scene-driven (CLAUDE.md):
    // this runs once, and from then on the scenes and the prefab are what you edit. Running it again
    // re-applies these positions, so it asks first from the menu.
    //
    // Without a dialog: write "apply" into CardLayoutRequest.txt in the project root ("rebuild" also
    // rebuilds the prefab from CardFaceBuilder, replacing edits made to it). Logs [CardLayout].
    [InitializeOnLoad]
    public static class CardScreenLayoutTool
    {
        public const string PrefabPath = "Assets/Prefabs/UI/CardFace.prefab";
        private const string RewardScenePath = "Assets/Scenes/RewardCanvas.unity";
        private const string ShopScenePath = "Assets/Scenes/ShopCanvas.unity";
        private const string RequestFilePath = "CardLayoutRequest.txt";

        private static readonly Vector2 CardSize = new Vector2(360f, 440f);
        private const float CardSpacing = 470f;
        private const float CardCenterY = 56f;
        private static readonly string[] ShopSlotRowNames = { "ShopSlotRow", "ShopSlotRowBottom" };
        private const int ShopRowLength = ShopService.ShopRowLength;
        private const float ShopCardGap = 80f;

        // The reward footer sits right under the cards so the band from 20 % to 13 % of the screen
        // height stays free for the Core's voice line (OverlayCanvas CoreVoicePanel), which a boss
        // speaks while its reward is open. The shop needs that room for the price chips, and no
        // story line plays while it is open.
        private const float RewardFooterY = -222f;
        private const float ShopFooterY = ShopPresenter.FooterY;
        private static readonly Color PlateColor = new Color(0.06f, 0.08f, 0.12f, 0.92f);
        private static readonly Color LightText = new Color(0.97f, 0.95f, 0.9f, 1f);
        private static readonly Color SubtleText = new Color(0.78f, 0.8f, 0.84f, 1f);
        private static readonly Color WalletText = new Color(1f, 0.86f, 0.55f, 1f);

        // What the old slots carried before the CardFace took over; removed from both scenes.
        private static readonly string[] RetiredSlotChildren =
        {
            "SlotFrame", "SlotTitle", "SlotRarity", "SlotDescription", "RevealFlash", "WeaponIcon",
            "TagIcon0", "TagIcon1", "TagIcon2", "TagIcon3", "SlotCostChip", "SlotCostText", "SlotTypeBadge"
        };

        private static double _nextPoll;

        static CardScreenLayoutTool()
        {
            EditorApplication.update -= PollRequestFile;
            EditorApplication.update += PollRequestFile;
        }

        [MenuItem("Heartforge/UI/Apply Card Screen Layout")]
        private static void ApplyFromMenu()
        {
            if (EditorUtility.DisplayDialog("Card Screen Layout",
                    "Writes the card face layout into RewardCanvas.unity and ShopCanvas.unity. Positions you changed by hand in those scenes are replaced.",
                    "Apply", "Cancel"))
            {
                Debug.Log("[CardLayout] " + Apply(false));
            }
        }

        private static void PollRequestFile()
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

            if (command == "apply" || command == "rebuild")
            {
                // The request file is already emptied, so a throw here must still be reported.
                try
                {
                    Debug.Log("[CardLayout] " + Apply(command == "rebuild"));
                }
                catch (System.Exception exception)
                {
                    Debug.LogError("[CardLayout] FAILED: " + exception);
                }
            }
        }

        private static string Apply(bool rebuildPrefab)
        {
            var prefab = EnsurePrefab(rebuildPrefab);

            if (prefab == null)
            {
                return "FAILED: could not create " + PrefabPath;
            }

            var report = new List<string> { "prefab " + PrefabPath + (rebuildPrefab ? " (rebuilt)" : string.Empty) };
            report.Add(ApplyScene(RewardScenePath, "RewardCanvas/RewardScreen/CardRewardChoicePanel", "RewardSlot", false, prefab));
            report.Add(ApplyScene(ShopScenePath, "ShopCanvas/ShopScreen/ShopOfferPanel", "ShopSlot", true, prefab));
            return string.Join("; ", report);
        }

        private static GameObject EnsurePrefab(bool rebuild)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);

            if (existing != null && !rebuild)
            {
                return existing;
            }

            EnsureFolder("Assets/Prefabs");
            EnsureFolder("Assets/Prefabs/UI");
            var host = new GameObject("CardFaceHost", typeof(RectTransform));

            try
            {
                var hostRect = (RectTransform)host.transform;
                hostRect.sizeDelta = CardSize;
                var view = CardFaceBuilder.Build(hostRect, UIFontResolver.Resolve());
                var face = view.gameObject;
                face.transform.SetParent(null, false);
                var rect = (RectTransform)face.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
                var saved = PrefabUtility.SaveAsPrefabAsset(face, PrefabPath);
                Object.DestroyImmediate(face);
                return saved;
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        private static void EnsureFolder(string path)
        {
            if (!AssetDatabase.IsValidFolder(path))
            {
                AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'), Path.GetFileName(path));
            }
        }

        private static string ApplyScene(string scenePath, string panelPath, string slotPrefix, bool isShop, GameObject prefab)
        {
            var scene = SceneManager.GetSceneByPath(scenePath);
            var openedHere = false;

            if (!scene.IsValid() || !scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                openedHere = true;
            }
            else if (scene.isDirty)
            {
                // Saving it would also save whatever was being edited there, unasked.
                return Path.GetFileName(scenePath) + ": SKIPPED, it has unsaved changes - save or discard them first";
            }

            try
            {
                var panel = FindInScene(scene, panelPath);

                if (panel == null)
                {
                    return Path.GetFileName(scenePath) + ": FAILED, no " + panelPath;
                }

                LayoutPanel(panel, isShop);
                var faces = isShop ? LayoutShopRow(panel, slotPrefix, prefab) : 0;

                for (var index = 0; !isShop && index < 3; index++)
                {
                    var slot = panel.Find(slotPrefix + index) as RectTransform;

                    if (slot != null && LayoutSlot(slot, new Vector2((index - 1) * CardSpacing, CardCenterY), prefab))
                    {
                        faces++;
                    }
                }

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                return Path.GetFileName(scenePath) + ": saved, " + faces + " card faces";
            }
            finally
            {
                if (openedHere)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static void LayoutPanel(RectTransform panel, bool isShop)
        {
            // One frame less (suggestion 12): the cards stand on the darkened game, not in recesses.
            var panelImage = panel.GetComponent<Image>();

            if (panelImage != null)
            {
                panelImage.enabled = false;
            }

            var header = EnsureImage(panel, "HeaderPlate", new Vector2(0f, 418f), new Vector2(700f, 66f), PlateColor);
            header.transform.SetSiblingIndex(0);
            Place(FindText(panel, "Title"), new Vector2(0f, 418f), new Vector2(660f, 58f), 34, FontStyle.Bold, LightText, TextAnchor.MiddleCenter);
            var subtitle = isShop ? FindText(panel, "Summary") : EnsureText(panel, "Subtitle");
            Place(subtitle, new Vector2(0f, 362f), new Vector2(1100f, 32f), 19, FontStyle.Normal, SubtleText, TextAnchor.MiddleCenter);

            if (isShop)
            {
                EnsureImage(panel, "WalletIcon", new Vector2(612f, 418f), new Vector2(40f, 40f), Color.white).preserveAspect = true;
                Place(FindText(panel, "Resources"), new Vector2(712f, 418f), new Vector2(150f, 46f), 30, FontStyle.Bold, WalletText, TextAnchor.MiddleLeft);
                var oldFooter = panel.Find("Footer");

                if (oldFooter != null)
                {
                    oldFooter.gameObject.SetActive(false);
                }
            }
            else
            {
                Place(FindText(panel, "Resources"), new Vector2(720f, 418f), new Vector2(380f, 30f), 20, FontStyle.Bold, WalletText, TextAnchor.MiddleRight);
                Place(FindText(panel, "TowerInfo"), new Vector2(720f, 388f), new Vector2(380f, 26f), 17, FontStyle.Normal, SubtleText, TextAnchor.MiddleRight);
            }

            var footerY = isShop ? ShopFooterY : RewardFooterY;
            var footer = EnsureImage(panel, "FooterPlate", new Vector2(0f, footerY), new Vector2(1040f, 72f), PlateColor);
            footer.transform.SetSiblingIndex(1);
            var description = EnsureText(panel, "Description");
            Place(description, new Vector2(0f, footerY), new Vector2(1000f, 66f), 18, FontStyle.Normal, LightText, TextAnchor.MiddleCenter);
            description.supportRichText = true;
            var glyphs = EnsureText(panel, "GlyphBar");
            Place(glyphs, new Vector2(0f, -408f), new Vector2(1300f, 36f), 19, FontStyle.Normal, LightText, TextAnchor.MiddleCenter);
            glyphs.supportRichText = true;
        }

        // C1 (S1): six slots in two rows of three, each a HorizontalLayoutGroup that skips inactive
        // slots and centres the rest - ShopSlot0-2 (weapon offers) in ShopSlotRow, ShopSlot3-5 (the
        // others) in ShopSlotRowBottom, at ShopPresenter.CardScale. Missing rows and slots are created.
        private static int LayoutShopRow(RectTransform panel, string slotPrefix, GameObject prefab)
        {
            var faces = 0;

            for (var rowIndex = 0; rowIndex < ShopSlotRowNames.Length; rowIndex++)
            {
                var row = EnsureShopRow(panel, ShopSlotRowNames[rowIndex], slotPrefix, rowIndex);

                for (var column = 0; column < ShopRowLength; column++)
                {
                    var slotName = slotPrefix + (rowIndex * ShopRowLength + column);
                    var slot = FindShopSlot(panel, slotName);

                    if (slot == null)
                    {
                        slot = (RectTransform)new GameObject(slotName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)) { layer = 5 }.transform;
                    }

                    slot.SetParent(row, false);
                    slot.SetSiblingIndex(column);

                    if (LayoutSlot(slot, Vector2.zero, prefab, ShopPresenter.CardScale))
                    {
                        faces++;
                    }
                }
            }

            return faces;
        }

        private static RectTransform EnsureShopRow(RectTransform panel, string rowName, string slotPrefix, int rowIndex)
        {
            var row = panel.Find(rowName) as RectTransform;

            if (row == null)
            {
                row = (RectTransform)new GameObject(rowName, typeof(RectTransform)) { layer = 5 }.transform;
                row.SetParent(panel, false);
                var firstSlot = FindShopSlot(panel, slotPrefix + "0");

                // Same draw order as the loose slots had.
                if (firstSlot != null && firstSlot.parent == panel)
                {
                    row.SetSiblingIndex(firstSlot.GetSiblingIndex());
                }
                else if (rowIndex > 0)
                {
                    row.SetSiblingIndex(panel.Find(ShopSlotRowNames[0]).GetSiblingIndex() + 1);
                }
            }

            var scale = ShopPresenter.CardScale;
            var gap = ShopCardGap;
            row.anchorMin = row.anchorMax = row.pivot = new Vector2(0.5f, 0.5f);
            row.anchoredPosition = new Vector2(0f, rowIndex == 0 ? ShopPresenter.TopRowY : ShopPresenter.BottomRowY);
            row.sizeDelta = new Vector2(ShopRowLength * CardSize.x * scale + (ShopRowLength - 1) * gap, CardSize.y * scale);
            var group = row.gameObject.GetOrAdd<HorizontalLayoutGroup>();
            group.spacing = gap;
            group.childAlignment = TextAnchor.MiddleCenter;
            group.childControlWidth = group.childControlHeight = false;
            group.childForceExpandWidth = group.childForceExpandHeight = false;
            // The slots are scaled, so the group must space them by their drawn size.
            group.childScaleWidth = group.childScaleHeight = true;
            return row;
        }

        private static RectTransform FindShopSlot(RectTransform panel, string slotName)
        {
            foreach (var rowName in ShopSlotRowNames)
            {
                var row = panel.Find(rowName);
                var inRow = row != null ? row.Find(slotName) as RectTransform : null;

                if (inRow != null)
                {
                    return inRow;
                }
            }

            return panel.Find(slotName) as RectTransform;
        }

        private static bool LayoutSlot(RectTransform slot, Vector2 position, GameObject prefab, float scale = 1f)
        {
            slot.anchorMin = slot.anchorMax = slot.pivot = new Vector2(0.5f, 0.5f);
            slot.anchoredPosition = position;
            slot.sizeDelta = CardSize;
            slot.localScale = new Vector3(scale, scale, 1f);
            var highlight = slot.GetComponent<Image>();

            if (highlight != null)
            {
                // The slot is the mouse hit area; the CardFace draws everything.
                highlight.color = Color.clear;
                highlight.raycastTarget = false;
            }

            foreach (var name in RetiredSlotChildren)
            {
                var child = slot.Find(name);

                if (child != null)
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }

            if (slot.Find(CardFaceView.ObjectName) != null)
            {
                return true;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, slot);
            instance.name = CardFaceView.ObjectName;
            var rect = (RectTransform)instance.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
            return true;
        }

        private static RectTransform FindInScene(Scene scene, string path)
        {
            var parts = path.Split('/');

            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != parts[0])
                {
                    continue;
                }

                var found = parts.Length > 1 ? root.transform.Find(string.Join("/", parts, 1, parts.Length - 1)) : root.transform;
                return found as RectTransform;
            }

            return null;
        }

        private static Text FindText(Transform parent, string name)
        {
            var child = parent.Find(name);
            return child != null ? child.GetComponent<Text>() : null;
        }

        private static Text EnsureText(RectTransform parent, string name)
        {
            var existing = FindText(parent, name);

            if (existing != null)
            {
                return existing;
            }

            var gameObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text)) { layer = 5 };
            gameObject.transform.SetParent(parent, false);
            var text = gameObject.GetComponent<Text>();
            text.font = UIFontResolver.Resolve();
            text.raycastTarget = false;
            return text;
        }

        private static Image EnsureImage(RectTransform parent, string name, Vector2 position, Vector2 size, Color color)
        {
            var child = parent.Find(name);
            var gameObject = child != null ? child.gameObject : new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)) { layer = 5 };

            if (child == null)
            {
                gameObject.transform.SetParent(parent, false);
            }

            var image = gameObject.GetOrAdd<Image>();
            image.color = color;
            image.raycastTarget = false;
            // The rounded plate is drawn at runtime (CardFaceSprites); the scene keeps no sprite.
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1.4f;
            var rect = (RectTransform)gameObject.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return image;
        }

        private static void Place(Text text, Vector2 position, Vector2 size, int fontSize, FontStyle style, Color color, TextAnchor alignment)
        {
            if (text == null)
            {
                return;
            }

            var rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.color = color;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.resizeTextForBestFit = false;
            var shadow = text.GetComponent<Shadow>();

            if (shadow == null)
            {
                shadow = text.gameObject.AddComponent<Shadow>();
            }

            shadow.effectColor = new Color(0f, 0f, 0f, 0.7f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
        }
    }
}
