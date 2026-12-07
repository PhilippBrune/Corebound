using System.Globalization;
using Heartforge.Gameplay.Cards;
using Heartforge.UI;

namespace Heartforge.MetaProgression
{
    // What the Progression screen's details column shows for the selected row, the same on every tab
    // (PROGRESSION_SCREEN_2026-10-20, P1-1): the name, the rank, what the next rank gives ("crit
    // chance +2% -> +3%"), what the tree adds up to for that stat, and the price - green when it can
    // be paid, red with what is missing when not. Built by the controller from the same data that
    // writes the row, so the column cannot disagree with the list.
    public readonly struct ProgressionDetail
    {
        public ProgressionDetail(
            string title,
            int rank,
            int maxRank,
            string effectLabel,
            string now,
            string next,
            string totalLabel,
            string totalNow,
            string totalNext,
            int cost,
            string costUnit,
            int balance,
            bool canBuy,
            CardStat stat,
            bool hasStat)
        {
            Title = title ?? string.Empty;
            Rank = rank;
            MaxRank = maxRank;
            EffectLabel = effectLabel ?? string.Empty;
            Now = now ?? string.Empty;
            Next = next ?? string.Empty;
            TotalLabel = totalLabel ?? string.Empty;
            TotalNow = totalNow ?? string.Empty;
            TotalNext = totalNext ?? string.Empty;
            Cost = cost;
            CostUnit = costUnit ?? string.Empty;
            Balance = balance;
            CanBuy = canBuy;
            Stat = stat;
            HasStat = hasStat;
        }

        public static ProgressionDetail Info(string title)
        {
            return new ProgressionDetail(title, 0, 0, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, 0, string.Empty, 0, false, CardStat.Damage, false);
        }

        public string Title { get; }

        public int Rank { get; }

        // 0 when the row has no ranks; Ascension ring nodes are open-ended (-1).
        public int MaxRank { get; }

        public string EffectLabel { get; }

        public string Now { get; }

        public string Next { get; }

        public string TotalLabel { get; }

        public string TotalNow { get; }

        public string TotalNext { get; }

        public int Cost { get; }

        public string CostUnit { get; }

        public int Balance { get; }

        // The row can be bought: not owned, not locked, not at its last rank. A price shows only then.
        public bool CanBuy { get; }

        public CardStat Stat { get; }

        public bool HasStat { get; }

        public bool HasCost => CanBuy && Cost > 0;

        public bool IsAffordable => Balance >= Cost;

        public int Missing => Cost > Balance ? Cost - Balance : 0;

        public bool HasNext => Next.Length > 0;

        public bool HasTotal => TotalNow.Length > 0;
    }

    // How a skill tree effect reads: its words, its icon (the card stat icons, Asset 118 - one icon
    // language for cards and tree), and a total in the stat's own units. Totals are in
    // SkillModifierSnapshot terms: x1.12 for a multiplier, 0.07 for crit chance, 3 for an amount.
    public static class SkillEffectText
    {
        public static bool IsRule(SkillEffectTarget target)
        {
            return target >= SkillEffectTarget.OpeningVolleyCritical && target <= SkillEffectTarget.ExecuteDamageMultiplier;
        }

        public static string Format(SkillEffectTarget target, float total)
        {
            if (SkillModifierSnapshot.IsMultiplier(target))
            {
                return CardEffectDescriber.Percent(total);
            }

            switch (target)
            {
                case SkillEffectTarget.CriticalChance:
                case SkillEffectTarget.ClassSignaturePower:
                case SkillEffectTarget.SecondWind:
                case SkillEffectTarget.CoreContingency:
                case SkillEffectTarget.FreeFirstTowerPerStage:
                case SkillEffectTarget.EliteScrapMultiplier:
                case SkillEffectTarget.BossTowerRangeMultiplier:
                case SkillEffectTarget.ExecuteDamageMultiplier:
                    return CardEffectDescriber.Signed(total * 100f) + "%";
                case SkillEffectTarget.OpeningVolleyCritical:
                case SkillEffectTarget.FreeFirstRepairPerStage:
                case SkillEffectTarget.ClassRerollInterest:
                case SkillEffectTarget.ClassShockSeeksPoison:
                    return total > 0.0001f ? LocalizationService.Resolve("on", "an") : LocalizationService.Resolve("off", "aus");
                default:
                    return CardEffectDescriber.Signed(total);
            }
        }

