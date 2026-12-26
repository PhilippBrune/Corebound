using System;
using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Weapons;

namespace Heartforge.UI.Cards
{
    // What the run looks like from an offered card's point of view: which cards and tags the build
    // already has, how many copies of each weapon are equipped, and what the modifiers add up to.
    // Gathered once per refresh (FromRun) or written by hand in a test.
    public sealed class CardFaceContext
    {
        // Declared before Empty: static fields initialise in order, and Empty's constructor reads them.
        private static readonly Dictionary<string, int> NoCounts = new Dictionary<string, int>();
        private static readonly Dictionary<CardTagType, int> NoTags = new Dictionary<CardTagType, int>();

        public static readonly CardFaceContext Empty = new CardFaceContext(null, null, null, false, 0, null);

        private readonly IReadOnlyDictionary<string, int> _ownedCopies;
        private readonly IReadOnlyDictionary<CardTagType, int> _ownedTags;
        private readonly IReadOnlyDictionary<string, int> _equippedWeaponCopies;
        private readonly Func<CardEffectKey, float> _currentTotal;
        private readonly Func<string, bool> _isCollected;
        private readonly Func<CardData, int> _perCardCount;

        // Without a collection to ask (tests, previews) every card counts as collected: no mark.
        public bool IsCollected(string cardId) => _isCollected == null || _isCollected(cardId);

        public CardFaceContext(
            IReadOnlyDictionary<string, int> ownedCopies,
            IReadOnlyDictionary<CardTagType, int> ownedTags,
            IReadOnlyDictionary<string, int> equippedWeaponCopies,
            bool loadoutFull,
            int setBonusCopyDiscount,
            Func<CardEffectKey, float> currentTotal,
            Func<string, bool> isCollected = null,
            Func<CardData, int> perCardCount = null)
        {
            _isCollected = isCollected;
            _perCardCount = perCardCount;
            _ownedCopies = ownedCopies ?? NoCounts;
            _ownedTags = ownedTags ?? NoTags;
            _equippedWeaponCopies = equippedWeaponCopies ?? NoCounts;
            LoadoutFull = loadoutFull;
            SetBonusCopyDiscount = setBonusCopyDiscount;
            _currentTotal = currentTotal;
        }

        public bool LoadoutFull { get; }

        // The Vanguard counts one copy more toward every Set Bonus (CharacterEffects).
        public int SetBonusCopyDiscount { get; }

        public int OwnedCopies(string cardId)
        {
            return cardId != null && _ownedCopies.TryGetValue(cardId, out var count) ? count : 0;
        }

        public int OwnedTagCount(CardTagType tag)
        {
            return _ownedTags.TryGetValue(tag, out var count) ? count : 0;
        }

        public int EquippedCopies(string weaponId)
        {
            return weaponId != null && _equippedWeaponCopies.TryGetValue(weaponId, out var count) ? count : 0;
        }

        public float CurrentTotal(CardEffectKey key)
        {
            return _currentTotal != null ? _currentTotal(key) : key.Identity;
        }

        // 0.4.2 D2: the cards a per-card legendary would count in this hand (CardService.PerCardCount).
        public int PerCardCount(CardData card)
        {
            return _perCardCount != null ? _perCardCount(card) : 0;
        }

        public static CardFaceContext FromRun(CardService cards, WeaponLoadoutRuntime loadout)
        {
            if (cards == null)
            {
                return Empty;
            }

            var copies = new Dictionary<string, int>();
            var tags = new Dictionary<CardTagType, int>();
            var selected = cards.SelectedCards;

            for (var index = 0; index < selected.Count; index++)
            {
                var card = selected[index];

                if (card == null)
                {
                    continue;
                }

                copies[card.CardId] = (copies.TryGetValue(card.CardId, out var owned) ? owned : 0) + 1;

                if (card.Tags == null)
                {
                    continue;
                }

                for (var tagIndex = 0; tagIndex < card.Tags.Length; tagIndex++)
                {
                    var tag = card.Tags[tagIndex];
                    tags[tag] = (tags.TryGetValue(tag, out var count) ? count : 0) + 1;
                }
            }

            var weapons = new Dictionary<string, int>();

            if (loadout != null)
            {
                var equipped = loadout.EquippedWeapons;

                for (var index = 0; index < equipped.Count; index++)
                {
                    if (equipped[index] != null)
                    {
                        var id = equipped[index].WeaponId;
                        weapons[id] = (weapons.TryGetValue(id, out var count) ? count : 0) + 1;
                    }
                }
            }

            return new CardFaceContext(copies, tags, weapons, loadout != null && loadout.IsFull, Heartforge.Gameplay.Combat.CharacterEffects.SetBonusCopyDiscount, cards.CurrentTotal,
                cards.IsInCollection, card => CardService.PerCardCount(card, selected));
        }

