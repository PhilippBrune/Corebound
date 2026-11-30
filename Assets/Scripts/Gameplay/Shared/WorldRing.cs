using UnityEngine;

namespace Heartforge.Gameplay.Shared
{
    // A ring (or arc) of short quads in the world: the Core's health ring, the player's arc and the
    // towers' reach circles (COMBAT_HUD_READABILITY P1, TOWERS_AND_MAP P1). Stretched one-unit quads
    // render with the default sprite material in URP 2D, where a LineRenderer would need a material
    // found by shader name.
    public static class WorldRing
    {
        private static Sprite _unitSprite;

        // fill is the share of each segment's arc that is drawn: 0.72 reads as a gauge, about 0.5 as
        // a dashed line.
        public static Transform Build(string name, float radius, float startDegrees, float spanDegrees, int count, float width,
            int sortingLayer, int order, out SpriteRenderer[] segments, float fill = 0.72f)
        {
            if (_unitSprite == null)
            {
                _unitSprite = DebugSpriteFactory.CreateSquare(DebugSpriteFactory.UnitPixelsPerUnit);
            }

            var ring = new GameObject(name).transform;
            segments = new SpriteRenderer[count];
            var step = spanDegrees / count;
            var length = 2f * Mathf.PI * radius * (step / 360f) * fill;

            for (var index = 0; index < count; index++)
            {
                var angle = (startDegrees + step * (index + 0.5f)) * Mathf.Deg2Rad;
                var segment = new GameObject("Segment").AddComponent<SpriteRenderer>();
                segment.sprite = _unitSprite;
                segment.sortingLayerID = sortingLayer;
                segment.sortingOrder = order;
                var t = segment.transform;
                t.SetParent(ring, false);
                t.localPosition = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius;
                t.localRotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg + 90f);
                t.localScale = new Vector3(length, width, 1f);
                segments[index] = segment;
            }

            // Counter-clockwise from the start is the fill direction; for a full ring the start is
            // the top, so it drains from the top like the HUD's radial sweeps.
            if (spanDegrees >= 359f)
            {
                ring.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }

            return ring;
        }

        public static void Destroy(Transform ring)
        {
            if (ring != null)
            {
                ring.gameObject.SetActive(false);
                Object.Destroy(ring.gameObject);
            }
        }
    }
}
