using System.Collections.Generic;
using Heartforge.Gameplay.Bosses;
using Heartforge.Gameplay.Waves;
using Heartforge.Settings;
using UnityEngine;

namespace Heartforge.Audio
{
    // Audio.md calls for a music-state system (normal wave / eskalation / boss) with ducking
    // priority for danger signals; this is the missing piece - AudioManager already centralizes
    // one-shot Combat SFX, but nothing tracked an ongoing music state before. Two looping
    // AudioSources crossfade between MusicStateData entries driven by real Wave/Boss events.
    // Real composed loops slot into MusicStateData.Clip once they exist; until then each state
    // plays a distinct, quiet procedural drone so the states are already audible today.
    public sealed class MusicStateController : MonoBehaviour
    {
        [SerializeField] private MusicStateData[] _states;
        [SerializeField] private SettingsManager _settingsManager;

        // Unused-assets review (2026-09-16/17): these 4 tracks existed on disk but MusicState_Boss
        // (the single MusicStateData for MusicState.Boss) only ever pointed at music_boss_loop.mp3,
        // so every stage's boss fight used Stage 1's music. BossEventArgs already carries BossId
        // ("boss_stage2" etc.), so no live stage lookup is needed here the way the enemy sprite fix
        // needed one - ResolveClip() just prefers the matching override over MusicStateData.Clip
        // when the active state is Boss and the id matches.
        [SerializeField] private AudioClip _bossStage2Clip;
        [SerializeField] private AudioClip _bossStage3Clip;
        [SerializeField] private AudioClip _bossStage4Clip;
        [SerializeField] private AudioClip _bossStage5Clip;

        // STAGE_AUDIO 3.1: Calm and Combat per stage (index = stage - 1); an empty slot plays the shared loop.
        [SerializeField] private AudioClip[] _calmStageClips = new AudioClip[5];
        [SerializeField] private AudioClip[] _combatStageClips = new AudioClip[5];

        private readonly Dictionary<MusicStateData, AudioClip> _proceduralClipCache = new Dictionary<MusicStateData, AudioClip>();

        private AudioSource _activeSource;
        private AudioSource _fadingSource;
        private MusicStateData _currentStateData;
        private AudioClip _currentClip;
        private int _stageIndex;
        private string _currentBossId;
        private float _blendTimer;
        private float _blendDuration;
        private float _activeTargetVolume;
        private float _fadingStartVolume;
        private bool _isFading;

        // STORY_2026-09-30: the credits in Records play their own loop (Audio 25) over the menu
        // music. An override crossfades to a clip and back to whatever state was playing.
        private static MusicStateController _instance;
        private MusicState _currentState = MusicState.Calm;
        private AudioClip _overrideClip;

        public static void PlayOverride(AudioClip clip, float volume)
        {
            if (_instance == null || clip == null || _instance._overrideClip == clip)
            {
                return;
            }

            var controller = _instance;
            controller._overrideClip = clip;
            controller.CrossfadeTo(clip, volume, 1.5f);
            controller._currentStateData = null;
        }

        public static void ClearOverride()
        {
            if (_instance == null || _instance._overrideClip == null)
            {
                return;
            }

            _instance._overrideClip = null;
            _instance.SwitchToState(_instance._currentState);
        }

        private void CrossfadeTo(AudioClip clip, float volume, float seconds)
        {
            var previousActive = _activeSource;
            _activeSource = _fadingSource;
            _fadingSource = previousActive;
            _activeSource.clip = clip;
            _activeSource.volume = 0f;
            _activeSource.Play();
            _fadingStartVolume = _fadingSource.volume;
            _activeTargetVolume = volume;
            _blendDuration = seconds;
            _blendTimer = 0f;
            _isFading = true;
        }

        private void Awake()
        {
            _activeSource = gameObject.AddComponent<AudioSource>();
            _fadingSource = gameObject.AddComponent<AudioSource>();
            ConfigureSource(_activeSource);
            ConfigureSource(_fadingSource);
        }

        private void OnEnable()
        {
            _instance = this;
            WaveEvents.WaveStarted += OnWaveStarted;
            WaveEvents.IntermissionStarted += OnIntermissionStarted;
            WaveEvents.StageCompleted += OnStageCompleted;
            BossEvents.OnBossSpawned += OnBossSpawned;
            BossEvents.OnBossDefeated += OnBossDefeated;

            SwitchToState(MusicState.Calm);
        }

        private void OnDisable()
        {
            if (_instance == this)
            {
                _instance = null;
            }

            WaveEvents.WaveStarted -= OnWaveStarted;
            WaveEvents.IntermissionStarted -= OnIntermissionStarted;
            WaveEvents.StageCompleted -= OnStageCompleted;
            BossEvents.OnBossSpawned -= OnBossSpawned;
            BossEvents.OnBossDefeated -= OnBossDefeated;
        }

        private void OnDestroy()
        {
            foreach (var pair in _proceduralClipCache)
            {
                ProceduralToneFactory.DestroyClip(pair.Value);
            }

            _proceduralClipCache.Clear();
        }

        // Autopilot `AUDIO musicVirtual=` (0.4.2 A5): frames in which a playing music source was culled.
        public static int DebugVirtualFrames;
        public static int DebugPlayingFrames;

