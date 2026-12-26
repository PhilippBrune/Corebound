using System;
using System.Collections.Generic;
using System.Linq;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Coop.Online;
using Heartforge.Gameplay.Enemies;
using Heartforge.Gameplay.Resources;
using Heartforge.Gameplay.Towers;
using Heartforge.Gameplay.Waves;
using UnityEngine;

namespace Heartforge.Gameplay.Cards
{
    // The pure numbers of the three cards that pay Scrap for how the team fights (0.4.4, from the retired Factory).
    public static class ScrapCardRules
    {
        public const string PrecisionAssay = "card_precision_assay";
        public const string PressureManifold = "card_pressure_manifold";
        public const string ReclaimerRig = "card_reclaimer_rig";

        public const int CritsPerPayout = 10;
        public const int CritPay = 4;
        public const int EliteCritKillPay = 8;
        public const float PulseSeconds = 12f;
        public const int PulseCap = 8;
        public const int KillsPerPayout = 2;
        public const int KillCap = 3;

        // One copy works for the whole run, so a second holder would gain nothing (CardService.CanOfferCard).
        public static bool IsScrapCard(string cardId) => cardId == PrecisionAssay || cardId == PressureManifold || cardId == ReclaimerRig;

        // Counts one event; true on every Nth, resetting the counter then.
        public static bool IsDue(ref int counter, int everyNth)
        {
            counter++;

            if (counter < everyNth)
            {
                return false;
            }

            counter = 0;
            return true;
        }

        public static int StatusCount(Func<StatusEffectType, bool> hasStatus)
        {
            return (hasStatus(StatusEffectType.Burn) ? 1 : 0) + (hasStatus(StatusEffectType.Poison) ? 1 : 0) + (hasStatus(StatusEffectType.Bleed) ? 1 : 0);
        }

        // 1 Scrap, +1 per further status.
        public static int KillPay(int statusCount) => Mathf.Clamp(statusCount, 0, KillCap);

        public static int PulsePay(int towerLevels) => Mathf.Clamp(towerLevels, 0, PulseCap);

        // One tower's weight in the pulse: its shown level (upgrades + 1), doubled at MAX.
        public static int LevelWeight(int level, int maxLevel)
        {
            return level <= 0 ? 0 : maxLevel > 0 && level >= maxLevel ? level * 2 : level;
        }
    }

    // Precision Assay, Pressure Manifold and Reclaimer Rig. Added by WaveManager.Awake. Kills and crits happen on
    // an online host only, so it pays a friend who holds the card; the pulse runs on every copy for its own wallet.
    public sealed class ScrapCardDriver : MonoBehaviour
    {
        private static int s_friendPayouts;

        private WaveManager _waves;
        private ResourceWalletService _wallet;
        private TowerService _towers;
        private CardService _cards;
        private int _crits;
        private int _statusKills;
        private float _pulseTimer = ScrapCardRules.PulseSeconds;

#if UNITY_EDITOR
        // Autopilot only: Scrap paid per card id since the run's scene woke, before the wallet's factors.
        public static readonly Dictionary<string, int> DebugPaid = new Dictionary<string, int>();
#endif

        private void Awake()
        {
            _waves = GetComponent<WaveManager>();
            _wallet = GetComponent<ResourceWalletService>();
            _towers = GetComponent<TowerService>();
            _cards = GetComponent<CardService>();
#if UNITY_EDITOR
            DebugPaid.Clear();
#endif
        }

        private void OnEnable()
        {
            CombatEvents.CombatantDied += OnCombatantDied;
            CombatEvents.DamageTaken += OnDamageTaken;
        }

        private void OnDisable()
        {
            CombatEvents.CombatantDied -= OnCombatantDied;
            CombatEvents.DamageTaken -= OnDamageTaken;
        }