        // The loadout lives on the player, which is also the card service's weapon grant handler.
        public static WeaponLoadoutRuntime ResolveLoadout(CardService cards)
        {
            var player = cards != null ? cards.WeaponGrantHandler as Heartforge.Gameplay.Combat.PlayerCombatController : null;
            return player != null ? player.Loadout : null;
        }
    }

    // Builds a CardFaceModel from the card, the rarity it is offered at and the run.
    // REWARD_SHOP_READABILITY_2026-10-19: P2-1 (hero value and up to three effect lines), P3-1
    // (stack/set badges, the before -> after preview), P1-1 (the rarity word on the ribbon).
    public static class CardFacePresentation
    {
        public const int MaxLines = 3;
        public const int MaxChips = 3;
        private const string Arrow = " → ";
        private const string PreviewSeparator = "     ";

        public static CardFaceModel Build(CardData card, CardRarity rarity, CardFaceContext context)
        {
            if (card == null)
            {
                return null;
            }

            context = context ?? CardFaceContext.Empty;
            var all = CardEffectDescriber.DescribeLines(card, card.IsWeaponCard ? (int)rarity : 0);
            var lines = SelectFaceLines(all, card.IsWeaponCard, out var hidden);
            var heroKind = CardFaceHeroKind.None;
            var hero = default(CardEffectLine);

            if (card.IsWeaponCard)
            {
                heroKind = CardFaceHeroKind.Weapon;
            }
            else if (TryFindHero(all, out hero))
            {
                heroKind = CardFaceHeroKind.Stat;
            }
            else if (all.Count > 0)
            {
                hero = all[0];
                heroKind = CardFaceHeroKind.Text;
            }

            var chips = BuildChips(card, context);
            var badge = ResolveBadge(card, context);
            var preview = BuildPreview(card, heroKind, hero, all, chips, context);
            return new CardFaceModel(card.DisplayName, rarity, RarityLabel(rarity), heroKind, hero, card.GrantedWeapon, lines, chips, badge, Prose(card), preview, default, hidden,
                !context.IsCollected(card.CardId));
        }

        // PLAYTEST_2026-12-09 E7: a team card says on its face that it is shared, ahead of its own prose.
        public static string TeamLine => LocalizationService.Resolve("Team card - helps you and your teammates.", "Teamkarte - hilft dir und deinen Mitspielern.");

        private static string Prose(CardData card)
        {
            if (!card.HasTag(CardTagType.Team))
            {
                return card.Description;
            }

            return string.IsNullOrWhiteSpace(card.Description) ? TeamLine : TeamLine + " " + card.Description;
        }

        // A relic on the reward screen's card face (OTHER_MENUS P3-1): the Legendary frame, "Relic"
        // on the ribbon, the strongest effect as the hero number, the effects as lines.
        public static CardFaceModel BuildRelic(Heartforge.Gameplay.Relics.RelicData relic, bool evolved)
        {
            if (relic == null)
            {
                return null;
            }

            var all = CardEffectDescriber.DescribeEffectLines(evolved ? relic.EvolvedEffects : relic.Effects, relic.WeaponModifiers);

            // D7 (playtest 2026-12-17): the choice screen shows the face's lines but not the prose, so an
            // evolving relic names its condition on a line of its own, always on the face.
            if (!evolved && relic.IsEvolving)
            {
                all.Insert(Math.Min(all.Count, MaxLines - 1), EvolutionLine(relic.EvolutionCondition, relic.EvolutionThreshold));
            }

            var lines = SelectFaceLines(all, false, out var hidden);
            var heroKind = TryFindHero(all, out var hero) ? CardFaceHeroKind.Stat : all.Count > 0 ? CardFaceHeroKind.Text : CardFaceHeroKind.None;

            if (heroKind == CardFaceHeroKind.Text)
            {
                hero = all[0];
            }

            return new CardFaceModel(evolved ? relic.EvolvedDisplayName : relic.DisplayName, CardRarity.Legendary,
                LocalizationService.Resolve("Relic", "Relikt"), heroKind, hero, null, lines, CardFaceModel.NoChips, default,
                evolved ? relic.EvolvedDescription : relic.Description, string.Empty, default, hidden);
        }

