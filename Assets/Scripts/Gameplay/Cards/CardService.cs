using System;
using System.Collections.Generic;
using Heartforge.Gameplay.Relics;
using Heartforge.Gameplay.Weapons;
using Heartforge.MetaProgression;
using Heartforge.SaveSystem;
using Heartforge.UI;
using UnityEngine;

namespace Heartforge.Gameplay.Cards
{
    public sealed class CardService : MonoBehaviour
    {
        [SerializeField] private CardPoolData _cardPoolData;
        [SerializeField] private CardOfferData _cardOfferData;
        [SerializeField] private RelicPoolData _relicPoolData;
        [SerializeField] private UnityEngine.Object _saveManagerSource;
        [SerializeField] private MetaProgressionService _metaProgressionService;

        private readonly List<CardData> _selectedCards = new List<CardData>();
        private readonly List<CardData> _currentOffer = new List<CardData>();
        private readonly List<RelicData> _selectedRelics = new List<RelicData>();
        private readonly List<string> _evolvedRelicIds = new List<string>();
        private readonly List<RelicData> _pendingRelicOffer = new List<RelicData>();
        private readonly CardModifierSnapshot _modifierSnapshot = new CardModifierSnapshot();
        private readonly List<WeaponModifierData> _weaponModifiers = new List<WeaponModifierData>();
        private int _rangedEnemiesKilledCount;
        private int _wavesClearedCount;

        public event Action StateChanged;

        public IReadOnlyList<CardData> SelectedCards => _selectedCards;

        public IReadOnlyList<RelicData> SelectedRelics => _selectedRelics;

        // RELIC_CHOICE: the boss's relics waiting for a pick (RelicChoicePresenter shows them).
        public IReadOnlyList<RelicData> PendingRelicOffer => _pendingRelicOffer;

        // Online a client's offer comes from the host (S3, NetRelics); until it arrives the relic is pending
        // all the same, so the stage waits for it.
        public bool HasPendingRelicOffer => _pendingRelicOffer.Count > 0 || _awaitingHostRelicOffer;

        private bool _awaitingHostRelicOffer;

        public IReadOnlyList<CardData> CurrentOffer => _currentOffer;

        // Owner 2026-09-25: "weapon cards should have different rarity too, which would result in
        // an upgraded version of this weapon". A weapon card's rarity is rolled per offer rather
        // than authored, and WeaponTierRules reads the same enum, so a Rare card hands over a Rare
        // copy. Non-weapon cards keep their authored rarity.
        private readonly Dictionary<string, CardRarity> _rolledWeaponRarities = new Dictionary<string, CardRarity>();

        public CardRarity ResolveOfferedRarity(CardData card)
        {
            if (card == null)
            {
                return CardRarity.Common;
            }

            // A roll belongs to the reward offer it was made for. Review 2026-10-20: the rolls
            // outlived the offer, so a shop selling the same weapon later granted the old roll's
            // tier behind a face that showed the authored one.
            return card.IsWeaponCard && _currentOffer.Contains(card) && _rolledWeaponRarities.TryGetValue(card.CardId, out var rolled)
                ? rolled
                : card.Rarity;
        }

        // 62 / 26 / 10 / 2 - a Legendary copy (x1.75 damage before anything else) stays a story.
        public const float LegendaryWeaponShare = 0.02f;

        // R1.2 / E5 (PLAYTEST_2026-12-22): a Legendary came up after the first wave. None after Stage 1's first wave,
        // then a linear rise over its later waves to the full share from Stage 2 on. completedWave is 1-based.
        public static float LegendaryWeaponChance(int stageIndex, int completedWave, int stageOneWaveCount)
        {
            return stageIndex > 1
                ? LegendaryWeaponShare
                : LegendaryWeaponShare * Mathf.Clamp01((completedWave - 1) / (float)Mathf.Max(1, stageOneWaveCount));
        }

        // Epic keeps its 10 %; what Legendary gives up goes to Common.
        public static CardRarity WeaponRarityForRoll(float roll, float legendaryChance)
        {
            if (roll < 0.64f - legendaryChance)
            {
                return CardRarity.Common;
            }

            if (roll < 0.90f - legendaryChance)
            {
                return CardRarity.Rare;
            }

            // Random.value can be exactly 1, which must not make a Legendary that has no share.
            return roll < 1f - legendaryChance || legendaryChance <= 0f ? CardRarity.Epic : CardRarity.Legendary;
        }

        private float _legendaryWeaponChance = LegendaryWeaponShare;

        // Every roll, not only its result (Open Topics 1.1, 2026-10-07): no Legendary weapon came up
        // in the first 44 offers, which at 2% happens four times in ten - the roll is what tells
        // "unlucky" from "cannot happen". The autopilot logs and counts these.
        public static event Action<CardData, float, CardRarity> WeaponRarityRolled;

        private CardRarity RollWeaponRarity(CardData card)
        {
            var roll = UnityEngine.Random.value;
            var rarity = WeaponRarityForRoll(roll, _legendaryWeaponChance);
            WeaponRarityRolled?.Invoke(card, roll, rarity);
            return rarity;
        }

        // Set by the loadout owner. Null in a scene without a player, where weapon cards are then
        // simply not offered.
        public IWeaponGrantHandler WeaponGrantHandler { get; set; }

        // Weapons.md: "Boss drop, guaranteed one weapon offer after each stage boss."
        private bool _guaranteeWeaponInNextOffer;

        // Hoarder's Edge (playtest 2026-11-22) adds to the same damage pool, per full 100 Scrap held now.
        // War Chest (Slice 17 P6) too, fixed at each wave start by EconomyCardDriver.
        public float WeaponDamageMultiplier => _modifierSnapshot.WeaponDamageMultiplier
            + _modifierSnapshot.WeaponDamagePerHundredScrap * Mathf.Floor(HeldScrap / 100f)
            + WarChestBonus;

        public float WarChestBonus { get; set; }

        private Heartforge.Gameplay.Resources.ResourceWalletService _wallet;

        private int HeldScrap
        {
            get
            {
                if (_modifierSnapshot.WeaponDamagePerHundredScrap <= 0f)
                {
                    return 0;
                }

                if (_wallet == null)
                {
                    _wallet = FindFirstObjectByType<Heartforge.Gameplay.Resources.ResourceWalletService>();
                }

                return _wallet != null ? _wallet.CurrentAmount : 0;
            }
        }

        public float WeaponFireIntervalMultiplier => _modifierSnapshot.WeaponFireIntervalMultiplier;

        // The team's Scrap and towers: in co-op P1's hand answers for everyone (COOP_CARDS section 5),
        // each hand's bonus pooled the way one hand pools its cards. Scrap Tithe adds on top.
        // Scrap Bond: one wallet until MULTIPLAYER step 3, so "every other player gets 50 %" adds per teammate.
        // D2b: one sum of bonuses, never below 0; capped at x2 (owner 2026-12-22: three pooled hands reached x5.4).
        public const float MaxResourceGainMultiplier = 2f;

        public float ResourceGainMultiplier => Mathf.Clamp(Pooled(hand => hand._modifierSnapshot.ResourceGainMultiplier)
            + TeamSum(CardEffectTarget.TeamScrapTithe)
            + TeamSum(CardEffectTarget.TeamScrapBond) * (Heartforge.Gameplay.Coop.TeamPlay.PlayerCount - 1), 0f, MaxResourceGainMultiplier);

        public float TowerDamageMultiplier => Pooled(hand => hand._modifierSnapshot.TowerDamageMultiplier);

        public float IncomingDamageTakenMultiplier => _modifierSnapshot.IncomingDamageTakenMultiplier;

        public float ProjectileSpeedMultiplier => _modifierSnapshot.ProjectileSpeedMultiplier;

        public float PlayerMovementSpeedMultiplier => _modifierSnapshot.PlayerMovementSpeedMultiplier;

