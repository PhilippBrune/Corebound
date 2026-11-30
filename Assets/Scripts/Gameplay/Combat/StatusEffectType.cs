namespace Heartforge.Gameplay.Combat
{
    public enum StatusEffectType
    {
        Burn,
        Freeze,

        // Appended 2026-09-29 (NEW_CARD_MECHANICS, C2-2): damage over time like Burn - one
        // non-stacking effect that re-applying refreshes - with a longer, lower tick.
        Poison,

        // Appended 2026-11-12 (STATUS_EFFECTS S3): five ticks, then one hit worth two; a running
        // bleed is not restarted by another hit.
        Bleed
    }
}