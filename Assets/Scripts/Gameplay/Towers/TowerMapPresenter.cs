using System.Collections.Generic;
using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Waves;
using Heartforge.UI;
using UnityEngine;

namespace Heartforge.Gameplay.Towers
{
    // TOWERS_AND_MAP_2026-10-22 (owner: all recommendations), the towers' state on the map:
    //   P1-1  a level pill under every built tower, always; the reach of the tower or empty slot the
    //         player stands at, in the build phase - today's as a faint ring, the next level's as a
    //         gold dashed one, clipped to the arena
    //   P3-1  a slot's trait as a badge on its pad, in the build phase
    public sealed class TowerMapPresenter : MonoBehaviour
    {
        private const float PillBelowSlot = 0.78f;
        private const float BadgeAboveSlot = 0.82f;
        private const float DashLength = 0.34f;
        private const float RingWidth = 0.05f;
        private const int RingSortingOrder = 30;

        private static readonly Color LevelColor = new Color(0.8f, 0.84f, 0.9f, 1f);
        private static readonly Color MaxColor = new Color(1f, 0.78f, 0.35f, 1f);
        private static readonly Color TraitColor = new Color(0.6f, 0.9f, 0.68f, 1f);
        private static readonly Color ReachNowColor = new Color(0.55f, 0.8f, 1f, 0.7f);
        private static readonly Color ReachNextColor = new Color(1f, 0.78f, 0.35f, 0.9f);

        private readonly List<WorldBadge> _levelPills = new List<WorldBadge>();
        private readonly List<WorldBadge> _traitBadges = new List<WorldBadge>();

        private TowerService _towerService;
        private WaveManager _waveManager;
        private StageArenaArtPresenter _arena;
        private Transform _root;
        private bool _dirty = true;

        // One pair per seat (E6, D8): each player in local co-op sees the reach at their own slot.
        private readonly ReachRing[] _reachNow = SeatRings("ReachNow", ReachNowColor, 0.82f);
        private readonly ReachRing[] _reachNext = SeatRings("ReachNext", ReachNextColor, 0.5f);

        private static ReachRing[] SeatRings(string name, Color color, float fill)
        {
            var rings = new ReachRing[Heartforge.Gameplay.Coop.CoopSession.MaxPlayers];

            for (var seat = 0; seat < rings.Length; seat++)
            {
                rings[seat] = new ReachRing(name + "_" + seat, color, fill);
            }

            return rings;
        }

        public void Bind(TowerService towerService)
        {
            if (_towerService != null)
            {
                _towerService.TowersChanged -= MarkDirty;
            }

            _towerService = towerService;
            _waveManager = GetComponent<WaveManager>();

            if (_towerService != null && isActiveAndEnabled)
            {
                _towerService.TowersChanged += MarkDirty;
            }
        }

        private void OnEnable()
        {
            if (_towerService != null)
            {
                _towerService.TowersChanged -= MarkDirty;
                _towerService.TowersChanged += MarkDirty;
            }
        }

        private void OnDisable()
        {
            if (_towerService != null)
            {
                _towerService.TowersChanged -= MarkDirty;
            }
        }

        private void OnDestroy()
        {
            ClearBadges();
            foreach (var ring in _reachNow)
            {
                ring.Destroy();
            }

            foreach (var ring in _reachNext)
            {
                ring.Destroy();
            }

            if (_root != null)
            {
                Destroy(_root.gameObject);
            }
        }

        private void MarkDirty()
        {
            _dirty = true;
        }

        private void LateUpdate()
        {
            if (_towerService == null)
            {
                return;
            }

            if (_root == null)
            {
                _root = new GameObject("TowerMapLabels").transform;
            }

            // Slot positions change with the stage (RebuildSlotsForNewStage), towers with every build
            // and upgrade; both raise TowersChanged, and a count mismatch catches anything else.
            if (_dirty || _levelPills.Count != _towerService.SlotCount)
            {
                _dirty = false;
                _badgeKey = -1;
                RebuildBadges();
            }

            // Towers can be built in combat too, but the badges and circles are planning
            // information: the intermission only, so the fight stays clear.
            var planning = _towerService.IsBuildPhaseVisible && _waveManager != null && _waveManager.State == WaveState.Intermission;

            // The badges change with a level or the phase, not per frame: relaid only then.
            var key = BadgeKey(planning);

            if (key != _badgeKey)
            {
                _badgeKey = key;
                UpdateBadges(planning);
            }

            UpdateReach(planning);
        }

        private void RebuildBadges()
        {
            ClearBadges();

            for (var index = 0; index < _towerService.SlotCount; index++)
            {
                _levelPills.Add(new WorldBadge(_root, "LevelPill_" + index));
                _traitBadges.Add(new WorldBadge(_root, "TraitBadge_" + index, 0.3f, 0.03f));
            }
        }

        private readonly List<Rect> _placedBadges = new List<Rect>();
        private long _badgeKey = -1;
        private float _nextArenaSearch;

        private long BadgeKey(bool planning)
        {
            long key = planning ? 1 : 2;

            for (var index = 0; index < _levelPills.Count; index++)
            {
                var tower = _towerService.GetSlotOccupant(index);
                key = key * 31 + (tower == null ? 0 : tower.CurrentUpgradeLevel + (tower.CanUpgrade ? 1 : 100));
            }

            return key;
        }

