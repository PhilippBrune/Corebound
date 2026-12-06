using System.Collections.Generic;
using Heartforge.Demo3D;
using Heartforge.Gameplay.Bosses;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Towers;
using Heartforge.Gameplay.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Heartforge.Demo3DTP
{
    // The third-person slice: five waves walking Stage 1's lanes (the arena three times as large) to
    // the Core, then the real Stage 1 boss as wave six. Between waves the real game's three choices -
    // a card from the real CardData pool, a shop paid in Scrap (both on the game's card faces), and
    // towers from the real TowerData on pads along the lanes. Its own small loop; nothing is saved.
    public sealed partial class TPGame : MonoBehaviour
    {
        private enum Phase { Intro, Wave, Card, Shop, Build, Boss, Won, Lost }

        // Chasers, ranged, bruisers per wave; wave six is the boss.
        private static readonly int[][] Waves = { new[] { 8, 0, 0 }, new[] { 7, 3, 0 }, new[] { 8, 3, 2 }, new[] { 10, 4, 3 }, new[] { 12, 5, 4 } };

        private const float PivotHeight = 2.2f;
        private const float ShotHeight = 0.9f;
        private const float CameraDistance = 6.5f;
        private const float MinPitch = -4f;
        private const float MaxPitch = 42f;
        private const float MaxAimDistance = 18f;
        private const float MouseDegreesPerPixel = 0.12f;
        private const float StickYawSpeed = 160f;
        private const float StickPitchSpeed = 70f;
        private const float BuildPhaseSeconds = 30f;
        private const float SpawnInterval = 0.65f;
        private const float CoreHealth = 200f;

        private Demo3DArena _arena;
        private Camera _camera;
        private TPHud _hud;
        private TPCardScreen _cardScreen;
        private bool _auto;
        private Transform _runRoot;
        private WeaponData[] _allWeapons;
        private TowerData[] _towerTypes;
        private BossData _bossData;
        private float _idleReloadDelay;
        private readonly List<CardData> _cardPool = new List<CardData>();
        private readonly List<WeaponData> _owned = new List<WeaponData>();
        private readonly CardModifierSnapshot _cards = new CardModifierSnapshot();
        private readonly Queue<int> _spawnQueue = new Queue<int>();
        private List<Vector2>[] _gatePaths;
        private Vector2[] _pads;
        private Phase _phase;
        private float _phaseTimer;
        private int _wave;
        private float _spawnTimer;
        private int _gateCursor;
        private float _core;
        private int _scrap;
        private float _yaw;
        private float _pitch = 14f;
        private float _runTime;
        private float _coreFlash;
        private float _cameraScale = 1f;
        private Vector3 _cameraPosition;

        private int BossWave => Waves.Length + 1;

        public void Begin(Demo3DArena arena, Camera demoCamera, bool auto, WeaponData[] weapons, CardData[] cards, TowerData[] towers, BossData boss, PlayerCombatData playerCombat)
        {
            _arena = arena;
            _camera = demoCamera;
            _auto = auto;
            _allWeapons = weapons;
            _towerTypes = towers;
            _bossData = boss;
            _idleReloadDelay = playerCombat != null ? playerCombat.IdleReloadDelaySeconds : 0.9f;
            // Boss damage is authored against the real player's health; the demo player has 100.
            _incomingScale = playerCombat != null && playerCombat.MaxHealth > 0f ? PlayerHealth / playerCombat.MaxHealth : 12.5f;
            _invulnerability = playerCombat != null && playerCombat.CombatBalance != null ? playerCombat.CombatBalance.PlayerInvulnerabilitySeconds : 0.35f;

            foreach (var card in cards)
            {
                if (TPMath.IsDemoCard(card, weapons))
                {
                    _cardPool.Add(card);
                }
            }

            Debug.Log("[Demo3DTP] card pool: " + _cardPool.Count + " of " + cards.Length + " real cards have only stats the demo honours");
            LoadArt();
            var variant = arena.Variant;
            _gatePaths = new List<Vector2>[variant.GateCount];

            for (var gate = 0; gate < _gatePaths.Length; gate++)
            {
                var nodes = ArenaGeometry.ShortestPath(variant.Nodes, variant.Edges, variant.GateNodes[gate], variant.CoreNode);
                _gatePaths[gate] = nodes.ConvertAll(node => variant.Nodes[node]);
                var length = 0f;

                for (var index = 1; index < _gatePaths[gate].Count; index++)
                {
                    length += Vector2.Distance(_gatePaths[gate][index - 1], _gatePaths[gate][index]);
                }

                Debug.Log("[Demo3DTP] gate " + gate + " lane to the Core: " + length.ToString("0") + " m");
            }

            _pads = TPMath.PadsAlongLanes(arena.Outline, arena.Landmark, variant.Nodes, variant.Edges, variant.Pads, 9f, 2.8f, 5f).ToArray();
            Debug.Log("[Demo3DTP] arena x" + TPBootstrap.ArenaScale + ": " + variant.Pads.Length + " layout pads + " + (_pads.Length - variant.Pads.Length) + " along the lanes");
            _hud = new TPHud(transform);
            _cardScreen = new TPCardScreen(transform);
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
            ClearRunState();
            _cards.Reset();
            _owned.Clear();
            _magazines.Clear();
            GainWeapon(_allWeapons[0]);
            _core = CoreHealth;
            _scrap = StartScrap;
            _wave = 0;
            _runTime = 0f;
            _phase = Phase.Intro;
            _phaseTimer = 2.5f;

            var start = _arena.Core + (_arena.Variant.GatePosition(0) - _arena.Core).normalized * 4f;
            CreatePlayer(start);
            BuildPads();
            _yaw = TPMath.YawOf(_arena.Variant.GatePosition(0) - _arena.Core);
            _cameraPosition = Demo3DVisuals.World(start, PivotHeight) - Quaternion.Euler(_pitch, _yaw, 0f) * Vector3.forward * CameraDistance;
            Debug.Log("[Demo3DTP] run started" + (_auto ? " (auto bot)" : string.Empty) + " with " + _owned[0].DisplayName);
        }

        private void Update()
        {
            var deltaTime = Time.deltaTime;

            if (deltaTime <= 0f || _arena == null)
            {
                return;
            }

            _runTime += deltaTime;
            UpdatePhase(deltaTime);

            if (_phase != Phase.Won && _phase != Phase.Lost)
            {
                if (_menuOpen)
                {
                    UpdateMenu(deltaTime);
                }
                else
                {
                    UpdatePlayer(deltaTime);

                    if (_phase == Phase.Build)
                    {
                        UpdateBuildInput();
                    }
                }

                UpdateEnemies(deltaTime);
                UpdateBoss(deltaTime);
                UpdateTowers(deltaTime);
            }
            else if (!_auto && ConfirmPressed())
            {
                StartRun();
                return;
            }

            UpdateShots(deltaTime);
            UpdateEffects(deltaTime);
            UpdateCore(deltaTime);
            RefreshHud();
            UpdateAutoRun(deltaTime);
            Cursor.lockState = !_auto && !_menuOpen && Application.isFocused && (_phase == Phase.Wave || _phase == Phase.Build || _phase == Phase.Boss)
                ? CursorLockMode.Locked : CursorLockMode.None;
        }

        private void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            TPVoxel.ClearCache();
        }

        // The chase camera: behind and above the player along the aim yaw, pulled in before it would
        // leave the arena, following smoothly.
        private void LateUpdate()
        {
            if (_player == null || _camera == null)
            {
                return;
            }

            var rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            var pivot = Demo3DVisuals.World(_player.Position, PivotHeight);
            var horizontal = CameraDistance * Mathf.Cos(_pitch * Mathf.Deg2Rad);
            var allowed = TPMath.CameraPullIn(_arena.Outline, _player.Position, -TPMath.YawForward(_yaw), horizontal, 1.2f, 0.35f);
            var scale = horizontal > 0.01f ? allowed / horizontal : 1f;
            var blend = 1f - Mathf.Exp(-10f * Time.deltaTime);
            _cameraScale = scale < _cameraScale ? scale : Mathf.Lerp(_cameraScale, scale, blend * 0.5f);
            _cameraPosition = Vector3.Lerp(_cameraPosition, pivot - rotation * Vector3.forward * CameraDistance * _cameraScale, blend);
            _camera.transform.SetPositionAndRotation(_cameraPosition, rotation);

            // The chase camera often sits right behind the Core, whose upright crystal then fills the
            // screen; it steps aside (the plinth stays) while it stands between camera and player.
            if (_arena.CoreCrystal != null)
            {
                var between = ArenaGeometry.DistanceToSegment(Demo3DVisuals.Plane(_cameraPosition), _player.Position, _arena.Core) < 1.6f;
                _arena.CoreCrystal.gameObject.SetActive(!between);
            }
        }

        private void UpdatePhase(float deltaTime)
        {
            _phaseTimer -= deltaTime;

            switch (_phase)
            {
                case Phase.Intro:
                    if (_phaseTimer <= 0f)
                    {
                        StartWave(1);
                    }

                    break;
                case Phase.Build:
                    if (_phaseTimer <= 0f && !_menuOpen)
                    {
                        StartWave(_wave + 1);
                    }

                    break;
                case Phase.Wave:
                    SpawnFromQueue(deltaTime);

                    if (_spawnQueue.Count == 0 && _enemies.Count == 0)
                    {
                        EndWave();
                    }

                    break;
            }
        }

        private void StartWave(int wave)
        {
            CloseMenu();
            _wave = wave;

            if (wave == BossWave)
            {
                _phase = Phase.Boss;
                SpawnBoss();
                Debug.Log("[Demo3DTP] WAVE " + wave + " START boss weapons=" + OwnedNames() + " towers=" + _towers.Count + " scrap=" + _scrap);
                return;
            }

            _phase = Phase.Wave;
            _spawnTimer = 0f;
            var counts = Waves[wave - 1];

            for (var index = 0; index < Mathf.Max(counts[0], Mathf.Max(counts[1], counts[2])); index++)
            {
                for (var kind = 0; kind < 3; kind++)
                {
                    if (index < counts[kind])
                    {
                        _spawnQueue.Enqueue(kind);
                    }
                }
            }

            Debug.Log("[Demo3DTP] WAVE " + wave + " START enemies=" + _spawnQueue.Count + " weapons=" + OwnedNames() + " towers=" + _towers.Count + " scrap=" + _scrap);
        }

        private void EndWave()
        {
            Debug.Log("[Demo3DTP] WAVE " + _wave + " END t=" + _runTime.ToString("0.0") + " core=" + _core.ToString("0") + " player=" + _player.Health.ToString("0")
                + " scrap=" + _scrap + " reloads=" + TotalReloads() + " damage[" + DamageReport() + "]");

            if (_cards.HealOnWaveClear > 0f)
            {
                _player.Health = Mathf.Min(_player.MaxHealth, _player.Health + _player.MaxHealth * _cards.HealOnWaveClear);
            }

            OpenCardChoice();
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
            CloseMenu();
            _phase = won ? Phase.Won : Phase.Lost;
            _phaseTimer = 0f;
            Debug.Log("[Demo3DTP] RUN " + (won ? "WON" : "LOST") + " (" + reason + ") after " + _runTime.ToString("0.0") + " s, wave " + _wave
                + ", core " + _core.ToString("0") + ", player " + _player.Health.ToString("0") + ", towers " + _towers.Count + ", weapons " + OwnedNames()
                + ", reloads " + TotalReloads() + ", damage[" + DamageReport() + "]");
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
            var message = string.Empty;

            switch (_phase)
            {
                case Phase.Intro:
                    wave = "Stage 1 - " + _arena.Variant.Name;
                    message = "Defend the Core";
                    break;
                case Phase.Card:
                case Phase.Shop:
                    wave = "Wave " + _wave + " cleared";
                    break;
                case Phase.Build:
                    wave = "Build phase - " + (_wave + 1 == BossWave ? "the boss" : "wave " + (_wave + 1)) + " in " + Mathf.CeilToInt(Mathf.Max(0f, _phaseTimer))
                        + "  (G / Back: start now)";
                    break;
                case Phase.Boss:
                    wave = "Wave " + BossWave + " / " + BossWave + "   ·   boss";
                    break;
                case Phase.Won:
                    wave = "Stage cleared";
                    message = "VICTORY" + (_auto ? string.Empty : "\n<size=32>Enter / A to play again</size>");
                    break;
                case Phase.Lost:
                    wave = "Run over";
                    message = (_core <= 0f ? "CORE DESTROYED" : "YOU FELL") + (_auto ? string.Empty : "\n<size=32>Enter / A to restart</size>");
                    break;
                default:
                    wave = "Wave " + _wave + " / " + BossWave + "   ·   " + (_enemies.Count + _spawnQueue.Count) + " left";
                    break;
            }

            _hud.Refresh(_player.Health / _player.MaxHealth, _core / CoreHealth, wave, _scrap, _menuOpen ? string.Empty : BuildPrompt(), message, _cardScreen.Visible);
            RefreshWeaponHud();
            _hud.SetBoss(BossTitle(), _boss != null && _boss.Health > 0f ? _boss.Health / _boss.MaxHealth : -1f);
        }

        private static bool ConfirmPressed()
        {
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            return (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                || (pad != null && pad.buttonSouth.wasPressedThisFrame);
        }
    }
}