        public float PurchaseCostMultiplier => _modifierSnapshot.PurchaseCostMultiplier;

        // NEW_CARD_MECHANICS (2026-09-29), read live by their consumers.
        public float HealOnWaveClear => _modifierSnapshot.HealOnWaveClear;

        public float HealPerKill => _modifierSnapshot.HealPerKill;

        public int ShieldStacks => Mathf.RoundToInt(_modifierSnapshot.ShieldStacks);

        public float TowerAuraFireRate => _modifierSnapshot.TowerAuraFireRate;

        public float CoreIntermissionRegen => _modifierSnapshot.CoreIntermissionRegen;

        public int SentryDrones => Mathf.RoundToInt(_modifierSnapshot.SentryDrones);

        // Every WeaponModifierData the current build grants, cards and relics together.
        // PlayerCombatController folds these into a WeaponModifierState alongside the three flat
        // multipliers above; nothing here knows which weapon is equipped.
        public IReadOnlyList<WeaponModifierData> WeaponModifiers => _weaponModifiers;

        // REWARD_SHOP_READABILITY_2026-10-19, P3-1: what one modifier adds up to across every card
        // and relic taken this run, so an offered card can show "crit chance +12% -> +24%". Read from
        // the same snapshot and modifier list combat reads, so the preview is the real total.
        public float CurrentTotal(CardEffectKey key)
        {
            if (key.Kind == CardEffectKey.CardEffectKind)
            {
                return _modifierSnapshot.Get((CardEffectTarget)key.Target);
            }

            var total = key.Identity;

            if (key.Kind != CardEffectKey.WeaponModifierKind)
            {
                return total;
            }

            for (var index = 0; index < _weaponModifiers.Count; index++)
            {
                var modifier = _weaponModifiers[index];

                if ((int)modifier.Target == key.Target && (modifier.RequiredWeaponId ?? string.Empty) == key.RequiredWeaponId)
                {
                    total = key.Apply(total, modifier.Value);
                }
            }

            return total;
        }

        public int CountSelected(string cardId)
        {
            var count = 0;

            for (var index = 0; index < _selectedCards.Count; index++)
            {
                if (_selectedCards[index] != null && _selectedCards[index].CardId == cardId)
                {
                    count++;
                }
            }

            return count;
        }

        // 0.4.2 D2: how many of the hand's cards a per-card legendary counts - every held card (copies too) with one of its
        // tags, except the per-card legendaries themselves, up to its cap. The card face's preview reads the same count.
        public static int PerCardCount(CardData perCard, IReadOnlyList<CardData> hand)
        {
            if (perCard == null || !perCard.ScalesPerCard || hand == null)
            {
                return 0;
            }

            var count = 0;

            for (var index = 0; index < hand.Count; index++)
            {
                var card = hand[index];

                if (card == null || card.ScalesPerCard)
                {
                    continue;
                }

                foreach (var tag in perCard.PerCardOfTags)
                {
                    if (card.HasTag(tag))
                    {
                        count++;
                        break;
                    }
                }
            }

            return Mathf.Min(count, perCard.PerCardCap);
        }

        private ISaveManager SaveManager => _host != null ? null : SaveManagerResolver.Resolve(_saveManagerSource);

        // ---- Co-op hands (Specs/Coop.md, C3) ---------------------------------
        // Every player has a hand. P1's is the scene's service; a guest's is added to the guest's body
        // before it wakes, with no save manager of its own - it never writes the run save's card lists
        // (CoopDirector keeps it in the co-op lists), and reads the run, the collection and FIRST FIND
        // through P1's.
        private CardService _host;
        private static readonly List<CardService> s_guestHands = new List<CardService>();

        public static CardService PrimaryHand { get; private set; }

        public static IReadOnlyList<CardService> GuestHands => s_guestHands;

        public bool IsGuestHand => _host != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetHands()
        {
            s_guestHands.Clear();
            PrimaryHand = null;
#if UNITY_EDITOR
            DebugNextOfferCard = null;
#endif
        }

        public void ConfigureGuest(CardService host)
        {
            _host = host;
            _cardPoolData = host._cardPoolData;
            _cardOfferData = host._cardOfferData;
            _relicPoolData = host._relicPoolData;
            _metaProgressionService = host._metaProgressionService;
            s_guestHands.Add(this);
        }

        private void OnDestroy()
        {
            s_guestHands.Remove(this);

            if (PrimaryHand == this)
            {
                PrimaryHand = null;
            }
        }

        // What one card effect adds up to in this hand - the team cards' values (Add, from 0).
        public float Total(CardEffectTarget target) => _modifierSnapshot.Get(target);

        // A team card's value summed over every hand in the run.
        // Online (0.2.8): with the friends' hands, sent by their copies (only NetTeamHands.Targets).
        public static float TeamSum(CardEffectTarget target) => LocalSum(target) + Heartforge.Gameplay.Coop.Online.NetTeamHands.RemoteSum(target);

        // The hands on this PC: P1 and local guests, who share its wallet and shop.
        public static float LocalSum(CardEffectTarget target)
        {
            var sum = PrimaryHand != null ? PrimaryHand.Total(target) : 0f;

            foreach (var hand in s_guestHands)
            {
                sum += hand != null ? hand.Total(target) : 0f;
            }

            return sum;
        }

        // Slice 17: whether anyone in the run holds a card (one Scrap card works for the whole run).
        // Online only unique cards are known from a friend (NetTeamHands.UniqueCards); the Scrap cards are unique.
        public static bool AnyHandHolds(string cardId) => LocalHolds(cardId) || Heartforge.Gameplay.Coop.Online.NetTeamHands.RemoteHolds(cardId);

        // P1 or a local guest holds the card (Slice 17 P8c: the host keeps the Scrap of a card it holds itself).
        public static bool LocalHolds(string cardId)
        {
            if (PrimaryHand != null && PrimaryHand.CountSelected(cardId) > 0)
            {
                return true;
            }

            foreach (var hand in s_guestHands)
            {
                if (hand != null && hand.CountSelected(cardId) > 0)
                {
                    return true;
                }
            }

            return false;
        }

        // A guest answers for itself; P1's hand pools every hand's "+X %" as one hand pools its cards.
        private float Pooled(System.Func<CardService, float> value)
        {
            if (_host != null || s_guestHands.Count == 0)
            {
                return value(this);
            }

            var pooled = value(this);

            foreach (var hand in s_guestHands)
            {
                pooled += hand != null ? value(hand) - 1f : 0f;
            }

            return pooled;
        }

        // Continue: a guest's cards and relics (relics as "r:" ids, a boss's relic offer not yet chosen as
        // "o:" ids - D11, evolved ones again as "e:" ids) for the run save's co-op lists.
        private const string HeldRelicPrefix = "r:";
        private const string OfferedRelicPrefix = "o:";
        private const string EvolvedRelicPrefix = "e:";

        public List<string> DescribeHand()
        {
            var ids = new List<string>();
            _selectedCards.ForEach(card => ids.Add(card.CardId));
            _selectedRelics.ForEach(relic => ids.Add(HeldRelicPrefix + relic.RelicId));
            _pendingRelicOffer.ForEach(relic => ids.Add(OfferedRelicPrefix + relic.RelicId));
            _evolvedRelicIds.ForEach(relicId => ids.Add(EvolvedRelicPrefix + relicId));
            return ids;
        }

