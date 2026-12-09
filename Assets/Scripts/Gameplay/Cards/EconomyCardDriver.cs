using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Coop.Online;
using Heartforge.Gameplay.Enemies;
using Heartforge.Gameplay.Resources;
using Heartforge.Gameplay.Waves;
using UnityEngine;

namespace Heartforge.Gameplay.Cards
{
    // Slice 17 P6 (STATUS_ECONOMY_FACTORY_CARDS_2026-12-07): the pure numbers of the economy cards.
    public static class EconomyCardRules
    {
        // Owner 2026-12-08: War Chest gives at most +20 % weapon damage, whatever the Scrap or copies.
        public const float WarChestCap = 0.20f;

        // Reinvestment: Scrap spent on towers (builds and upgrades, minus refunds) since the last wave end.
        public static int TowerSpendSinceRefund;

        // War Chest: weapon damage per full 100 Scrap held, capped.
        public static float WarChest(int heldScrap, float perHundred)
        {
            return perHundred <= 0f || heldScrap < 100 ? 0f : Mathf.Min(WarChestCap, perHundred * (heldScrap / 100));
        }

        // Reinvestment: the share of the tower spending that comes back, rounded to whole Scrap.
        public static int Refund(int spent, float share)
        {
            return spent <= 0 || share <= 0f ? 0 : Mathf.RoundToInt(spent * share);
        }
    }

    // Slice 17 P6: War Chest, Salvage Rights and Reinvestment. Added by WaveManager.Awake. Online (P8b)
    // Scrap is each player's own, so each card pays its holder: War Chest and Reinvestment on the
    // holder's copy, Salvage Rights from the host, which alone sees an elite die.
    public sealed class EconomyCardDriver : MonoBehaviour
    {
        private ResourceWalletService _wallet;

#if UNITY_EDITOR
        public static int DebugEliteCaches;
        public static int DebugRefunds;
        public static int DebugRefundScrap;
#endif

        private ResourceWalletService Wallet => _wallet != null ? _wallet : (_wallet = FindFirstObjectByType<ResourceWalletService>());

        // The host's enemies are the only real ones: a friend's copy never sees an elite die.
        private static bool SeesElites => !NetSession.IsRunning || NetSession.IsHost;

        private void Awake()
        {
            EconomyCardRules.TowerSpendSinceRefund = 0;
#if UNITY_EDITOR
            DebugEliteCaches = 0;
            DebugRefunds = 0;
            DebugRefundScrap = 0;
#endif
        }

        private void OnEnable()
        {
            WaveEvents.WaveStarted += OnWaveStarted;
            WaveEvents.WaveCompleted += OnWaveCompleted;
            CombatEvents.CombatantDied += OnCombatantDied;
        }

        private void OnDisable()
        {
            WaveEvents.WaveStarted -= OnWaveStarted;
            WaveEvents.WaveCompleted -= OnWaveCompleted;
            CombatEvents.CombatantDied -= OnCombatantDied;
        }

        // War Chest is fixed for the wave: the Scrap held as it starts sets every local hand's bonus.
        private void OnWaveStarted(WaveProgressEventArgs eventArgs)
        {
            var held = Wallet != null ? Wallet.CurrentAmount : 0;
            SetWarChest(CardService.PrimaryHand, held);

            foreach (var hand in CardService.GuestHands)
            {
                SetWarChest(hand, held);
            }
        }

        private static void SetWarChest(CardService hand, int held)
        {
            if (hand != null)
            {
                hand.WarChestBonus = EconomyCardRules.WarChest(held, hand.Total(CardEffectTarget.WarChestPerHundred));
            }
        }

        // Salvage Rights: an elite's death pays its cache, scaled like any Scrap reward - this PC's hands
        // into its wallet, each online friend's into theirs.
        private void OnCombatantDied(DeathEventArgs eventArgs)
        {
            if (!SeesElites || CardService.TeamSum(CardEffectTarget.EliteScrapCache) <= 0f || eventArgs.Victim == null)
            {
                return;
            }

            var enemy = eventArgs.Victim.GetComponent<EnemyRuntimeController>();

            if (enemy == null || !enemy.IsElite)
            {
                return;
            }

            var cache = Mathf.RoundToInt(CardService.LocalSum(CardEffectTarget.EliteScrapCache));

            if (cache > 0 && Wallet != null)
            {
                Wallet.AddReward(cache);
            }

            foreach (var avatar in NetAvatar.All)
            {
                var friendCache = avatar != null && !avatar.IsOwner ? Mathf.RoundToInt(NetTeamHands.For(avatar.OwnerClientId, CardEffectTarget.EliteScrapCache)) : 0;

                if (friendCache > 0)
                {
                    avatar.GrantScrapRpc(friendCache);
                    Debug.Log("[Net] Salvage Rights: " + friendCache + " Scrap to client " + avatar.OwnerClientId);
                }
            }
#if UNITY_EDITOR
            DebugEliteCaches++;
#endif
        }

        // Reinvestment: a share of the tower spending since the last wave end comes back. Online every
        // copy counts and refunds its own player's spending (a friend's build is paid on its copy).
        // shortcut: a pending refund is lost on Continue (the spend is not saved), save it if players notice.
        private void OnWaveCompleted(WaveProgressEventArgs eventArgs)
        {
            var refund = EconomyCardRules.Refund(EconomyCardRules.TowerSpendSinceRefund, CardService.LocalSum(CardEffectTarget.TowerSpendRefund));
            EconomyCardRules.TowerSpendSinceRefund = 0;

            if (refund <= 0 || Wallet == null)
            {
                return;
            }

            Wallet.AddFlat(refund);
#if UNITY_EDITOR
            DebugRefunds++;
            DebugRefundScrap += refund;
#endif
        }
    }
}
