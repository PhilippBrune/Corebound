namespace Heartforge.UI.MainMenu
{
    public enum MainMenuRoute
    {
        Continue,
        NewRun,
        Tutorial,
        Settings,
        MetaProgression,
        Quit,

        // Appended 2026-09-22 (Save_and_Architecture.md, "Drei Profile"). Never inserted: MenuEntryData and
        // MainMenuRoutePanelData serialize this enum by index.
        Profile,

        // Appended 2026-09-28 (run history D7-1). Same rule as Profile above: MenuEntryData and
        // MainMenuRoutePanelData serialize this enum by index, so a new route goes on the end.
        Records,

        // Appended 2026-11-18 (Specs/Endless_and_Heat.md), same rule as above.
        Endless,

        // MULTIPLAYER (owner, 2026-11-23): the co-op lobby, local and Remote Play Together.
        Coop
    }
}