using System;

namespace Heartforge.Gameplay.Bosses
{
    public static class BossEvents
    {
        public static event Action<BossEventArgs> OnBossSpawned;

        public static event Action<BossEventArgs> OnBossPhaseChanged;

        // Slice 12 lists "Boss-Intro, Phasenwechsel, Grossangriff und Boss-Sieg" as the four
        // Audio event hooks. Three existed; this is the Grossangriff one. Raised at the start
        // of an attack windup, not when the shot lands, so the cue arrives with the telegraph
        // and is a warning rather than a report.
        public static event Action<BossEventArgs> OnBossHeavyAttack;

        public static event Action<BossEventArgs> OnBossDefeated;

        // Echoes (BOSS_ATTACKS 5-P2 A): the boss bar names the earlier boss's attack that comes next.
        public static event Action<string> OnBossAttackNamed;

        // Enrage (BOSS_ATTACKS 8): raised by the host's boss, and on a client by the host's message.
        public static event Action OnBossEnraged;

        // BOSS_HELPERS §3.3: the boss called helpers (phase start or reinforcement); host, and clients by RPC.
        public static event Action OnBossHelpersCalled;

        public static void RaiseBossHelpersCalled()
        {
            OnBossHelpersCalled?.Invoke();
        }

        public static void RaiseBossEnraged()
        {
            OnBossEnraged?.Invoke();
        }

        public static void RaiseBossAttackNamed(string label)
        {
            OnBossAttackNamed?.Invoke(label);
        }

        public static void RaiseBossSpawned(BossEventArgs eventArgs)
        {
            OnBossSpawned?.Invoke(eventArgs);
        }

        public static void RaiseBossPhaseChanged(BossEventArgs eventArgs)
        {
            OnBossPhaseChanged?.Invoke(eventArgs);
        }

        public static void RaiseBossHeavyAttack(BossEventArgs eventArgs)
        {
            OnBossHeavyAttack?.Invoke(eventArgs);
        }

        public static void RaiseBossDefeated(BossEventArgs eventArgs)
        {
#if UNITY_EDITOR
            if (BossDeathTimings.Enabled && OnBossDefeated != null)
            {
                foreach (Action<BossEventArgs> handler in OnBossDefeated.GetInvocationList())
                {
                    handler(eventArgs);
                    BossDeathTimings.Mark(handler.Method.DeclaringType.Name);
                }

                return;
            }
#endif
            OnBossDefeated?.Invoke(eventArgs);
        }
    }
}
