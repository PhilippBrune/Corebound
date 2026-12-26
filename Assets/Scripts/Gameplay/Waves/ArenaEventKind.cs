namespace Heartforge.Gameplay.Waves
{
    // ARENA_EVENTS_2026-12-09 §3.3: one kind per stage, in stage order. Append-only (saved in assets).
    public enum ArenaEventKind
    {
        None = 0,
        SlagSpill = 1,
        ContainmentBreach = 2,
        ScrapRain = 3,
        Whiteout = 4,
        CoreFlux = 5
    }
}