        public void RestoreHand(IEnumerable<string> ids)
        {
            foreach (var id in ids)
            {
                if (id.StartsWith(EvolvedRelicPrefix))
                {
                    _evolvedRelicIds.Add(id.Substring(EvolvedRelicPrefix.Length));
                    continue;
                }

                if (id.StartsWith(HeldRelicPrefix) || id.StartsWith(OfferedRelicPrefix))
                {
                    var relicId = id.Substring(2);
                    var relic = _relicPoolData != null && _relicPoolData.Relics != null ? System.Array.Find(_relicPoolData.Relics, candidate => candidate != null && candidate.RelicId == relicId) : null;

                    if (relic != null && id.StartsWith(HeldRelicPrefix))
                    {
                        _selectedRelics.Add(relic);
                    }
                    else if (relic != null && !ContainsSelectedRelic(relicId) && !_pendingRelicOffer.Contains(relic))
                    {
                        _pendingRelicOffer.Add(relic);
                    }

                    continue;
                }

                var card = _cardPoolData != null && _cardPoolData.Cards != null ? System.Array.Find(_cardPoolData.Cards, candidate => candidate != null && candidate.CardId == id) : null;

                if (card != null)
                {
                    _selectedCards.Add(card);
                }
            }

            RebuildModifierSnapshot();
            StateChanged?.Invoke();
        }

        private void OnEnable()
        {
            Heartforge.Gameplay.Bosses.BossEvents.OnBossDefeated += OnBossDefeated;
        }

        private void OnDisable()
        {
            Heartforge.Gameplay.Bosses.BossEvents.OnBossDefeated -= OnBossDefeated;
        }

        private void OnBossDefeated(Heartforge.Gameplay.Bosses.BossEventArgs eventArgs)
        {
            _guaranteeWeaponInNextOffer = true;
        }

        private void Awake()
        {
            if (_host == null)
            {
                PrimaryHand = this;
            }

            LoadEvolutionStateFromSave();
            LoadSelectedCardsFromSave();
            LoadSelectedRelicsFromSave();
            LoadPendingRelicOfferFromSave();
        }

#if UNITY_EDITOR
        // Autopilot `cards`: put into the first slot of P1's next reward offer, so a card that rarely comes round gets a face shot.
        public static CardData DebugNextOfferCard;
#endif

        public void BuildRewardOffer()
        {
            var reader = _host != null ? _host.SaveManager : SaveManager;
            var runSave = reader != null ? reader.LoadRunSaveData() : null;
            _offerStageIndex = runSave != null ? Mathf.Max(1, runSave.StageIndex) : 1;

            // Endless Q43: from round 2 every stage offers the Stage 5 rarity.
            if (runSave != null && runSave.IsEndless)
            {
                _offerStageIndex = Heartforge.Gameplay.Waves.EndlessRules.RarityStage(runSave.EndlessRound, _offerStageIndex);
            }

            // The save already points at the next wave when a wave's card opens (RunPersistenceController), a boss's at
            // the wave after the last; without a save the full share stands, as before.
            var waves = _offerStageIndex == 1 ? FindFirstObjectByType<Heartforge.Gameplay.Waves.WaveManager>() : null;
            _legendaryWeaponChance = LegendaryWeaponChance(_offerStageIndex, runSave != null ? runSave.WaveIndex - 1 : int.MaxValue,
                waves != null && waves.StageIndex == 1 ? waves.TotalWaveCount : 0);
            _currentOffer.Clear();
            _rolledWeaponRarities.Clear();
            _rerollsUsedThisOffer = _rerollInProgress ? _rerollsUsedThisOffer : 0;

            if (_cardPoolData == null || _cardPoolData.Cards == null || _cardOfferData == null)
            {
                StateChanged?.Invoke();
                return;
            }

            var eligibleCards = new List<CardData>();

            for (var index = 0; index < _cardPoolData.Cards.Length; index++)
            {
                var card = _cardPoolData.Cards[index];

                if (card == null || !CanOfferCard(card))
                {
                    continue;
                }

                eligibleCards.Add(card);
            }

            if (eligibleCards.Count == 0)
            {
                StateChanged?.Invoke();
                return;
            }

            CountBuildTags();
            // Heat 6: two cards to choose from instead of three.
            var optionCount = Mathf.Min(Heartforge.Gameplay.Waves.HeatRules.CardChoices(_cardOfferData.OptionCount), eligibleCards.Count);

            if (_guaranteeWeaponInNextOffer)
            {
                _guaranteeWeaponInNextOffer = false;
                var weaponCards = eligibleCards.FindAll(card => card.IsWeaponCard);
                var weaponPick = PickWeightedCard(weaponCards);

                if (weaponPick != null)
                {
                    _currentOffer.Add(weaponPick);
                    eligibleCards.Remove(weaponPick);
                    optionCount = Mathf.Min(optionCount, eligibleCards.Count + 1);
                }
            }

            for (var optionIndex = _currentOffer.Count; optionIndex < optionCount; optionIndex++)
            {
                var picked = PickWeightedCard(eligibleCards);

                if (picked == null)
                {
                    break;
                }

                _currentOffer.Add(picked);
                eligibleCards.Remove(picked);
            }

#if UNITY_EDITOR
            if (DebugNextOfferCard != null && _host == null && _currentOffer.Count > 0 && !_currentOffer.Contains(DebugNextOfferCard))
            {
                _currentOffer[0] = DebugNextOfferCard;
                DebugNextOfferCard = null;
            }
#endif

            // Found 2026-09-30: this roll sat inside the "no eligible cards" branch above, where
            // the offer is always empty, so since 2026-09-25 no weapon card in a reward ever got
            // a rolled rarity - every one arrived at its authored Common.
            for (var index = 0; index < _currentOffer.Count; index++)
            {
                var offered = _currentOffer[index];

                if (offered != null && offered.IsWeaponCard && !_rolledWeaponRarities.ContainsKey(offered.CardId))
                {
                    _rolledWeaponRarities[offered.CardId] = RollWeaponRarity(offered);
                }
            }

            StateChanged?.Invoke();
        }

        // G21 (0.4.4): the offer for the run save, "rerolls used|card:rolled rarity|...", so Continue shows the same cards.
        public string DescribeOffer()
        {
            var parts = new List<string> { _rerollsUsedThisOffer.ToString() };
            _currentOffer.ForEach(card => parts.Add(card.CardId + ":" + (int)ResolveOfferedRarity(card)));
            return string.Join("|", parts);
        }

        // False when there is nothing saved or a card of it is gone from the pool: the caller draws a new offer.
        public bool RestoreOffer(string saved)
        {
            var parts = string.IsNullOrEmpty(saved) ? Array.Empty<string>() : saved.Split('|');

            if (parts.Length < 2 || !int.TryParse(parts[0], out var rerolls))
            {
                return false;
            }

            var cards = new List<CardData>();
            var rarities = new Dictionary<string, CardRarity>();

            for (var index = 1; index < parts.Length; index++)
            {
                var split = parts[index].LastIndexOf(':');
                var id = split > 0 ? parts[index].Substring(0, split) : string.Empty;
                var card = _cardPoolData != null && _cardPoolData.Cards != null ? Array.Find(_cardPoolData.Cards, candidate => candidate != null && candidate.CardId == id) : null;

                if (card == null || !int.TryParse(parts[index].Substring(split + 1), out var rarity))
                {
                    return false;
                }

                cards.Add(card);

                if (card.IsWeaponCard)
                {
                    rarities[id] = (CardRarity)rarity;
                }
            }

            _currentOffer.Clear();
            _currentOffer.AddRange(cards);
            _rolledWeaponRarities.Clear();

            foreach (var rolled in rarities)
            {
                _rolledWeaponRarities[rolled.Key] = rolled.Value;
            }

            _rerollsUsedThisOffer = rerolls;
            StateChanged?.Invoke();
            return true;
        }

        // How many of the run's chosen cards carry each tag; rebuilt once per offer.
        private readonly Dictionary<CardTagType, int> _buildTagCounts = new Dictionary<CardTagType, int>();

        // A tag counts as fully "in the build" from this many cards up, so one early pick does
        // not lock the rest of the run into its tag.
        private const int TagSaturationCount = 3;

