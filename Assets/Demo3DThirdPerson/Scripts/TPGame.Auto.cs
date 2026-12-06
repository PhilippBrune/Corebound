using System.Collections.Generic;
using System.IO;
using Heartforge.Demo3D;
using UnityEngine;

namespace Heartforge.Demo3DTP
{
    // The `auto` bot (fights with every weapon at once, reloads once by hand, picks a card, shops,
    // builds, kites the boss and steps out of its telegraphs), the periodic log sample and the
    // screenshots. ScreenCapture keeps only the last capture of a frame, so shots queue and leave one
    // per frame.
    public sealed partial class TPGame
    {
        private const float AutoTimeLimit = 600f;
        private const float SampleSeconds = 5f;
        private const float BotMenuSeconds = 1.3f;

        private readonly HashSet<string> _shotsTaken = new HashSet<string>();
        private readonly Queue<string> _shotQueue = new Queue<string>();
        private float _sampleTimer;
        private float _endTimer;
        private int _botShopWave = -1;
        private int _lastBuiltPad = -1;
        private float _botBuildTimer;
        private int _botBuiltWave = -1;
        private bool _botReloadedByHand;
        private float _telegraphShotAt = float.MaxValue;
        private float _strafe = 1f;
        private float _closeUpHeld;

        private static string ShotFolder => Path.Combine(Directory.GetCurrentDirectory(), "Temp", "Demo3DTPShots");

        private void TakeShot(string name)
        {
            if (_shotsTaken.Add(name))
            {
                _shotQueue.Enqueue(name);
            }
        }

        private void OnTelegraph()
        {
            _telegraphShotAt = _runTime + 0.45f;
        }

        private void BotControl(float deltaTime, out Vector2 move, out bool fire)
        {
            move = Vector2.zero;
            fire = false;

            if (_phase == Phase.Build)
            {
                move = BotBuild(deltaTime);
                return;
            }

            var target = _boss != null ? _boss : Nearest(_arena.Core, 200f);

            if (target == null)
            {
                return;
            }

            move = target == _boss ? BotKite(deltaTime) : BotGuard(target);

            if (InDanger(_player.Position, out var escape))
            {
                move = escape * 2f;
            }

            var toTarget = target.Position - _player.Position;
            _yaw = Mathf.MoveTowardsAngle(_yaw, TPMath.YawOf(toTarget), 300f * deltaTime);
            _pitch = Mathf.MoveTowards(_pitch, Mathf.Clamp(TPMath.PitchForAimDistance(toTarget.magnitude, PivotHeight, ShotHeight), MinPitch, MaxPitch), 60f * deltaTime);
            fire = Mathf.Abs(Mathf.DeltaAngle(_yaw, TPMath.YawOf(toTarget))) < 8f && toTarget.magnitude < 15f && ClearShot(_player.Position, target.Position);

            // Hold fire once and let the first enemy come close, for the voxel close-up.
            if (!_shotsTaken.Contains("voxel_enemies_close") && target != _boss && toTarget.magnitude < 12f && _closeUpHeld < 6f)
            {
                _closeUpHeld += deltaTime;
                fire = false;
                move = Vector2.ClampMagnitude(toTarget, 1f) * 0.6f;

                _yaw = TPMath.YawOf(toTarget) + 16f;

                if (toTarget.magnitude < 3.4f)
                {
                    _pitch = 20f;
                    TakeShot("voxel_enemies_close");
                }
            }

            // One reload by hand, in a fight, once the start weapon is down to a third.
            if (!_botReloadedByHand && fire && _wave >= 2 && _magazines[0].Ammo > 0 && _magazines[0].Ammo < _magazines[0].Size / 3)
            {
                _botReloadedByHand = true;
                _manualReload = true;
            }
        }