        private void Update()
        {
            if (_activeSource.isPlaying)
            {
                DebugPlayingFrames++;
                DebugVirtualFrames += _activeSource.isVirtual ? 1 : 0;
            }

            var musicVolume = _settingsManager != null && _settingsManager.RuntimeSettings != null ? _settingsManager.RuntimeSettings.MusicVolume : 1f;

            if (!_isFading)
            {
                _activeSource.volume = _activeTargetVolume * musicVolume;
                return;
            }

            _blendTimer += Time.deltaTime;
            var t = _blendDuration > 0f ? Mathf.Clamp01(_blendTimer / _blendDuration) : 1f;
            _activeSource.volume = Mathf.Lerp(0f, _activeTargetVolume, t) * musicVolume;
            _fadingSource.volume = Mathf.Lerp(_fadingStartVolume, 0f, t) * musicVolume;

            if (t >= 1f)
            {
                _isFading = false;
                _fadingSource.Stop();
            }
        }

        private void OnWaveStarted(WaveProgressEventArgs eventArgs)
        {
            _stageIndex = eventArgs.StageIndex;
            SwitchToState(MusicState.Combat);
        }

        private void OnIntermissionStarted(WaveProgressEventArgs eventArgs)
        {
            _stageIndex = eventArgs.StageIndex;
            SwitchToState(MusicState.Calm);
        }

        // Keeps the finished stage's loop; the next stage's first intermission switches it.
        private void OnStageCompleted(WaveProgressEventArgs eventArgs)
        {
            _stageIndex = eventArgs.StageIndex;
            SwitchToState(MusicState.Calm);
        }

        private void OnBossSpawned(BossEventArgs eventArgs)
        {
            _currentBossId = eventArgs != null ? eventArgs.BossId : null;
            SwitchToState(MusicState.Boss);
        }

        private void OnBossDefeated(BossEventArgs eventArgs)
        {
            SwitchToState(MusicState.Calm);
        }

        private void SwitchToState(MusicState state)
        {
            _currentState = state;

            // While the credits play, state changes are remembered and applied when they end.
            if (_overrideClip != null)
            {
                return;
            }

            var data = ResolveStateData(state);

            if (data == null)
            {
                return;
            }

            // Compares the clip too: Calm at a stage's end and Calm at the next stage's start are one
            // state but two loops.
            var clip = ResolveClip(data);

            if (data == _currentStateData && clip == _currentClip)
            {
                return;
            }

            var previousActive = _activeSource;
            _activeSource = _fadingSource;
            _fadingSource = previousActive;

            var playFrom = Time.realtimeSinceStartupAsDouble;
            PlayOnSource(_activeSource, clip);
            var playMs = (Time.realtimeSinceStartupAsDouble - playFrom) * 1000d;

            _fadingStartVolume = _fadingSource.volume;
            _activeTargetVolume = data.Volume;
            _blendDuration = data.CrossfadeSeconds;
            _blendTimer = 0f;
            _isFading = true;
            _currentStateData = data;
            _currentClip = clip;
            Debug.Log("[Music] stage=" + _stageIndex + " state=" + state + " clip=" + (clip != null ? clip.name : "none") + " playMs=" + playMs.ToString("0.0"));
        }

        private void PlayOnSource(AudioSource source, AudioClip clip)
        {
            source.clip = clip;
            source.volume = 0f;
            source.Play();
        }

        private AudioClip ResolveClip(MusicStateData data)
        {
            var stageClips = data.State == MusicState.Calm ? _calmStageClips : data.State == MusicState.Combat ? _combatStageClips : null;
            var bossClip = data.State == MusicState.Boss ? ResolveBossStageClip(_currentBossId) : null;
            var stageClip = MusicClipRules.Pick(data.State, _stageIndex, stageClips, bossClip);

            if (stageClip != null)
            {
                return stageClip;
            }

            if (data.HasRealClip)
            {
                return data.Clip;
            }

            if (_proceduralClipCache.TryGetValue(data, out var cachedClip) && cachedClip != null)
            {
                return cachedClip;
            }

            var clip = ProceduralToneFactory.BuildToneClip("Music_" + data.State, data.ProceduralFrequency, data.ProceduralLoopSeconds);
            _proceduralClipCache[data] = clip;
            return clip;
        }

        private AudioClip ResolveBossStageClip(string bossId)
        {
            switch (bossId)
            {
                case "boss_stage2": return _bossStage2Clip;
                case "boss_stage3": return _bossStage3Clip;
                case "boss_stage4": return _bossStage4Clip;
                case "boss_stage5": return _bossStage5Clip;
                default: return null;
            }
        }

        private MusicStateData ResolveStateData(MusicState state)
        {
            if (_states == null)
            {
                return null;
            }

            for (var index = 0; index < _states.Length; index++)
            {
                if (_states[index] != null && _states[index].State == state)
                {
                    return _states[index];
                }
            }

            return null;
        }

        private static void ConfigureSource(AudioSource source)
        {
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0f;
            // R2.2: never culled. At the default 128 the combat loop (volume 0.05) was the quietest voice, so Unity
            // made it virtual first once hits filled the 32 real voices.
            source.priority = 0;
        }
    }
}
