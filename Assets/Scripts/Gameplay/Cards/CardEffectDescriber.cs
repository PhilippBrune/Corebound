using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Corebound.Gameplay.Weapons;
using Corebound.UI;
using UnityEngine;

namespace Corebound.Gameplay.Cards
{
    // Docs/AI/Reward_Screen.md: the reward footer is "Explanation of the Card with % values". Card
    // descriptions are authored prose ("a solid Tower damage increase"), so the numbers are built
    // from the effect data itself - which also means they can never disagree with what the card
    // actually does.
    //
    // REWARD_SHOP_READABILITY_2026-10-19, build step 1: each effect is now a CardEffectLine, so the
    // card face can show "+15%" over "weapon damage" from the same data. Describe() joins the
    // lines' sentences exactly as it always joined its parts, so the footer, Records and the
    // autopilot's card log read the same as before.
    public static class CardEffectDescriber
    {
        private const string Separator = "  ·  ";

        public static string Describe(CardData card)
        {
            return Join(DescribeLines(card));
        }

        public static string DescribeWeapon(WeaponData weapon)
        {
            return Join(DescribeWeaponLines(weapon, 0));
        }

        public static List<CardEffectLine> DescribeLines(CardData card)
        {
            return DescribeLines(card, 0);
        }

        // weaponTier only matters for a weapon card: the tier its copy arrives at (the offered
        // rarity), which scales damage and fire interval (WeaponTierRules).
        public static List<CardEffectLine> DescribeLines(CardData card, int weaponTier)
        {
            var lines = new List<CardEffectLine>(4);

            if (card == null)
            {
                return lines;
            }

            if (card.IsWeaponCard)
            {
                return DescribeWeaponLines(card.GrantedWeapon, weaponTier);
            }

            var effects = card.Effects;

            if (effects != null)
            {
                for (var index = 0; index < effects.Length; index++)
                {
                    if (effects[index] != null)
                    {
                        lines.Add(DescribeCardEffect(effects[index]));
                    }
                }
            }

            var modifiers = card.WeaponModifiers;

            if (modifiers != null)
            {
                for (var index = 0; index < modifiers.Length; index++)
                {
                    if (modifiers[index] != null)
                    {
                        AddIfDescribed(lines, DescribeWeaponModifier(modifiers[index]));
                    }
                }
            }

            return lines;
        }