        private void UpdateBadges(bool buildPhase)
        {
            _placedBadges.Clear();

            for (var index = 0; index < _levelPills.Count; index++)
            {
                var slot = _towerService.GetSlotPosition(index);
                var tower = _towerService.GetSlotOccupant(index);

                if (tower != null)
                {
                    var max = !tower.CanUpgrade;
                    _levelPills[index].Show(slot + Vector3.down * PillBelowSlot,
                        max ? LocalizationService.Resolve("MAX", "MAX") : LocalizationService.Resolve("Lv ", "St ") + (tower.CurrentUpgradeLevel + 1),
                        max ? MaxColor : LevelColor);
                }
                else
                {
                    _levelPills[index].Hide();
                }

                var trait = _towerService.GetSlotTrait(index);

                if (buildPhase && trait != TowerSlotTrait.Standard)
                {
                    var badge = _traitBadges[index];
                    badge.Show(slot + Vector3.up * BadgeAboveSlot, TowerSlotTraitRules.ShortLabel(trait), TraitColor);

                    // Neighbouring pads can sit closer than two badges are wide (Stage 2: 1.25
                    // units): a badge that would cover an earlier one steps up above it.
                    var rect = new Rect((Vector2)badge.Position - badge.Size * 0.5f, badge.Size);

                    for (var guard = 0; guard < 4 && OverlapsPlaced(rect); guard++)
                    {
                        rect.y += badge.Size.y + 0.04f;
                    }

                    badge.Position = new Vector3(rect.center.x, rect.center.y, 0f);
                    _placedBadges.Add(rect);
                }
                else
                {
                    _traitBadges[index].Hide();
                }
            }
        }

        private bool OverlapsPlaced(Rect rect)
        {
            foreach (var other in _placedBadges)
            {
                if (other.Overlaps(rect))
                {
                    return true;
                }
            }

            return false;
        }

        // The tower the player stands at shows its reach now and after the upgrade; an empty slot
        // shows the reach of the tower selected in the build browser, on this slot's trait.
        private void UpdateReach(bool show)
        {
            for (var seat = 0; seat < _reachNow.Length; seat++)
            {
                var previous = _towerService.ServeSeat(seat);
                UpdateReach(show && (seat == 0 || _towerService.HasSeat(seat)), _reachNow[seat], _reachNext[seat]);
                _towerService.ServeSeat(previous);
            }
        }

        private void UpdateReach(bool show, ReachRing reachNow, ReachRing reachNext)
        {
            var center = Vector3.zero;
            var now = 0f;
            var next = 0f;

            if (show)
            {
                var tower = _towerService.UpgradeCandidate;

                if (tower != null)
                {
                    center = tower.transform.position;
                    now = tower.RangeAtLevel(tower.CurrentUpgradeLevel);
                    next = tower.CanUpgrade ? tower.RangeAtLevel(tower.CurrentUpgradeLevel + 1) : 0f;
                }
                else if (_towerService.IsBuildBrowserActive && _towerService.SelectedBuildTower != null)
                {
                    var slot = _towerService.SelectedSlotIndex;
                    center = _towerService.GetSlotPosition(slot);
                    now = TowerRuntimeController.ResolveRange(_towerService.SelectedBuildTower, 0, _towerService.GetSlotTrait(slot));
                }
            }

            if (_arena == null && Time.unscaledTime >= _nextArenaSearch)
            {
                _nextArenaSearch = Time.unscaledTime + 1f;
                _arena = FindFirstObjectByType<StageArenaArtPresenter>();
            }

            var half = _arena != null ? _arena.ArenaSize * 0.5f : new Vector2(1000f, 1000f);
            reachNow.Show(now, center, half);
            reachNext.Show(next > now + 0.01f ? next : 0f, center, half);
        }

        private void ClearBadges()
        {
            foreach (var badge in _levelPills)
            {
                badge.Destroy();
            }

            foreach (var badge in _traitBadges)
            {
                badge.Destroy();
            }

            _levelPills.Clear();
            _traitBadges.Clear();
        }

        // One reach circle, rebuilt only when its radius changes; segments outside the arena are
        // hidden, so a circle that reaches past the wall stops at it.
        private sealed class ReachRing
        {
            private readonly string _name;
            private readonly Color _color;
            private readonly float _fill;
            private Transform _ring;
            private SpriteRenderer[] _segments;
            private float _radius;
            private Vector3 _center;

            public ReachRing(string name, Color color, float fill)
            {
                _name = name;
                _color = color;
                _fill = fill;
            }

            public void Show(float radius, Vector3 center, Vector2 halfArena)
            {
                if (radius <= 0.01f)
                {
                    if (_ring != null)
                    {
                        _ring.gameObject.SetActive(false);
                    }

                    return;
                }

                var rebuilt = _ring == null || Mathf.Abs(radius - _radius) > 0.01f;

                if (!rebuilt && _ring.gameObject.activeSelf && (center - _center).sqrMagnitude < 0.0001f)
                {
                    return;
                }

                if (rebuilt)
                {
                    WorldRing.Destroy(_ring);
                    _radius = radius;
                    var count = Mathf.Clamp(Mathf.RoundToInt(2f * Mathf.PI * radius / (DashLength / _fill)), 24, 220);
                    _ring = WorldRing.Build(_name, radius, 0f, 360f, count, RingWidth, 0, RingSortingOrder, out _segments, _fill);

                    foreach (var segment in _segments)
                    {
                        segment.color = _color;
                    }
                }

                _ring.gameObject.SetActive(true);
                _ring.position = center;
                _center = center;

                // Inset by half a dash, so no dash pokes over the wall.
                var limit = halfArena - Vector2.one * (DashLength * 0.6f);

                foreach (var segment in _segments)
                {
                    var p = segment.transform.position;
                    segment.enabled = Mathf.Abs(p.x) <= limit.x && Mathf.Abs(p.y) <= limit.y;
                }
            }

            public void Destroy()
            {
                WorldRing.Destroy(_ring);
                _ring = null;
            }
        }
    }
}
