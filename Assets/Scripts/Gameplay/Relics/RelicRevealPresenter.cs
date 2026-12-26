using Heartforge.Gameplay.Shared;
using Heartforge.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.Gameplay.Relics
{
    // Cards_and_Relics.md's "Visual" section calls for relics to use "eine eigenständige, hochwertige
    // visuelle Sprache" distinct from Cards, and its own changelog flagged the plain
    // NotificationPresenter toast as a known, deliberately deferred gap. This is that dedicated
    // reveal: a larger, centered, longer-held banner using the Legendary card frame (relics are
    // meant to read as more significant than even a Legendary card) and the card-reveal flash VFX,
    // instead of the small top-of-screen toast every other system shares.
    //
    // OTHER_MENUS P3-1 (2026-11-04): the relic is shown as the reward screen's card face - the
    // Legendary frame, "Relic" on the ribbon, its strongest effect as the hero number and its
    // effects as lines - because the parchment card's prose ran under its frame. The scene panel
    // keeps its place and fade; the card and the caption are added under it at runtime.
    //
    // Deliberately non-blocking (no Time.timeScale pause, no input capture): a relic is granted
    // synchronously inside WaveManager.CompleteBossEncounter(), which in the same call also opens
    // the boss's Card Reward screen - a modal relic reveal would fight that flow for input context.
    // A passive, auto-dismissing banner sidesteps that entirely. Since RELIC_CHOICE (2026-12-05) the
    // boss's relic is chosen on RelicChoicePresenter instead; this still shows the skill tree's start
    // relics, evolutions and the Endless market's Reforge.
    public sealed class RelicRevealPresenter : MonoBehaviour
    {
        private const string RevealFlashPath = "Assets/Art/Combat/VFX/vfx_card_reveal_flash.png";
        private static readonly Vector4 FrameBorder = new Vector4(27f, 27f, 27f, 27f);
        private const float FadeInSeconds = 0.25f;
        private const float HoldSeconds = 3.2f;
        private const float FadeOutSeconds = 0.5f;

        private CanvasGroup _canvasGroup;
        private Image _flashImage;
        private Text _kindText;
        private Text _nameText;
        private Text _descriptionText;
        private Heartforge.UI.Cards.CardFaceView _card;
        private Heartforge.UI.MenuKit.Chip _caption;
        private float _timer;

        // A reward card is 360 x 440; the relic shows at a little under that, above the arena's centre.
        private static readonly Vector2 CardSize = new Vector2(320f, 391f);
        private bool _isShowing;

        // A relic granted while "Boss Defeated" is still on screen waits here until it fades.
        private RelicGrantedEventArgs? _pendingReveal;

        // Set while the story's ending card is up (StoryDirector); a relic then stays unrevealed.
        public static bool Suppressed { get; set; }

        // Notifications wait while the card is up; the strip crossed it (OTHER_MENUS P3-1).
        public static bool IsShowing { get; private set; }

        // A relic waiting for its moment counts too: the story panel after a boss comes after it.
        public static bool IsPendingOrShowing { get; private set; }

        private void Awake()
        {
            TryBind();
        }

        private void OnEnable()
        {
            RelicEvents.RelicGranted += OnRelicGranted;
            AdditiveCanvasSceneLoader.CanvasSceneReady += OnCanvasSceneReady;
        }

        private void OnDisable()
        {
            RelicEvents.RelicGranted -= OnRelicGranted;
            AdditiveCanvasSceneLoader.CanvasSceneReady -= OnCanvasSceneReady;
            IsShowing = false;
        }

        private void Update()
        {
            if (Suppressed)
            {
                _pendingReveal = null;
                _isShowing = false;
                IsShowing = false;
                IsPendingOrShowing = false;

                if (_canvasGroup != null)
                {
                    _canvasGroup.alpha = 0f;
                }

                return;
            }

            // Playtest 2026-11-17: the relic came up behind the boss's card reward; it now waits
            // until the card is chosen.
            if (_pendingReveal.HasValue && !Heartforge.Gameplay.Bosses.BossEncounterState.IsDefeatNoticeShowing
                && !Heartforge.Gameplay.Cards.CardRewardController.AnyOpen
                && !Heartforge.UI.Gameplay.WeaponLoadoutPanelPresenter.IsOpen)
            {
                var pending = _pendingReveal.Value;
                _pendingReveal = null;
                Reveal(pending);
            }

            IsShowing = _isShowing && _canvasGroup != null;
            IsPendingOrShowing = IsShowing || _pendingReveal.HasValue;

            if (!_isShowing || _canvasGroup == null)
            {
                return;
            }

            _timer += Time.deltaTime;

            if (_timer < FadeInSeconds)
            {
                _canvasGroup.alpha = Mathf.Clamp01(_timer / FadeInSeconds);
            }
            else if (_timer < FadeInSeconds + HoldSeconds)
            {
                _canvasGroup.alpha = 1f;
            }
            else if (_timer < FadeInSeconds + HoldSeconds + FadeOutSeconds)
            {
                var fadeOutElapsed = _timer - FadeInSeconds - HoldSeconds;
                _canvasGroup.alpha = 1f - Mathf.Clamp01(fadeOutElapsed / FadeOutSeconds);
            }
            else
            {
                _canvasGroup.alpha = 0f;
                _isShowing = false;
            }
        }

        private void OnRelicGranted(RelicGrantedEventArgs eventArgs)
        {
            // RELIC_CHOICE: the relic just taken on the choice screen was seen there already.
            if (RelicChoicePresenter.IsOpen)
            {
                return;
            }

            // The boss's relic is granted in the same call that defeats the boss, a frame before
            // the Boss HUD raises its notice, so this also checks the encounter flag itself.
            if (Heartforge.Gameplay.Bosses.BossEncounterState.IsDefeatNoticeShowing || Heartforge.Gameplay.Bosses.BossEncounterState.IsActive
                || Heartforge.Gameplay.Cards.CardRewardController.AnyOpen
                || Heartforge.UI.Gameplay.WeaponLoadoutPanelPresenter.IsOpen)
            {
                _pendingReveal = eventArgs;
                return;
            }

            Reveal(eventArgs);
        }

        private void Reveal(RelicGrantedEventArgs eventArgs)
        {
            if (eventArgs.Relic == null || _canvasGroup == null || _nameText == null || _descriptionText == null || _kindText == null)
            {
                return;
            }

            var kind = eventArgs.IsEvolution
                ? LocalizationService.Resolve("RELIC EVOLVED", "RELIKT ENTWICKELT")
                : LocalizationService.Resolve("RELIC GAINED", "RELIKT ERHALTEN");

            if (_card != null)
            {
                _card.Apply(Heartforge.UI.Cards.CardFacePresentation.BuildRelic(eventArgs.Relic, eventArgs.IsEvolution), false, false);
                _card.PlayReveal(0f);
                _caption.ShowRight(kind, new Color(1f, 0.84f, 0.55f, 1f), (_caption.Width + 520f) * 0.5f, CaptionTop);
            }
            else
            {
                // Without the card face (a scene that lacks the panel parts) the old texts stay.
                _kindText.text = kind;
                _nameText.text = eventArgs.IsEvolution ? eventArgs.Relic.EvolvedDisplayName : eventArgs.Relic.DisplayName;
                _descriptionText.text = eventArgs.IsEvolution ? eventArgs.Relic.EvolvedDescription : eventArgs.Relic.Description;
                FitTextToRect(_nameText, 26, 15);
                FitTextToRect(_descriptionText, 14, 9);
            }

            _timer = 0f;
            _isShowing = true;
            _canvasGroup.alpha = 0f;
        }

        // Open Topics 4 (b), 2026-09-30: the panel lives in OverlayCanvas.unity. The two images
        // hold no sprite in the scene and get theirs here from the art pipeline, like the HUD's
        // runtime-art Images - finding elements and repairing sprites, never layout.
        private void TryBind()
        {
            if (_canvasGroup != null)
            {
                return;
            }

            var root = AdditiveCanvasSceneLoader.FindRoot(AdditiveCanvasSceneLoader.OverlayCanvasSceneName, "RelicRevealCanvas");
            var panel = root != null ? root.transform.Find("RelicRevealPanel") as RectTransform : null;

            if (panel == null)
            {
                return;
            }

            _canvasGroup = panel.GetComponent<CanvasGroup>();
            _flashImage = FindComponent<Image>(panel, "RevealFlash");
            var frameImage = FindComponent<Image>(panel, "Frame");
            _kindText = FindComponent<Text>(panel, "KindText");
            _nameText = FindComponent<Text>(panel, "NameText");
            _descriptionText = FindComponent<Text>(panel, "DescriptionText");

            if (_flashImage != null && _flashImage.sprite == null)
            {
                _flashImage.sprite = DebugSpriteFactory.LoadProjectSprite(RevealFlashPath);
            }

            if (frameImage != null && frameImage.sprite == null)
            {
                frameImage.sprite = Heartforge.UI.Cards.CardFrameArt.Load(Heartforge.Gameplay.Cards.CardRarity.Legendary, FrameBorder);
            }

            BuildCard(panel, frameImage);

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 0f;
                UIManager.RegisterPanel(panel, "relic_reveal", UIPanelLayer.HUD, false, false, _canvasGroup);
            }
        }

        // The panel is 520 x 340; the card hangs from its top centre and the caption sits under it.
        private const float CardTop = -20f;
        private float CaptionTop => -CardTop + CardSize.y + 14f;

        private void BuildCard(RectTransform panel, Image frameImage)
        {
            if (_card != null || !Application.isPlaying)
            {
                return;
            }

            var slot = Heartforge.UI.MenuKit.AddGroup(panel, "RelicCardSlot");
            slot.name = "RelicCardSlot";
            slot.anchorMin = new Vector2(0.5f, 1f);
            slot.anchorMax = new Vector2(0.5f, 1f);
            slot.pivot = new Vector2(0.5f, 1f);
            slot.anchoredPosition = new Vector2(0f, -CardTop);
            slot.sizeDelta = CardSize;
            _card = Heartforge.UI.Cards.CardFaceView.Ensure(slot);

            if (_card == null)
            {
                return;
            }

            _caption = new Heartforge.UI.MenuKit.Chip(panel, UIFontResolver.Resolve(), 17);
            _caption.Hide();

            // The parchment parts give way to the card.
            foreach (var old in new Component[] { frameImage, _kindText, _nameText, _descriptionText })
            {
                if (old != null)
                {
                    old.gameObject.SetActive(false);
                }
            }
        }

        private static T FindComponent<T>(Transform parent, string childName) where T : Component
        {
            var child = parent.Find(childName);
            return child != null ? child.GetComponent<T>() : null;
        }

        private void OnCanvasSceneReady(string sceneName)
        {
            if (sceneName == AdditiveCanvasSceneLoader.OverlayCanvasSceneName)
            {
                TryBind();
            }
        }

        // Measured, not best-fit. resizeTextForBestFit rasterises through a dynamic glyph atlas,
        // which under this canvas's ScaleWithScreenSize stretch is what made text blurry elsewhere
        // in the project. Stepping the size down and asking preferredHeight each time gives the
        // same result deterministically, at a handful of layout queries on a panel that appears
        // once per relic.
        private static void FitTextToRect(Text text, int maxSize, int minSize)
        {
            if (text == null || string.IsNullOrEmpty(text.text))
            {
                return;
            }

            var available = text.rectTransform.rect.height;

            if (available <= 1f)
            {
                return;
            }

            for (var size = maxSize; size >= minSize; size--)
            {
                text.fontSize = size;

                if (text.preferredHeight <= available)
                {
                    return;
                }
            }

            text.fontSize = minSize;
        }
    }
}
