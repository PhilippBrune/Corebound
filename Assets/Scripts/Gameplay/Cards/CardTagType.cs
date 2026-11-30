namespace Heartforge.Gameplay.Cards
{
    public enum CardTagType
    {
        Weapon,
        Projectile,
        Tower,
        Resource,
        StatusEffect,
        Burn,
        Freeze,
        Critical,

        // Appended 2026-09-29 (C4-1). The icon sheet grows a third row for these; until that art
        // exists CardTagIconAtlas falls back to the nearest existing icon.
        Poison,
        Shock,
        Support,
        Summon,
        // Appended 2026-11-12 (STATUS_EFFECTS S4); no icon cell yet, so it borrows Status's (Asset 119).
        Bleed,
        // Appended 2026-11-23 (COOP_CARDS C6): team cards, offered in co-op runs only.
        Team
    }
}