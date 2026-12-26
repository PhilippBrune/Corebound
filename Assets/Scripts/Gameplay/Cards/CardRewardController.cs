using System;
using System.Collections.Generic;
using Heartforge.Gameplay.Resources;
using Heartforge.Gameplay.Towers;
using Heartforge.Gameplay.Waves;
using Heartforge.Input;
using Heartforge.SaveSystem;
using Heartforge.UI;
using Heartforge.UI.MainMenu;
using UnityEngine;

namespace Heartforge.Gameplay.Cards
{
    public sealed class CardRewardController : MonoBehaviour
    {

        [SerializeField] private CardService _cardService;
        [SerializeField] private ResourceWalletService _resourceWalletService;
        [SerializeField] private TowerService _towerService;
        [SerializeField] private UnityEngine.Object _inputReaderSource;
        [SerializeField] private UnityEngine.Object _saveManagerSource;
        [SerializeField] private InputContextData _rewardInputContext;
        [SerializeField] private InputContextData _gameplayInputContext;
        [SerializeField] private InputAssistData _inputAssistData;

        // Public for the co-op guests' bands (CoopRewardRows), which read their own readers.
        public float NavigateThreshold => _inputAssistData != null ? _inputAssistData.MenuNavigateThreshold : InputAssistData.DefaultMenuNavigateThreshold;

        private bool _isOpen;
        private int _selectedIndex;

        // PLAYTEST_2026-12-17 T7: in local co-op P1's card waits here until everyone has picked, so B can take it back.
        private CardData _pendingCard;
        private int _pickChangedFrame = -1;
        private string _pendingRewardLabel = string.Empty;

        public event Action StateChanged;

        public bool IsOpen => _isOpen;

        // Co-op (COOP_CARDS C1): P1 has picked and waits for the guests' picks.
        public bool PrimaryPicked { get; private set; }

        // The last guest picked (or the time ran out): close once P1 has picked too.
        public void CoopPicksDone()
        {
            if (_isOpen && PrimaryPicked)
            {
                FinishReward();
            }
        }

        // For presenters outside the card flow (the relic reveal waits for the choice).
        public static bool AnyOpen { get; private set; }

        public int SelectedIndex => _selectedIndex;

        public string PendingRewardLabel => _pendingRewardLabel;

        public InputContextData RewardInputContext => _rewardInputContext;

        public InputContextData GameplayInputContext => _gameplayInputContext;

        // Reward_Screen.md: "Live run currency display (Scrap / Alloy counter)". Alloy is permanent,
        // so what matters on this screen is what the current run has earned of it so far.
        public string ResourceSummary => _resourceWalletService != null
            ? _resourceWalletService.DisplayLabel + ": " + _resourceWalletService.CurrentAmount
                + LocalizationService.Resolve("  ·  Alloy +", "  ·  Legierung +") + Heartforge.MetaProgression.MetaRewardLedger.RunAlloy
            : string.Empty;

        public string TowerSummary => _towerService != null ? LocalizationService.Resolve("Active Towers: ", "Aktive Türme: ") + _towerService.BuiltTowerCount : string.Empty;

        public string SelectedDescription => _cardService != null && _cardService.CurrentOffer.Count > 0 && _selectedIndex >= 0 && _selectedIndex < _cardService.CurrentOffer.Count
            ? CardEffectDescriber.Describe(_cardService.CurrentOffer[_selectedIndex])
            : string.Empty;

        public float OpenedAtUnscaledTime { get; private set; }

        // For the card faces (owned stacks, the build preview) and the glyph bar's active device.
        public CardService Cards => _cardService;

        public IInputReader InputSource => InputReader;

        // Mouse support for the reward screen (the gameplay scene has no EventSystem, so the
        // presenter hit-tests the slots itself and drives selection through these).
        public void SelectIndex(int index)
        {
            if (!_isOpen || PrimaryPicked || index == _selectedIndex || index < 0 || index >= GetCurrentOffer().Count)
            {
                return;
            }

            _selectedIndex = index;
            StateChanged?.Invoke();
        }

        public void ConfirmSelection()
        {
            OnConfirmPressed();
        }

        private IInputReader InputReader => _inputReaderSource as IInputReader;

