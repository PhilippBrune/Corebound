using Heartforge.Gameplay.Shared;
using UnityEngine;

namespace Heartforge.Gameplay.Combat
{
    [CreateAssetMenu(menuName = "Heartforge/Gameplay/Combat/Projectile", fileName = "Projectile")]
    public sealed class ProjectileData : ScriptableObject
    {
        [SerializeField] private Sprite _sprite;
        [SerializeField] private string _projectSpritePath = string.Empty;

        // A cell of a shared projectile sheet (used when Sprite and Project Sprite Path are both
        // unset). The sheet asset owns the grid and, for the hand-composed Asset 101 sheet, each
        // cell's pixel rect; a projectile only names its cell (Open Topics 4 (a), 2026-09-30).
        [Header("Sheet Cell (used when Sprite and Project Sprite Path are both unset)")]
        [SerializeField] private SpriteSheetData _sheet;
        [SerializeField] private string _sheetCell = string.Empty;

        [SerializeField] private float _speed = 10f;
        [SerializeField] private float _lifetimeSeconds = 1.4f;
        [SerializeField] private float _radius = 0.14f;
        [SerializeField] private int _pierceCount;
        [SerializeField] private Color _debugColor = new Color(1f, 0.55f, 0.2f, 1f);

        // NEW_WEAPONS §3.2 (Glaive): flies out for half its lifetime, then back to its owner
        // (CombatProjectile, ProjectileFlightRules). Off for every other projectile.
        [Header("Returning (Glaive)")]
        [SerializeField] private bool _returnsToOwner;
        [SerializeField] private float _spinDegreesPerSecond;

        // Slice 18 T (owner 2026-12-16): a player shot's hitbox is its radius in sprite-local units (~0.03 world),
        // which let the 0.7 m Glaive blade pass over enemies. On = it hits at its drawn size. Off for every other projectile.
        [SerializeField] private bool _hitsAtDrawnSize;

        public bool HitsAtDrawnSize => _hitsAtDrawnSize;

        // NEW_WEAPONS §3.2 (Mine Layer): lies where it was laid, arms after _armSeconds, bursts on an enemy's touch
        // or at the end of its lifetime; at _maxAlive per held copy of its weapon the oldest bursts. Off for every other projectile.
        [Header("Stationary (Mine Layer)")]
        [SerializeField] private bool _stationary;
        [SerializeField] private float _armSeconds = 0.4f;
        [SerializeField] private int _maxAlive = 6;
        [SerializeField] private float _burstRadius = 1.6f;
        [SerializeField] private string _armedSheetCell = string.Empty;

        // 0.4.4 G3: the mine is thrown this far along the aim and flies this long; 0 lays it on the thrower.
        [SerializeField] private float _throwDistance;
        [SerializeField] private float _flightSeconds = 0.45f;

        public float ThrowDistance => _stationary ? Mathf.Max(0f, _throwDistance) : 0f;

        public float FlightSeconds => Mathf.Max(0.01f, _flightSeconds);

        // How far a shot at this speed gets; a throw always goes its own distance.
        public float ReachAt(float speed) => ThrowDistance > 0f ? ThrowDistance : speed * _lifetimeSeconds;

        public bool Stationary => _stationary;

        public float ArmSeconds => Mathf.Max(0f, _armSeconds);

        public int MaxAlive => Mathf.Max(1, _maxAlive);

        public float BurstRadius => _burstRadius;

        // The armed look: another cell of the same sheet; null keeps the unarmed sprite.
        public Sprite ResolveArmedSprite()
        {
            return _sheet != null && !string.IsNullOrEmpty(_armedSheetCell) ? _sheet.LoadCell(_armedSheetCell) : null;
        }

        public bool ReturnsToOwner => _returnsToOwner;

        public float SpinDegreesPerSecond => _spinDegreesPerSecond;

        public Sprite Sprite => _sprite;

        public string ProjectSpritePath => _projectSpritePath;

        public float Speed => _speed;

        public float LifetimeSeconds => _lifetimeSeconds;

        public float Radius => _radius;

        // Number of additional targets this projectile survives hitting before it is released
        // back to the pool. 0 = releases on first hit (Rapid/Spread's existing behavior).
        public int PierceCount => Mathf.Max(0, _pierceCount);

        public Color DebugColor => _debugColor;

        public Sprite ResolveSprite()
        {
            if (_sprite != null)
            {
                return _sprite;
            }

            if (!string.IsNullOrWhiteSpace(_projectSpritePath))
            {
                return DebugSpriteFactory.LoadProjectSprite(_projectSpritePath);
            }

            return _sheet != null ? _sheet.LoadCell(_sheetCell) : null;
        }
    }
}