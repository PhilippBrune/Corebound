using System;
using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Combat;
using Heartforge.Input;
using UnityEngine;

namespace Heartforge.Gameplay.Shop
{
    // The co-op seats of the shop (0.4.1 C4); ShopService.cs is the shop itself.
    public sealed partial class ShopService
    {
        // 0.4.1 C4 (T1, D5): in local co-op every guest shops on this same screen with its own pad - its own
        // cursor over the one shared set of offers, paid from the shared wallet, into its own hand and loadout.
        // P1's cursor stays _selectedIndex, so solo is untouched. A guest's Cancel leaves the shop for that
        // seat only (its loadout panel may open then); P1 leaving closes it for everyone, as before.
        private sealed class SeatCursor
        {
            public PlayerCombatController Player;
            public CardService Hand;
            public HeartforgeInputReader Reader;
            public int Selected;
            public bool Left;
            public int LeftFrame = -1;
            // The frame another seat bought the offer under this cursor: a press in that frame is not a buy of
            // whatever slid into its place.
            public int BlockedFrame = -1;
            public Action<Vector2> OnNavigate;
            public Action OnConfirm;
            public Action OnCancel;
            public Action OnReroll;
        }

        private readonly List<SeatCursor> _seats = new List<SeatCursor>();
        private int _shownWallet = -1;

        // P1 (or no player): the shop itself. A guest: until it left (and through the frame it left, so the press
        // that left cannot also open its loadout panel - the single-frame rule in CLAUDE.md).
        public bool IsOpenFor(PlayerCombatController player)
        {
            if (player == null || !player.IsGuest)
            {
                return IsOpen;
            }

            var seat = _seats.Find(cursor => cursor.Player == player);
            return IsOpen && seat != null && (!seat.Left || seat.LeftFrame == Time.frameCount);
        }

        // The offer a guest seat's cursor is on, or -1 when that seat is not shopping (the presenter's seat tags).
        public int GuestSelection(int seatIndex)
        {
            var seat = _seats.Find(cursor => cursor.Player != null && cursor.Player.Seat != null && cursor.Player.Seat.Index == seatIndex);
            return IsOpen && seat != null && !seat.Left ? seat.Selected : -1;
        }

        private void BeginSeats()
        {
            EndSeats();
            var director = Heartforge.Gameplay.Coop.CoopDirector.Instance;

            if (!Heartforge.Gameplay.Coop.CoopSession.IsActive || director == null)
            {
                return;
            }

            foreach (var guest in director.Guests)
            {
                if (guest == null || guest.Seat == null)
                {
                    continue;
                }

                var seat = new SeatCursor
                {
                    Player = guest,
                    Hand = guest.Cards,
                    Reader = Heartforge.UI.Gameplay.WeaponLoadoutPanelPresenter.ResolveReader(guest.Seat, gameObject.scene),
                    Left = !guest.IsAlive
                };
                _seats.Add(seat);

                if (seat.Reader == null || seat.Left)
                {
                    seat.Left = true;
                    continue;
                }

                // Subscribed inside the press that opened the shop: C# runs the snapshot taken before, and
                // _openedFrame guards the rest.
                seat.OnNavigate = direction => SeatNavigate(seat, direction);
                seat.OnConfirm = () => SeatConfirm(seat);
                seat.OnCancel = () => SeatLeave(seat);
                seat.OnReroll = () => SeatReroll(seat);
                seat.Reader.NavigatePerformed += seat.OnNavigate;
                seat.Reader.ConfirmPressed += seat.OnConfirm;
                seat.Reader.CancelPressed += seat.OnCancel;
                seat.Reader.PreviousPressed += seat.OnReroll;
                ApplySeatContext(seat, true);
            }

            _shownWallet = WalletAmount;
        }

        private void EndSeats()
        {
            foreach (var seat in _seats)
            {
                Unsubscribe(seat);

                if (!seat.Left)
                {
                    ApplySeatContext(seat, false);
                }
            }

            _seats.Clear();
        }

        private static void Unsubscribe(SeatCursor seat)
        {
            if (seat.Reader != null && seat.OnNavigate != null)
            {
                seat.Reader.NavigatePerformed -= seat.OnNavigate;
                seat.Reader.ConfirmPressed -= seat.OnConfirm;
                seat.Reader.CancelPressed -= seat.OnCancel;
                seat.Reader.PreviousPressed -= seat.OnReroll;
            }

            seat.OnNavigate = null;
            seat.OnConfirm = null;
            seat.OnCancel = null;
            seat.OnReroll = null;
        }

