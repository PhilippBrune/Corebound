using System.Collections.Generic;
using Heartforge.Gameplay.Bosses;
using Heartforge.Gameplay.Enemies;
using Heartforge.Gameplay.Shared;
using UnityEngine;

namespace Heartforge.Gameplay.Waves
{
    // 0.4.4 G2: standing in an open gate burns. A player inside the circle sees it fill for 1.2 s, then everyone
    // still inside takes the hit, again every 2 s until nobody was caught. Host only: the marks hang under
    // EnemyMarks.Root, so NetBossMarks draws them on the friends' PCs.
    public sealed class GateBackdraft
    {
        // "BossMark..." because NetBossMarks sends marks by that prefix; the autopilot's byEnemy knows it too.
        public const string MarkName = "BossMarkGateBackdraft";

        public const float WarningSeconds = 1.2f;
        public const float RepeatSeconds = 2f;
        private const float Damage = 2f;

        private sealed class Blast
        {
            public float LandsIn;
            public SpriteRenderer Fill;
            public Transform Rim;
        }

        private readonly Dictionary<int, Blast> _byGate = new Dictionary<int, Blast>();
        private readonly List<int> _closed = new List<int>();

        public void Tick(float deltaTime, IReadOnlyList<int> openGates, IReadOnlyList<Vector2> players)
        {
            _closed.Clear();
            _closed.AddRange(_byGate.Keys);

            for (var index = 0; index < openGates.Count; index++)
            {
                var gate = openGates[index];
                _closed.Remove(gate);
                TickGate(deltaTime, gate, players);
            }

            foreach (var gate in _closed)
            {
                Remove(gate);
            }
        }

        public void Clear()
        {
            foreach (var blast in _byGate.Values)
            {
                Hide(blast);
            }

            _byGate.Clear();
        }

        private void TickGate(float deltaTime, int gate, IReadOnlyList<Vector2> players)
        {
            const float Radius = ArenaLayoutRuntime.GateDangerRadius;
            var centre = ArenaLayoutRuntime.Variant.GatePosition(gate);

            if (!_byGate.TryGetValue(gate, out var blast))
            {
                if (ArenaLayoutRuntime.NearestDistance(players, centre) > Radius)
                {
                    return;
                }

                blast = new Blast { LandsIn = WarningSeconds };
                _byGate[gate] = blast;
            }
            else
            {
                blast.LandsIn -= deltaTime;
            }

            if (blast.LandsIn > WarningSeconds)
            {
                return;
            }

            if (blast.Fill == null)
            {
                blast.Fill = BossArenaMarks.Disc(EnemyMarks.Root, centre, Radius, BossArenaMarks.HeatColor);
                blast.Fill.gameObject.name = MarkName;
                blast.Rim = BossArenaMarks.Outline(EnemyMarks.Root, centre, Radius, BossArenaMarks.HeatColor, false);
            }

            BossArenaMarks.SetAlpha(blast.Fill, Mathf.Lerp(0.5f, 0.1f, blast.LandsIn / WarningSeconds));

            if (blast.LandsIn > 0f)
            {
                return;
            }

            var caught = EnemyMarks.HitPlayersWhere(blast.Fill.gameObject, point => (point - centre).sqrMagnitude <= Radius * Radius, Damage, null, "gate backdraft");
            Hide(blast);

            if (!caught)
            {
                _byGate.Remove(gate);
                return;
            }

            blast.LandsIn = RepeatSeconds;
            Debug.Log("[Gates] backdraft gate=" + ArenaLayoutRuntime.GateName(gate) + " damage=" + Damage);
        }

        private void Remove(int gate)
        {
            Hide(_byGate[gate]);
            _byGate.Remove(gate);
        }

        private static void Hide(Blast blast)
        {
            BossArenaMarks.Remove(blast.Fill);
            BossArenaMarks.Remove(blast.Rim);
            blast.Fill = null;
            blast.Rim = null;
        }
    }
}
