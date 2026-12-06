using System.Collections;
using System.Collections.Generic;
using Heartforge.Demo3D;
using Heartforge.Gameplay.Bosses;
using UnityEngine;

namespace Heartforge.Demo3DTP
{
    // Wave six: the real Stage 1 boss (Boss_Stage1.asset). Health from its CombatTargetData, phases at
    // their real health thresholds, each phase's real base fan (BossAttackPatternData) and real
    // signature. The two Stage 1 signatures follow BossSignatureRunner's numbers: Forge Charge (a lane
    // telegraph, a charge, a stagger when it ends in a wall) and Hammer and Sparks (a slam at your spot,
    // then a ring of sparks with one gap toward the Core). Telegraphs are flat quads on the floor.
    public sealed partial class TPGame
    {
        // shortcut: the real boss has 100 health against weapons doing ~2; with DamageScale that is 800,
        // which four demo weapons strip in seconds. x10 lets both phases play their signature with a carded-up build. Re-tune
        // with DamageScale.
        private const float BossToughness = 10f;
        private const float FirstSignatureDelay = 3.5f;   // BossSignatureRunner.FirstSignatureDelaySeconds
        private const float ChargeWindup = 0.9f;          // ...ChargeWindupSeconds
        private const float ChargeSpeed = 12f;
        private const float ChargeMaxLength = 12f;
        private const float ChargeLaneWidth = 1.6f;
        private const float ChargeEmberInterval = 0.12f;
        private const float StaggerSeconds = 1.5f;
        private const float StaggerDamageTaken = 1.5f;
        private const float SlamWindup = 1.1f;
        private const float SlamRadius = 1.7f;
        private const int SparkCount = 18;
        private const float SparkGapDegrees = 50f;
        private const float BossChaseRange = 14f;

        private sealed class Telegraph
        {
            public string Kind;
            public Transform Visual;
            public Material Material;
            public bool IsLane;
            public Vector2 Origin;
            public Vector2 Direction;
            public float Length;
            public float Width;
            public float Radius;
        }

        private readonly List<Telegraph> _telegraphs = new List<Telegraph>();
        private Enemy _boss;
        private int _bossPhase = -1;
        private float _bossAttackTimer;
        private float _bossWindup = -1f;
        private float _signatureTimer;
        private bool _signatureRunning;
        private float _bossStart;
        private float _incomingScale = 1f;
        private float _phaseStart;

        private BossPhaseData CurrentPhase => _bossData != null && _bossPhase >= 0 && _bossPhase < _bossData.Phases.Length ? _bossData.Phases[_bossPhase] : null;

        private float BossBaseDamage => CurrentPhase != null && CurrentPhase.AttackPatternData != null ? CurrentPhase.AttackPatternData.DamageAmount * _incomingScale : 20f;

        private string BossTitle() => _bossData == null ? string.Empty : _bossData.DisplayName.ToUpperInvariant() + (CurrentPhase != null ? "  ·  " + CurrentPhase.PhaseLabel : string.Empty);

        private void SpawnBoss()
        {
            if (_bossData == null || _bossData.Phases == null || _bossData.Phases.Length == 0)
            {
                Debug.LogError("[Demo3DTP] no Stage 1 boss data - run Heartforge > 3D Demo TP > Rebuild Assets");
                EndRun(true, "no boss data");
                return;
            }

            var gate = 0;
            var path = _gatePaths[gate];
            var start = _arena.Variant.GatePosition(gate) + _arena.GateInward(gate) * 2f;
            var realHealth = _bossData.CombatTargetData != null ? _bossData.CombatTargetData.MaxHealth : 100f;
            var health = realHealth * DamageScale * BossToughness;
            _boss = new Enemy { Kind = 3, Path = path, Next = Mathf.Min(1, path.Count - 1), ArtYaw = ArtYaws[3], Speed = _bossData.MoveSpeed, CoreDamage = 10f, ContactDps = 30f };
            CreateBody("Boss", health, 2.2f, start, _boss);
            AddVoxelModel(_boss);
            Face(_boss, path[_boss.Next] - start, 1f);
            _enemies.Add(_boss);
            _bossStart = _runTime;
            _bossPhase = -1;
            _signatureRunning = false;
            // As BossSignatureRunner: the first signature after 3.5 s, then each phase's cooldown x0.85-1.15;
            // a phase change does not reset the clock.
            _signatureTimer = FirstSignatureDelay;
            EnterBossPhase(0);

            var phases = string.Join(", ", System.Array.ConvertAll(_bossData.Phases, phase => "'" + phase.PhaseLabel + "' at " + (phase.TriggerHealthNormalized * 100f).ToString("0")
                + "% " + phase.SignatureAttack + " every " + phase.SignatureCooldownSeconds + " s"));
            Debug.Log("[Demo3DTP] BOSS spawned '" + _bossData.DisplayName + "' health " + health.ToString("0") + " (real " + realHealth + " x" + DamageScale + " x" + BossToughness
                + "), speed " + _bossData.MoveSpeed + ", phases: " + phases);
        }

