using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Waves;
using Heartforge.Input;
using Heartforge.UI;
using Heartforge.UI.Cards;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Heartforge.Gameplay.Relics
{
    // RELIC_CHOICE (Specs/DIY/RELIC_CHOICE_2026-12-05.md, owner 2026-12-05): after a boss the player takes
    // one of up to three relics, shown as the reveal's relic cards (Legendary frame, "Relic" ribbon). It
    // opens where the reveal used to come - the "Boss Defeated" banner gone, the boss's card chosen - and
    // the stage waits for it (WaveManager.TryLeaveReward). Time stands still and no input reaches the game
    // while it is open; the devices are read here directly, like the Endless round market.
    // shortcut: built at runtime on its own canvas, no scene panel; move it into OverlayCanvas.unity if its
    // layout should be edited by hand.
    public sealed class RelicChoicePresenter : MonoBehaviour
    {
        private static readonly Vector2 CardSize = new Vector2(320f, 391f);
        private const float CardGap = 60f;
        private const float RevealStagger = 0.12f;

        // A Confirm mashed through the card screen must not take a relic unseen.
        private const float PickDelaySeconds = 0.35f;
        private const float StickThreshold = 0.6f;

        public static bool IsOpen { get; private set; }

        // Open, or an offer waiting for its moment: the story panel after a boss comes after it.
        public static bool IsPendingOrOpen { get; private set; }

        public static RelicChoicePresenter Instance { get; private set; }

        public float OpenedAt { get; private set; }

        private readonly List<RelicData> _offer = new List<RelicData>();
        private WaveManager _waves;
        private CardService _cards;
        private int _selected;
        private int _openedFrame;
        private float _lastStickX;

        private GameObject _root;
        private RectTransform[] _slots;
        private CardFaceView[] _faces;

        // Statics outlive Play Mode in the Editor.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAtSessionStart()
        {
            IsOpen = false;
            IsPendingOrOpen = false;
            Instance = null;
        }

        public void Bind(WaveManager waves)
        {
            _waves = waves;
            _cards = waves != null ? waves.GetComponent<CardService>() : null;
            Instance = this;
        }

        private void OnDestroy()
        {
            if (IsOpen)
            {
                Close();
            }

            if (_root != null)
            {
                Destroy(_root);
            }

            if (Instance == this)
            {
                Instance = null;
                IsPendingOrOpen = false;
            }
        }

        private void Update()
        {
            var pending = _cards != null && _cards.HasPendingRelicOffer;
            IsPendingOrOpen = IsOpen || pending;

            if (!IsOpen && pending && CanOpenNow())
            {
                Open();
            }

            if (IsOpen)
            {
                ReadInput();
            }
        }

        // Where the reveal came: after the boss's banner and card, never over the weapon menu or a pause.
        private bool CanOpenNow()
        {
            return _waves != null && _waves.State == WaveState.Reward
                && !Heartforge.Gameplay.Bosses.BossEncounterState.IsDefeatNoticeShowing
                && !CardRewardController.AnyOpen
                && !Heartforge.UI.Gameplay.WeaponLoadoutPanelPresenter.IsOpen
                && !WaveStatePresenter.HoldsScreen
                && !GameplayTimeScaleGuard.IsHeldLocally;
        }

        private void Open()
        {
            if (!GameplayTimeScaleGuard.TryAcquire(this))
            {
                return;
            }

            _offer.Clear();
            _offer.AddRange(_cards.PendingRelicOffer);
            EnsureBuilt();
            IsOpen = true;
            IsPendingOrOpen = true;
            InputHold.GameplayLocked = true;
            _openedFrame = Time.frameCount;
            OpenedAt = Time.unscaledTime;
            _selected = 0;
            _root.SetActive(true);

            for (var index = 0; index < _slots.Length; index++)
            {
                var shown = index < _offer.Count;
                _slots[index].gameObject.SetActive(shown);

                // The offered cards sit centred, however many there are.
                Center(_slots[index], (index - (_offer.Count - 1) * 0.5f) * (CardSize.x + CardGap), 0f, CardSize);
            }

            Render();

            for (var index = 0; index < _offer.Count; index++)
            {
                if (_faces[index] != null)
                {
                    _faces[index].PlayReveal(index * RevealStagger);
                }
            }

            Debug.Log("[Relic] choice offered " + DescribeOffer());
        }

        private void Close()
        {
            IsOpen = false;
            InputHold.GameplayLocked = false;
            GameplayTimeScaleGuard.Release(this);

            if (_root != null)
            {
                _root.SetActive(false);
            }
        }

        // The pick - also the autopilot's and the online test client's (-netautoready) way in.
        public RelicData Take(int index)
        {
            if (!IsOpen || _cards == null || index < 0 || index >= _offer.Count)
            {
                return null;
            }

            // Taken while still open, so the reveal does not show the relic the player just chose again.
            var picked = _cards.TakeRelicOffer(index);
            Close();
            IsPendingOrOpen = _cards.HasPendingRelicOffer;
            Debug.Log("[Relic] choice took " + (picked != null ? picked.RelicId : "none"));
            return picked;
        }

        public static RelicData TakeFirstOpenOffer()
        {
            return Instance != null && IsOpen ? Instance.Take(0) : null;
        }

        public string DescribeOffer()
        {
            return string.Join(",", _offer.ConvertAll(relic => relic != null ? relic.RelicId : "?"));
        }

        private void ReadInput()
        {
            if (Time.frameCount == _openedFrame || WaveStatePresenter.BlocksChoiceInput)
            {
                return;
            }

            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            var mouse = Mouse.current;
            var left = keyboard != null && (keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame);
            var right = keyboard != null && (keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame);
            var confirm = keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame);

            if (pad != null)
            {
                var stickX = pad.leftStick.ReadValue().x;
                left |= pad.dpad.left.wasPressedThisFrame || (stickX < -StickThreshold && _lastStickX >= -StickThreshold);
                right |= pad.dpad.right.wasPressedThisFrame || (stickX > StickThreshold && _lastStickX <= StickThreshold);
                confirm |= pad.buttonSouth.wasPressedThisFrame;
                _lastStickX = stickX;
            }

            if (mouse != null)
            {
                var pointer = mouse.position.ReadValue();

                for (var index = 0; index < _offer.Count; index++)
                {
                    if (!MenuKit.Contains(_slots[index], pointer))
                    {
                        continue;
                    }

                    if (_selected != index && mouse.delta.ReadValue().sqrMagnitude > 0.01f)
                    {
                        _selected = index;
                        Render();
                    }

                    if (mouse.leftButton.wasPressedThisFrame)
                    {
                        _selected = index;
                        confirm = true;
                    }
                }
            }

            if ((left || right) && _offer.Count > 0)
            {
                _selected = (_selected + (right ? 1 : -1) + _offer.Count) % _offer.Count;
                Render();
            }

            if (confirm && Time.unscaledTime - OpenedAt >= PickDelaySeconds)
            {
                Take(_selected);
            }
        }

        private void Render()
        {
            for (var index = 0; index < _offer.Count; index++)
            {
                if (_faces[index] != null)
                {
                    _faces[index].Apply(CardFacePresentation.BuildRelic(_offer[index], false), index == _selected, false);
                }
            }
        }

        private void EnsureBuilt()
        {
            if (_root != null)
            {
                return;
            }

            _root = new GameObject("RelicChoice");
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 4000;
            var scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var root = _root.GetComponent<RectTransform>();
            var font = UIFontResolver.Resolve();
            var dim = MenuKit.AddImage(root, null, new Color(0f, 0f, 0f, 0.72f));
            MenuKit.Stretch(dim.rectTransform);

            var cardTop = CardSize.y * 0.5f;
            var title = MenuKit.AddText(root, font, 40, FontStyle.Bold, TextAnchor.MiddleCenter, MenuKit.Accent, 0f, 0f, 0f, 0f);
            title.text = LocalizationService.Resolve("CHOOSE A RELIC", "WÄHLE EIN RELIKT");
            Center(title.rectTransform, 0f, cardTop + 100f, new Vector2(1200f, 56f));
            var subtitle = MenuKit.AddText(root, font, 20, FontStyle.Normal, TextAnchor.MiddleCenter, MenuKit.Secondary, 0f, 0f, 0f, 0f);
            subtitle.text = LocalizationService.Resolve("It stays with you for the rest of the run.", "Es bleibt dir für den Rest des Runs.");
            Center(subtitle.rectTransform, 0f, cardTop + 56f, new Vector2(1200f, 32f));
            var footer = MenuKit.AddText(root, font, 20, FontStyle.Normal, TextAnchor.MiddleCenter, MenuKit.Secondary, 0f, 0f, 0f, 0f);
            footer.text = LocalizationService.Resolve("◄ ►  choose          A / Enter / click  take", "◄ ►  wählen          A / Enter / Klick  nehmen");
            Center(footer.rectTransform, 0f, -cardTop - 70f, new Vector2(1200f, 32f));

            _slots = new RectTransform[RelicOfferRules.OfferSize];
            _faces = new CardFaceView[_slots.Length];

            for (var index = 0; index < _slots.Length; index++)
            {
                // Not "RelicCardSlot": the autopilot finds the reveal's card by that name.
                _slots[index] = MenuKit.AddGroup(root, "RelicChoiceSlot");
                Center(_slots[index], 0f, 0f, CardSize);
                _faces[index] = CardFaceView.Ensure(_slots[index]);
            }

            _root.SetActive(false);
        }

        private static void Center(RectTransform rect, float x, float y, Vector2 size)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = size;
        }
    }
}
