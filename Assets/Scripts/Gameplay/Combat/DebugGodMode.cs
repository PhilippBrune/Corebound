using UnityEngine;

namespace Heartforge.Gameplay.Combat
{
    // Owner request 2026-09-21: "for debugging create a god mode where neither player nor core
    // loses life."
    //
    // The reason this exists is the vision's own open question: Section 10 targets a 60-70 minute
    // run, and no full five-stage run has ever been played end to end, so that figure is a guess.
    // Timing one requires surviving one, and surviving one requires either skill the harness does
    // not have or invulnerability. This is the cheaper half of that problem.
    //
    // Deliberately a damage veto rather than a health top-up: healing back to full after each hit
    // would still fire every damage event, every hit reaction, every Core-critical warning, and the
    // run would not be representative. Refusing the damage at the source keeps the run quiet.
    //
    // Off by default, toggled with F8, and it announces itself on screen the entire time it is on.
    // An invisible god mode is a way to accidentally balance the game around an invulnerable player.
    //
    // Editor and development builds only (owner 2026-10-18: "Für das Release muss der God mode
    // disabled sein"). A release build - what goes to Steam - compiles every entry point to "off",
    // so neither F8 nor any caller can switch it on, and no Steam achievement can be earned
    // invulnerable. The autopilot's god variants run in the Editor and keep working.
    public static class DebugGodMode
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public static bool IsAvailable => true;
#else
        public static bool IsAvailable => false;
#endif

        public static bool IsEnabled { get; private set; }

        public static void Toggle()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            IsEnabled = !IsEnabled;
            Debug.Log("[GodMode] " + (IsEnabled ? "ON - player and Core take no damage" : "OFF"));
#endif
        }

        public static void SetEnabled(bool enabled)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            IsEnabled = enabled;
#endif
        }

        // Autopilot "strongN" (owner 2026-11-25: a mortal boss test dealt too little damage to finish):
        // the player's and the towers' hits on enemies and bosses count N times. Editor only, cleared
        // when Play ends.
        public const string StrongSessionKey = "Heartforge.Autopilot.Strong";

#if UNITY_EDITOR
        public static float PlayerDamageMultiplier => Mathf.Max(1f, UnityEditor.SessionState.GetFloat(StrongSessionKey, 1f));
#else
        public const float PlayerDamageMultiplier = 1f;
#endif

        // Autopilot "notowers" (2026-12-07): the build gate still makes the run place towers, so their hits count
        // for nothing instead; enemies then reach the Core and Endless's per-round damage factor shows on real
        // hits. Editor only, cleared when Play ends.
        public const string NoTowersSessionKey = "Heartforge.Autopilot.NoTowers";

#if UNITY_EDITOR
        public static bool TowersSilenced => UnityEditor.SessionState.GetBool(NoTowersSessionKey, false);
#else
        public const bool TowersSilenced = false;
#endif

        // -netgod (owner 2026-12-05): an online test client's own player takes no damage, in a release
        // build too, so a test client stays up as a target (the Mortar test). Only while the copy follows
        // a host; a -netgod process records no achievements (AchievementLedger.Award).
        public static readonly bool NetGodRequested = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-netgod") >= 0;

        public static bool NetGodActive => NetGodRequested && Heartforge.Gameplay.Coop.Online.NetSession.IsFollower;

        // The player's own entry points: everything above, plus -netgod.
        public static bool ShouldIgnorePlayerDamage(DamageSourceType sourceType)
        {
            return ShouldIgnoreDamage(sourceType) || (NetGodActive && sourceType != DamageSourceType.Player);
        }

        // Called from every damage entry point. Returns true when the hit should be discarded.
        public static bool ShouldIgnoreDamage(DamageSourceType sourceType)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Only incoming damage is vetoed. The player's own damage must still land, or nothing
            // ever dies and the run cannot progress at all - which defeats the purpose.
            return IsEnabled && sourceType != DamageSourceType.Player;
#else
            return false;
#endif
        }
    }

    // Separate from the static above so the toggle key and the on-screen banner have somewhere to
    // live. Sits on CombatRuntime alongside the other debug aids.
    public sealed class DebugGodModeController : MonoBehaviour
    {
        private void Update()
        {
            if (!DebugGodMode.IsAvailable)
            {
                return;
            }

            var keyboard = UnityEngine.InputSystem.Keyboard.current;

            // Raw Keyboard polling rather than the InputReader, matching the F9/F10 debug
            // stage-select: a development aid must never consume or compete with a real gameplay
            // binding. Function keys are also the only keys that sit in the same physical place on
            // every keyboard layout, which matters on the QWERTZ keyboard this project is built on.
            if (keyboard != null && keyboard.f8Key.wasPressedThisFrame)
            {
                DebugGodMode.Toggle();
            }
        }

        private void OnGUI()
        {
            if (!DebugGodMode.IsEnabled || Heartforge.DebugOverlay.Hidden)
            {
                return;
            }

            const float width = 260f;
            const float height = 24f;
            var rect = new Rect(8f, 8f, width, height);
            var previousColor = GUI.color;
            GUI.color = new Color(0.5f, 0f, 0f, 0.7f);
            GUI.Box(rect, GUIContent.none);
            GUI.color = previousColor;
            GUI.Label(new Rect(rect.x + 8f, rect.y + 3f, width - 16f, height), "GOD MODE  ·  F8 to disable");
        }
    }
}
