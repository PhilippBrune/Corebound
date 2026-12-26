using Heartforge.Gameplay.Cards;

namespace Heartforge.UI.MainMenu
{
    public enum RecordsCardGroup
    {
        All,
        Status,
        Weapons,
        WeaponMods,
        Tower,
        Resource,
        Support,
        Team,
        Class,
        Missing
    }

    // Records > Cards (0.4.4 G11): which cards the two chip rows let through. Groups follow the card's tags and may
    // overlap; every card is in at least one of them (RecordsCardFilterTests).
    public static class RecordsCardFilter
    {
        public const int AllRarities = -1;
        public const int RarityCount = 4;
        public const int GroupCount = (int)RecordsCardGroup.Missing + 1;

        public static bool Matches(RecordsCardEntry entry, int rarity, RecordsCardGroup group)
        {
            return (rarity == AllRarities || (int)entry.Card.Rarity == rarity) && MatchesGroup(entry.Card, entry.Collected, group);
        }

        private static bool MatchesGroup(CardData card, bool collected, RecordsCardGroup group)
        {
            switch (group)
            {
                case RecordsCardGroup.Status:
                    return card.HasTag(CardTagType.StatusEffect) || card.HasTag(CardTagType.Burn) || card.HasTag(CardTagType.Freeze)
                        || card.HasTag(CardTagType.Poison) || card.HasTag(CardTagType.Shock) || card.HasTag(CardTagType.Bleed);
                case RecordsCardGroup.Weapons:
                    return card.IsWeaponCard;
                case RecordsCardGroup.WeaponMods:
                    return !card.IsWeaponCard && (card.HasTag(CardTagType.Weapon) || card.HasTag(CardTagType.Projectile) || card.HasTag(CardTagType.Critical));
                case RecordsCardGroup.Tower:
                    return card.HasTag(CardTagType.Tower);
                case RecordsCardGroup.Resource:
                    return card.HasTag(CardTagType.Resource);
                case RecordsCardGroup.Support:
                    // The untagged cards (Sure Footing, Brace for Impact) are about staying alive.
                    return card.HasTag(CardTagType.Support) || card.HasTag(CardTagType.Summon) || card.Tags == null || card.Tags.Length == 0;
                case RecordsCardGroup.Team:
                    return card.IsCoopOnly;
                case RecordsCardGroup.Class:
                    return card.IsClassCard;
                case RecordsCardGroup.Missing:
                    return !collected;
                default:
                    return true;
            }
        }

        public static string GroupLabel(RecordsCardGroup group)
        {
            switch (group)
            {
                case RecordsCardGroup.Status:
                    return LocalizationService.Resolve("Status", "Status");
                case RecordsCardGroup.Weapons:
                    return LocalizationService.Resolve("Weapons", "Waffen");
                case RecordsCardGroup.WeaponMods:
                    return LocalizationService.Resolve("Weapon mods", "Waffen-Mods");
                case RecordsCardGroup.Tower:
                    return LocalizationService.Resolve("Towers", "Türme");
                case RecordsCardGroup.Resource:
                    return LocalizationService.Resolve("Resource", "Ressource");
                case RecordsCardGroup.Support:
                    return LocalizationService.Resolve("Support", "Support");
                case RecordsCardGroup.Team:
                    return LocalizationService.Resolve("Team", "Team");
                case RecordsCardGroup.Class:
                    return LocalizationService.Resolve("Class", "Klasse");
                case RecordsCardGroup.Missing:
                    return LocalizationService.Resolve("Missing", "Fehlend");
                default:
                    return LocalizationService.Resolve("All", "Alle");
            }
        }

        public static string RarityLabel(int rarity)
        {
            return rarity == AllRarities ? LocalizationService.Resolve("All", "Alle") : Heartforge.UI.Cards.CardFacePresentation.RarityLabel((CardRarity)rarity);
        }
    }
}
