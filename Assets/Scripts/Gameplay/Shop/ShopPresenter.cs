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
        private const float CardCenterY = 56f;
        private static readonly Vector2 DesignSize = new Vector2(1880f, 880f);

        // Slice 17 P7: a fourth slot for Market Insider. ShopSlot0-2 are required, ShopSlot3 is
        // optional - without it the shop still opens with three. CardScreenLayoutTool puts them in
        // ShopSlotRow, whose HorizontalLayoutGroup keeps three or four active slots centred.
        private const int RequiredSlotCount = 3;
        private const string SlotRowName = "ShopSlotRow";
        private readonly RectTransform[] _slotRoots = new RectTransform[ShopService.MaxShopSlots];
        private readonly CardFaceView[] _faces = new CardFaceView[ShopService.MaxShopSlots];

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

            for (var index = 0; index < _slotRoots.Length; index++)
            {
                var slot = _slotRoots[index];

                if (slot == null || !slot.gameObject.activeInHierarchy || !RectTransformUtility.RectangleContainsScreenPoint(slot, pointer, null))
                {
                    continue;
                }

                _service.SelectIndex(index);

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
            if (eventArgs.OfferIndex >= 0 && eventArgs.OfferIndex < _faces.Length && _faces[eventArgs.OfferIndex] != null)
            {
                _faces[eventArgs.OfferIndex].ShakePrice();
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
            ApplyFooter(selected);

            if (!_wasVisible)
            {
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

            var glyphs = CardScreenGlyphs.Join(
                CardScreenGlyphs.ConfirmKey(_service.InputSource) + LocalizationService.Resolve(" Buy", " Kaufen"),
                CardScreenGlyphs.CancelKey(_service.InputSource) + LocalizationService.Resolve(" Leave", " Verlassen"),
                CardScreenGlyphs.CompareKey() + LocalizationService.Resolve(" Compare", " Vergleichen"));

            if (_glyphText != null)
            {
                _glyphText.text = glyphs;
            }
            else if (_footerText != null)
            {
                _footerText.text = _service.FooterHint;
            }
        }

        private CardFaceModel RebuildOffers()
        {
            var offers = _service.CurrentOffers;
            var context = CardFaceContext.FromRun(_service.Cards, CardFaceContext.ResolveLoadout(_service.Cards));
            var wallet = _service.WalletAmount;
            CardFaceModel selected = null;

            for (var index = 0; index < _slotRoots.Length; index++)
            {
                var hasOffer = index < offers.Count && offers[index] != null && _slotRoots[index] != null;

                if (_slotRoots[index] != null)
                {
                    _slotRoots[index].gameObject.SetActive(hasOffer);
                }

                if (!hasOffer || _faces[index] == null)
                {
                    continue;
                }

                var offer = offers[index];
                var model = offer.OfferType == ShopOfferType.Card && offer.CardData != null
                    ? CardFacePresentation.Build(offer.CardData, _service.ResolveOfferRarity(offer), context)
                    : CardFacePresentation.BuildTowerUpgrade(_service.ResolveOfferTitle(offer), _service.ResolveOfferDescription(offer));
                model = model.WithPrice(new CardFacePrice(_service.ResolveOfferCost(offer), wallet));
                var isSelected = index == _service.SelectedIndex;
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
                if (_faces[index] != null && index < offers.Count && offers[index] != null)
                {
                    _faces[index].PlayReveal(CardFaceView.RevealDelay(index, _service.ResolveOfferRarity(offers[index])));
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
            var row = panel.Find(SlotRowName);

            for (var index = 0; index < slots.Length; index++)
            {
                var slotName = "ShopSlot" + index;
                var inRow = row != null ? row.Find(slotName) : null;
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
            _descriptionText = Label("Description", new Vector2(0f, -305f), new Vector2(960f, 66f), 18, FontStyle.Normal);
            _glyphText = Label("GlyphBar", new Vector2(0f, -405f), new Vector2(1100f, 36f), 18, FontStyle.Normal);

            // The fallback keeps the three fixed positions; a fourth offer needs ShopCanvas.unity.
            for (var index = 0; index < RequiredSlotCount; index++)
            {
                var slot = EnsureChild(_panelRect, "ShopSlot" + index, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), CardSize);
                slot.anchoredPosition = new Vector2((index - 1) * CardSpacing, CardCenterY);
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
