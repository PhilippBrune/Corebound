using System.Collections.Generic;
using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Weapons;
using UnityEngine;

namespace Heartforge.Gameplay.Combat
{
    // Playtest 2026-11-17 (Q9): the equipped weapons circle the player, so the loadout is visible in
    // the arena and not only in the HUD corner. Visual only - shots still leave from the player.
    // One icon per filled slot, copies side by side (playtest 2026-11-18, Q2), each glowing once its
    // copies hold a Set Bonus tier, brighter per tier (Q13). The half of the ring above the player
    // draws behind it.
    // Root objects of their own, not children: the player's transform carries its sprite scale.
    public sealed class WeaponOrbitView : MonoBehaviour
    {
        private const float Radius = 0.62f;
        private const float DegreesPerSecond = 28f;
        private const float IconWorldSize = 0.3f;
        private const float BobAmplitude = 0.04f;
        private const float Alpha = 0.92f;
        private const float GlowMinScale = 1.5f;
        private const float GlowMaxScale = 2.4f;
        private const float GlowMinAlpha = 0.45f;
        private const float GlowMaxAlpha = 1f;

        private readonly List<SpriteRenderer> _icons = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> _glows = new List<SpriteRenderer>();
        private readonly List<float> _glowStrength = new List<float>();
        private readonly List<WeaponData> _shown = new List<WeaponData>();
        private PlayerCombatController _player;
        private SpriteRenderer _body;
        private int _renderedVersion = -1;
        private float _angle;

        public void Bind(PlayerCombatController player)
        {
            _player = player;
            _body = GetComponent<SpriteRenderer>();
        }

        private void LateUpdate()
        {
            var loadout = _player != null ? _player.Loadout : null;

            if (loadout == null)
            {
                return;
            }

            if (loadout.Version != _renderedVersion)
            {
                _renderedVersion = loadout.Version;
                Rebuild(loadout);
            }

            var visible = gameObject.activeInHierarchy && (_body == null || _body.enabled);
            _angle = Mathf.Repeat(_angle + DegreesPerSecond * Time.deltaTime, 360f);
            var centre = (Vector2)transform.position;
            var baseOrder = _body != null ? _body.sortingOrder : 0;
            var pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 3f);

            for (var index = 0; index < _shown.Count; index++)
            {
                var icon = _icons[index];
                var glow = _glows[index];
                var angle = (_angle + index * 360f / _shown.Count) * Mathf.Deg2Rad;
                var bob = Mathf.Sin(Time.time * 2.2f + index) * BobAmplitude;
                var position = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.8f + bob) * Radius;
                icon.transform.position = position;
                icon.sortingOrder = Mathf.Sin(angle) > 0f ? baseOrder - 1 : baseOrder + 2;
                icon.enabled = visible;

                var strength = _glowStrength[index];
                glow.transform.position = position;
                glow.sortingOrder = icon.sortingOrder - 1;
                glow.enabled = visible && strength > 0f;

                if (glow.enabled)
                {
                    var color = glow.color;
                    color.a = Mathf.Lerp(GlowMinAlpha, GlowMaxAlpha, strength) * pulse;
                    glow.color = color;
                }
            }
        }

        private void Rebuild(WeaponLoadoutRuntime loadout)
        {
            _shown.Clear();
            _glowStrength.Clear();

            for (var index = 0; index < WeaponLoadoutRuntime.Capacity; index++)
            {
                var slot = loadout.GetSlot(index);

                if (slot == null || slot.IsEmpty)
                {
                    continue;
                }

                // Next to its other copies, so a set reads as one group in the ring.
                var weaponId = slot.Weapon.WeaponId;
                var last = _shown.FindLastIndex(shown => shown.WeaponId == weaponId);
                _shown.Insert(last < 0 ? _shown.Count : last + 1, slot.Weapon);
            }

            while (_icons.Count < _shown.Count)
            {
                var iconObject = new GameObject("WeaponOrbit_" + _icons.Count);
                var renderer = iconObject.AddComponent<SpriteRenderer>();
                renderer.color = new Color(1f, 1f, 1f, Alpha);
                _icons.Add(renderer);

                var glowObject = new GameObject("WeaponOrbitGlow_" + _glows.Count);
                var glow = glowObject.AddComponent<SpriteRenderer>();
                glow.sprite = DebugSpriteFactory.ResolveSoftShadowSprite();
                _glows.Add(glow);
            }

            for (var index = 0; index < _icons.Count; index++)
            {
                var active = index < _shown.Count;
                _icons[index].gameObject.SetActive(active);
                _glows[index].gameObject.SetActive(active);

                if (!active)
                {
                    continue;
                }

                var weapon = _shown[index];
                var sprite = weapon.Presentation != null ? weapon.Presentation.ResolveIconSprite() : null;
                _icons[index].sprite = sprite;

                if (sprite != null)
                {
                    var size = Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
                    _icons[index].transform.localScale = Vector3.one * (IconWorldSize / Mathf.Max(0.0001f, size));
                }

                var strength = ResolveGlowStrength(loadout, weapon);
                _glowStrength.Add(strength);
                var accent = weapon.Presentation != null ? weapon.Presentation.AccentColor : Color.white;
                _glows[index].color = new Color(accent.r, accent.g, accent.b, 0f);
                _glows[index].transform.localScale = Vector3.one * (IconWorldSize * Mathf.Lerp(GlowMinScale, GlowMaxScale, strength));
            }
        }

        // 0 without a Set Bonus tier (a single copy never has one), Paired 0.2 up to Perfected 1.
        // Set tiers carry no colour of their own, so the glow takes the weapon's accent - the
        // colour of its set pips in the HUD.
        private static float ResolveGlowStrength(WeaponLoadoutRuntime loadout, WeaponData weapon)
        {
            var bonuses = loadout.ActiveSetBonuses;

            for (var index = 0; index < bonuses.Count; index++)
            {
                var bonus = bonuses[index];

                if (bonus.Tier != null && bonus.Weapon != null && bonus.Weapon.WeaponId == weapon.WeaponId)
                {
                    return Mathf.InverseLerp(1f, 6f, bonus.Tier.RequiredCopies);
                }
            }

            return 0f;
        }

        private void OnDestroy()
        {
            for (var index = 0; index < _icons.Count; index++)
            {
                if (_icons[index] != null)
                {
                    Destroy(_icons[index].gameObject);
                }

                if (_glows[index] != null)
                {
                    Destroy(_glows[index].gameObject);
                }
            }
        }
    }
}