        public static List<CardEffectLine> DescribeWeaponLines(WeaponData weapon, int tier)
        {
            var lines = new List<CardEffectLine>(5);

            if (weapon == null)
            {
                return lines;
            }

            var damage = (weapon.DamageProfile != null ? weapon.DamageProfile.BaseDamage : 1f) * WeaponTierRules.DamageMultiplier(tier);
            var pattern = weapon.AttackPattern;
            var count = pattern != null ? pattern.ProjectileCount : 1;
            lines.Add(new CardEffectLine(
                CardStat.Damage,
                Number(damage) + (count > 1 ? " ×" + count : string.Empty),
                LocalizationService.Resolve("Damage", "Schaden"),
                CardEffectPolarity.Neutral,
                LocalizationService.Resolve("Damage ", "Schaden ") + Number(damage),
                CardEffectKey.None,
                damage));

            if (pattern != null)
            {
                var interval = pattern.FireIntervalSeconds * WeaponTierRules.FireIntervalMultiplier(tier);
                lines.Add(new CardEffectLine(
                    CardStat.FireRate,
                    Number(interval) + " s",
                    LocalizationService.Resolve("Fire interval", "Feuerintervall"),
                    CardEffectPolarity.Neutral,
                    (count > 1 ? count + "x " : string.Empty) + LocalizationService.Resolve("every ", "alle ") + Number(interval) + " s",
                    CardEffectKey.None,
                    interval));

                if (pattern.MagazineSize > 0)
                {
                    lines.Add(new CardEffectLine(
                        CardStat.Reload,
                        pattern.MagazineSize + " / " + Number(pattern.ReloadSeconds) + " s",
                        LocalizationService.Resolve("Magazine / reload", "Magazin / Nachladen"),
                        CardEffectPolarity.Neutral,
                        pattern.MagazineSize + LocalizationService.Resolve(" rounds, ", " Schuss, ") + Number(pattern.ReloadSeconds) + LocalizationService.Resolve(" s reload", " s Nachladen"),
                        CardEffectKey.None,
                        pattern.MagazineSize));
                }
            }

            if (weapon.Projectile != null && weapon.Projectile.PierceCount > 0)
            {
                lines.Add(new CardEffectLine(
                    CardStat.Pierce,
                    weapon.Projectile.PierceCount.ToString(CultureInfo.InvariantCulture),
                    LocalizationService.Resolve("Pierce", "Durchschlag"),
                    CardEffectPolarity.Neutral,
                    LocalizationService.Resolve("pierces ", "durchdringt ") + weapon.Projectile.PierceCount,
                    CardEffectKey.None,
                    weapon.Projectile.PierceCount));
            }

            if (weapon.DamageProfile != null && weapon.DamageProfile.ApplyStatusEffect)
            {
                var freezes = weapon.DamageProfile.StatusEffectType == Combat.StatusEffectType.Freeze;
                lines.Add(new CardEffectLine(
                    freezes ? CardStat.Freeze : CardStat.Burn,
                    LocalizationService.Resolve("yes", "ja"),
                    freezes ? LocalizationService.Resolve("Freeze on hit", "Friert bei Treffer") : LocalizationService.Resolve("Burn on hit", "Brennt bei Treffer"),
                    CardEffectPolarity.Neutral,
                    freezes ? LocalizationService.Resolve("freezes", "friert ein") : LocalizationService.Resolve("burns", "verbrennt"),
                    CardEffectKey.None,
                    1f));
            }

            var innate = weapon.InnateEffects;

            if (innate != null)
            {
                for (var index = 0; index < innate.Length; index++)
                {
                    AddIfDescribed(lines, DescribeWeaponTargetLine(innate[index].Target, innate[index].Value, string.Empty));
                }
            }

            return lines;
        }

        // The same line for a total instead of one card's amount - "+24%" for two +12% crit cards -
        // so a before/after preview reads in exactly the card's own units (CardBuildPreview).
        public static CardEffectLine DescribeTotal(CardEffectKey key, float total)
        {
            switch (key.Kind)
            {
                case CardEffectKey.CardEffectKind:
                    // A multiplier target's total is a multiplier even when single cards add to it.
                    var target = (CardEffectTarget)key.Target;
                    var multiplier = key.Combine == CardEffectCombine.Multiply || CardEffectKey.IsMultiplierTarget(target);
                    return DescribeCardEffect(target, multiplier ? CardEffectOperation.Multiply : CardEffectOperation.Add, total);
                case CardEffectKey.WeaponModifierKind:
                    return DescribeWeaponTargetLine((WeaponModifierTarget)key.Target, total, key.RequiredWeaponId);
                default:
                    return default;
            }
        }

        private static CardEffectLine DescribeCardEffect(CardEffectData effect)
        {
            return DescribeCardEffect(effect.Target, effect.Operation, effect.Value);
        }

        private static CardEffectLine DescribeCardEffect(CardEffectTarget target, CardEffectOperation operation, float amount)
        {
            var key = CardEffectKey.ForCardEffect(target, operation);

            // The NEW_CARD_MECHANICS targets are mechanics, not stat multipliers, so "+0.5 HealPerKill"
            // would be the honest-but-useless fallback; each gets a sentence with its real numbers.
            if (TryDescribeMechanic(target, amount, key, out var mechanic))
            {
                return mechanic;
            }

            var label = CardTargetLabel(target);
            var value = operation == CardEffectOperation.Add ? Signed(amount) : Percent(amount);
            var polarity = operation == CardEffectOperation.Add
                ? SignPolarity(amount, false)
                : MultiplierPolarity(amount, LowerIsBetter(target));
            return new CardEffectLine(CardTargetStat(target), value, label, polarity, value + " " + label, key, amount);
        }

