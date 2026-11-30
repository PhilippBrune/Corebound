using System.Globalization;
using System.Threading;
using UnityEngine;

namespace Heartforge.UI
{
    // Numbers in the game's own format, not the PC's. Unity runs on the OS culture, so on a German
    // Windows every ToString without a culture printed a decimal comma - "x1,25" on the HUD, "3,2" and
    // "0,10s" in Progression - while text built with InvariantCulture (the card numbers) printed a
    // point, in the same English or German game (COMBAT_HUD_READABILITY suggestion 7, PROGRESSION_SCREEN
    // section 2). Set once before the first scene loads, the whole game formats one way.
    //
    // Safe because nothing in Assets/Scripts parses a number with the current culture: saves go
    // through JsonUtility, which is culture-invariant either way (checked 2026-10-21).
    public static class GameCulture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void UseInvariantNumbers()
        {
            var invariant = CultureInfo.InvariantCulture;
            CultureInfo.DefaultThreadCurrentCulture = invariant;
            CultureInfo.DefaultThreadCurrentUICulture = invariant;
            Thread.CurrentThread.CurrentCulture = invariant;
            Thread.CurrentThread.CurrentUICulture = invariant;
        }
    }
}
