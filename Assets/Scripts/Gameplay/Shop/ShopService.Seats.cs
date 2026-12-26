using System;
using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Coop;
using Heartforge.Input;
using UnityEngine;

namespace Heartforge.Gameplay.Shop
{
    // One buyer's shop (0.4.4 G8): its own offers, cursor, purchases and rerolls. Solo and online there is only P1's.
    public sealed class ShopSeat
    {
        internal readonly List<ShopOfferData> OfferList = new List<ShopOfferData>();
        internal PlayerCombatController Guest;
        internal int LeftFrame = -1;
        // The frame the offer under the cursor changed (a buy, a reroll): a press in it was meant for the old one.
        internal int BlockedFrame = -1;
        internal int RerolledFrame = -1;
        internal float RefusalUntil;
        internal Action<Vector2> OnNavigate;
        internal Action OnConfirm;
        internal Action OnCancel;
        internal Action OnReroll;

        // Null outside local co-op.
        public CoopSession.Seat Seat { get; internal set; }

        public CardService Hand { get; internal set; }

        public HeartforgeInputReader Reader { get; internal set; }

        public IReadOnlyList<ShopOfferData> Offers => OfferList;

        public int Selected { get; internal set; }

        public int WeaponsBought { get; internal set; }

        public int OthersBought { get; internal set; }

        public int Rerolls { get; internal set; }

        // Done with this shop; it closes when every seat is.
        public bool Left { get; internal set; }

        // Why the last press was refused, for a moment; else null.
        public string Refusal { get; internal set; }
    }

    // The seats of the shop; ShopService.cs is the shop itself.
    public sealed partial class ShopService
    {
        // G8 (owner 2026-12-26): in local co-op every seat has its own column with its own four offers, drawn for its own
        // hand, two weapons over two others. The wallet is shared.
        public const int CoopRowLength = 2;

        private ShopSeat _primary = new ShopSeat();
        private readonly List<ShopSeat> _seats = new List<ShopSeat>();
        private int _shownWallet = -1;

        // P1 first, then the guests. Kept after the shop closed, until the next one opens.
        public IReadOnlyList<ShopSeat> Seats => _seats;

        public int RowLength => _seats.Count > 1 ? CoopRowLength : ShopRowLength;

        // A press that was declined, with the offer's index (the co-op columns shake its price).
        public event Action<ShopSeat, int> Declined;

        // P1 (or no player) or a guest: until that seat left, and through the frame it left, so the press that left
        // cannot also open its loadout panel (the single-frame rule in CLAUDE.md).
        public bool IsOpenFor(PlayerCombatController player)
        {
            var seat = player == null || !player.IsGuest ? _primary : _seats.Find(candidate => candidate.Guest == player);
            return IsOpen && seat != null && (!seat.Left || seat.LeftFrame == Time.frameCount);
        }

        private static bool IsDown(ShopSeat seat) => seat.Guest != null && !seat.Guest.IsAlive;

        private void CreateSeats()
        {
            _seats.ForEach(Unsubscribe);
            _seats.Clear();
            var director = CoopSession.IsActive ? CoopDirector.Instance : null;
            _primary = new ShopSeat { Hand = _cardService, Seat = director != null ? CoopSession.Seats[0] : null, Reader = InputReader as HeartforgeInputReader };
            _seats.Add(_primary);

            for (var index = 0; director != null && index < director.Guests.Count; index++)
            {
                var guest = director.Guests[index];

                if (guest == null || guest.Seat == null)
                {
                    continue;
                }

                var reader = Heartforge.UI.Gameplay.WeaponLoadoutPanelPresenter.ResolveReader(guest.Seat, gameObject.scene);
                _seats.Add(new ShopSeat { Guest = guest, Seat = guest.Seat, Hand = guest.Cards, Reader = reader, Left = !guest.IsAlive || reader == null });
            }
        }

        private void BeginSeats()
        {
            foreach (var seat in _seats)
            {
                if (seat == _primary || seat.Left)
                {
                    continue;
                }

                // Subscribed inside the press that opened the shop: C# runs the snapshot taken before, and
                // _openedFrame guards the rest.
                seat.OnNavigate = direction => Navigate(seat, direction);
                seat.OnConfirm = () => Confirm(seat);
                seat.OnCancel = () => RequestLeave(seat);
                seat.OnReroll = () => TryReroll(seat);
                seat.Reader.NavigatePerformed += seat.OnNavigate;
                seat.Reader.ConfirmPressed += seat.OnConfirm;
                seat.Reader.CancelPressed += seat.OnCancel;
                seat.Reader.PreviousPressed += seat.OnReroll;
                ApplySeatContext(seat, true);
            }

            _shownWallet = WalletAmount;
        }

