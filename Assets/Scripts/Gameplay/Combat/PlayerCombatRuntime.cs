using System.Collections.Generic;
using UnityEngine;

namespace Heartforge.Gameplay.Combat
{
    public sealed class PlayerCombatRuntime
    {
        private readonly HealthRuntime _healthRuntime;
        private readonly Dictionary<StatusEffectType, StatusEffectRuntime> _activeStatuses = new Dictionary<StatusEffectType, StatusEffectRuntime>();

        private float _fireCooldown;
        private float _lastFireIntervalSeconds = 0.2f;
        private float _invulnerabilityTimer;

        public PlayerCombatRuntime(float maxHealth)
        {
            _healthRuntime = new HealthRuntime(maxHealth);
        }

        public float CurrentHealth => _healthRuntime.CurrentHealth;

        public float MaxHealth => _healthRuntime.MaxHealth;

        public bool IsAlive => _healthRuntime.IsAlive;

        public float MovementSpeedMultiplier
        {
            get
            {
                if (_activeStatuses.Count == 0)
                {
                    return 1f;
                }

                var multiplier = 1f;

                foreach (var pair in _activeStatuses)
                {
                    multiplier *= pair.Value.MoveSpeedMultiplier;
                }

                return multiplier;
            }
        }

        public void Tick(float deltaTime)
        {
            _fireCooldown = Mathf.Max(0f, _fireCooldown - deltaTime);
            _invulnerabilityTimer = Mathf.Max(0f, _invulnerabilityTimer - deltaTime);
        }

        public void ApplyStatus(StatusEffectType effectType, StatusEffectData statusData)
        {
            if (statusData == null || !IsAlive)
            {
                return;
            }

            // A running one hands on its tick timer: enemies that hit faster than a tick would keep it from ever ticking.
            _activeStatuses.TryGetValue(effectType, out var running);
            _activeStatuses[effectType] = new StatusEffectRuntime(statusData, 1f, running != null && !running.IsExpired ? running : null);
        }

        public float AdvanceStatuses(float deltaTime)
        {
            if (_activeStatuses.Count == 0 || !IsAlive)
            {
                return 0f;
            }

            List<StatusEffectType> expiredEffects = null;
            var totalTickDamage = 0f;

            foreach (var pair in _activeStatuses)
            {
                totalTickDamage += pair.Value.Advance(deltaTime);

                if (!pair.Value.IsExpired)
                {
                    continue;
                }

                if (expiredEffects == null)
                {
                    expiredEffects = new List<StatusEffectType>();
                }

                expiredEffects.Add(pair.Key);
            }

            if (expiredEffects != null)
            {
                for (var index = 0; index < expiredEffects.Count; index++)
                {
                    _activeStatuses.Remove(expiredEffects[index]);
                }
            }

            return totalTickDamage;
        }

        public float ApplyStatusTickDamage(float amount)
        {
            return _healthRuntime.ApplyDamage(amount);
        }

        // Drives the HUD's readiness ring (Weapons.md UI: "relevante Bereitschafts- oder
        // Cooldown-Zustaende"). 0 when ready, 1 the instant after a shot.
        public float FireCooldownNormalized => _lastFireIntervalSeconds > Mathf.Epsilon
            ? Mathf.Clamp01(_fireCooldown / _lastFireIntervalSeconds)
            : 0f;

        public bool CanFire()
        {
            return IsAlive && _fireCooldown <= 0f;
        }

        public void ConsumeFireCooldown(float fireIntervalSeconds)
        {
            _fireCooldown = Mathf.Max(0.01f, fireIntervalSeconds);
            _lastFireIntervalSeconds = _fireCooldown;
        }

        public void RestoreHealthNormalized(float normalizedHealth)
        {
            _healthRuntime.SetNormalized(normalizedHealth);
            _invulnerabilityTimer = 0f;
        }

        // One Heart: the pool's share. Unlike RestoreHealthNormalized it keeps the grace time of a player who was just hit.
        public void SetHealthShare(float share)
        {
            _healthRuntime.SetNormalized(share);
        }

        public bool IsInvulnerable => _invulnerabilityTimer > 0f;

        // A shield block (Reactive Plating) grants the same grace a real hit would, so the rest of
        // a volley does not land straight through the moment the shield breaks.
        public void GrantInvulnerability(float seconds)
        {
            _invulnerabilityTimer = Mathf.Max(_invulnerabilityTimer, seconds);
        }

        // Unlike RestoreHealthNormalized this leaves the invulnerability window alone: a heal on
        // kill mid-fight must not strip the grace period of the hit the player just took.
        public float Heal(float amount)
        {
            return _healthRuntime.Heal(amount);
        }

        public bool TryReceiveHit(DamageContext damageContext, float invulnerabilitySeconds, out float remainingHealth)
        {
            if (_invulnerabilityTimer > 0f || !_healthRuntime.IsAlive)
            {
                remainingHealth = _healthRuntime.CurrentHealth;
                return false;
            }

            remainingHealth = _healthRuntime.ApplyDamage(damageContext.Amount);
            _invulnerabilityTimer = Mathf.Max(0f, invulnerabilitySeconds);
            return true;
        }
    }
}