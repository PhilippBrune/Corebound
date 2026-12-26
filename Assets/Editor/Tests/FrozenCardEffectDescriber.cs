using System.Globalization;
using System.Text;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Weapons;
using Heartforge.UI;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // A frozen copy of CardEffectDescriber as it was before the card faces (commit 6c9affc7,
    // 2026-10-20). The structured describer must reproduce its text exactly, for every card asset
    // and in both languages: the footer, Records and the autopilot's card log read it.
    internal static class FrozenCardEffectDescriber
    {
        private const string Separator = "  ·  ";

        public static string Describe(CardData card)
        {
            if (card == null)
            {
                return string.Empty;
            }

            if (card.IsWeaponCard)
            {
                return DescribeWeapon(card.GrantedWeapon);
            }

            var builder = new StringBuilder(96);
            var effects = card.Effects;
            // Added 2026-12-25 (0.4.2 D2): a per-card legendary names what it counts after each effect.
            var perCard = card.ScalesPerCard
                ? " " + CardEffectDescriber.PerCardPhrase(card) + LocalizationService.Resolve(" (up to ", " (höchstens ") + card.PerCardCap + ")"
                : string.Empty;

            if (effects != null)
            {
                for (var index = 0; index < effects.Length; index++)
                {
                    if (effects[index] != null)
                    {
                        Append(builder, DescribeCardEffect(effects[index]) + perCard);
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
                        Append(builder, DescribeWeaponModifier(modifiers[index]) + perCard);
                    }
                }
            }

            // Added 2026-12-26 (0.4.4): a Scrap card's own short line.
            if (!string.IsNullOrEmpty(card.ShortLine))
            {
                Append(builder, card.ShortLine);
            }

            return builder.ToString();
        }

        public static string DescribeWeapon(WeaponData weapon)
        {
            if (weapon == null)
            {
                return string.Empty;
            }

            var builder = new StringBuilder(96);
            var damage = weapon.DamageProfile != null ? weapon.DamageProfile.BaseDamage : 1f;
            var pattern = weapon.AttackPattern;
            Append(builder, LocalizationService.Resolve("Damage ", "Schaden ") + Number(damage));

            if (pattern != null)
            {
                Append(builder, (pattern.ProjectileCount > 1 ? pattern.ProjectileCount + "x " : string.Empty)
                    + LocalizationService.Resolve("every ", "alle ") + Number(pattern.FireIntervalSeconds) + " s");

                if (pattern.MagazineSize > 0)
                {
                    Append(builder, pattern.MagazineSize + LocalizationService.Resolve(" rounds, ", " Schuss, ") + Number(pattern.ReloadSeconds) + LocalizationService.Resolve(" s reload", " s Nachladen"));
                }
            }

            if (weapon.Projectile != null && weapon.Projectile.PierceCount > 0)
            {
                Append(builder, LocalizationService.Resolve("pierces ", "durchdringt ") + weapon.Projectile.PierceCount);
            }

            if (weapon.DamageProfile != null && weapon.DamageProfile.ApplyStatusEffect)
            {
                Append(builder, weapon.DamageProfile.StatusEffectType == Heartforge.Gameplay.Combat.StatusEffectType.Freeze
                    ? LocalizationService.Resolve("freezes (frozen enemies take crits and crit effects twice as often)", "friert ein (eingefrorene Gegner erleiden Krits und Krit-Effekte doppelt so oft)")
                    : LocalizationService.Resolve("burns (burning enemies take +15 % damage)", "verbrennt (brennende Gegner nehmen +15 % Schaden)"));
            }

            var innate = weapon.InnateEffects;

            if (innate != null)
            {
                for (var index = 0; index < innate.Length; index++)
                {
                    Append(builder, DescribeWeaponTarget(innate[index].Target, innate[index].Value));
                }
            }

            return builder.ToString();
        }

        private static string DescribeCardEffect(CardEffectData effect)
        {
            // The NEW_CARD_MECHANICS targets are mechanics, not stat multipliers, so "+0.5 HealPerKill"
            // would be the honest-but-useless fallback; each gets a sentence with its real numbers.
            var mechanic = DescribeMechanic(effect.Target, effect.Value);

            if (mechanic != null)
            {
                return mechanic;
            }

            var label = CardTargetLabel(effect.Target);

            if (effect.Operation == CardEffectOperation.Add)
            {
                return Signed(effect.Value) + " " + label;
            }

            return Percent(effect.Value) + " " + label;
        }

        private static string DescribeMechanic(CardEffectTarget target, float value)
        {
            switch (target)
            {
                case CardEffectTarget.PoisonSpreadRadius:
                    return LocalizationService.Resolve("Poison spreads on death (", "Gift springt beim Tod über (") + Number(value) + LocalizationService.Resolve(" units)", " Einheiten)");
                case CardEffectTarget.HealOnWaveClear:
                    return Signed(value * 100f) + LocalizationService.Resolve("% health per wave clear", " % Leben pro geschaffter Welle");
                case CardEffectTarget.HealPerKill:
                    return Signed(value) + LocalizationService.Resolve(" health per kill (", " Leben pro Kill (") + Heartforge.Gameplay.Combat.PlayerSupportRules.HealPerKillCapPerWave + LocalizationService.Resolve(" per wave)", " pro Welle)");
                case CardEffectTarget.ShieldStacks:
                    // Changed 2026-12-22 (playtest R3.1, E6): one shield, the recharge for the copies held.
                    return LocalizationService.Resolve("Shield · blocks 1 hit · recharge ", "Schild · blockt 1 Treffer · Aufladung ") + CardEffectDescriber.ShieldRecharge(Mathf.RoundToInt(value));
                case CardEffectTarget.TowerAuraFireRate:
                    return Signed(value * 100f) + LocalizationService.Resolve("% fire rate for towers within ", " % Feuerrate für Türme im Umkreis von ") + Number(Heartforge.Gameplay.Combat.PlayerSupportRules.TowerAuraRadius);
                case CardEffectTarget.CoreIntermissionRegen:
                    return LocalizationService.Resolve("Core regenerates ", "Kern regeneriert ") + Number(value * 100f) + LocalizationService.Resolve("%/s in an intermission", " %/s in der Zwischenphase");
                case CardEffectTarget.CoreDamageTakenMultiplier:
                    return Percent(value) + LocalizationService.Resolve(" Core damage taken", " erlittener Kernschaden");
                case CardEffectTarget.SentryDrones:
                    return Signed(value) + LocalizationService.Resolve(" sentry drone (", " Wächterdrohne (") + Number(Heartforge.Gameplay.Combat.PlayerSupportRules.DroneDamageFraction * 100f) + LocalizationService.Resolve("% of primary damage)", " % des Primärschadens)");

                // The class cards (CHARACTER_CLASSES_2026-09-30) push the class's own signature.
                case CardEffectTarget.ClassSignaturePower:
                    return Signed(value * 100f) + LocalizationService.Resolve("% signature strength", " % Signaturstärke");
                case CardEffectTarget.ClassOverchargeCharges:
                    return Signed(value) + LocalizationService.Resolve(" overcharge per tower per wave", " Überladung pro Turm und Welle");
                case CardEffectTarget.ClassHoardThresholdReduction:
                    return LocalizationService.Resolve("hoard starts ", "Hort beginnt ") + Number(value) + LocalizationService.Resolve(" Scrap earlier", " Schrott früher");
                case CardEffectTarget.ClassTetherRadius:
                    return Signed(value) + LocalizationService.Resolve(" tether range", " Reichweite der Fessel");
                case CardEffectTarget.ClassContagionRadius:
                    return Signed(value) + LocalizationService.Resolve(" contagion range", " Reichweite der Ansteckung");
                case CardEffectTarget.ClassSetBonusFocus:
                    return Signed(value) + LocalizationService.Resolve(" copy counted for your largest stack", " gezählte Kopie für deinen größten Stapel");
                // Added 2026-11-22 with Hoarder's Edge, the first target after the freeze.
                case CardEffectTarget.WeaponDamagePerHundredScrap:
                    return Signed(value * 100f) + LocalizationService.Resolve("% weapon damage for every 100 Scrap you hold", " % Waffenschaden für je 100 Schrott in deinem Besitz");
                // Added 2026-11-23: the team cards share the live wording.
                // Added 2026-12-07: the release 0.3.0 targets (Slice 17) too.
                default:
                    return CardEffectDescriber.TeamSentence(target, value) ?? CardEffectDescriber.ReleaseSentence(target, value);
            }
        }

        private static string DescribeWeaponModifier(WeaponModifierData modifier)
        {
            var text = DescribeWeaponTarget(modifier.Target, modifier.Value);

            if (!string.IsNullOrWhiteSpace(modifier.RequiredWeaponId))
            {
                // Changed 2026-12-26 (0.4.4 G4): the weapon's name instead of its id.
                text += CardEffectDescriber.OnlyWeapon(modifier.RequiredWeaponId);
            }

            // Added 2026-12-08 with Heat Sink (Slice 17 P8): a card's held-fire ramp is capped.
            if (modifier.Target == WeaponModifierTarget.HeldDamageRamp && text.Length > 0)
            {
                text += LocalizationService.Resolve(" (up to ", " (bis ") + Number(Heartforge.Gameplay.Weapons.WeaponModifierState.CardRampCapSeconds) + " s)";
            }

            return text;
        }

        public static string DescribeWeaponTarget(WeaponModifierTarget target, float value)
        {
            switch (target)
            {
                case WeaponModifierTarget.DamageMultiplier:
                    return Percent(value) + LocalizationService.Resolve(" weapon damage", " Waffenschaden");
                case WeaponModifierTarget.FireIntervalMultiplier:
                    return Percent(value) + LocalizationService.Resolve(" fire interval", " Feuerintervall");
                case WeaponModifierTarget.ProjectileSpeedMultiplier:
                    return Percent(value) + LocalizationService.Resolve(" projectile speed", " Projektiltempo");
                case WeaponModifierTarget.CriticalChance:
                    return Signed(value * 100f) + LocalizationService.Resolve("% crit chance", " % Kritchance");
                case WeaponModifierTarget.CriticalDamageMultiplier:
                    return Percent(value) + LocalizationService.Resolve(" crit damage", " Kritschaden");
                case WeaponModifierTarget.AdditionalProjectiles:
                    return Signed(value) + LocalizationService.Resolve(" projectiles", " Projektile");
                case WeaponModifierTarget.StatusEffectChance:
                    return Signed(value * 100f) + LocalizationService.Resolve("% status chance", " % Statuschance");
                case WeaponModifierTarget.AdditionalPierce:
                    return Signed(value) + LocalizationService.Resolve(" pierce", " Durchschlag");
                case WeaponModifierTarget.CriticalEveryNthShot:
                    return LocalizationService.Resolve("every ", "jeder ") + Mathf.RoundToInt(value) + LocalizationService.Resolve("th shot crits", ". Schuss kritisch");
                case WeaponModifierTarget.FullRing:
                    // Added 2026-12-08 with Ring Discharge (Slice 17 P8): 2 or more = every Nth volley.
                    return value >= 2f
                        // Changed 2026-12-22 (playtest R2.7): what the ring is and what it scales with.
                        ? LocalizationService.Resolve("every ", "jede ") + Mathf.RoundToInt(value) + LocalizationService.Resolve(
                            "th volley: a ring of at least 6 shots, each a full hit (scales with damage and extra projectiles)",
                            ". Salve: ein Ring aus mindestens 6 Schüssen, jeder ein voller Treffer (skaliert mit Schaden und Zusatzprojektilen)")
                        : LocalizationService.Resolve("fires a full ring", "feuert einen vollen Ring");
                case WeaponModifierTarget.ExplodeOnExpire:
                    // Changed 2026-12-17 (playtest T11/T12): the burst's numbers and that it does not stack.
                    return LocalizationService.Resolve("misses explode for 75% of the hit (1.1 m, does not stack)", "Fehlschüsse explodieren mit 75 % des Treffers (1,1 m, stapelt nicht)");
                case WeaponModifierTarget.ExplodeOnImpact:
                    return LocalizationService.Resolve("hits burst for splash", "Treffer zerplatzen mit Flächenschaden");
                case WeaponModifierTarget.SlowOnHit:
                    return LocalizationService.Resolve("slows on hit (frozen enemies take crits and crit effects twice as often)", "verlangsamt bei Treffer (eingefrorene Gegner erleiden Krits und Krit-Effekte doppelt so oft)");
                case WeaponModifierTarget.HeldDamageRamp:
                    return Signed(value * 100f) + LocalizationService.Resolve("% damage per second held", " % Schaden pro Sekunde Dauerfeuer");
                case WeaponModifierTarget.SpreadAngleMultiplier:
                    return Percent(value) + LocalizationService.Resolve(" spread", " Streuung");
                case WeaponModifierTarget.MagazineBonus:
                    return Signed(value) + LocalizationService.Resolve(" magazine", " Magazin");
                case WeaponModifierTarget.ReloadTimeMultiplier:
                    return Percent(value) + LocalizationService.Resolve(" reload time", " Nachladezeit");
                case WeaponModifierTarget.PoisonChance:
                    return Signed(value * 100f) + LocalizationService.Resolve("% poison chance (poisoned enemies cannot heal)", " % Giftchance (vergiftete Gegner heilen nicht)");
                case WeaponModifierTarget.ShockChance:
                    return Signed(value * 100f) + LocalizationService.Resolve("% chance to arc to ", " % Chance, auf ")
                        + Heartforge.Gameplay.Combat.RunCombatEffects.ShockTargets + LocalizationService.Resolve(" enemies", " Gegner überzuspringen");
                // Added with the target (STATUS_EFFECTS 2026-11-12): the reference text for it.
                case WeaponModifierTarget.BleedChance:
                    return Signed(value * 100f) + LocalizationService.Resolve("% bleed chance (its closing hit takes 2 % of max health)", " % Blutungschance (ihr Schlusstreffer nimmt 2 % des max. Lebens)");
                // Added 2026-12-08 with Brittle Frost (Slice 17 P5).
                case WeaponModifierTarget.FreezeChance:
                    return Signed(value * 100f) + LocalizationService.Resolve("% freeze chance", " % Einfrierchance");
                // Added 2026-12-26 with Incendiary Charge (0.4.4 G4).
                case WeaponModifierTarget.BurnChance:
                    return Signed(value * 100f) + LocalizationService.Resolve("% burn chance (burning enemies take +15 % damage)", " % Brandchance (brennende Gegner nehmen +15 % Schaden)");
                case WeaponModifierTarget.VulnerableOnHit:
                    return LocalizationService.Resolve("hits mark: +", "Treffer markieren: +") + Number(Heartforge.Gameplay.Combat.RunCombatEffects.VulnerableBonusPerCopy * 100f)
                        + LocalizationService.Resolve("% damage taken for ", " % erlittener Schaden für ") + Number(Heartforge.Gameplay.Combat.RunCombatEffects.VulnerableSeconds) + " s";
                default:
                    return string.Empty;
            }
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

        // x1.15 -> "+15%", x0.85 -> "-15%". Whether lower is better (interval, damage taken, prices)
        // is left to the label; the sign is the literal change to the number.
        private static string Percent(float multiplier)
        {
            return Signed((multiplier - 1f) * 100f) + "%";
        }

        private static string Signed(float value)
        {
            var rounded = Mathf.Round(value * 10f) / 10f;
            return (rounded >= 0f ? "+" : "-") + Mathf.Abs(rounded).ToString("0.#", CultureInfo.InvariantCulture);
        }

        private static string Number(float value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static void Append(StringBuilder builder, string part)
        {
            if (string.IsNullOrEmpty(part))
            {
                return;
            }

            if (builder.Length > 0)
            {
                builder.Append(Separator);
            }

            builder.Append(part);
        }
    }
}
