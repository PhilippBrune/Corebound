using Heartforge.Gameplay.Weapons;
using UnityEngine;

namespace Heartforge.UI.MainMenu
{
    // 0.4.4 G15: "17 % +18" on New Run read as 35 %. One pattern for every number there: the total
    // first, then in brackets the share of it the permanent progression adds, both on the same step.
    public static class WeaponStatText
    {
        private const float CritStep = 0.5f;

        public static string Number(float value, float step, string format)
        {
            var text = (Mathf.Round(value / step) * step).ToString(format, System.Globalization.CultureInfo.InvariantCulture);
            return LocalizationService.IsGerman ? text.Replace('.', ',') : text;
        }

        // "0,85 s (−0,15)"; without a share that shows on this step only the total.
        public static string WithShare(float total, float share, float step, string format, string unit = "", int shareSize = 0)
        {
            var text = Number(total, step, format) + unit;

            if (!Shows(share, step))
            {
                return text;
            }

            var bracket = " (" + Signed(share, step, format) + ")";
            return text + "<color=#69DB80>" + (shareSize > 0 ? "<size=" + shareSize + ">" + bracket + "</size>" : bracket) + "</color>";
        }

        // "Crit chance 17.5 % (incl. +17.5 from progression)", or "Crit chance 17.5 % (+17.5)".
        public static string Crit(float chance, float share, bool spelledOut)
        {
            var label = LocalizationService.Resolve("Crit chance ", "Kritchance ");

            if (!spelledOut || !Shows(share * 100f, CritStep))
            {
                return label + WithShare(chance * 100f, share * 100f, CritStep, "0.#", " %");
            }

            return label + Number(chance * 100f, CritStep, "0.#") + " %<color=#69DB80> ("
                + LocalizationService.Resolve("incl. ", "davon ") + Signed(share * 100f, CritStep, "0.#")
                + LocalizationService.Resolve(" from progression)", " aus Fortschritt)") + "</color>";
        }

        // Whether any number of the sheet (or its damage per second on the card) carries brackets.
        public static bool HasShare(WeaponStatSheet total, WeaponStatSheet baseSheet)
        {
            return Shows(total.DamagePerSecond - baseSheet.DamagePerSecond, 0.1f)
                || Shows(total.DamagePerHit - baseSheet.DamagePerHit, 0.01f)
                || Shows(total.ShotsPerSecond - baseSheet.ShotsPerSecond, 0.1f)
                || total.Magazine != baseSheet.Magazine
                || Shows(total.ReloadSeconds - baseSheet.ReloadSeconds, 0.01f)
                || Shows(100f * (total.CritChance - baseSheet.CritChance), CritStep);
        }

        private static bool Shows(float share, float step) => Mathf.Abs(Mathf.Round(share / step)) >= 1f;

        private static string Signed(float share, float step, string format)
        {
            return (share < 0f ? "−" : "+") + Number(Mathf.Abs(share), step, format);
        }
    }
}
