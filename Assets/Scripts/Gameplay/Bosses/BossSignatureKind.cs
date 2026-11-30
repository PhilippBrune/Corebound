namespace Heartforge.Gameplay.Bosses
{
    // A boss phase's signature move (Specs/DIY/BOSS_ATTACKS_2026-11-04.md, the recommended set): one
    // new question on top of the phase's base pattern - a lane, a gap, cover, a safe spot, the towers
    // or the Core to protect. BossSignatureRunner plays them.
    //
    // Append-only: serialized by index in the BossPhase assets.
    public enum BossSignatureKind
    {
        None = 0,
        ForgeCharge = 1,
        HammerAndSparks = 2,
        ContainmentBeam = 3,
        TowerSurge = 4,
        ScrapGolems = 5,
        JunkRain = 6,
        FrostLanes = 7,
        FlashFreeze = 8,
        CoreSiphon = 9,
        Echoes = 10
    }
}
