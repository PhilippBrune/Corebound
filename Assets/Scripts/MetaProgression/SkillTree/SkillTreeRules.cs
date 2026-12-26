using System.Collections.Generic;
using Heartforge.SaveSystem;
using UnityEngine;

namespace Heartforge.MetaProgression
{
    public enum SkillNodeState
    {
        Purchased,          // key node bought, or sub node at max rank
        Available,          // can be bought right now
        Unaffordable,       // every requirement met except Skill Points
        LockedPrerequisite, // prerequisite key node not bought
        LockedBranchSpend,  // not enough SP spent in this branch yet
        LockedParent        // sub node whose key node is not bought
    }

    // Purchase validation, respec and snapshot building for Progression.md, as pure functions over
    // the save and the tree asset. Kept free of MonoBehaviour state so the main menu and the
    // gameplay scene resolve a tree identically, and so the rules can be tested in isolation.
    public static class SkillTreeRules
    {
        public static int ResolveBranchSpend(MetaProgressionSaveData save, SkillTreeDefinitionData tree, SkillBranchData branch)
        {
            if (save == null || tree == null || branch == null || branch.KeyNodes == null)
            {
                return 0;
            }

            var spent = 0;

            for (var keyIndex = 0; keyIndex < branch.KeyNodes.Length; keyIndex++)
            {
                var keyNode = branch.KeyNodes[keyIndex];

                if (keyNode == null)
                {
                    continue;
                }

                if (save.GetSkillNodeRank(tree.CharacterId, keyNode.NodeId) > 0)
                {
                    spent += keyNode.Cost;
                }

                if (keyNode.SubNodes == null)
                {
                    continue;
                }

                for (var subIndex = 0; subIndex < keyNode.SubNodes.Length; subIndex++)
                {
                    var subNode = keyNode.SubNodes[subIndex];

                    if (subNode != null)
                    {
                        spent += subNode.CostPerRank * save.GetSkillNodeRank(tree.CharacterId, subNode.NodeId);
                    }
                }
            }

            return spent;
        }

        public static int ResolveTotalTreeSpend(MetaProgressionSaveData save, SkillTreeDefinitionData tree)
        {
            var total = 0;

            if (tree == null || tree.Branches == null)
            {
                return 0;
            }

            for (var index = 0; index < tree.Branches.Length; index++)
            {
                total += ResolveBranchSpend(save, tree, tree.Branches[index]);
            }

            return total;
        }

        public static SkillNodeState ResolveKeyNodeState(MetaProgressionSaveData save, SkillTreeDefinitionData tree, SkillBranchData branch, SkillKeyNodeData keyNode)
        {
            if (save.GetSkillNodeRank(tree.CharacterId, keyNode.NodeId) > 0)
            {
                return SkillNodeState.Purchased;
            }

            if (!string.IsNullOrWhiteSpace(keyNode.PrerequisiteNodeId) && save.GetSkillNodeRank(tree.CharacterId, keyNode.PrerequisiteNodeId) <= 0)
            {
                return SkillNodeState.LockedPrerequisite;
            }

            if (ResolveBranchSpend(save, tree, branch) < keyNode.BranchSpendRequirement)
            {
                return SkillNodeState.LockedBranchSpend;
            }

            return save.SkillPointsAvailable >= keyNode.Cost ? SkillNodeState.Available : SkillNodeState.Unaffordable;
        }

        public static SkillNodeState ResolveSubNodeState(MetaProgressionSaveData save, SkillTreeDefinitionData tree, SkillKeyNodeData parent, SkillSubNodeData subNode)
        {
            var rank = save.GetSkillNodeRank(tree.CharacterId, subNode.NodeId);

            if (rank >= subNode.MaxRank)
            {
                return SkillNodeState.Purchased;
            }

            if (save.GetSkillNodeRank(tree.CharacterId, parent.NodeId) <= 0)
            {
                return SkillNodeState.LockedParent;
            }

            return save.SkillPointsAvailable >= subNode.CostPerRank ? SkillNodeState.Available : SkillNodeState.Unaffordable;
        }

        public static bool TryPurchaseKeyNode(MetaProgressionSaveData save, SkillTreeDefinitionData tree, SkillBranchData branch, SkillKeyNodeData keyNode)
        {
            if (ResolveKeyNodeState(save, tree, branch, keyNode) != SkillNodeState.Available || !save.TrySpendSkillPoints(keyNode.Cost))
            {
                return false;
            }

            save.SetSkillNodeRank(tree.CharacterId, keyNode.NodeId, 1);
            return true;
        }