        private void CountBuildTags()
        {
            _buildTagCounts.Clear();

            for (var index = 0; index < _selectedCards.Count; index++)
            {
                var tags = _selectedCards[index] != null ? _selectedCards[index].Tags : null;

                if (tags == null)
                {
                    continue;
                }

                for (var tagIndex = 0; tagIndex < tags.Length; tagIndex++)
                {
                    _buildTagCounts.TryGetValue(tags[tagIndex], out var count);
                    _buildTagCounts[tags[tagIndex]] = count + 1;
                }
            }
        }

        // Rarity weight x tag weight. The tag weight is 1 +/- affinity: a card whose every tag is
        // saturated in the build gets 1 + affinity, a card sharing none gets 1 - affinity, and
        // partial overlap sits between. An empty build (the first offer) weighs every card 1.
        // Playtest 2026-11-17 (Q31, Q42): an Epic was as likely in Stage 1 as in Stage 5 (~11 % a
        // slot). Card offers now follow the stage - no Epic in Stage 1, then 0.75 / 1.2 / 1.6 / 2
        // (~4 / 7 / 9 / 11 %), no Legendary before Stage 3. Weapon cards keep their own rarity roll.
        private static readonly float[] EpicWeightByStage = { 0f, 0.75f, 1.2f, 1.6f, 2f };
        private const int FirstLegendaryStage = 3;
        private const int MineChargeCopies = 2;
        private int _offerStageIndex = 1;

        public static float ResolveStageRarityWeight(CardRarity rarity, int stageIndex, float authoredWeight)
        {
            var stage = Mathf.Clamp(stageIndex, 1, EpicWeightByStage.Length);

            switch (rarity)
            {
                case CardRarity.Epic:
                    return EpicWeightByStage[stage - 1];
                case CardRarity.Legendary:
                    return stage < FirstLegendaryStage ? 0f : authoredWeight;
                default:
                    return authoredWeight;
            }
        }

        private float TeamOfferFactor()
        {
            var team = 0;
            var others = 0;

            foreach (var candidate in _cardPoolData != null && _cardPoolData.Cards != null ? _cardPoolData.Cards : Array.Empty<CardData>())
            {
                if (candidate == null)
                {
                    continue;
                }

                if (candidate.HasTag(CardTagType.Team))
                {
                    team++;
                }
                else
                {
                    others++;
                }
            }

            var share = Heartforge.Gameplay.Coop.TeamPlay.PlayerCount >= 3 ? 0.2f : 1f / 6f;
            return team > 0 ? share / (1f - share) * others / team : 1f;
        }

        // R2.3 / E8 (PLAYTEST_2026-12-22): a weapon already in one of this hand's slots comes up half again as often,
        // in the reward roll and the shop draw. A guest's hand asks the guest's own loadout.
        public const float OwnedWeaponOfferFactor = 1.5f;

        public float OwnedWeaponFactor(CardData card) => HoldsWeaponOf(card) ? OwnedWeaponOfferFactor : 1f;

        public bool HoldsWeaponOf(CardData card)
        {
            return card != null && card.IsWeaponCard && WeaponGrantHandler != null && WeaponGrantHandler.HoldsWeapon(card.GrantedWeapon);
        }

        public float ResolveOfferWeight(CardData card)
        {
            var weight = _cardOfferData != null ? _cardOfferData.ResolveWeight(card.Rarity) : 1f;

            if (!card.IsWeaponCard)
            {
                weight = ResolveStageRarityWeight(card.Rarity, _offerStageIndex, weight);
            }

            // COOP_TEAM_CARDS T3: team cards are about one offer in six with two players, one in five
            // with three - whatever their number in the pool.
            if (card.HasTag(CardTagType.Team))
            {
                weight *= TeamOfferFactor();
            }

            weight *= OwnedWeaponFactor(card);

            // Open Topics 5 (b) / K5-1 (2026-09-30): the class sets the build-synergy knob and adds
            // its own favoured tags on top, so an Engineer sees tower cards more often from wave 1.
            var character = Heartforge.MetaProgression.RunProgressionSnapshot.Current.Character;
            var affinity = character != null ? character.BuildTagAffinity : (_cardOfferData != null ? _cardOfferData.TagAffinity : 0f);
            var tags = card.Tags;

            if (character != null && !card.IsWeaponCard && tags != null)
            {
                for (var index = 0; index < tags.Length; index++)
                {
                    if (character.Favours(tags[index]))
                    {
                        weight *= 1f + character.FavouredTagBonus;
                        break;
                    }
                }
            }

            if (Mathf.Approximately(affinity, 0f) || card.IsWeaponCard || tags == null || tags.Length == 0 || _buildTagCounts.Count == 0)
            {
                return weight;
            }

            var overlap = 0f;

            for (var index = 0; index < tags.Length; index++)
            {
                _buildTagCounts.TryGetValue(tags[index], out var count);
                overlap += Mathf.Clamp01(count / (float)TagSaturationCount);
            }

            overlap /= tags.Length;
            return weight * Mathf.Max(0.05f, 1f + affinity * (2f * overlap - 1f));
        }

        // S1 (0.4.3): the shop tops its slots up from this hand's pool, weighed like a card reward of that stage.
        public IReadOnlyList<CardData> PoolCards => _cardPoolData != null && _cardPoolData.Cards != null ? _cardPoolData.Cards : Array.Empty<CardData>();

        public void PrepareOfferWeights(int stageIndex)
        {
            _offerStageIndex = Mathf.Max(1, stageIndex);
            CountBuildTags();
        }

        private CardData PickWeightedCard(List<CardData> candidates)
        {
            if (candidates == null || candidates.Count == 0)
            {
                return null;
            }

            var totalWeight = 0f;

            for (var index = 0; index < candidates.Count; index++)
            {
                totalWeight += ResolveOfferWeight(candidates[index]);
            }

            if (totalWeight <= 0f)
            {
                return candidates[UnityEngine.Random.Range(0, candidates.Count)];
            }

            var roll = UnityEngine.Random.Range(0f, totalWeight);
            var cumulative = 0f;

            for (var index = 0; index < candidates.Count; index++)
            {
                cumulative += ResolveOfferWeight(candidates[index]);

                if (roll <= cumulative)
                {
                    return candidates[index];
                }
            }

            return candidates[candidates.Count - 1];
        }

        // Skill Tree "Wider Draft" (Command key node): the reward offer may be redrawn, as often
        // as the tree grants. Counted per offer, so it cannot be spent twice on one screen.
        private int _rerollsUsedThisOffer;
        private bool _rerollInProgress;

        public int RemainingRerolls => Mathf.Max(0,
            Mathf.RoundToInt(Heartforge.MetaProgression.RunProgressionSnapshot.Current.Skills[Heartforge.MetaProgression.SkillEffectTarget.RewardRerolls])
            - _rerollsUsedThisOffer);

        // Salvager's Reroll Interest: once the free rerolls are spent, a reroll costs Scrap (0 = none).
        // shortcut: off online, where the reward and the wallet are the host's to keep in step.
        public int PaidRerollPrice
        {
            get
            {
                if (!Heartforge.Gameplay.Combat.CharacterEffects.HasRerollInterest || Heartforge.Gameplay.Coop.Online.NetSession.IsRunning)
                {
                    return 0;
                }

                _wallet = _wallet != null ? _wallet : FindFirstObjectByType<Heartforge.Gameplay.Resources.ResourceWalletService>();
                return _wallet != null ? Heartforge.Gameplay.Combat.CharacterEffects.RerollPrice(_wallet.CurrentAmount) : 0;
            }
        }

#if UNITY_EDITOR
        public static int DebugPaidRerolls;
#endif

