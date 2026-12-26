using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Towers;
using Heartforge.Gameplay.Waves;
using UnityEngine;

namespace Heartforge.Gameplay.Coop.Online
{
    // COOP_ONLINE step 8, hunting mismatches: once a second the host publishes what its run should
    // look like on every copy (stage, Endless round, arena layout, barricades, towers, Core health);
    // a client compares its own and logs "[Net] MISMATCH" for a field that differs twice running
    // (once can be a message still on its way). The follower's log line carries the count.
    public sealed class NetCheck : MonoBehaviour
    {
        private const float PublishSeconds = 1f;
        private const float CompareSeconds = 2f;
        private const float CoreTolerance = 0.03f;
        private static readonly string[] Fields = { "stage", "round", "layout", "barricades", "towers", "core" };

        private readonly HashSet<string> _suspect = new HashSet<string>();
        private readonly List<string> _towerIds = new List<string>();
        private float _next;

        public static int Mismatches { get; private set; }

        private void Update()
        {
            if (!NetSession.IsRunning || Time.unscaledTime < _next || NetAvatar.Local == null || PlayerCombatController.Primary == null)
            {
                return;
            }

            if (NetSession.IsHost)
            {
                _next = Time.unscaledTime + PublishSeconds;
                NetAvatar.Local.SetDigest(Describe());
                return;
            }

            _next = Time.unscaledTime + CompareSeconds;
            var host = NetAvatar.Host;
            var waves = FindFirstObjectByType<WaveManager>();

            // Only a settled moment compares: the same stage, the same state, no stage being built.
            if (host == null || waves == null || host.RunStage != waves.StageIndex || host.RunState != (int)waves.State
                || string.IsNullOrEmpty(host.Digest))
            {
                _suspect.Clear();
                return;
            }

            Compare(host.Digest.Split('|'), Describe().Split('|'));
        }

        private void Compare(string[] theirs, string[] mine)
        {
            for (var index = 0; index < Fields.Length && index < theirs.Length && index < mine.Length; index++)
            {
                var field = Fields[index];
                var same = field == "core"
                    ? float.TryParse(theirs[index], NumberStyles.Float, CultureInfo.InvariantCulture, out var a)
                        && float.TryParse(mine[index], NumberStyles.Float, CultureInfo.InvariantCulture, out var b) && Mathf.Abs(a - b) <= CoreTolerance
                    : theirs[index] == mine[index];

                if (same)
                {
                    _suspect.Remove(field);
                    continue;
                }

                if (_suspect.Add(field))
                {
                    continue;
                }

                Mismatches++;
                Debug.LogWarning("[Net] MISMATCH " + field + " host=" + theirs[index] + " mine=" + mine[index]);
            }
        }

        // "stage|round|layout|barricades|towers|core", the same on every copy when all is well.
        private string Describe()
        {
            var waves = FindFirstObjectByType<WaveManager>();
            var core = CoreController.Active != null && CoreController.Active.HitReceiver != null ? CoreController.Active.HitReceiver.CurrentHealthNormalized : 1f;
            _towerIds.Clear();

            foreach (var tower in FindObjectsByType<TowerRuntimeController>(FindObjectsSortMode.None))
            {
                if (tower.isActiveAndEnabled && tower.Data != null)
                {
                    _towerIds.Add(tower.Data.TowerId + ":" + tower.CurrentUpgradeLevel);
                }
            }

            _towerIds.Sort(System.StringComparer.Ordinal);
            return new StringBuilder()
                .Append(waves != null ? waves.StageIndex : 0).Append('|')
                .Append(waves != null ? waves.EndlessRound : 0).Append('|')
                .Append(ArenaLayoutRuntime.VariantIndex).Append(ArenaLayoutRuntime.Mirrored ? "m" : string.Empty).Append('|')
                .Append(ArenaLayoutRuntime.IsActive ? ArenaLayoutRuntime.DescribeBarricades().Replace('|', '/') : "-").Append('|')
                .Append(string.Join(",", _towerIds)).Append('|')
                .Append(core.ToString("0.00", CultureInfo.InvariantCulture))
                .ToString();
        }
    }
}
