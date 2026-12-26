using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Coop;
using Heartforge.Gameplay.Resources;
using Heartforge.Gameplay.Waves;
using Heartforge.SaveSystem;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // PLAYTEST_2026-12-17 D2: the Scrap curve by stage and player count, the fraction carried from gain to gain,
    // and the Scrap earned in a run, which has to outlive a quit.
    public sealed class ScrapCurveTests
    {
        private static readonly float[] StageFactors = { 1.25f, 1f, 0.7f, 0.45f, 0.25f };
        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var made in _made)
            {
                Object.DestroyImmediate(made);
            }

            _made.Clear();
        }

        private static StageData Stage(int number)
        {
            var stage = AssetDatabase.LoadAssetAtPath<StageData>("Assets/ScriptableObjects/Gameplay/Waves/Stage_0" + number + ".asset");
            Assert.AreEqual(number, stage.StageIndex);
            return stage;
        }

        // The run scene's setup: the wallet beside the WaveManager it asks for the stage's factor.
        private ResourceWalletService Wallet(StageData stage, TowerUpgradeSaveTests.FakeSaveManager save = null)
        {
            var host = new GameObject("Wallet");
            _made.Add(host);
            Set(host.AddComponent<WaveManager>(), "_stageData", stage);
            var wallet = host.AddComponent<ResourceWalletService>();
            Set(wallet, "_saveManagerSource", save != null ? save : Save());
            wallet.LoadFromSave();
            return wallet;
        }

        private TowerUpgradeSaveTests.FakeSaveManager Save()
        {
            var save = ScriptableObject.CreateInstance<TowerUpgradeSaveTests.FakeSaveManager>();
            _made.Add(save);
            return save;
        }

        private static void Set(Object target, string property, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(property).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [Test]
        public void Solo_TakesTheStageFactorFromTheFiveAssets()
        {
            for (var stage = 1; stage <= 5; stage++)
            {
                Assert.AreEqual(StageFactors[stage - 1], WaveManager.ScrapMultiplierFor(Stage(stage), false, 1, false), 1e-4f, "stage " + stage);
            }
        }

        [Test]
        public void LocalCoop_MultipliesItsOwnTableOnTop()
        {
            var two = new[] { 1.25f, 1.12f, 0.9f, 0.82f, 0.8f };
            var three = new[] { 1.5f, 1.25f, 0.8f, 0.65f, 0.6f };

            for (var stage = 1; stage <= 5; stage++)
            {
                Assert.AreEqual(1f, CoopRules.ScrapMultiplierFor(1, stage), 1e-4f);
                Assert.AreEqual(two[stage - 1] * StageFactors[stage - 1], WaveManager.ScrapMultiplierFor(Stage(stage), false, 2, false), 1e-4f, "two players, stage " + stage);
                Assert.AreEqual(three[stage - 1] * StageFactors[stage - 1], WaveManager.ScrapMultiplierFor(Stage(stage), false, 3, false), 1e-4f, "three players, stage " + stage);
            }
        }

        [Test]
        public void Endless_KeepsOne_AndOnlineTakesNoCoopShare()
        {
            for (var stage = 1; stage <= 5; stage++)
            {
                Assert.AreEqual(1f, WaveManager.ScrapMultiplierFor(Stage(stage), true, 1, false), 1e-4f);
                Assert.AreEqual(1f, WaveManager.ScrapMultiplierFor(Stage(stage), true, 3, false), 1e-4f);
                Assert.AreEqual(StageFactors[stage - 1], WaveManager.ScrapMultiplierFor(Stage(stage), false, 3, true), 1e-4f);
            }
        }

        [Test]
        public void ManyOneScrapGains_PayTheFactor_AndTheReturnedAmountsAddUp()
        {
            var expected = new[] { 500, 400, 280, 180, 100 };

            for (var stage = 1; stage <= 5; stage++)
            {
                var wallet = Wallet(Stage(stage));
                var returned = 0;

                for (var gain = 0; gain < 400; gain++)
                {
                    returned += wallet.AddReward(1);
                }

                Assert.AreEqual(expected[stage - 1], wallet.CurrentAmount, "stage " + stage);
                Assert.AreEqual(wallet.CurrentAmount, returned, "what callers announce is what arrived");
                Assert.AreEqual(wallet.CurrentAmount, wallet.EarnedThisRun);
            }
        }

        [Test]
        public void SmallGains_CanPayNothing_AndRefundsAreNeverScaled()
        {
            var wallet = Wallet(Stage(5));

            Assert.AreEqual(0, wallet.AddReward(1));
            wallet.AddFlat(40);
            Assert.AreEqual(40, wallet.CurrentAmount);
            Assert.AreEqual(0, wallet.EarnedThisRun, "a refund is not earned");
        }

        [Test]
        public void ScrapEarned_SurvivesSpendingAndContinue_AndANewRunStartsAtZero()
        {
            var save = Save();
            var wallet = Wallet(Stage(2), save);
            wallet.AddReward(120);
            wallet.TrySpend(50);
            Flush(wallet);

            save.Run = JsonUtility.FromJson<RunSaveData>(JsonUtility.ToJson(save.Run));
            var continued = Wallet(Stage(2), save);
            Assert.AreEqual(70, continued.CurrentAmount);
            Assert.AreEqual(120, continued.EarnedThisRun);
            continued.AddReward(5);
            Assert.AreEqual(125, continued.EarnedThisRun);
            Flush(continued);

            save.ResetRunSaveDataToBootstrap();
            Assert.AreEqual(0, Wallet(Stage(1), save).EarnedThisRun);
        }

        [Test]
        public void SaveFromBeforeTheField_CountsOnFromItsWallet_AndOldHistoryStays()
        {
            var save = Save();
            save.Run = JsonUtility.FromJson<RunSaveData>("{\"_saveFormatVersion\":2,\"_hasActiveRun\":true,\"_stageIndex\":3,\"_waveIndex\":2,\"_walletAmount\":300}");
            var wallet = Wallet(Stage(2), save);
            Assert.AreEqual(300, wallet.EarnedThisRun);
            wallet.TrySpend(200);
            Flush(wallet);
            Assert.AreEqual(300, save.Run.ScrapEarned, "spending does not lower it once it is written");

            var history = JsonUtility.FromJson<RunHistoryEntry>("{\"_scrapEarned\":11742}");
            Assert.AreEqual(11742, JsonUtility.FromJson<RunHistoryEntry>(JsonUtility.ToJson(history)).ScrapEarned);
        }

        // ---- D2b (owner 2026-12-21): Scrap-gain bonuses add up; every income follows the curve -----------

        private static CardEffectData Effect(CardEffectOperation operation, float value)
        {
            var effect = ScriptableObject.CreateInstance<CardEffectData>();
            var serialized = new SerializedObject(effect);
            serialized.FindProperty("_target").enumValueIndex = (int)CardEffectTarget.ResourceGainMultiplier;
            serialized.FindProperty("_operation").enumValueIndex = (int)operation;
            serialized.FindProperty("_value").floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return effect;
        }

        private CardService Hand(params float[] multipliers)
        {
            var hand = new GameObject("Hand").AddComponent<CardService>();
            _made.Add(hand.gameObject);
            var snapshot = (CardModifierSnapshot)typeof(CardService).GetField("_modifierSnapshot", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(hand);

            foreach (var multiplier in multipliers)
            {
                var effect = Effect(CardEffectOperation.Multiply, multiplier);
                _made.Add(effect);
                snapshot.Apply(effect);
            }

            return hand;
        }

        [Test]
        public void ScrapBonuses_AddUp_AMalusSubtracts_AndTheSumNeverGoesBelowZero()
        {
            Assert.AreEqual(2f, Hand(1.5f, 1.5f).ResourceGainMultiplier, 1e-4f, "+50 % and +50 % = +100 %");
            Assert.AreEqual(1.3f, Hand(1.5f, 0.8f).ResourceGainMultiplier, 1e-4f, "+50 % and -20 %");
            Assert.AreEqual(0f, Hand(0.2f, 0.2f).ResourceGainMultiplier, 1e-4f, "-80 % twice stops at 0");
            Assert.AreEqual(2f, Hand(1.5f, 1.5f, 1.45f).ResourceGainMultiplier, 1e-4f, "+145 % is capped at +100 %");

            var key = CardEffectKey.ForCardEffect(CardEffectTarget.ResourceGainMultiplier, CardEffectOperation.Multiply);
            Assert.AreEqual(1.65f, key.Apply(key.Apply(key.Identity, 1.15f), 1.5f), 1e-4f, "the card preview adds as well");
        }

        [Test]
        public void PooledCoopHands_AddTheirBonuses()
        {
            var p1 = Hand(1.25f);

            try
            {
                Hand(1.15f, 1.15f).ConfigureGuest(p1, string.Empty);
                Hand(1.25f).ConfigureGuest(p1, string.Empty);

                Assert.AreEqual(1.8f, p1.ResourceGainMultiplier, 1e-4f, "+25 %, +30 % and +25 % over three hands");
                Hand(1.5f).ConfigureGuest(p1, string.Empty);
                Assert.AreEqual(2f, p1.ResourceGainMultiplier, 1e-4f, "the pooled sum is capped at +100 % too");
            }
            finally
            {
                // The guest list is static, and OnDestroy does not run in Edit Mode.
                typeof(CardService).GetMethod("ResetHands", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, null);
            }
        }

        [Test]
        public void FormerlyFlatIncome_TakesTheStageFactor_ButNoCardBonus()
        {
            var wallet = Wallet(Stage(5));
            Set(wallet, "_cardService", Hand(1.5f));
            var defense = wallet.gameObject.AddComponent<CoreDefenseDirector>();
            defense.Bind(wallet);

            var announced = 0;

            for (var wave = 0; wave < 4; wave++)
            {
                announced += defense.ResolveWaveClear().Scrap;
            }

            // CoreData's fallback pays 3, 3, 6, 6 = 18 for four untouched waves; Stage 5 pays a quarter, the card nothing.
            Assert.AreEqual(4, wallet.CurrentAmount);
            Assert.AreEqual(wallet.CurrentAmount, announced, "the notice names what arrived");
            Assert.AreEqual(4, wallet.EarnedThisRun, "income, so it is earned");

            Assert.AreEqual(15, wallet.AddReward(40), "a kill's Scrap keeps the card bonus: 40 x 1.5 x 0.25");
            wallet.AddFlat(40);
            Assert.AreEqual(59, wallet.CurrentAmount, "a refund stays unscaled");
            Assert.AreEqual(19, wallet.EarnedThisRun);
        }

        // LateUpdate writes a changed wallet into the run save; it does not run in Edit Mode.
        private static void Flush(ResourceWalletService wallet)
        {
            typeof(ResourceWalletService).GetMethod("FlushIfDirty", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(wallet, null);
        }
    }
}