        public bool TryRerollOffer()
        {
            if (_currentOffer.Count == 0)
            {
                return false;
            }

            if (RemainingRerolls <= 0)
            {
                var price = PaidRerollPrice;

                if (price <= 0 || !_wallet.TrySpend(price))
                {
                    return false;
                }

                Debug.Log("[Cards] CLASS NODE salvager: reroll paid " + price + " Scrap, " + _wallet.CurrentAmount + " left");
#if UNITY_EDITOR
                DebugPaidRerolls++;
#endif
            }
            else
            {
                _rerollsUsedThisOffer++;
            }

            _rerollInProgress = true;
            BuildRewardOffer();
            _rerollInProgress = false;
            StateChanged?.Invoke();
            return true;
        }

        public bool TryApplyCard(CardData card)
        {
            return TryApplyCard(card, 0);
        }

        // purchasePrice: what the shop charged (0 for a reward). Only weapon cards use it.
        public bool TryApplyCard(CardData card, int purchasePrice)
        {
            if (card == null)
            {
                return false;
            }

            if (card.IsWeaponCard)
            {
                var granted = WeaponGrantHandler != null && WeaponGrantHandler.TryGrantWeapon(card.GrantedWeapon, (int)ResolveOfferedRarity(card), purchasePrice);

                if (granted)
                {
                    RecordCardCollected(card);
                    _currentOffer.Clear();
                    StateChanged?.Invoke();
                }

                return granted;
            }

            if (!card.Stackable && ContainsSelected(card.CardId))
            {
                return false;
            }

            _selectedCards.Add(card);
            RebuildModifierSnapshot();
            SaveSelectedCardsToRun();
            RecordCardCollected(card);
            _currentOffer.Clear();
            StateChanged?.Invoke();
            return true;
        }

        public bool CanOfferCard(CardData card)
        {
            if (card == null || !IsCardAvailable(card))
            {
                return false;
            }

            // A weapon card needs a loadout to land in, and its weapon must be unlocked.
            if (card.IsWeaponCard && WeaponGrantHandler == null)
            {
                return false;
            }

            // Autopilot 2026-09-22: the boss's guaranteed weapon went pending (full loadout), the
            // next stage starts without an Intermission to place it, and the first reward of that
            // stage offered the same weapon again. TryGrantWeapon refuses while one is pending, so
            // Confirm on that card silently did nothing. Never offer a card that cannot be taken.
            if (card.IsWeaponCard && WeaponGrantHandler.HasPendingWeapon)
            {
                return false;
            }

            if (ContainsSelected(card.CardId) && !card.Stackable)
            {
                return false;
            }

            // U4 (PLAYTEST_2026-12-22): status weapons never crit, so a hand of only those is not offered crit cards.
            // Precision Assay is: it pays for their crit-effect hits too (0.4.4 G16).
            if (card.HasTag(CardTagType.Critical) && card.CardId != ScrapCardRules.PrecisionAssay && WeaponGrantHandler != null && !WeaponGrantHandler.HoldsCritCapableWeapon)
            {
                return false;
            }

            // R1.4: a card that works on a status is offered only while this hand has a source of it.
            if (WeaponGrantHandler != null && !StatusSources.Satisfies(card, WeaponGrantHandler.HeldStatusSources))
            {
                return false;
            }

            if (card.RequiresWeapon != null && (WeaponGrantHandler == null || !WeaponGrantHandler.HoldsWeapon(card.RequiresWeapon)))
            {
                return false;
            }

            // 0.4.4 G4: two mine charges of a kind already make 100 %; a third would do nothing.
            if (card.RequiresWeapon != null && CountSelected(card.CardId) >= MineChargeCopies)
            {
                return false;
            }

            // Slice 17 P8b: a Scrap card works for the whole run, so a second holder (a guest, an online friend) gains nothing.
            if (ScrapCardRules.IsScrapCard(card.CardId) && AnyHandHolds(card.CardId))
            {
                return false;
            }

            // shortcut: a local guest gets no class cards, because only P1's class power runs on one PC
            // (CharacterEffects) and theirs would do nothing; its favoured tags (ResolveOfferWeight) are P1's class's
            // too. Upgrade when a guest's class gets its own run snapshot.
            if (card.IsClassCard && (_host != null || card.RequiredCharacterId != Heartforge.MetaProgression.RunProgressionSnapshot.Current.CharacterId))
            {
                return false;
            }

            // Team cards (COOP_CARDS C6) are offered in co-op runs only - online too since 0.2.8, but not
            // the few that cannot work across PCs (TeamPlay.OfferedOnline).
            if (card.IsCoopOnly && (!Heartforge.Gameplay.Coop.TeamPlay.Active
                || (!Heartforge.Gameplay.Coop.CoopSession.IsActive && !Heartforge.Gameplay.Coop.TeamPlay.OfferedOnline(card))))
            {
                return false;
            }

            if (card.Rarity == CardRarity.Legendary && _cardOfferData != null && _selectedCards.Count < _cardOfferData.LegendaryMinimumSelectedCards)
            {
                return false;
            }

            return true;
        }

        private void LoadSelectedCardsFromSave()
        {
            _selectedCards.Clear();

            if (_cardPoolData == null || _cardPoolData.Cards == null || SaveManager == null)
            {
                return;
            }

            var runSaveData = SaveManager.LoadRunSaveData();

            if (runSaveData == null || runSaveData.SelectedCardIds == null)
            {
                return;
            }

            for (var idIndex = 0; idIndex < runSaveData.SelectedCardIds.Count; idIndex++)
            {
                var cardId = runSaveData.SelectedCardIds[idIndex];

                for (var cardIndex = 0; cardIndex < _cardPoolData.Cards.Length; cardIndex++)
                {
                    var card = _cardPoolData.Cards[cardIndex];

                    if (card != null && card.CardId == cardId)
                    {
                        _selectedCards.Add(card);
                        break;
                    }
                }
            }

            RebuildModifierSnapshot();
        }

        // The Records collection (playtest 2026-09-29): every card that has ever been taken into
        // a run on this profile. TryApplyCard is the one path by which a reward pick, a shop buy
        // and a weapon card all arrive, so recording here covers them all.
        private void RecordCardCollected(CardData card)
        {
            // C7: a guest's pick counts for the host's collection and FIRST FIND.
            if (_host != null)
            {
                _host.RecordCardCollected(card);
                return;
            }

            // Endless fills no collection (Q25).
            if (SaveManager == null || card == null || Heartforge.Gameplay.Waves.EndlessRules.IsActive)
            {
                return;
            }

            var statistics = SaveManager.LoadStatisticsSaveData(new StatisticsSaveData());

            _collection?.Add(card.CardId);

            if (statistics != null && statistics.RecordCardCollected(card.CardId))
            {
                SaveManager.SaveStatisticsSaveData(statistics);
                CardCollectedFirstTime?.Invoke(card.CardId);
            }
        }

        // Playtest 2026-11-22: the card faces mark a card this profile has never taken. Read once per
        // scene and kept current by RecordCardCollected; Endless fills no collection, so it marks none.
        private HashSet<string> _collection;

        public bool IsInCollection(string cardId)
        {
            if (_host != null)
            {
                return _host.IsInCollection(cardId);
            }

            if (Heartforge.Gameplay.Waves.EndlessRules.IsActive || SaveManager == null || string.IsNullOrEmpty(cardId))
            {
                return true;
            }

            if (_collection == null)
            {
                var statistics = SaveManager.LoadStatisticsSaveData(new StatisticsSaveData());
                _collection = new HashSet<string>(statistics != null ? statistics.CollectedCardIds : (IReadOnlyList<string>)new string[0]);
            }

            return _collection.Contains(cardId);
        }

        // A card this profile has never taken before. WaveManager listens and checks the "collect
        // every card" quest - it holds the progression definition this service does not.
        public static event Action<string> CardCollectedFirstTime;

