using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Relics;
using Heartforge.UI;
using Heartforge.UI.Cards;
using NUnit.Framework;
using UnityEditor;

namespace Heartforge.Editor.Tests
{
    // D7 (PLAYTEST_2026-12-17 §5): no relic is weaker than the best epic stat card, in §5's score - damage and
    // resource gain at face value, fire interval and damage taken as 1/x - 1, movement and projectile speed at half.
    public sealed class RelicBalanceTests
    {
        private const string AdaptivePlatingId = "relic_adaptive_plating";

        [Test]
        public void EveryRelic_ScoresAtLeastTheBestEpicStatCard()
        {
            var floor = 0f;

            foreach (var card in Load<CardData>())
            {
                if (card.Rarity == CardRarity.Epic && !card.IsWeaponCard)
                {
                    floor = System.Math.Max(floor, Score(card.Effects));
                }
            }

            Assert.Greater(floor, 50f, "no epic stat card found");
            var relics = Load<RelicData>();
            Assert.AreEqual(18, relics.Count);

            foreach (var relic in relics)
            {
                // The six status relics (0.4.2 D1) have no stat axis in this score; StatusRelicTests holds them to
                // the status cards they amplify.
                if (System.Array.IndexOf(StatusRelicTests.StatusRelicIds, relic.RelicId) >= 0)
                {
                    continue;
                }

                // Adaptive Plating keeps its trade (owner, D7): -10 % movement until it calibrates.
                if (relic.RelicId != AdaptivePlatingId)
                {
                    Assert.GreaterOrEqual(Score(relic.Effects), floor, relic.name + " start");
                }

                if (relic.IsEvolving)
                {
                    Assert.GreaterOrEqual(Score(relic.EvolvedEffects), floor, relic.name + " evolved");
                }
            }
        }

        [Test]
        public void EvolvingRelicFace_NamesItsCondition_InBothLanguages()
        {
            var wasGerman = LocalizationService.IsGerman;

            try
            {
                foreach (var german in new[] { false, true })
                {
                    LocalizationService.IsGerman = german;
                    var plating = Find(AdaptivePlatingId);
                    var marksman = Find("relic_marksmans_trial");

                    CollectionAssert.Contains(Sentences(plating, false), german ? "Entwickelt sich nach 18 Wellen" : "Evolves after 18 waves");
                    CollectionAssert.Contains(Sentences(marksman, false), german ? "Entwickelt sich nach 20 Fernkampf-Kills" : "Evolves after 20 ranged kills");

                    var trade = false;

                    foreach (var line in CardFacePresentation.BuildRelic(plating, false).Lines)
                    {
                        trade |= line.Stat == CardStat.Speed && line.Polarity == CardEffectPolarity.Cost;
                    }

                    Assert.IsTrue(trade, "Adaptive Plating's face shows its movement malus");

                    foreach (var sentence in Sentences(plating, true))
                    {
                        Assert.IsFalse(sentence.StartsWith(german ? "Entwickelt" : "Evolves"), "the evolved face has no condition left: " + sentence);
                    }
                }
            }
            finally
            {
                LocalizationService.IsGerman = wasGerman;
            }
        }

        private static List<string> Sentences(RelicData relic, bool evolved)
        {
            var lines = CardFacePresentation.BuildRelic(relic, evolved).Lines;
            var sentences = new List<string>(lines.Count);

            foreach (var line in lines)
            {
                sentences.Add(line.Label + " " + line.Value);
            }

            return sentences;
        }

        private static RelicData Find(string relicId)
        {
            foreach (var relic in Load<RelicData>())
            {
                if (relic.RelicId == relicId)
                {
                    return relic;
                }
            }

            Assert.Fail("no relic " + relicId);
            return null;
        }

        public static float Score(CardEffectData[] effects)
        {
            var total = 0f;

            for (var index = 0; effects != null && index < effects.Length; index++)
            {
                var effect = effects[index];

                if (effect == null)
                {
                    continue;
                }

                var factor = effect.Operation == CardEffectOperation.Multiply ? effect.Value : 1f + effect.Value;

                switch (effect.Target)
                {
                    case CardEffectTarget.WeaponDamageMultiplier:
                    case CardEffectTarget.TowerDamageMultiplier:
                    case CardEffectTarget.ResourceGainMultiplier:
                        total += (factor - 1f) * 100f;
                        break;
                    case CardEffectTarget.WeaponFireIntervalMultiplier:
                    case CardEffectTarget.IncomingDamageTakenMultiplier:
                        total += (1f / factor - 1f) * 100f;
                        break;
                    case CardEffectTarget.PlayerMovementSpeedMultiplier:
                    case CardEffectTarget.ProjectileSpeedMultiplier:
                        total += (factor - 1f) * 50f;
                        break;
                }
            }

            return total;
        }

        private static List<T> Load<T>() where T : UnityEngine.Object
        {
            var assets = new List<T>();

            foreach (var guid in AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { "Assets/ScriptableObjects" }))
            {
                var asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));

                if (asset != null)
                {
                    assets.Add(asset);
                }
            }

            return assets;
        }
    }
}
