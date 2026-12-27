using System.Collections.Generic;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Enemies;
using Heartforge.Gameplay.Towers;
using Heartforge.Settings;
using UnityEngine;

namespace Heartforge.Audio
{
    public sealed class AudioManager : MonoBehaviour
    {
        [SerializeField] private SettingsManager _settingsManager;
        [SerializeField] private AudioCueData _combatHitCue;
        [SerializeField] private AudioCueData _combatDeathCue;
        // STAGE_AUDIO §3.3: shared tower build / upgrade cues (the assets arrive in F2).
        [SerializeField] private AudioCueData _towerBuildCue;
        [SerializeField] private AudioCueData _towerUpgradeCue;

        // Autopilot SUMMARY `AUDIO played[...] throttled=`: plays per cue name and plays the throttle skipped.
        public static readonly Dictionary<string, int> DebugPlays = new Dictionary<string, int>();
        public static int DebugThrottled;

        // Autopilot `AUDIO` line (0.4.2 A5, R2.2): hit events, hit-cue plays, and the most plays in one second / one
        // tenth of a second of real time.
        public static int DebugHitEvents;
        public static int DebugHitPlays;
        public static int DebugHitPeakPerSecond;
        public static int DebugHitPeakPerTenth;
        public static int DebugOneShotsPeak;
        private static int s_debugHitSecond = -1;
        private static int s_debugHitTenth = -1;
        private static int s_debugHitsInSecond;
        private static int s_debugHitsInTenth;

        public static void ResetDebugHitCounters()
        {
            DebugHitEvents = DebugHitPlays = DebugHitPeakPerSecond = DebugHitPeakPerTenth = DebugOneShotsPeak = 0;
            s_debugHitSecond = s_debugHitTenth = -1;
        }

        private static void CountHitPlay(float now)
        {
            DebugHitPlays++;
            var second = (int)now;
            var tenth = (int)(now * 10f);
            s_debugHitsInSecond = second == s_debugHitSecond ? s_debugHitsInSecond + 1 : 1;
            s_debugHitsInTenth = tenth == s_debugHitTenth ? s_debugHitsInTenth + 1 : 1;
            s_debugHitSecond = second;
            s_debugHitTenth = tenth;
            DebugHitPeakPerSecond = Mathf.Max(DebugHitPeakPerSecond, s_debugHitsInSecond);
            DebugHitPeakPerTenth = Mathf.Max(DebugHitPeakPerTenth, s_debugHitsInTenth);
        }

        private readonly Dictionary<AudioCueData, AudioClip[]> _proceduralClipCache = new Dictionary<AudioCueData, AudioClip[]>();

        private float _musicVolume = 1f;
        private float _sfxVolume = 1f;
        private float _uiVolume = 1f;
        private AudioSource _sfxSource;
        private AudioSource _warningSource;

        public float MusicVolume => _musicVolume;

        public float SfxVolume => _sfxVolume;

        public float UiVolume => _uiVolume;

        private void Awake()
        {
            EnsureSfxSource();
            ApplyRuntimeSettings();
        }

        private void OnEnable()
        {
            if (_settingsManager != null)
            {
                _settingsManager.SettingsApplied += ApplyRuntimeSettings;
            }

            ApplyRuntimeSettings();

            // AudioManager now receives Combat events directly rather than only exposing
            // volume scalars for other classes to read - the central, event-driven role
            // Audio.md's Technical Design section calls for. Boss/Wave/MainMenu keep their own
            // dedicated cue players for now (each reacts to feature-specific events an
            // Enum-keyed AudioCueData catalog does not cover yet); this covers the two
            // universal Combat SFX events every combatant already raises.
            CombatEvents.DamageTaken += OnDamageTaken;
            CombatEvents.CombatantDied += OnCombatantDied;
            TowerService.TowerBuilt += OnTowerBuilt;
            TowerRuntimeController.Upgraded += OnTowerUpgraded;
            EnemyEvents.AttackStarted += OnEnemyAttackStarted;
        }