        private ISaveManager SaveManager => SaveManagerResolver.Resolve(_saveManagerSource);

        private void OnEnable()
        {
            if (InputReader != null)
            {
                InputReader.NavigatePerformed += OnNavigatePerformed;
                InputReader.ConfirmPressed += OnConfirmPressed;
                InputReader.CancelPressed += OnCancelPressed;
                InputReader.PreviousPressed += OnRerollPressed;
            }

            WaveEvents.RewardPending += OnRewardPending;
            TryOpenFromRunSave();
        }

        private void OnDisable()
        {
            AnyOpen = false;

            if (InputReader != null)
            {
                InputReader.NavigatePerformed -= OnNavigatePerformed;
                InputReader.ConfirmPressed -= OnConfirmPressed;
                InputReader.CancelPressed -= OnCancelPressed;
                InputReader.PreviousPressed -= OnRerollPressed;
            }

            WaveEvents.RewardPending -= OnRewardPending;
        }

        public IReadOnlyList<CardData> GetCurrentOffer()
        {
            return _cardService != null ? _cardService.CurrentOffer : Array.Empty<CardData>();
        }

        private void TryOpenFromRunSave()
        {
            if (SaveManager == null || _cardService == null)
            {
                return;
            }

            var runSaveData = SaveManager.LoadRunSaveData();

            if (runSaveData == null || !runSaveData.HasPendingReward)
            {
                return;
            }

            _pendingRewardLabel = string.IsNullOrWhiteSpace(runSaveData.PendingRewardLabel) ? LocalizationService.Resolve("Card Reward", "Kartenbelohnung") : runSaveData.PendingRewardLabel;
            _isOpen = true;
            AnyOpen = true;
            PrimaryPicked = false;
            _pendingCard = null;
            _pickChangedFrame = -1;
            OpenedAtUnscaledTime = Time.unscaledTime;
            _selectedIndex = 0;
            OpenOffer(0, _cardService);

            if (InputReader != null && _rewardInputContext != null)
            {
                InputReader.ApplyContext(_rewardInputContext);
                InputReader.ResetInputState();
            }

            StateChanged?.Invoke();
        }

        // G21 (0.4.4): hand 0 is P1's, 1 and 2 the local guests'. A choice left open by a quit comes back as it was.
        public void OpenOffer(int hand, CardService cards)
        {
            var runSaveData = SaveManager != null ? SaveManager.LoadRunSaveData() : null;

            if (runSaveData != null && cards.RestoreOffer(runSaveData.RewardOffer(hand)))
            {
                return;
            }

            cards.BuildRewardOffer();
            SaveOffer(hand, cards);
        }

        private void SaveOffer(int hand, CardService cards)
        {
            var runSaveData = SaveManager != null ? SaveManager.LoadRunSaveData() : null;

            if (runSaveData != null && runSaveData.HasPendingReward)
            {
                runSaveData.SetRewardOffer(hand, cards.DescribeOffer());
                SaveManager.SaveRunSaveData(runSaveData);
            }
        }

        private void CloseReward()
        {
            _isOpen = false;
            AnyOpen = false;
            _pendingRewardLabel = string.Empty;

            if (InputReader != null && _gameplayInputContext != null)
            {
                InputReader.ApplyContext(_gameplayInputContext);
                InputReader.ResetInputState();
            }

            StateChanged?.Invoke();
        }

        private void OnNavigatePerformed(Vector2 navigationInput)
        {
            if (!_isOpen || PrimaryPicked || Heartforge.Gameplay.Waves.WaveStatePresenter.BlocksChoiceInput || Mathf.Abs(navigationInput.x) < NavigateThreshold || Mathf.Abs(navigationInput.x) < Mathf.Abs(navigationInput.y))
            {
                return;
            }

            var offer = GetCurrentOffer();

            if (offer.Count == 0)
            {
                return;
            }

            _selectedIndex += navigationInput.x > 0f ? 1 : -1;

            if (_selectedIndex < 0)
            {
                _selectedIndex = offer.Count - 1;
            }
            else if (_selectedIndex >= offer.Count)
            {
                _selectedIndex = 0;
            }

            StateChanged?.Invoke();
        }