        private static bool TryDescribeMechanic(CardEffectTarget target, float value, CardEffectKey key, out CardEffectLine line)
        {

            switch (target)
            {
                case CardEffectTarget.PoisonSpreadRadius:
                    line = new CardEffectLine(CardStat.Poison, Number(value), LocalizationService.Resolve("poison spread on death", "Giftsprung beim Tod"), CardEffectPolarity.Gain,
                        LocalizationService.Resolve("Poison spreads on death (", "Gift springt beim Tod über (") + Number(value) + LocalizationService.Resolve(" units)", " Einheiten)"), key, value);
                    return true;
                case CardEffectTarget.HealOnWaveClear:
                    line = new CardEffectLine(CardStat.Health, Signed(value * 100f) + "%", LocalizationService.Resolve("health per wave clear", "Leben pro Welle"), SignPolarity(value, false),
                        Signed(value * 100f) + LocalizationService.Resolve("% health per wave clear", " % Leben pro geschaffter Welle"), key, value);
                    return true;
                case CardEffectTarget.HealPerKill:
                    line = new CardEffectLine(CardStat.Health, Signed(value), LocalizationService.Resolve("health per kill", "Leben pro Kill"), SignPolarity(value, false),
                        Signed(value) + LocalizationService.Resolve(" health per kill (", " Leben pro Kill (") + Combat.PlayerSupportRules.HealPerKillCapPerWave + LocalizationService.Resolve(" per wave)", " pro Welle)"), key, value);
                    return true;
                case CardEffectTarget.ShieldStacks:
                    line = new CardEffectLine(CardStat.Shield, Signed(value), LocalizationService.Resolve("shield charge", "Schildladung"), SignPolarity(value, false),
                        LocalizationService.Resolve("shield blocks one hit (", "Schild blockt einen Treffer (") + Number(Combat.PlayerSupportRules.ShieldRechargeSeconds) + LocalizationService.Resolve(" s recharge)", " s Aufladung)"), key, value);
                    return true;
                case CardEffectTarget.TowerAuraFireRate:
                    line = new CardEffectLine(CardStat.TowerFireRate, Signed(value * 100f) + "%", LocalizationService.Resolve("fire rate, towers near you", "Feuerrate naher Türme"), SignPolarity(value, false),
                        Signed(value * 100f) + LocalizationService.Resolve("% fire rate for towers within ", " % Feuerrate für Türme im Umkreis von ") + Number(Combat.PlayerSupportRules.TowerAuraRadius), key, value);
                    return true;
                case CardEffectTarget.CoreIntermissionRegen:
                    line = new CardEffectLine(CardStat.Core, Number(value * 100f) + "%/s", LocalizationService.Resolve("Core regen between waves", "Kernregeneration in Pausen"), CardEffectPolarity.Gain,
                        LocalizationService.Resolve("Core regenerates ", "Kern regeneriert ") + Number(value * 100f) + LocalizationService.Resolve("%/s in an intermission", " %/s in der Zwischenphase"), key, value);
                    return true;
                case CardEffectTarget.CoreDamageTakenMultiplier:
                    line = new CardEffectLine(CardStat.Core, Percent(value), LocalizationService.Resolve("Core damage taken", "erlittener Kernschaden"), MultiplierPolarity(value, true),
                        Percent(value) + LocalizationService.Resolve(" Core damage taken", " erlittener Kernschaden"), key, value);
                    return true;
                case CardEffectTarget.SentryDrones:
                    line = new CardEffectLine(CardStat.Drone, Signed(value), LocalizationService.Resolve("sentry drone", "Wächterdrohne"), SignPolarity(value, false),
                        Signed(value) + LocalizationService.Resolve(" sentry drone (", " Wächterdrohne (") + Number(Combat.PlayerSupportRules.DroneDamageFraction * 100f) + LocalizationService.Resolve("% of primary damage)", " % des Primärschadens)"), key, value);
                    return true;

                // The class cards (CHARACTER_CLASSES_2026-09-30) push the class's own signature.
                case CardEffectTarget.ClassSignaturePower:
                    line = new CardEffectLine(CardStat.Signature, Signed(value * 100f) + "%", LocalizationService.Resolve("signature strength", "Signaturstärke"), SignPolarity(value, false),
                        Signed(value * 100f) + LocalizationService.Resolve("% signature strength", " % Signaturstärke"), key, value);
                    return true;
                case CardEffectTarget.ClassOverchargeCharges:
                    line = new CardEffectLine(CardStat.Signature, Signed(value), LocalizationService.Resolve("overcharge per tower", "Überladung pro Turm"), SignPolarity(value, false),
                        Signed(value) + LocalizationService.Resolve(" overcharge per tower per wave", " Überladung pro Turm und Welle"), key, value);
                    return true;
                case CardEffectTarget.ClassHoardThresholdReduction:
                    line = new CardEffectLine(CardStat.Scrap, "-" + Number(value), LocalizationService.Resolve("Scrap until hoard", "Schrott bis zum Hort"), CardEffectPolarity.Gain,
                        LocalizationService.Resolve("hoard starts ", "Hort beginnt ") + Number(value) + LocalizationService.Resolve(" Scrap earlier", " Schrott früher"), key, value);
                    return true;
                case CardEffectTarget.ClassTetherRadius:
                    line = new CardEffectLine(CardStat.Signature, Signed(value), LocalizationService.Resolve("tether range", "Reichweite der Fessel"), SignPolarity(value, false),
                        Signed(value) + LocalizationService.Resolve(" tether range", " Reichweite der Fessel"), key, value);
                    return true;
                case CardEffectTarget.ClassContagionRadius:
                    line = new CardEffectLine(CardStat.Signature, Signed(value), LocalizationService.Resolve("contagion range", "Reichweite der Ansteckung"), SignPolarity(value, false),
                        Signed(value) + LocalizationService.Resolve(" contagion range", " Reichweite der Ansteckung"), key, value);
                    return true;
                case CardEffectTarget.ClassSetBonusFocus:
                    line = new CardEffectLine(CardStat.Signature, Signed(value), LocalizationService.Resolve("copy for your largest stack", "Kopie für deinen größten Stapel"), SignPolarity(value, false),
                        Signed(value) + LocalizationService.Resolve(" copy counted for your largest stack", " gezählte Kopie für deinen größten Stapel"), key, value);
                    return true;
                default:
                    line = default;
                    return false;
            }
        }

