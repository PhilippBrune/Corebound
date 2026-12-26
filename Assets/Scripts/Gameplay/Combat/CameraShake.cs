using Heartforge.Settings;
using UnityEngine;

namespace Heartforge.Gameplay.Combat
{
    // Gives Input_and_Settings.md's Screen Shake Intensity accessibility option a real effect: a short,
    // small kick on the Main Camera whenever the Player or the Core takes damage, scaled by the
    // player's chosen intensity (0 = fully off, matching the accessibility requirement that this
    // be disable-able).
    public sealed class CameraShake : MonoBehaviour
    {
        [SerializeField] private SettingsManager _settingsManager;
        [SerializeField] private float _hitShakeMagnitude = 0.14f;
        [SerializeField] private float _hitShakeDurationSeconds = 0.12f;

        private const float BigHitShare = 0.08f;
        private const float FullShakeShare = 0.2f;

        private float _shakeTimer;
        private float _currentMagnitude;

        // CameraFollowController adds this to the position it sets. Both used to write the camera's
        // position in LateUpdate in no set order, so whichever ran last decided whether a hit shook.
        public Vector3 Offset { get; private set; }

        private void OnEnable()
        {
            CombatEvents.DamageTaken += OnDamageTaken;
        }

        private void OnDisable()
        {
            CombatEvents.DamageTaken -= OnDamageTaken;
            Offset = Vector3.zero;
        }

        private void OnDamageTaken(DamageEventArgs eventArgs)
        {
            if (eventArgs.Target == null)
            {
                return;
            }

            var isPlayer = eventArgs.Target.GetComponent<PlayerCombatController>() != null;
            var isCore = eventArgs.Target.name == CombatHitReceiver.CoreAnchorObjectName;

            if (!isPlayer && !isCore)
            {
                return;
            }

            // Playtest 2026-11-17 (Q10): only big hits shake - every chip of damage did, so the
            // shake said nothing. A hit worth 8 % of the health it hit shakes; a fifth, at full size.
            var amount = eventArgs.DamageContext.Amount;
            var share = amount / Mathf.Max(0.01f, eventArgs.RemainingHealth + amount);

            if (share < BigHitShare)
            {
                return;
            }

            Kick(_hitShakeMagnitude * Mathf.Clamp01(share / FullShakeShare), _hitShakeDurationSeconds);
        }

        // Also the boss's landing (BossIntroDirector). Scaled by the Screen Shake setting.
        public void Kick(float magnitude, float durationSeconds)
        {
            var intensity = _settingsManager != null && _settingsManager.RuntimeSettings != null
                ? _settingsManager.RuntimeSettings.ScreenShakeIntensity
                : 1f;

            if (intensity <= 0f)
            {
                return;
            }

            _currentMagnitude = _shakeTimer > 0f ? Mathf.Max(_currentMagnitude, magnitude * intensity) : magnitude * intensity;
            _shakeTimer = Mathf.Max(_shakeTimer, durationSeconds);
        }

        private void LateUpdate()
        {
            if (_shakeTimer <= 0f)
            {
                Offset = Vector3.zero;
                return;
            }

            _shakeTimer -= Time.deltaTime;
            Offset = Random.insideUnitCircle * _currentMagnitude;
        }
    }
}
