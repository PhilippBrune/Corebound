using System.Collections.Generic;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Factory;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // Slice 17 P2: the Factory node filters, chain gating and the run ledger (FACTORY_CHAINS 2026-12-07).
    public sealed class FactoryChainTests
    {
        private readonly List<Object> _created = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            RunFactoryLedger.BeginRun();
        }

        [TearDown]
        public void TearDown()
        {
            RunFactoryLedger.BeginRun();

            foreach (var created in _created)
            {
                if (created != null)
                {
                    Object.DestroyImmediate(created);
                }
            }

            _created.Clear();
        }

        [Test]
        public void KillAmount_PaysBasePlusExtraPerStatus_UpToTheCap()
        {
            var node = Node(ProductionStatusFilter.Burn | ProductionStatusFilter.Poison | ProductionStatusFilter.Bleed, 2, 1, 4);

            Assert.AreEqual(0, ProductionRules.KillAmount(node, 0), "a clean victim pays nothing");
            Assert.AreEqual(2, ProductionRules.KillAmount(node, 1));
            Assert.AreEqual(4, ProductionRules.KillAmount(node, 3));

            var capped = Node(ProductionStatusFilter.Burn | ProductionStatusFilter.Poison | ProductionStatusFilter.Bleed, 2, 2, 4);
            Assert.AreEqual(4, ProductionRules.KillAmount(capped, 3), "2 + 2 + 2 capped at 4");
        }

        [Test]
        public void KillAmount_WithoutAFilter_PaysTheBaseAsBefore()
        {
            var node = Node(ProductionStatusFilter.None, 1, 5, 0);

            Assert.AreEqual(1, ProductionRules.KillAmount(node, 0));
            Assert.AreEqual(1, ProductionRules.KillAmount(node, 3), "the per-extra amount needs a filter");
        }

        [Test]
        public void MatchingStatusCount_CountsOnlyTheFilteredStatuses()
        {
            var carried = new HashSet<StatusEffectType> { StatusEffectType.Burn, StatusEffectType.Freeze, StatusEffectType.Bleed };
            var filter = ProductionStatusFilter.Burn | ProductionStatusFilter.Poison | ProductionStatusFilter.Bleed;

            Assert.AreEqual(2, ProductionRules.MatchingStatusCount(filter, carried.Contains), "Freeze is not in the filter");
            Assert.AreEqual(0, ProductionRules.MatchingStatusCount(ProductionStatusFilter.None, carried.Contains));
        }

        [Test]
        public void IsDue_PaysOnTheTenth_NotTheNinth_AndStartsAgain()
        {
            var counter = 0;

            for (var crit = 1; crit <= 9; crit++)
            {
                Assert.IsFalse(ProductionRules.IsDue(ref counter, 10), "crit " + crit);
            }

            Assert.IsTrue(ProductionRules.IsDue(ref counter, 10), "crit 10");
            Assert.AreEqual(0, counter);
            Assert.IsFalse(ProductionRules.IsDue(ref counter, 10), "crit 11 starts the next ten");

            var every = 0;
            Assert.IsTrue(ProductionRules.IsDue(ref every, 0));
            Assert.IsTrue(ProductionRules.IsDue(ref every, 1));
        }

        [Test]
        public void LevelWeight_IsTheShownLevel_AndMaxCountsDouble()
        {
            Assert.AreEqual(1, ProductionRules.LevelWeight(1, 4));
            Assert.AreEqual(3, ProductionRules.LevelWeight(3, 4));
            Assert.AreEqual(8, ProductionRules.LevelWeight(4, 4));
            Assert.AreEqual(0, ProductionRules.LevelWeight(0, 4));
        }

        [Test]
        public void IsInstalled_NeedsTheCard_UnlessTheChainNamesNone()
        {
            Assert.IsTrue(ProductionRules.IsInstalled(string.Empty, _ => false), "the Default chain runs always");
            Assert.IsTrue(ProductionRules.IsInstalled(null, null));
            Assert.IsFalse(ProductionRules.IsInstalled("card_reclaimer_rig", _ => false));
            Assert.IsTrue(ProductionRules.IsInstalled("card_reclaimer_rig", id => id == "card_reclaimer_rig"));
        }

        [Test]
        public void Ledger_ResetsWaveStageAndRun_AndSortsByRun()
        {
            RunFactoryLedger.Record("chain_default", "node_kill", 3);
            RunFactoryLedger.Record("chain_pressure", "node_levels", 5);
            RunFactoryLedger.Record("chain_default", "node_kill", 0);
            Assert.AreEqual(8, RunFactoryLedger.WaveTotal);

            RunFactoryLedger.BeginWave();
            RunFactoryLedger.Record("chain_default", "node_kill", 4);
            Assert.AreEqual(4, RunFactoryLedger.WaveTotal);
            Assert.AreEqual(12, RunFactoryLedger.StageTotal);

            var rows = RunFactoryLedger.Rows();
            Assert.AreEqual(2, rows.Count);
            Assert.AreEqual("node_kill", rows[0].NodeId, "7 before 5");
            Assert.AreEqual(7, rows[0].Run);
            Assert.AreEqual(4, rows[0].Wave);

            RunFactoryLedger.BeginStage();
            Assert.AreEqual(0, RunFactoryLedger.StageTotal);
            Assert.AreEqual(0, RunFactoryLedger.StageAmount("chain_default", "node_kill"));
            Assert.AreEqual(12, RunFactoryLedger.RunTotal);
            Assert.AreEqual(7, RunFactoryLedger.RunAmount("chain_default", "node_kill"));

            RunFactoryLedger.BeginRun();
            Assert.AreEqual(0, RunFactoryLedger.RunTotal);
            Assert.AreEqual(0, RunFactoryLedger.Rows().Count);
        }

        // Slice 17 P4: the Factory page's rate column, in both languages.
        [Test]
        public void RowRate_NamesTheTrigger_AndEveryNth()
        {
            var reclaim = Node(ProductionStatusFilter.Burn | ProductionStatusFilter.Poison | ProductionStatusFilter.Bleed, 1, 1, 3);
            Set(reclaim, "_triggerEveryNth", 2);
            var trickle = Node(ProductionStatusFilter.None, 1, 0, 0);
            var crits = Node(ProductionStatusFilter.None, 3, 0, 0);
            Set(crits, "_triggerType", (int)ProductionTriggerType.CriticalHit);
            Set(crits, "_triggerEveryNth", 10);
            var pulse = Node(ProductionStatusFilter.None, 4, 0, 0);
            Set(pulse, "_triggerType", (int)ProductionTriggerType.TowerPulse);
            SetFloat(pulse, "_pulseIntervalSeconds", 8f);
            var levels = Node(ProductionStatusFilter.None, 1, 0, 8);
            Set(levels, "_triggerType", (int)ProductionTriggerType.TowerPulse);
            Set(levels, "_countsTowerLevels", 1);
            SetFloat(levels, "_pulseIntervalSeconds", 12f);
            var wave = Node(ProductionStatusFilter.None, 12, 0, 20);
            Set(wave, "_triggerType", (int)ProductionTriggerType.WaveCompleted);
            var amplifier = Node(ProductionStatusFilter.None, 0, 0, 0);
            SetFloat(amplifier, "_amplifierOutputBonus", 0.4f);
            var elite = Node(ProductionStatusFilter.None, 8, 0, 0);
            Set(elite, "_requiresCriticalEliteKill", 1);
            var wasGerman = Heartforge.UI.LocalizationService.IsGerman;

            try
            {
                Heartforge.UI.LocalizationService.IsGerman = false;
                Assert.AreEqual("1–3 / 2 kills", FactoryRowText.Rate(reclaim));
                Assert.AreEqual("1 / kill", FactoryRowText.Rate(trickle));
                Assert.AreEqual("3 / 10 crits", FactoryRowText.Rate(crits));
                Assert.AreEqual("4 / 8 s", FactoryRowText.Rate(pulse));
                Assert.AreEqual("1 per level / 12 s", FactoryRowText.Rate(levels));
                Assert.AreEqual("12 / wave", FactoryRowText.Rate(wave));
                Assert.AreEqual("+40 %", FactoryRowText.Rate(amplifier));
                Assert.AreEqual("8 / elite crit kill", FactoryRowText.Rate(elite));

                Heartforge.UI.LocalizationService.IsGerman = true;
                Assert.AreEqual("1–3 / 2 Kills", FactoryRowText.Rate(reclaim));
                Assert.AreEqual("1 / Kill", FactoryRowText.Rate(trickle));
                Assert.AreEqual("3 / 10 Krits", FactoryRowText.Rate(crits));
                Assert.AreEqual("1 pro Stufe / 12 s", FactoryRowText.Rate(levels));
                Assert.AreEqual("12 / Welle", FactoryRowText.Rate(wave));
            }
            finally
            {
                Heartforge.UI.LocalizationService.IsGerman = wasGerman;
            }
        }

        [Test]
        public void RowReason_TierFirst_ThenTowerOrAmplifier_NullWhenLive()
        {
            var pulse = Node(ProductionStatusFilter.None, 4, 0, 0);
            Set(pulse, "_triggerType", (int)ProductionTriggerType.TowerPulse);
            Set(pulse, "_requiredChainTier", 2);
            var amplifier = Node(ProductionStatusFilter.None, 0, 0, 0);
            SetFloat(amplifier, "_amplifierOutputBonus", 0.25f);
            Set(amplifier, "_amplifierRequiredTowerCount", 3);
            var trickle = Node(ProductionStatusFilter.None, 1, 0, 0);
            var wasGerman = Heartforge.UI.LocalizationService.IsGerman;

            try
            {
                Heartforge.UI.LocalizationService.IsGerman = false;
                Assert.AreEqual("needs tier 2", FactoryRowText.DormantReason(pulse, 1, 0, "Mortar", false));
                Assert.AreEqual("needs a Mortar", FactoryRowText.DormantReason(pulse, 2, 0, "Mortar", false));
                Assert.IsNull(FactoryRowText.DormantReason(pulse, 2, 1, "Mortar", false));
                Assert.AreEqual("needs 3 towers", FactoryRowText.DormantReason(amplifier, 0, 1, null, false));
                Assert.IsNull(FactoryRowText.DormantReason(amplifier, 0, 1, null, true));
                Assert.IsNull(FactoryRowText.DormantReason(trickle, 0, 1, null, false));

                Heartforge.UI.LocalizationService.IsGerman = true;
                Assert.AreEqual("braucht Stufe 2", FactoryRowText.DormantReason(pulse, 1, 0, "Mörser", false));
            }
            finally
            {
                Heartforge.UI.LocalizationService.IsGerman = wasGerman;
            }
        }

        // 0.4.2 E12 (R2.10): a card-installed chain has no row until a hand holds its card, then all its nodes show.
        [Test]
        public void Rows_HideACardChain_UntilItsCardIsHeld_AllThree()
        {
            var chains = new List<ProductionChainData>();

            foreach (var guid in AssetDatabase.FindAssets("t:ProductionChainData"))
            {
                chains.Add(AssetDatabase.LoadAssetAtPath<ProductionChainData>(AssetDatabase.GUIDToAssetPath(guid)));
            }

            var cardChains = chains.FindAll(chain => !string.IsNullOrWhiteSpace(chain.RequiredCardId));
            Assert.AreEqual(3, cardChains.Count, "Precision, Pressure, Reclamation");
            var host = new GameObject("FactoryRowsTest");
            _created.Add(host);
            var factory = host.AddComponent<FactoryService>();
            var serialized = new SerializedObject(factory);
            var array = serialized.FindProperty("_chains");
            array.arraySize = chains.Count;

            for (var index = 0; index < chains.Count; index++)
            {
                array.GetArrayElementAtIndex(index).objectReferenceValue = chains[index];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            var rows = new List<FactoryRow>();
            factory.CollectRows(rows, _ => false);
            var baseRows = rows.Count;
            Assert.Greater(baseRows, 0, "the Default chain always shows");

            foreach (var chain in cardChains)
            {
                Assert.IsFalse(rows.Exists(row => row.Label.Contains(chain.DisplayName)), chain.DisplayName + " shows without its card");
            }

            foreach (var held in cardChains)
            {
                factory.CollectRows(rows, id => id == held.RequiredCardId);
                Assert.AreEqual(baseRows + held.Nodes.Length, rows.Count, held.DisplayName);
                Assert.AreEqual(held.Nodes.Length, rows.FindAll(row => row.Label.EndsWith(" (" + held.DisplayName + ")")).Count, held.DisplayName);

                foreach (var other in cardChains)
                {
                    Assert.IsTrue(other == held || !rows.Exists(row => row.Label.Contains(other.DisplayName)), other.DisplayName + " shows with " + held.RequiredCardId);
                }
            }
        }

        private static void Set(ProductionNodeData node, string field, int value)
        {
            var serialized = new SerializedObject(node);
            var property = serialized.FindProperty(field);

            if (property.propertyType == SerializedPropertyType.Boolean)
            {
                property.boolValue = value != 0;
            }
            else
            {
                property.intValue = value;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFloat(ProductionNodeData node, string field, float value)
        {
            var serialized = new SerializedObject(node);
            serialized.FindProperty(field).floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private ProductionNodeData Node(ProductionStatusFilter filter, int baseAmount, int perExtra, int max)
        {
            var node = ScriptableObject.CreateInstance<ProductionNodeData>();
            _created.Add(node);
            var serialized = new SerializedObject(node);
            serialized.FindProperty("_requiresTargetStatus").intValue = (int)filter;
            serialized.FindProperty("_baseAmount").intValue = baseAmount;
            serialized.FindProperty("_amountPerExtraStatus").intValue = perExtra;
            serialized.FindProperty("_maxAmountPerTrigger").intValue = max;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return node;
        }
    }
}