        private void OnDisable()
        {
            if (_settingsManager != null)
            {
                _settingsManager.SettingsApplied -= ApplyRuntimeSettings;
            }

            CombatEvents.DamageTaken -= OnDamageTaken;
            CombatEvents.CombatantDied -= OnCombatantDied;
            TowerService.TowerBuilt -= OnTowerBuilt;
            TowerRuntimeController.Upgraded -= OnTowerUpgraded;
            EnemyEvents.AttackStarted -= OnEnemyAttackStarted;
        }

        private void OnDestroy()
        {
            foreach (var pair in _proceduralClipCache)
            {
                var clips = pair.Value;

                if (clips == null)
                {
                    continue;
                }

                for (var index = 0; index < clips.Length; index++)
                {
                    ProceduralToneFactory.DestroyClip(clips[index]);
                }
            }

            _proceduralClipCache.Clear();
        }

        private void OnDamageTaken(DamageEventArgs eventArgs)
        {
            DebugHitEvents++;

            if (PlaysHitCue(eventArgs.DamageContext.DamageKind))
            {
                PlayCue(_combatHitCue);
            }
        }

        // R2.2: a burn, freeze, poison or bleed tick is no hit; ticking enemies fed the hit cue several times a second each.
        public static bool PlaysHitCue(DamageKind kind)
        {
            return kind == DamageKind.Direct || kind == DamageKind.Shock;
        }

        // R2.2: Unity culls the lowest priority first once 32 voices play (0 = never, 256 = first). The music is 0,
        // boss, wave and Core cues keep the default 128, these SFX one-shots go before them.
        public const int SfxPriority = 192;

        // Shared by every SFX one-shot (this manager's cues and the weapon cues): 4 starts a frame, 24 sounding at once.
        private static readonly OneShotBudget s_oneShots = new OneShotBudget(4, 24);

        // False when the budget is spent; the skip counts as throttled.
        public static bool TryTakeOneShot(AudioClip clip, float pitch)
        {
            if (s_oneShots.TryTake(Time.frameCount, Time.unscaledTime, clip.length / Mathf.Max(0.1f, pitch)))
            {
                DebugOneShotsPeak = Mathf.Max(DebugOneShotsPeak, s_oneShots.Live);
                return true;
            }

            DebugThrottled++;
            return false;
        }

        // The victim's own death cue when its EnemyData has one, else the shared one (players, towers, online).
        private void OnCombatantDied(DeathEventArgs eventArgs)
        {
            var enemy = eventArgs.Victim != null ? eventArgs.Victim.GetComponent<EnemyRuntimeController>() : null;
            var ownCue = enemy != null && enemy.Data != null ? enemy.Data.DeathCue : null;
            PlayCue(ownCue != null ? ownCue : _combatDeathCue);
        }

        private void OnTowerBuilt(TowerData towerData)
        {
            PlayCue(_towerBuildCue);
        }

        private void OnTowerUpgraded(TowerData towerData)
        {
            PlayCue(_towerUpgradeCue);
        }

        private void OnEnemyAttackStarted(EnemyRuntimeController enemy)
        {
            PlayCue(enemy != null && enemy.Data != null ? enemy.Data.AttackCue : null);
        }

        // A static entry for systems that own their own cue references rather than being wired
        // through this component's serialized fields. Arena objectives are the first: the cue lives
        // on ArenaObjectiveData beside the rest of that objective's tuning, which keeps a new
        // objective type a pure data addition instead of three more fields here and three more
        // scene references (2026-09-28).
        private static AudioManager _instance;

        // Online (0.2.7): a friend's copy raises no combat events for the host's hits, so the drawn hits
        // play the same cues here, at most one hit cue per 0.05 s.
        private static float s_nextRemoteHit;

        public static void PlayRemoteHitStatic(bool killed)
        {
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<AudioManager>();
            }

            if (_instance == null)
            {
                return;
            }