        private void SaveSelectedCardsToRun()
        {
            if (SaveManager == null)
            {
                return;
            }

            var runSaveData = SaveManager.LoadRunSaveData() ?? new RunSaveData();
            var cardIds = new List<string>(_selectedCards.Count);

            for (var index = 0; index < _selectedCards.Count; index++)
            {
                cardIds.Add(_selectedCards[index].CardId);
            }

            runSaveData.SetSelectedCardIds(cardIds);
            SaveManager.SaveRunSaveData(runSaveData);
        }

        private void RebuildModifierSnapshot()
        {
            _modifierSnapshot.Reset();
            _weaponModifiers.Clear();

            for (var index = 0; index < _selectedCards.Count; index++)
            {
                var card = _selectedCards[index];
                var times = card.ScalesPerCard ? PerCardCount(card, _selectedCards) : 1;

                // 0.4.2 D2: a per-card legendary applies its effects once per counted card - every target already adds
                // up per copy (the damage pool, crit chance, status tick power).
                for (var copy = 0; copy < times; copy++)
                {
                    ApplyEffects(card.Effects);
                    CollectWeaponModifiers(card.WeaponModifiers);
                }
            }

            for (var index = 0; index < _selectedRelics.Count; index++)
            {
                var relic = _selectedRelics[index];
                var hasEvolved = relic.IsEvolving && _evolvedRelicIds.Contains(relic.RelicId);
                ApplyEffects(hasEvolved ? relic.EvolvedEffects : relic.Effects);
                CollectWeaponModifiers(relic.WeaponModifiers);
            }

            PublishTeamStatics();
        }

        private int VulnerableCopies()
        {
            var copies = 0;

            for (var index = 0; index < _weaponModifiers.Count; index++)
            {
                if (_weaponModifiers[index].Target == WeaponModifierTarget.VulnerableOnHit && _weaponModifiers[index].Value > 0f)
                {
                    copies++;
                }
            }

            return copies;
        }

        // The values combat code reads without a CardService reference (hit receivers). In co-op what
        // the team shares - the Vulnerable mark, poison's spread, the Core, the tower aura - combines
        // every hand; a guest's rebuild must not overwrite P1's. The class card bonuses stay P1's:
        // CharacterEffects runs P1's class only.
        // Slice 17 P8b: when a friend's hand changes (NetTeamHands.Store).
        public static void RepublishTeamStatics() => PublishTeamStatics();

        private static void PublishTeamStatics()
        {
            var primary = PrimaryHand;

            if (primary == null)
            {
                return;
            }

            var copies = primary.VulnerableCopies();
            var spread = primary._modifierSnapshot.PoisonSpreadRadius;
            var coreTaken = primary._modifierSnapshot.CoreDamageTakenMultiplier;
            var coreRegen = primary._modifierSnapshot.CoreIntermissionRegen;
            var aura = primary._modifierSnapshot.TowerAuraFireRate;
            // Slice 17 P5: the status cards act on the enemy, not on the shooter, so the team's hands add up.
            var frozenCrit = primary.Total(CardEffectTarget.FrozenCritDamageBonus);
            var thermal = primary.Total(CardEffectTarget.ThermalShockBonus);
            var plague = primary.Total(CardEffectTarget.PlagueConductor);
            var haemorrhage = primary.Total(CardEffectTarget.HaemorrhageTickRate);
            var cascade = primary.Total(CardEffectTarget.CascadeRadius);
            var contagion = primary.Total(CardEffectTarget.StatusContagionRadius);

            foreach (var hand in s_guestHands)
            {
                if (hand == null)
                {
                    continue;
                }

                copies += hand.VulnerableCopies();
                spread = Mathf.Max(spread, hand._modifierSnapshot.PoisonSpreadRadius);
                coreTaken *= hand._modifierSnapshot.CoreDamageTakenMultiplier;
                coreRegen += hand._modifierSnapshot.CoreIntermissionRegen;
                aura += hand._modifierSnapshot.TowerAuraFireRate;
                frozenCrit += hand.Total(CardEffectTarget.FrozenCritDamageBonus);
                thermal += hand.Total(CardEffectTarget.ThermalShockBonus);
                plague += hand.Total(CardEffectTarget.PlagueConductor);
                haemorrhage = Mathf.Max(haemorrhage, hand.Total(CardEffectTarget.HaemorrhageTickRate));
                cascade = Mathf.Max(cascade, hand.Total(CardEffectTarget.CascadeRadius));
                contagion = Mathf.Max(contagion, hand.Total(CardEffectTarget.StatusContagionRadius));
            }

            // P8b: online the friends' hands too - the host's receivers decide every hit, a friend's shot included.
            frozenCrit += Heartforge.Gameplay.Coop.Online.NetTeamHands.RemoteSum(CardEffectTarget.FrozenCritDamageBonus);
            thermal += Heartforge.Gameplay.Coop.Online.NetTeamHands.RemoteSum(CardEffectTarget.ThermalShockBonus);
            plague += Heartforge.Gameplay.Coop.Online.NetTeamHands.RemoteSum(CardEffectTarget.PlagueConductor);
            haemorrhage = Mathf.Max(haemorrhage, Heartforge.Gameplay.Coop.Online.NetTeamHands.RemoteMax(CardEffectTarget.HaemorrhageTickRate));
            cascade = Mathf.Max(cascade, Heartforge.Gameplay.Coop.Online.NetTeamHands.RemoteMax(CardEffectTarget.CascadeRadius));
            contagion = Mathf.Max(contagion, Heartforge.Gameplay.Coop.Online.NetTeamHands.RemoteMax(CardEffectTarget.StatusContagionRadius));

            Heartforge.Gameplay.Combat.RunCombatEffects.SetStatusCards(frozenCrit, thermal, plague > 0f, haemorrhage, cascade);

            // 0.4.2 D1: the status relics act on the enemy too, so every hand counts - local guests and online friends.
            Heartforge.Gameplay.Combat.RunCombatEffects.SetStatusRelics(
                TeamSum(CardEffectTarget.BurnPower), TeamSum(CardEffectTarget.BurnBonusSeconds),
                TeamSum(CardEffectTarget.FreezePower), TeamSum(CardEffectTarget.FreezeBonusSeconds),
                TeamSum(CardEffectTarget.BleedBurstBonus), TeamSum(CardEffectTarget.ShockExtraTargets),
                TeamSum(CardEffectTarget.StatusTickPower), TeamSum(CardEffectTarget.StatusDurationBonus),
                contagion);

            var snapshot = primary._modifierSnapshot;
            Heartforge.Gameplay.Combat.RunCombatEffects.SetVulnerableCopies(copies);
            // Pact of Signatures: P1's class signature, stronger per teammate in the run. It is the only one that runs on
            // this PC, so a local guest's copy strengthens it too; a friend's copy works on their own PC.
            Heartforge.Gameplay.Combat.CharacterEffects.SetCardBonuses(
                snapshot.ClassSignaturePower + LocalSum(CardEffectTarget.TeamPactOfSignatures) * (Heartforge.Gameplay.Coop.TeamPlay.PlayerCount - 1),
                Mathf.RoundToInt(snapshot.ClassOverchargeCharges),
                snapshot.ClassHoardThresholdReduction,
                snapshot.ClassTetherRadius,
                snapshot.ClassContagionRadius,
                Mathf.RoundToInt(snapshot.ClassSetBonusFocus));
            Heartforge.Gameplay.Combat.RunCombatEffects.Set(spread, coreTaken, coreRegen, aura);
        }

        // Duplicates are kept, not deduplicated: two copies of a stackable +10% crit card must
        // apply twice, exactly as two copies of the same CardEffectData already do.
        private void CollectWeaponModifiers(WeaponModifierData[] modifiers)
        {
            if (modifiers == null)
            {
                return;
            }

            for (var index = 0; index < modifiers.Length; index++)
            {
                if (modifiers[index] != null)
                {
                    _weaponModifiers.Add(modifiers[index]);
                }
            }
        }

