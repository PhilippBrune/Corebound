using System.Collections.Generic;
using System.Text;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Waves;
using Heartforge.Gameplay.Weapons;
using Heartforge.Input;
using Heartforge.UI.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.UI.Gameplay
{
    // WeaponLoadout.md, UI in Intermission: six slots navigable with the d-pad, each with name,
    // archetype and tier; the active Set Bonus per archetype in plain words with the next tier's
    // requirement; sell and rearrange; the projectile budget as used-of-total.
    //
    // Controller-first with nothing but Navigate / Confirm / Cancel: Left/Right picks a slot,
    // Up/Down picks an action, Confirm runs it. While open the input context is UI + System only,
    // so the player neither walks nor fires and Build's Confirm cannot also end the Intermission.
    //
    // Opened with the Loadout action (Select / I) during an Intermission, and automatically when a
    // weapon arrived with every slot full, since that weapon waits for a decision.
    //
    // WEAPON_MENU_2026-10-22: what the panel shows is WeaponMenuView's; this decides the actions and
    // the numbers (PlayerCombatController.DescribeSlot, the shot's own resolvers).
    public sealed class WeaponLoadoutPanelPresenter : MonoBehaviour
    {
        private const float ActionTop = 262f;
        private const float PendingActionTop = 734f;

        // 0.4.1 C3 (T2, D5): every local co-op seat has its own panel on its own player, read by its own
        // reader, buying from the one shared wallet. These two answer for all of them ("a panel is open",
        // "one toggled this frame"); IsOpenFor asks about one player's.
        private static readonly List<WeaponLoadoutPanelPresenter> s_panels = new List<WeaponLoadoutPanelPresenter>(3);

        // The pause presenter asks this to avoid opening on the same Escape press that closed us
        // (UI Cancel and System Pause share Escape - see the Escape dual-binding gotcha).
        public static bool IsOpen
        {
            get
            {
                for (var index = 0; index < s_panels.Count; index++)
                {
                    if (s_panels[index]._isOpen)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public static bool IsOpenFor(PlayerCombatController player)
        {
            for (var index = 0; index < s_panels.Count; index++)
            {
                if (s_panels[index]._player == player && s_panels[index]._isOpen)
                {
                    return true;
                }
            }

            return false;
        }

        public static int LastToggleFrame { get; private set; } = -1;

        private enum PanelAction
        {
            Upgrade,
            Sell,
            MoveLeft,
            MoveRight,
            PlacePending,
            DeclinePending,
            Close
        }

        private readonly List<PanelAction> _actions = new List<PanelAction>();
        private readonly List<WeaponMenuView.ActionRow> _actionRows = new List<WeaponMenuView.ActionRow>();
        private readonly List<float> _dpsBuffer = new List<float>();
        private readonly StringBuilder _builder = new StringBuilder(512);

        private PlayerCombatController _player;
        private HeartforgeInputReader _inputReader;
        private WaveManager _waveManager;
        private InputContextData _panelContext;
        private InputContextData _gameplayContext;
        private GameObject _canvasObject;
        private WeaponMenuView _view;
        private int _selectedSlot;
        private int _selectedAction;
        private int _renderedVersion = -1;
        private int _renderedScrap = -1;
        private bool _isOpen;
        private int _toggleFrame = -1;

        public void Bind(PlayerCombatController player)
        {
            _player = player;
        }

        private void Start()
        {
            if (_player == null)
            {
                _player = GetComponent<PlayerCombatController>();
            }

            _waveManager = FindFirstObjectByType<WaveManager>();
            s_panels.Add(this);
            BindInputReader();
            _panelContext = InputContextData.CreateRuntime(false, false, true, true);
            _gameplayContext = InputContextData.CreateRuntime(true, true, false, true);
        }

        private void OnDestroy()
        {
            UnbindInputReader();
            s_panels.Remove(this);

            if (_canvasObject != null)
            {
                Destroy(_canvasObject);
            }
        }

        private void BindInputReader()
        {
            _inputReader = ResolveReader(_player != null ? _player.Seat : null, gameObject.scene);

            if (_inputReader == null)
            {
                return;
            }

            _inputReader.LoadoutPressed += OnLoadoutPressed;
            _inputReader.NavigatePerformed += OnNavigate;
            _inputReader.ConfirmPressed += OnConfirm;
            _inputReader.CancelPressed += OnCancel;
        }

        // A guest's panel hears only its seat's reader. P1's: MainMenu.unity and SampleScene.unity each carry
        // a reader; bind the one in the player's scene, the same rule the autopilot had to learn.
        public static HeartforgeInputReader ResolveReader(Heartforge.Gameplay.Coop.CoopSession.Seat seat, UnityEngine.SceneManagement.Scene scene)
        {
            if (seat != null)
            {
                return seat.Reader;
            }

            var readers = FindObjectsByType<HeartforgeInputReader>(FindObjectsSortMode.None);

            for (var index = 0; index < readers.Length; index++)
            {
                if (readers[index] != null && !readers[index].IsGuest && readers[index].gameObject.scene == scene)
                {
                    return readers[index];
                }
            }

            return readers.Length > 0 ? readers[0] : null;
        }

        private void UnbindInputReader()
        {
            if (_inputReader == null)
            {
                return;
            }

            _inputReader.LoadoutPressed -= OnLoadoutPressed;
            _inputReader.NavigatePerformed -= OnNavigate;
            _inputReader.ConfirmPressed -= OnConfirm;
            _inputReader.CancelPressed -= OnCancel;
        }

        private void Update()
        {
            if (_player == null || _waveManager == null)
            {
                return;
            }

            var canOpen = CanOpenNow();

            if (_isOpen && !canOpen)
            {
                Close();
                return;
            }

            // A weapon waiting for a slot opens the panel by itself at the first chance.
            if (!_isOpen && canOpen && _player.Loadout.HasPendingWeapon && _toggleFrame != Time.frameCount)
            {
                Open();
            }

            // Co-op: another seat's buy changes this panel's wallet and price chips too.
            if (_isOpen && (_player.Loadout.Version != _renderedVersion
                || (Heartforge.Gameplay.Coop.CoopSession.IsActive && _player.CurrentScrap != _renderedScrap)))
            {
                Refresh();
            }

            if (!_isOpen)
            {
                return;
            }

            if (Heartforge.Gameplay.Coop.CoopSession.IsActive)
            {
                _view.PlaceForSeat(SeatIndex, _canvasObject.GetComponent<RectTransform>().rect.size);
            }

            // The mouse is P1's.
            if (!_player.IsGuest)
            {
                UpdateMouse();
            }
        }

        private int SeatIndex => _player.Seat != null ? _player.Seat.Index : 0;

        // Playtest 2026-09-27: "replace interaction is not working with mouse click." The panel was
        // controller/keyboard only - it never read the mouse at all, so the Replace row could be
        // read but not pressed. The gameplay scene carries no EventSystem (the HUD canvases are
        // additive and none of them has a raycaster), so pointer input is hit-tested by hand here,
        // the same way CardRewardPresenter and MainMenuRoutePanelPresenter already do it.
        //
        // Hover selects and click confirms, matching the reward screen, so one mental model covers
        // both. Clicking a weapon slot selects that slot rather than firing an action, because the
        // destructive actions (Sell, Replace) must stay a deliberate second click.
        private Vector2 _lastPointerPosition;

        private void UpdateMouse()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;

            if (mouse == null)
            {
                return;
            }

            var pointer = mouse.position.ReadValue();
            var moved = (pointer - _lastPointerPosition).sqrMagnitude > 4f;
            _lastPointerPosition = pointer;
            var clicked = mouse.leftButton.wasPressedThisFrame;

            if (!moved && !clicked)
            {
                return;
            }

            for (var index = 0; index < WeaponLoadoutRuntime.Capacity; index++)
            {
                if (index >= _player.Loadout.UnlockedSlotCount
                    || !RectTransformUtility.RectangleContainsScreenPoint(_view.SlotRect(index), pointer, null))
                {
                    continue;
                }

                if (index != _selectedSlot)
                {
                    _selectedSlot = index;
                    _selectedAction = 0;
                    _sellArmed = false;
                    Refresh();
                }

                return;
            }

            for (var index = 0; index < _view.ActionCount && index < _actions.Count; index++)
            {
                var actionRect = _view.ActionRect(index);

                if (!actionRect.gameObject.activeInHierarchy
                    || !RectTransformUtility.RectangleContainsScreenPoint(actionRect, pointer, null))
                {
                    continue;
                }

                if (index != _selectedAction)
                {
                    _selectedAction = index;

                    if (DisarmSell())
                    {
                        Refresh();
                    }
                    else
                    {
                        RefreshActionHighlight();
                    }
                }

                if (clicked)
                {
                    OnConfirm();
                }

                return;
            }
        }

        private bool CanOpenNow()
        {
            // A downed player cannot open it, and an open one closes when its player goes down.
            if ((_waveManager.State != WaveState.Intermission && !_waveManager.IsHoldingForLoadout) || Time.timeScale <= 0f || !_player.IsAlive)
            {
                return false;
            }

            // 0.4.1 C4: per seat - a guest that left the shop may open its panel while the others still shop.
            var shop = FindFirstObjectByType<Heartforge.Gameplay.Shop.ShopService>();
            return shop == null || !shop.IsOpenFor(_player);
        }

        private void OnLoadoutPressed()
        {
            if (_toggleFrame == Time.frameCount)
            {
                return;
            }

            if (_isOpen)
            {
                Close();
            }
            else if (_player != null && _waveManager != null && CanOpenNow())
            {
                Open();
            }
        }

        private void Open()
        {
            EnsureBuilt();
            _isOpen = true;
            _toggleFrame = LastToggleFrame = Time.frameCount;
            _selectedSlot = Mathf.Clamp(_selectedSlot, 0, Mathf.Max(0, _player.Loadout.UnlockedSlotCount - 1));
            _selectedAction = 0;
            _view.SetVisible(true);
            _inputReader?.ApplyContext(_panelContext);
            _inputReader?.ResetInputState();
            Refresh();
        }

        private void Close()
        {
            _sellArmed = false;
            _isOpen = false;
            _toggleFrame = LastToggleFrame = Time.frameCount;

            if (_view != null)
            {
                _view.SetVisible(false);
            }

            _inputReader?.ApplyContext(_gameplayContext);
            _inputReader?.ResetInputState();
        }

        private void OnNavigate(Vector2 input)
        {
            if (!_isOpen || _toggleFrame == Time.frameCount)
            {
                return;
            }

            if (Mathf.Abs(input.x) >= 0.5f && Mathf.Abs(input.x) > Mathf.Abs(input.y))
            {
                var count = Mathf.Max(1, _player.Loadout.UnlockedSlotCount);
                _selectedSlot = (_selectedSlot + (input.x > 0f ? 1 : -1) + count) % count;
                _selectedAction = 0;
                _sellArmed = false;
                Refresh();
            }
            else if (Mathf.Abs(input.y) >= 0.5f && _actions.Count > 0)
            {
                _selectedAction = (_selectedAction + (input.y > 0f ? -1 : 1) + _actions.Count) % _actions.Count;

                if (DisarmSell())
                {
                    Refresh();
                }
                else
                {
                    RefreshActionHighlight();
                }
            }
        }

        private bool _sellArmed;

        // True when a pending sell was armed and is now cancelled, so the row needs redrawing.
        private bool DisarmSell()
        {
            var was = _sellArmed;
            _sellArmed = false;
            return was;
        }

        private void OnConfirm()
        {
            // Same-frame guard: the Confirm that opened something must not also run an action.
            if (!_isOpen || _toggleFrame == Time.frameCount || _selectedAction < 0 || _selectedAction >= _actions.Count)
            {
                return;
            }

            switch (_actions[_selectedAction])
            {
                case PanelAction.Upgrade:
                    _player.TryUpgradeSlot(_selectedSlot);
                    break;
                case PanelAction.Sell:
                    // Playtest 2026-11-22: selling asks once - the first press arms, the second sells.
                    if (!_sellArmed)
                    {
                        _sellArmed = true;
                        break;
                    }

                    _sellArmed = false;
                    _player.TrySellSlot(_selectedSlot);
                    break;
                case PanelAction.MoveLeft:
                    _player.SwapSlots(_selectedSlot, _selectedSlot - 1);
                    _selectedSlot = Mathf.Max(0, _selectedSlot - 1);
                    break;
                case PanelAction.MoveRight:
                    _player.SwapSlots(_selectedSlot, _selectedSlot + 1);
                    _selectedSlot = Mathf.Min(_player.Loadout.UnlockedSlotCount - 1, _selectedSlot + 1);
                    break;
                case PanelAction.PlacePending:
                    _player.TryPlacePendingWeapon(_selectedSlot);
                    break;
                case PanelAction.DeclinePending:
                    _player.DeclinePendingWeapon();
                    break;
                case PanelAction.Close:
                    Close();
                    return;
            }

            // The Scrap spent is saved at once, so a guest's weapons must be too (P1's save themselves). Not in the
            // controller's OnLoadoutChanged: it also fires while a guest is being restored, before its cards are back.
            if (_player.IsGuest && Heartforge.Gameplay.Coop.CoopDirector.Instance != null)
            {
                Heartforge.Gameplay.Coop.CoopDirector.Instance.SaveGuests();
            }

            Refresh();
        }

        private void OnCancel()
        {
            if (!_isOpen || _toggleFrame == Time.frameCount)
            {
                return;
            }

            // Cancel with a weapon pending is "decline", which the spec requires to always be
            // possible - and it must be deliberate, so it takes the second press.
            if (_player.Loadout.HasPendingWeapon)
            {
                _selectedAction = Mathf.Max(0, _actions.IndexOf(PanelAction.DeclinePending));
                RefreshActionHighlight();
                return;
            }

            Close();
        }

        private void Refresh()
        {
            if (_canvasObject == null)
            {
                return;
            }

            var loadout = _player.Loadout;
            _renderedVersion = loadout.Version;
            _renderedScrap = _player.CurrentScrap;
            var distinct = 0;

            for (var index = 0; index < WeaponLoadoutRuntime.Capacity; index++)
            {
                var slot = loadout.GetSlot(index);
                _view.SetSlot(index, slot, index >= loadout.UnlockedSlotCount, index == _selectedSlot);
                var weaponId = slot != null && !slot.IsEmpty ? slot.Weapon.WeaponId : null;
                _view.SetSlotCopies(index, weaponId != null ? loadout.CountCopies(weaponId) : 0);

                if (weaponId != null && FirstSlotOf(loadout, weaponId) == index)
                {
                    distinct++;
                }
            }

            if (loadout.HasPendingWeapon)
            {
                var hasEmpty = loadout.FilledSlotCount < loadout.UnlockedSlotCount;
                _view.SetHeader(LocalizationService.Resolve("NEW WEAPON", "NEUE WAFFE"),
                    hasEmpty
                        ? LocalizationService.Resolve("choose a slot for it, or decline", "wähle einen Platz dafür oder lehne ab")
                        : LocalizationService.Resolve("every slot is full - pick one to replace, or decline", "alle Plätze sind belegt - wähle einen zum Ersetzen oder lehne ab"),
                    _player.CurrentScrap);
                RenderCompare(loadout);
            }
            else
            {
                _view.SetHeader(LocalizationService.Resolve("WEAPONS", "WAFFEN"),
                    loadout.FilledSlotCount + LocalizationService.Resolve(" of ", " von ") + loadout.UnlockedSlotCount + LocalizationService.Resolve(" slots", " Plätzen")
                    + "  ·  Arsenal: " + distinct + LocalizationService.Resolve(" of 6 different", " von 6 verschieden"),
                    _player.CurrentScrap);
                RenderDetail(loadout);
            }

            RebuildActions(loadout);
            _view.SetFooter(BuildFooter(loadout.HasPendingWeapon));
            RefreshActionHighlight();
        }

        private static int FirstSlotOf(WeaponLoadoutRuntime loadout, string weaponId)
        {
            for (var index = 0; index < WeaponLoadoutRuntime.Capacity; index++)
            {
                var slot = loadout.GetSlot(index);

                if (slot != null && !slot.IsEmpty && slot.Weapon.WeaponId == weaponId)
                {
                    return index;
                }
            }

            return -1;
        }

        private void RenderDetail(WeaponLoadoutRuntime loadout)
        {
            var slot = loadout.GetSlot(_selectedSlot);

            if (slot == null || slot.IsEmpty)
            {
                _view.ShowDetail(null, 0, default, default, string.Empty, string.Empty);
                return;
            }

            var now = _player.DescribeSlot(_selectedSlot, slot.Tier);
            var next = slot.Tier < WeaponTierRules.MaxTier ? _player.DescribeSlot(_selectedSlot, slot.Tier + 1) : default;
            _view.ShowDetail(slot.Weapon, slot.Tier, now, next, DescribeRank(loadout, now.DamagePerSecond), BuildSetText(loadout, slot.Weapon), slot.Modifiers.ExplodeOnExpireBlocked);
        }

        // "2nd of your 4": where this copy's damage per second stands among the equipped ones.
        private string DescribeRank(WeaponLoadoutRuntime loadout, float dps)
        {
            _dpsBuffer.Clear();

            for (var index = 0; index < WeaponLoadoutRuntime.Capacity; index++)
            {
                var slot = loadout.GetSlot(index);

                if (slot != null && !slot.IsEmpty)
                {
                    _dpsBuffer.Add(_player.DescribeSlot(index, slot.Tier).DamagePerSecond);
                }
            }

            if (_dpsBuffer.Count <= 1)
            {
                return string.Empty;
            }

            var rank = 1;

            foreach (var other in _dpsBuffer)
            {
                if (other > dps + 0.001f)
                {
                    rank++;
                }
            }

            return rank + Ordinal(rank) + LocalizationService.Resolve(" of your ", " von deinen ") + _dpsBuffer.Count;
        }

        private static string Ordinal(int rank)
        {
            if (LocalizationService.IsGerman)
            {
                return ".";
            }

            return rank == 1 ? "st" : rank == 2 ? "nd" : rank == 3 ? "rd" : "th";
        }

        // The selected weapon's set as progress (P4-1): its tiers with their effects, the reached
        // ones in gold, and what one more copy would give.
        private string BuildSetText(WeaponLoadoutRuntime loadout, WeaponData weapon)
        {
            _builder.Clear();

            // The tiers count what the set counts: a class that counts an extra copy (the Vanguard)
            // reaches them sooner, and shows that copy as "(+1)" beside the equipped ones
            // (WeaponLoadout.md, Intermission).
            var equipped = loadout.CountCopies(weapon.WeaponId);
            var copies = equipped;

            foreach (var bonus in loadout.ActiveSetBonuses)
            {
                if (bonus.Weapon == weapon)
                {
                    copies = bonus.Copies;
                    equipped = bonus.EquippedCopies;
                }
            }

            _builder.Append("<b>").Append(LocalizationService.Resolve("SET BONUS", "SETBONUS")).Append("</b>   ")
                .Append("<color=#EFEDE6>").Append(weapon.DisplayName).Append(" ×").Append(equipped)
                .Append(copies > equipped ? " <color=#FFC75A>(+" + (copies - equipped) + ")</color>" : string.Empty).Append("</color>\n");
            var tiers = weapon.SetBonuses;
            var shown = 0;

            for (var index = 0; tiers != null && index < tiers.Length && shown < 3; index++)
            {
                var tier = tiers[index];

                if (tier == null || (tier.RequiredCopies <= copies && index + 1 < tiers.Length && tiers[index + 1] != null && tiers[index + 1].RequiredCopies <= copies))
                {
                    continue;
                }

                var reached = tier.RequiredCopies <= copies;
                _builder.Append(reached ? "<color=#FFC75A>" : "<color=#AAB5C7>")
                    .Append("×").Append(tier.RequiredCopies).Append("  ").Append(tier.DisplayName).Append("</color>   ")
                    .Append(reached ? "<color=#EFEDE6>" : "<color=#8D96A6>").Append(tier.Description).Append("</color>\n");
                shown++;
            }

            var nextTier = WeaponSetBonusResolver.FindTier(weapon, copies + 1, out _);
            var current = WeaponSetBonusResolver.FindTier(weapon, copies, out _);

            if (nextTier != null && nextTier != current)
            {
                _builder.Append("<color=#FFC75A>").Append(LocalizationService.Resolve("one more ", "eine weitere ")).Append(weapon.DisplayName)
                    .Append(": ").Append(nextTier.DisplayName).Append("</color>");
            }

            if (loadout.IsArsenalActive)
            {
                _builder.Append('\n').Append(LocalizationService.Resolve("<color=#FFC75A>Arsenal</color> - six different weapons: +12% damage", "<color=#FFC75A>Arsenal</color> - sechs verschiedene Waffen: +12 % Schaden"));
            }

            return _builder.ToString();
        }

        private void RenderCompare(WeaponLoadoutRuntime loadout)
        {
            var slot = loadout.GetSlot(_selectedSlot);
            var hasSlot = slot != null && !slot.IsEmpty;
            var pending = loadout.PendingWeapon;
            var slotStats = hasSlot ? _player.DescribeSlot(_selectedSlot, slot.Tier) : default;
            var offered = _player.DescribePendingWeapon(loadout.PendingTier, _selectedSlot);
            var note = hasSlot
                ? LocalizationService.Resolve("Replacing sells the ", "Ersetzen verkauft ") + slot.Weapon.DisplayName
                    + LocalizationService.Resolve(" for ", " für ") + _player.ResolveSellValue(_selectedSlot)
                    + LocalizationService.Resolve(" Scrap.", " Schrott.")
                : LocalizationService.Resolve("This slot is empty - nothing is sold.", "Dieser Platz ist leer - nichts wird verkauft.");

            for (var index = 0; index < WeaponLoadoutRuntime.Capacity; index++)
            {
                var each = loadout.GetSlot(index);
                _equippedBuffer[index] = each != null && !each.IsEmpty ? each.Weapon : null;
            }

            WeaponSetBonusResolver.DiffReplace(_equippedBuffer, _selectedSlot, pending, _setGained, _setLost);
            _view.ShowCompare(slot, slotStats, pending, loadout.PendingTier, offered, note + "\n" + DescribeSetChange(_setGained, _setLost));
        }

        private readonly WeaponData[] _equippedBuffer = new WeaponData[WeaponLoadoutRuntime.Capacity];
        private readonly List<string> _setGained = new List<string>();
        private readonly List<string> _setLost = new List<string>();

        // R2.6: the replace's set change in one line, gains green and losses red.
        public static string DescribeSetChange(List<string> gained, List<string> lost)
        {
            if (gained.Count == 0 && lost.Count == 0)
            {
                return LocalizationService.Resolve("No set bonus changes.", "Kein Set-Bonus ändert sich.");
            }

            var parts = new List<string>(gained.Count + lost.Count);
            gained.ForEach(each => parts.Add("<color=#69DB80>+ " + each + "</color>"));
            lost.ForEach(each => parts.Add("<color=#F05C52>− " + each + "</color>"));
            return LocalizationService.Resolve("Set: ", "Set: ") + string.Join("     ", parts);
        }

        private string BuildFooter(bool pending)
        {
            var confirm = CardScreenGlyphs.ConfirmKey(_inputReader);
            var cancel = CardScreenGlyphs.Key(_inputReader, "Cancel", "B", "Esc");
            return CardScreenGlyphs.Join(
                "<color=#FFC75A>◄ ►</color> " + LocalizationService.Resolve("Slot", "Platz"),
                "<color=#FFC75A>▲ ▼</color> " + LocalizationService.Resolve("Action", "Aktion"),
                "<color=#FFC75A>" + confirm + "</color> " + LocalizationService.Resolve("Confirm", "Bestätigen"),
                "<color=#FFC75A>" + cancel + "</color> " + (pending ? LocalizationService.Resolve("Decline", "Ablehnen") : LocalizationService.Resolve("Close", "Schließen")));
        }

        private void RebuildActions(WeaponLoadoutRuntime loadout)
        {
            _actions.Clear();
            var slot = loadout.GetSlot(_selectedSlot);

            if (loadout.HasPendingWeapon)
            {
                _actions.Add(PanelAction.PlacePending);
                _actions.Add(PanelAction.DeclinePending);
            }
            else
            {
                if (slot != null && !slot.IsEmpty)
                {
                    _actions.Add(PanelAction.Upgrade);
                    _actions.Add(PanelAction.Sell);
                }

                if (_selectedSlot > 0)
                {
                    _actions.Add(PanelAction.MoveLeft);
                }

                if (_selectedSlot < loadout.UnlockedSlotCount - 1)
                {
                    _actions.Add(PanelAction.MoveRight);
                }

                _actions.Add(PanelAction.Close);
            }

            _selectedAction = Mathf.Clamp(_selectedAction, 0, _actions.Count - 1);
            _actionRows.Clear();

            foreach (var action in _actions)
            {
                _actionRows.Add(DescribeAction(action, slot, loadout));
            }
        }

        private WeaponMenuView.ActionRow DescribeAction(PanelAction action, WeaponSlotRuntime slot, WeaponLoadoutRuntime loadout)
        {
            var pendingX = loadout.HasPendingWeapon ? 40f : -1f;
            var pendingWidth = loadout.HasPendingWeapon ? 1240f : 0f;

            switch (action)
            {
                case PanelAction.Upgrade:
                {
                    if (slot.Tier >= WeaponTierRules.MaxTier)
                    {
                        var top = WeaponMenuView.ActionRow.Plain(WeaponMenuView.TierName(slot.Tier) + LocalizationService.Resolve(" - the top tier", " - die höchste Stufe"));
                        top.Disabled = true;
                        return top;
                    }

                    var cost = _player.ResolveTierUpgradeCost(_selectedSlot);
                    var affordable = _player.CurrentScrap >= cost;
                    var now = _player.DescribeSlot(_selectedSlot, slot.Tier);
                    var next = _player.DescribeSlot(_selectedSlot, slot.Tier + 1);
                    var damageGain = now.DamagePerHit > 0f ? next.DamagePerHit / now.DamagePerHit - 1f : 0f;
                    var rateGain = now.ShotsPerSecond > 0f ? next.ShotsPerSecond / now.ShotsPerSecond - 1f : 0f;
                    var row = WeaponMenuView.ActionRow.Plain(LocalizationService.Resolve("Upgrade to ", "Verbessern zu ") + WeaponMenuView.TierName(slot.Tier + 1));
                    row.Chip = cost.ToString();
                    row.ChipTone = affordable ? WeaponMenuView.BetterColor : WeaponMenuView.WorseColor;
                    row.Sub = "+" + Mathf.RoundToInt(damageGain * 100f) + LocalizationService.Resolve(" % damage", " % Schaden")
                        + (rateGain > 0.004f ? "  ·  " + Mathf.RoundToInt(rateGain * 100f) + LocalizationService.Resolve(" % faster", " % schneller") : string.Empty);
                    row.SubTone = WeaponMenuView.BetterColor;
                    row.Sub2 = affordable
                        ? LocalizationService.Resolve("DPS ", "SPS ") + now.DamagePerSecond.ToString("0.0") + "  →  " + next.DamagePerSecond.ToString("0.0")
                        : LocalizationService.Resolve("need " + (cost - _player.CurrentScrap) + " more Scrap", "es fehlen " + (cost - _player.CurrentScrap) + " Schrott");
                    return row;
                }
                case PanelAction.Sell:
                {
                    var last = loadout.FilledSlotCount <= 1;
                    var armed = _sellArmed && !last;
                    var row = WeaponMenuView.ActionRow.Plain(last
                        ? LocalizationService.Resolve("Sell - your last weapon", "Verkaufen - deine letzte Waffe")
                        : armed ? LocalizationService.Resolve("Sell it? Confirm again", "Verkaufen? Nochmal bestätigen")
                        : LocalizationService.Resolve("Sell", "Verkaufen"));
                    row.Disabled = last;

                    if (!last)
                    {
                        row.Chip = "+" + _player.ResolveSellValue(_selectedSlot);
                        row.ChipTone = armed ? WeaponMenuView.WorseColor : WeaponMenuView.AccentColor;
                    }

                    return row;
                }
                case PanelAction.MoveLeft:
                {
                    var row = WeaponMenuView.ActionRow.Plain("◄  " + LocalizationService.Resolve("Move left", "Nach links"));
                    row.Half = true;
                    return row;
                }
                case PanelAction.MoveRight:
                {
                    var row = WeaponMenuView.ActionRow.Plain(LocalizationService.Resolve("Move right", "Nach rechts") + "  ►");
                    row.Half = true;
                    return row;
                }
                case PanelAction.PlacePending:
                {
                    var replaces = slot != null && !slot.IsEmpty;
                    var row = WeaponMenuView.ActionRow.Plain(replaces
                        ? LocalizationService.Resolve("Replace ", "Ersetze ") + slot.Weapon.DisplayName
                        : LocalizationService.Resolve("Place here", "Hier einsetzen"));
                    row.Half = true;
                    row.X = pendingX;
                    row.Width = pendingWidth;
                    return row;
                }
                case PanelAction.DeclinePending:
                {
                    var row = WeaponMenuView.ActionRow.Plain(loadout.PendingRefund > 0
                        ? LocalizationService.Resolve("Decline  ·  refund ", "Ablehnen  ·  Erstattung ") + loadout.PendingRefund
                        : LocalizationService.Resolve("Decline", "Ablehnen"));
                    row.Half = true;
                    row.X = pendingX;
                    row.Width = pendingWidth;
                    return row;
                }
                default:
                    return WeaponMenuView.ActionRow.Plain(LocalizationService.Resolve("Close", "Schließen"));
            }
        }

        private void RefreshActionHighlight()
        {
            if (_view != null)
            {
                _view.SetActions(_actionRows, _selectedAction, _player.Loadout.HasPendingWeapon ? PendingActionTop : ActionTop);
            }
        }

        private void EnsureBuilt()
        {
            if (_canvasObject != null)
            {
                return;
            }

            // A scene-root object, not a child of the player: the player rotates to aim, and the
            // shared-GameObject Canvas gotcha rules out a Canvas on a gameplay object itself.
            _canvasObject = new GameObject("WeaponLoadoutPanelCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var canvas = _canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 420;
            var scaler = _canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _view = new WeaponMenuView(_canvasObject.GetComponent<RectTransform>(), UIFontResolver.Resolve(), DebugSpriteFactory.CreateSquare(100f));

            if (Heartforge.Gameplay.Coop.CoopSession.IsActive)
            {
                _canvasObject.name += "_P" + (SeatIndex + 1);
                _view.UseSeat(Heartforge.Gameplay.Coop.CoopSession.Colours[Mathf.Clamp(SeatIndex, 0, Heartforge.Gameplay.Coop.CoopSession.Colours.Length - 1)], "P" + (SeatIndex + 1));
            }
        }

    }
}
