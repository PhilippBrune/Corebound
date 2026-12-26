using Heartforge.MetaProgression;
using Heartforge.UI.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.UI.Gameplay
{
    // Slice 17 P10 (RUN_REWARD_SUMMARY 2026-12-07, R2): where the run's XP, Alloy and Skill Points came from -
    // one row per source (MetaRewardLedger), most XP first, and the run totals under the last row.
    public sealed partial class RunOverlayView
    {
        private const float RewardXpLeft = 800f;
        private const float RewardAlloyLeft = 1030f;
        private const float RewardSpLeft = 1260f;
        private const float RewardNumberWidth = 200f;
        private const float RewardRowHeight = 44f;

        private Text _rewardsTitle;
        private Text _rewardsSubtitle;
        private readonly Text[][] _rewardRows = new Text[MetaRewardLedger.RewardSourceCount + 1][];

        private RectTransform BuildRewardsPage()
        {
            var page = MenuKit.AddGroup(_panel, "Rewards");
            _rewardsTitle = Text(page, 42, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Accent, Side, 102f, 1400f, 64f);
            _rewardsSubtitle = Text(page, 22, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, Side, 168f, 1400f, 36f);
            var top = DamageRowsTop - 22f;
            var header = RewardRow(page, top, 26f, 17, FontStyle.Bold);
            SetRewardRow(header, LocalizationService.Resolve("SOURCE", "QUELLE"), LocalizationService.Resolve("XP", "EP"),
                LocalizationService.Resolve("ALLOY", "LEGIERUNG"), LocalizationService.Resolve("SKILL POINTS", "SKILLPUNKTE"), MenuKit.Secondary);
            var rule = MenuKit.AddImage(page, CardFaceSprites.Plate, MenuKit.EdgeColor);
            MenuKit.Place(rule.rectTransform, Side, top + 30f, ContentWidth, 2f);

            for (var index = 0; index < _rewardRows.Length; index++)
            {
                _rewardRows[index] = RewardRow(page, top + 38f + index * RewardRowHeight, RewardRowHeight, 21, FontStyle.Normal);
            }

            page.gameObject.SetActive(false);
            return page;
        }

        private void ShowRewardsPage(Summary summary)
        {
            var shown = Mathf.Min(summary.Rewards.Count, _rewardRows.Length - 1);
            var experience = 0;
            var alloy = 0;
            var skillPoints = 0;

            for (var index = 0; index < shown; index++)
            {
                var row = summary.Rewards[index];
                experience += row.Experience;
                alloy += row.Alloy;
                skillPoints += row.SkillPoints;
                SetRewardRow(_rewardRows[index], SourceName(row.Source), Amount(row.Experience), Amount(row.Alloy), Amount(row.SkillPoints), MenuKit.Ink);
            }

            // The total sits right under the last row; it is the run's earnings chips, row by row.
            SetRewardRow(_rewardRows[shown], LocalizationService.Resolve("<b>Total</b>", "<b>Gesamt</b>"),
                "<b>" + experience + "</b>", "<b>" + alloy + "</b>", "<b>" + skillPoints + "</b>", MenuKit.Accent);

            for (var index = shown + 1; index < _rewardRows.Length; index++)
            {
                SetRewardRow(_rewardRows[index], string.Empty, string.Empty, string.Empty, string.Empty, MenuKit.Ink);
            }

            _rewardsTitle.text = LocalizationService.Resolve("REWARDS", "BELOHNUNGEN");
            _rewardsSubtitle.text = LocalizationService.Resolve("What this run paid for good, by source", "Was dieser Run dauerhaft eingebracht hat, nach Quelle");
        }

        private static string Amount(int amount)
        {
            return amount > 0 ? amount.ToString() : amount < 0 ? "−" + (-amount) : "–";
        }

        private static string SourceName(MetaRewardLedger.RewardSource source)
        {
            switch (source)
            {
                case MetaRewardLedger.RewardSource.Kills: return LocalizationService.Resolve("Enemies defeated", "Besiegte Gegner");
                case MetaRewardLedger.RewardSource.Waves: return LocalizationService.Resolve("Waves cleared", "Geschaffte Wellen");
                case MetaRewardLedger.RewardSource.Bosses: return LocalizationService.Resolve("Bosses", "Bosse");
                case MetaRewardLedger.RewardSource.Elites: return LocalizationService.Resolve("Elites", "Elitegegner");
                case MetaRewardLedger.RewardSource.Quests: return LocalizationService.Resolve("Quests", "Quests");
                case MetaRewardLedger.RewardSource.Levels: return LocalizationService.Resolve("Level-ups", "Stufenaufstiege");
                case MetaRewardLedger.RewardSource.Heat: return LocalizationService.Resolve("Heat bonus", "Hitze-Bonus");
                case MetaRewardLedger.RewardSource.Endless: return LocalizationService.Resolve("Endless bonus", "Endless-Bonus");
                case MetaRewardLedger.RewardSource.DeathMalus:
                    return LocalizationService.Resolve("Death penalty (Heat ", "Malus für den Tod (Hitze ") + Heartforge.Gameplay.Waves.HeatRules.ActiveLevel + ")";
                default: return source.ToString();
            }
        }

        // Source | XP | Alloy | Skill Points.
        private Text[] RewardRow(RectTransform parent, float top, float height, int size, FontStyle style)
        {
            return new[]
            {
                Text(parent, size, style, TextAnchor.MiddleLeft, MenuKit.Ink, Side, top, RewardXpLeft - 20f, height),
                Text(parent, size, style, TextAnchor.MiddleRight, MenuKit.Ink, Side + RewardXpLeft, top, RewardNumberWidth, height),
                Text(parent, size, style, TextAnchor.MiddleRight, MenuKit.Ink, Side + RewardAlloyLeft, top, RewardNumberWidth, height),
                Text(parent, size, style, TextAnchor.MiddleRight, MenuKit.Ink, Side + RewardSpLeft, top, RewardNumberWidth, height),
            };
        }

        private static void SetRewardRow(Text[] cells, string source, string experience, string alloy, string skillPoints, Color tone)
        {
            cells[0].text = source;
            cells[1].text = experience;
            cells[2].text = alloy;
            cells[3].text = skillPoints;

            foreach (var cell in cells)
            {
                cell.color = tone;
            }
        }
    }
}
