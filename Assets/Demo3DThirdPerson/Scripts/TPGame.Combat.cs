using System.Collections.Generic;
using System.Text;
using Heartforge.Demo3D;
using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Heartforge.Demo3DTP
{
    // Player, weapons, enemies, shots and effects of the third-person slice.
    public sealed partial class TPGame
    {
        private class Body
        {
            public Transform Root;
            public Transform Visual;
            public Transform BarFill;
            public Vector2 Position;
            public float Health;
            public float MaxHealth;
            public float Radius;
        }

        private sealed class Enemy : Body
        {
            public int Kind; // 0 chaser, 1 ranged, 2 bruiser, 3 boss
            public float Speed;
            public float CoreDamage;
            public float ContactDps;
            public float ArtYaw; // the yaw the voxel model's art faces, so it can be turned to its heading
            public float FireTimer;
            public float AttackTimer;
            public float DamageTaken = 1f;
            public List<Vector2> Path;
            public int Next;
        }

        private sealed class Shot
        {
            public Transform Visual;
            public Vector2 Position;
            public Vector2 Velocity;
            public float Damage;
            public float Life;
            public float Duration;
            public float Splash;
            public bool Hostile;
            public bool Lobbed;
            public int Pierce;
            public string Source;
            public float Height;
            public readonly HashSet<Enemy> Hit = new HashSet<Enemy>();
        }

        private sealed class Fx
        {
            public Transform Visual;
            public float Life;
            public float Duration;
            public float Size;
            public float Grow;
        }

        // shortcut: weapon and tower damage come from the real assets, enemy health and speed from the
        // Demo3D slice; one factor maps the game's damage scale onto those enemies. Re-tune both together.
        private const float DamageScale = 8f;
        // shortcut: the real Launcher bursts through its status/area code; the demo gives it one fixed radius.
        private const float LauncherSplash = 1.7f;
        private const float BeamHalfWidth = 0.35f;
        private const float PlayerSpeed = 7f;
        private const float PlayerHealth = 100f;
        private const float PlayerRadius = 0.4f;
        private const float PlayerRegen = 5f;
        private const float BodyWalkRadius = 0.3f;
        private const int StartScrap = 10;
        private const int VoxelCells = 30;
        private const int VoxelDepth = 5;
        private const float VoxelHeightFactor = 2f;
        private const string EnemyFolder = "Assets/Art/Characters/Enemies/";
        private const string BulletSheet = "Assets/Art/Combat/Projectiles/projectile_sheet_core.png";

        // shortcut: the first bullet of projectile_sheet_core.png, as measured for Demo3D on 2026-11-30.
        private static readonly Rect BulletRect = new Rect(124f, 486f, 107f, 56f);
        // health, speed, radius, core damage, contact damage per second, scrap
        private static readonly float[][] EnemyStats = { new[] { 40f, 3.2f, 0.6f, 6f, 14f, 2f }, new[] { 45f, 2.2f, 0.7f, 4f, 10f, 3f }, new[] { 130f, 1.6f, 1f, 14f, 24f, 5f } };
        // Which way each top-down sprite's art points: chaser left, ranged right, bruiser and boss down.
        private static readonly float[] ArtYaws = { -90f, 90f, 180f, 180f };

        private Body _player;
        private readonly List<Enemy> _enemies = new List<Enemy>();
        private readonly List<Shot> _shots = new List<Shot>();
        private readonly List<Fx> _effects = new List<Fx>();
        private readonly List<TPMagazine> _magazines = new List<TPMagazine>();
        private readonly Dictionary<string, float> _damageBy = new Dictionary<string, float>();
        private readonly Dictionary<WeaponData, int> _volleys = new Dictionary<WeaponData, int>();
        private float _sinceHurt;
        private float _invulnerability;
        private float _invulnerableUntil;
        private bool _firing;
        private float _releasedSeconds;
        private bool _manualReload;
        private Transform _beam;
        private Transform _aimMarker;

        private Sprite _playerSprite;
        private Sprite _bulletSprite;
        private Sprite _boltSprite;
        private Sprite _sparkSprite;
        private Sprite _burstSprite;
        private Sprite _shadowSprite;
        private Sprite _ringSprite;
        private Sprite _whiteSprite;
        private readonly Sprite[] _enemySprites = new Sprite[4];
        private Material _barBack;
        private Material _barFill;
        private Material _shadow;
        private Material _beamMaterial;
        private Material _voxelTemplate;

        private void LoadArt()
        {
            _playerSprite = Demo3DVisuals.LoadSprite("Assets/Art/Characters/Player/player_base_topdown.png", 1.7f);
            // Lying flat they read smaller than the old upright billboards, so the models are larger.
            _enemySprites[0] = Demo3DVisuals.LoadSprite(EnemyFolder + "enemy_chaser_topdown.png", 2.4f);
            _enemySprites[1] = Demo3DVisuals.LoadSprite(EnemyFolder + "enemy_ranged_pressure_topdown.png", 2.6f);
            _enemySprites[2] = Demo3DVisuals.LoadSprite(EnemyFolder + "enemy_bruiser_topdown.png", 3.2f);
            _enemySprites[3] = Demo3DVisuals.LoadSprite("Assets/Art/Characters/Bosses/boss_stage1_topdown.png", 7f);
            _bulletSprite = Demo3DVisuals.LoadSpriteRect(BulletSheet, BulletRect, 0.55f);
            _boltSprite = Demo3DVisuals.LoadSprite("Assets/Art/Combat/Projectiles/enemy_bolt_projectile.png", 0.7f);
            _sparkSprite = Demo3DVisuals.LoadSprite("Assets/Art/Combat/VFX/vfx_hit_spark.png", 1f);
            _burstSprite = Demo3DVisuals.LoadSprite("Assets/Art/Combat/VFX/vfx_enemy_death_burst.png", 1f);
            _shadowSprite = DebugSpriteFactory.ResolveSoftShadowSprite();
            _ringSprite = DebugSpriteFactory.ResolveRingSprite();
            _whiteSprite = DebugSpriteFactory.CreateSquare(DebugSpriteFactory.UnitPixelsPerUnit);
            _barBack = Demo3DVisuals.Glow(new Color(0.05f, 0.05f, 0.08f));
            _barFill = Demo3DVisuals.Glow(new Color(1f, 0.3f, 0.25f));
            _shadow = Demo3DVisuals.Soft(new Color(0f, 0f, 0f, 0.6f), _shadowSprite.texture);
            _beamMaterial = Demo3DVisuals.Glow(new Color(0.55f, 0.95f, 1f));
            _voxelTemplate = Demo3DVisuals.Lit(Color.white);

            // Built once here, so the first spawn of each type does not hitch.
            for (var kind = 0; kind < _enemySprites.Length; kind++)
            {
                TPVoxel.FromSprite(_enemySprites[kind], kind == 3 ? 40 : VoxelCells, kind == 3 ? 7 : VoxelDepth, VoxelHeightFactor, _voxelTemplate);
            }
        }

        private void ClearRunState()
        {
            _enemies.Clear();
            _shots.Clear();
            _effects.Clear();
            _towers.Clear();
            _spawnQueue.Clear();
            _damageBy.Clear();
            _volleys.Clear();
            _menuOpen = false;
            _boss = null;
            ClearTelegraphs();
        }

        private void CreatePlayer(Vector2 start)
        {
            _player = CreateBody("Player", PlayerHealth, PlayerRadius, start);
            _player.Visual = Demo3DVisuals.Billboard(_player.Root, "Sprite", _playerSprite);
            _beam = Demo3DVisuals.Box(_runRoot, "Beam", Vector3.zero, Vector3.one, _beamMaterial);
            _beam.gameObject.SetActive(false);
            _aimMarker = Demo3DVisuals.Flat(_runRoot, "AimMarker", _ringSprite, 0.04f, Demo3DVisuals.Soft(new Color(1f, 0.85f, 0.4f, 0.8f), _ringSprite.texture));
            _aimMarker.localScale = Vector3.one * 0.9f;
        }

        private Body CreateBody(string name, float health, float radius, Vector2 position, Body body = null)
        {
            body = body ?? new Body();
            body.Root = new GameObject(name).transform;
            body.Root.SetParent(_runRoot, false);
            body.Root.localPosition = Demo3DVisuals.World(position);
            body.Position = position;
            body.Health = body.MaxHealth = health;
            body.Radius = radius;
            Demo3DVisuals.Flat(body.Root, "BlobShadow", _shadowSprite, 0.03f, _shadow).localScale = Vector3.one * (radius * 2.6f);
            return body;
        }

        // The enemy's voxel model (TPVoxel), shared mesh and material per sprite, casting shadows.
        private Transform AddVoxelModel(Enemy enemy)
        {
            var kind = enemy.Kind;
            var model = TPVoxel.FromSprite(_enemySprites[kind], kind == 3 ? 40 : VoxelCells, kind == 3 ? 7 : VoxelDepth, VoxelHeightFactor, _voxelTemplate);

            if (model == null)
            {
                return null;
            }

            var visual = Demo3DVisuals.MeshObject(enemy.Root, "Voxels", model.Mesh, model.Material);
            visual.GetComponent<MeshRenderer>().receiveShadows = true;
            enemy.Visual = visual;
            AddHealthBar(enemy, model.Mesh.bounds.max.y + 0.5f, kind == 3 ? 2.4f : 1f);
            return visual;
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

        // Turns the voxel model so its art points along the heading.
        private static void Face(Enemy enemy, Vector2 heading, float deltaTime)
        {
            if (enemy.Visual == null || heading.sqrMagnitude < 1e-4f)
            {
                return;
            }

            var target = Quaternion.Euler(0f, TPMath.YawOf(heading) - enemy.ArtYaw, 0f);
            enemy.Visual.localRotation = Quaternion.RotateTowards(enemy.Visual.localRotation, target, 360f * deltaTime);
        }

        // ---- Player -------------------------------------------------------------------------------

        private void UpdatePlayer(float deltaTime)
        {
            Vector2 move;

            if (_auto)
            {
                BotControl(deltaTime, out move, out _firing);
            }
            else
            {
                ReadPlayerInput(deltaTime, out var input, out _firing);
                move = TPMath.CameraRelativeMove(input, _yaw);
            }

            var speed = PlayerSpeed * _cards.PlayerMovementSpeedMultiplier;
            _player.Position = ArenaGeometry.Slide(_arena.Outline, _arena.Landmark, _player.Position, Vector2.ClampMagnitude(move, 1f) * speed * deltaTime, PlayerRadius);
            _player.Root.localPosition = Demo3DVisuals.World(_player.Position);
            _aimMarker.localPosition = Demo3DVisuals.World(AimPoint(), 0.04f);

            _sinceHurt += deltaTime;

            if (_sinceHurt > 3f)
            {
                _player.Health = Mathf.Min(_player.MaxHealth, _player.Health + PlayerRegen * deltaTime);
            }

            UpdateWeapons(deltaTime);
        }

        private void ReadPlayerInput(float deltaTime, out Vector2 input, out bool fire)
        {
            input = Vector2.zero;
            fire = false;
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            var pad = Gamepad.current;

            if (keyboard != null)
            {
                input += new Vector2((keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f), (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f));
                _manualReload |= keyboard.rKey.wasPressedThisFrame;
            }

            if (pad != null)
            {
                input += pad.leftStick.ReadValue();
                var look = pad.rightStick.ReadValue();
                _yaw += look.x * StickYawSpeed * deltaTime;
                _pitch -= look.y * StickPitchSpeed * deltaTime;
                fire |= pad.rightTrigger.ReadValue() > 0.4f;
                _manualReload |= pad.buttonWest.wasPressedThisFrame;
            }

            if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                var delta = mouse.delta.ReadValue();
                _yaw += delta.x * MouseDegreesPerPixel;
                _pitch -= delta.y * MouseDegreesPerPixel;
                fire |= mouse.leftButton.isPressed;
            }

            _pitch = Mathf.Clamp(_pitch, MinPitch, MaxPitch);
        }

        private Vector2 AimDirection => TPMath.YawForward(_yaw);

        private Vector2 AimPoint() => _player.Position + AimDirection * TPMath.AimDistance(_pitch, PivotHeight, ShotHeight, MaxAimDistance);

        private void GainWeapon(WeaponData weapon)
        {
            if (_owned.Contains(weapon))
            {
                return;
            }

            _owned.Add(weapon);
            _magazines.Add(new TPMagazine(weapon.AttackPattern.MagazineSize, weapon.AttackPattern.ReloadSeconds));
        }

        private int TotalReloads()
        {
            var total = 0;
            _magazines.ForEach(magazine => total += magazine.Reloads);
            return total;
        }

        // Every owned weapon fires on its own interval at the aim, as in the 2D game; each has its own
        // magazine and reloads on its own. R / pad X reloads every magazine that is not full.
        private void UpdateWeapons(float deltaTime)
        {
            _releasedSeconds = _firing ? 0f : _releasedSeconds + deltaTime;
            var beamShown = false;

            for (var index = 0; index < _owned.Count; index++)
            {
                var weapon = _owned[index];
                var magazine = _magazines[index];
                var reloadsBefore = magazine.Reloads;

                if (_manualReload)
                {
                    magazine.BeginReload();
                }

                var interval = weapon.AttackPattern.FireIntervalSeconds * _cards.WeaponFireIntervalMultiplier;
                var fired = magazine.Tick(deltaTime, _firing, _releasedSeconds, _idleReloadDelay, interval);

                if (magazine.Reloads != reloadsBefore)
                {
                    Debug.Log("[Demo3DTP] RELOAD " + weapon.DisplayName + " (" + (_manualReload ? "manual" : magazine.Ammo <= 0 ? "empty" : "idle top-up") + ", "
                        + magazine.ReloadDuration.ToString("0.0") + " s) at t=" + _runTime.ToString("0.0"));
                }

                if (weapon.WeaponId == "weapon_beam")
                {
                    beamShown = _firing && !magazine.IsReloading;

                    if (beamShown)
                    {
                        PlaceBeam(weapon);
                    }
                }

                if (fired)
                {
                    FireWeapon(weapon);
                }
            }

            _manualReload = false;
            _beam.gameObject.SetActive(beamShown);
        }

        private void FireWeapon(WeaponData weapon)
        {
            _volleys[weapon] = (_volleys.TryGetValue(weapon, out var count) ? count : 0) + 1;
            var damage = weapon.DamageProfile.BaseDamage * DamageScale * _cards.WeaponDamageMultiplier;
            var speed = weapon.Projectile.Speed * _cards.ProjectileSpeedMultiplier;
            var from = _player.Position + AimDirection * weapon.AttackPattern.ProjectileSpawnDistance;

            if (weapon.WeaponId == "weapon_beam")
            {
                BeamTick(weapon, damage);
                return;
            }

            if (weapon.WeaponId == "weapon_launcher")
            {
                // Lobbed at the aim point (the camera's pitch sets the distance), up to the shell's real reach.
                var reach = Mathf.Min(Vector2.Distance(_player.Position, AimPoint()), speed * weapon.Projectile.LifetimeSeconds);
                var flight = Mathf.Max(0.35f, reach / speed);
                Fire(from, AimDirection * reach / flight, damage, flight, false, LauncherSplash, 1.4f, weapon.DisplayName, 0, true);
                return;
            }

            foreach (var direction in TPMath.ShotDirections(AimDirection, weapon))
            {
                Fire(from, direction * speed, damage, weapon.Projectile.LifetimeSeconds, false, 0f, ShotHeight + 0.3f, weapon.DisplayName, weapon.Projectile.PierceCount);
            }
        }

        private float BeamLength(WeaponData weapon) => weapon.Projectile.Speed * weapon.Projectile.LifetimeSeconds * _cards.ProjectileSpeedMultiplier;

        private void PlaceBeam(WeaponData weapon)
        {
            var length = BeamLength(weapon);
            var start = _player.Position + AimDirection * 0.4f;
            _beam.localPosition = Demo3DVisuals.World(start + AimDirection * length * 0.5f, ShotHeight + 0.3f);
            _beam.localRotation = Quaternion.Euler(0f, _yaw, 0f);
            _beam.localScale = new Vector3(0.22f + 0.05f * Mathf.Sin(Time.time * 40f), 0.22f, length);
        }

        // The beam is continuous: each fire interval it hits every enemy along it, up to its real pierce.
        private void BeamTick(WeaponData weapon, float damage)
        {
            var positions = _enemies.ConvertAll(enemy => enemy.Position);
            var radii = _enemies.ConvertAll(enemy => enemy.Radius);
            var hits = TPMath.BeamHits(_player.Position, AimDirection, BeamLength(weapon), BeamHalfWidth, positions, radii, weapon.Projectile.PierceCount + 1);
            var targets = hits.ConvertAll(index => _enemies[index]);

            foreach (var enemy in targets)
            {
                Effect(_sparkSprite, enemy.Position, 0.7f, 0.12f, 1.4f);
                HurtEnemy(enemy, damage, weapon.DisplayName);
            }
        }

        private void RefreshWeaponHud()
        {
            for (var index = 0; index < _owned.Count; index++)
            {
                var magazine = _magazines[index];
                var ammo = magazine.IsReloading ? "RELOAD" : magazine.HasMagazine ? magazine.Ammo + " / " + magazine.Size : "∞";
                var fill = magazine.IsReloading ? magazine.ReloadProgress : magazine.HasMagazine ? magazine.Ammo / (float)magazine.Size : 1f;
                _hud.SetWeapon(index, _owned.Count, _owned[index].DisplayName, ammo, fill, magazine.IsReloading);
            }
        }

        // ---- Enemies ------------------------------------------------------------------------------

        private void SpawnEnemy(int kind, int gate)
        {
            var path = _gatePaths[gate];
            var start = _arena.Variant.GatePosition(gate) + _arena.GateInward(gate) * 1.1f;
            var stats = EnemyStats[kind];
            var enemy = new Enemy { Kind = kind, Path = path, Next = Mathf.Min(1, path.Count - 1), ArtYaw = ArtYaws[kind] };
            CreateBody(kind == 0 ? "Chaser" : kind == 1 ? "Ranged" : "Bruiser", stats[0], stats[2], start, enemy);
            enemy.Speed = stats[1];
            enemy.CoreDamage = stats[3];
            enemy.ContactDps = stats[4];
            enemy.FireTimer = 1.5f;
            AddVoxelModel(enemy);
            Face(enemy, path[enemy.Next] - start, 1f);
            _enemies.Add(enemy);
        }

        private void UpdateEnemies(float deltaTime)
        {
            for (var index = _enemies.Count - 1; index >= 0; index--)
            {
                var enemy = _enemies[index];

                if (enemy.Kind == 3)
                {
                    continue; // the boss moves and attacks in UpdateBoss
                }

                if (MoveEnemy(enemy, deltaTime))
                {
                    continue;
                }

                if (Vector2.Distance(enemy.Position, _player.Position) < enemy.Radius + PlayerRadius)
                {
                    HurtPlayer(enemy.ContactDps * deltaTime);
                }

                enemy.FireTimer -= deltaTime;
                var toPlayer = _player.Position - enemy.Position;

                if (enemy.Kind == 1 && enemy.FireTimer <= 0f && toPlayer.magnitude < 9f)
                {
                    enemy.FireTimer = 2.2f;
                    Fire(enemy.Position + toPlayer.normalized * 0.6f, toPlayer.normalized * 9f, 7f, 1.4f, true, 0f, ShotHeight, "enemy", 0);
                }
            }
        }

        // True when the enemy reached the Core and was used up.
        private bool MoveEnemy(Enemy enemy, float deltaTime)
        {
            var waypoint = enemy.Path[enemy.Next];
            var atCore = enemy.Next == enemy.Path.Count - 1;
            var toWaypoint = waypoint - enemy.Position;

            if (atCore && toWaypoint.magnitude <= Demo3DArena.CoreRadius + enemy.Radius * 0.6f)
            {
                enemy.AttackTimer -= deltaTime;

                if (enemy.AttackTimer <= 0f)
                {
                    HurtCore(enemy.CoreDamage);
                    RemoveEnemy(enemy);
                    return true;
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
            Face(enemy, step, deltaTime);
            return false;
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

        // ---- Shots and damage ---------------------------------------------------------------------

        private void Fire(Vector2 from, Vector2 velocity, float damage, float life, bool hostile, float splash, float height, string source, int pierce, bool lobbed = false)
        {
            var visual = Demo3DVisuals.Billboard(_runRoot, hostile ? "Bolt" : "Bullet", hostile ? _boltSprite : _bulletSprite, 0.5f);
            visual.localPosition = Demo3DVisuals.World(from, height);

            if (lobbed)
            {
                visual.localScale = Vector3.one * 1.8f;
            }

            _shots.Add(new Shot { Visual = visual, Position = from, Velocity = velocity, Damage = damage, Life = life, Duration = life, Splash = splash,
                Hostile = hostile, Lobbed = lobbed, Pierce = pierce, Source = source, Height = height });
        }

        private void UpdateShots(float deltaTime)
        {
            for (var index = _shots.Count - 1; index >= 0; index--)
            {
                var shot = _shots[index];
                shot.Position += shot.Velocity * deltaTime;
                shot.Life -= deltaTime;
                var height = shot.Lobbed ? shot.Height + Mathf.Sin(Mathf.PI * (1f - shot.Life / shot.Duration)) * 2.4f - (1f - shot.Life / shot.Duration) * (shot.Height - 0.2f) : shot.Height;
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

                Explode(shot.Position, shot.Splash, shot.Damage, shot.Source);
                return true;
            }

            if (shot.Life <= 0f || !ArenaLayoutVariant.Contains(_arena.Outline, shot.Position)
                || (_arena.Landmark != null && ArenaLayoutVariant.Contains(_arena.Landmark, shot.Position)))
            {
                return true;
            }

            if (shot.Hostile)
            {
                if (Vector2.Distance(shot.Position, _player.Position) < PlayerRadius + 0.2f)
                {
                    HurtPlayer(shot.Damage, shot.Source);
                    Effect(_sparkSprite, shot.Position, 0.7f, 0.12f, 1.4f);
                    return true;
                }

                return false;
            }

            for (var index = _enemies.Count - 1; index >= 0; index--)
            {
                var enemy = _enemies[index];

                if (!shot.Hit.Contains(enemy) && Vector2.Distance(shot.Position, enemy.Position) < enemy.Radius + 0.2f)
                {
                    shot.Hit.Add(enemy);
                    Effect(_sparkSprite, shot.Position, 0.6f, 0.1f, 1.3f);
                    HurtEnemy(enemy, shot.Damage, shot.Source);

                    if (shot.Pierce-- <= 0)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private void Explode(Vector2 at, float radius, float damage, string source)
        {
            Effect(_burstSprite, at, radius * 1.6f, 0.35f, 1.3f);

            for (var index = _enemies.Count - 1; index >= 0; index--)
            {
                if (index < _enemies.Count && Vector2.Distance(at, _enemies[index].Position) < radius + _enemies[index].Radius)
                {
                    HurtEnemy(_enemies[index], damage, source);
                }
            }
        }

        private void HurtEnemy(Enemy enemy, float damage, string source)
        {
            if (enemy.Health <= 0f)
            {
                return;
            }

            damage *= enemy.DamageTaken;
            var dealt = Mathf.Min(enemy.Health, damage);
            _damageBy[source] = (_damageBy.TryGetValue(source, out var total) ? total : 0f) + dealt;
            enemy.Health -= damage;
            enemy.BarFill.parent.gameObject.SetActive(enemy.Kind != 3); // the boss has its HUD bar
            var fraction = Mathf.Clamp01(enemy.Health / enemy.MaxHealth);
            var width = enemy.BarFill.parent.Find("Back").localScale.x - 0.04f;
            enemy.BarFill.localScale = new Vector3(width * fraction, 0.1f, 1f);
            enemy.BarFill.localPosition = new Vector3(-width * (1f - fraction) * 0.5f, 0f, -0.01f);

            if (enemy.Health > 0f)
            {
                return;
            }

            if (enemy.Kind == 3)
            {
                OnBossKilled();
                return;
            }

            _scrap += Mathf.RoundToInt(EnemyStats[enemy.Kind][5] * _cards.ResourceGainMultiplier);
            _player.Health = Mathf.Min(_player.MaxHealth, _player.Health + _cards.HealPerKill);
            RemoveEnemy(enemy);
        }

        private void RemoveEnemy(Enemy enemy)
        {
            _enemies.Remove(enemy);
            Effect(_burstSprite, enemy.Position, enemy.Radius * 3f, 0.35f, 1.4f);
            enemy.Root.name += "_dead";
            Destroy(enemy.Root.gameObject);
        }

        // hitBy: a discrete hit (a shot, a slam, a charge), which grants the real game's short
        // invulnerability (CombatBalanceData.PlayerInvulnerabilitySeconds); null for contact damage over time.
        private void HurtPlayer(float damage, string hitBy = null)
        {
            if (_phase == Phase.Won || _phase == Phase.Lost || (hitBy != null && _runTime < _invulnerableUntil))
            {
                return;
            }

            if (hitBy != null)
            {
                _invulnerableUntil = _runTime + _invulnerability;

                if (hitBy.StartsWith("boss"))
                {
                    Debug.Log("[Demo3DTP] BOSS " + hitBy + " hit the player for " + (damage * _cards.IncomingDamageTakenMultiplier).ToString("0") + ", health "
                        + Mathf.Max(0f, _player.Health - damage * _cards.IncomingDamageTakenMultiplier).ToString("0"));
                }
            }

            _player.Health -= damage * _cards.IncomingDamageTakenMultiplier;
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

            _core = Mathf.Max(0f, _core - damage * _cards.CoreDamageTakenMultiplier);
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

        // ---- Text -----------------------------------------------------------------------------------

        private string OwnedNames() => string.Join(", ", _owned.ConvertAll(weapon => weapon.DisplayName));

        private string DamageReport()
        {
            var builder = new StringBuilder();

            foreach (var pair in _damageBy)
            {
                builder.Append(builder.Length > 0 ? ", " : string.Empty).Append(pair.Key).Append('=').Append(pair.Value.ToString("0"));
            }

            return builder.ToString();
        }
    }
}
