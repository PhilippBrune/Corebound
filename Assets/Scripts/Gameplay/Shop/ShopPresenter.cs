using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Shared;
using Heartforge.UI;
using Heartforge.UI.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.Gameplay.Shop
{
    // The Foundry Exchange. Since REWARD_SHOP_READABILITY_2026-10-19 it uses the reward screen's
    // CardFace (P4-1), plus what only a shop has: a price under each card - Scrap icon and number,
    // green when affordable, red with "need N more" when not, a shake on a refused buy
    // (suggestion 13) - and the wallet once, top right. ShopCanvas.unity carries the layout.
    [ExecuteAlways]
    public sealed class ShopPresenter : MonoBehaviour
    {
        private static readonly Color ShopOverlayColor = new Color(0.07f, 0.045f, 0.02f, 0.9f);
        private static readonly Color LightText = new Color(0.96f, 0.95f, 0.9f, 1f);

        // ShopCanvas.unity carries the real layout (CardScreenLayoutTool); these only shape the
        // procedural fallback and the fit-to-screen scale - the same geometry as the reward screen.
        private static readonly Vector2 CardSize = new Vector2(360f, 440f);
        private const float CardSpacing = 470f;
        private static readonly Vector2 DesignSize = new Vector2(1880f, 880f);

        // C1 (S1): six slots in two rows - ShopSlot0-2 in ShopSlotRow (weapon offers), ShopSlot3-5 in
        // ShopSlotRowBottom (the others); each row's HorizontalLayoutGroup keeps its active slots centred.
        // ShopSlot0-2 are required, the bottom row optional. The cards are drawn at CardScale.
        private const int RequiredSlotCount = 3;
        private static readonly string[] SlotRowNames = { "ShopSlotRow", "ShopSlotRowBottom" };
        // Between the summary line (y 346) and the footer plate (top -314) go two rows of co-op seat tags (78),
        // face (440) and price chip (68): 1172 x 0.56 = 656 of 660 units. Shared with CardScreenLayoutTool.
        public const float CardScale = 0.56f;
        public const float TopRowY = 177f;
        public const float BottomRowY = -152f;
        public const float FooterY = -350f;
        private readonly RectTransform[] _slotRoots = new RectTransform[ShopService.MaxShopSlots];
        private readonly CardFaceView[] _faces = new CardFaceView[ShopService.MaxShopSlots];

        // The offer index each slot shows, -1 for none (ShopService.SlotsFor), rebuilt on every Refresh.
        private readonly int[] _slotOffer = new int[ShopService.MaxShopSlots];

        // 0.4.1 C4 (T1): in local co-op the seats' cursors as "P1 P2 P3" in seat colours above the card each is on.
        private readonly Text[] _seatTags = new Text[ShopService.MaxShopSlots];
        private readonly System.Text.StringBuilder _tagBuilder = new System.Text.StringBuilder(64);

        [SerializeField] private ShopService _service;

        // Deliberately NOT [SerializeField] - see CardRewardPresenter's identical fields for why:
        // cross-scene references (ShopCanvas.unity is a separate scene), always re-resolved fresh
        // via GameObject.Find() in TryBindAuthoredLayout().
        private RectTransform _presenterRoot;
        private RectTransform _panelRect;
        private CanvasGroup _canvasGroup;
        private Text _titleText;
        private Text _summaryText;
        private Text _resourceText;
        private Text _footerText;
        private Text _descriptionText;
        private Text _glyphText;
        private Image _headerPlate;
        private Image _footerPlate;
        private Image _walletIcon;
        private Font _font;
        private UIManagedPanel _managedPanel;
        private bool _wasVisible;

        // 0.4.3 S3: the reroll button, right of the footer plate. Added at runtime like the seat tags, not part of
        // ShopCanvas's layout; the pad and keyboard press its glyph, the mouse clicks it.
        private static readonly Color RerollPlateColor = new Color(0.06f, 0.08f, 0.12f, 0.92f);
        private static readonly Color RerollHoverColor = new Color(0.2f, 0.17f, 0.1f, 0.96f);
        private Image _rerollButton;
        private Text _rerollText;
        private int _shownRerolls;

        private const string ShopCanvasName = "ShopCanvas";
        private const string ShopRootName = "ShopScreen";
        private const string ShopPanelName = "ShopOfferPanel";

        // Entry point for Assets/Editor/AuthoredCanvasRepairTool.cs and CardScreenLayoutTool.cs.
        public bool RepairAuthoredLayoutForEditorTool()
        {
            return TryBindAuthoredLayout();
        }

        // See CardRewardPresenter.Awake() for the full root-cause writeup (2026-09-16 playtest:
        // reward/shop screens broken via MainMenu -> New Run). Awake() only attempts a bind.
        private void Awake()
        {
            if (_service == null)
            {
                _service = GetComponent<ShopService>();
            }

            TryBindAuthoredLayout();
            Refresh();
        }

        private void Start()
        {
            EnsureInitialized();
            Refresh();
        }

        // See CardRewardPresenter.EnsureInitialized() for why a dedicated flag guards this.
        private bool _isFullyInitialized;

        private void EnsureInitialized()
        {
            if (_isFullyInitialized)
            {
                return;
            }

            _font = UIFontResolver.Resolve();
            ResolveOrBuildPanel();
            RegisterWithUIManager();
            _isFullyInitialized = true;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (Application.isPlaying)
            {
                return;
            }

            UnityEditor.EditorApplication.delayCall += DeferredEnsureInitialized;
        }

        private void DeferredEnsureInitialized()
        {
            if (this == null || Application.isPlaying)
            {
                return;
            }

            EnsureInitialized();
            Refresh();
        }
#endif

        private void OnEnable()
        {
            TryBindAuthoredLayout();

            // ShopCanvas.unity finishes loading at the end of the frame the gameplay scene loaded
            // in, strictly after this component's Start(); this fires once its objects exist.
            AdditiveCanvasSceneLoader.CanvasSceneReady += OnCanvasSceneReady;
            ShopEvents.PurchaseDeclined += OnPurchaseDeclined;

            if (_service != null)
            {
                _service.StateChanged += Refresh;
            }

            Refresh();
        }

        // Mouse: hovering a slot selects it, clicking buys it. Ignored for the first half second
        // after the shop opens, so the click that ended the last wave cannot buy something.
        private const float ClickGuardSeconds = 0.5f;
        private Vector2 _lastPointer;

        private void Update()
        {
            if (_service == null || !_service.IsOpen || Heartforge.Gameplay.Waves.WaveStatePresenter.BlocksChoiceInput || UnityEngine.InputSystem.Mouse.current == null)
            {
                return;
            }

            var mouse = UnityEngine.InputSystem.Mouse.current;
            var pointer = mouse.position.ReadValue();
            var moved = (pointer - _lastPointer).sqrMagnitude > 4f;
            _lastPointer = pointer;
            var clicked = mouse.leftButton.wasPressedThisFrame && Time.unscaledTime - _service.OpenedAtUnscaledTime > ClickGuardSeconds;

            if (mouse.rightButton.wasPressedThisFrame && Time.unscaledTime - _service.OpenedAtUnscaledTime > ClickGuardSeconds)
            {
                _service.RequestSkip();
                return;
            }

            if (!moved && !clicked)
            {
                return;
            }

            var onReroll = _rerollButton != null && RectTransformUtility.RectangleContainsScreenPoint(_rerollButton.rectTransform, pointer, null);

            if (_rerollButton != null)
            {
                _rerollButton.color = onReroll ? RerollHoverColor : RerollPlateColor;
            }

            if (onReroll)
            {
                if (clicked)
                {
                    _service.TryReroll();
                }

                return;
            }

            for (var index = 0; index < _slotRoots.Length; index++)
            {
                var slot = _slotRoots[index];

                if (slot == null || _slotOffer[index] < 0 || !slot.gameObject.activeInHierarchy || !RectTransformUtility.RectangleContainsScreenPoint(slot, pointer, null))
                {
                    continue;
                }

                _service.SelectIndex(_slotOffer[index]);

                if (clicked)
                {
                    _service.TryPurchaseSelectedOffer();
                }

                return;
            }
        }

        private void OnDisable()
        {
            AdditiveCanvasSceneLoader.CanvasSceneReady -= OnCanvasSceneReady;
            ShopEvents.PurchaseDeclined -= OnPurchaseDeclined;

            if (_service != null)
            {
                _service.StateChanged -= Refresh;
            }
        }

        private void OnCanvasSceneReady(string sceneName)
        {
            if (sceneName != AdditiveCanvasSceneLoader.ShopCanvasSceneName)
            {
                return;
            }

            // Re-run the full initialize so RegisterWithUIManager() also happens against the real
            // authored panel rather than against whatever was resolved before it existed.
            _isFullyInitialized = false;
            EnsureInitialized();
            Refresh();
        }

        private void OnPurchaseDeclined(ShopEventArgs eventArgs)
        {
            var slot = eventArgs.OfferIndex >= 0 ? System.Array.IndexOf(_slotOffer, eventArgs.OfferIndex) : -1;

            if (slot >= 0 && _faces[slot] != null)
            {
                _faces[slot].ShakePrice();
            }
        }

        private void OnDestroy()
        {
            UIManager.UnregisterPanel(_managedPanel);
        }

        private void Refresh()
        {
            if (_canvasGroup == null)
            {
                return;
            }

            var isVisible = _service != null && _service.IsOpen;
            MapSlots(isVisible);
            _canvasGroup.alpha = isVisible ? 1f : 0f;
            _canvasGroup.blocksRaycasts = isVisible;
            _canvasGroup.interactable = isVisible;

            if (!isVisible)
            {
                _wasVisible = false;
                return;
            }

            UIPanelFit.Fit(_panelRect, DesignSize);
            ApplyChrome();
            var selected = RebuildOffers();
            ApplySeatTags();
            ApplyFooter(selected);

            // On opening and when a reroll brought new cards, as on the reward screen.
            if (!_wasVisible || _shownRerolls != _service.Rerolls)
            {
                _shownRerolls = _service.Rerolls;
                PlayReveal();
            }

            _wasVisible = true;
            UIManager.NotifyPanelChanged(_managedPanel);
        }

        private void ApplyChrome()
        {
            AssignPlate(_headerPlate);
            AssignPlate(_footerPlate);
            _titleText.text = _service.Title;
            _summaryText.text = _service.Summary;

            // With its icon the wallet is just the number; without one it keeps its label.
            if (_walletIcon != null)
            {
                _walletIcon.sprite = CardStatIconAtlas.CurrencyIcon;
                _walletIcon.enabled = _walletIcon.sprite != null;
                _resourceText.text = _service.WalletAmount.ToString();
            }
            else
            {
                _resourceText.text = _service.ResourceSummary;
            }

            ApplyRerollButton();

            var glyphs = CardScreenGlyphs.Join(
                CardScreenGlyphs.ConfirmKey(_service.InputSource) + LocalizationService.Resolve(" Buy", " Kaufen"),
                CardScreenGlyphs.CancelKey(_service.InputSource) + LocalizationService.Resolve(" Leave", " Verlassen"),
                // C2: ▲ ▼ switch between the weapon row and the other row.
                CardScreenGlyphs.Paint("◄ ► ▲ ▼") + LocalizationService.Resolve(" Compare", " Vergleichen"));

            if (_glyphText != null)
            {
                _glyphText.text = glyphs;
            }
            else if (_footerText != null)
            {
                _footerText.text = _service.FooterHint;
            }
        }

        private void ApplyRerollButton()
        {
            if (_rerollButton == null)
            {
                _rerollButton = ProceduralUIBuilder.CreateImage("RerollButton", _panelRect, CardFaceSprites.Plate, RerollPlateColor, Image.Type.Sliced);
                var rect = _rerollButton.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = new Vector2(735f, FooterY);
                rect.sizeDelta = new Vector2(390f, 60f);
                _rerollText = ProceduralUIBuilder.CreateText("Label", rect, 20, FontStyle.Bold, TextAnchor.MiddleCenter, LightText, _font != null ? _font : UIFontResolver.Resolve());
                _rerollText.supportRichText = true;
                _rerollText.rectTransform.anchorMin = Vector2.zero;
                _rerollText.rectTransform.anchorMax = Vector2.one;
                _rerollText.rectTransform.offsetMin = Vector2.zero;
                _rerollText.rectTransform.offsetMax = Vector2.zero;
            }

            var price = _service.RerollPrice;
            _rerollText.text = CardScreenGlyphs.Key(_service.InputSource, "Previous", "LB", "Q") + LocalizationService.Resolve(" Reroll  ", " Neu würfeln  ")
                + (_service.WalletAmount >= price ? "<color=#7FE08A>" : "<color=#FF7A5C>") + price + LocalizationService.Resolve(" Scrap", " Schrott") + "</color>";
        }

        private CardFaceModel RebuildOffers()
        {
            var offers = _service.CurrentOffers;
            var context = CardFaceContext.FromRun(_service.Cards, CardFaceContext.ResolveLoadout(_service.Cards));
            var wallet = _service.WalletAmount;
            CardFaceModel selected = null;

            for (var index = 0; index < _slotRoots.Length; index++)
            {
                var offerIndex = _slotOffer[index];
                var hasOffer = offerIndex >= 0 && offers[offerIndex] != null && _slotRoots[index] != null;

                if (_slotRoots[index] != null)
                {
                    _slotRoots[index].gameObject.SetActive(hasOffer);
                }

                if (!hasOffer || _faces[index] == null)
                {
                    continue;
                }

                var offer = offers[offerIndex];
                var model = offer.OfferType == ShopOfferType.Card && offer.CardData != null
                    ? CardFacePresentation.Build(offer.CardData, _service.ResolveOfferRarity(offer), context)
                    : CardFacePresentation.BuildTowerUpgrade(_service.ResolveOfferTitle(offer), _service.ResolveOfferDescription(offer));
                model = model.WithPrice(new CardFacePrice(_service.ResolveOfferCost(offer), wallet));
                var isSelected = offerIndex == _service.SelectedIndex;
                // Dimmed when it cannot be bought now, which is more than the wallet: a tower
                // upgrade with no upgradable tower selected is declined too (review 2026-10-20).
                _faces[index].Apply(model, isSelected, !_service.CanPurchaseOffer(offer));

                if (isSelected)
                {
                    selected = model;
                }
            }

            return selected;
        }

        // An offer whose slot this scene lacks (the procedural fallback, an old ShopCanvas) is not shown.
        private void MapSlots(bool isOpen)
        {
            for (var index = 0; index < _slotOffer.Length; index++)
            {
                _slotOffer[index] = -1;
            }

            if (!isOpen)
            {
                return;
            }

            var slots = _service.OfferSlots();

            for (var offer = 0; offer < slots.Length; offer++)
            {
                if (slots[offer] < _slotOffer.Length)
                {
                    _slotOffer[slots[offer]] = offer;
                }
            }
        }

        private void ApplySeatTags()
        {
            var seats = Heartforge.Gameplay.Coop.CoopSession.Seats;

            if (!Heartforge.Gameplay.Coop.CoopSession.IsActive)
            {
                return;
            }

            for (var index = 0; index < _slotRoots.Length; index++)
            {
                if (_slotRoots[index] == null)
                {
                    continue;
                }

                _tagBuilder.Length = 0;

                for (var seat = 0; seat < seats.Count; seat++)
                {
                    var at = seat == 0 ? _service.SelectedIndex : _service.GuestSelection(seats[seat].Index);

                    if (at >= 0 && at == _slotOffer[index])
                    {
                        _tagBuilder.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(seats[seat].Colour)).Append('>')
                            .Append(seats[seat].Label).Append("</color>  ");
                    }
                }

                SeatTag(index).text = _tagBuilder.ToString().TrimEnd();
            }
        }

        // Added at runtime above the slot, not part of ShopCanvas's layout; solo never makes one.
        private Text SeatTag(int index)
        {
            if (_seatTags[index] != null)
            {
                return _seatTags[index];
            }

            var tag = ProceduralUIBuilder.CreateText("SeatTags", _slotRoots[index], 34, FontStyle.Bold, TextAnchor.LowerCenter, LightText, _font != null ? _font : UIFontResolver.Resolve());
            tag.supportRichText = true;
            tag.horizontalOverflow = HorizontalWrapMode.Overflow;
            var rect = tag.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 34f);
            rect.sizeDelta = new Vector2(CardSize.x, 44f);
            tag.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var shadow = tag.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(2f, -2f);
            _seatTags[index] = tag;
            return tag;
        }

        private void ApplyFooter(CardFaceModel selected)
        {
            if (_descriptionText == null)
            {
                return;
            }

            if (selected == null)
            {
                _descriptionText.text = string.Empty;
                return;
            }

            _descriptionText.text = CardFacePresentation.FooterText(selected);
        }

        private void PlayReveal()
        {
            var offers = _service.CurrentOffers;

            for (var index = 0; index < _faces.Length; index++)
            {
                var offer = _slotOffer[index];

                if (_faces[index] != null && offer >= 0 && offers[offer] != null)
                {
                    // Column by column, both rows at once: the last card lands as soon as it did with three.
                    _faces[index].PlayReveal(CardFaceView.RevealDelay(index % ShopService.ShopRowLength, _service.ResolveOfferRarity(offers[offer])));
                }
            }
        }

        private static void AssignPlate(Image plate)
        {
            if (plate != null && plate.sprite == null)
            {
                plate.sprite = CardFaceSprites.Plate;
            }
        }

        private void ResolveOrBuildPanel()
        {
            if (TryBindAuthoredLayout())
            {
                return;
            }

            // ShopCanvas.unity is still being loaded additively - its objects appear at the end of
            // this frame. Wait for CanvasSceneReady instead of building a placeholder now.
            if (AdditiveCanvasSceneLoader.IsScenePending(AdditiveCanvasSceneLoader.ShopCanvasSceneName))
            {
                return;
            }

            BuildPanel();
        }

        // See CardRewardPresenter.TryBindAuthoredLayout(): find-only, the scene is the layout.
        private bool TryBindAuthoredLayout()
        {
            var canvasObject = GameObject.Find(ShopCanvasName);
            var shopRoot = canvasObject != null ? canvasObject.transform.Find(ShopRootName) as RectTransform : null;
            var panel = shopRoot != null ? shopRoot.Find(ShopPanelName) as RectTransform : null;

            if (panel == null)
            {
                return false;
            }

            var canvasGroup = shopRoot.GetComponent<CanvasGroup>();
            var title = FindText(panel, "Title");
            var summary = FindText(panel, "Summary");
            var resources = FindText(panel, "Resources");

            if (canvasGroup == null || title == null || summary == null || resources == null)
            {
                return false;
            }

            var slots = new RectTransform[_slotRoots.Length];

            for (var index = 0; index < slots.Length; index++)
            {
                var slotName = "ShopSlot" + index;
                Transform inRow = null;

                foreach (var rowName in SlotRowNames)
                {
                    var row = panel.Find(rowName);
                    inRow = inRow != null || row == null ? inRow : row.Find(slotName);
                }

                slots[index] = (inRow != null ? inRow : panel.Find(slotName)) as RectTransform;

                if (slots[index] == null && index < RequiredSlotCount)
                {
                    return false;
                }
            }

            _presenterRoot = shopRoot;
            _panelRect = panel;
            _canvasGroup = canvasGroup;
            _titleText = title;
            _summaryText = summary;
            _resourceText = resources;
            _footerText = FindText(panel, "Footer");
            _descriptionText = FindText(panel, "Description");
            _glyphText = FindText(panel, "GlyphBar");
            _headerPlate = FindImage(panel, "HeaderPlate");
            _footerPlate = FindImage(panel, "FooterPlate");
            _walletIcon = FindImage(panel, "WalletIcon");

            for (var index = 0; index < slots.Length; index++)
            {
                _slotRoots[index] = slots[index];
                _faces[index] = slots[index] != null ? CardFaceView.Ensure(slots[index]) : null;
            }

            return true;
        }

        // Only when ShopCanvas.unity is not loaded at all: a plain version of the same layout.
        // Shop.md: the shop "sich vom Combat-Bild und von Card-Reward-Screens unterscheiden" - the
        // warm amber ground is what tells the two apart at a glance.
        private void BuildPanel()
        {
            _presenterRoot = EnsureChild(transform, "ShopPresenterRoot", Vector2.zero, Vector2.one, Vector2.zero);
            _presenterRoot.SetAsLastSibling();
            _canvasGroup = _presenterRoot.gameObject.GetOrAdd<CanvasGroup>();
            var overlay = ProceduralUIBuilder.CreateImage("Overlay", _presenterRoot, null, ShopOverlayColor, Image.Type.Simple);
            overlay.rectTransform.anchorMin = Vector2.zero;
            overlay.rectTransform.anchorMax = Vector2.one;
            overlay.rectTransform.offsetMin = Vector2.zero;
            overlay.rectTransform.offsetMax = Vector2.zero;
            _panelRect = EnsureChild(_presenterRoot, ShopPanelName, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1180f, 680f));
            _titleText = Label("Title", new Vector2(0f, 418f), new Vector2(640f, 56f), 34, FontStyle.Bold);
            _summaryText = Label("Summary", new Vector2(0f, 365f), new Vector2(1000f, 30f), 19, FontStyle.Normal);
            _resourceText = Label("Resources", new Vector2(640f, 418f), new Vector2(300f, 34f), 24, FontStyle.Bold);
            _descriptionText = Label("Description", new Vector2(0f, FooterY), new Vector2(960f, 66f), 18, FontStyle.Normal);
            _glyphText = Label("GlyphBar", new Vector2(0f, -405f), new Vector2(1100f, 36f), 18, FontStyle.Normal);

            // The fallback's two rows stay at fixed places; ShopCanvas.unity centres them.
            for (var index = 0; index < ShopService.MaxShopSlots; index++)
            {
                var slot = EnsureChild(_panelRect, "ShopSlot" + index, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), CardSize);
                var column = index % ShopService.ShopRowLength - 1;
                slot.anchoredPosition = new Vector2(column * CardSpacing * CardScale, index < ShopService.ShopRowLength ? TopRowY : BottomRowY);
                slot.localScale = new Vector3(CardScale, CardScale, 1f);
                _slotRoots[index] = slot;
                _faces[index] = CardFaceView.Ensure(slot);
            }
        }

        private Text Label(string name, Vector2 position, Vector2 size, int fontSize, FontStyle style)
        {
            var text = ProceduralUIBuilder.CreateText(name, _panelRect, fontSize, style, TextAnchor.MiddleCenter, LightText, _font);
            var rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return text;
        }

        private static RectTransform EnsureChild(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 size)
        {
            var existing = parent.Find(name) as RectTransform;

            if (existing == null)
            {
                var gameObject = new GameObject(name, typeof(RectTransform));
                gameObject.transform.SetParent(parent, false);
                existing = (RectTransform)gameObject.transform;
            }

            existing.anchorMin = anchorMin;
            existing.anchorMax = anchorMax;
            existing.pivot = new Vector2(0.5f, 0.5f);
            existing.sizeDelta = size;
            return existing;
        }

        private static Text FindText(Transform parent, string name)
        {
            var child = parent != null ? parent.Find(name) : null;
            return child != null ? child.GetComponent<Text>() : null;
        }

        private static Image FindImage(Transform parent, string name)
        {
            var child = parent != null ? parent.Find(name) : null;
            return child != null ? child.GetComponent<Image>() : null;
        }

        private void RegisterWithUIManager()
        {
            _managedPanel = UIManager.RegisterPanel(_presenterRoot, "shop_panel", UIPanelLayer.BlockingOverlay, true, true, _canvasGroup);
        }
    }
}