        // Waves: hold a spot between the Core and the enemy closest to it, a few metres in front of that
        // enemy, and keep clear of bodies.
        private Vector2 BotGuard(Enemy target)
        {
            var toTarget = target.Position - _arena.Core;
            var anchor = _arena.Core + toTarget.normalized * Mathf.Clamp(toTarget.magnitude - 7f, 2f, 12f);
            var move = Vector2.ClampMagnitude((anchor - _player.Position) * 0.8f, 1f);

            foreach (var enemy in _enemies)
            {
                var away = _player.Position - enemy.Position;

                if (away.magnitude < enemy.Radius + 1.8f)
                {
                    move += away.normalized;
                }
            }

            return move;
        }

        // The boss: stay outside its fan's reach and circle it, turning the other way when a wall stops
        // us; circle harder while the landmark blocks the shot.
        private Vector2 BotKite(float deltaTime)
        {
            var away = _player.Position - _boss.Position;
            var keep = CurrentPhase != null ? CurrentPhase.AttackPatternData.AttackRange + 2.5f : 9f;
            var distance = away.magnitude;
            // Inside the keep distance backing off wins over everything; outside it closes in gently.
            var radial = distance < keep ? away.normalized * Mathf.Clamp01((keep - distance) / 1f) * 1.5f : -away.normalized * Mathf.Clamp01((distance - keep) / 2f);
            var tangent = new Vector2(-away.y, away.x).normalized * _strafe * (ClearShot(_player.Position, _boss.Position) ? 0.5f : 1f);

            // A fan winding up while we are in reach: side-step across it.
            if (_bossWindup >= 0f && distance < keep)
            {
                tangent *= 2f;
            }
            var next = _player.Position + (radial + tangent) * PlayerSpeed * deltaTime * 3f;

            if (!ArenaGeometry.IsWalkable(_arena.Outline, _arena.Landmark, next, PlayerRadius + 0.3f))
            {
                _strafe = -_strafe;
            }

            return radial + tangent;
        }

        // Walk to the free pad nearest the Core while a tower is affordable and build there; then step
        // back, look at the new tower for a screenshot and start the wave.
        private Vector2 BotBuild(float deltaTime)
        {
            _botBuildTimer += deltaTime;
            var cheapest = int.MaxValue;

            foreach (var data in _towerTypes)
            {
                cheapest = Mathf.Min(cheapest, TPMath.Price(data.BuildCost, _cards.PurchaseCostMultiplier));
            }

            var builtThisPhase = _botBuiltWave == _wave;
            var pad = NearestFreePad(_arena.Core + (_arena.Variant.GatePosition(_wave % _gatePaths.Length) - _arena.Core) * 0.35f, 200f);

            if (!builtThisPhase && _scrap >= cheapest && pad >= 0)
            {
                var toPad = _pads[pad] - _player.Position;
                _yaw = Mathf.MoveTowardsAngle(_yaw, TPMath.YawOf(toPad), 240f * deltaTime);
                _pitch = Mathf.MoveTowards(_pitch, 14f, 30f * deltaTime);

                if (toPad.magnitude < 0.6f)
                {
                    _botBuild = true;
                    return Vector2.zero;
                }

                return Vector2.ClampMagnitude(toPad, 1f);
            }

            if (!builtThisPhase)
            {
                _botNextWave = _botBuildTimer > 1.5f;
                return Vector2.zero;
            }

            var tower = _pads[_lastBuiltPad];
            var lookout = Lookout(tower);
            var toLookout = lookout - _player.Position;
            var toTower = tower - _player.Position;
            _yaw = Mathf.MoveTowardsAngle(_yaw, TPMath.YawOf(toTower), 240f * deltaTime);
            _pitch = Mathf.MoveTowards(_pitch, 16f, 30f * deltaTime);

            if (toLookout.magnitude > 0.4f && _botBuildTimer < 12f)
            {
                return Vector2.ClampMagnitude(toLookout, 1f);
            }

            if (Mathf.Abs(Mathf.DeltaAngle(_yaw, TPMath.YawOf(toTower))) < 3f)
            {
                TakeShot("tower_built_wave" + _wave);
                _botNextWave = _botBuildTimer > 3f && _shotQueue.Count == 0;
            }

            return Vector2.zero;
        }

