using System.Diagnostics;
using System.Text;
using UnityEngine;

namespace Heartforge.Gameplay.Bosses
{
    // R2 (0.4.3): what each step of the boss-death frame costs. The autopilot switches it on and prints Steps in its
    // `HITCH boss_death` line; in a player build the calls compile to nothing.
    public static class BossDeathTimings
    {
        public static bool Enabled;

        private static readonly StringBuilder s_steps = new StringBuilder();
        private static double s_last;

        public static string Steps => s_steps.ToString();

        [Conditional("UNITY_EDITOR")]
        public static void Begin()
        {
            s_steps.Length = 0;
            s_last = Time.realtimeSinceStartupAsDouble;
        }

        // The time since Begin or the previous mark, under the name of the step that just ended.
        [Conditional("UNITY_EDITOR")]
        public static void Mark(string step)
        {
            if (!Enabled)
            {
                return;
            }

            var now = Time.realtimeSinceStartupAsDouble;
            s_steps.Append(s_steps.Length > 0 ? " " : string.Empty).Append(step).Append('=').Append(((now - s_last) * 1000d).ToString("0.0"));
            s_last = Time.realtimeSinceStartupAsDouble;
        }
    }
}