        public static bool TryPurchaseSubNode(MetaProgressionSaveData save, SkillTreeDefinitionData tree, SkillKeyNodeData parent, SkillSubNodeData subNode)
        {
            if (ResolveSubNodeState(save, tree, parent, subNode) != SkillNodeState.Available || !save.TrySpendSkillPoints(subNode.CostPerRank))
            {
                return false;
            }

            save.SetSkillNodeRank(tree.CharacterId, subNode.NodeId, save.GetSkillNodeRank(tree.CharacterId, subNode.NodeId) + 1);
            return true;
        }

        public static bool IsNextRespecFree(MetaProgressionSaveData save, SkillTreeDefinitionData tree)
        {
            return save != null && tree != null && save.FreeRespecUsedTreeVersionOf(tree.CharacterId) != tree.TreeVersion;
        }

        // The player-initiated respec: free once per tree version, then PaidRespecAlloyCost.
        // Returns false (and changes nothing) when the Alloy is missing.
        public static bool TryPlayerRespec(MetaProgressionSaveData save, SkillTreeDefinitionData tree, out int refund)
        {
            refund = 0;

            if (save == null || tree == null || ResolveTotalTreeSpend(save, tree) <= 0)
            {
                return false;
            }

            if (IsNextRespecFree(save, tree))
            {
                save.MarkFreeRespecUsed(tree.CharacterId, tree.TreeVersion);
            }
            else if (!save.TrySpendAlloy(tree.PaidRespecAlloyCost))
            {
                return false;
            }

            refund = Respec(save, tree);
            return true;
        }

        // Full respec only (Progression.md): refunds exactly what the tree cost, Ascension untouched.
        public static int Respec(MetaProgressionSaveData save, SkillTreeDefinitionData tree)
        {
            var refund = ResolveTotalTreeSpend(save, tree);
            save.ClearSkillNodes(tree.CharacterId, refund);
            return refund;
        }

        // A content update that changed the tree grants one free respec automatically.
        public static bool ApplyTreeVersion(MetaProgressionSaveData save, SkillTreeDefinitionData tree)
        {
            var known = save != null && tree != null ? save.SkillTreeVersionOf(tree.CharacterId) : 0;

            if (save == null || tree == null || known == tree.TreeVersion)
            {
                return false;
            }

            var hadNodes = ResolveTotalTreeSpend(save, tree) > 0;

            if (hadNodes && known != 0)
            {
                Respec(save, tree);
            }

            save.SetSkillTreeVersion(tree.CharacterId, tree.TreeVersion);
            return true;
        }

        public static bool IsTreeComplete(MetaProgressionSaveData save, SkillTreeDefinitionData tree)
        {
            if (save == null || tree == null || tree.Branches == null)
            {
                return false;
            }

            for (var branchIndex = 0; branchIndex < tree.Branches.Length; branchIndex++)
            {
                var branch = tree.Branches[branchIndex];

                if (branch == null || branch.KeyNodes == null)
                {
                    continue;
                }

                for (var keyIndex = 0; keyIndex < branch.KeyNodes.Length; keyIndex++)
                {
                    var keyNode = branch.KeyNodes[keyIndex];

                    if (keyNode == null)
                    {
                        continue;
                    }

                    if (save.GetSkillNodeRank(tree.CharacterId, keyNode.NodeId) <= 0)
                    {
                        return false;
                    }

                    if (keyNode.SubNodes == null)
                    {
                        continue;
                    }

                    for (var subIndex = 0; subIndex < keyNode.SubNodes.Length; subIndex++)
                    {
                        var subNode = keyNode.SubNodes[subIndex];

                        if (subNode != null && save.GetSkillNodeRank(tree.CharacterId, subNode.NodeId) < subNode.MaxRank)
                        {
                            return false;
                        }
                    }
                }
            }

            return true;
        }

        // The offer is rolled once and persisted, and rerolled only when a rank is bought, so the
        // choice is real but not farmable by reopening the menu.
        public static IReadOnlyList<string> EnsureAscensionOffer(MetaProgressionSaveData save, SkillTreeDefinitionData tree)
        {
            if (save.PendingAscensionOffer.Count > 0 || tree.AscensionPool == null || tree.AscensionPool.Length == 0)
            {
                return save.PendingAscensionOffer;
            }

            var pool = new List<string>();

            for (var index = 0; index < tree.AscensionPool.Length; index++)
            {
                if (tree.AscensionPool[index] != null)
                {
                    pool.Add(tree.AscensionPool[index].BonusId);
                }
            }

            var offer = new List<string>();
            var random = new System.Random(save.AscensionRank * 7919 + save.SkillPointsEarned * 31 + 17);

            while (offer.Count < tree.AscensionOfferCount && pool.Count > 0)
            {
                var pick = random.Next(pool.Count);
                offer.Add(pool[pick]);
                pool.RemoveAt(pick);
            }

            save.SetPendingAscensionOffer(offer);
            return save.PendingAscensionOffer;
        }

