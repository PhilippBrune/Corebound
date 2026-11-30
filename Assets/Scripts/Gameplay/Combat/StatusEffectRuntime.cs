using UnityEngine;

namespace Heartforge.Gameplay.Combat
{
    public sealed class StatusEffectRuntime
    {
        // STATUS_EFFECTS_2026-11-12 (owner: every recommendation). Poison grows by 5 % of its base
        // tick every 5th tick, up to +50 %; Bleed ticks five times and then lands one hit worth two.
        public const int PoisonTicksPerStep = 5;
        public const float PoisonGrowthPerStep = 0.05f;
        public const int PoisonMaxSteps = 10;
        public const int BleedTicks = 5;
        public const float BleedBurstTicks = 2f;

        private readonly StatusEffectData _data;
        private readonly float _duration;
        private readonly float _tickBase;

        private float _remainingDuration;
        private float _tickTimer;
        private int _ticks;
        private float _pendingBurst;
        private bool _burstTaken;

        // durationMultiplier: the Catalyst's statuses last longer (CHARACTER_CLASSES_2026-09-30).
        // carryFrom: re-poisoning keeps the growth and the progress towards the next step - a target
        // that is poisoned again every few ticks would otherwise never reach a fifth tick.
        // appliedHit: the damage of the hit that applied it (STATUS_BALANCE A); 0 for a status that
        // came from the arena, which then ticks at the flat floor.
        public StatusEffectRuntime(StatusEffectData data, float durationMultiplier = 1f, StatusEffectRuntime carryFrom = null, float appliedHit = 0f)
        {
            _data = data;
            AppliedHit = Mathf.Max(0f, appliedHit);
            _duration = data != null ? data.DurationSeconds * Mathf.Max(0.1f, durationMultiplier) : 0f;
            _remainingDuration = _duration;
            _tickTimer = data != null ? data.TickIntervalSeconds : 0f;

            if (carryFrom != null && data != null && data.EffectType == StatusEffectType.Poison && carryFrom.EffectType == StatusEffectType.Poison)
            {
                PoisonSteps = carryFrom.PoisonSteps;
                _ticks = carryFrom._ticks % PoisonTicksPerStep;
                // A weaker hit re-poisoning (a tower's) does not shrink a strong weapon's poison.
                AppliedHit = Mathf.Max(AppliedHit, carryFrom.AppliedHit);
            }

            _tickBase = data != null ? TickFor(data.TickDamage, data.HitShare, AppliedHit) : 0f;
        }

        // The hit this status scales with, passed on when it spreads or jumps.
        public float AppliedHit { get; }

        public static float TickFor(float flatTick, float hitShare, float appliedHit)
        {
            return Mathf.Max(flatTick, hitShare * appliedHit);
        }

        public StatusEffectType EffectType => _data != null ? _data.EffectType : StatusEffectType.Burn;

        public float MoveSpeedMultiplier => _data != null ? _data.MoveSpeedMultiplier : 1f;

        // Bleed ends with its closing hit, not with the clock: a duration that ran out a hair before
        // the fifth tick would swallow the hit.
        public bool IsExpired => _data == null
            || (_data.EffectType == StatusEffectType.Bleed ? _burstTaken : _remainingDuration <= 0f);

        // Poison's growth: 0 .. PoisonMaxSteps, each worth PoisonGrowthPerStep.
        public int PoisonSteps { get; private set; }

        // True on the frame a tick raised Poison by a step (the "+5 %" cue).
        public bool SteppedThisTick { get; private set; }

        // Bleed's count towards its closing hit.
        public int Ticks => _ticks;

        public float RemainingFraction => _duration > Mathf.Epsilon ? Mathf.Clamp01(_remainingDuration / _duration) : 0f;

        public float RemainingSeconds => Mathf.Max(0f, _remainingDuration);

        public float Advance(float deltaTime)
        {
            SteppedThisTick = false;

            if (_data == null || IsExpired)
            {
                return 0f;
            }

            _remainingDuration -= deltaTime;
            _tickTimer -= deltaTime;

            if (_tickTimer > 0f || (_data.EffectType == StatusEffectType.Bleed && _ticks >= BleedTicks))
            {
                return 0f;
            }

            _tickTimer += _data.TickIntervalSeconds;
            _ticks++;
            var damage = _tickBase;

            if (_data.EffectType == StatusEffectType.Poison)
            {
                // The step counts for the ticks after it.
                damage *= 1f + PoisonGrowthPerStep * PoisonSteps;

                if (_ticks % PoisonTicksPerStep == 0 && PoisonSteps < PoisonMaxSteps)
                {
                    PoisonSteps++;
                    SteppedThisTick = true;
                }
            }
            else if (_data.EffectType == StatusEffectType.Bleed && _ticks >= BleedTicks)
            {
                _pendingBurst = _tickBase * BleedBurstTicks;
            }

            return damage;
        }

        // Bleed's closing hit, once, right after its fifth tick; 0 at every other time.
        public float TakeBurst()
        {
            if (_pendingBurst <= 0f || _burstTaken)
            {
                return 0f;
            }

            _burstTaken = true;
            var burst = _pendingBurst;
            _pendingBurst = 0f;
            return burst;
        }
    }
}