        // Fights only: Scrap ticking in during an intermission read as random (playtest 2026-09-22).
        private void Update()
        {
            if (_waves == null || (_waves.State != WaveState.Combat && _waves.State != WaveState.BossCombat)
                || !CardService.AnyHandHolds(ScrapCardRules.PressureManifold))
            {
                return;
            }

            _pulseTimer -= Time.deltaTime;

            if (_pulseTimer <= 0f)
            {
                _pulseTimer = ScrapCardRules.PulseSeconds;
                PayWallet(ScrapCardRules.PressureManifold, ScrapCardRules.PulsePay(_towers != null ? _towers.SumBuiltTowerLevels() : 0));
            }
        }

        private void OnDamageTaken(DamageEventArgs eventArgs)
        {
            var context = eventArgs.DamageContext;

            if (!context.TriggersCritEffects || context.SourceType != DamageSourceType.Player || context.Amount <= 0f || eventArgs.Target == null
                || !CardService.AnyHandHolds(ScrapCardRules.PrecisionAssay)
                || (eventArgs.Target.GetComponent<EnemyRuntimeController>() == null
                    && eventArgs.Target.GetComponent<Heartforge.Gameplay.Bosses.BossRuntimeController>() == null))
            {
                return;
            }

            if (ScrapCardRules.IsDue(ref _crits, ScrapCardRules.CritsPerPayout))
            {
                PayHolder(ScrapCardRules.PrecisionAssay, ScrapCardRules.CritPay);
            }
        }

        private void OnCombatantDied(DeathEventArgs eventArgs)
        {
            var enemy = eventArgs.Victim != null ? eventArgs.Victim.GetComponent<EnemyRuntimeController>() : null;

            if (enemy == null)
            {
                return;
            }

            if (enemy.IsElite && eventArgs.DamageContext.TriggersCritEffects && CardService.AnyHandHolds(ScrapCardRules.PrecisionAssay))
            {
                PayHolder(ScrapCardRules.PrecisionAssay, ScrapCardRules.EliteCritKillPay);
            }

            var receiver = enemy.GetComponent<CombatHitReceiver>();

            if (receiver == null || !CardService.AnyHandHolds(ScrapCardRules.ReclaimerRig))
            {
                return;
            }

            var statuses = ScrapCardRules.StatusCount(receiver.HasStatus);

            // Only kills with a status count towards "every second".
            if (statuses > 0 && ScrapCardRules.IsDue(ref _statusKills, ScrapCardRules.KillsPerPayout))
            {
                PayHolder(ScrapCardRules.ReclaimerRig, ScrapCardRules.KillPay(statuses));
            }
        }

        // Online, Scrap is each player's own: a friend's card pays the friend, unless a hand on this PC holds it too.
        private void PayHolder(string cardId, int amount)
        {
            if (NetSession.IsHost && !CardService.LocalHolds(cardId) && NetTeamHands.RemoteHolder(cardId, out var clientId))
            {
                foreach (var avatar in NetAvatar.All)
                {
                    if (avatar != null && !avatar.IsOwner && avatar.OwnerClientId == clientId)
                    {
                        avatar.GrantScrapRpc(amount);
                        s_friendPayouts++;

                        if (s_friendPayouts == 1 || s_friendPayouts % 10 == 0)
                        {
                            Debug.Log("[Net] Scrap card " + cardId + ": " + amount + " Scrap to client " + clientId + " (payout " + s_friendPayouts + ")");
                        }

                        return;
                    }
                }
            }

            PayWallet(cardId, amount);
        }

        private void PayWallet(string cardId, int amount)
        {
            if (amount <= 0 || _wallet == null)
            {
                return;
            }

            var gained = _wallet.AddReward(amount);
#if UNITY_EDITOR
            DebugPaid.TryGetValue(cardId, out var paid);
            DebugPaid[cardId] = paid + amount;
#endif

            // Nothing arrived while the wallet's carry fills up: no "+0" in the feed.
            if (gained > 0)
            {
                var card = _cards != null ? _cards.PoolCards.FirstOrDefault(candidate => candidate != null && candidate.CardId == cardId) : null;
                Heartforge.UI.Gameplay.HudPayoutFeed.Report(card != null ? card.DisplayName : string.Empty, gained);
            }
        }
    }
}