        private void ApplyEffects(CardEffectData[] effects)
        {
            if (effects == null)
            {
                return;
            }

            for (var effectIndex = 0; effectIndex < effects.Length; effectIndex++)
            {
                _modifierSnapshot.Apply(effects[effectIndex]);
            }
        }

        // RELIC_CHOICE (owner 2026-12-05): a boss offers up to three relics not held. The offer is saved
        // at once and reused while it is pending, so a quit before the pick neither loses the relic nor
        // rolls a new three. Returns how many are offered; 0 when every relic is held. A guest's hand rolls its
        // own (D11) and CoopDirector saves it in the co-op lists.
        public int OfferBossRelics()
        {
            if (_pendingRelicOffer.Count == 0 && !_awaitingHostRelicOffer && !IsGuestHand && Heartforge.Gameplay.Coop.Online.NetSession.IsFollower)
            {
                var eligible = CollectUnheldRelics();
                _awaitingHostRelicOffer = eligible.Count > 0 && Heartforge.Gameplay.Coop.Online.NetRelics.Request(eligible.ConvertAll(relic => relic.RelicId));
            }

            if (_awaitingHostRelicOffer)
            {
                return RelicOfferRules.OfferSize;
            }

            if (_pendingRelicOffer.Count == 0)
            {
                RollOwnRelicOffer();
            }

            return _pendingRelicOffer.Count;
        }

        // S3: the host's roll for this client. False when none was asked for (a stale or repeated answer).
        public bool ReceiveHostRelicOffer(IReadOnlyList<string> relicIds)
        {
            if (!_awaitingHostRelicOffer)
            {
                return false;
            }

            _awaitingHostRelicOffer = false;
            _pendingRelicOffer.Clear();

            foreach (var relicId in relicIds)
            {
                var relic = _relicPoolData != null && _relicPoolData.Relics != null ? System.Array.Find(_relicPoolData.Relics, candidate => candidate != null && candidate.RelicId == relicId) : null;

                if (relic != null && !ContainsSelectedRelic(relicId) && !_pendingRelicOffer.Contains(relic))
                {
                    _pendingRelicOffer.Add(relic);
                }
            }

            SaveSelectedRelicsToRun();
            return true;
        }

        // The host left before its roll came (owner 2026-12-15): this copy rolls its own three and saves them, so
        // the rejoined run offers them at the next reward break instead of losing the boss's relic.
        public bool RollOwnRelicOfferIfAwaiting()
        {
            if (!_awaitingHostRelicOffer)
            {
                return false;
            }

            _awaitingHostRelicOffer = false;
            RollOwnRelicOffer();
            return true;
        }

        private void RollOwnRelicOffer()
        {
            _pendingRelicOffer.Clear();
            _pendingRelicOffer.AddRange(RelicOfferRules.Roll(_relicPoolData != null ? _relicPoolData.Relics : null, IsRelicEligible,
                RelicOfferRules.OfferSize, max => UnityEngine.Random.Range(0, max)));
            SaveSelectedRelicsToRun();
        }

        // The pick: the relic joins the hand and the offer is gone, in one save write.
        public RelicData TakeRelicOffer(int index)
        {
            if (index < 0 || index >= _pendingRelicOffer.Count)
            {
                return null;
            }

            var picked = _pendingRelicOffer[index];
            _pendingRelicOffer.Clear();

            if (picked != null && !ContainsSelectedRelic(picked.RelicId))
            {
                _selectedRelics.Add(picked);
                RebuildModifierSnapshot();
            }

            SaveSelectedRelicsToRun();
            StateChanged?.Invoke();

            if (picked != null && !IsGuestHand && Heartforge.Gameplay.Coop.Online.NetSession.IsFollower)
            {
                Heartforge.Gameplay.Coop.Online.NetRelics.SendPick(picked.RelicId);
            }

            // A guest's relic never counted for P1's achievements (they listen to RelicGranted).
            if (picked != null && !IsGuestHand)
            {
                RelicEvents.RaiseRelicGranted(new RelicGrantedEventArgs(picked, false));
            }

            return picked;
        }

        // D11 (playtest 2026-12-09): a local guest's boss relics wait for their own pick after P1's.
        public static bool AnyGuestRelicOfferPending => s_guestHands.Exists(hand => hand != null && hand.HasPendingRelicOffer);

        // Continue: whether the run save holds a boss relic offer nobody has chosen yet - P1's or a guest's.
        public static bool HasSavedRelicOffer(RunSaveData run)
        {
            if (run == null)
            {
                return false;
            }

            if (run.PendingRelicOfferIds.Count > 0)
            {
                return true;
            }

            for (var guest = 0; guest < run.CoopClassIds.Count; guest++)
            {
                if (Array.Exists(run.CoopGuestHand(guest), id => id.StartsWith(OfferedRelicPrefix)))
                {
                    return true;
                }
            }

            return false;
        }

        // The skill tree's start relics (Veteran's Cache, Relic Hunter) stay random; since RELIC_CHOICE
        // the boss offers a choice instead (OfferBossRelics). announce: RelicGranted drives the reveal.
        public RelicData TryGrantRandomRelic() => TryGrantRandomRelic(true);

        // announce: false for a co-op guest's relic, which gets a notification instead of the reveal.
        public RelicData TryGrantRandomRelic(bool announce)
        {
            var eligible = CollectUnheldRelics();

            if (eligible.Count == 0)
            {
                return null;
            }

            var picked = eligible[UnityEngine.Random.Range(0, eligible.Count)];
            GrantRelic(picked, announce);
            return picked;
        }

        // A named relic joins the hand (the autopilot's `grant Relic_...` too); false when it is already held.
        public bool GrantRelic(RelicData relic, bool announce)
        {
            if (relic == null || ContainsSelectedRelic(relic.RelicId))
            {
                return false;
            }

            _selectedRelics.Add(relic);
            RebuildModifierSnapshot();
            SaveSelectedRelicsToRun();
            StateChanged?.Invoke();

            if (announce)
            {
                RelicEvents.RaiseRelicGranted(new RelicGrantedEventArgs(relic, false));
            }

            return true;
        }

        // ENDLESS_SCRAP, the round market's Reforge: a held relic swapped for one not held - or,
        // once every relic is held (the usual state by round 2), one that has not evolved yet,
        // forged into its evolved form. Null when neither is possible.
        public RelicData PickReforgeTarget(out bool evolves)
        {
            evolves = CollectUnheldRelics().Count == 0;
            var candidates = new List<RelicData>();

            foreach (var relic in _selectedRelics)
            {
                if (relic != null && (!evolves || (relic.IsEvolving && !_evolvedRelicIds.Contains(relic.RelicId))))
                {
                    candidates.Add(relic);
                }
            }

            return candidates.Count > 0 ? candidates[UnityEngine.Random.Range(0, candidates.Count)] : null;
        }

        public RelicData Reforge(RelicData target, bool evolve)
        {
            if (target == null || !_selectedRelics.Contains(target))
            {
                return null;
            }

            if (evolve)
            {
                if (!target.IsEvolving || _evolvedRelicIds.Contains(target.RelicId))
                {
                    return null;
                }

                _evolvedRelicIds.Add(target.RelicId);
                RebuildModifierSnapshot();
                SaveEvolutionStateToRun();
                StateChanged?.Invoke();
                RelicEvents.RaiseRelicGranted(new RelicGrantedEventArgs(target, true));
                return target;
            }

            var unheld = CollectUnheldRelics();

            if (unheld.Count == 0)
            {
                return null;
            }

            _selectedRelics.Remove(target);
            _evolvedRelicIds.Remove(target.RelicId);
            var picked = unheld[UnityEngine.Random.Range(0, unheld.Count)];
            _selectedRelics.Add(picked);
            RebuildModifierSnapshot();
            SaveSelectedRelicsToRun();
            SaveEvolutionStateToRun();
            StateChanged?.Invoke();
            RelicEvents.RaiseRelicGranted(new RelicGrantedEventArgs(picked, false));
            return picked;
        }

