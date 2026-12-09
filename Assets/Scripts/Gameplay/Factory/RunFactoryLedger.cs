using System.Collections.Generic;

namespace Heartforge.Gameplay.Factory
{
    // Slice 17 P2 (FACTORY_DISPLAY 2026-12-07): what each Factory node paid this wave, this stage and
    // this run, for the HUD counter and the Factory page (P4). FactoryService.HandleTrigger records
    // every payout; WaveManager.Awake begins the run, FactoryService.OnWaveStarted the wave and stage.
    // shortcut: a Continue starts the sums again, like RunDamageLedger - keep them in RunSaveData if missed.
    public static class RunFactoryLedger
    {
        public sealed class Row
        {
            public string ChainId;
            public string NodeId;
            public int Wave;
            public int Stage;
            public int Run;
        }

        private static readonly Dictionary<string, Row> RowsByNode = new Dictionary<string, Row>();

        public static int WaveTotal { get; private set; }

        public static int StageTotal { get; private set; }

        public static int RunTotal { get; private set; }

        public static void BeginRun()
        {
            RowsByNode.Clear();
            WaveTotal = 0;
            StageTotal = 0;
            RunTotal = 0;
        }

        public static void BeginStage()
        {
            foreach (var row in RowsByNode.Values)
            {
                row.Stage = 0;
                row.Wave = 0;
            }

            StageTotal = 0;
            WaveTotal = 0;
        }

        public static void BeginWave()
        {
            foreach (var row in RowsByNode.Values)
            {
                row.Wave = 0;
            }

            WaveTotal = 0;
        }

        public static void Record(string chainId, string nodeId, int gained)
        {
            if (gained <= 0)
            {
                return;
            }

            var key = chainId + "/" + nodeId;

            if (!RowsByNode.TryGetValue(key, out var row))
            {
                row = new Row { ChainId = chainId, NodeId = nodeId };
                RowsByNode[key] = row;
            }

            row.Wave += gained;
            row.Stage += gained;
            row.Run += gained;
            WaveTotal += gained;
            StageTotal += gained;
            RunTotal += gained;
        }

        public static int RunAmount(string chainId, string nodeId)
        {
            return RowsByNode.TryGetValue(chainId + "/" + nodeId, out var row) ? row.Run : 0;
        }

        public static int StageAmount(string chainId, string nodeId)
        {
            return RowsByNode.TryGetValue(chainId + "/" + nodeId, out var row) ? row.Stage : 0;
        }

        // Every node that paid this run, most first.
        public static List<Row> Rows()
        {
            var rows = new List<Row>(RowsByNode.Values);
            rows.Sort((a, b) => b.Run.CompareTo(a.Run));
            return rows;
        }
    }
}
