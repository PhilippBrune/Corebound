using Heartforge.Gameplay.Waves;
using Heartforge.UI;
using Heartforge.UI.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // RELEASE_0_4_3 R2 and R3: the moment after a boss falls.
    public sealed class BossClearTests
    {
        private bool _wasGerman;

        [SetUp]
        public void SetUp()
        {
            _wasGerman = LocalizationService.IsGerman;
        }

        [TearDown]
        public void TearDown()
        {
            LocalizationService.IsGerman = _wasGerman;
        }

        [Test]
        public void WaveTitle_CountsTheWaves()
        {
            LocalizationService.IsGerman = false;
            Assert.AreEqual("WAVE 1 / 6", CombatHudPresenter.WaveTitle(1, 6));
            Assert.AreEqual("WAVE 6 / 6", CombatHudPresenter.WaveTitle(6, 6));
            LocalizationService.IsGerman = true;
            Assert.AreEqual("WELLE 6 / 6", CombatHudPresenter.WaveTitle(6, 6));
        }

        [Test]
        public void WaveTitle_PastTheLastWave_NamesTheBoss()
        {
            LocalizationService.IsGerman = false;
            Assert.AreEqual("BOSS", CombatHudPresenter.WaveTitle(7, 6));
            LocalizationService.IsGerman = true;
            Assert.AreEqual("BOSS", CombatHudPresenter.WaveTitle(7, 6));
        }

        // G21 (0.4.4): run end, Records and Continue name the boss too; the menus only know the stage's wave count as a constant.
        [Test]
        public void WaveLabel_NamesTheBoss_AndEveryStageHasTheMenusWaveCount()
        {
            LocalizationService.IsGerman = false;
            Assert.AreEqual("wave 6", WaveManager.WaveLabel(6));
            Assert.AreEqual("boss", WaveManager.WaveLabel(7));
            Assert.AreEqual("wave 7", WaveManager.WaveLabel(7, 0), "no stage known");
            LocalizationService.IsGerman = true;
            Assert.AreEqual("Welle 6", WaveManager.WaveLabel(6));
            Assert.AreEqual("Boss", WaveManager.WaveLabel(7));

            for (var stage = 1; stage <= 5; stage++)
            {
                var data = AssetDatabase.LoadAssetAtPath<StageData>("Assets/ScriptableObjects/Gameplay/Waves/Stage_0" + stage + ".asset");
                Assert.IsNotNull(data, "stage " + stage);
                Assert.AreEqual(WaveManager.WavesPerStage, data.Waves.Length, "stage " + stage);
            }
        }

        // A loop that decompresses on load blocks the main thread at its first play in a run (a stage's first wave,
        // its boss, the calm after it), so every music loop streams.
        [Test]
        public void MusicLoops_StreamInsteadOfBlockingTheirFirstPlay()
        {
            var checkedLoops = 0;

            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio/Music" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);

                if (!path.Contains("_loop") || !(AssetImporter.GetAtPath(path) is AudioImporter importer))
                {
                    continue;
                }

                checkedLoops++;
                Assert.AreEqual(AudioClipLoadType.Streaming, importer.defaultSampleSettings.loadType, path);
                Assert.IsTrue(importer.loadInBackground, path);
            }

            Assert.Greater(checkedLoops, 0);
        }
    }
}
