using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Heartforge.Demo3D
{
    // The playable slice: four waves walking Stage 1's lanes from its gates to the Core, three towers
    // on the layout's first pads, then the Stage 1 boss. Its own small loop - none of the game's
    // gameplay MonoBehaviours run here - and nothing is saved.
    public sealed partial class Demo3DGame : MonoBehaviour
    {
        private enum Phase { Intro, Wave, Break, BossIntro, Boss, Won, Lost }

        private enum Kind { Chaser, Ranged, Bruiser, Boss }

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
            public Kind Kind;
            public float Speed;
            public float CoreDamage;
            public float ContactDps;
            public float Facing;
            public float FireTimer;
            public float AttackTimer;
            public List<Vector2> Path;
            public int Next;
            public Transform Telegraph;
        }

        private sealed class Tower
        {
            public Vector2 Position;
            public float Range;
            public float Interval;
            public float Damage;
            public float Splash;
            public float Timer;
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
        }

        private sealed class Fx
        {
            public Transform Visual;
            public float Life;
            public float Duration;
            public float Size;
            public float Grow;
        }

        // Chasers, ranged, bruisers per wave.
        private static readonly int[][] Waves = { new[] { 8, 0, 0 }, new[] { 7, 3, 0 }, new[] { 8, 3, 2 }, new[] { 10, 4, 4 } };

        private const float PlayerSpeed = 6.5f;
        private const float PlayerHealth = 100f;
        private const float PlayerRadius = 0.4f;
        private const float PlayerRegen = 5f;
        private const float FireInterval = 0.11f;
        private const float BulletSpeed = 22f;
        private const float BulletDamage = 10f;
        private const float CoreHealth = 100f;
        private const float SpawnInterval = 0.65f;
        private const float ShotHeight = 0.9f;
        private const float BodyWalkRadius = 0.3f;

        private Demo3DArena _arena;
        private Camera _camera;
        private Demo3DHud _hud;
        private bool _auto;
        private Transform _runRoot;
        private Body _player;
        private readonly List<Enemy> _enemies = new List<Enemy>();
        private readonly List<Tower> _towers = new List<Tower>();
        private readonly List<Shot> _shots = new List<Shot>();
        private readonly List<Fx> _effects = new List<Fx>();
        private readonly Queue<Kind> _spawnQueue = new Queue<Kind>();
        private List<Vector2>[] _gatePaths;
        private Phase _phase;
        private float _phaseTimer;
        private int _wave;
        private float _spawnTimer;
        private int _gateCursor;
        private float _core;
        private float _fireTimer;
        private float _sinceHurt;
        private Vector2 _aim = Vector2.up;
        private bool _padAim;
        private Enemy _boss;
        private float _runTime;
        private float _coreFlash;
        private Vector3 _cameraFocus;
        private Material _barBack;
        private Material _barFill;
        private Material _shadow;

        public void Begin(Demo3DArena arena, Camera demoCamera, bool auto)
        {
            _arena = arena;
            _camera = demoCamera;
            _auto = auto;
            LoadArt();
            _gatePaths = new List<Vector2>[arena.Variant.GateCount];

            for (var gate = 0; gate < _gatePaths.Length; gate++)
            {
                var nodes = ArenaGeometry.ShortestPath(arena.Variant.Nodes, arena.Variant.Edges, arena.Variant.GateNodes[gate], arena.Variant.CoreNode);
                _gatePaths[gate] = nodes.ConvertAll(node => arena.Variant.Nodes[node]);
                Debug.Log("[Demo3D] gate " + gate + " lane: " + nodes.Count + " nodes");
            }

            _hud = new Demo3DHud(transform);
            StartRun();
        }

        private void StartRun()
        {
            if (_runRoot != null)
            {
                // Destroy is deferred: rename first so nothing finds the old run this frame.
                _runRoot.name = "Run_old";
                Destroy(_runRoot.gameObject);
            }

            _runRoot = new GameObject("Run").transform;
            _runRoot.SetParent(transform, false);
            _enemies.Clear();
            _towers.Clear();
            _shots.Clear();
            _effects.Clear();
            _spawnQueue.Clear();
            _core = CoreHealth;
            _wave = 0;
            _boss = null;
            _runTime = 0f;
            _phase = Phase.Intro;
            _phaseTimer = 2.5f;

            var start = _arena.Core + new Vector2(0f, -2.6f);
            _player = CreateBody("Player", _playerSprite, 1.7f, PlayerHealth, PlayerRadius, start);
            PlaceTowers();
            _cameraFocus = Demo3DVisuals.World(start);
            Debug.Log("[Demo3D] run started" + (_auto ? " (auto bot)" : string.Empty));
        }

        private void Update()
        {
            var deltaTime = Time.deltaTime;

            if (deltaTime <= 0f || _arena == null)
            {
                return;
            }

            _runTime += deltaTime;

            if (RestartPressed())
            {
                StartRun();
                return;
            }

            if (_phase != Phase.Won && _phase != Phase.Lost)
            {
                UpdatePhase(deltaTime);
                UpdatePlayer(deltaTime);
                UpdateEnemies(deltaTime);
                UpdateTowers(deltaTime);
            }

            UpdateShots(deltaTime);
            UpdateEffects(deltaTime);
            UpdateCore(deltaTime);
            RefreshHud();
            UpdateAutoRun(deltaTime);
        }

        private void LateUpdate()
        {
            if (_player == null || _camera == null)
            {
                return;
            }

            var focus = Demo3DVisuals.World(_player.Position + _aim.normalized * 1.2f);
            _cameraFocus = Vector3.Lerp(_cameraFocus, focus, 1f - Mathf.Exp(-6f * Time.deltaTime));
            _camera.transform.position = _cameraFocus + Demo3DBootstrap.CameraOffset;
        }

        private static bool RestartPressed()
        {
            return (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
        }

        private void UpdatePhase(float deltaTime)
        {
            _phaseTimer -= deltaTime;

            switch (_phase)
            {
                case Phase.Intro:
                case Phase.Break:
                    if (_phaseTimer <= 0f)
                    {
                        StartWave(_wave + 1);
                    }

                    break;
                case Phase.Wave:
                    SpawnFromQueue(deltaTime);

                    if (_spawnQueue.Count == 0 && _enemies.Count == 0)
                    {
                        _phase = _wave < Waves.Length ? Phase.Break : Phase.BossIntro;
                        _phaseTimer = _wave < Waves.Length ? 4f : 3f;
                        Debug.Log("[Demo3D] wave " + _wave + " cleared at " + _runTime.ToString("0.0") + " s, core " + _core.ToString("0") + ", player " + _player.Health.ToString("0"));
                    }

                    break;
                case Phase.BossIntro:
                    if (_phaseTimer <= 0f)
                    {
                        _boss = SpawnEnemy(Kind.Boss, 0);
                        _phase = Phase.Boss;
                        Debug.Log("[Demo3D] boss spawned");
                    }

                    break;
                case Phase.Boss:
                    if (_boss != null && _boss.Health <= 0f)
                    {
                        EndRun(true, "boss defeated");
                    }

                    break;
            }
        }

        private void StartWave(int wave)
        {
            _wave = wave;
            _phase = Phase.Wave;
            _spawnTimer = 0f;
            var counts = Waves[wave - 1];

            for (var index = 0; index < Mathf.Max(counts[0], Mathf.Max(counts[1], counts[2])); index++)
            {
                for (var kind = 0; kind < 3; kind++)
                {
                    if (index < counts[kind])
                    {
                        _spawnQueue.Enqueue((Kind)kind);
                    }
                }
            }

            Debug.Log("[Demo3D] wave " + wave + " starts: " + _spawnQueue.Count + " enemies");
        }

        private void SpawnFromQueue(float deltaTime)
        {
            _spawnTimer -= deltaTime;

            if (_spawnQueue.Count == 0 || _spawnTimer > 0f)
            {
                return;
            }

            _spawnTimer = SpawnInterval;
            SpawnEnemy(_spawnQueue.Dequeue(), _gateCursor++ % _gatePaths.Length);
        }

        private void EndRun(bool won, string reason)
        {
            _phase = won ? Phase.Won : Phase.Lost;
            _phaseTimer = 0f;
            Debug.Log("[Demo3D] RUN " + (won ? "WON" : "LOST") + " (" + reason + ") after " + _runTime.ToString("0.0") + " s, wave " + _wave
                + ", core " + _core.ToString("0") + ", player " + _player.Health.ToString("0"));
        }

        private void UpdateCore(float deltaTime)
        {
            if (_arena.CoreCrystal == null)
            {
                return;
            }

            _coreFlash = Mathf.Max(0f, _coreFlash - deltaTime * 3f);
            var pulse = 1f + 0.04f * Mathf.Sin(Time.time * 2.5f) + _coreFlash * 0.25f;
            _arena.CoreCrystal.localScale = new Vector3(pulse, pulse, pulse);
        }

        private void RefreshHud()
        {
            string wave;
            string message = string.Empty;

            switch (_phase)
            {
                case Phase.Intro:
                    wave = "Stage 1 - " + _arena.Variant.Name;
                    message = "Defend the Core";
                    break;
                case Phase.Break:
                    wave = "Wave " + (_wave + 1) + " in " + Mathf.CeilToInt(_phaseTimer);
                    break;
                case Phase.BossIntro:
                    wave = "Boss incoming";
                    message = "FOUNDRY WARDEN";
                    break;
                case Phase.Boss:
                    wave = "Boss";
                    break;
                case Phase.Won:
                    wave = "Stage cleared";
                    message = "VICTORY\n<size=32>R / Start to play again</size>";
                    break;
                case Phase.Lost:
                    wave = "Run over";
                    message = (_core <= 0f ? "CORE DESTROYED" : "YOU FELL") + "\n<size=32>R / Start to restart</size>";
                    break;
                default:
                    wave = "Wave " + _wave + " / " + Waves.Length + "   ·   " + (_enemies.Count + _spawnQueue.Count) + " left";
                    break;
            }

            _hud.Refresh(_player.Health / PlayerHealth, _core / CoreHealth, wave, message, _boss != null && _boss.Health > 0f ? _boss.Health / _boss.MaxHealth : -1f);
        }
    }
}