        private void EnterBossPhase(int phase)
        {
            _bossPhase = phase;
            _phaseStart = _runTime;
            _bossAttackTimer = 1f;
            var data = CurrentPhase;
            var pattern = data.AttackPatternData;
            Debug.Log("[Demo3DTP] BOSS phase " + (phase + 1) + " '" + data.PhaseLabel + "' at t=" + (_runTime - _bossStart).ToString("0.0") + " s, hp "
                + (_boss.Health / _boss.MaxHealth * 100f).ToString("0") + "%, fan " + pattern.ProjectileCount + " x " + pattern.DamageAmount + " every " + pattern.FireIntervalSeconds
                + " s in " + pattern.AttackRange + " m, signature " + data.SignatureAttack);
        }

        private void UpdateBoss(float deltaTime)
        {
            if (_boss == null || _boss.Health <= 0f)
            {
                return;
            }

            for (var next = _bossPhase + 1; next < _bossData.Phases.Length; next++)
            {
                if (_boss.Health / _boss.MaxHealth <= _bossData.Phases[next].TriggerHealthNormalized)
                {
                    EnterBossPhase(next);
                }
            }

            if (Vector2.Distance(_boss.Position, _player.Position) < _boss.Radius + PlayerRadius)
            {
                HurtPlayer(_boss.ContactDps * deltaTime);
            }

            if (_signatureRunning)
            {
                return;
            }

            MoveBoss(deltaTime);
            BossBaseAttack(deltaTime);
            // The clock runs while the player is in the fight, so a signature is not spent across the hall.
            if (Vector2.Distance(_boss.Position, _player.Position) < BossChaseRange)
            {
                _signatureTimer -= deltaTime;
            }

            if (_signatureTimer <= 0f)
            {
                _signatureTimer = CurrentPhase.SignatureCooldownSeconds * Random.Range(0.85f, 1.15f);
                StartCoroutine(RunSignature(CurrentPhase.SignatureAttack));
            }
        }

        // Toward the player when close enough to fight (stopping at the phase's preferred distance),
        // otherwise down its lane to the Core, which it batters on arrival.
        private void MoveBoss(float deltaTime)
        {
            var toPlayer = _player.Position - _boss.Position;
            var pattern = CurrentPhase.AttackPatternData;
            Vector2 step;

            if (toPlayer.magnitude < BossChaseRange)
            {
                step = toPlayer.magnitude > pattern.PreferredDistance ? toPlayer.normalized * _boss.Speed : Vector2.zero;
                Face(_boss, toPlayer, deltaTime);
            }
            else
            {
                var waypoint = _boss.Path[_boss.Next];

                if (_boss.Next < _boss.Path.Count - 1 && Vector2.Distance(waypoint, _boss.Position) < 0.8f)
                {
                    _boss.Next++;
                }

                var toWaypoint = waypoint - _boss.Position;

                if (_boss.Next == _boss.Path.Count - 1 && toWaypoint.magnitude <= Demo3DArena.CoreRadius + _boss.Radius)
                {
                    HurtCore(_boss.CoreDamage * deltaTime);
                    step = Vector2.zero;
                }
                else
                {
                    step = toWaypoint.normalized * _boss.Speed;
                }

                Face(_boss, toWaypoint, deltaTime);
            }

            _boss.Position = ArenaGeometry.Slide(_arena.Outline, _arena.Landmark, _boss.Position, step * deltaTime, 1f);
            _boss.Root.localPosition = Demo3DVisuals.World(_boss.Position);
        }

        // The phase's fan at the player: a wind-up, then ProjectileCount shots across SpreadAngle, while
        // the player is inside its attack range.
        private void BossBaseAttack(float deltaTime)
        {
            var pattern = CurrentPhase.AttackPatternData;
            var toPlayer = _player.Position - _boss.Position;
            _bossAttackTimer -= deltaTime;

            if (_bossWindup >= 0f)
            {
                _bossWindup -= deltaTime;

                if (_bossWindup < 0f)
                {
                    var count = pattern.ProjectileCount;
                    var speed = pattern.ProjectileData != null ? pattern.ProjectileData.Speed : 8.5f;
                    var life = pattern.ProjectileData != null ? pattern.ProjectileData.LifetimeSeconds : 1.75f;

                    for (var index = 0; index < count; index++)
                    {
                        var angle = count > 1 ? -pattern.SpreadAngleDegrees * 0.5f + pattern.SpreadAngleDegrees * index / (count - 1) : 0f;
                        var direction = Heartforge.Gameplay.Shared.CombatMath.Rotate(toPlayer.normalized, angle);
                        Fire(_boss.Position + direction * _boss.Radius, direction * speed, BossBaseDamage, life, true, 0f, ShotHeight + 0.4f, "boss fan", 0);
                    }
                }

                return;
            }

            if (_bossAttackTimer <= 0f && toPlayer.magnitude <= pattern.AttackRange)
            {
                _bossAttackTimer = pattern.FireIntervalSeconds + pattern.WindupSeconds;
                _bossWindup = pattern.WindupSeconds;
            }
        }

