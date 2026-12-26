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
    // while it is open; the devices are read here directly, like the Endless round market - in local co-op
    // only the choosing seat's (A10), one player after another (D11).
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
        private readonly List<CardService> _hands = new List<CardService>();
        private WaveManager _waves;
        private CardService _cards;
        private CardService _chooser;
        private Heartforge.Gameplay.Coop.CoopSession.Seat _seat;
        private int _selected;
        private int _openedFrame;
        private float _lastStickX;

        private GameObject _root;
        private Text _title;
        private RectTransform[] _slots;
        private CardFaceView[] _faces;

        // Whose choice is open ("P1" solo too) - the autopilot names its shots and log lines after it.
        public string ChooserLabel => _seat != null ? _seat.Label : "P1";

        // D11 (playtest 2026-12-09): in local co-op every player chooses in seat order P1 -> P2 -> P3; the
        // first hand with an offer waiting is next. Hand 0 is P1's, then the guests' in seat order.
        public static int NextChooser(IReadOnlyList<bool> pending)
        {
            for (var index = 0; pending != null && index < pending.Count; index++)
            {
                if (pending[index])
                {
                    return index;
                }
            }

            return -1;
        }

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
            var pending = (_cards != null && _cards.HasPendingRelicOffer) || CardService.AnyGuestRelicOfferPending;
            IsPendingOrOpen = IsOpen || pending;

            // Online a client's pending relic may still be on its way from the host (S3): nothing to show yet.
            if (!IsOpen && pending && NextChooser(Hands().ConvertAll(HasOfferToShow)) >= 0 && CanOpenNow())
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
                && !WaveManager.ClearBeatPlaying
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

            EnsureBuilt();
            IsOpen = true;
            IsPendingOrOpen = true;
            InputHold.GameplayLocked = true;
            _root.SetActive(true);

            if (!ShowNextChooser())
            {
                Close();
            }
        }

        // P1's hand, then the guests' in seat order.
        private List<CardService> Hands()
        {
            _hands.Clear();
            _hands.Add(_cards);
            _hands.AddRange(CardService.GuestHands);
            return _hands;
        }

        private static bool HasOfferToShow(CardService hand) => hand != null && hand.PendingRelicOffer.Count > 0;

        // The next hand with an offer, or false when every player has chosen.
        private bool ShowNextChooser()
        {
            var next = NextChooser(Hands().ConvertAll(HasOfferToShow));

            if (next < 0)
            {
                return false;
            }

            _chooser = _hands[next];
            var seats = Heartforge.Gameplay.Coop.CoopSession.Seats;
            _seat = Heartforge.Gameplay.Coop.CoopSession.IsActive && next < seats.Count ? seats[next] : null;
            _offer.Clear();
            _offer.AddRange(_chooser.PendingRelicOffer);
            _openedFrame = Time.frameCount;
            OpenedAt = Time.unscaledTime;
            _selected = 0;
            _lastStickX = 0f;

            var heading = LocalizationService.Resolve("CHOOSE A RELIC", "WÄHLE EIN RELIKT");
            _title.text = _seat != null ? _seat.Label + "  -  " + heading : heading;
            _title.color = _seat != null ? _seat.Colour : MenuKit.Accent;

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

            Debug.Log("[Relic] choice offered " + DescribeOffer() + (_seat != null ? " to " + _seat.Label : string.Empty));
            return true;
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
            if (!IsOpen || _chooser == null || index < 0 || index >= _offer.Count)
            {
                return null;
            }

            // Taken while still open, so the reveal does not show the relic the player just chose again.
            var picked = _chooser.TakeRelicOffer(index);
            Debug.Log("[Relic] choice took " + (picked != null ? picked.RelicId : "none") + (_seat != null ? " for " + _seat.Label : string.Empty));

            var director = Heartforge.Gameplay.Coop.CoopDirector.Instance;

            if (_chooser.IsGuestHand && director != null)
            {
                director.SaveGuests();
            }

            // The screen stays up, time still held, while the next player chooses.
            if (!ShowNextChooser())
            {
                Close();
                IsPendingOrOpen = false;
            }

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

            // A10 (playtest 2026-12-09): in co-op only the chooser's own devices, or a guest's pad took P1's relic.
            var devices = _seat != null && _seat.Devices != null && _seat.Devices.Count > 0 ? _seat.Devices : null;
            var keyboard = devices != null ? SeatDevice<Keyboard>(devices) : Keyboard.current;
            var pad = devices != null ? SeatDevice<Gamepad>(devices) : Gamepad.current;
            var mouse = devices != null ? SeatDevice<Mouse>(devices) : Mouse.current;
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

        private static T SeatDevice<T>(IReadOnlyList<InputDevice> devices) where T : InputDevice
        {
            for (var index = 0; index < devices.Count; index++)
            {
                if (devices[index] is T device && device.added)
                {
                    return device;
                }
            }

            return null;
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
            // Its text and colour are set per chooser (ShowNextChooser).
            _title = MenuKit.AddText(root, font, 40, FontStyle.Bold, TextAnchor.MiddleCenter, MenuKit.Accent, 0f, 0f, 0f, 0f);
            Center(_title.rectTransform, 0f, cardTop + 100f, new Vector2(1200f, 56f));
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
