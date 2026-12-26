using UnityEngine;

namespace Heartforge.Gameplay.Waves
{
    // God-object refactor step 1 (OPEN_TOPICS 2.3, closed; the 2026-09-29 OPEN_TOPICS in git history): the pause/overlay seam, taken at its invariant
    // rather than at its UI.
    //
    // The reason that seam was chosen first is that it carries exactly one rule: **only one thing in
    // this project may ever hold Time.timeScale at 0, and it must always give it back.** That rule
    // was previously expressed as two bare assignments inside a 1600-line presenter, a hundred lines
    // apart, with twenty-five call sites in between able to route past them. Every timeScale bug
    // this project has had came from that shape - including the one on 2026-09-25 that froze the
    // autopilot in front of a tutorial beat, and the run-timer trap that followed it.
    //
    // Moving the UI out of WaveStatePresenter is the larger remaining job. Moving the invariant out
    // is the part that makes the rest safe to do incrementally: once ownership lives here, a later
    // extraction that forgets to restore timeScale fails loudly instead of silently freezing a run.
    public static class GameplayTimeScaleGuard
    {
        private static object _holder;

        // Autopilot "fast" (owner 2026-12-15): the speed an unfrozen game runs at. Only an Editor autopilot run
        // sets it above 1; physics and projectiles step on fixedDeltaTime, so a run plays the same, just sooner.
#if UNITY_EDITOR
        public const string FastSessionKey = "Heartforge.Autopilot.Fast";
        public static float BaseScale => Mathf.Max(1f, UnityEditor.SessionState.GetFloat(FastSessionKey, 1f));
#else
        public const float BaseScale = 1f;
#endif

        public static bool IsHeld => _holder != null;

        // Who currently holds the freeze, for diagnostics. Named rather than boolean because "the
        // game is frozen and nothing on screen explains why" is the failure this is guarding.
        public static string HolderName => _holder != null ? _holder.ToString() : "none";

        // Returns false when someone else already holds it. Callers are expected to treat that as
        // "do not open" rather than forcing their way in - which is exactly what
        // WaveStatePresenter.TryShowTutorialBeat already does, and why a tutorial beat correctly
        // waits behind the pause menu.
        public static bool TryAcquire(object holder)
        {
            if (holder == null || (_holder != null && !ReferenceEquals(_holder, holder) && !IsHeldByRemote))
            {
                return false;
            }

            _holder = holder;
            _hitStopUntil = 0f;
            Time.timeScale = 0f;
            return true;
        }

        public static void Release(object holder)
        {
            if (_holder == null || !ReferenceEquals(_holder, holder))
            {
                return;
            }

            _holder = null;
            Time.timeScale = BaseScale;
        }

        // COOP_ONLINE, "freeze for all, for now" (owner, 2026-11-24): another copy of an online run holds
        // its freeze and this one waits with it (NetSession). A screen of this copy may take over from
        // that hold; the hold comes back once the screen closes, if the other copy still holds.
        public static readonly object RemoteHolder = new RemoteHold();

        public static bool IsHeldByRemote => ReferenceEquals(_holder, RemoteHolder);

        public static bool IsHeldLocally => _holder != null && !IsHeldByRemote;

        private sealed class RemoteHold
        {
            public override string ToString() => "another player (online)";
        }

        // A scene change or a domain reload can destroy the holder without it releasing, which
        // would strand the next run at timeScale 0 with no way back. Called on run start.
        public static void ForceRelease()
        {
            _holder = null;
            _hitStopUntil = 0f;
            Time.timeScale = BaseScale;
        }

        // Playtest 2026-11-17 (Q10): a hit-stop slows the game almost to a halt for a few tens of
        // milliseconds on a crit or a kill. It never stands in for the freeze above - while
        // something holds that, a hit-stop is ignored, and acquiring it cancels a running one.
        private const float HitStopTimeScale = 0.05f;
        private static float _hitStopUntil;

        public static void RequestHitStop(float seconds)
        {
            // COOP_ONLINE N6: no slow motion online; one copy cannot slow the others' time.
            if (_holder != null || seconds <= 0f || Heartforge.Gameplay.Coop.Online.NetSession.IsRunning)
            {
                return;
            }

            _hitStopUntil = Mathf.Max(_hitStopUntil, Time.unscaledTime + seconds);
            Time.timeScale = HitStopTimeScale;
        }

        // Called every frame by HitStopDirector.
        public static void TickHitStop()
        {
            if (_hitStopUntil <= 0f || Time.unscaledTime < _hitStopUntil)
            {
                return;
            }

            _hitStopUntil = 0f;

            if (_holder == null)
            {
                Time.timeScale = BaseScale;
            }
        }

        // Every session starts unfrozen. In the Editor, Time.timeScale outlives Play Mode: stopping
        // Play while a pause, reward or tutorial beat held the freeze started the next session -
        // main menu included - at 0, where anything on scaled time waits forever (2026-10-01: three
        // autopilot runs sat at "Press Start" until this). ForceRelease on run start never helped
        // the menu, which comes first.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnSessionStart()
        {
            ForceRelease();
        }
    }
}
