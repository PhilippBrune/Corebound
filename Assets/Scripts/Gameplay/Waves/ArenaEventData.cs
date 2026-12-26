using Heartforge.Audio;
using UnityEngine;

namespace Heartforge.Gameplay.Waves
{
    // ARENA_EVENTS_2026-12-09 §3.3: a stage's arena event. The numbers mean what the kind makes of them
    // (ArenaEventRuntime); a field a kind does not use stays at its default.
    [CreateAssetMenu(menuName = "Heartforge/Gameplay/Waves/Arena Event", fileName = "ArenaEvent")]
    public sealed class ArenaEventData : ScriptableObject
    {
        [SerializeField] private string _eventId = "slag_spill";
        [SerializeField] private string _displayName = "Slag Spill";
        [SerializeField] private string _displayNameDe = "Schlackefluss";
        [SerializeField] private ArenaEventKind _kind = ArenaEventKind.SlagSpill;
        [SerializeField, Range(0f, 1f)] private float _chance = 0.3f;
        [SerializeField] private float _startWindowMin = 3f;
        [SerializeField] private float _startWindowMax = 6f;
        [SerializeField] private float _durationSeconds = 12f;
        [SerializeField] private int _count = 3;
        [SerializeField] private float _radius = 1.2f;
        [SerializeField] private float _damage = 2f;
        [SerializeField] private float _intervalSeconds = 0.5f;
        [SerializeField] private float _telegraphSeconds = 2f;

        // Containment Breach: the tower rate factor; Whiteout: the frost conduits' reach factor; Core Flux:
        // the pull step in units (towards the Core, from within _radius of it).
        [SerializeField] private float _strength = 1f;

        // Core Flux: the Core takes this share of its damage while the event runs.
        [SerializeField] private float _coreDamageFactor = 1f;
        [SerializeField] private int _scrapPerCrate;
        [SerializeField] private AudioCueData _warningCue;

        public string EventId => _eventId;

        public string DisplayName => Heartforge.UI.LocalizationService.Resolve(_displayName, _displayNameDe);

        public string DisplayNameDe => _displayNameDe;

        public ArenaEventKind Kind => _kind;

        public float Chance => _chance;

        public float StartWindowMin => _startWindowMin;

        public float StartWindowMax => _startWindowMax;

        public float DurationSeconds => _durationSeconds;

        public int Count => _count;

        public float Radius => _radius;

        public float Damage => _damage;

        public float IntervalSeconds => _intervalSeconds;

        public float TelegraphSeconds => _telegraphSeconds;

        public float Strength => _strength;

        public float CoreDamageFactor => _coreDamageFactor;

        public int ScrapPerCrate => _scrapPerCrate;

        public AudioCueData WarningCue => _warningCue;
    }
}
