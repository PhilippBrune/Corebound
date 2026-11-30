using Heartforge.Gameplay.Cards;
using UnityEngine;

namespace Heartforge.Gameplay.Combat
{
    // One row of the pause menu's stat tabs (playtest 2026-09-22: "a tab with overall stats which
    // shows the basic stat, in brackets the plus of the perks - one tab for the player, one for
    // towers"). Built by the systems that own the numbers, so the pause menu only prints them.
    // Since OTHER_MENUS P1-1 (2026-11-04) the menu shows the effective value with the run's bonus
    // as a chip, so the parts come separately as well as joined in Text.
    public readonly struct StatLine
    {
        private StatLine(string label, string text, bool isHeader, string shown = "", string bonus = "", bool isGain = true,
            CardStat? stat = null, Sprite icon = null, string detail = "", string headline = "")
        {
            Label = label;
            Text = text;
            IsHeader = isHeader;
            Shown = shown;
            Bonus = bonus;
            IsGain = isGain;
            Stat = stat;
            Icon = icon;
            Detail = detail;
            Headline = headline;
        }

        public string Label { get; }

        // "base  (+bonus, +percent)" with rich-text colour - the old one-line form.
        public string Text { get; }

        public bool IsHeader { get; }

        // The value the player fights with: base plus everything the run added.
        public string Shown { get; }

        // "+117 %", or "+8" where the base is 0; empty without a bonus.
        public string Bonus { get; }

        public bool IsGain { get; }

        public CardStat? Stat { get; }

        // A header's weapon or tower icon, the line under its name, and its large number (DPS).
        public Sprite Icon { get; }

        public string Detail { get; }

        public string Headline { get; }

        public static StatLine Header(string label, Sprite icon = null, string detail = "", string headline = "")
        {
            return new StatLine(label, string.Empty, true, icon: icon, detail: detail, headline: headline);
        }

        // "base (+bonus)": the base value, and what perks, skills, upgrades, tiers and set bonuses
        // add on top. lowerIsBetter flips the sign convention for intervals and reload times, so a
        // faster weapon reads as a gain.
        public static StatLine Value(string label, float baseValue, float totalValue, string format, string unit = "", bool lowerIsBetter = false, CardStat? stat = null)
        {
            var text = baseValue.ToString(format) + unit;
            var delta = totalValue - baseValue;
            var bonus = string.Empty;
            var isGain = true;

            if (Mathf.Abs(delta) > 0.0005f)
            {
                var percent = Mathf.Abs(baseValue) > 0.0001f ? delta / baseValue * 100f : 0f;
                isGain = lowerIsBetter ? delta < 0f : delta > 0f;
                var color = isGain ? "#8CE38C" : "#FF9A8A";
                text += "  <color=" + color + ">(" + (delta > 0f ? "+" : string.Empty) + delta.ToString(format) + unit
                    + (Mathf.Abs(baseValue) > 0.0001f ? ", " + (percent > 0f ? "+" : string.Empty) + percent.ToString("0") + "%" : string.Empty) + ")</color>";
                bonus = Mathf.Abs(baseValue) > 0.0001f
                    ? (percent > 0f ? "+" : string.Empty) + percent.ToString("0") + " %"
                    : (delta > 0f ? "+" : string.Empty) + delta.ToString(format) + unit;
            }

            return new StatLine(label, text, false, totalValue.ToString(format) + unit, bonus, isGain, stat);
        }

        public static StatLine Plain(string label, string text)
        {
            return new StatLine(label, text, false, text);
        }
    }
}
