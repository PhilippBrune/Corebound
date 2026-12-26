using System.Collections.Generic;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Towers;
using UnityEngine;

namespace Heartforge.Gameplay.Shared
{
    // TOWERS_AND_MAP Q52: the stage's one feature, acting on the towers near it - placed by the layout
    // (ArenaLayoutVariant.FeaturePositions), drawn here as placeholders until its art is painted.
    //   Forge:          the tower on the pad beside it applies Burn.
    //   Reactor vents:  pulse every 15 s; towers within 2.6 fire 30 % faster for 5 s.
    //   Magnet crane:   kills of the tower beside it give +1 Scrap (WaveManager pays it).
    //   Frost conduits: towers within 1.5 slow what they hit (the Freeze status).
    //   Power lines:    the four linked pads reach 20 % further while the Core is above half.
    public sealed class StageFeatureRuntime : MonoBehaviour
    {
        private const float ForgeRadius = 1.6f;
        private const float VentRadius = 2.6f;
        private const float VentInterval = 15f;
        private const float VentBoostSeconds = 5f;
        private const float VentFireIntervalMultiplier = 1f / 1.3f;
        private const float CraneRadius = 1.6f;
        public const float ConduitRadius = 1.5f;
        private const float LinkedPadRadius = 0.5f;
        private const float PowerLineRange = 1.2f;
        private const float RefreshSeconds = 0.25f;

        private static readonly HashSet<int> CraneTowers = new HashSet<int>();

        private readonly List<SpriteRenderer> _marks = new List<SpriteRenderer>();
        private StageFeatureKind _kind;
        private Vector2[] _positions;
        private float _ventTimer = VentInterval;
        private float _ventBoostRemaining;
        private float _refreshTimer;
        private CombatHitReceiver _core;
        private int[] _debugBaseline;

        // Co-op spreads the whole layout by ArenaScale (pads and features alike), so the reach grows with
        // it; taken when the positions are, since a client leaving mid-run changes ArenaScale but not them.
        private float _reachScale = 1f;

        // The feature's effect in numbers, logged as a [Feature] line when the stage's arena goes
        // (Editor and development builds) - the autopilot's only evidence that a feature acted.
        public static int DebugStatusShots;
        public static int DebugVentPulses;
        public static int DebugVentShots;
        public static int DebugCraneScrap;
        public static int DebugPowerLineShots;

        // +1 Scrap for a kill by the tower with this built index (Magnet crane).
        public static int ScrapPerKill(int builtTowerIndex) => CraneTowers.Contains(builtTowerIndex) ? 1 : 0;

        private void Start()
        {
            CraneTowers.Clear();
            _debugBaseline = DebugCounters();
            _kind = ArenaLayoutRuntime.FeatureKind;
            _positions = ArenaLayoutRuntime.IsActive ? ArenaLayoutRuntime.Variant.FeaturePositions : System.Array.Empty<Vector2>();
            _reachScale = Heartforge.Gameplay.Coop.CoopRules.ArenaScale;

            if (_kind == StageFeatureKind.None || _positions.Length == 0)
            {
                enabled = false;
                return;
            }

            BuildVisuals();
        }

        private void OnDestroy()
        {
            CraneTowers.Clear();

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (_kind != StageFeatureKind.None && _debugBaseline != null)
            {
                // Counters only ever grow; each arena logs what changed since its own Start, so a
                // crossfade (the next arena already counting) does not wipe the next stage's numbers.
                // shortcut: the ~1.6 s overlap is counted for both stages; per-instance counters if that ever matters.
                var now = DebugCounters();
                Debug.Log("[Feature] " + _kind + " on " + name + "#" + GetInstanceID() + " statusShots=" + (now[0] - _debugBaseline[0])
                    + " ventPulses=" + (now[1] - _debugBaseline[1]) + " ventShots=" + (now[2] - _debugBaseline[2])
                    + " craneScrap=" + (now[3] - _debugBaseline[3]) + " powerLineShots=" + (now[4] - _debugBaseline[4]));
            }
#endif
        }

        private static int[] DebugCounters() =>
            new[] { DebugStatusShots, DebugVentPulses, DebugVentShots, DebugCraneScrap, DebugPowerLineShots };