        // ---- Ascension (P7-3, 2026-09-29) -----------------------------------------------------
        //
        // Unlocked at the level cap, not at tree completion ("after reaching max level ... for
        // unlocking Ascension"). Two halves: the ring - repeatable ranks of each branch's bonuses,
        // bought with Ascension Points - and the Keystone, a choice of three every tenth Paragon
        // level, applied KeystoneStrength times.

        public static bool IsAscensionUnlocked(MetaProgressionSaveData save)
        {
            return save != null && save.IsAtLevelCap;
        }

        public static SkillNodeState ResolveAscensionNodeState(MetaProgressionSaveData save, AscensionBonusData bonus)
        {
            if (save == null || bonus == null || !IsAscensionUnlocked(save))
            {
                return SkillNodeState.LockedPrerequisite;
            }

            var cost = SkillTreeDefinitionData.AscensionNodeCost(save.GetAscensionNodeRank(bonus.BonusId));
            return save.AscensionPointsAvailable >= cost ? SkillNodeState.Available : SkillNodeState.Unaffordable;
        }

        public static bool TryPurchaseAscensionNode(MetaProgressionSaveData save, AscensionBonusData bonus)
        {
            if (ResolveAscensionNodeState(save, bonus) != SkillNodeState.Available)
            {
                return false;
            }

            var rank = save.GetAscensionNodeRank(bonus.BonusId);

            if (!save.TrySpendAscensionPoints(SkillTreeDefinitionData.AscensionNodeCost(rank)))
            {
                return false;
            }

            save.SetAscensionNodeRank(bonus.BonusId, rank + 1);
            return true;
        }

        // A Keystone costs nothing; it is the reward for every tenth Paragon level.
        public static bool TryPurchaseAscension(MetaProgressionSaveData save, SkillTreeDefinitionData tree, int offerIndex)
        {
            if (!IsAscensionUnlocked(save) || save.KeystonesAvailable <= 0)
            {
                return false;
            }

            var offer = EnsureAscensionOffer(save, tree);

            if (offerIndex < 0 || offerIndex >= offer.Count)
            {
                return false;
            }

            save.AddAscensionRank(offer[offerIndex]);
            return true;
        }

        public static SkillModifierSnapshot BuildSnapshot(MetaProgressionSaveData save, SkillTreeDefinitionData tree)
        {
            var snapshot = new SkillModifierSnapshot();

            if (save == null || tree == null)
            {
                return snapshot;
            }

            if (tree.Branches != null)
            {
                for (var branchIndex = 0; branchIndex < tree.Branches.Length; branchIndex++)
                {
                    var branch = tree.Branches[branchIndex];

                    if (branch == null || branch.KeyNodes == null)
                    {
                        continue;
                    }

                    for (var keyIndex = 0; keyIndex < branch.KeyNodes.Length; keyIndex++)
                    {
                        var keyNode = branch.KeyNodes[keyIndex];

                        if (keyNode == null || save.GetSkillNodeRank(tree.CharacterId, keyNode.NodeId) <= 0)
                        {
                            continue;
                        }

                        ApplyEffects(snapshot, keyNode.Effects, 1);

                        if (keyNode.SubNodes == null)
                        {
                            continue;
                        }

                        for (var subIndex = 0; subIndex < keyNode.SubNodes.Length; subIndex++)
                        {
                            var subNode = keyNode.SubNodes[subIndex];

                            if (subNode != null)
                            {
                                ApplyEffects(snapshot, subNode.Effects, Mathf.Min(subNode.MaxRank, save.GetSkillNodeRank(tree.CharacterId, subNode.NodeId)));
                            }
                        }
                    }
                }
            }

            // Keystones are stored as bonus ids in the order chosen; each applies its bonus
            // KeystoneStrength times.
            for (var index = 0; index < save.AscensionChoices.Count; index++)
            {
                var bonus = tree.FindAscensionBonus(save.AscensionChoices[index]);

                if (bonus != null)
                {
                    snapshot.Apply(bonus.Effect, tree.KeystoneStrength);
                }
            }

            // Ring ranks: the bonus once per rank bought.
            for (var index = 0; index < save.AscensionNodeRanks.Count; index++)
            {
                var entry = save.AscensionNodeRanks[index];
                var bonus = tree.FindAscensionBonus(entry.BonusId);

                if (bonus != null)
                {
                    snapshot.Apply(bonus.Effect, entry.Rank);
                }
            }

            return snapshot;
        }

        private static void ApplyEffects(SkillModifierSnapshot snapshot, SkillEffectData[] effects, int rank)
        {
            if (effects == null || rank <= 0)
            {
                return;
            }

            for (var index = 0; index < effects.Length; index++)
            {
                snapshot.Apply(effects[index], rank);
            }
        }
    }
}
