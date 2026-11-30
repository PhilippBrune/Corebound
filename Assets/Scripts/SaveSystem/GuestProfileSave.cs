using System;
using System.IO;
using UnityEngine;

namespace Heartforge.SaveSystem
{
    // Local co-op (owner, 2026-11-23): "progress is not by the host for the playable chars, it is by
    // each player, their own save state". A guest at the same PC plays from one of the other profiles:
    // its classes, skill trees and upgrades, and its XP, class wins and Heat ladder go back into it.
    // Only the meta save is the guest's; the run itself (run, settings, statistics, history) stays the
    // host's, so everything else keeps reading the active profile through the host.
    public sealed class GuestProfileSave : ISaveManager
    {
        private const string MetaFileName = "meta.json";

        private readonly ISaveManager _host;
        private readonly JsonFileSaveStore _store = new JsonFileSaveStore();
        private readonly string _metaPath;
        private MetaProgressionSaveData _meta;

        public GuestProfileSave(int profileIndex, ISaveManager host)
        {
            ProfileIndex = profileIndex;
            _host = host;
            _metaPath = Path.Combine(SaveRoot.Path, ProfileSelection.FolderName(profileIndex), MetaFileName);
            _store.SaveFailed += (path, message) => SaveFailed?.Invoke(path, message);
            _store.LoadFailed += (path, message) => LoadFailed?.Invoke(path, message);
        }

        public int ProfileIndex { get; }

        // For the lobby: a profile's meta save without writing anything (a never-played profile reads
        // as its defaults).
        public static MetaProgressionSaveData Peek(int profileIndex, MetaProgressionSaveData defaults)
        {
            var path = Path.Combine(SaveRoot.Path, ProfileSelection.FolderName(profileIndex), MetaFileName);
            var meta = new JsonFileSaveStore().TryLoad(path, out MetaProgressionSaveData loaded) ? loaded : defaults != null ? defaults.Clone() : new MetaProgressionSaveData();
            meta.MigrateToCurrentFormat();
            return meta;
        }

        public event Action<string, string> SaveFailed;

        public event Action<string, string> LoadFailed;

        public MetaProgressionSaveData LoadMetaProgressionSaveData(MetaProgressionSaveData defaults)
        {
            if (_meta != null)
            {
                return _meta;
            }

            if (!_store.TryLoad(_metaPath, out _meta))
            {
                _meta = defaults != null ? defaults.Clone() : new MetaProgressionSaveData();
            }

            if (_meta.MigrateToCurrentFormat())
            {
                SaveMetaProgressionSaveData(_meta);
            }

            return _meta;
        }

        public void SaveMetaProgressionSaveData(MetaProgressionSaveData saveData)
        {
            _meta = saveData;
            _store.Save(_metaPath, saveData);
        }

        public RunSaveData LoadRunSaveData() => _host?.LoadRunSaveData();

        public void SaveRunSaveData(RunSaveData saveData) => _host?.SaveRunSaveData(saveData);

        public void ResetRunSaveDataToBootstrap() => _host?.ResetRunSaveDataToBootstrap();

        public void ClearRunSaveData() => _host?.ClearRunSaveData();

        public SettingsSaveData LoadSettingsSaveData(SettingsSaveData defaults) => _host != null ? _host.LoadSettingsSaveData(defaults) : defaults;

        public void SaveSettingsSaveData(SettingsSaveData saveData) => _host?.SaveSettingsSaveData(saveData);

        public StatisticsSaveData LoadStatisticsSaveData(StatisticsSaveData defaults) => _host != null ? _host.LoadStatisticsSaveData(defaults) : defaults;

        public void SaveStatisticsSaveData(StatisticsSaveData saveData) => _host?.SaveStatisticsSaveData(saveData);

        public RunHistorySaveData LoadRunHistorySaveData() => _host?.LoadRunHistorySaveData();

        public void SaveRunHistorySaveData(RunHistorySaveData saveData) => _host?.SaveRunHistorySaveData(saveData);
    }
}