        private void Update()
        {
            if (_kind == StageFeatureKind.ReactorVents)
            {
                _ventTimer -= Time.deltaTime;
                _ventBoostRemaining = Mathf.Max(0f, _ventBoostRemaining - Time.deltaTime);

                if (_ventTimer <= 0f)
                {
                    _ventTimer = VentInterval;
                    _ventBoostRemaining = VentBoostSeconds;
                    DebugVentPulses++;
                }

                var glow = _ventBoostRemaining > 0f ? 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.time * 6f)) : 0.35f;

                foreach (var mark in _marks)
                {
                    var color = mark.color;
                    color.a = glow;
                    mark.color = color;
                }
            }

            _refreshTimer -= Time.deltaTime;

            if (_refreshTimer > 0f)
            {
                return;
            }

            _refreshTimer = RefreshSeconds;
            ApplyToTowers();
        }

        private void ApplyToTowers()
        {
            CraneTowers.Clear();
            var coreAboveHalf = CoreAboveHalf();

            foreach (var tower in FindObjectsByType<TowerRuntimeController>(FindObjectsSortMode.None))
            {
                Vector2 position = tower.transform.position;
                tower.FeatureBurn = _kind == StageFeatureKind.Forge && Near(position, ForgeRadius);
                tower.FeatureSlow = _kind == StageFeatureKind.FrostConduits && Near(position, ConduitRadius * Heartforge.Gameplay.Waves.ArenaEventRuntime.ConduitReachFactor);
                tower.FeatureFireIntervalMultiplier = _kind == StageFeatureKind.ReactorVents && _ventBoostRemaining > 0f && Near(position, VentRadius)
                    ? VentFireIntervalMultiplier
                    : 1f;
                tower.FeatureRangeMultiplier = _kind == StageFeatureKind.PowerLines && coreAboveHalf && Near(position, LinkedPadRadius) ? PowerLineRange : 1f;

                if (_kind == StageFeatureKind.MagnetCrane && Near(position, CraneRadius))
                {
                    CraneTowers.Add(tower.BuiltIndex);
                }
            }
        }

        private bool Near(Vector2 position, float radius)
        {
            radius *= _reachScale;

            for (var index = 0; index < _positions.Length; index++)
            {
                if (Vector2.Distance(position, _positions[index]) <= radius)
                {
                    return true;
                }
            }

            return false;
        }

        private bool CoreAboveHalf()
        {
            if (_core == null)
            {
                var core = GameObject.Find(CombatHitReceiver.CoreAnchorObjectName);
                _core = core != null ? core.GetComponent<CombatHitReceiver>() : null;
            }

            return _core == null || _core.CurrentHealthNormalized > 0.5f;
        }

        // Placeholders: a glowing disc in the feature's colour, and for power lines a line from the
        // Core to each linked pad.
        private void BuildVisuals()
        {
            var tone = _kind == StageFeatureKind.Forge ? new Color(1f, 0.43f, 0.16f, 0.9f)
                : _kind == StageFeatureKind.ReactorVents ? new Color(0.6f, 0.47f, 1f, 0.35f)
                : _kind == StageFeatureKind.MagnetCrane ? new Color(0.94f, 0.75f, 0.27f, 0.9f)
                : _kind == StageFeatureKind.FrostConduits ? new Color(0.5f, 0.9f, 1f, 0.85f)
                : new Color(1f, 0.82f, 0.35f, 0.55f);
            var size = _kind == StageFeatureKind.ReactorVents ? VentRadius * 2f : _kind == StageFeatureKind.PowerLines ? 1.1f : 0.9f;

            for (var index = 0; index < _positions.Length; index++)
            {
                var mark = new GameObject("StageFeature_" + _kind + "_" + index);
                mark.transform.SetParent(transform, false);
                mark.transform.position = _positions[index];
                mark.transform.localScale = Vector3.one * size;
                var renderer = mark.AddComponent<SpriteRenderer>();
                renderer.sprite = DebugSpriteFactory.ResolveSoftShadowSprite();
                renderer.color = tone;
                renderer.sortingOrder = -17;
                _marks.Add(renderer);
            }

            if (_kind != StageFeatureKind.PowerLines || !ArenaLayoutRuntime.IsActive)
            {
                return;
            }

            var sprite = DebugSpriteFactory.CreateSquare(DebugSpriteFactory.UnitPixelsPerUnit);

            for (var index = 0; index < _positions.Length; index++)
            {
                StageArenaArtPresenter.CreateStrip(transform, "PowerLine_" + index, sprite, ArenaLayoutRuntime.Variant.CorePosition, _positions[index],
                    0.12f, new Color(1f, 0.82f, 0.35f, 0.45f), -17);
            }
        }
    }
}