        private static void Unsubscribe(ShopSeat seat)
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

        private void ApplySeatContext(ShopSeat seat, bool shopping)
        {
            var context = _cardRewardController == null ? null : shopping ? _cardRewardController.RewardInputContext : _cardRewardController.GameplayInputContext;
            var reader = seat == _primary ? InputReader : seat.Reader;

            if (reader != null && context != null)
            {
                reader.ApplyContext(context);
                reader.ResetInputState();
            }
        }

        private void Update()
        {
            if (!IsOpen)
            {
                return;
            }

            var changed = false;

            for (var index = 0; index < _seats.Count && IsOpen; index++)
            {
                var seat = _seats[index];

                if (seat.Refusal != null && Time.unscaledTime >= seat.RefusalUntil)
                {
                    seat.Refusal = null;
                    changed = true;
                }

                if (seat == _primary || seat.Left)
                {
                    continue;
                }

                // A guest whose pad is gone cannot press Done, and the shop waits for every seat.
                if (IsDown(seat) || !CoopSession.HasLiveDevice(seat.Seat))
                {
                    Leave(seat, false);
                }
                // The co-op reward bands hand the guests the gameplay context a frame after the shop opened.
                else if (_cardRewardController != null && seat.Reader.Context != _cardRewardController.RewardInputContext)
                {
                    ApplySeatContext(seat, true);
                }
            }

            // Another seat's buy, or a seat that left spending on its loadout panel: every price chip follows the wallet.
            if (IsOpen && _seats.Count > 1 && WalletAmount != _shownWallet)
            {
                _shownWallet = WalletAmount;
                changed = true;
            }

            if (IsOpen && changed)
            {
                StateChanged?.Invoke();
            }
        }

        private bool SeatBuy(ShopSeat seat)
        {
            if (seat.BlockedFrame == Time.frameCount || !TryBuy(seat))
            {
                return false;
            }

            // Like a relic pick: the guest's new card or weapon goes into the run save now, not at the wave's end.
            if (seat != _primary && CoopDirector.Instance != null)
            {
                CoopDirector.Instance.SaveGuests();
            }

            return true;
        }

        // Cancel or right click: this seat is done. The press that opened the shop must not also leave it.
        public void RequestLeave(ShopSeat seat)
        {
            if (IsOpen && !seat.Left && Time.frameCount != _openedFrame && !Heartforge.Gameplay.Waves.WaveStatePresenter.BlocksChoiceInput)
            {
                Leave(seat, false);
            }
        }

        private void Leave(ShopSeat seat, bool purchased)
        {
            seat.Left = true;
            seat.LeftFrame = Time.frameCount;
            Unsubscribe(seat);
            ApplySeatContext(seat, false);

            if (_seats.TrueForAll(candidate => candidate.Left))
            {
                CloseShop(purchased);
                return;
            }

            SaveShop();
            StateChanged?.Invoke();
        }

#if UNITY_EDITOR
        // Edit Mode tests: an open shop with these offers for P1, and a guest seat with a hand and offers of its own.
        public void DebugOpen(params ShopOfferData[] offers)
        {
            _seats.Clear();
            _primary = new ShopSeat { Hand = _cardService };
            _primary.OfferList.AddRange(offers);
            _seats.Add(_primary);
            CapturePriceBasis();
            _activeStageIndex = 1;
            _activeWave = 1;
            IsOpen = true;
        }

        public ShopSeat DebugAddSeat(CardService hand, params ShopOfferData[] offers)
        {
            var seat = new ShopSeat { Hand = hand };
            seat.OfferList.AddRange(offers);
            _seats.Add(seat);
            return seat;
        }

        // Edit Mode never advances the frame, so the press starts in a frame of its own.
        public bool DebugBuy(ShopSeat seat, ShopOfferData offer)
        {
            seat.BlockedFrame = -1;
            seat.Selected = seat.OfferList.IndexOf(offer);
            return SeatBuy(seat);
        }

        public void DebugLeave(ShopSeat seat) => Leave(seat, false);

        public void DebugDraw(ShopSeat seat, int weapons, int others) => DrawOffers(seat, weapons, others);
#endif
    }
}
