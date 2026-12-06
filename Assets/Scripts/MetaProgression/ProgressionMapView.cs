using UnityEngine;

namespace Heartforge.MetaProgression
{
    // The Map tab's camera (owner decision 2026-11-30): moves and scales the skill graph's root
    // inside its masked area. The stick's selection is followed with a glide, the mouse drags and
    // zooms directly; the nodes themselves are only rebuilt when the selection or the save changes.
    // Pan values are in the area's local units, relative to its centre (the root's anchor).
    public sealed class ProgressionMapView
    {
        public const float MinZoom = 0.6f;
        public const float MaxZoom = 1.6f;

        // About the scale the single-branch tabs fitted a branch at, so a node reads the same.
        private const float StartZoom = 0.85f;
        private const float WheelZoomStep = 0.12f;
        private const float FollowSharpness = 10f;

        private RectTransform _root;
        private Rect _bounds;
        private Vector2 _pan;
        private Vector2 _targetPan;
        private float _zoom = StartZoom;
        private float _targetZoom = StartZoom;

        public float Zoom => _targetZoom;

        // After every graph build: the bounds follow the tree (another class, another tree).
        public void Bind(RectTransform root, Rect bounds)
        {
            _root = root;
            _bounds = bounds;
            Apply();
        }

        // Puts graphPoint in the middle of the view; snap skips the glide (the map just opened).
        public void Follow(Vector2 graphPoint, bool snap)
        {
            _targetPan = Clamp(-graphPoint * _targetZoom, _targetZoom);

            if (snap)
            {
                _pan = _targetPan;
                _zoom = _targetZoom;
                Apply();
            }
        }

        public void PanBy(Vector2 areaDelta)
        {
            _targetPan = Clamp(_targetPan + areaDelta, _targetZoom);
            _pan = _targetPan;
            Apply();
        }

        // A wheel step about the point under the cursor, which stays where it is. Immediate: a
        // glide would let that point drift while the zoom catches up.
        public void ZoomAt(float notches, Vector2 areaPoint)
        {
            var zoom = Mathf.Clamp(_targetZoom * Mathf.Pow(1f + WheelZoomStep, notches), MinZoom, MaxZoom);
            var graphPoint = (areaPoint - _targetPan) / _targetZoom;
            _targetZoom = zoom;
            _zoom = zoom;
            _targetPan = Clamp(areaPoint - graphPoint * zoom, zoom);
            _pan = _targetPan;
            Apply();
        }

        public void SetZoom(float zoom)
        {
            ZoomAt(Mathf.Log(Mathf.Clamp(zoom, MinZoom, MaxZoom) / _targetZoom, 1f + WheelZoomStep), Vector2.zero);
        }

        public void Tick(float deltaTime)
        {
            if (_root == null || ((_pan - _targetPan).sqrMagnitude < 0.01f && Mathf.Abs(_zoom - _targetZoom) < 0.0001f))
            {
                return;
            }

            var blend = 1f - Mathf.Exp(-FollowSharpness * deltaTime);
            _pan = Vector2.Lerp(_pan, _targetPan, blend);
            _zoom = Mathf.Lerp(_zoom, _targetZoom, blend);

            if ((_pan - _targetPan).sqrMagnitude < 0.01f)
            {
                _pan = _targetPan;
                _zoom = _targetZoom;
            }

            Apply();
        }

        // The middle of the view stays over the tree, so the map can never be dragged off screen.
        private Vector2 Clamp(Vector2 pan, float zoom)
        {
            var centre = -pan / zoom;
            centre.x = Mathf.Clamp(centre.x, _bounds.xMin, _bounds.xMax);
            centre.y = Mathf.Clamp(centre.y, _bounds.yMin, _bounds.yMax);
            return -centre * zoom;
        }

        private void Apply()
        {
            if (_root == null)
            {
                return;
            }

            _root.anchoredPosition = _pan;
            _root.localScale = Vector3.one * _zoom;
        }
    }
}