        // Nothing but floor between the two points (the landmark block stops shots).
        private bool ClearShot(Vector2 from, Vector2 to)
        {
            if (_arena.Landmark == null)
            {
                return true;
            }

            var steps = Mathf.CeilToInt(Vector2.Distance(from, to) / 0.5f);

            for (var step = 1; step < steps; step++)
            {
                if (Heartforge.Gameplay.Shared.ArenaLayoutVariant.Contains(_arena.Landmark, Vector2.Lerp(from, to, step / (float)steps)))
                {
                    return false;
                }
            }

            return true;
        }

        // A walkable spot 4.5 m from the tower, away from the Core if possible.
        private Vector2 Lookout(Vector2 tower)
        {
            var away = (tower - _arena.Core).normalized;

            foreach (var direction in new[] { -away, new Vector2(away.y, -away.x), new Vector2(-away.y, away.x), away })
            {
                if (ArenaGeometry.IsWalkable(_arena.Outline, _arena.Landmark, tower + direction * 4.5f, 0.6f))
                {
                    return tower + direction * 4.5f;
                }
            }

            return _arena.Core;
        }

        private int BotMenuChoice()
        {
            var shotName = _menuKind == MenuKind.Card ? "card_choice" : _menuKind == MenuKind.Shop ? "shop" : "build_menu";

            if (_menuAge > 0.9f)
            {
                TakeShot(shotName);
            }

            if (_menuAge < BotMenuSeconds || _shotQueue.Count > 0)
            {
                return -1;
            }

            switch (_menuKind)
            {
                case MenuKind.Card:
                    return BotCardChoice();
                case MenuKind.Shop:
                    return BotShopChoice();
                default:
                    return BotTowerChoice();
            }
        }

        // A weapon the bot does not have yet first, else the first card.
        private int BotCardChoice()
        {
            var weapon = _offeredCards.FindIndex(card => card.IsWeaponCard);
            return weapon >= 0 ? weapon : 0;
        }

        // One weapon per visit if affordable, else a repair when hurt, else Continue.
        private int BotShopChoice()
        {
            var continueIndex = _shopOffers.Count;

            for (var index = 0; index < _shopOffers.Count && _botShopWave != _wave; index++)
            {
                if (_shopOffers[index].IsWeapon && _scrap >= TPMath.Price(_shopOffers[index].BaseCost, _cards.PurchaseCostMultiplier))
                {
                    _botShopWave = _wave;
                    return index;
                }
            }

            var repair = _shopOffers.FindIndex(offer => offer.IsRepair);

            if (repair >= 0 && _player.Health < _player.MaxHealth * 0.6f && _scrap >= TPMath.Price(_shopOffers[repair].BaseCost, _cards.PurchaseCostMultiplier))
            {
                return repair;
            }

            return continueIndex;
        }

        // The cheapest affordable type not yet standing, else the cheapest affordable, else Cancel.
        private int BotTowerChoice()
        {
            var best = -1;

            for (var index = 0; index < _towerTypes.Length; index++)
            {
                if (!_menuRows[index].Enabled)
                {
                    continue;
                }

                var type = _towerTypes[index];
                var fresh = !_towers.Exists(tower => tower.Data == type);
                var bestFresh = best >= 0 && !_towers.Exists(tower => tower.Data == _towerTypes[best]);

                if (best < 0 || (fresh && !bestFresh) || (fresh == bestFresh && type.BuildCost < _towerTypes[best].BuildCost))
                {
                    best = index;
                }
            }

            return best >= 0 ? best : _menuRows.Count - 1;
        }