        // "Evolves after" + "8 waves": label and value, so the face reads it as one sentence.
        public static CardEffectLine EvolutionLine(Heartforge.Gameplay.Relics.RelicEvolutionCondition condition, int threshold)
        {
            var label = LocalizationService.Resolve("Evolves after", "Entwickelt sich nach");
            string value;

            switch (condition)
            {
                case Heartforge.Gameplay.Relics.RelicEvolutionCondition.WavesCleared:
                    value = threshold + LocalizationService.Resolve(" waves", " Wellen");
                    break;
                case Heartforge.Gameplay.Relics.RelicEvolutionCondition.RangedEnemiesKilled:
                    value = threshold + LocalizationService.Resolve(" ranged kills", " Fernkampf-Kills");
                    break;
                default:
                    value = threshold.ToString();
                    break;
            }

            return new CardEffectLine(CardStat.Signature, value, label, CardEffectPolarity.Neutral, label + " " + value, CardEffectKey.None, 0f);
        }

        // A tower upgrade offer in the shop has no card behind it; its face carries the upgrade's
        // own description and the upgrade icon.
        public static CardFaceModel BuildTowerUpgrade(string title, string description)
        {
            return new CardFaceModel(title, CardRarity.Common, RarityLabel(CardRarity.Common), CardFaceHeroKind.TowerUpgrade, default, null,
                CardFaceModel.NoLines, CardFaceModel.NoChips, default, description, string.Empty, default);
        }

        // An Alloy unlock on the Progression shelf (2026-11-30). The frame says how big a purchase it
        // is (UnlockRarity), the hero slot names the system it adds to - or shows the weapon - and
        // the summary sits on the face. cost <= 0: earned elsewhere (the weapon mounts), no price.
        public static CardFaceModel BuildUnlock(string title, string targetSystem, string summary, CardStat icon, int cost, int wallet,
            bool owned, string requirement = "", WeaponData weapon = null)
        {
            var blocked = !owned && !string.IsNullOrEmpty(requirement);
            var badge = owned ? new CardFaceBadge(CardFaceBadgeKind.Owned, LocalizationService.Resolve("OWNED", "BESESSEN"))
                : blocked ? new CardFaceBadge(CardFaceBadgeKind.Locked, LocalizationService.Resolve("LOCKED", "GESPERRT"))
                : default;
            var hero = new CardEffectLine(icon, string.Empty, targetSystem, CardEffectPolarity.Neutral, targetSystem, CardEffectKey.None, 0f);
            var prose = blocked ? LocalizationService.Resolve("Needs ", "Braucht ") + requirement + ".  " + summary : summary;
            var price = owned || blocked || cost <= 0 ? default : new CardFacePrice(cost, wallet);
            return new CardFaceModel(title, UnlockRarity(cost), LocalizationService.Resolve("Unlock", "Freischaltung"),
                weapon != null ? CardFaceHeroKind.Weapon : CardFaceHeroKind.Text, hero, weapon,
                CardFaceModel.NoLines, CardFaceModel.NoChips, badge, prose, string.Empty, price);
        }