        // Skill Tree "Wider Draft": redraw the three cards, as often as the tree grants.
        private void OnRerollPressed()
        {
            if (!_isOpen || PrimaryPicked || Heartforge.Gameplay.Waves.WaveStatePresenter.BlocksChoiceInput || _cardService == null || !_cardService.TryRerollOffer())
            {
                return;
            }

            _selectedIndex = 0;
            SaveOffer(0, _cardService);
            StateChanged?.Invoke();
        }

        public CardRarity ResolveOfferedRarity(CardData card)
        {
            return _cardService != null ? _cardService.ResolveOfferedRarity(card) : (card != null ? card.Rarity : CardRarity.Common);
        }

        public int RemainingRerolls => _cardService != null ? _cardService.RemainingRerolls : 0;

        public int PaidRerollPrice => _cardService != null ? _cardService.PaidRerollPrice : 0;

        private void OnConfirmPressed()
        {
            if (!_isOpen || PrimaryPicked || Heartforge.Gameplay.Waves.WaveStatePresenter.BlocksChoiceInput || _cardService == null || SaveManager == null)
            {
                return;
            }

            var offer = GetCurrentOffer();

            if (_selectedIndex < 0 || _selectedIndex >= offer.Count)
            {
                return;
            }

            // T7: with the co-op bands up the card is held, not applied, until everyone has picked.
            if (Heartforge.Gameplay.Coop.CoopRewardRows.Active)
            {
                if (!Heartforge.Gameplay.Coop.CoopRewardRows.CanPick(PrimaryPicked, _pickChangedFrame, Time.frameCount))
                {
                    return;
                }

                _pendingCard = offer[_selectedIndex];
                _pickChangedFrame = Time.frameCount;
                PrimaryPicked = true;

                // The wave goes on when the last player has picked.
                if (Heartforge.Gameplay.Coop.CoopRewardRows.WaitingForGuests)
                {
                    NotificationPresenter.Show(LocalizationService.Resolve("Waiting for your teammates' picks", "Warte auf die Wahl deiner Mitspieler"));
                    StateChanged?.Invoke();
                    return;
                }

                FinishReward();
                return;
            }

            if (!_cardService.TryApplyCard(offer[_selectedIndex]))
            {
                return;
            }

            PrimaryPicked = true;
            FinishReward();
        }

        private void FinishReward()
        {
            // T7: everyone has picked - the held co-op cards land now, P1's first.
            if (_pendingCard != null && !_cardService.TryApplyCard(_pendingCard))
            {
                Debug.LogWarning("[Cards] P1's card " + _pendingCard.CardId + " could not be applied");
            }

            _pendingCard = null;
            Heartforge.Gameplay.Coop.CoopRewardRows.ApplyPendingPicks();

            var runSaveData = SaveManager.LoadRunSaveData() ?? new RunSaveData();
            runSaveData.ClearPendingReward();
            runSaveData.SetIntermissionOpen(false, runSaveData.StageIndex, runSaveData.WaveIndex);
            SaveManager.SaveRunSaveData(runSaveData);

            // The reward is no longer pending, so Continue would not offer the guests' cards again.
            if (Heartforge.Gameplay.Coop.CoopDirector.Instance != null)
            {
                Heartforge.Gameplay.Coop.CoopDirector.Instance.SaveGuests();
            }

            CloseReward();
        }

        private void OnCancelPressed()
        {
            if (!_isOpen || Heartforge.Gameplay.Waves.WaveStatePresenter.BlocksChoiceInput)
            {
                return;
            }

            // T7: B takes P1's held co-op pick back while a teammate is still choosing.
            if (_pendingCard != null && Heartforge.Gameplay.Coop.CoopRewardRows.CanUndo(PrimaryPicked, !Heartforge.Gameplay.Coop.CoopRewardRows.WaitingForGuests, _pickChangedFrame, Time.frameCount))
            {
                _pendingCard = null;
                PrimaryPicked = false;
                _pickChangedFrame = Time.frameCount;
            }

            StateChanged?.Invoke();
        }

        private void OnRewardPending(WaveProgressEventArgs eventArgs)
        {
            if (_isOpen)
            {
                return;
            }

            TryOpenFromRunSave();
        }
    }
}