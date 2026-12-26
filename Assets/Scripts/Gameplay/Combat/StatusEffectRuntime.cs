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
        private readonly int _bleedTicks;
        private readonly float _burstMultiplier;

        private float _remainingDuration;
        private float _tickTimer;
        private int _ticks;
        private float _pendingBurst;
        private bool _burstTaken;

        // durationMultiplier: the Catalyst's statuses last longer (CHARACTER_CLASSES_2026-09-30).
        // carryFrom: the same status still running on the target. A re-application restarts the
        // duration but keeps the running tick timer (playtest 2026-12-22 R1.3: the Scorcher re-burns
        // every 0.09 s, and a fresh 0.5 s timer each hit meant a target it kept hitting never burned)
        // and the stronger hit (a tower's weaker one does not shrink a weapon's). Poison also keeps
        // its growth and the progress towards the next step.
        // appliedHit: the damage of the hit that applied it (STATUS_BALANCE A); 0 for a status that
        // came from the arena, which then ticks at the flat floor.
        // power / bonusSeconds: the source weapon's Status Power and Status Duration upgrades (PLAYTEST_2026-12-22
        // U3): the tick times 1 + power, after the floor so a floored burn grows too; Freeze's slow share times
        // 1 + power; bonusSeconds added to the duration, and to Bleed as more ticks before its closing hit.
        // burstMultiplier: Bleed's closing hit (Bloodletter's Reliquary, 0.4.2 D1); a running Bleed is never re-applied.
        public StatusEffectRuntime(StatusEffectData data, float durationMultiplier = 1f, StatusEffectRuntime carryFrom = null, float appliedHit = 0f,
            float power = 0f, float bonusSeconds = 0f, float burstMultiplier = 1f)
        {
            _data = data;
            _burstMultiplier = Mathf.Max(1f, burstMultiplier);
            AppliedHit = Mathf.Max(0f, appliedHit);
            Power = Mathf.Max(0f, power);
            BonusSeconds = Mathf.Max(0f, bonusSeconds);
            _tickTimer = data != null ? data.TickIntervalSeconds : 0f;

            if (carryFrom != null && data != null && carryFrom.EffectType == data.EffectType)
            {
                _tickTimer = Mathf.Min(_tickTimer, carryFrom._tickTimer);
                AppliedHit = Mathf.Max(AppliedHit, carryFrom.AppliedHit);
                // Like the stronger hit: a tower re-applying a weapon's burn does not take its upgrades away.
                Power = Mathf.Max(Power, carryFrom.Power);
                BonusSeconds = Mathf.Max(BonusSeconds, carryFrom.BonusSeconds);

                if (data.EffectType == StatusEffectType.Poison)
                {
                    PoisonSteps = carryFrom.PoisonSteps;
                    _ticks = carryFrom._ticks % PoisonTicksPerStep;
                }
            }

            _duration = data != null ? (data.DurationSeconds + BonusSeconds) * Mathf.Max(0.1f, durationMultiplier) : 0f;
            _remainingDuration = _duration;
            _tickBase = data != null ? TickFor(data.TickDamage, data.HitShare, AppliedHit) * (1f + Power) : 0f;
            _bleedTicks = data != null ? BleedTicksFor(BonusSeconds, data.TickIntervalSeconds) : BleedTicks;
        }

        // The hit this status scales with, passed on when it spreads or jumps.
        public float AppliedHit { get; }

        public float Power { get; }

        public float BonusSeconds { get; }

        // Freeze's slow is never more than this (a speed multiplier floor), whatever the upgrades.
        public const float MinSlowedSpeed = 0.2f;

        public static float SlowedSpeed(float moveSpeedMultiplier, float power)
        {
            return moveSpeedMultiplier >= 1f ? moveSpeedMultiplier
                : Mathf.Max(MinSlowedSpeed, 1f - (1f - moveSpeedMultiplier) * (1f + Mathf.Max(0f, power)));
        }

        // A Bleed has no clock but a tick count: each full tick interval of bonus time is one more tick.
        public static int BleedTicksFor(float bonusSeconds, float tickInterval)
        {
            return BleedTicks + Mathf.FloorToInt(Mathf.Max(0f, bonusSeconds) / Mathf.Max(0.01f, tickInterval) + 1e-4f);
        }

        public static float TickFor(float flatTick, float hitShare, float appliedHit)
        {
            return Mathf.Max(flatTick, hitShare * appliedHit);
        }

        public StatusEffectType EffectType => _data != null ? _data.EffectType : StatusEffectType.Burn;

        public float MoveSpeedMultiplier => _data != null ? SlowedSpeed(_data.MoveSpeedMultiplier, Power) : 1f;

        // Bleed ends with its closing hit, not with the clock: a duration that ran out a hair before
        // the fifth tick would swallow the hit.
        public bool IsExpired => _data == null
            || (_data.EffectType == StatusEffectType.Bleed ? _burstTaken : _remainingDuration <= 0f);

        // Poison's growth: 0 .. PoisonMaxSteps, each worth PoisonGrowthPerStep.
        public int PoisonSteps { get; private set; }

        // True on the frame a tick raised Poison by a step (the "+5 %" cue).
        public bool SteppedThisTick { get; private set; }

        // Bleed's ticks before its closing hit: BleedTicks plus the Status Duration upgrade's.
        public int BleedTickCount => _bleedTicks;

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

            if (_tickTimer > 0f || (_data.EffectType == StatusEffectType.Bleed && _ticks >= _bleedTicks))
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
            else if (_data.EffectType == StatusEffectType.Bleed && _ticks >= _bleedTicks)
            {
                _pendingBurst = _tickBase * BleedBurstTicks * _burstMultiplier;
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
