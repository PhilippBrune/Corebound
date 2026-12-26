using Heartforge.UI;
using UnityEngine;

namespace Heartforge.Gameplay.Combat
{
    // Playtest 2026-12-22 R1.3: what a weapon's status does to its target, in numbers read from the
    // StatusEffectData assets (Resources/StatusEffects), so the loadout panel, the New Run card and
    // the weapon card face say the same thing and follow the data.
    public static class StatusEffectText
    {
        private static StatusEffectData[] _definitions;

        public static StatusEffectData Data(StatusEffectType type)
        {
            if (_definitions == null)
            {
                _definitions = UnityEngine.Resources.LoadAll<StatusEffectData>("StatusEffects");
            }

            return StatusEffectData.Find(_definitions, type);
        }

        // The tick a hit of appliedHit starts (StatusEffectRuntime.TickFor), how often and how long;
        // "Burn 0.5 every 0.5 s for 4 s (4 per target)". durationMultiplier: the Catalyst's longer statuses;
        // power / bonusSeconds: the weapon's Status Power and Duration upgrades (StatusEffectRuntime applies them alike).
        public static string Numbers(StatusEffectType type, float appliedHit, float durationMultiplier = 1f, float power = 0f, float bonusSeconds = 0f,
            float burst = 1f)
        {
            var data = Data(type);

            if (data == null)
            {
                return Name(type);
            }

            var duration = (data.DurationSeconds + Mathf.Max(0f, bonusSeconds)) * Mathf.Max(0.1f, durationMultiplier);

            if (type == StatusEffectType.Freeze)
            {
                return LocalizationService.Resolve("Slow ", "Verlangsamt um ") + Mathf.RoundToInt((1f - StatusEffectRuntime.SlowedSpeed(data.MoveSpeedMultiplier, power)) * 100f)
                    + LocalizationService.Resolve(" % for ", " % für ") + Number(duration) + " s";
            }

            var tick = StatusEffectRuntime.TickFor(data.TickDamage, data.HitShare, appliedHit) * (1f + Mathf.Max(0f, power));
            var every = LocalizationService.Resolve(" every ", " alle ") + Number(data.TickIntervalSeconds) + " s";

            if (type == StatusEffectType.Bleed)
            {
                return Name(type) + " " + Number(tick) + every + " ×" + StatusEffectRuntime.BleedTicksFor(bonusSeconds, data.TickIntervalSeconds)
                    + LocalizationService.Resolve(", then ", ", dann ") + Number(tick * StatusEffectRuntime.BleedBurstTicks * burst);
            }

            var ticks = Mathf.FloorToInt(duration / Mathf.Max(0.01f, data.TickIntervalSeconds) + 1e-4f);
            return Name(type) + " " + Number(tick) + every + LocalizationService.Resolve(" for ", " für ") + Number(duration) + " s ("
                + Number(tick * ticks) + LocalizationService.Resolve(" per target)", " pro Ziel)");
        }

        // In a run: the class's and the status relics' share on top (0.4.2 D1), combined as CombatHitReceiver.TryApplyStatus does.
        public static string NumbersInRun(StatusEffectType type, float appliedHit, float power, float bonusSeconds)
        {
            return Numbers(type, appliedHit, DurationMultiplierInRun(type), RunCombatEffects.CombinedPower(power, RunCombatEffects.RelicPower(type)),
                bonusSeconds + RunCombatEffects.RelicBonusSeconds(type), type == StatusEffectType.Bleed ? 1f + RunCombatEffects.BleedBurstBonus : 1f);
        }

        // How long it lasts in this run; a Bleed counts ticks, so only bonus seconds lengthen it.
        public static float SecondsInRun(StatusEffectType type, float bonusSeconds)
        {
            var data = Data(type);
            return data == null ? 0f : (data.DurationSeconds + bonusSeconds + RunCombatEffects.RelicBonusSeconds(type)) * DurationMultiplierInRun(type);
        }

        private static float DurationMultiplierInRun(StatusEffectType type)
        {
            return type == StatusEffectType.Bleed ? 1f : CharacterEffects.StatusDurationMultiplier * (1f + RunCombatEffects.StatusDurationBonus);
        }

        // The weapon card face's narrow line: label "Burn for 4 s", value "0.5 / 0.5 s" (Freeze: "Slow for 3 s", "-40 %").
        public static string FaceLabel(StatusEffectType type)
        {
            var data = Data(type);
            var name = type == StatusEffectType.Freeze ? LocalizationService.Resolve("Slow", "Verlangsamt") : Name(type);
            return data == null ? name : name + LocalizationService.Resolve(" for ", " für ") + Number(data.DurationSeconds) + " s";
        }

        public static string FaceValue(StatusEffectType type, float appliedHit)
        {
            var data = Data(type);

            if (data == null)
            {
                return string.Empty;
            }

            return type == StatusEffectType.Freeze
                ? "-" + Mathf.RoundToInt((1f - data.MoveSpeedMultiplier) * 100f) + " %"
                : Number(StatusEffectRuntime.TickFor(data.TickDamage, data.HitShare, appliedHit)) + " / " + Number(data.TickIntervalSeconds) + " s";
        }

        // One short line on how it works.
        public static string How(StatusEffectType type)
        {
            switch (type)
            {
                case StatusEffectType.Burn:
                    var bonus = Mathf.RoundToInt(CombatHitReceiver.BurnDamageTakenBonus * 100f);
                    var reach = Number(CombatHitReceiver.BurnJumpRadius);
                    return LocalizationService.Resolve(
                        "Hits refresh it · burning enemies take +" + bonus + " % damage · on death it jumps up to " + reach + " m",
                        "Treffer frischen ihn auf · Brennende nehmen +" + bonus + " % Schaden · springt beim Tod bis " + reach + " m weiter");
                case StatusEffectType.Freeze:
                    return LocalizationService.Resolve("Hits refresh it · frozen enemies take crits and crit effects twice as often",
                        "Treffer frischen ihn auf · Eingefrorene erleiden Krits und Krit-Effekte doppelt so oft");
                case StatusEffectType.Poison:
                    var step = Mathf.RoundToInt(StatusEffectRuntime.PoisonGrowthPerStep * 100f);
                    var most = step * StatusEffectRuntime.PoisonMaxSteps;
                    return LocalizationService.Resolve("Hits refresh it · every " + StatusEffectRuntime.PoisonTicksPerStep + "th tick +" + step + " %, up to +" + most + " %",
                        "Treffer frischen es auf · jeder " + StatusEffectRuntime.PoisonTicksPerStep + ". Tick +" + step + " %, bis +" + most + " %");
                default:
                    return LocalizationService.Resolve("A running bleed is not restarted by another hit",
                        "Eine laufende Blutung startet durch weitere Treffer nicht neu");
            }
        }

        private static string Name(StatusEffectType type)
        {
            switch (type)
            {
                case StatusEffectType.Burn:
                    return LocalizationService.Resolve("Burn", "Brand");
                case StatusEffectType.Freeze:
                    return LocalizationService.Resolve("Freeze", "Frost");
                case StatusEffectType.Poison:
                    return LocalizationService.Resolve("Poison", "Gift");
                default:
                    return LocalizationService.Resolve("Bleed", "Blutung");
            }
        }

        private static string Number(float value)
        {
            return value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
