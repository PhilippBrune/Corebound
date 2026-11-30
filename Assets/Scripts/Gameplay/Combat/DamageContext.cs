using UnityEngine;

namespace Heartforge.Gameplay.Combat
{
    public readonly struct DamageContext
    {
        public DamageContext(
            DamageSourceType sourceType,
            DamageKind damageKind,
            float amount,
            Vector2 hitPoint,
            Vector2 hitDirection,
            StatusEffectType? statusEffect,
            bool isCritical = false,
            string sourceId = null,
            CombatHitEffects hitEffects = CombatHitEffects.None,
            int sourceSlot = -1,
            float frozenCritMultiplier = 0f,
            ulong remoteOwner = 0)
        {
            RemoteOwner = remoteOwner;
            SourceSlot = sourceSlot;
            FrozenCritMultiplier = frozenCritMultiplier;
            SourceType = sourceType;
            DamageKind = damageKind;
            Amount = amount;
            HitPoint = hitPoint;
            HitDirection = hitDirection;
            StatusEffect = statusEffect;
            IsCritical = isCritical;
            SourceId = sourceId;
            HitEffects = hitEffects;
        }

        public DamageSourceType SourceType { get; }

        public DamageKind DamageKind { get; }

        public float Amount { get; }

        public Vector2 HitPoint { get; }

        public Vector2 HitDirection { get; }

        public StatusEffectType? StatusEffect { get; }

        // Carried from the volley that rolled it to the hit, for crit feedback (playtest 2026-09-22).
        public bool IsCritical { get; }

        // Which weapon (WeaponData.WeaponId) dealt a player hit; null for everything else. The
        // weapon-kill quests (2026-09-29) need to know which weapon landed the killing blow, and
        // until then a hit only knew it came from "the player".
        public string SourceId { get; }

        // Card mechanics rolled when the shot was fired (Poison, Shock, Vulnerable); applied by the
        // receiver on the hit.
        public CombatHitEffects HitEffects { get; }

        // The loadout slot that fired a player hit, -1 for everything else - the run-end damage split
        // (playtest 2026-11-22, RunDamageLedger). SourceId stays the weapon: the kill quests read it.
        public int SourceSlot { get; }

        // STATUS_BALANCE B: a volley that missed its crit rolls a second time when it is fired; this
        // is the crit multiplier that second roll won (0 when it lost), applied only if the target
        // is frozen - so a frozen enemy is crit about twice as often.
        public float FrozenCritMultiplier { get; }

        // Online (0.2.7): the friend whose shot this is, as client id + 1; 0 for this PC's own. The host
        // credits that friend's weapon quests with the kill instead of its own.
        public ulong RemoteOwner { get; }

        // Every rebuild of a context used to repeat all seven constructor arguments by hand, which
        // is how a new field gets silently dropped at one of the six rebuild sites. These copy
        // everything and change one thing.
        public DamageContext WithAmount(float amount)
        {
            return new DamageContext(SourceType, DamageKind, amount, HitPoint, HitDirection, StatusEffect, IsCritical, SourceId, HitEffects, SourceSlot, FrozenCritMultiplier, RemoteOwner);
        }

        public DamageContext WithHitPoint(Vector2 hitPoint)
        {
            return new DamageContext(SourceType, DamageKind, Amount, hitPoint, HitDirection, StatusEffect, IsCritical, SourceId, HitEffects, SourceSlot, FrozenCritMultiplier, RemoteOwner);
        }

        // The frozen crit landed: the same hit, critical, at the second roll's multiplier.
        public DamageContext AsFrozenCrit()
        {
            return new DamageContext(SourceType, DamageKind, Amount * FrozenCritMultiplier, HitPoint, HitDirection, StatusEffect, true, SourceId, HitEffects, SourceSlot, 0f, RemoteOwner);
        }
    }
}