        private static CardEffectLine DescribeWeaponModifier(WeaponModifierData modifier)
        {
            return DescribeWeaponTargetLine(modifier.Target, modifier.Value, modifier.RequiredWeaponId);
        }

        public static string DescribeWeaponTarget(WeaponModifierTarget target, float value)
        {
            return DescribeWeaponTargetLine(target, value, string.Empty).Sentence;
        }

        private static CardEffectLine DescribeWeaponTargetLine(WeaponModifierTarget target, float value, string requiredWeaponId)
        {
            var line = DescribeWeaponTargetCore(target, value, CardEffectKey.ForWeaponModifier(target, requiredWeaponId));

            if (line.Sentence.Length == 0 || string.IsNullOrWhiteSpace(requiredWeaponId))
            {
                return line;
            }

            var only = " (" + requiredWeaponId.Replace("weapon_", string.Empty) + LocalizationService.Resolve(" only)", " nur)");
            return new CardEffectLine(line.Stat, line.Value, line.Label + only, line.Polarity, line.Sentence + only, line.Key, line.Amount);
        }

        private static CardEffectLine DescribeWeaponTargetCore(WeaponModifierTarget target, float value, CardEffectKey key)
        {
            switch (target)
            {
                case WeaponModifierTarget.DamageMultiplier:
                    return PercentLine(CardStat.Damage, value, LocalizationService.Resolve("weapon damage", "Waffenschaden"), false, key);
                case WeaponModifierTarget.FireIntervalMultiplier:
                    return PercentLine(CardStat.FireRate, value, LocalizationService.Resolve("fire interval", "Feuerintervall"), true, key);
                case WeaponModifierTarget.ProjectileSpeedMultiplier:
                    return PercentLine(CardStat.Projectiles, value, LocalizationService.Resolve("projectile speed", "Projektiltempo"), false, key);
                case WeaponModifierTarget.CriticalChance:
                    return new CardEffectLine(CardStat.CritChance, Signed(value * 100f) + "%", LocalizationService.Resolve("crit chance", "Kritchance"), SignPolarity(value, false),
                        Signed(value * 100f) + LocalizationService.Resolve("% crit chance", " % Kritchance"), key, value);
                case WeaponModifierTarget.CriticalDamageMultiplier:
                    return PercentLine(CardStat.CritDamage, value, LocalizationService.Resolve("crit damage", "Kritschaden"), false, key);
                case WeaponModifierTarget.AdditionalProjectiles:
                    return SignedLine(CardStat.Projectiles, value, LocalizationService.Resolve("projectiles", "Projektile"), key);
                case WeaponModifierTarget.StatusEffectChance:
                    return new CardEffectLine(CardStat.Status, Signed(value * 100f) + "%", LocalizationService.Resolve("status chance", "Statuschance"), SignPolarity(value, false),
                        Signed(value * 100f) + LocalizationService.Resolve("% status chance", " % Statuschance"), key, value);
                case WeaponModifierTarget.AdditionalPierce:
                    return SignedLine(CardStat.Pierce, value, LocalizationService.Resolve("pierce", "Durchschlag"), key);
                case WeaponModifierTarget.CriticalEveryNthShot:
                    var nth = Mathf.RoundToInt(value);
                    return new CardEffectLine(CardStat.CritChance, nth + LocalizationService.Resolve("th", "."), LocalizationService.Resolve("shot always crits", "Schuss immer kritisch"), CardEffectPolarity.Gain,
                        LocalizationService.Resolve("every ", "jeder ") + nth + LocalizationService.Resolve("th shot crits", ". Schuss kritisch"), key, value);
                case WeaponModifierTarget.FullRing:
                    return TextLine(CardStat.Projectiles, LocalizationService.Resolve("fires a full ring", "feuert einen vollen Ring"), key, value);
                case WeaponModifierTarget.ExplodeOnExpire:
                    return TextLine(CardStat.Damage, LocalizationService.Resolve("misses explode", "Fehlschüsse explodieren"), key, value);
                case WeaponModifierTarget.ExplodeOnImpact:
                    return TextLine(CardStat.Damage, LocalizationService.Resolve("hits burst for splash", "Treffer zerplatzen mit Flächenschaden"), key, value);
                case WeaponModifierTarget.SlowOnHit:
                    return TextLine(CardStat.Freeze, LocalizationService.Resolve("slows on hit", "verlangsamt bei Treffer"), key, value);
                case WeaponModifierTarget.HeldDamageRamp:
                    return new CardEffectLine(CardStat.Damage, Signed(value * 100f) + "%", LocalizationService.Resolve("damage per second held", "Schaden pro Sekunde Dauerfeuer"), SignPolarity(value, false),
                        Signed(value * 100f) + LocalizationService.Resolve("% damage per second held", " % Schaden pro Sekunde Dauerfeuer"), key, value);
                case WeaponModifierTarget.SpreadAngleMultiplier:
                    // Wider spread is neither better nor worse - it trades focus for coverage - so
                    // the face says which way it goes instead of a coloured percentage.
                    return new CardEffectLine(CardStat.Projectiles,
                        value >= 1f ? LocalizationService.Resolve("wider", "breiter") : LocalizationService.Resolve("narrower", "enger"),
                        LocalizationService.Resolve("spread", "Streuung"), CardEffectPolarity.Neutral,
                        Percent(value) + LocalizationService.Resolve(" spread", " Streuung"), key, value);
                case WeaponModifierTarget.MagazineBonus:
                    return SignedLine(CardStat.Reload, value, LocalizationService.Resolve("magazine", "Magazin"), key);
                case WeaponModifierTarget.ReloadTimeMultiplier:
                    return PercentLine(CardStat.Reload, value, LocalizationService.Resolve("reload time", "Nachladezeit"), true, key);
                case WeaponModifierTarget.PoisonChance:
                    return new CardEffectLine(CardStat.Poison, Signed(value * 100f) + "%", LocalizationService.Resolve("poison chance", "Giftchance"), SignPolarity(value, false),
                        Signed(value * 100f) + LocalizationService.Resolve("% poison chance", " % Giftchance"), key, value);
                case WeaponModifierTarget.ShockChance:
                    return new CardEffectLine(CardStat.Shock, Signed(value * 100f) + "%", LocalizationService.Resolve("chance to arc", "Chance überzuspringen"), SignPolarity(value, false),
                        Signed(value * 100f) + LocalizationService.Resolve("% chance to arc to ", " % Chance, auf ")
                        + Combat.RunCombatEffects.ShockTargets + LocalizationService.Resolve(" enemies", " Gegner überzuspringen"), key, value);
                case WeaponModifierTarget.VulnerableOnHit:
                    // Every copy adds the same bonus (CombatHitEffects: per copy x copies), so a
                    // total of two copies reads +30%, not the per-copy constant again.
                    var bonus = Number(Combat.RunCombatEffects.VulnerableBonusPerCopy * 100f);
                    var total = Number(Combat.RunCombatEffects.VulnerableBonusPerCopy * 100f * Mathf.Max(0f, value));
                    return new CardEffectLine(CardStat.CritDamage, "+" + total + "%", LocalizationService.Resolve("damage to marked", "Schaden an Markierten"), CardEffectPolarity.Gain,
                        LocalizationService.Resolve("hits mark: +", "Treffer markieren: +") + bonus
                        + LocalizationService.Resolve("% damage taken for ", " % erlittener Schaden für ") + Number(Combat.RunCombatEffects.VulnerableSeconds) + " s", key, value);
                default:
                    return default;
            }
        }

