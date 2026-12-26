using System.Collections.Generic;
using Heartforge.Gameplay.Shared;
using Heartforge.SaveSystem;
using Heartforge.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.MetaProgression.SkillTree
{
    // The node graph from SKILL_TREE_NODE_GRAPH_2026-09-28: radial branches fanning from a central
    // portrait (N2), key-node positions authorable (N1), node state readable without colour alone
    // (N4).
    //
    // Playtest 2026-09-29: "I see the old and the new system for progression. It should be only
    // one." The first version drew the graph *behind* the old row list and left the list in charge
    // of selection and purchasing. On a branch tab the graph is now the whole interface: the
    // selected node carries a ring, the mouse selects and buys on it, and the stick moves across it
    // (MetaProgressionRouteTargetController, using SkillTreeGraphLayout for the same positions).
    //
    // Owner decision 2026-11-30: one Map instead of a tab per branch. All four branches are drawn
    // at full strength and answer the mouse; ProgressionMapView pans and zooms Root, so a pan never
    // rebuilds a node - Build runs only when the selection or the save changes.
    public sealed class SkillTreeGraphPresenter : MonoBehaviour
    {
        private const string KeyFramePath = "Assets/Art/UI/SkillTree/skill_node_key_frame.png";
        private const string SubFramePath = "Assets/Art/UI/SkillTree/skill_node_sub_frame.png";
        private const string LinkPath = "Assets/Art/UI/SkillTree/skill_link_segment.png";
        private const string PortraitFramePath = "Assets/Art/UI/SkillTree/character_portrait_frame.png";

        // Each file is a 911 px canvas with the art in only part of it: the sub-node frame fills
        // 44% of its width and the link 13% of its height, so drawn whole they rendered as dots
        // and hairlines. Cropped to their alpha bounds (bottom-left origin), measured 2026-09-29.
        private static readonly Rect KeyFrameRect = new Rect(120f, 79f, 671f, 753f);
        private static readonly Rect SubFrameRect = new Rect(251f, 251f, 402f, 399f);
        private static readonly Rect LinkRect = new Rect(88f, 396f, 733f, 120f);
        private static readonly Rect PortraitRect = new Rect(156f, 167f, 599f, 588f);

        private const float SelectionRingScale = 1.5f;
        // Midway between the portrait's edge and the first tier (SkillTreeGraphLayout.CentreGap).
        private const float RegionLabelRadius = 165f;

        private static readonly Color SelectionRingColor = new Color(1f, 0.95f, 0.75f, 1f);

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private readonly List<HitTarget> _hitTargets = new List<HitTarget>();

        private RectTransform _root;

        // Where the branch being drawn begins among _root's children; its links are moved there.
        private int _linkInsertIndex;

        // The graph content the map view moves and scales; null until the first Build.
        public RectTransform Root => _root;

        private readonly struct HitTarget
        {
            public HitTarget(RectTransform rect, int branchIndex, int keyIndex, int subIndex)
            {
                Rect = rect;
                BranchIndex = branchIndex;
                KeyIndex = keyIndex;
                SubIndex = subIndex;
            }

            public RectTransform Rect { get; }

            public int BranchIndex { get; }

            public int KeyIndex { get; }

            public int SubIndex { get; }
        }

        // area: the masked rectangle the graph sits in, centred.
        // selectedBranch / selectedKey / selectedSub: the node to ring; -1 for none.
        public void Build(
            RectTransform area,
            SkillTreeDefinitionData tree,
            MetaProgressionSaveData save,
            int selectedBranch,
            int selectedKey,
            int selectedSub)
        {
            Clear();

            if (area == null || tree == null || tree.Branches == null || tree.Branches.Length == 0)
            {
                return;
            }

            if (_root == null)
            {
                var rootObject = new GameObject("SkillTreeGraph", typeof(RectTransform));
                rootObject.transform.SetParent(area, false);
                _root = rootObject.GetComponent<RectTransform>();
                _root.anchorMin = new Vector2(0.5f, 0.5f);
                _root.anchorMax = new Vector2(0.5f, 0.5f);
                _root.pivot = new Vector2(0.5f, 0.5f);
                _root.sizeDelta = Vector2.zero;
            }

            // A camera on the board: the area's mask clips what the view has panned away.
            if (area.GetComponent<RectMask2D>() == null)
            {
                area.gameObject.AddComponent<RectMask2D>();
            }

            BuildPortrait(tree);

            for (var branchIndex = 0; branchIndex < tree.Branches.Length; branchIndex++)
            {
                var selected = branchIndex == selectedBranch;
                BuildBranch(tree, save, branchIndex, true, selected ? selectedKey : -1, selected ? selectedSub : -1);
                DrawRegionLabel(tree, branchIndex);
            }
        }

        // The branch's name between the portrait and its first tier, so the regions read without
        // the tabs that used to name them. Beside the axis link, not on it.
        private void DrawRegionLabel(SkillTreeDefinitionData tree, int branchIndex)
        {
            var branch = tree.Branches[branchIndex];

            if (branch == null)
            {
                return;
            }

            var axis = SkillTreeGraphLayout.BranchAxis(branchIndex, tree.Branches.Length);
            var vertical = Mathf.Abs(axis.y) >= Mathf.Abs(axis.x);
            var label = ProceduralUIBuilder.CreateText("Region_" + _spawned.Count, _root, 22, FontStyle.Bold,
                vertical ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, Color.Lerp(branch.AccentColor, Color.white, 0.35f));
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.text = branch.DisplayName.ToUpperInvariant();
            var outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(1.4f, -1.4f);
            var rect = label.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = vertical ? new Vector2(0f, 0.5f) : new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(vertical ? 220f : 170f, 30f);
            rect.anchoredPosition = axis * RegionLabelRadius + (vertical ? new Vector2(16f, 0f) : new Vector2(0f, 24f));
            _spawned.Add(label.gameObject);
        }

        private void BuildBranch(SkillTreeDefinitionData tree, MetaProgressionSaveData save, int branchIndex, bool active, int selectedKey, int selectedSub)
        {
            var branches = tree.Branches;
            var branch = branches[branchIndex];

            if (branch == null || branch.KeyNodes == null)
            {
                return;
            }

            var alpha = 1f;
            var previous = Vector2.zero;
            _linkInsertIndex = _root.childCount;
            var firstLinkStart = SkillTreeGraphLayout.BranchAxis(branchIndex, branches.Length) * (SkillTreeGraphLayout.PortraitSize * 0.5f);

            for (var keyIndex = 0; keyIndex < branch.KeyNodes.Length; keyIndex++)
            {
                var keyNode = branch.KeyNodes[keyIndex];

                if (keyNode == null)
                {
                    continue;
                }

                var keyPosition = SkillTreeGraphLayout.KeyNode(keyNode, branchIndex, branches.Length, keyIndex);
                var keyState = SkillTreeRules.ResolveKeyNodeState(save, tree, branch, keyNode);
                DrawLink(keyIndex == 0 ? firstLinkStart : previous, keyPosition, branch.AccentColor, keyState, alpha, 10f);
                previous = keyPosition;

                var subNodes = keyNode.SubNodes;

                if (subNodes != null)
                {
                    for (var subIndex = 0; subIndex < subNodes.Length; subIndex++)
                    {
                        var subNode = subNodes[subIndex];

                        if (subNode == null)
                        {
                            continue;
                        }

                        var subPosition = SkillTreeGraphLayout.SubNode(keyPosition, subIndex);
                        var subState = SkillTreeRules.ResolveSubNodeState(save, tree, keyNode, subNode);
                        var rank = save != null ? save.GetSkillNodeRank(tree.CharacterId, subNode.NodeId) : 0;
                        // Sub-nodes on the same side chain outwards from the key node.
                        var linkFrom = subIndex % 2 == 0 ? keyPosition : SkillTreeGraphLayout.SubNode(keyPosition, subIndex - 1);
                        DrawLink(linkFrom, subPosition, branch.AccentColor, subState, alpha, 7f);

                        if (keyIndex == selectedKey && subIndex == selectedSub)
                        {
                            DrawSelectionRing(subPosition, SkillTreeGraphLayout.SubNodeSize, SubFramePath);
                        }

                        var subRect = DrawNode(subPosition, SkillTreeGraphLayout.SubNodeSize, SubFramePath, branch.AccentColor, subState, alpha,
                            subNode.CostPerRank, rank, subNode.MaxRank, null, FirstEffect(subNode.Effects));

                        if (active)
                        {
                            _hitTargets.Add(new HitTarget(subRect, branchIndex, keyIndex, subIndex));
                        }
                    }
                }

                if (keyIndex == selectedKey && selectedSub < 0)
                {
                    DrawSelectionRing(keyPosition, SkillTreeGraphLayout.KeyNodeSize, KeyFramePath);
                }

                var keyRect = DrawNode(keyPosition, SkillTreeGraphLayout.KeyNodeSize, KeyFramePath, branch.AccentColor, keyState, alpha,
                    keyNode.Cost, 0, 0, null, FirstEffect(keyNode.Effects));

                if (active)
                {
                    _hitTargets.Add(new HitTarget(keyRect, branchIndex, keyIndex, -1));
                    DrawKeyName(keyPosition, keyNode.DisplayName, keyIndex == selectedKey && selectedSub < 0);
                }
            }

            DrawAscensionRing(tree, save, branchIndex, branch, previous, alpha, active, selectedKey, selectedSub);
        }

        // P7-3: the branch's Ascension bonuses one tier past its last key node, in gold. Dimmed and
        // showing the level cap until Ascension unlocks; afterwards each shows its rank, or its
        // price when it can be bought.
        private readonly List<AscensionBonusData> _ringBuffer = new List<AscensionBonusData>();
        private static readonly Color AscensionAccent = new Color(1f, 0.82f, 0.36f, 1f);

        private void DrawAscensionRing(SkillTreeDefinitionData tree, MetaProgressionSaveData save, int branchIndex, SkillBranchData branch,
            Vector2 lastKeyPosition, float alpha, bool active, int selectedKey, int selectedSub)
        {
            tree.CollectAscensionBonuses(branch.BranchId, _ringBuffer);
            var ringKey = branch.KeyNodes.Length;

            for (var slot = 0; slot < _ringBuffer.Count; slot++)
            {
                var bonus = _ringBuffer[slot];
                var position = SkillTreeGraphLayout.RingNode(branchIndex, tree.Branches.Length, ringKey, slot, _ringBuffer.Count);
                var state = SkillTreeRules.ResolveAscensionNodeState(save, bonus);
                var rank = save != null ? save.GetAscensionNodeRank(bonus.BonusId) : 0;
                var unlocked = state != SkillNodeState.LockedPrerequisite;
                DrawLink(lastKeyPosition, position, AscensionAccent, unlocked ? SkillNodeState.Available : SkillNodeState.LockedPrerequisite, alpha, 5f);

                if (selectedKey == ringKey && selectedSub == slot)
                {
                    DrawSelectionRing(position, SkillTreeGraphLayout.RingNodeSize, KeyFramePath);
                }

                // Rank when owned, price when it can be bought now, "70" while still locked by level.
                var caption = !unlocked
                    ? MetaProgressionSaveData.MaxLevel.ToString()
                    : rank > 0 ? rank.ToString() : SkillTreeDefinitionData.AscensionNodeCost(rank) + "AP";
                var rect = DrawNode(position, SkillTreeGraphLayout.RingNodeSize, KeyFramePath, AscensionAccent,
                    rank > 0 ? SkillNodeState.Purchased : state, alpha, 0, 0, 0, caption, bonus.Effect);

                if (active)
                {
                    _hitTargets.Add(new HitTarget(rect, branchIndex, ringKey, slot));
                }
            }
        }

        // Screen point to node, for the mouse.
        public bool TryHitNode(Vector2 screenPoint, out int branchIndex, out int keyIndex, out int subIndex)
        {
            for (var index = _hitTargets.Count - 1; index >= 0; index--)
            {
                var target = _hitTargets[index];

                if (target.Rect != null && RectTransformUtility.RectangleContainsScreenPoint(target.Rect, screenPoint, null))
                {
                    branchIndex = target.BranchIndex;
                    keyIndex = target.KeyIndex;
                    subIndex = target.SubIndex;
                    return true;
                }
            }

            branchIndex = -1;
            keyIndex = -1;
            subIndex = -1;
            return false;
        }

        // The drawn node, for the refused-press shake; null when it is not on the map.
        public RectTransform FindNode(int branchIndex, int keyIndex, int subIndex)
        {
            foreach (var target in _hitTargets)
            {
                if (target.BranchIndex == branchIndex && target.KeyIndex == keyIndex && target.SubIndex == subIndex)
                {
                    return target.Rect;
                }
            }

            return null;
        }

        // Every branch's extent together with the portrait, in graph units: how far the map pans.
        public Rect MeasureTree(SkillTreeDefinitionData tree)
        {
            var bounds = new Rect(-SkillTreeGraphLayout.PortraitSize * 0.5f, -SkillTreeGraphLayout.PortraitSize * 0.5f,
                SkillTreeGraphLayout.PortraitSize, SkillTreeGraphLayout.PortraitSize);

            for (var branchIndex = 0; tree != null && tree.Branches != null && branchIndex < tree.Branches.Length; branchIndex++)
            {
                var branch = MeasureBranch(tree, branchIndex);

                if (branch.width > 0f)
                {
                    bounds = Rect.MinMaxRect(Mathf.Min(bounds.xMin, branch.xMin), Mathf.Min(bounds.yMin, branch.yMin),
                        Mathf.Max(bounds.xMax, branch.xMax), Mathf.Max(bounds.yMax, branch.yMax));
                }
            }

            return bounds;
        }

        private void BuildPortrait(SkillTreeDefinitionData tree)
        {
            var sprite = LoadCropped(PortraitFramePath);
            var image = ProceduralUIBuilder.CreateImage("Portrait", _root, sprite, Color.white);
            image.raycastTarget = false;
            image.preserveAspect = true;
            var rect = image.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(SkillTreeGraphLayout.PortraitSize, SkillTreeGraphLayout.PortraitSize);
            _spawned.Add(image.gameObject);
            BuildPortraitContent(tree);
        }

        // CHARACTER_CLASSES_2026-09-30: every class has its own tree, so the portrait says whose
        // this is - the class's top-down sprite (the Vanguard's in the class colour until its own
        // art exists, as in the arena) and its name.
        private void BuildPortraitContent(SkillTreeDefinitionData tree)
        {
            var service = FindFirstObjectByType<MetaProgressionService>();
            var definition = service != null ? service.DefinitionData : null;
            var character = definition != null ? definition.FindCharacter(tree.CharacterId) : null;
            var own = character != null && !string.IsNullOrWhiteSpace(character.SpritePath) ? Heartforge.Gameplay.Shared.DebugSpriteFactory.LoadProjectSprite(character.SpritePath) : null;
            var sprite = own != null ? own : Heartforge.Gameplay.Shared.DebugSpriteFactory.LoadProjectSprite(DefaultPortraitSpritePath);

            if (sprite != null)
            {
                var figure = ProceduralUIBuilder.CreateImage("PortraitFigure", _root, sprite, own != null || character == null ? Color.white : character.Tint);
                figure.raycastTarget = false;
                figure.preserveAspect = true;
                var figureRect = figure.rectTransform;
                figureRect.anchorMin = new Vector2(0.5f, 0.5f);
                figureRect.anchorMax = new Vector2(0.5f, 0.5f);
                figureRect.pivot = new Vector2(0.5f, 0.5f);
                figureRect.anchoredPosition = new Vector2(0f, 10f);
                figureRect.sizeDelta = Vector2.one * (SkillTreeGraphLayout.PortraitSize * 0.95f);
                _spawned.Add(figure.gameObject);
            }

            var label = ProceduralUIBuilder.CreateText("PortraitName", _root, 16, FontStyle.Bold, TextAnchor.MiddleCenter, ProceduralUIBuilder.ResolveSecondaryTextColor());
            label.raycastTarget = false;
            label.text = character != null ? character.DisplayName : tree.CharacterName;
            var labelRect = label.rectTransform;
            labelRect.anchorMin = new Vector2(0.5f, 0.5f);
            labelRect.anchorMax = new Vector2(0.5f, 0.5f);
            labelRect.pivot = new Vector2(0.5f, 0.5f);
            labelRect.anchoredPosition = new Vector2(0f, -SkillTreeGraphLayout.PortraitSize * 0.32f);
            labelRect.sizeDelta = new Vector2(SkillTreeGraphLayout.PortraitSize, 24f);
            _spawned.Add(label.gameObject);
        }

        private const string DefaultPortraitSpritePath = "Assets/Art/Characters/Player/player_base_topdown.png";

        private void DrawLink(Vector2 from, Vector2 to, Color accent, SkillNodeState state, float alpha, float thickness)
        {
            var delta = to - from;
            var length = delta.magnitude;

            if (length < 1f)
            {
                return;
            }

            var sprite = LoadCropped(LinkPath);
            // Unique per link: ProceduralUIFactory reuses a child it finds by name, so a shared
            // name makes every link collapse onto one object.
            var image = ProceduralUIBuilder.CreateImage("Link_" + _spawned.Count, _root, sprite, WithAlpha(ResolveStateColor(accent, state, true), alpha));
            image.raycastTarget = false;
            image.type = Image.Type.Simple;
            var rect = image.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = (from + to) * 0.5f;
            rect.sizeDelta = new Vector2(length, thickness);
            rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            // Behind this branch's nodes. Each sub-node's link runs from the node before it, so
            // drawn on top it crossed that node's rank label ("3/3" read "c/3") and put a dot in
            // every key node (PROGRESSION_SCREEN section 2, bug). Not behind everything: the portrait
            // and the faint branches drawn before this one stay under it.
            rect.SetSiblingIndex(_linkInsertIndex);
            _spawned.Add(image.gameObject);
        }

        private void DrawSelectionRing(Vector2 position, float size, string framePath)
        {
            var image = ProceduralUIBuilder.CreateImage("Ring_" + _spawned.Count, _root, LoadCropped(framePath), SelectionRingColor);
            image.raycastTarget = false;
            image.preserveAspect = true;
            var rect = image.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = Vector2.one * (size * SelectionRingScale);
            _spawned.Add(image.gameObject);
        }

        private RectTransform DrawNode(
            Vector2 position,
            float size,
            string framePath,
            Color accent,
            SkillNodeState state,
            float alpha,
            int cost,
            int rank,
            int maxRank,
            string captionOverride = null,
            SkillEffectData effect = null)
        {
            var sprite = LoadCropped(framePath);
            var image = ProceduralUIBuilder.CreateImage("Node_" + _spawned.Count, _root, sprite, WithAlpha(ResolveStateColor(accent, state, false), alpha));
            image.raycastTarget = false;
            image.preserveAspect = true;
            var rect = image.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(size, size);
            _spawned.Add(image.gameObject);

            // N4: state has to be readable without colour. Owned nodes show their rank, buyable
            // ones show their price, and locked ones a dash - so the graph still parses in
            // greyscale.
            var caption = state == SkillNodeState.Purchased
                ? (maxRank > 0 ? rank + "/" + maxRank : "•")
                : (state == SkillNodeState.Available || state == SkillNodeState.Unaffordable
                    ? (maxRank > 0 && rank > 0 ? rank + "/" + maxRank : cost.ToString())
                    : "-");

            var textColor = state == SkillNodeState.Unaffordable ? new Color(1f, 0.55f, 0.45f, 1f) : Color.white;

            // P2-1: the stat the node changes, from the card stat icons (Asset 118) - one icon
            // language for cards and tree, so "which node is crit" is a look, not a hover. The
            // caption moves under the icon.
            var iconSprite = effect != null ? Heartforge.UI.Cards.CardStatIconAtlas.Resolve(SkillEffectText.Stat(effect.Target)) : null;

            if (iconSprite != null)
            {
                var locked = state == SkillNodeState.LockedPrerequisite || state == SkillNodeState.LockedParent || state == SkillNodeState.LockedBranchSpend;
                var icon = ProceduralUIBuilder.CreateImage("NodeIcon_" + _spawned.Count, rect, iconSprite, WithAlpha(Color.white, alpha * (locked ? 0.4f : 1f)));
                icon.raycastTarget = false;
                icon.preserveAspect = true;
                var iconRect = icon.rectTransform;
                iconRect.anchorMin = new Vector2(0.2f, 0.34f);
                iconRect.anchorMax = new Vector2(0.8f, 0.9f);
                iconRect.offsetMin = Vector2.zero;
                iconRect.offsetMax = Vector2.zero;
            }

            var label = ProceduralUIBuilder.CreateText("NodeLabel_" + _spawned.Count, rect, Mathf.RoundToInt(size * (iconSprite != null ? 0.24f : 0.36f)),
                FontStyle.Bold, iconSprite != null ? TextAnchor.LowerCenter : TextAnchor.MiddleCenter, WithAlpha(textColor, alpha));
            label.raycastTarget = false;
            ProceduralUIBuilder.StretchToParent(label.rectTransform);

            if (iconSprite != null)
            {
                label.rectTransform.offsetMin = new Vector2(0f, size * 0.06f);
                var outline = label.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
                outline.effectDistance = new Vector2(1.2f, -1.2f);
            }
            // Captions only on the active branch: on a dimmed one they are noise at the edge of
            // the view, and the node's tint already says owned, open or locked.
            label.text = alpha >= 0.99f ? captionOverride ?? caption : string.Empty;
            return rect;
        }

        // Key-node names for the active branch only, beside the row so they never sit on the next
        // tier. Sub-node names live in the details column; forty labels would bury the shape.
        private void DrawKeyName(Vector2 keyPosition, string displayName, bool selected)
        {
            var axis = keyPosition.sqrMagnitude > 0.0001f ? keyPosition.normalized : Vector2.up;
            var across = new Vector2(-axis.y, axis.x);

            // Prefer the right-hand side for a vertical branch and underneath for a horizontal one.
            if (Mathf.Abs(across.x) >= Mathf.Abs(across.y) ? across.x < 0f : across.y > 0f)
            {
                across = -across;
            }

            var clearance = SkillTreeGraphLayout.SubNodeOuterOffset + SkillTreeGraphLayout.SubNodeSize * 0.5f + 8f;
            var horizontal = Mathf.Abs(across.x) >= Mathf.Abs(across.y);
            // Beside a vertical branch a name has the whole side to itself; under a horizontal one
            // it shares the width of one tier with its neighbours, so it wraps into that width.
            var label = ProceduralUIBuilder.CreateText("KeyName_" + _spawned.Count, _root, horizontal ? 20 : 16, selected ? FontStyle.Bold : FontStyle.Normal,
                horizontal ? TextAnchor.MiddleLeft : TextAnchor.UpperCenter,
                selected ? SelectionRingColor : ProceduralUIBuilder.ResolveSecondaryTextColor());
            label.raycastTarget = false;
            label.text = displayName;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            var rect = label.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = horizontal ? new Vector2(0f, 0.5f) : new Vector2(0.5f, 1f);
            rect.sizeDelta = horizontal ? new Vector2(230f, 28f) : new Vector2(SkillTreeGraphLayout.TierStep - 6f, 44f);
            rect.anchoredPosition = keyPosition + across * clearance;
            _spawned.Add(label.gameObject);
        }

        private static SkillEffectData FirstEffect(SkillEffectData[] effects)
        {
            return effects != null && effects.Length > 0 ? effects[0] : null;
        }

        // One branch's extent in graph units: its key nodes, sub-nodes, Ascension ring and
        // key-node names, each with its node's size around it.
        private Rect MeasureBranch(SkillTreeDefinitionData tree, int branchIndex)
        {
            var branch = tree.Branches[branchIndex];
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);

            void Include(Vector2 point, float radius)
            {
                min = Vector2.Min(min, point - Vector2.one * radius);
                max = Vector2.Max(max, point + Vector2.one * radius);
            }

            if (branch == null || branch.KeyNodes == null)
            {
                return new Rect(Vector2.zero, Vector2.zero);
            }

            for (var keyIndex = 0; keyIndex < branch.KeyNodes.Length; keyIndex++)
            {
                var keyNode = branch.KeyNodes[keyIndex];

                if (keyNode == null)
                {
                    continue;
                }

                var keyPosition = SkillTreeGraphLayout.KeyNode(keyNode, branchIndex, tree.Branches.Length, keyIndex);
                Include(keyPosition, SkillTreeGraphLayout.KeyNodeSize * 0.5f);

                // The name beside a vertical branch or under a horizontal one.
                var axis = keyPosition.sqrMagnitude > 0.0001f ? keyPosition.normalized : Vector2.up;
                var horizontal = Mathf.Abs(axis.y) >= Mathf.Abs(axis.x);
                Include(keyPosition + (horizontal ? Vector2.right * 300f : Vector2.down * 110f), 10f);

                for (var subIndex = 0; keyNode.SubNodes != null && subIndex < keyNode.SubNodes.Length; subIndex++)
                {
                    Include(SkillTreeGraphLayout.SubNode(keyPosition, subIndex), SkillTreeGraphLayout.SubNodeSize * 0.5f);
                }
            }

            tree.CollectAscensionBonuses(branch.BranchId, _ringBuffer);

            for (var slot = 0; slot < _ringBuffer.Count; slot++)
            {
                Include(SkillTreeGraphLayout.RingNode(branchIndex, tree.Branches.Length, branch.KeyNodes.Length, slot, _ringBuffer.Count), SkillTreeGraphLayout.RingNodeSize * 0.5f);
            }

            return min.x > max.x ? new Rect(Vector2.zero, Vector2.zero) : Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static Sprite LoadCropped(string path)
        {
            var rect = path == KeyFramePath ? KeyFrameRect
                : path == SubFramePath ? SubFrameRect
                : path == LinkPath ? LinkRect
                : PortraitRect;
            return DebugSpriteFactory.LoadProjectSpriteRect(path, rect) ?? DebugSpriteFactory.LoadProjectSprite(path);
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            return new Color(color.r, color.g, color.b, color.a * alpha);
        }

        private static Color ResolveStateColor(Color accent, SkillNodeState state, bool isLink)
        {
            switch (state)
            {
                case SkillNodeState.Purchased:
                    return isLink ? accent : new Color(accent.r, accent.g, accent.b, 1f);
                case SkillNodeState.Available:
                    return isLink ? new Color(accent.r, accent.g, accent.b, 0.6f) : Color.Lerp(accent, Color.white, 0.35f);
                case SkillNodeState.Unaffordable:
                    return new Color(0.62f, 0.62f, 0.66f, isLink ? 0.35f : 0.85f);
                default:
                    // Locked: dimmed and near-empty, distinct from unaffordable, which Progression.md
                    // requires explicitly.
                    return new Color(0.3f, 0.32f, 0.36f, isLink ? 0.25f : 0.55f);
            }
        }

        public void Clear()
        {
            _hitTargets.Clear();

            for (var index = 0; index < _spawned.Count; index++)
            {
                var spawned = _spawned[index];

                if (spawned == null)
                {
                    continue;
                }

                // Destroy is deferred to end of frame and ProceduralUIFactory reuses a child it
                // finds by name - so without renaming, deactivating and detaching first, a rebuild
                // in the same frame re-attaches its new nodes to the doomed old ones and the whole
                // graph vanishes (CLAUDE.md, engine gotchas).
                spawned.name += "_Discarded";
                spawned.SetActive(false);
                spawned.transform.SetParent(null, false);
                Destroy(spawned);
            }

            _spawned.Clear();
        }

        public void SetVisible(bool visible)
        {
            if (_root != null && _root.gameObject.activeSelf != visible)
            {
                _root.gameObject.SetActive(visible);
            }
        }
    }
}