        // One Alloy upgrade track of one weapon or tower: the value now and after the next rank as
        // the hero, the ranks as pips, the item's name on the ribbon. The frame climbs with the
        // rank (UpgradeRarity), so a nearly finished track stands out on the shelf.
        public static CardFaceModel BuildUpgrade(string itemName, string trackName, CardStat stat, string now, string next,
            int rank, int maxRank, int cost, int wallet, bool locked)
        {
            var atMax = maxRank > 0 && rank >= maxRank;
            var hero = new CardEffectLine(stat, atMax ? now : now + Arrow + next,
                atMax ? LocalizationService.Resolve("at the last rank", "auf dem letzten Rang") : LocalizationService.Resolve("now → next rank", "jetzt → nächster Rang"),
                CardEffectPolarity.Gain, string.Empty, CardEffectKey.None, 0f);
            var ranks = new CardEffectLine(stat, rank + "/" + maxRank, RankPips(rank, maxRank), CardEffectPolarity.Neutral, string.Empty, CardEffectKey.None, 0f);
            var badge = atMax ? new CardFaceBadge(CardFaceBadgeKind.Owned, LocalizationService.Resolve("MAX", "MAX"))
                : locked ? new CardFaceBadge(CardFaceBadgeKind.Locked, LocalizationService.Resolve("LOCKED", "GESPERRT"))
                : default;
            var price = atMax || locked ? default : new CardFacePrice(cost, wallet);
            return new CardFaceModel(trackName, UpgradeRarity(rank, maxRank), itemName, CardFaceHeroKind.Stat, hero, null,
                new[] { ranks }, CardFaceModel.NoChips, badge, string.Empty, string.Empty, price);
        }

        // Unlock prices run 20-120 Alloy: the cheap starters Common, the 35-60 weapons Rare, the
        // 80 status/loadout tier Epic, the last weapon mount Legendary.
        public static CardRarity UnlockRarity(int cost)
        {
            return cost <= 30 ? CardRarity.Common : cost <= 60 ? CardRarity.Rare : cost <= 100 ? CardRarity.Epic : CardRarity.Legendary;
        }

        // Untouched Common, under half Rare, past half Epic, finished Legendary.
        public static CardRarity UpgradeRarity(int rank, int maxRank)
        {
            if (rank <= 0 || maxRank <= 0)
            {
                return CardRarity.Common;
            }

            return rank >= maxRank ? CardRarity.Legendary : rank * 2 < maxRank ? CardRarity.Rare : CardRarity.Epic;
        }

        // Filled squares for the ranks bought, pale ones for the rest - rich text, on the cream face.
        public static string RankPips(int rank, int maxRank)
        {
            var filled = Math.Max(0, Math.Min(rank, maxRank));
            return "<color=#A2561C>" + new string('■', filled) + "</color><color=#C9BFAE>" + new string('■', Math.Max(0, maxRank - filled)) + "</color>";
        }

        // The footer under the cards, the same on both screens: what the card changes for the
        // build, the effects the face had no room for, then the authored prose. Rich text.
        public static string FooterText(CardFaceModel model)
        {
            if (model == null)
            {
                return string.Empty;
            }

            var lines = new List<string>(3);

            if (model.Preview.Length > 0)
            {
                lines.Add("<b>" + model.Preview + "</b>");
            }

            if (model.HiddenSentences.Length > 0)
            {
                lines.Add(LocalizationService.Resolve("Also: ", "Außerdem: ") + model.HiddenSentences);
            }

            // A face without effect lines (a tower upgrade) already carries its prose.
            if (!string.IsNullOrWhiteSpace(model.Prose) && model.Lines.Count > 0)
            {
                lines.Add("<i>" + model.Prose + "</i>");
            }

            return string.Join("\n", lines);
        }

        public static string RarityLabel(CardRarity rarity)
        {
            switch (rarity)
            {
                case CardRarity.Rare:
                    return LocalizationService.Resolve("Rare", "Selten");
                case CardRarity.Epic:
                    return LocalizationService.Resolve("Epic", "Episch");
                case CardRarity.Legendary:
                    return LocalizationService.Resolve("Legendary", "Legendär");
                default:
                    return LocalizationService.Resolve("Common", "Gewöhnlich");
            }
        }