        private void UpdateAutoRun(float deltaTime)
        {
            if (_shotQueue.Count > 0)
            {
                Directory.CreateDirectory(ShotFolder);
                var name = _shotQueue.Dequeue();
                ScreenCapture.CaptureScreenshot(Path.Combine(ShotFolder, name + ".png"));
                Debug.Log("[Demo3DTP] SHOT " + name);
            }

            _sampleTimer -= deltaTime;

            if (_sampleTimer <= 0f)
            {
                _sampleTimer = SampleSeconds;
                Debug.Log("[Demo3DTP] t=" + _runTime.ToString("0") + " " + _phase + " wave=" + _wave + " enemies=" + _enemies.Count + " shots=" + _shots.Count
                    + " player=" + _player.Health.ToString("0") + " core=" + _core.ToString("0") + " scrap=" + _scrap + " ammo=" + AmmoLine()
                    + (_boss != null ? " boss=" + _boss.Health.ToString("0") + "/" + _boss.MaxHealth.ToString("0") : string.Empty)
                    + " fps=" + (1f / Mathf.Max(0.0001f, Time.smoothDeltaTime)).ToString("0"));
            }

            if (!_auto)
            {
                return;
            }

            ShootScenes();
            var over = _phase == Phase.Won || _phase == Phase.Lost || _runTime > AutoTimeLimit;

            if (!over)
            {
                return;
            }

            _endTimer += deltaTime;

            if (_endTimer > 1f)
            {
                TakeShot(_phase == Phase.Won ? "won" : _phase == Phase.Lost ? "lost" : "timeout");
            }

            if (_endTimer > 2.5f && _shotQueue.Count == 0)
            {
                _auto = false;
                Debug.Log("[Demo3DTP] SUMMARY waves=" + _wave + " result=" + _phase + " weapons=" + OwnedNames() + " towers=" + _towers.Count + " reloads=" + TotalReloads()
                    + " volleys[" + VolleyLine() + "] damage[" + DamageReport() + "]");
                Debug.Log("[Demo3DTP] auto run done, leaving Play Mode");
#if UNITY_EDITOR
                UnityEditor.EditorApplication.ExitPlaymode();
#endif
            }
        }

        private string AmmoLine()
        {
            var parts = new List<string>();

            for (var index = 0; index < _owned.Count; index++)
            {
                parts.Add(_magazines[index].IsReloading ? "R" : _magazines[index].Ammo.ToString());
            }

            return string.Join("/", parts);
        }

        private string VolleyLine()
        {
            var parts = new List<string>();

            foreach (var pair in _volleys)
            {
                parts.Add(pair.Key.DisplayName + "=" + pair.Value);
            }

            return string.Join(", ", parts);
        }

        private void ShootScenes()
        {
            if (_menuOpen)
            {
                return;
            }

            if (_telegraphs.Count > 0 && _runTime > _telegraphShotAt)
            {
                TakeShot("boss_telegraph_" + _telegraphs[0].Kind);
            }

            if (_boss != null && _bossPhase == 1 && _runTime - _phaseStart > 1.2f)
            {
                TakeShot("boss_phase2");
            }

            if (_boss != null && Vector2.Distance(_boss.Position, _player.Position) < 13f && _runTime - _bossStart > 3f)
            {
                TakeShot("boss");
            }

            if (_phase != Phase.Wave)
            {
                return;
            }

            foreach (var enemy in _enemies)
            {
                var offset = enemy.Position - _player.Position;
                var ahead = Vector2.Dot(offset.normalized, AimDirection);

                if (offset.magnitude > 22f && ahead > 0.9f)
                {
                    TakeShot("combat_large_map");
                }

                if (offset.magnitude < 6f && ahead > 0.85f && _wave >= 2)
                {
                    TakeShot("voxel_enemies_close");
                }
            }

            if (_owned.Count >= 2 && _magazines.Exists(magazine => magazine.IsReloading && magazine.ReloadProgress > 0.3f))
            {
                TakeShot("reload_hud");
            }

            if (_owned.Count >= 3 && _firing && Nearest(_player.Position, 10f) != null)
            {
                TakeShot("all_weapons_firing");
            }
        }
    }
}
