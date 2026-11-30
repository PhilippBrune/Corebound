using Heartforge.Gameplay.Combat;
using Heartforge.Settings;
using UnityEngine;

namespace Heartforge.Gameplay.Waves
{
    // Playtest 2026-11-17 (Q10, "hit effects heavier"): a crit holds the frame for 40 ms, a kill by
    // the player for 60 ms, scaled by Settings > Hit Stop. At most one every 0.3 s, so a fast weapon
    // that crits all the time does not turn into a slideshow. The slow-down itself goes through
    // GameplayTimeScaleGuard, the one owner of Time.timeScale.
    public sealed class HitStopDirector : MonoBehaviour
    {
        private const float CritSeconds = 0.04f;
        private const float KillSeconds = 0.06f;
        private const float CooldownSeconds = 0.3f;

        private SettingsManager _settings;
        private float _nextSettingsLookup;
        private float _readyAt;

#if UNITY_EDITOR
        public static int DebugHitStops;
#endif

        private void OnEnable()
        {
            CombatEvents.DamageTaken += OnDamageTaken;
            CombatEvents.CombatantDied += OnCombatantDied;
        }

        private void OnDisable()
        {
            CombatEvents.DamageTaken -= OnDamageTaken;
            CombatEvents.CombatantDied -= OnCombatantDied;
        }

        private void Update()
        {
            GameplayTimeScaleGuard.TickHitStop();
        }

        private void OnDamageTaken(DamageEventArgs eventArgs)
        {
            if (eventArgs.DamageContext.IsCritical && eventArgs.DamageContext.SourceType == DamageSourceType.Player)
            {
                Request(CritSeconds);
            }
        }

        private void OnCombatantDied(DeathEventArgs eventArgs)
        {
            if (eventArgs.DamageContext.SourceType == DamageSourceType.Player)
            {
                Request(KillSeconds);
            }
        }

        private void Request(float seconds)
        {
            if (Time.unscaledTime < _readyAt || Time.timeScale <= 0f)
            {
                return;
            }

            var intensity = Intensity;

            if (intensity <= 0f)
            {
                return;
            }

            _readyAt = Time.unscaledTime + CooldownSeconds;
            GameplayTimeScaleGuard.RequestHitStop(seconds * intensity);
#if UNITY_EDITOR
            DebugHitStops++;
#endif
        }

        private float Intensity
        {
            get
            {
                if (_settings == null && Time.unscaledTime >= _nextSettingsLookup)
                {
                    _nextSettingsLookup = Time.unscaledTime + 2f;
                    _settings = FindFirstObjectByType<SettingsManager>();
                }

                return _settings != null && _settings.RuntimeSettings != null ? _settings.RuntimeSettings.HitStopIntensity : 1f;
            }
        }
    }
}