        // D8 (playtest 2026-12-17): players read a "Weapon" chip as "this card is a weapon", so a
        // card that only strengthens weapons reads "Weapon mod". The tag itself stays Weapon, so
        // reward weights, class favours and synergy counts are unchanged.
        public static string TagLabel(CardTagType tag, bool grantsWeapon)
        {
            switch (tag)
            {
                case CardTagType.Weapon:
                    return grantsWeapon ? LocalizationService.Resolve("Weapon", "Waffe") : LocalizationService.Resolve("Weapon mod", "Waffen-Mod");
                case CardTagType.Projectile:
                    return LocalizationService.Resolve("Projectile", "Projektil");
                case CardTagType.Tower:
                    return LocalizationService.Resolve("Tower", "Turm");
                case CardTagType.Resource:
                    return LocalizationService.Resolve("Resource", "Ressource");
                case CardTagType.StatusEffect:
                    return LocalizationService.Resolve("Status", "Status");
                case CardTagType.Burn:
                    return LocalizationService.Resolve("Burn", "Brand");
                case CardTagType.Freeze:
                    return LocalizationService.Resolve("Freeze", "Frost");
                case CardTagType.Critical:
                    return LocalizationService.Resolve("Critical", "Kritisch");
                case CardTagType.Poison:
                    return LocalizationService.Resolve("Poison", "Gift");
                case CardTagType.Shock:
                    return LocalizationService.Resolve("Shock", "Schock");
                case CardTagType.Support:
                    return LocalizationService.Resolve("Support", "Support");
                case CardTagType.Summon:
                    return LocalizationService.Resolve("Summon", "Beschwörung");
                case CardTagType.Bleed:
                    return LocalizationService.Resolve("Bleed", "Blutung");
                case CardTagType.Team:
                    return LocalizationService.Resolve("Team", "Team");
                default:
                    return tag.ToString();
            }
        }

        // At most MaxLines on the face; the rest go to the footer, so no effect is ever unseen
        // (review 2026-10-20: a magazine line pushed a weapon's "burns on hit" off the card). A
        // weapon keeps damage and interval, then what makes it different - status, pierce, innate
        // effects - before its magazine.
        public static List<CardEffectLine> SelectFaceLines(List<CardEffectLine> all, bool isWeapon, out string hiddenSentences)
        {
            var ordered = all;

            if (isWeapon && all.Count > MaxLines)
            {
                ordered = new List<CardEffectLine>(all.Count);

                for (var rank = 0; rank <= 2; rank++)
                {
                    foreach (var line in all)
                    {
                        if (WeaponLineRank(line.Stat) == rank)
                        {
                            ordered.Add(line);
                        }
                    }
                }
            }

            if (ordered.Count <= MaxLines)
            {
                hiddenSentences = string.Empty;
                return ordered;
            }

            var shown = ordered.GetRange(0, MaxLines);
            var rest = new List<string>(ordered.Count - MaxLines);

            for (var index = MaxLines; index < ordered.Count; index++)
            {
                rest.Add(ordered[index].Sentence);
            }

            hiddenSentences = string.Join("  ·  ", rest);
            return shown;
        }

        // 0: damage, interval and the status a weapon applies (a Scorcher is its burn); 1: pierce
        // and innate effects; 2: the magazine.
        private static int WeaponLineRank(CardStat stat)
        {
            switch (stat)
            {
                case CardStat.Damage:
                case CardStat.FireRate:
                case CardStat.Burn:
                case CardStat.Freeze:
                    return 0;
                case CardStat.Reload:
                    return 2;
                default:
                    return 1;
            }
        }

        private static bool TryFindHero(List<CardEffectLine> lines, out CardEffectLine hero)
        {
            for (var index = 0; index < lines.Count; index++)
            {
                if (lines[index].HasValue)
                {
                    hero = lines[index];
                    return true;
                }
            }

            hero = default;
            return false;
        }

        private static IReadOnlyList<CardFaceChip> BuildChips(CardData card, CardFaceContext context)
        {
            var tags = card.Tags;

            if (tags == null || tags.Length == 0)
            {
                return CardFaceModel.NoChips;
            }

            var chips = new List<CardFaceChip>(MaxChips);

            for (var index = 0; index < tags.Length && chips.Count < MaxChips; index++)
            {
                if (!ContainsTag(chips, tags[index]))
                {
                    chips.Add(new CardFaceChip(tags[index], TagLabel(tags[index], card.IsWeaponCard), context.OwnedTagCount(tags[index])));
                }
            }

            return chips;
        }

        private static bool ContainsTag(List<CardFaceChip> chips, CardTagType tag)
        {
            for (var index = 0; index < chips.Count; index++)
            {
                if (chips[index].Tag == tag)
                {
                    return true;
                }
            }

            return false;
        }