        // The total with one more application of the effect, the way SkillModifierSnapshot applies it.
        public static float Next(SkillEffectData effect, float total)
        {
            return effect.Operation == CardEffectOperation.Multiply ? total * effect.Value : total + effect.Value;
        }

        // A node's own contribution at a rank, from the snapshot's starting value.
        public static float AtRank(SkillEffectData effect, int rank)
        {
            var total = SkillModifierSnapshot.IsMultiplier(effect.Target) ? 1f : 0f;

            for (var step = 0; step < rank; step++)
            {
                total = Next(effect, total);
            }

            return total;
        }

        public static string Label(SkillEffectTarget target)
        {
            switch (target)
            {
                case SkillEffectTarget.WeaponDamageMultiplier: return LocalizationService.Resolve("weapon damage", "Waffenschaden");
                case SkillEffectTarget.WeaponFireIntervalMultiplier: return LocalizationService.Resolve("fire interval", "Feuerintervall");
                case SkillEffectTarget.CriticalChance: return LocalizationService.Resolve("crit chance", "Kritchance");
                case SkillEffectTarget.CriticalDamageMultiplier: return LocalizationService.Resolve("crit damage", "Kritschaden");
                case SkillEffectTarget.PlayerMaxHealthMultiplier: return LocalizationService.Resolve("max health", "max. Leben");
                case SkillEffectTarget.PlayerMoveSpeedMultiplier: return LocalizationService.Resolve("move speed", "Bewegungstempo");
                case SkillEffectTarget.TowerDamageMultiplier: return LocalizationService.Resolve("tower damage", "Turmschaden");
                case SkillEffectTarget.TowerRangeMultiplier: return LocalizationService.Resolve("tower range", "Turmreichweite");
                case SkillEffectTarget.TowerFireIntervalMultiplier: return LocalizationService.Resolve("tower fire interval", "Turm-Feuerintervall");
                case SkillEffectTarget.CoreMaxHealthMultiplier: return LocalizationService.Resolve("Core max health", "max. Kernleben");
                case SkillEffectTarget.ScrapGainMultiplier: return LocalizationService.Resolve("Scrap gained", "erhaltener Schrott");
                case SkillEffectTarget.StartingScrap: return LocalizationService.Resolve("starting Scrap", "Start-Schrott");
                case SkillEffectTarget.WeaponSlots: return LocalizationService.Resolve("weapon slots", "Waffenplätze");
                case SkillEffectTarget.PurchaseCostMultiplier: return LocalizationService.Resolve("prices", "Preise");
                case SkillEffectTarget.CoreRepairCostMultiplier: return LocalizationService.Resolve("Core repair cost", "Kernreparatur-Kosten");
                case SkillEffectTarget.MagazineSize: return LocalizationService.Resolve("magazine", "Magazin");
                case SkillEffectTarget.ReloadTimeMultiplier: return LocalizationService.Resolve("reload time", "Nachladezeit");
                case SkillEffectTarget.ProjectileSpeedMultiplier: return LocalizationService.Resolve("projectile speed", "Projektiltempo");
                case SkillEffectTarget.IncomingDamageMultiplier: return LocalizationService.Resolve("damage taken", "erlittener Schaden");
                case SkillEffectTarget.StageStartScrap: return LocalizationService.Resolve("Scrap at stage start", "Schrott zum Stagestart");
                case SkillEffectTarget.OpeningVolleyCritical: return LocalizationService.Resolve("first volley crits", "erste Salve kritisch");
                case SkillEffectTarget.SecondWind: return LocalizationService.Resolve("second wind", "zweiter Atem");
                case SkillEffectTarget.CoreContingency: return LocalizationService.Resolve("Core contingency", "Kern-Notreserve");
                case SkillEffectTarget.FreeFirstTowerPerStage: return LocalizationService.Resolve("off the first tower", "auf den ersten Turm");
                case SkillEffectTarget.FreeFirstRepairPerStage: return LocalizationService.Resolve("free first repair", "erste Reparatur gratis");
                case SkillEffectTarget.EliteScrapMultiplier: return LocalizationService.Resolve("elite Scrap", "Elite-Schrott");
                case SkillEffectTarget.StartingRelic: return LocalizationService.Resolve("starting relics", "Start-Relikte");
                case SkillEffectTarget.BossTowerRangeMultiplier: return LocalizationService.Resolve("tower range in boss fights", "Turmreichweite im Bosskampf");
                case SkillEffectTarget.ExecuteDamageMultiplier: return LocalizationService.Resolve("damage to weakened enemies", "Schaden an geschwächten Gegnern");
                case SkillEffectTarget.PickupMagnetRange: return LocalizationService.Resolve("pickup range", "Aufsammelreichweite");
                case SkillEffectTarget.RewardRerolls: return LocalizationService.Resolve("reward rerolls", "Belohnungs-Neuwürfe");
                case SkillEffectTarget.ClassSignaturePower: return LocalizationService.Resolve("signature strength", "Signaturstärke");
                case SkillEffectTarget.ClassOverchargeCharges: return LocalizationService.Resolve("overcharges per tower", "Überladungen pro Turm");
                case SkillEffectTarget.ClassHoardThresholdReduction: return LocalizationService.Resolve("Scrap off the hoard", "Schrott weniger bis zum Hort");
                case SkillEffectTarget.ClassTetherRadius: return LocalizationService.Resolve("tether range", "Reichweite der Fessel");
                case SkillEffectTarget.ClassContagionRadius: return LocalizationService.Resolve("contagion range", "Reichweite der Ansteckung");
                case SkillEffectTarget.ClassSetBonusFocus: return LocalizationService.Resolve("copies for your largest stack", "Kopien für den größten Stapel");
                case SkillEffectTarget.ClassTowerPads: return LocalizationService.Resolve("tower pads", "Turmplätze");
                case SkillEffectTarget.ClassRerollInterest: return LocalizationService.Resolve("rerolls for Scrap", "Neuwürfe für Schrott");
                case SkillEffectTarget.ClassShockSeeksPoison: return LocalizationService.Resolve("arcs seek poison", "Bögen suchen Gift");
                default: return target.ToString();
            }
        }