        private List<RelicData> CollectUnheldRelics()
        {
            var eligible = new List<RelicData>();

            if (_relicPoolData == null || _relicPoolData.Relics == null)
            {
                return eligible;
            }

            for (var index = 0; index < _relicPoolData.Relics.Length; index++)
            {
                var relic = _relicPoolData.Relics[index];

                if (relic != null && IsRelicEligible(relic))
                {
                    eligible.Add(relic);
                }
            }

            return eligible;
        }

        // Not held, unlocked, and - for a relic that only strengthens a status (Ember Heart, Contagion Engine; 0.4.2 D1) -
        // the hand has a source of it, R1.4's rule for cards.
        public bool IsRelicEligible(RelicData relic)
        {
            return !ContainsSelectedRelic(relic.RelicId)
                && (WeaponGrantHandler == null || StatusSources.Satisfies(relic.NeedsStatuses, relic.NeedsStatusCount, WeaponGrantHandler.HeldStatusSources))
                && (string.IsNullOrWhiteSpace(relic.RequiredUnlockId) || MetaProgressionService.IsUnlockSatisfied(_metaProgressionService, _host != null ? _host.SaveManager : SaveManager, relic.RequiredUnlockId));
        }

        // Called by WaveManager.OnCombatantDied for each defeated EnemyRoleType.RangedPressure
        // enemy. Counter is run-scoped and persists across scene reload; boss-fight helper enemies
        // count too, ordinary combat kills only (see WaveManager for the exact call sites).
        public void NotifyRangedEnemyKilled()
        {
            _rangedEnemiesKilledCount += 1;
            EvolveEveryHand(RelicEvolutionCondition.RangedEnemiesKilled, _rangedEnemiesKilledCount);
        }

        // Called by WaveManager.CompleteCurrentWave for each ordinary wave clear (Boss encounters
        // are excluded - they already offer relics of their own via OfferBossRelics).
        public void NotifyWaveCleared()
        {
            _wavesClearedCount += 1;
            EvolveEveryHand(RelicEvolutionCondition.WavesCleared, _wavesClearedCount);
        }

        // Kills and waves count for the run, so a local guest's relics evolve on P1's count.
        private void EvolveEveryHand(RelicEvolutionCondition condition, int currentCount)
        {
            ProcessEvolution(condition, currentCount);

            foreach (var hand in s_guestHands)
            {
                hand?.ProcessEvolution(condition, currentCount);
            }
        }

        private void ProcessEvolution(RelicEvolutionCondition condition, int currentCount)
        {
            var didEvolve = false;

            for (var index = 0; index < _selectedRelics.Count; index++)
            {
                var relic = _selectedRelics[index];

                if (relic == null
                    || !relic.IsEvolving
                    || relic.EvolutionCondition != condition
                    || currentCount < relic.EvolutionThreshold
                    || _evolvedRelicIds.Contains(relic.RelicId))
                {
                    continue;
                }

                _evolvedRelicIds.Add(relic.RelicId);
                didEvolve = true;
                RelicEvents.RaiseRelicGranted(new RelicGrantedEventArgs(relic, true));
            }

            if (didEvolve)
            {
                RebuildModifierSnapshot();
                StateChanged?.Invoke();
            }

            SaveEvolutionStateToRun();
        }

        private void LoadEvolutionStateFromSave()
        {
            _rangedEnemiesKilledCount = 0;
            _wavesClearedCount = 0;
            _evolvedRelicIds.Clear();

            if (SaveManager == null)
            {
                return;
            }

            var runSaveData = SaveManager.LoadRunSaveData();

            if (runSaveData == null)
            {
                return;
            }

            _rangedEnemiesKilledCount = runSaveData.RangedEnemiesKilledCount;
            _wavesClearedCount = runSaveData.WavesClearedCount;

            if (runSaveData.EvolvedRelicIds != null)
            {
                _evolvedRelicIds.AddRange(runSaveData.EvolvedRelicIds);
            }
        }

        private void SaveEvolutionStateToRun()
        {
            if (SaveManager == null)
            {
                return;
            }

            var runSaveData = SaveManager.LoadRunSaveData() ?? new RunSaveData();
            runSaveData.SetRangedEnemiesKilledCount(_rangedEnemiesKilledCount);
            runSaveData.SetWavesClearedCount(_wavesClearedCount);
            runSaveData.SetEvolvedRelicIds(_evolvedRelicIds);
            SaveManager.SaveRunSaveData(runSaveData);
        }

        private bool ContainsSelectedRelic(string relicId)
        {
            for (var index = 0; index < _selectedRelics.Count; index++)
            {
                if (_selectedRelics[index].RelicId == relicId)
                {
                    return true;
                }
            }

            return false;
        }

        private void LoadSelectedRelicsFromSave()
        {
            _selectedRelics.Clear();

            if (_relicPoolData == null || _relicPoolData.Relics == null || SaveManager == null)
            {
                return;
            }

            var runSaveData = SaveManager.LoadRunSaveData();

            if (runSaveData == null || runSaveData.SelectedRelicIds == null)
            {
                return;
            }

            for (var idIndex = 0; idIndex < runSaveData.SelectedRelicIds.Count; idIndex++)
            {
                var relicId = runSaveData.SelectedRelicIds[idIndex];

                for (var relicIndex = 0; relicIndex < _relicPoolData.Relics.Length; relicIndex++)
                {
                    var relic = _relicPoolData.Relics[relicIndex];

                    if (relic != null && relic.RelicId == relicId)
                    {
                        _selectedRelics.Add(relic);
                        break;
                    }
                }
            }

            RebuildModifierSnapshot();
        }

        private void SaveSelectedRelicsToRun()
        {
            if (SaveManager == null)
            {
                return;
            }

            var runSaveData = SaveManager.LoadRunSaveData() ?? new RunSaveData();
            var relicIds = new List<string>(_selectedRelics.Count);

            for (var index = 0; index < _selectedRelics.Count; index++)
            {
                relicIds.Add(_selectedRelics[index].RelicId);
            }

            runSaveData.SetSelectedRelicIds(relicIds);
            // Written together with the held relics, so a pick can never be saved half (RELIC_CHOICE).
            runSaveData.SetPendingRelicOfferIds(_pendingRelicOffer.ConvertAll(relic => relic.RelicId));
            SaveManager.SaveRunSaveData(runSaveData);
        }

        // Continue: the offer a quit interrupted comes back as it was, minus anything held meanwhile.
        private void LoadPendingRelicOfferFromSave()
        {
            _pendingRelicOffer.Clear();
            var runSaveData = SaveManager != null ? SaveManager.LoadRunSaveData() : null;

            if (runSaveData == null || _relicPoolData == null || _relicPoolData.Relics == null)
            {
                return;
            }

            foreach (var relicId in runSaveData.PendingRelicOfferIds)
            {
                var relic = System.Array.Find(_relicPoolData.Relics, candidate => candidate != null && candidate.RelicId == relicId);

                if (relic != null && !ContainsSelectedRelic(relicId) && !_pendingRelicOffer.Contains(relic))
                {
                    _pendingRelicOffer.Add(relic);
                }
            }
        }

        private bool IsCardAvailable(CardData card)
        {
            return card != null && MetaProgressionService.IsUnlockSatisfied(_metaProgressionService, _host != null ? _host.SaveManager : SaveManager, card.RequiredUnlockId);
        }

        private bool ContainsSelected(string cardId)
        {
            for (var index = 0; index < _selectedCards.Count; index++)
            {
                if (_selectedCards[index] != null && _selectedCards[index].CardId == cardId)
                {
                    return true;
                }
            }

            return false;
        }
    }
}