        private static CardEffectLine PercentLine(CardStat stat, float multiplier, string label, bool lowerIsBetter, CardEffectKey key)
        {
            var value = Percent(multiplier);
            return new CardEffectLine(stat, value, label, MultiplierPolarity(multiplier, lowerIsBetter), value + " " + label, key, multiplier);
        }

        private static CardEffectLine SignedLine(CardStat stat, float amount, string label, CardEffectKey key)
        {
            var value = Signed(amount);
            return new CardEffectLine(stat, value, label, SignPolarity(amount, false), value + " " + label, key, amount);
        }

        private static CardEffectLine TextLine(CardStat stat, string sentence, CardEffectKey key, float amount)
        {
            return new CardEffectLine(stat, string.Empty, sentence, CardEffectPolarity.Gain, sentence, key, amount);
        }

        private static string CardTargetLabel(CardEffectTarget target)
        {
            switch (target)
            {
                case CardEffectTarget.WeaponDamageMultiplier:
                    return LocalizationService.Resolve("weapon damage", "Waffenschaden");
                case CardEffectTarget.WeaponFireIntervalMultiplier:
                    return LocalizationService.Resolve("fire interval", "Feuerintervall");
                case CardEffectTarget.ResourceGainMultiplier:
                    return LocalizationService.Resolve("Scrap gained", "erhaltener Schrott");
                case CardEffectTarget.TowerDamageMultiplier:
                    return LocalizationService.Resolve("tower damage", "Turmschaden");
                case CardEffectTarget.IncomingDamageTakenMultiplier:
                    return LocalizationService.Resolve("damage taken", "erlittener Schaden");
                case CardEffectTarget.ProjectileSpeedMultiplier:
                    return LocalizationService.Resolve("projectile speed", "Projektiltempo");
                case CardEffectTarget.PlayerMovementSpeedMultiplier:
                    return LocalizationService.Resolve("move speed", "Bewegungstempo");
                case CardEffectTarget.PurchaseCostMultiplier:
                    return LocalizationService.Resolve("prices", "Preise");
                default:
                    return target.ToString();
            }
        }

