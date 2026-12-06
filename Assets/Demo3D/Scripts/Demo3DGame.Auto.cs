using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Heartforge.Demo3D
{
    // Screenshots and the `auto` run's end. ScreenCapture keeps only the last capture of a frame, so
    // shots queue and leave one per frame.
    public sealed partial class Demo3DGame
    {
        private const float AutoTimeLimit = 300f;
        private const float SampleSeconds = 5f;

        private readonly HashSet<string> _shotsTaken = new HashSet<string>();
        private readonly Queue<string> _shotQueue = new Queue<string>();
        private float _sampleTimer;
        private float _endTimer;
        private bool _bossRingSeen;

        private static string ShotFolder => Path.Combine(Directory.GetCurrentDirectory(), "Temp", "Demo3DShots");

        private void TakeShot(string name)
        {
            if (_shotsTaken.Add(name))
            {
                _shotQueue.Enqueue(name);
            }
        }

        private void OnBossRing()
        {
            if (!_bossRingSeen)
            {
                _bossRingSeen = true;
                TakeShot("boss_ring");
            }
        }

        private void UpdateAutoRun(float deltaTime)
        {
            if (_shotQueue.Count > 0)
            {
                Directory.CreateDirectory(ShotFolder);
                var name = _shotQueue.Dequeue();
                ScreenCapture.CaptureScreenshot(Path.Combine(ShotFolder, name + ".png"));
                Debug.Log("[Demo3D] SHOT " + name);
            }

            _sampleTimer -= deltaTime;

            if (_sampleTimer <= 0f)
            {
                _sampleTimer = SampleSeconds;
                Debug.Log("[Demo3D] t=" + _runTime.ToString("0") + " " + _phase + " wave=" + _wave + " enemies=" + _enemies.Count + " shots=" + _shots.Count
                    + " player=" + _player.Health.ToString("0") + " core=" + _core.ToString("0") + (_boss != null ? " boss=" + _boss.Health.ToString("0") : string.Empty)
                    + " fps=" + (1f / Mathf.Max(0.0001f, Time.smoothDeltaTime)).ToString("0"));
            }

            if (!_auto)
            {
                return;
            }

            if (_runTime > 2f)
            {
                TakeShot("start");
            }

            if (_phase == Phase.Wave && _wave == 1 && _enemies.Count >= 2)
            {
                TakeShot("wave1");
            }

            if (_phase == Phase.Wave && _wave >= 3 && _enemies.Count >= 5)
            {
                TakeShot("midwave");
            }

            if (_phase == Phase.Boss && _boss != null && _boss.Health > 0f && Vector2.Distance(_boss.Position, _arena.Core) < 9f)
            {
                TakeShot("boss");
            }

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
                Debug.Log("[Demo3D] auto run done, leaving Play Mode");
#if UNITY_EDITOR
                UnityEditor.EditorApplication.ExitPlaymode();
#endif
            }
        }
    }
}