            if (killed)
            {
                _instance.PlayCue(_instance._combatDeathCue);
            }
            else if (Time.unscaledTime >= s_nextRemoteHit)
            {
                s_nextRemoteHit = Time.unscaledTime + 0.05f;
                _instance.PlayCue(_instance._combatHitCue);
            }
        }

        public static void PlayCueStatic(AudioCueData cue)
        {
            // Towers call this on every shot; an unset cue must not search the scene each time.
            if (cue == null)
            {
                return;
            }

            if (_instance == null)
            {
                _instance = FindFirstObjectByType<AudioManager>();
            }

            if (_instance != null)
            {
                _instance.PlayCue(cue);
            }
        }

        // Core, boss and arena warnings: never dropped by the shared one-shot budget a full fight uses up, and on a source
        // that Unity culls after the SFX (0.4.5 B8). Their own cue limits still hold.
        public static void PlayWarningStatic(AudioCueData cue)
        {
            if (cue == null)
            {
                return;
            }

            if (_instance == null)
            {
                _instance = FindFirstObjectByType<AudioManager>();
            }

            if (_instance != null)
            {
                _instance.PlayCue(cue, true);
            }
        }

        private void PlayCue(AudioCueData cue, bool isWarning = false)
        {
            var source = isWarning ? _warningSource : _sfxSource;

            if (cue == null || source == null || cue.Volume <= 0f)
            {
                return;
            }

            if (!AudioThrottle.Allow(cue, Time.unscaledTime, cue.MinIntervalSeconds, cue.MaxPerSecond))
            {
                DebugThrottled++;
                return;
            }

            var clip = cue.HasRealClips ? cue.ClipVariations[Random.Range(0, cue.ClipVariations.Length)] : ResolveProceduralVariation(cue);
            var pitch = cue.ResolveRandomPitch();

            if (clip == null || (!isWarning && !TryTakeOneShot(clip, pitch)))
            {
                return;
            }

            DebugPlays.TryGetValue(cue.name, out var plays);
            DebugPlays[cue.name] = plays + 1;

            if (cue == _combatHitCue)
            {
                CountHitPlay(Time.unscaledTime);
            }

            source.pitch = pitch;
            source.PlayOneShot(clip, cue.Volume * _sfxVolume);
        }

        private AudioClip ResolveProceduralVariation(AudioCueData cue)
        {
            var frequencies = cue.FrequencyVariations;

            if (frequencies == null || frequencies.Length == 0)
            {
                return null;
            }

            if (!_proceduralClipCache.TryGetValue(cue, out var clips) || clips == null || clips.Length != frequencies.Length)
            {
                clips = new AudioClip[frequencies.Length];

                for (var index = 0; index < frequencies.Length; index++)
                {
                    clips[index] = ProceduralToneFactory.BuildToneClip(cue.name + "_" + index, frequencies[index], cue.DurationSeconds);
                }

                _proceduralClipCache[cue] = clips;
            }

            return clips[Random.Range(0, clips.Length)];
        }

        private void EnsureSfxSource()
        {
            _sfxSource = GetComponent<AudioSource>();

            if (_sfxSource == null)
            {
                _sfxSource = gameObject.AddComponent<AudioSource>();
            }

            _sfxSource.playOnAwake = false;
            _sfxSource.loop = false;
            _sfxSource.spatialBlend = 0f;
            _sfxSource.priority = SfxPriority;

            _warningSource = gameObject.AddComponent<AudioSource>();
            _warningSource.playOnAwake = false;
            _warningSource.spatialBlend = 0f;
        }

        private void ApplyRuntimeSettings()
        {
            var runtimeSettings = _settingsManager != null ? _settingsManager.RuntimeSettings : null;

            _musicVolume = runtimeSettings != null ? runtimeSettings.MusicVolume : 1f;
            _sfxVolume = runtimeSettings != null ? runtimeSettings.SfxVolume : 1f;
            _uiVolume = runtimeSettings != null ? runtimeSettings.UiVolume : 1f;

            AudioListener.volume = Mathf.Clamp01(Mathf.Max(_musicVolume, Mathf.Max(_sfxVolume, _uiVolume)));
        }
    }
}
