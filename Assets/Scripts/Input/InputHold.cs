using System;
using UnityEngine;

namespace Heartforge.Input
{
    // A card over a screen that Confirm, Cancel or Pause closes (ScreenHints, playtest 2026-11-18
    // Q10): while Holder is set, those presses go to it and to nothing else. One key can fire two of
    // them in the same frame (Esc is Cancel and Pause), so the rest of that frame is held as well -
    // otherwise the second would close the screen under the card.
    public static class InputHold
    {
        private static int s_consumedFrame = -1;

        public static Action Holder;

        // Playtest 2026-11-22: while the boss's arrival scene plays, no input reaches the game -
        // movement, aim, fire and every button read as idle (BossIntroDirector sets it). The scene's
        // own skip reads the devices directly.
        public static bool GameplayLocked;

        // COOP_ONLINE step 7: online the pause menu runs over a running game; while it is open the
        // player's movement and held buttons read idle, but the menu's own buttons still work.
        public static bool ActionsLocked;

        // Statics outlive Play Mode in the Editor (as Time.timeScale did, GameplayTimeScaleGuard).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAtSessionStart()
        {
            Holder = null;
            GameplayLocked = false;
            ActionsLocked = false;
            s_consumedFrame = -1;
        }

        public static bool TryConsume()
        {
            if (Time.frameCount == s_consumedFrame)
            {
                return true;
            }

            var holder = Holder;

            if (holder == null)
            {
                return false;
            }

            s_consumedFrame = Time.frameCount;
            holder();
            return true;
        }
    }
}