        private IEnumerator RunSignature(BossSignatureKind kind)
        {
            _signatureRunning = true;

            switch (kind)
            {
                case BossSignatureKind.ForgeCharge:
                    yield return ForgeCharge();
                    break;
                case BossSignatureKind.HammerAndSparks:
                    yield return HammerAndSparks();
                    break;
                default:
                    // shortcut: the demo plays Stage 1's two signatures; others log and skip.
                    Debug.Log("[Demo3DTP] BOSS signature " + kind + " is not in the demo");
                    break;
            }

            _signatureRunning = false;
        }

        private IEnumerator ForgeCharge()
        {
            var origin = _boss.Position;
            var direction = (_player.Position - origin).normalized;
            var length = ChargeLength(origin, direction, out var endsAtWall);
            Debug.Log("[Demo3DTP] BOSS signature ForgeCharge: lane " + length.ToString("0.0") + " m" + (endsAtWall ? " into a wall" : string.Empty) + " at t=" + (_runTime - _bossStart).ToString("0.0") + " s");
            var lane = AddLane(origin, direction, length, ChargeLaneWidth);
            yield return Windup(lane, ChargeWindup);
            RemoveTelegraph(lane);
            var side = new Vector2(-direction.y, direction.x);
            var travelled = 0f;
            var ember = 0f;
            var struck = false;
            Face(_boss, direction, 1f);

            while (travelled < length && _boss != null && _boss.Health > 0f)
            {
                var step = Mathf.Min(ChargeSpeed * Time.deltaTime, length - travelled);
                _boss.Position += direction * step;
                _boss.Root.localPosition = Demo3DVisuals.World(_boss.Position);
                travelled += step;
                ember -= Time.deltaTime;

                if (ember <= 0f)
                {
                    ember = ChargeEmberInterval;
                    Fire(_boss.Position, side * 8.5f, BossBaseDamage * 0.5f, 1.2f, true, 0f, ShotHeight, "boss ember", 0);
                    Fire(_boss.Position, -side * 8.5f, BossBaseDamage * 0.5f, 1.2f, true, 0f, ShotHeight, "boss ember", 0);
                }

                if (!struck && Vector2.Distance(_boss.Position, _player.Position) < 1.1f + PlayerRadius)
                {
                    struck = true;
                    HurtPlayer(BossBaseDamage * 1.5f, "boss charge");
                    Debug.Log("[Demo3DTP] BOSS ForgeCharge hit the player");
                }

                yield return null;
            }

            if (!endsAtWall || _boss == null || _boss.Health <= 0f)
            {
                yield break;
            }

            Debug.Log("[Demo3DTP] BOSS staggered against the wall for " + StaggerSeconds + " s (takes x" + StaggerDamageTaken + ")");
            var ring = AddDisc(_boss.Position, 1.4f, new Color(1f, 0.55f, 0.15f, 0.5f));
            _boss.DamageTaken = StaggerDamageTaken;
            yield return new WaitForSeconds(StaggerSeconds);
            _boss.DamageTaken = 1f;
            RemoveTelegraph(ring);
        }

        private IEnumerator HammerAndSparks()
        {
            var centre = _player.Position;
            Debug.Log("[Demo3DTP] BOSS signature HammerAndSparks at the player's spot, t=" + (_runTime - _bossStart).ToString("0.0") + " s");
            var disc = AddDisc(centre, SlamRadius, new Color(1f, 0.2f, 0.12f, 0.45f));
            yield return Windup(disc, SlamWindup);
            RemoveTelegraph(disc);
            Effect(_burstSprite, centre, SlamRadius * 2f, 0.4f, 1.3f);

            if (Vector2.Distance(centre, _player.Position) < SlamRadius + PlayerRadius)
            {
                HurtPlayer(BossBaseDamage * 2f, "boss slam");
                Debug.Log("[Demo3DTP] BOSS slam hit the player");
            }

            // The one gap always faces the Core, so the way out leads home.
            var gap = BossSignatureMath.AngleOf(_arena.Core - centre);

            foreach (var bearing in BossSignatureMath.RingWithGap(SparkCount, gap, SparkGapDegrees))
            {
                Fire(centre, BossSignatureMath.DirectionOf(bearing) * 8.5f, BossBaseDamage * 0.8f, 1.6f, true, 0f, ShotHeight, "boss spark", 0);
            }
        }

