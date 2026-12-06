using System;
using System.Collections.Generic;
using Heartforge.Demo3D;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Towers;
using Heartforge.Gameplay.Weapons;
using Heartforge.UI.Cards;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Heartforge.Demo3DTP
{
    // Between waves, in the real game's order: a card choice and the shop (both on the game's card
    // faces, TPCardScreen), then a build phase in which the player walks to a free pad and builds a
    // tower from a list.
    public sealed partial class TPGame
    {
        private enum MenuKind { Card, Shop, Tower }

        private sealed class Tower
        {
            public TowerData Data;
            public Vector2 Position;
            public float Timer;
        }

        private sealed class Offer
        {
            public string Name;
            public Func<CardFaceModel> Face;
            public int BaseCost;
            public Action Buy;
            public bool IsWeapon;
            public bool IsRepair;
        }

        private const float MenuInputDelay = 0.4f; // a held fire button or confirm must not pick the first card
        private const float PadReach = 1.8f;
        private const int HealCost = 8;
        private const float HealAmount = 35f;
        // shortcut: the real Mortar's area comes from its own projectile code; one radius here.
        private const float MortarSplash = 1.8f;

        private readonly List<Tower> _towers = new List<Tower>();
        private readonly List<TPHud.Row> _menuRows = new List<TPHud.Row>();
        private readonly List<Action> _menuActions = new List<Action>();
        private readonly List<Offer> _shopOffers = new List<Offer>();
        private readonly Dictionary<TowerData, Sprite> _towerSprites = new Dictionary<TowerData, Sprite>();
        private readonly List<CardData> _offeredCards = new List<CardData>();
        private bool _menuOpen;
        private MenuKind _menuKind;
        private string _menuHeader;
        private string _menuFooter;
        private int _menuSelected;
        private float _menuAge;
        private float _navHeld;
        private bool[] _padUsed;
        private int _menuPad;
        private bool _botBuild;
        private bool _botNextWave;

        private void BuildPads()
        {
            _padUsed = new bool[_pads.Length];

            foreach (var pad in _pads)
            {
                Demo3DArena.BuildPad(_runRoot, pad);
            }
        }

        // ---- Card choice --------------------------------------------------------------------------

        private void OpenCardChoice()
        {
            _phase = Phase.Card;
            _offeredCards.Clear();
            var candidates = _cardPool.FindAll(card => !card.IsWeaponCard || !_owned.Contains(card.GrantedWeapon));

            while (_offeredCards.Count < 3 && candidates.Count > 0)
            {
                var pick = candidates[UnityEngine.Random.Range(0, candidates.Count)];
                candidates.Remove(pick);
                _offeredCards.Add(pick);
            }

            if (_offeredCards.Count == 0)
            {
                OpenShop();
                return;
            }

            ShowCards(MenuKind.Card, "Choose a card", "A/D, D-pad or mouse to choose  ·  Enter / A / click to take",
                _offeredCards.ConvertAll(card => CardFacePresentation.Build(card, card.Rarity, CardFaceContext.Empty)), null, null, true);
        }

        private void PickCard(int index)
        {
            var card = _offeredCards[index];

            if (card.IsWeaponCard)
            {
                GainWeapon(card.GrantedWeapon);
            }
            else
            {
                foreach (var effect in card.Effects)
                {
                    _cards.Apply(effect);
                }
            }

            Debug.Log("[Demo3DTP] CARD picked '" + card.DisplayName + "' (" + card.CardId + ", slot " + (index + 1) + ") from ["
                + string.Join(" | ", _offeredCards.ConvertAll(offered => offered.DisplayName)) + "] -> " + StatLine());
            OpenShop();
        }

        private string StatLine()
        {
            return "damage x" + _cards.WeaponDamageMultiplier.ToString("0.00") + ", interval x" + _cards.WeaponFireIntervalMultiplier.ToString("0.00")
                + ", shot speed x" + _cards.ProjectileSpeedMultiplier.ToString("0.00") + ", move x" + _cards.PlayerMovementSpeedMultiplier.ToString("0.00")
                + ", scrap x" + _cards.ResourceGainMultiplier.ToString("0.00") + ", towers x" + _cards.TowerDamageMultiplier.ToString("0.00")
                + ", taken x" + _cards.IncomingDamageTakenMultiplier.ToString("0.00") + ", weapons " + OwnedNames();
        }

        // ---- Shop ---------------------------------------------------------------------------------

        private void OpenShop()
        {
            _phase = Phase.Shop;
            _shopOffers.Clear();
            var repairLine = new CardEffectLine(CardStat.Health, "+" + HealAmount.ToString("0"), "health", CardEffectPolarity.Gain, "Restore " + HealAmount.ToString("0") + " health.",
                CardEffectKey.None, HealAmount);
            _shopOffers.Add(new Offer { Name = "Field repair", BaseCost = HealCost, IsRepair = true,
                Face = () => new CardFaceModel("Field repair", CardRarity.Common, "Repair", CardFaceHeroKind.Stat, repairLine, null, new[] { repairLine },
                    CardFaceModel.NoChips, default, "Restore " + HealAmount.ToString("0") + " health.", string.Empty, default),
                Buy = () => _player.Health = Mathf.Min(_player.MaxHealth, _player.Health + HealAmount) });

            var unowned = Array.FindAll(_allWeapons, weapon => !_owned.Contains(weapon));

            for (var index = 0; index < Mathf.Min(2, unowned.Length); index++)
            {
                var weapon = unowned[index];
                var card = _cardPool.Find(candidate => candidate.GrantedWeapon == weapon);
                _shopOffers.Add(new Offer { Name = weapon.DisplayName, BaseCost = weapon.BasePurchaseCost, IsWeapon = true,
                    Face = () => card != null ? CardFacePresentation.Build(card, weapon.Rarity, CardFaceContext.Empty)
                        : CardFacePresentation.BuildUnlock(weapon.DisplayName, "Weapon", weapon.Summary, CardStat.Damage, 0, 0, false, string.Empty, weapon),
                    Buy = () => GainWeapon(weapon) });
            }

            var stats = _cardPool.FindAll(card => !card.IsWeaponCard);

            if (stats.Count > 0)
            {
                var card = stats[UnityEngine.Random.Range(0, stats.Count)];
                _shopOffers.Add(new Offer { Name = card.DisplayName, BaseCost = 10 + 6 * (int)card.Rarity,
                    Face = () => CardFacePresentation.Build(card, card.Rarity, CardFaceContext.Empty), Buy = () => Array.ForEach(card.Effects, _cards.Apply) });
            }

            ShowShop(true);
        }

        private void ShowShop(bool reveal)
        {
            var faces = new List<CardFaceModel>();
            var dimmed = new List<bool>();

            foreach (var offer in _shopOffers)
            {
                var price = TPMath.Price(offer.BaseCost, _cards.PurchaseCostMultiplier);
                faces.Add(offer.Face().WithPrice(new CardFacePrice(price, _scrap)));
                dimmed.Add(_scrap < price);
            }

            ShowCards(MenuKind.Shop, "Shop", "A/D, D-pad or mouse to choose  ·  Enter / A / click to buy  ·  Scrap: " + _scrap, faces, dimmed, "Continue", reveal);
        }

        private void BuyOffer(int index)
        {
            if (index >= _shopOffers.Count)
            {
                OpenBuildPhase();
                return;
            }

            var offer = _shopOffers[index];
            var price = TPMath.Price(offer.BaseCost, _cards.PurchaseCostMultiplier);

            if (_scrap < price)
            {
                return;
            }

            _scrap -= price;
            offer.Buy();
            _shopOffers.RemoveAt(index);
            Debug.Log("[Demo3DTP] SHOP bought '" + offer.Name + "' for " + price + ", scrap left " + _scrap + ", weapons " + OwnedNames());
            ShowShop(false);
            _cardScreen.Select(Mathf.Min(index, _cardScreen.Count - 1));
        }

        // ---- Build phase --------------------------------------------------------------------------

        private void OpenBuildPhase()
        {
            CloseMenu();
            _phase = Phase.Build;
            _phaseTimer = BuildPhaseSeconds;
            _botBuildTimer = 0f;
        }

        private int NearestFreePad(Vector2 from, float reach)
        {
            var best = -1;
            var bestDistance = reach;

            for (var index = 0; index < _padUsed.Length; index++)
            {
                var distance = Vector2.Distance(from, _pads[index]);

                if (!_padUsed[index] && distance < bestDistance)
                {
                    best = index;
                    bestDistance = distance;
                }
            }

            return best;
        }

        private string BuildPrompt()
        {
            if (_phase != Phase.Build)
            {
                return string.Empty;
            }

            return NearestFreePad(_player.Position, PadReach) >= 0 ? "F / Y  build a tower here" : "Walk to a free pad to build  ·  G / Back  start the wave";
        }

        private void UpdateBuildInput()
        {
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            var build = _botBuild || (!_auto && ((keyboard != null && keyboard.fKey.wasPressedThisFrame) || (pad != null && pad.buttonNorth.wasPressedThisFrame)));
            var next = _botNextWave || (!_auto && ((keyboard != null && keyboard.gKey.wasPressedThisFrame) || (pad != null && pad.selectButton.wasPressedThisFrame)));
            _botBuild = _botNextWave = false;

            if (next)
            {
                StartWave(_wave + 1);
                return;
            }

            var free = NearestFreePad(_player.Position, PadReach);

            if (build && free >= 0)
            {
                OpenTowerMenu(free);
            }
        }

        private void OpenTowerMenu(int pad)
        {
            _menuPad = pad;
            _menuRows.Clear();
            _menuActions.Clear();

            foreach (var data in _towerTypes)
            {
                var type = data;
                var price = TPMath.Price(data.BuildCost, _cards.PurchaseCostMultiplier);
                var dps = data.DamagePerSecond * DamageScale * _cards.TowerDamageMultiplier;
                _menuRows.Add(new TPHud.Row { Title = data.DisplayName, Price = price + " Scrap", Enabled = _scrap >= price,
                    Body = "DPS " + dps.ToString("0") + "  ·  range " + data.Range.ToString("0.#") + "  ·  every " + data.FireIntervalSeconds.ToString("0.##") + " s  ·  " + data.Strengths });
                _menuActions.Add(() => BuildTower(type, price));
            }

            _menuRows.Add(new TPHud.Row { Title = "Cancel", Body = "Back to the arena.", Price = string.Empty, Enabled = true });
            _menuActions.Add(CloseMenu);
            _menuKind = MenuKind.Tower;
            _menuHeader = "Build on pad " + (pad + 1);
            _menuFooter = "W/S or D-pad  ·  Enter / Space / A to build  ·  Esc / B cancel  ·  Scrap: " + _scrap;
            OpenMenuCommon();
            _hud.ShowMenu(_menuHeader, _menuRows, _menuSelected, _menuFooter);
        }

        private void BuildTower(TowerData data, int price)
        {
            _scrap -= price;
            _padUsed[_menuPad] = true;
            var position = _pads[_menuPad];

            if (!_towerSprites.TryGetValue(data, out var sprite))
            {
                sprite = Demo3DVisuals.LoadSprite(data.SpritePath, 2.3f);
                _towerSprites[data] = sprite;
            }

            var root = new GameObject("Tower_" + data.TowerId).transform;
            root.SetParent(_runRoot, false);
            root.localPosition = Demo3DVisuals.World(position, 0.05f);
            Demo3DVisuals.Billboard(root, "Sprite", sprite);
            Demo3DVisuals.Flat(root, "BlobShadow", _shadowSprite, 0.03f, _shadow).localScale = Vector3.one * 1.8f;
            _towers.Add(new Tower { Data = data, Position = position, Timer = 0.3f });
            _lastBuiltPad = _menuPad;
            _botBuiltWave = _wave;
            Debug.Log("[Demo3DTP] TOWER built '" + data.DisplayName + "' on pad " + (_menuPad + 1) + " for " + price + " (damage " + (data.DamageProfile != null ? data.DamageProfile.BaseDamage : 0f)
                + " x" + DamageScale + ", range " + data.Range + ", every " + data.FireIntervalSeconds + " s), scrap left " + _scrap);
            CloseMenu();
        }

        private void UpdateTowers(float deltaTime)
        {
            foreach (var tower in _towers)
            {
                tower.Timer -= deltaTime;
                var target = Nearest(tower.Position, tower.Data.Range);

                if (target == null || tower.Timer > 0f)
                {
                    continue;
                }

                tower.Timer = tower.Data.FireIntervalSeconds;
                var damage = (tower.Data.DamageProfile != null ? tower.Data.DamageProfile.BaseDamage : 1f) * DamageScale * _cards.TowerDamageMultiplier;
                var toTarget = target.Position - tower.Position;

                if (tower.Data.TowerId == "tower_mortar")
                {
                    const float Flight = 0.9f;
                    Fire(tower.Position, toTarget / Flight, damage, Flight, false, MortarSplash, 1.6f, "Towers", 0, true);
                }
                else
                {
                    var speed = tower.Data.Projectile != null ? tower.Data.Projectile.Speed : 16f;
                    Fire(tower.Position + toTarget.normalized * 0.4f, toTarget.normalized * speed, damage, tower.Data.Range / speed + 0.2f, false, 0f, 1.5f, "Towers",
                        tower.Data.Projectile != null ? tower.Data.Projectile.PierceCount : 0);
                }
            }
        }

        // ---- Menus --------------------------------------------------------------------------------

        private void ShowCards(MenuKind kind, string header, string footer, IList<CardFaceModel> faces, IList<bool> dimmed, string button, bool reveal)
        {
            _menuKind = kind;

            if (reveal)
            {
                OpenMenuCommon();
            }

            _cardScreen.Show(header, footer, faces, dimmed ?? new bool[faces.Count], button, reveal);
        }

        private void OpenMenuCommon()
        {
            _menuOpen = true;
            _menuSelected = 0;
            _menuAge = 0f;
            _firing = false;
            _beam.gameObject.SetActive(false);
        }

        private void CloseMenu()
        {
            _menuOpen = false;
            _hud?.HideMenu();
            _cardScreen?.Hide();
        }

        private void UpdateMenu(float deltaTime)
        {
            _menuAge += deltaTime;

            if (_menuKind == MenuKind.Tower)
            {
                UpdateTowerMenu(deltaTime);
                return;
            }

            var pick = _auto ? BotMenuChoice() : ReadCardInput(deltaTime);

            if (pick < 0)
            {
                return;
            }

            _cardScreen.Select(pick);

            if (_menuKind == MenuKind.Card)
            {
                PickCard(pick);
            }
            else
            {
                BuyOffer(pick);
            }
        }

        // Left/right (keys, D-pad, stick) and mouse hover move the selection; Enter / A / a click takes it.
        private int ReadCardInput(float deltaTime)
        {
            var count = _cardScreen.Count;
            var step = HorizontalStep(deltaTime);

            if (step != 0)
            {
                _cardScreen.Select((_cardScreen.Selected + step + count) % count);
            }

            var mouse = Mouse.current;

            if (mouse != null)
            {
                var hover = _cardScreen.HitTest(mouse.position.ReadValue());

                if (hover >= 0 && mouse.delta.ReadValue().sqrMagnitude > 0.5f && hover != _cardScreen.Selected)
                {
                    _cardScreen.Select(hover);
                }

                if (hover >= 0 && _menuAge > MenuInputDelay && mouse.leftButton.wasPressedThisFrame)
                {
                    return hover;
                }
            }

            return _menuAge > MenuInputDelay && ConfirmPressed() ? _cardScreen.Selected : -1;
        }

        private void UpdateTowerMenu(float deltaTime)
        {
            var pick = -1;

            if (_auto)
            {
                pick = BotMenuChoice();
            }
            else
            {
                _menuSelected = (_menuSelected + VerticalStep(deltaTime) + _menuRows.Count) % _menuRows.Count;

                if (_menuAge > MenuInputDelay && ConfirmPressed())
                {
                    pick = _menuSelected;
                }
                else if (_menuAge > MenuInputDelay && CancelPressed())
                {
                    CloseMenu();
                    return;
                }
            }

            if (pick >= 0 && pick < _menuRows.Count && _menuRows[pick].Enabled)
            {
                _menuSelected = pick;
                _menuActions[pick]();
            }

            if (_menuOpen)
            {
                _hud.ShowMenu(_menuHeader, _menuRows, _menuSelected, _menuFooter);
            }
        }

        private int HorizontalStep(float deltaTime)
        {
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            var step = 0;

            if (keyboard != null)
            {
                step += (keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame ? 1 : 0) - (keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame ? 1 : 0);
            }

            if (pad != null)
            {
                step += (pad.dpad.right.wasPressedThisFrame ? 1 : 0) - (pad.dpad.left.wasPressedThisFrame ? 1 : 0);
                step += StickStep(pad.leftStick.ReadValue().x, deltaTime);
            }

            return Mathf.Clamp(step, -1, 1);
        }

        private int VerticalStep(float deltaTime)
        {
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            var step = 0;

            if (keyboard != null)
            {
                step += (keyboard.sKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame ? 1 : 0) - (keyboard.wKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame ? 1 : 0);
            }

            if (pad != null)
            {
                step += (pad.dpad.down.wasPressedThisFrame ? 1 : 0) - (pad.dpad.up.wasPressedThisFrame ? 1 : 0);
                step -= StickStep(pad.leftStick.ReadValue().y, deltaTime);
            }

            return Mathf.Clamp(step, -1, 1);
        }

        // A stick push steps once, then repeats every 0.25 s while held.
        private int StickStep(float axis, float deltaTime)
        {
            if (Mathf.Abs(axis) <= 0.6f)
            {
                _navHeld = 0f;
                return 0;
            }

            _navHeld -= deltaTime;

            if (_navHeld > 0f)
            {
                return 0;
            }

            _navHeld = 0.25f;
            return axis > 0f ? 1 : -1;
        }

        private static bool CancelPressed()
        {
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            return (keyboard != null && (keyboard.escapeKey.wasPressedThisFrame || keyboard.backspaceKey.wasPressedThisFrame)) || (pad != null && pad.buttonEast.wasPressedThisFrame);
        }
    }
}
