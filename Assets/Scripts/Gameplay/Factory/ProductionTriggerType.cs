namespace Heartforge.Gameplay.Factory
{
    // Deliberately limited to the three triggers the first vertical slice scopes in
    // (Docs/07_DESIGN_DECISIONS.md, Factory section). ResourceConversion and any trigger beyond
    // these three (e.g. OnCardApplied) are explicitly out of scope for this slice.
    public enum ProductionTriggerType
    {
        EnemyKilled,
        TowerPulse,
        WaveCompleted,

        // Appended 2026-12-08 (Slice 17 P2, FACTORY_CHAINS): a player's critical hit on an enemy or
        // boss; the node's _triggerEveryNth makes it "every 10th crit". Serialized by index: append only.
        CriticalHit,
    }
}