        public static CardFaceBadge ResolveBadge(CardData card, CardFaceContext context)
        {
            if (card.IsWeaponCard)
            {
                // Suggestion 11: on the card itself, not as a banner over the whole screen.
                if (context.LoadoutFull)
                {
                    // One word fits the badge; the footer says the rest ("Loadout full: replaces a slot you choose").
                    return new CardFaceBadge(CardFaceBadgeKind.Replaces, LocalizationService.Resolve("REPLACES", "ERSETZT"));
                }

                var equipped = context.EquippedCopies(card.GrantedWeapon.WeaponId);

                if (equipped == 0)
                {
                    return new CardFaceBadge(CardFaceBadgeKind.New, LocalizationService.Resolve("NEW", "NEU"));
                }

                var stack = "×" + equipped + Arrow + "×" + (equipped + 1);
                return ReachesSetTier(card.GrantedWeapon, equipped, context.SetBonusCopyDiscount, out _)
                    ? new CardFaceBadge(CardFaceBadgeKind.Set, stack + " SET")
                    : new CardFaceBadge(CardFaceBadgeKind.Stack, stack);
            }

            var owned = context.OwnedCopies(card.CardId);
            return owned == 0
                ? new CardFaceBadge(CardFaceBadgeKind.New, LocalizationService.Resolve("NEW", "NEU"))
                : new CardFaceBadge(CardFaceBadgeKind.Stack, "×" + owned + Arrow + "×" + (owned + 1));
        }

        // Whether one more copy lifts the weapon into a Set Bonus tier it does not have yet.
        public static bool ReachesSetTier(WeaponData weapon, int equippedCopies, int copyDiscount, out WeaponSetBonusData reached)
        {
            reached = null;

            if (weapon == null)
            {
                return false;
            }

            var before = WeaponSetBonusResolver.FindTier(weapon, EffectiveCopies(equippedCopies, copyDiscount), out _);
            var after = WeaponSetBonusResolver.FindTier(weapon, EffectiveCopies(equippedCopies + 1, copyDiscount), out _);

            if (after == null || after == before)
            {
                return false;
            }

            reached = after;
            return true;
        }

        // The same count WeaponSetBonusResolver uses (without the largest-stack focus bonus, which
        // depends on the other stacks and only ever adds).
        private static int EffectiveCopies(int copies, int discount)
        {
            return copies >= 2 ? Math.Min(WeaponSetBonusResolver.ArsenalDistinctWeapons, copies + discount) : copies;
        }

        private static string BuildPreview(CardData card, CardFaceHeroKind heroKind, CardEffectLine hero, List<CardEffectLine> all, IReadOnlyList<CardFaceChip> chips, CardFaceContext context)
        {
            var parts = new List<string>(3);

            if (card.ScalesPerCard)
            {
                AddPerCardPreview(parts, card, all, context);
                return string.Join(PreviewSeparator, parts);
            }

            if (card.IsWeaponCard)
            {
                AddWeaponPreview(parts, card, context);
            }
            // R3.1 (E6): one shield; a further copy only shortens its recharge, so say by how much.
            else if (!hero.Key.IsNone && hero.Key.Kind == CardEffectKey.CardEffectKind && hero.Key.Target == (int)CardEffectTarget.ShieldStacks)
            {
                var held = (int)Math.Round(context.CurrentTotal(hero.Key));

                if (held >= 1)
                {
                    parts.Add(LocalizationService.Resolve("Your copy ", "Deine Kopie ") + (held + 1) + LocalizationService.Resolve(": recharge ", ": Aufladung ")
                        + CardEffectDescriber.ShieldRecharge(held) + Arrow + CardEffectDescriber.ShieldRecharge(held + 1));
                }
            }
            // "Every Nth shot" has no total worth printing: the smallest N wins, a second copy
            // changes nothing ("5th -> 5th") and none owned is "off", not "0th".
            else if (heroKind == CardFaceHeroKind.Stat && !hero.Key.IsNone && hero.Polarity != CardEffectPolarity.Neutral && hero.Key.Combine != CardEffectCombine.Min)
            {
                var before = context.CurrentTotal(hero.Key);
                var after = before;

                for (var index = 0; index < all.Count; index++)
                {
                    if (all[index].Key.Matches(hero.Key))
                    {
                        after = hero.Key.Apply(after, all[index].Amount);
                    }
                }

                parts.Add(LocalizationService.Resolve("Your build: ", "Dein Build: ") + hero.Label + " "
                    + CardEffectDescriber.DescribeTotal(hero.Key, before).Value + Arrow + CardEffectDescriber.DescribeTotal(hero.Key, after).Value);
            }
            // R2.7 (PLAYTEST_2026-12-22): Ring Discharge copies ring sooner - the copies held and the N this one makes.
            else if (heroKind == CardFaceHeroKind.Text && hero.Key.Kind == CardEffectKey.WeaponModifierKind
                && hero.Key.Target == (int)WeaponModifierTarget.FullRing && hero.Amount >= 2f)
            {
                var before = context.CurrentTotal(hero.Key);
                var after = (int)hero.Key.Apply(before, hero.Amount);
                var from = before >= 2f ? (int)before + LocalizationService.Resolve("th", ".") + Arrow : string.Empty;
                parts.Add(LocalizationService.Resolve("You hold " + context.OwnedCopies(card.CardId) + ": every ", "Du hast " + context.OwnedCopies(card.CardId) + ": jede ")
                    + from + after + LocalizationService.Resolve("th volley", ". Salve"));
            }

            // A synergy is only news when the build already has the tag.
            if (chips.Count > 0 && chips[0].IsLit)
            {
                // German does not compound a tag into "Waffe-Karten"; it quotes it.
                parts.Add(LocalizationService.Resolve(chips[0].Label + " cards ", "Karten „" + chips[0].Label + "“ ") + chips[0].OwnedCount + Arrow + (chips[0].OwnedCount + 1));
            }

            return string.Join(PreviewSeparator, parts);
        }

