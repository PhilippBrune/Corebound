using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Relics;
using Heartforge.Gameplay.Resources;
using Heartforge.Gameplay.Towers;
using Heartforge.Gameplay.Waves;
using Heartforge.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Heartforge.UI.Gameplay
{
    // Specs/DIY/ENDLESS_SCRAP_2026-11-22.md proposal 1 and 2: between two Endless rounds (after Stage
    // 5's boss, as Stage 1 begins again) a market with Reforge, Overclock and Temper - once each per
    // visit, dearer every round - and Fortify, which can be bought again at +50 %. Time stands still
    // while it is open and no input reaches the game; the devices are read here directly.
    // shortcut: a list rather than the shop's card faces (the spec said "the shop screen draws it");
    // the offers have targets, not cards. Move to card faces if the market grows offers.
    public sealed class EndlessMarketPresenter : MonoBehaviour
    {
        private const float PanelWidth = 1000f;
        private const float PanelHeight = 690f;
        private const float RowTop = 128f;
        private const float RowHeight = 84f;
        private const float RowGap = 10f;

        private enum Kind
        {
            Reforge,
            Overclock,
            Temper,
            Fortify,
            Continue
        }

        private sealed class Offer
        {
            public Kind Kind;
            public string Title;
            public string Detail;
            public int Price;
            public bool Sold;
            public bool Unavailable;
            public RelicData Relic;
            public bool Evolves;
            public TowerRuntimeController Tower;
            public int Slot = -1;
            public string WeaponId;
        }

        private sealed class Row
        {
            public Image Outline;
            public Image Plate;
            public Text Title;
            public Text Detail;
            public Text Price;
        }

        public static bool IsOpen { get; private set; }

        public static EndlessMarketPresenter Instance { get; private set; }

        private readonly List<Offer> _offers = new List<Offer>();
        private WaveManager _waves;
        private ResourceWalletService _wallet;
        private CardService _cards;
        private int _round;
        private int _selected;
        private bool _pending;
        private int _openedFrame;
        private float _lastStickY;

        private GameObject _root;
        private Text _title;
        private Text _walletText;
        private Text _footer;
        private Row[] _rows;

        public void Bind(WaveManager waves)
        {
            if (_waves != null)
            {
                _waves.EndlessRoundStarted -= OnRoundStarted;
            }

            _waves = waves;
            _waves.EndlessRoundStarted += OnRoundStarted;
            Instance = this;
        }

        private void OnDestroy()
        {
            if (_waves != null)
            {
                _waves.EndlessRoundStarted -= OnRoundStarted;
            }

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
            }
        }

        private void OnRoundStarted(int round)
        {
            _round = round;
            _pending = true;
        }

        private void Update()
        {
            // Online every player has a market of their own (owner, 2026-11-24): another player's open
            // market (a remote hold) does not keep this one shut, it takes over from it.
            if (_pending && !GameplayTimeScaleGuard.IsHeldLocally && !CardRewardController.AnyOpen && !WeaponLoadoutPanelPresenter.IsOpen)
            {
                _pending = false;
                Open();
            }

            if (IsOpen)
            {
                ReadInput();
            }
        }

        private void Open()
        {
            if (!GameplayTimeScaleGuard.TryAcquire(this))
            {
                _pending = true;
                return;
            }

            _wallet = FindFirstObjectByType<ResourceWalletService>();
            _cards = FindFirstObjectByType<CardService>();
            BuildOffers();
            EnsureBuilt();
            IsOpen = true;
            InputHold.GameplayLocked = true;
            _openedFrame = Time.frameCount;
            _selected = FirstBuyable();
            _root.SetActive(true);
            Render();
#if UNITY_EDITOR
            Debug.Log("[Endless] market round " + _round + " scrap=" + Scrap + " " + DescribeOffers());
#endif
        }

        // The online test client (-netautoready) leaves the market without hands.
        public static void LeaveOpenMarket()
        {
            var market = FindFirstObjectByType<EndlessMarketPresenter>();

            if (market != null && IsOpen)
            {
                market.Close();
            }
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

        private int Scrap => _wallet != null ? _wallet.CurrentAmount : 0;

        // ---- Offers ---------------------------------------------------------------------------

        private void BuildOffers()
        {
            _offers.Clear();
            _offers.Add(BuildReforge());
            _offers.Add(BuildOverclock());
            _offers.Add(BuildTemper());
            _offers.Add(BuildFortify());
            _offers.Add(new Offer
            {
                Kind = Kind.Continue,
                Title = LocalizationService.Resolve("Continue", "Weiter"),
                Detail = LocalizationService.Resolve("Round " + _round + " begins.", "Runde " + _round + " beginnt.")
            });
        }

        private Offer BuildReforge()
        {
            var offer = new Offer { Kind = Kind.Reforge, Title = LocalizationService.Resolve("Reforge", "Umschmieden"), Price = EndlessMarket.RoundPrice(EndlessMarket.ReforgeBasePrice, _round) };
            offer.Relic = _cards != null ? _cards.PickReforgeTarget(out offer.Evolves) : null;

            if (offer.Relic == null)
            {
                offer.Unavailable = true;
                offer.Detail = LocalizationService.Resolve("Every relic is held and forged.", "Jedes Relikt ist da und geschmiedet.");
            }
            else
            {
                offer.Detail = offer.Evolves
                    ? LocalizationService.Resolve("Forge ", "Schmiede ") + offer.Relic.DisplayName + LocalizationService.Resolve(" into ", " zu ") + offer.Relic.EvolvedDisplayName
                    : LocalizationService.Resolve("Swap ", "Tausche ") + offer.Relic.DisplayName + LocalizationService.Resolve(" for a relic you do not hold", " gegen ein Relikt, das du nicht hast");
            }

            return offer;
        }

        private Offer BuildOverclock()
        {
            var offer = new Offer { Kind = Kind.Overclock, Title = LocalizationService.Resolve("Overclock", "Übertakten"), Price = EndlessMarket.RoundPrice(EndlessMarket.OverclockBasePrice, _round) };
            var bestSteps = int.MaxValue;

            foreach (var tower in FindObjectsByType<TowerRuntimeController>(FindObjectsSortMode.None))
            {
                if (tower == null || tower.Data == null || tower.CanUpgrade || tower.BuiltIndex < 0)
                {
                    continue;
                }

                var steps = EndlessMarket.OverclockSteps(tower.BuiltIndex, tower.Data.TowerId);

                if (steps < bestSteps)
                {
                    bestSteps = steps;
                    offer.Tower = tower;
                }
            }

            if (offer.Tower == null)
            {
                offer.Unavailable = true;
                offer.Detail = LocalizationService.Resolve("No tower at its top level.", "Kein Turm auf höchster Stufe.");
            }
            else
            {
                offer.Detail = offer.Tower.DisplayName + LocalizationService.Resolve(": +10 % damage past its top level (step ", ": +10 % Schaden über die Höchststufe hinaus (Stufe ") + (bestSteps + 1) + ")";
            }

            return offer;
        }

        private Offer BuildTemper()
        {
            var offer = new Offer { Kind = Kind.Temper, Title = LocalizationService.Resolve("Temper", "Härten"), Price = EndlessMarket.RoundPrice(EndlessMarket.TemperBasePrice, _round) };
            var loadout = Heartforge.Gameplay.Combat.PlayerCombatController.FindPrimary()?.Loadout;
            var bestSteps = int.MaxValue;

            for (var index = 0; loadout != null && index < Heartforge.Gameplay.Weapons.WeaponLoadoutRuntime.Capacity; index++)
            {
                var slot = loadout.GetSlot(index);

                if (slot == null || slot.IsEmpty || slot.Tier < Heartforge.Gameplay.Weapons.WeaponTierRules.MaxTier)
                {
                    continue;
                }

                var steps = EndlessMarket.TemperSteps(index, slot.Weapon.WeaponId);

                if (steps < bestSteps)
                {
                    bestSteps = steps;
                    offer.Slot = index;
                    offer.WeaponId = slot.Weapon.WeaponId;
                    offer.Detail = slot.Weapon.DisplayName + LocalizationService.Resolve(" (slot ", " (Platz ") + (index + 1)
                        + LocalizationService.Resolve("): +8 % damage past Legendary (step ", "): +8 % Schaden über Legendär hinaus (Stufe ") + (steps + 1) + ")";
                }
            }

            if (offer.Slot < 0)
            {
                offer.Unavailable = true;
                offer.Detail = LocalizationService.Resolve("No Legendary weapon copy.", "Keine legendäre Waffenkopie.");
            }

            return offer;
        }

        private Offer BuildFortify()
        {
            var steps = EndlessMarket.FortifySteps;
            return new Offer
            {
                Kind = Kind.Fortify,
                Title = LocalizationService.Resolve("Fortify the Core", "Kern befestigen"),
                Detail = LocalizationService.Resolve("Core maximum health +5 % (now +", "Maximales Kernleben +5 % (bisher +") + steps * 5 + " %)",
                Price = EndlessMarket.FortifyPrice(steps)
            };
        }

        private bool IsBuyable(Offer offer)
        {
            return offer.Kind == Kind.Continue || (!offer.Sold && !offer.Unavailable && Scrap >= offer.Price);
        }

        private int FirstBuyable()
        {
            for (var index = 0; index < _offers.Count; index++)
            {
                if (_offers[index].Kind != Kind.Continue && IsBuyable(_offers[index]))
                {
                    return index;
                }
            }

            return _offers.Count - 1;
        }

        private void Choose(int index)
        {
            var offer = _offers[index];

            if (offer.Kind == Kind.Continue)
            {
                Close();
                return;
            }

            if (!IsBuyable(offer) || _wallet == null || !_wallet.TrySpend(offer.Price))
            {
                return;
            }

            var saveManager = _waves != null ? _waves.SaveManagerSource : null;

            switch (offer.Kind)
            {
                case Kind.Reforge:
                    if (_cards == null || _cards.Reforge(offer.Relic, offer.Evolves) == null)
                    {
                        _wallet.AddFlat(offer.Price);
                        return;
                    }

                    offer.Sold = true;
                    break;
                case Kind.Overclock:
                    EndlessMarket.AddOverclock(saveManager, offer.Tower.BuiltIndex, offer.Tower.Data.TowerId);
                    offer.Sold = true;
                    break;
                case Kind.Temper:
                    EndlessMarket.AddTemper(saveManager, offer.Slot, offer.WeaponId);
                    offer.Sold = true;
                    break;
                case Kind.Fortify:
                    var core = GameObject.Find(CombatHitReceiver.CoreAnchorObjectName)?.GetComponent<CombatHitReceiver>();
                    var health = core != null ? core.CurrentHealthNormalized : 1f;
                    EndlessMarket.AddFortify(saveManager);

                    // Rebuilt at the new maximum, keeping the same share filled.
                    if (core != null)
                    {
                        core.RestoreHealthNormalized(health);
                    }

                    _offers[index] = BuildFortify();
                    break;
            }

#if UNITY_EDITOR
            Debug.Log("[Endless] market bought " + offer.Kind + " for " + offer.Price + " - scrap left " + Scrap);
#endif
            Render();
        }

        // ---- Input ----------------------------------------------------------------------------

        private void ReadInput()
        {
            if (Time.frameCount == _openedFrame)
            {
                return;
            }

            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            var mouse = Mouse.current;
            var up = keyboard != null && (keyboard.wKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame);
            var down = keyboard != null && (keyboard.sKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame);
            var confirm = keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame);
            var cancel = keyboard != null && keyboard.escapeKey.wasPressedThisFrame;

            if (pad != null)
            {
                var stickY = pad.leftStick.ReadValue().y;
                up |= pad.dpad.up.wasPressedThisFrame || (stickY > 0.6f && _lastStickY <= 0.6f);
                down |= pad.dpad.down.wasPressedThisFrame || (stickY < -0.6f && _lastStickY >= -0.6f);
                confirm |= pad.buttonSouth.wasPressedThisFrame;
                cancel |= pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame;
                _lastStickY = stickY;
            }

            if (mouse != null)
            {
                var pointer = mouse.position.ReadValue();

                for (var index = 0; index < _rows.Length && index < _offers.Count; index++)
                {
                    if (!MenuKit.Contains(_rows[index].Plate.rectTransform, pointer))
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

            if (up || down)
            {
                _selected = (_selected + (down ? 1 : -1) + _offers.Count) % _offers.Count;
                Render();
            }

            if (cancel)
            {
                Close();
            }
            else if (confirm)
            {
                Choose(_selected);
            }
        }

        // ---- View -----------------------------------------------------------------------------

        private void EnsureBuilt()
        {
            if (_root != null)
            {
                return;
            }

            _root = new GameObject("EndlessMarket");
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 4000;
            var scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var root = _root.GetComponent<RectTransform>();
            var font = UIFontResolver.Resolve();
            var dim = MenuKit.AddImage(root, null, new Color(0f, 0f, 0f, 0.7f));
            MenuKit.Stretch(dim.rectTransform);

            var panel = MenuKit.AddGroup(root, "Panel");
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(PanelWidth, PanelHeight);
            var outline = MenuKit.AddWell(panel, 0f, 0f, PanelWidth, PanelHeight, out _);
            outline.color = MenuKit.Accent;

            _title = MenuKit.AddText(panel, font, 34, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Accent, 40f, 24f, PanelWidth - 80f, 48f);
            _walletText = MenuKit.AddText(panel, font, 26, FontStyle.Bold, TextAnchor.MiddleRight, MenuKit.Ink, 40f, 24f, PanelWidth - 80f, 48f);
            MenuKit.AddText(panel, font, 19, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, 40f, 76f, PanelWidth - 80f, 32f).text =
                LocalizationService.Resolve("What you buy here lasts for the rest of the run.", "Was du hier kaufst, hält den Rest des Runs.");

            _rows = new Row[5];

            for (var index = 0; index < _rows.Length; index++)
            {
                var top = RowTop + index * (RowHeight + RowGap);
                var row = new Row();
                row.Outline = MenuKit.AddWell(panel, 40f, top, PanelWidth - 80f, RowHeight, out row.Plate);
                row.Plate.raycastTarget = false;
                row.Title = MenuKit.AddText(panel, font, 24, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink, 64f, top + 8f, PanelWidth - 300f, 34f);
                row.Detail = MenuKit.AddText(panel, font, 18, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, 64f, top + 42f, PanelWidth - 300f, 30f);
                row.Price = MenuKit.AddText(panel, font, 24, FontStyle.Bold, TextAnchor.MiddleRight, MenuKit.Accent, PanelWidth - 260f, top + 8f, 196f, RowHeight - 16f);
                _rows[index] = row;
            }

            _footer = MenuKit.AddText(panel, font, 18, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, 40f, PanelHeight - 74f, PanelWidth - 80f, 56f);
            _footer.verticalOverflow = VerticalWrapMode.Overflow;
            _root.SetActive(false);
        }

        private void Render()
        {
            _title.text = LocalizationService.Resolve("ROUND MARKET  ·  ROUND ", "RUNDENMARKT  ·  RUNDE ") + _round;
            _walletText.text = LocalizationService.Resolve("Scrap ", "Schrott ") + Scrap;

            for (var index = 0; index < _rows.Length; index++)
            {
                var row = _rows[index];
                var visible = index < _offers.Count;
                row.Plate.gameObject.SetActive(visible);
                row.Outline.gameObject.SetActive(visible);
                row.Title.gameObject.SetActive(visible);
                row.Detail.gameObject.SetActive(visible);
                row.Price.gameObject.SetActive(visible);

                if (!visible)
                {
                    continue;
                }

                var offer = _offers[index];
                var buyable = IsBuyable(offer);
                var selected = index == _selected;
                row.Outline.color = selected ? MenuKit.Accent : MenuKit.EdgeColor;
                row.Title.text = offer.Title;
                row.Title.color = buyable ? MenuKit.Ink : MenuKit.Dim;
                row.Detail.text = offer.Detail;
                row.Price.text = offer.Kind == Kind.Continue ? string.Empty
                    : offer.Sold ? LocalizationService.Resolve("bought", "gekauft")
                    : offer.Unavailable ? "-"
                    : offer.Price + LocalizationService.Resolve(" Scrap", " Schrott");
                row.Price.color = offer.Sold ? MenuKit.Better : (Scrap >= offer.Price ? MenuKit.Accent : MenuKit.Worse);
            }

            _footer.text = LocalizationService.Resolve(
                    "Unspent Scrap becomes XP when the run ends: " + EndlessMarket.ScrapPerExperience + " Scrap = 1 XP.",
                    "Übriger Schrott wird am Ende des Runs zu EP: " + EndlessMarket.ScrapPerExperience + " Schrott = 1 EP.")
                + "\n" + LocalizationService.Resolve("Up / Down choose   ·   Confirm buy   ·   Cancel continue",
                    "Hoch / Runter wählen   ·   Bestätigen kaufen   ·   Abbrechen weiter");
        }

        private string DescribeOffers()
        {
            var builder = new System.Text.StringBuilder();

            foreach (var offer in _offers)
            {
                if (offer.Kind != Kind.Continue)
                {
                    builder.Append(offer.Kind).Append('=').Append(offer.Unavailable ? "n/a" : offer.Price.ToString()).Append(' ');
                }
            }

            return builder.ToString();
        }

#if UNITY_EDITOR
        // Autopilot: buy what the wallet allows, Fortify last and as often as it can, then go on.
        public void DebugBuyAndClose()
        {
            for (var index = 0; index < _offers.Count; index++)
            {
                if (_offers[index].Kind != Kind.Fortify && _offers[index].Kind != Kind.Continue && IsBuyable(_offers[index]))
                {
                    Choose(index);
                }
            }

            var fortify = _offers.FindIndex(offer => offer.Kind == Kind.Fortify);

            while (fortify >= 0 && IsBuyable(_offers[fortify]))
            {
                Choose(fortify);
            }

            Close();
        }
#endif
    }
}
