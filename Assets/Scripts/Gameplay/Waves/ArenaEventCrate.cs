using System;
using Heartforge.Gameplay.Combat;
using UnityEngine;

namespace Heartforge.Gameplay.Waves
{
    // ARENA_EVENTS §3.2 (Scrap Rain): a landed crate counts the player's hits and breaks after a few.
    // Projectiles find it as an ICombatHitReceiver; only the host's copy has one (clients draw it).
    public sealed class ArenaEventCrate : MonoBehaviour, ICombatHitReceiver
    {
        private int _hitsLeft;
        private Action<ArenaEventCrate> _broken;

        public void Initialize(int hits, Action<ArenaEventCrate> broken)
        {
            _hitsLeft = Mathf.Max(1, hits);
            _broken = broken;
        }

        public void ReceiveHit(GameObject source, DamageContext damageContext)
        {
            if (damageContext.SourceType != DamageSourceType.Player || _hitsLeft <= 0)
            {
                return;
            }

            if (--_hitsLeft == 0)
            {
                _broken?.Invoke(this);
            }
        }
    }
}