        // 0.4.2 D2: "You hold 3 Resource cards: +18% weapon damage" - the count and what it makes, before the pick.
        private static void AddPerCardPreview(List<string> parts, CardData card, List<CardEffectLine> all, CardFaceContext context)
        {
            var count = context.PerCardCount(card);
            var type = TagLabel(card.PerCardOfTags[0], false);
            var effects = new List<string>(all.Count);

            foreach (var line in all)
            {
                if (line.Key.IsNone)
                {
                    continue;
                }

                var total = line.Key.Identity;

                for (var copy = 0; copy < count; copy++)
                {
                    total = line.Key.Apply(total, line.Amount);
                }

                var described = CardEffectDescriber.DescribeTotal(line.Key, total);
                effects.Add(described.HasValue ? described.Value + " " + described.Label : described.Sentence);
            }

            parts.Add(LocalizationService.Resolve("You hold " + count + " " + type + " cards: ", "Du hast " + count + " Karten „" + type + "“: ")
                + string.Join(", ", effects) + (count >= card.PerCardCap ? LocalizationService.Resolve(" (max)", " (Maximum)") : string.Empty));
        }

        private static void AddWeaponPreview(List<string> parts, CardData card, CardFaceContext context)
        {
            var weapon = card.GrantedWeapon;
            var equipped = context.EquippedCopies(weapon.WeaponId);
            // "x0 -> x1" read oddly for a weapon the player does not have yet.
            var text = equipped == 0
                ? weapon.DisplayName + LocalizationService.Resolve(": first copy", ": erste Kopie")
                : weapon.DisplayName + " ×" + equipped + Arrow + "×" + (equipped + 1);

            if (ReachesSetTier(weapon, equipped, context.SetBonusCopyDiscount, out var reached))
            {
                text += LocalizationService.Resolve("  ·  set bonus: ", "  ·  Set-Bonus: ") + reached.DisplayName;
            }
            else
            {
                WeaponSetBonusResolver.FindTier(weapon, EffectiveCopies(equipped + 1, context.SetBonusCopyDiscount), out var next);

                if (next != null)
                {
                    // RequiredCopies counts the Vanguard's extra copy; the player counts equipped ones.
                    var needed = Math.Max(2, next.RequiredCopies - context.SetBonusCopyDiscount);
                    text += LocalizationService.Resolve("  ·  next set bonus at ×", "  ·  nächster Set-Bonus ab ×") + needed;
                }
            }

            parts.Add(text);

            if (context.LoadoutFull)
            {
                parts.Add(LocalizationService.Resolve("Loadout full: replaces a slot you choose", "Loadout voll: ersetzt einen Platz deiner Wahl"));
            }
        }
    }
}
