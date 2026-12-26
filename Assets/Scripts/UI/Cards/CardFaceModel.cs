using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Weapons;

namespace Heartforge.UI.Cards
{
    public enum CardFaceHeroKind
    {
        None,
        Stat,
        Text,
        Weapon,
        TowerUpgrade
    }

    public enum CardFaceBadgeKind
    {
        None,
        New,
        Stack,
        Set,
        Replaces,
        // The Progression shelf (2026-11-30): an unlock already bought, an upgrade at its last rank,
        // and one that cannot be bought yet.
        Owned,
        Locked
    }

    public readonly struct CardFaceChip
    {
        public CardFaceChip(CardTagType tag, string label, int ownedCount)
        {
            Tag = tag;
            Label = label ?? string.Empty;
            OwnedCount = ownedCount;
        }

        public CardTagType Tag { get; }

        public string Label { get; }

        // Cards with this tag already in the build. A lit chip says "this joins something you have".
        public int OwnedCount { get; }

        public bool IsLit => OwnedCount > 0;
    }

    public readonly struct CardFaceBadge
    {
        public CardFaceBadge(CardFaceBadgeKind kind, string text)
        {
            Kind = kind;
            Text = text ?? string.Empty;
        }

        public CardFaceBadgeKind Kind { get; }

        public string Text { get; }
    }

    public readonly struct CardFacePrice
    {
        public CardFacePrice(int cost, int wallet)
        {
            HasPrice = true;
            Cost = cost;
            Missing = cost > wallet ? cost - wallet : 0;
        }

        public bool HasPrice { get; }

        public int Cost { get; }

        public int Missing { get; }

        public bool IsAffordable => HasPrice && Missing == 0;
    }

    // Everything one card face shows, decided in plain C# (CardFacePresentation) so it can be
    // tested without a scene; CardFaceView only draws it. REWARD_SHOP_READABILITY_2026-10-19, build
    // step 2.
    public sealed class CardFaceModel
    {
        public static readonly IReadOnlyList<CardEffectLine> NoLines = new CardEffectLine[0];
        public static readonly IReadOnlyList<CardFaceChip> NoChips = new CardFaceChip[0];

        public CardFaceModel(
            string title,
            CardRarity rarity,
            string rarityLabel,
            CardFaceHeroKind heroKind,
            CardEffectLine hero,
            WeaponData weapon,
            IReadOnlyList<CardEffectLine> lines,
            IReadOnlyList<CardFaceChip> chips,
            CardFaceBadge badge,
            string prose,
            string preview,
            CardFacePrice price,
            string hiddenSentences = "",
            bool firstFind = false)
        {
            FirstFind = firstFind;
            Title = title ?? string.Empty;
            Rarity = rarity;
            RarityLabel = rarityLabel ?? string.Empty;
            HeroKind = heroKind;
            Hero = hero;
            Weapon = weapon;
            Lines = lines ?? NoLines;
            Chips = chips ?? NoChips;
            Badge = badge;
            Prose = prose ?? string.Empty;
            Preview = preview ?? string.Empty;
            Price = price;
            HiddenSentences = hiddenSentences ?? string.Empty;
        }

        public string Title { get; }

        // Playtest 2026-11-22: this profile has never taken the card - "FIRST FIND" beside the badge.
        public bool FirstFind { get; }

        public CardRarity Rarity { get; }

        public string RarityLabel { get; }

        public CardFaceHeroKind HeroKind { get; }

        // The card's main number ("+12%" over "crit chance"), for HeroKind Stat and Text.
        public CardEffectLine Hero { get; }

        // For HeroKind Weapon: whose icon the card shows.
        public WeaponData Weapon { get; }

        // At most CardFacePresentation.MaxLines, in the describer's order (the hero is the first line
        // with a number, which is usually the first line).
        public IReadOnlyList<CardEffectLine> Lines { get; }

        // The effects that did not fit on the face, as footer sentences ("pierces 1  ·  burns").
        public string HiddenSentences { get; }

        public IReadOnlyList<CardFaceChip> Chips { get; }

        public CardFaceBadge Badge { get; }

        // The authored description. It moved off the card into the footer; a card with no effect
        // lines (a tower upgrade) shows it on the face instead.
        public string Prose { get; }

        // What taking this card changes for the build ("crit chance +12% -> +24%"), for the footer.
        public string Preview { get; }

        public CardFacePrice Price { get; }

        // Records (0.4.4 G11): the card itself, without what taking it would change for a run.
        public CardFaceModel WithoutOffer()
        {
            return new CardFaceModel(Title, Rarity, RarityLabel, HeroKind, Hero, Weapon, Lines, Chips, default, Prose, string.Empty, default, HiddenSentences);
        }

        public CardFaceModel WithPrice(CardFacePrice price)
        {
            return new CardFaceModel(Title, Rarity, RarityLabel, HeroKind, Hero, Weapon, Lines, Chips, Badge, Prose, Preview, price, HiddenSentences);
        }
    }
}
