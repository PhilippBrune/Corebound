using Heartforge.Gameplay.Shared;
using Heartforge.UI;
using Heartforge.UI.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.Gameplay.Cards
{
    // The reward screen. Since REWARD_SHOP_READABILITY_2026-10-19 (P1-P5, all recommendations) each
    // slot holds a CardFace prefab that draws rarity, the effect as a number and what the card
    // changes for this build; this presenter only finds the scene's elements, builds one
    // CardFaceModel per offered card and hands it over. The shop does the same with the same view,
    // so a card looks the same in both places.
    [ExecuteAlways]
    public sealed class CardRewardPresenter : MonoBehaviour
    {
        private static readonly Color OverlayColor = new Color(0.02f, 0.04f, 0.06f, 0.88f);
        private static readonly Color LightText = new Color(0.96f, 0.95f, 0.9f, 1f);

        // The authored layout lives in RewardCanvas.unity (CardScreenLayoutTool writes it); these
        // only shape the procedural fallback panel and the fit-to-screen scale.
        private static readonly Vector2 CardSize = new Vector2(360f, 440f);
        private const float CardSpacing = 470f;
        private const float CardCenterY = 56f;
        private static readonly Vector2 DesignSize = new Vector2(1880f, 880f);

        private readonly RectTransform[] _slotRoots = new RectTransform[3];
        private readonly CardFaceView[] _faces = new CardFaceView[3];

        [SerializeField] private CardRewardController _controller;

        // Deliberately NOT [SerializeField]: these are cross-scene references (RewardCanvas.unity
        // is a separate scene from this presenter), always re-resolved fresh via GameObject.Find()
        // in TryBindAuthoredLayout() - never read back from a serialized value. Marking them
        // [SerializeField] made Unity try to persist a cross-scene reference on domain reload/exit
        // Play Mode, logging "Cross scene references are not supported" and nulling the field out
        // (2026-09-16 playtest: 40+ such warnings flooding the Console during a single Play
        // session), which could then be read as a stale null before the next rebind ran.
        private RectTransform _presenterRoot;
        private RectTransform _panelRect;
        private CanvasGroup _canvasGroup;
        private Text _titleText;
        private Text _subtitleText;
        private Text _resourceText;
        private Text _towerText;
        private Text _descriptionText;
        private Text _glyphText;
        private Image _headerPlate;
        private Image _footerPlate;
        private Image _walletIcon;
        private Font _font;
        private UIManagedPanel _managedPanel;
        private bool _wasVisible;

        private const string RewardCanvasName = "RewardCanvas";
        private const string RewardRootName = "RewardScreen";
        private const string RewardPanelName = "CardRewardChoicePanel";

        // Entry point for Assets/Editor/AuthoredCanvasRepairTool.cs and CardScreenLayoutTool.cs.
        public bool RepairAuthoredLayoutForEditorTool()
        {
            return TryBindAuthoredLayout();
        }

        // Playtest feedback (2026-09-16): going through MainMenu -> New Run left the reward screen
        // broken/empty; opening SampleScene directly and pressing Play worked fine. RewardCanvas.unity
        // loads additively between this scene's OnEnable and Start phases (AdditiveCanvasSceneLoader),
        // so on the MainMenu path Awake() runs BEFORE it exists. Building the local fallback here would
        // satisfy EnsureInitialized()'s guard with the wrong panel forever, so Awake() only attempts a
        // bind (a safe no-op if the canvas is not loaded yet).
        private void Awake()
        {
            TryBindAuthoredLayout();
            Refresh();
        }

        // The one place guaranteed to run after RewardCanvas.unity's additive load has completed.
        private void Start()
        {
            EnsureInitialized();
            Refresh();
        }

        // Guarded by a dedicated flag rather than _slotRoots[0] != null: an early successful bind
        // already fills _slotRoots, and guarding on that would skip RegisterWithUIManager() forever.
        // The runtime fields are not serialized, so a domain reload resets them while Unity re-runs
        // OnEnable() without Awake() (2026-09-15 reward-screen NullReferenceException).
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
        // RewardCanvas.unity is a separate authored scene; OnValidate only retries the bind, which
        // picks the canvas up if it is opened additively later.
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

            // RewardCanvas.unity only finishes loading at the end of the frame the gameplay scene
            // loaded in - after this component's Start(). This fires once its objects really exist.
            AdditiveCanvasSceneLoader.CanvasSceneReady += OnCanvasSceneReady;

            if (_controller != null)
            {
                _controller.StateChanged += Refresh;
            }

            Refresh();
        }

        // A click within this window after the screen opens is ignored: the reward usually opens
        // while the player is still clicking at the last enemy, and that click must not pick a card.
        private const float ClickGuardSeconds = 0.5f;
        private Vector2 _lastPointer;

        private void Update()
        {
            if (_controller == null || !_controller.IsOpen || Heartforge.Gameplay.Waves.WaveStatePresenter.BlocksChoiceInput || UnityEngine.InputSystem.Mouse.current == null)
            {
                return;
            }

            var mouse = UnityEngine.InputSystem.Mouse.current;
            var pointer = mouse.position.ReadValue();
            var moved = (pointer - _lastPointer).sqrMagnitude > 4f;
            _lastPointer = pointer;
            var clicked = mouse.leftButton.wasPressedThisFrame && Time.unscaledTime - _controller.OpenedAtUnscaledTime > ClickGuardSeconds;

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

                _controller.SelectIndex(index);

                if (clicked)
                {
                    _controller.ConfirmSelection();
                }

                return;
            }
        }

        private void OnDisable()
        {
            AdditiveCanvasSceneLoader.CanvasSceneReady -= OnCanvasSceneReady;

            if (_controller != null)
            {
                _controller.StateChanged -= Refresh;
            }
        }

        private void OnCanvasSceneReady(string sceneName)
        {
            if (sceneName != AdditiveCanvasSceneLoader.RewardCanvasSceneName)
            {
                return;
            }

            _isFullyInitialized = false;
            EnsureInitialized();
            Refresh();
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

            var isVisible = _controller != null && _controller.IsOpen;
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
            var selected = RebuildCards();
            ApplyFooter(selected);

            // On the closed->open edge and when a reroll brings new cards, not on every StateChanged
            // (selection changes also raise it) - Art_and_VFX.md calls reward reveals "selten und eindeutig".
            var signature = OfferSignature();

            if (!_wasVisible || signature != _revealedOffer)
            {
                PlayReveal();
            }

            _revealedOffer = signature;
            _wasVisible = true;
            UIManager.NotifyPanelChanged(_managedPanel);
        }

        private void ApplyChrome()
        {
            AssignPlate(_headerPlate);
            AssignPlate(_footerPlate);

            // With a subtitle line the title is the instruction and the reward label explains it;
            // an older scene without one keeps the label as its title.
            if (_subtitleText != null)
            {
                _titleText.text = LocalizationService.Resolve("Choose a card", "Wähle eine Karte");
                _subtitleText.text = _controller.PendingRewardLabel + LocalizationService.Resolve("  ·  one card, for the rest of the run", "  ·  eine Karte, für den Rest des Runs");
            }
            else
            {
                _titleText.text = _controller.PendingRewardLabel;
            }

            if (_resourceText != null)
            {
                _resourceText.text = _controller.ResourceSummary;
            }

            if (_towerText != null)
            {
                _towerText.text = _controller.TowerSummary;
            }

            if (_walletIcon != null)
            {
                _walletIcon.sprite = CardStatIconAtlas.CurrencyIcon;
                _walletIcon.enabled = _walletIcon.sprite != null;
            }

            if (_glyphText != null)
            {
                var reader = _controller.InputSource;
                var reroll = _controller.RemainingRerolls > 0
                    ? CardScreenGlyphs.Key(reader, "Previous", "LB", "Q") + LocalizationService.Resolve(" Reroll (", " Neu würfeln (") + _controller.RemainingRerolls + LocalizationService.Resolve(" left)", " übrig)")
                    : _controller.PaidRerollPrice > 0
                        ? CardScreenGlyphs.Key(reader, "Previous", "LB", "Q") + LocalizationService.Resolve(" Reroll (", " Neu würfeln (") + _controller.PaidRerollPrice + LocalizationService.Resolve(" Scrap)", " Schrott)")
                        : null;
                _glyphText.text = CardScreenGlyphs.Join(
                    CardScreenGlyphs.ConfirmKey(reader) + LocalizationService.Resolve(" Take", " Nehmen"),
                    reroll,
                    CardScreenGlyphs.CompareKey() + LocalizationService.Resolve(" Compare", " Vergleichen"));
            }
        }

        // Returns the selected card's model, for the footer.
        private CardFaceModel RebuildCards()
        {
            var offer = _controller.GetCurrentOffer();
            var context = CardFaceContext.FromRun(_controller.Cards, CardFaceContext.ResolveLoadout(_controller.Cards));
            CardFaceModel selected = null;

            for (var index = 0; index < _slotRoots.Length; index++)
            {
                var hasCard = index < offer.Count && offer[index] != null && _slotRoots[index] != null;

                if (_slotRoots[index] != null)
                {
                    _slotRoots[index].gameObject.SetActive(hasCard);
                }

                if (!hasCard || _faces[index] == null)
                {
                    continue;
                }

                var model = CardFacePresentation.Build(offer[index], _controller.ResolveOfferedRarity(offer[index]), context);
                var isSelected = index == _controller.SelectedIndex;
                _faces[index].Apply(model, isSelected, false);

                if (isSelected)
                {
                    selected = model;
                }
            }

            return selected;
        }

        // The footer carries what the selected card changes for this build, then its prose - the
        // numbers are on every card now, so the footer is context, not the only place they exist.
        private void ApplyFooter(CardFaceModel selected)
        {
            if (selected == null)
            {
                _descriptionText.text = _controller.SelectedDescription;
                return;
            }

            var text = CardFacePresentation.FooterText(selected);

            // An older scene has no glyph bar, so the controls stay in the footer there.
            if (_glyphText == null)
            {
                text += LocalizationService.Resolve("   (Confirm or click to take)", "   (Bestätigen oder Klick zum Nehmen)");
            }

            _descriptionText.text = text;
        }

        private string _revealedOffer = string.Empty;

        private string OfferSignature()
        {
            var offer = _controller.GetCurrentOffer();
            var signature = string.Empty;

            for (var index = 0; index < offer.Count; index++)
            {
                signature += (offer[index] != null ? offer[index].CardId : "-") + "|";
            }

            return signature;
        }

        private void PlayReveal()
        {
            var offer = _controller.GetCurrentOffer();

            for (var index = 0; index < _faces.Length; index++)
            {
                if (_faces[index] != null && index < offer.Count && offer[index] != null)
                {
                    _faces[index].PlayReveal(CardFaceView.RevealDelay(index, _controller.ResolveOfferedRarity(offer[index])));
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

            // Still waiting on RewardCanvas.unity's additive load - building the local fallback now
            // would put a placeholder panel on screen that the real canvas renders over a frame
            // later. OnCanvasSceneReady re-runs EnsureInitialized() once it has actually arrived.
            if (AdditiveCanvasSceneLoader.IsScenePending(AdditiveCanvasSceneLoader.RewardCanvasSceneName))
            {
                return;
            }

            BuildPanel();
        }

        // RewardCanvas.unity is loaded additively, so it is never a child of this presenter -
        // GameObject.Find() searches every loaded scene. Find-only: no position, anchor or size is
        // touched (2026-09-17: "I want the no code driven way"); the scene is the layout.
        private bool TryBindAuthoredLayout()
        {
            var canvasObject = GameObject.Find(RewardCanvasName);
            var rewardRoot = canvasObject != null ? canvasObject.transform.Find(RewardRootName) as RectTransform : null;
            var panel = rewardRoot != null ? rewardRoot.Find(RewardPanelName) as RectTransform : null;

            if (panel == null)
            {
                return false;
            }

            var canvasGroup = rewardRoot.GetComponent<CanvasGroup>();
            var title = FindText(panel, "Title");
            var description = FindText(panel, "Description");

            if (canvasGroup == null || title == null || description == null)
            {
                return false;
            }

            var slots = new RectTransform[_slotRoots.Length];

            for (var index = 0; index < slots.Length; index++)
            {
                slots[index] = panel.Find("RewardSlot" + index) as RectTransform;

                if (slots[index] == null)
                {
                    return false;
                }
            }

            _presenterRoot = rewardRoot;
            _panelRect = panel;
            _canvasGroup = canvasGroup;
            _titleText = title;
            _descriptionText = description;
            _subtitleText = FindText(panel, "Subtitle");
            _resourceText = FindText(panel, "Resources");
            _towerText = FindText(panel, "TowerInfo");
            _glyphText = FindText(panel, "GlyphBar");
            _headerPlate = FindImage(panel, "HeaderPlate");
            _footerPlate = FindImage(panel, "FooterPlate");
            _walletIcon = FindImage(panel, "WalletIcon");

            for (var index = 0; index < slots.Length; index++)
            {
                _slotRoots[index] = slots[index];
                _faces[index] = CardFaceView.Ensure(slots[index]);
            }

            return true;
        }

        // Only when RewardCanvas.unity is not loaded at all: a plain version of the same layout.
        private void BuildPanel()
        {
            _presenterRoot = EnsureChild(transform, "CardRewardPresenterRoot", Vector2.zero, Vector2.one, Vector2.zero);
            _presenterRoot.SetAsLastSibling();
            _canvasGroup = _presenterRoot.gameObject.GetOrAdd<CanvasGroup>();
            var overlay = ProceduralUIBuilder.CreateImage("Overlay", _presenterRoot, null, OverlayColor, Image.Type.Simple);
            Stretch(overlay.rectTransform);
            _panelRect = EnsureChild(_presenterRoot, RewardPanelName, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1180f, 680f));
            _titleText = Label("Title", new Vector2(0f, 418f), new Vector2(640f, 56f), 34, FontStyle.Bold);
            _subtitleText = Label("Subtitle", new Vector2(0f, 365f), new Vector2(1000f, 30f), 19, FontStyle.Normal);
            _resourceText = Label("Resources", new Vector2(640f, 418f), new Vector2(300f, 34f), 20, FontStyle.Bold);
            _descriptionText = Label("Description", new Vector2(0f, -222f), new Vector2(960f, 66f), 18, FontStyle.Normal);
            _glyphText = Label("GlyphBar", new Vector2(0f, -405f), new Vector2(1100f, 36f), 18, FontStyle.Normal);

            for (var index = 0; index < _slotRoots.Length; index++)
            {
                var slot = EnsureChild(_panelRect, "RewardSlot" + index, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), CardSize);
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

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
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
            _managedPanel = UIManager.RegisterPanel(_presenterRoot, "reward_screen", UIPanelLayer.BlockingOverlay, true, true, _canvasGroup);
        }
    }
}
