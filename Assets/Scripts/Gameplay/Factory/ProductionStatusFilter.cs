namespace Heartforge.Gameplay.Factory
{
    // Slice 17 P2 (FACTORY_CHAINS 2026-12-07): which statuses an EnemyKilled node asks of its victim.
    // No Shock: it is an instant chain, not a state the victim still carries when it dies.
    [System.Flags]
    public enum ProductionStatusFilter
    {
        None = 0,
        Burn = 1,
        Poison = 2,
        Bleed = 4,
        Freeze = 8,
    }
}