        private static CardStat CardTargetStat(CardEffectTarget target)
        {
            switch (target)
            {
                case CardEffectTarget.WeaponFireIntervalMultiplier:
                    return CardStat.FireRate;
                case CardEffectTarget.ResourceGainMultiplier:
                    return CardStat.Scrap;
                case CardEffectTarget.TowerDamageMultiplier:
                    return CardStat.TowerDamage;
                case CardEffectTarget.IncomingDamageTakenMultiplier:
                    return CardStat.Health;
                case CardEffectTarget.ProjectileSpeedMultiplier:
                    return CardStat.Projectiles;
                case CardEffectTarget.PlayerMovementSpeedMultiplier:
                    return CardStat.Speed;
                case CardEffectTarget.PurchaseCostMultiplier:
                    return CardStat.ShopCost;
                default:
                    return CardStat.Damage;
            }
        }

        // For these a smaller number is the better one, so x0.93 is a gain and x1.1 a cost.
        private static bool LowerIsBetter(CardEffectTarget target)
        {
            return target == CardEffectTarget.WeaponFireIntervalMultiplier
                || target == CardEffectTarget.IncomingDamageTakenMultiplier
                || target == CardEffectTarget.PurchaseCostMultiplier
                || target == CardEffectTarget.CoreDamageTakenMultiplier;
        }