        public static CardStat Stat(SkillEffectTarget target)
        {
            switch (target)
            {
                case SkillEffectTarget.WeaponFireIntervalMultiplier: return CardStat.FireRate;
                case SkillEffectTarget.CriticalChance:
                case SkillEffectTarget.OpeningVolleyCritical: return CardStat.CritChance;
                case SkillEffectTarget.CriticalDamageMultiplier: return CardStat.CritDamage;
                case SkillEffectTarget.PlayerMaxHealthMultiplier:
                case SkillEffectTarget.SecondWind: return CardStat.Health;
                case SkillEffectTarget.PlayerMoveSpeedMultiplier: return CardStat.Speed;
                case SkillEffectTarget.TowerDamageMultiplier:
                case SkillEffectTarget.TowerRangeMultiplier:
                case SkillEffectTarget.ClassTowerPads:
                case SkillEffectTarget.BossTowerRangeMultiplier: return CardStat.TowerDamage;
                case SkillEffectTarget.ClassShockSeeksPoison: return CardStat.Shock;
                case SkillEffectTarget.TowerFireIntervalMultiplier:
                case SkillEffectTarget.ClassOverchargeCharges: return CardStat.TowerFireRate;
                case SkillEffectTarget.CoreMaxHealthMultiplier:
                case SkillEffectTarget.CoreRepairCostMultiplier:
                case SkillEffectTarget.CoreContingency:
                case SkillEffectTarget.FreeFirstRepairPerStage: return CardStat.Core;
                case SkillEffectTarget.ScrapGainMultiplier:
                case SkillEffectTarget.StartingScrap:
                case SkillEffectTarget.StageStartScrap:
                case SkillEffectTarget.EliteScrapMultiplier:
                case SkillEffectTarget.PickupMagnetRange:
                case SkillEffectTarget.ClassHoardThresholdReduction: return CardStat.Scrap;
                case SkillEffectTarget.PurchaseCostMultiplier:
                case SkillEffectTarget.FreeFirstTowerPerStage:
                case SkillEffectTarget.ClassRerollInterest:
                case SkillEffectTarget.RewardRerolls: return CardStat.ShopCost;
                case SkillEffectTarget.MagazineSize:
                case SkillEffectTarget.ReloadTimeMultiplier: return CardStat.Reload;
                case SkillEffectTarget.ProjectileSpeedMultiplier:
                case SkillEffectTarget.WeaponSlots:
                case SkillEffectTarget.ClassSetBonusFocus: return CardStat.Projectiles;
                case SkillEffectTarget.IncomingDamageMultiplier: return CardStat.Shield;
                case SkillEffectTarget.StartingRelic:
                case SkillEffectTarget.ClassSignaturePower:
                case SkillEffectTarget.ClassTetherRadius:
                case SkillEffectTarget.ClassContagionRadius: return CardStat.Signature;
                default: return CardStat.Damage;
            }
        }

        public static string Number(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
