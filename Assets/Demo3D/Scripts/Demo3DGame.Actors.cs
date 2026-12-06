using System.Collections.Generic;
using Heartforge.Gameplay.Shared;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Heartforge.Demo3D
{
    // Bodies, shots and towers of the demo slice.
    public sealed partial class Demo3DGame
    {
        private const string EnemyFolder = "Assets/Art/Characters/Enemies/";
        private const string BulletSheet = "Assets/Art/Combat/Projectiles/projectile_sheet_core.png";

        // shortcut: the first bullet of projectile_sheet_core.png, measured 2026-11-30; re-measure if the sheet changes.
        private static readonly Rect BulletRect = new Rect(124f, 486f, 107f, 56f);

        private Sprite _playerSprite;
        private Sprite _bulletSprite;
        private Sprite _boltSprite;
        private Sprite _sparkSprite;
        private Sprite _burstSprite;
        private Sprite _telegraphSprite;
        private Sprite _shadowSprite;
        private Sprite _whiteSprite;
        private readonly Dictionary<Kind, Sprite> _enemySprites = new Dictionary<Kind, Sprite>();
        private readonly Sprite[] _towerSprites = new Sprite[3];

        private void LoadArt()
        {
            _playerSprite = Demo3DVisuals.LoadSprite("Assets/Art/Characters/Player/player_base_topdown.png", 1.7f);
            _enemySprites[Kind.Chaser] = Demo3DVisuals.LoadSprite(EnemyFolder + "enemy_chaser_topdown.png", 1.6f);
            _enemySprites[Kind.Ranged] = Demo3DVisuals.LoadSprite(EnemyFolder + "enemy_ranged_pressure_topdown.png", 1.8f);
            _enemySprites[Kind.Bruiser] = Demo3DVisuals.LoadSprite(EnemyFolder + "enemy_bruiser_topdown.png", 2.3f);
            _enemySprites[Kind.Boss] = Demo3DVisuals.LoadSprite("Assets/Art/Characters/Bosses/boss_stage1_topdown.png", 4.6f);
            _towerSprites[0] = Demo3DVisuals.LoadSprite("Assets/Art/Towers/tower_sentinel_topdown.png", 2.2f);
            _towerSprites[1] = Demo3DVisuals.LoadSprite("Assets/Art/Towers/tower_ballista_topdown.png", 1.9f);
            _towerSprites[2] = Demo3DVisuals.LoadSprite("Assets/Art/Towers/tower_mortar_topdown.png", 2.1f);
            _bulletSprite = Demo3DVisuals.LoadSpriteRect(BulletSheet, BulletRect, 0.7f);
            _boltSprite = Demo3DVisuals.LoadSprite("Assets/Art/Combat/Projectiles/enemy_bolt_projectile.png", 0.9f);
            _sparkSprite = Demo3DVisuals.LoadSprite("Assets/Art/Combat/VFX/vfx_hit_spark.png", 1f);
            _burstSprite = Demo3DVisuals.LoadSprite("Assets/Art/Combat/VFX/vfx_enemy_death_burst.png", 1f);
            _telegraphSprite = Demo3DVisuals.LoadSprite("Assets/Art/Combat/VFX/vfx_boss_telegraph_ring.png", 1f);
            _shadowSprite = DebugSpriteFactory.ResolveSoftShadowSprite();
            _whiteSprite = DebugSpriteFactory.CreateSquare(DebugSpriteFactory.UnitPixelsPerUnit);
            _barBack = Demo3DVisuals.Glow(new Color(0.05f, 0.05f, 0.08f));
            _barFill = Demo3DVisuals.Glow(new Color(1f, 0.3f, 0.25f));
            _shadow = Demo3DVisuals.Soft(new Color(0f, 0f, 0f, 0.6f), _shadowSprite.texture);
        }

        private Body CreateBody(string name, Sprite sprite, float height, float health, float radius, Vector2 position, Body body = null)
        {
            body = body ?? new Body();
            body.Root = new GameObject(name).transform;
            body.Root.SetParent(_runRoot, false);
            body.Root.localPosition = Demo3DVisuals.World(position);
            body.Visual = Demo3DVisuals.Billboard(body.Root, "Sprite", sprite);
            body.Position = position;
            body.Health = body.MaxHealth = health;
            body.Radius = radius;

            var shadow = Demo3DVisuals.Flat(body.Root, "BlobShadow", _shadowSprite, 0.03f, _shadow);
            shadow.localScale = Vector3.one * (radius * 2.6f);
            return body;
        }

        private void AddHealthBar(Body body, float height, float width)
        {
            var holder = new GameObject("HealthBar").transform;
            holder.SetParent(body.Root, false);
            holder.localPosition = new Vector3(0f, height, 0f);
            holder.gameObject.AddComponent<Billboard>();
            var back = Demo3DVisuals.Quad(holder, "Back", _whiteSprite, false, 0.5f, _barBack);
            back.localScale = new Vector3(width, 0.14f, 1f);
            body.BarFill = Demo3DVisuals.Quad(holder, "Fill", _whiteSprite, false, 0.5f, _barFill);
            body.BarFill.localPosition = new Vector3(0f, 0f, -0.01f);
            body.BarFill.localScale = new Vector3(width - 0.04f, 0.1f, 1f);
            holder.gameObject.SetActive(false);
        }

        private void PlaceTowers()
        {
            // Sentinel, ballista, mortar on the layout's first three pads (the ones open on a first visit).
            var pads = _arena.Variant.Pads;
            var stats = new[] { new Vector4(6.5f, 0.3f, 7f, 0f), new Vector4(8f, 1.1f, 26f, 0f), new Vector4(9f, 2f, 30f, 1.8f) };

            for (var index = 0; index < Mathf.Min(3, pads.Length); index++)
            {
                Demo3DArena.BuildPad(_runRoot, pads[index]);
                var root = new GameObject("Tower_" + index).transform;
                root.SetParent(_runRoot, false);
                root.localPosition = Demo3DVisuals.World(pads[index], 0.05f);
                Demo3DVisuals.Billboard(root, "Sprite", _towerSprites[index]);
                Demo3DVisuals.Flat(root, "BlobShadow", _shadowSprite, 0.03f, _shadow).localScale = Vector3.one * 1.8f;
                _towers.Add(new Tower { Position = pads[index], Range = stats[index].x, Interval = stats[index].y, Damage = stats[index].z, Splash = stats[index].w, Timer = index * 0.2f });
            }
        }

        private Enemy SpawnEnemy(Kind kind, int gate)
        {
            var path = _gatePaths[gate];
            var start = _arena.Variant.GatePosition(gate) + _arena.GateInward(gate) * 1.1f;
            var enemy = new Enemy { Kind = kind, Path = path, Next = Mathf.Min(1, path.Count - 1) };

            // health, speed, radius, core damage, contact damage per second
            var stats = kind == Kind.Chaser ? new[] { 40f, 3.2f, 0.45f, 6f, 14f }
                : kind == Kind.Ranged ? new[] { 45f, 2.2f, 0.55f, 4f, 10f }
                : kind == Kind.Bruiser ? new[] { 130f, 1.6f, 0.8f, 14f, 24f }
                : new[] { 1500f, 1.15f, 1.5f, 10f, 30f };

            CreateBody(kind.ToString(), _enemySprites[kind], 1f, stats[0], stats[2], start, enemy);
            enemy.Speed = stats[1];
            enemy.CoreDamage = stats[3];
            enemy.ContactDps = stats[4];

            // The art faces left (chaser), right (ranged) or the camera (bruiser, boss).
            enemy.Facing = kind == Kind.Chaser ? -1f : kind == Kind.Ranged ? 1f : 0f;
            enemy.FireTimer = kind == Kind.Boss ? 2.5f : 1.5f;

            var spriteHeight = _enemySprites[kind] != null ? _enemySprites[kind].rect.height / _enemySprites[kind].pixelsPerUnit : 1.5f;
            AddHealthBar(enemy, spriteHeight + 0.25f, kind == Kind.Boss ? 2.4f : 1f);

            if (kind == Kind.Boss)
            {
                enemy.Telegraph = Demo3DVisuals.Flat(enemy.Root, "Telegraph", _telegraphSprite, 0.05f);
                enemy.Telegraph.gameObject.SetActive(false);
            }

            _enemies.Add(enemy);
            return enemy;
        }

        private void UpdatePlayer(float deltaTime)
        {
            var move = Vector2.zero;
            var fire = false;
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            var pad = Gamepad.current;

            if (_auto)
            {
                BotControl(out move, out fire);
            }
            else
            {
                if (keyboard != null)
                {
                    move += new Vector2((keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f), (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f));
                }

                if (pad != null)
                {
                    move += pad.leftStick.ReadValue();
                    var stick = pad.rightStick.ReadValue();

                    if (stick.sqrMagnitude > 0.06f)
                    {
                        _aim = stick.normalized;
                        _padAim = true;
                    }

                    fire |= pad.rightTrigger.ReadValue() > 0.4f;
                }

                if (mouse != null)
                {
                    _padAim &= mouse.delta.ReadValue().sqrMagnitude < 1f;
                    fire |= mouse.leftButton.isPressed;

                    if (!_padAim && TryMouseGround(mouse.position.ReadValue(), out var ground) && (ground - _player.Position).sqrMagnitude > 0.01f)
                    {
                        _aim = (ground - _player.Position).normalized;
                    }
                }
            }

            _player.Position = ArenaGeometry.Slide(_arena.Outline, _arena.Landmark, _player.Position, Vector2.ClampMagnitude(move, 1f) * PlayerSpeed * deltaTime, PlayerRadius);
            _player.Root.localPosition = Demo3DVisuals.World(_player.Position);

            if (_player.Visual != null && Mathf.Abs(_aim.x) > 0.2f)
            {
                _player.Visual.localScale = new Vector3(_aim.x < 0f ? -1f : 1f, 1f, 1f);
            }

            _sinceHurt += deltaTime;

            if (_sinceHurt > 3f)
            {
                _player.Health = Mathf.Min(PlayerHealth, _player.Health + PlayerRegen * deltaTime);
            }

            _fireTimer -= deltaTime;

            if (fire && _fireTimer <= 0f)
            {
                _fireTimer = FireInterval;
                Fire(_player.Position + _aim * 0.5f, _aim * BulletSpeed, BulletDamage, 0.85f, false, 0f, ShotHeight);
            }
        }

        private bool TryMouseGround(Vector2 screen, out Vector2 ground)
        {
            var ray = _camera.ScreenPointToRay(screen);
            var plane = new Plane(Vector3.up, new Vector3(0f, ShotHeight, 0f));
            ground = Vector2.zero;

            if (!plane.Raycast(ray, out var distance))
            {
                return false;
            }

            ground = Demo3DVisuals.Plane(ray.GetPoint(distance));
            return true;
        }

        // The `auto` bot: stays between the Core and the nearest enemy, aims at it, holds fire.
        private void BotControl(out Vector2 move, out bool fire)
        {
            var target = Nearest(_player.Position, 16f);
            var anchor = _arena.Core + (target != null ? (target.Position - _arena.Core).normalized * 3.2f : new Vector2(0f, -2.6f));

            // A target already at the Core (the boss) is fought from range, not from inside its reach.
            if (target != null && Vector2.Distance(target.Position, _arena.Core) < 4f)
            {
                anchor = target.Position + (_player.Position - target.Position).normalized * (target.Radius + 4.5f);
            }
            move = Vector2.ClampMagnitude((anchor - _player.Position) * 0.8f, 1f);

            foreach (var enemy in _enemies)
            {
                var away = _player.Position - enemy.Position;

                if (away.magnitude < enemy.Radius + 1.6f)
                {
                    move += away.normalized;
                }
            }

            fire = target != null;

            if (target != null)
            {
                _aim = (target.Position - _player.Position).normalized;
            }
        }

        private Enemy Nearest(Vector2 from, float range)
        {
            Enemy best = null;
            var bestDistance = range;

            foreach (var enemy in _enemies)
            {
                var distance = Vector2.Distance(from, enemy.Position) - enemy.Radius;

                if (distance < bestDistance)
                {
                    best = enemy;
                    bestDistance = distance;
                }
            }

            return best;
        }

        private void UpdateEnemies(float deltaTime)
        {
            for (var index = _enemies.Count - 1; index >= 0; index--)
            {
                var enemy = _enemies[index];

                if (MoveEnemy(enemy, deltaTime))
                {
                    continue; // spent itself on the Core
                }

                if (Vector2.Distance(enemy.Position, _player.Position) < enemy.Radius + PlayerRadius)
                {
                    HurtPlayer(enemy.ContactDps * deltaTime);
                }

                if (enemy.Kind == Kind.Ranged)
                {
                    RangedAttack(enemy, deltaTime);
                }
                else if (enemy.Kind == Kind.Boss)
                {
                    BossAttack(enemy, deltaTime);
                }
            }
        }

        // True when the enemy reached the Core and was used up.
        private bool MoveEnemy(Enemy enemy, float deltaTime)
        {
            var waypoint = enemy.Path[enemy.Next];
            var atCore = enemy.Next == enemy.Path.Count - 1;
            var toWaypoint = waypoint - enemy.Position;
            var stopAt = atCore ? Demo3DArena.CoreRadius + enemy.Radius * 0.6f : 0f;

            if (atCore && toWaypoint.magnitude <= stopAt)
            {
                enemy.AttackTimer -= deltaTime;

                if (enemy.AttackTimer <= 0f)
                {
                    HurtCore(enemy.CoreDamage);
                    enemy.AttackTimer = 1f;

                    if (enemy.Kind != Kind.Boss)
                    {
                        RemoveEnemy(enemy, false);
                        return true;
                    }
                }

                return false;
            }

            if (!atCore && toWaypoint.magnitude < 0.5f)
            {
                enemy.Next++;
            }

            var step = toWaypoint.normalized * enemy.Speed;

            foreach (var other in _enemies)
            {
                var apart = enemy.Position - other.Position;
                var reach = (enemy.Radius + other.Radius) * 0.8f;

                if (other != enemy && apart.sqrMagnitude < reach * reach && apart.sqrMagnitude > 1e-6f)
                {
                    step += apart.normalized * enemy.Speed * 0.6f;
                }
            }

            enemy.Position = ArenaGeometry.Slide(_arena.Outline, _arena.Landmark, enemy.Position, Vector2.ClampMagnitude(step, enemy.Speed) * deltaTime, BodyWalkRadius);
            enemy.Root.localPosition = Demo3DVisuals.World(enemy.Position);

            if (enemy.Facing != 0f && enemy.Visual != null && Mathf.Abs(step.x) > 0.1f)
            {
                enemy.Visual.localScale = new Vector3(Mathf.Sign(step.x) == Mathf.Sign(enemy.Facing) ? 1f : -1f, 1f, 1f);
            }

            return false;
        }

        private void RangedAttack(Enemy enemy, float deltaTime)
        {
            enemy.FireTimer -= deltaTime;
            var toPlayer = _player.Position - enemy.Position;

            if (enemy.FireTimer <= 0f && toPlayer.magnitude < 9f)
            {
                enemy.FireTimer = 2.2f;
                Fire(enemy.Position + toPlayer.normalized * 0.6f, toPlayer.normalized * 9f, 7f, 1.4f, true, 0f, ShotHeight);
            }
        }

        // One readable signature: a ring telegraphed under the boss, then twenty bolts outward.
        private void BossAttack(Enemy boss, float deltaTime)
        {
            boss.FireTimer -= deltaTime;
            var charging = boss.FireTimer < 0.9f;
            boss.Telegraph.gameObject.SetActive(charging);

            if (charging)
            {
                var size = Mathf.Lerp(5f, 2.5f, Mathf.Clamp01(boss.FireTimer / 0.9f));
                boss.Telegraph.localScale = Vector3.one * size;
            }

            if (boss.FireTimer > 0f)
            {
                return;
            }

            boss.FireTimer = 3.2f;
            const int bolts = 20;
            var turn = Random.Range(0f, Mathf.PI * 2f / bolts);

            for (var index = 0; index < bolts; index++)
            {
                var angle = turn + index * Mathf.PI * 2f / bolts;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Fire(boss.Position + direction * 1.2f, direction * 6.5f, 8f, 2.6f, true, 0f, ShotHeight);
            }

            OnBossRing();
        }

        private void UpdateTowers(float deltaTime)
        {
            foreach (var tower in _towers)
            {
                tower.Timer -= deltaTime;
                var target = Nearest(tower.Position, tower.Range);

                if (target == null || tower.Timer > 0f)
                {
                    continue;
                }

                tower.Timer = tower.Interval;
                var toTarget = target.Position - tower.Position;

                if (tower.Splash > 0f)
                {
                    // Mortar: lobbed at where the target stands now, bursting there.
                    var flight = 0.9f;
                    Fire(tower.Position, toTarget / flight, tower.Damage, flight, false, tower.Splash, 1.6f, true);
                }
                else
                {
                    Fire(tower.Position + toTarget.normalized * 0.4f, toTarget.normalized * 18f, tower.Damage, 0.7f, false, 0f, 1.5f);
                }
            }
        }

        private void Fire(Vector2 from, Vector2 velocity, float damage, float life, bool hostile, float splash, float height, bool lobbed = false)
        {
            var visual = Demo3DVisuals.Flat(_runRoot, hostile ? "Bolt" : "Bullet", hostile ? _boltSprite : _bulletSprite, 0f);
            visual.localPosition = Demo3DVisuals.World(from, height);
            visual.localRotation = Quaternion.Euler(0f, -Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg, 0f);

            if (lobbed)
            {
                visual.localScale = Vector3.one * 1.6f;
            }

            _shots.Add(new Shot { Visual = visual, Position = from, Velocity = velocity, Damage = damage, Life = life, Duration = life, Splash = splash, Hostile = hostile, Lobbed = lobbed });
        }

        private void UpdateShots(float deltaTime)
        {
            for (var index = _shots.Count - 1; index >= 0; index--)
            {
                var shot = _shots[index];
                shot.Position += shot.Velocity * deltaTime;
                shot.Life -= deltaTime;
                var height = shot.Lobbed ? 0.6f + Mathf.Sin(Mathf.PI * (1f - shot.Life / shot.Duration)) * 2.4f : shot.Visual.localPosition.y;
                shot.Visual.localPosition = Demo3DVisuals.World(shot.Position, height);

                if (ShotEnds(shot))
                {
                    _shots.RemoveAt(index);
                    Destroy(shot.Visual.gameObject);
                }
            }
        }

        private bool ShotEnds(Shot shot)
        {
            if (shot.Lobbed)
            {
                if (shot.Life > 0f)
                {
                    return false;
                }

                Explode(shot.Position, shot.Splash, shot.Damage);
                return true;
            }

            if (shot.Life <= 0f || !ArenaLayoutVariant.Contains(_arena.Outline, shot.Position)
                || (_arena.Landmark != null && ArenaLayoutVariant.Contains(_arena.Landmark, shot.Position)))
            {
                return true;
            }

            if (shot.Hostile)
            {
                if (Vector2.Distance(shot.Position, _player.Position) < PlayerRadius + 0.2f && _phase != Phase.Won && _phase != Phase.Lost)
                {
                    HurtPlayer(shot.Damage);
                    Effect(_sparkSprite, shot.Position, 0.7f, 0.12f, 1.4f);
                    return true;
                }

                return false;
            }

            foreach (var enemy in _enemies)
            {
                if (Vector2.Distance(shot.Position, enemy.Position) < enemy.Radius + 0.2f)
                {
                    Effect(_sparkSprite, shot.Position, 0.6f, 0.1f, 1.3f);
                    HurtEnemy(enemy, shot.Damage);
                    return true;
                }
            }

            return false;
        }

        private void Explode(Vector2 at, float radius, float damage)
        {
            Effect(_burstSprite, at, radius * 1.4f, 0.3f, 1.3f);

            for (var index = _enemies.Count - 1; index >= 0; index--)
            {
                if (index < _enemies.Count && Vector2.Distance(at, _enemies[index].Position) < radius + _enemies[index].Radius)
                {
                    HurtEnemy(_enemies[index], damage);
                }
            }
        }

        private void HurtEnemy(Enemy enemy, float damage)
        {
            if (enemy.Health <= 0f)
            {
                return;
            }

            enemy.Health -= damage;
            enemy.BarFill.parent.gameObject.SetActive(true);
            var fraction = Mathf.Clamp01(enemy.Health / enemy.MaxHealth);
            var width = enemy.BarFill.parent.Find("Back").localScale.x - 0.04f;
            enemy.BarFill.localScale = new Vector3(width * fraction, 0.1f, 1f);
            enemy.BarFill.localPosition = new Vector3(-width * (1f - fraction) * 0.5f, 0f, -0.01f);

            if (enemy.Health <= 0f)
            {
                RemoveEnemy(enemy, true);
            }
        }

        private void RemoveEnemy(Enemy enemy, bool killed)
        {
            _enemies.Remove(enemy);
            Effect(_burstSprite, enemy.Position, enemy.Radius * 3f, 0.35f, 1.4f);

            if (killed && enemy.Kind == Kind.Boss)
            {
                Effect(_burstSprite, enemy.Position, 6f, 0.8f, 1.6f);
            }

            enemy.Root.name += "_dead";
            Destroy(enemy.Root.gameObject);
        }

        private void HurtPlayer(float damage)
        {
            if (_phase == Phase.Won || _phase == Phase.Lost)
            {
                return;
            }

            _player.Health -= damage;
            _sinceHurt = 0f;

            if (_player.Health <= 0f)
            {
                _player.Health = 0f;
                EndRun(false, "player down");
            }
        }

        private void HurtCore(float damage)
        {
            if (_phase == Phase.Won || _phase == Phase.Lost)
            {
                return;
            }

            _core = Mathf.Max(0f, _core - damage);
            _coreFlash = 1f;

            if (_core <= 0f)
            {
                EndRun(false, "core destroyed");
            }
        }

        private void Effect(Sprite sprite, Vector2 at, float size, float duration, float grow)
        {
            var visual = Demo3DVisuals.Billboard(_runRoot, "Fx", sprite, 0.5f);

            if (visual == null)
            {
                return;
            }

            visual.localPosition = Demo3DVisuals.World(at, ShotHeight);
            visual.localScale = Vector3.one * size;
            _effects.Add(new Fx { Visual = visual, Life = duration, Duration = duration, Size = size, Grow = grow });
        }

        private void UpdateEffects(float deltaTime)
        {
            for (var index = _effects.Count - 1; index >= 0; index--)
            {
                var effect = _effects[index];
                effect.Life -= deltaTime;

                if (effect.Life <= 0f)
                {
                    _effects.RemoveAt(index);
                    Destroy(effect.Visual.gameObject);
                    continue;
                }

                var t = 1f - effect.Life / effect.Duration;
                effect.Visual.localScale = Vector3.one * effect.Size * Mathf.Lerp(1f, effect.Grow, t) * (t > 0.7f ? (1f - t) / 0.3f : 1f);
            }
        }
    }
}