        private static CardEffectPolarity MultiplierPolarity(float multiplier, bool lowerIsBetter)
        {
            return SignPolarity(multiplier - 1f, lowerIsBetter);
        }

        private static CardEffectPolarity SignPolarity(float change, bool lowerIsBetter)
        {
            if (Mathf.Abs(change) < 0.0001f)
            {
                return CardEffectPolarity.Neutral;
            }

            return (change > 0f) != lowerIsBetter ? CardEffectPolarity.Gain : CardEffectPolarity.Cost;
        }

        // x1.15 -> "+15%", x0.85 -> "-15%". Whether lower is better (interval, damage taken, prices)
        // is left to the label; the sign is the literal change to the number.
        public static string Percent(float multiplier)
        {
            return Signed((multiplier - 1f) * 100f) + "%";
        }

        public static string Signed(float value)
        {
            var rounded = Mathf.Round(value * 10f) / 10f;
            return (rounded >= 0f ? "+" : "-") + Mathf.Abs(rounded).ToString("0.#", CultureInfo.InvariantCulture);
        }

        public static string Number(float value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static void AddIfDescribed(List<CardEffectLine> lines, CardEffectLine line)
        {
            if (line.Sentence.Length > 0)
            {
                lines.Add(line);
            }
        }

        private static string Join(List<CardEffectLine> lines)
        {
            var builder = new StringBuilder(96);

            for (var index = 0; index < lines.Count; index++)
            {
                if (builder.Length > 0)
                {
                    builder.Append(Separator);
                }

                builder.Append(lines[index].Sentence);
            }

            return builder.ToString();
        }
    }
}