        private void ApplySeatContext(SeatCursor seat, bool shopping)
        {
            var context = _cardRewardController == null ? null : shopping ? _cardRewardController.RewardInputContext : _cardRewardController.GameplayInputContext;

            if (seat.Reader != null && context != null)
            {
                seat.Reader.ApplyContext(context);
                seat.Reader.ResetInputState();
            }
        }

        private void Update()
        {
            if (!IsOpen)
            {
                return;
            }

            if (_refusalUntil > 0f && Time.unscaledTime >= _refusalUntil)
            {
                _refusalUntil = 0f;
                StateChanged?.Invoke();
            }

            if (_seats.Count == 0)
            {
                return;
            }

            foreach (var seat in _seats)
            {
                if (seat.Left)
                {
                    continue;
                }

                if (!seat.Player.IsAlive)
                {
                    SeatLeave(seat, true);
                    continue;
                }

                // The co-op reward bands hand the guests the gameplay context a frame after the shop opened.
                if (_cardRewardController != null && seat.Reader.Context != _cardRewardController.RewardInputContext)
                {
                    ApplySeatContext(seat, true);
                }
            }

            // A seat that left may spend on its loadout panel; every price chip follows the shared wallet.
            if (WalletAmount != _shownWallet)
            {
                _shownWallet = WalletAmount;
                StateChanged?.Invoke();
            }
        }

        private void SeatNavigate(SeatCursor seat, Vector2 input)
        {
            if (!IsOpen || seat.Left || Heartforge.Gameplay.Waves.WaveStatePresenter.BlocksChoiceInput || _currentOffers.Count == 0
                || IsBelowThreshold(input))
            {
                return;
            }

            seat.Selected = Step(OfferSlots(), seat.Selected, input);
            StateChanged?.Invoke();
        }

        // A downed seat cannot buy.
        private void SeatConfirm(SeatCursor seat)
        {
            if (!IsOpen || seat.Left || Time.frameCount == _openedFrame || Heartforge.Gameplay.Waves.WaveStatePresenter.BlocksChoiceInput || !seat.Player.IsAlive)
            {
                return;
            }

            SeatBuy(seat);
        }

        private bool SeatBuy(SeatCursor seat)
        {
            if (seat.BlockedFrame == Time.frameCount || !TryBuy(seat.Selected, seat.Hand))
            {
                return false;
            }

            // Like a relic pick: the guest's new card or weapon goes into the run save now, not at the wave's end.
            Heartforge.Gameplay.Coop.CoopDirector.Instance?.SaveGuests();
            return true;
        }

        private void SeatReroll(SeatCursor seat)
        {
            if (!seat.Left && seat.Player.IsAlive)
            {
                TryReroll();
            }
        }

        private void SeatLeave(SeatCursor seat)
        {
            SeatLeave(seat, false);
        }

        private void SeatLeave(SeatCursor seat, bool downed)
        {
            if (!IsOpen || seat.Left || (!downed && (Time.frameCount == _openedFrame || Heartforge.Gameplay.Waves.WaveStatePresenter.BlocksChoiceInput)))
            {
                return;
            }

            seat.Left = true;
            seat.LeftFrame = Time.frameCount;
            Unsubscribe(seat);
            ApplySeatContext(seat, false);
            StateChanged?.Invoke();
        }

#if UNITY_EDITOR
        // Edit Mode tests: an open shop with these offers, and a seat buying with a hand of its own.
        public void DebugOpen(params ShopOfferData[] offers)
        {
            _currentOffers.Clear();
            _currentOffers.AddRange(offers);
            _seats.Clear();
            _bought.Clear();
            _refusalUntil = 0f;
            _rerolls = 0;
            _rerolledFrame = -1;
            CapturePriceBasis();
            _activeStageIndex = 1;
            _activeWave = 1;
            _selectedIndex = 0;
            IsOpen = true;
        }

        // The refused buy's reason, or null when none is showing.
        public string DebugRefusal => _refusalUntil > 0f ? _refusal : null;

        public int DebugAddSeat(CardService hand, int selected)
        {
            _seats.Add(new SeatCursor { Hand = hand, Selected = selected });
            return _seats.Count - 1;
        }

        public bool DebugSeatBuy(int seat) => SeatBuy(_seats[seat]);

        public int DebugSeatSelected(int seat) => _seats[seat].Selected;
#endif
    }
}
