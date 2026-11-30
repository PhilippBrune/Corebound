using System.Collections.Generic;
using Heartforge.Gameplay.Bosses;
using Heartforge.Gameplay.Enemies;
using Unity.Netcode;
using UnityEngine;

namespace Heartforge.Gameplay.Coop.Online
{
    // COOP_ONLINE step 3, on the host: every living enemy and boss of the host's run gets a NetEnemy
    // proxy on the clients; a dead or gone one loses it. Scanned a few times a second rather than hooked
    // into the spawners, so no spawn path needs to know about the network.
    public sealed class NetEnemyHost : MonoBehaviour
    {
        private const float ScanSeconds = 0.2f;

        private readonly Dictionary<Transform, NetEnemy> _proxies = new Dictionary<Transform, NetEnemy>();
        private readonly List<Transform> _gone = new List<Transform>();
        private GameObject _prefab;
        private float _nextScan;

        public void Configure(GameObject prefab)
        {
            _prefab = prefab;
        }

        private void Update()
        {
            if (!NetSession.IsHost || _prefab == null || Time.unscaledTime < _nextScan)
            {
                return;
            }

            _nextScan = Time.unscaledTime + ScanSeconds;

            foreach (var enemy in FindObjectsByType<EnemyRuntimeController>(FindObjectsSortMode.None))
            {
                Track(enemy.transform, enemy.IsAlive, false);
            }

            foreach (var boss in FindObjectsByType<BossRuntimeController>(FindObjectsSortMode.None))
            {
                Track(boss.transform, boss.isActiveAndEnabled, true);
            }

            _gone.Clear();

            foreach (var pair in _proxies)
            {
                if (pair.Key == null || !pair.Key.gameObject.activeInHierarchy || !IsAlive(pair.Key))
                {
                    _gone.Add(pair.Key);
                }
            }

            foreach (var key in _gone)
            {
                if (_proxies.TryGetValue(key, out var proxy) && proxy != null && proxy.IsSpawned)
                {
                    proxy.NetworkObject.Despawn();
                }

                _proxies.Remove(key);
            }
        }

        private static bool IsAlive(Transform source)
        {
            var enemy = source.GetComponent<EnemyRuntimeController>();
            return enemy == null || enemy.IsAlive;
        }

        private void Track(Transform source, bool alive, bool boss)
        {
            if (!alive || _proxies.ContainsKey(source))
            {
                return;
            }

            var proxy = Instantiate(_prefab, source.position, Quaternion.identity).GetComponent<NetEnemy>();
            proxy.Bind(source, boss);
            proxy.NetworkObject.Spawn(true);
            _proxies[source] = proxy;
        }

        private void OnDisable()
        {
            foreach (var proxy in _proxies.Values)
            {
                if (proxy != null && proxy.IsSpawned)
                {
                    proxy.NetworkObject.Despawn();
                }
            }

            _proxies.Clear();
        }
    }
}
