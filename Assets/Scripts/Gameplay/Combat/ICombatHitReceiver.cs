using UnityEngine;

namespace Heartforge.Gameplay.Combat
{
    public interface ICombatHitReceiver
    {
        void ReceiveHit(GameObject source, DamageContext damageContext);
    }
}