        private float ChargeLength(Vector2 origin, Vector2 direction, out bool endsAtWall)
        {
            for (var distance = 0.5f; distance <= ChargeMaxLength; distance += 0.25f)
            {
                if (!ArenaGeometry.IsWalkable(_arena.Outline, _arena.Landmark, origin + direction * distance, 1f))
                {
                    endsAtWall = true;
                    return Mathf.Max(0.5f, distance - 0.25f);
                }
            }

            endsAtWall = false;
            return ChargeMaxLength;
        }

        private IEnumerator Windup(Telegraph telegraph, float seconds)
        {
            for (var elapsed = 0f; elapsed < seconds; elapsed += Time.deltaTime)
            {
                var color = telegraph.Material.color;
                color.a = Mathf.Lerp(0.2f, 0.65f, elapsed / seconds) * (0.8f + 0.2f * Mathf.Sin(elapsed * 30f));
                telegraph.Material.color = color;
                yield return null;
            }
        }

        private Telegraph AddLane(Vector2 origin, Vector2 direction, float length, float width)
        {
            var material = Demo3DVisuals.Soft(new Color(1f, 0.2f, 0.12f, 0.3f), _whiteSprite.texture);
            var visual = Demo3DVisuals.Flat(_runRoot, "LaneTelegraph", _whiteSprite, 0.06f, material);
            visual.localPosition = Demo3DVisuals.World(origin + direction * length * 0.5f, 0.06f);
            visual.localRotation = Quaternion.Euler(0f, TPMath.YawOf(direction), 0f);
            visual.localScale = new Vector3(width, 1f, length);
            var telegraph = new Telegraph { Kind = "charge", Visual = visual, Material = material, IsLane = true, Origin = origin, Direction = direction, Length = length, Width = width };
            _telegraphs.Add(telegraph);
            OnTelegraph();
            return telegraph;
        }

        private Telegraph AddDisc(Vector2 centre, float radius, Color color)
        {
            var material = Demo3DVisuals.Soft(color, _shadowSprite.texture);
            var visual = Demo3DVisuals.Flat(_runRoot, "DiscTelegraph", _shadowSprite, 0.06f, material);
            visual.localPosition = Demo3DVisuals.World(centre, 0.06f);
            visual.localScale = Vector3.one * radius * 2.4f;
            var rim = Demo3DVisuals.Flat(visual, "Rim", _ringSprite, 0.01f, Demo3DVisuals.Soft(new Color(1f, 0.3f, 0.15f, 0.9f), _ringSprite.texture));
            rim.localScale = Vector3.one * 0.85f;
            var telegraph = new Telegraph { Kind = radius >= SlamRadius ? "slam" : "stagger", Visual = visual, Material = material, Origin = centre, Radius = radius };
            _telegraphs.Add(telegraph);
            OnTelegraph();
            return telegraph;
        }

        private void RemoveTelegraph(Telegraph telegraph)
        {
            _telegraphs.Remove(telegraph);

            if (telegraph.Visual != null)
            {
                Destroy(telegraph.Visual.gameObject);
            }
        }

        private void ClearTelegraphs()
        {
            StopAllCoroutines();
            _signatureRunning = false;

            foreach (var telegraph in _telegraphs)
            {
                if (telegraph.Visual != null)
                {
                    Destroy(telegraph.Visual.gameObject);
                }
            }

            _telegraphs.Clear();
        }

        // The danger the player stands in, if any: a lane or a disc that is still winding up.
        private bool InDanger(Vector2 point, out Vector2 escape)
        {
            foreach (var telegraph in _telegraphs)
            {
                if (telegraph.IsLane && BossSignatureMath.IsInLane(point, telegraph.Origin, telegraph.Direction, telegraph.Length, telegraph.Width + 1.4f))
                {
                    var side = new Vector2(-telegraph.Direction.y, telegraph.Direction.x);
                    escape = Vector2.Dot(point - telegraph.Origin, side) >= 0f ? side : -side;
                    return true;
                }

                if (!telegraph.IsLane && telegraph.Radius >= SlamRadius && Vector2.Distance(point, telegraph.Origin) < telegraph.Radius + 1.6f)
                {
                    // Out toward the Core: that is where the spark ring leaves its gap.
                    escape = (_arena.Core - telegraph.Origin).normalized;
                    return true;
                }
            }

            escape = Vector2.zero;
            return false;
        }

        private void OnBossKilled()
        {
            Debug.Log("[Demo3DTP] BOSS END in " + (_runTime - _bossStart).ToString("0.0") + " s (phase " + (_bossPhase + 1) + ")");
            ClearTelegraphs();
            RemoveEnemy(_boss);
            Effect(_burstSprite, _boss.Position, 7f, 0.8f, 1.6f);
            _boss = null;
            EndRun(true, "boss defeated");
        }
    }
}
