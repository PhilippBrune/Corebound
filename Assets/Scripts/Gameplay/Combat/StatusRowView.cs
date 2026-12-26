using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Shared;
using UnityEngine;

namespace Heartforge.Gameplay.Combat
{
    // STATUS_EFFECTS_2026-11-12 S5: the statuses an enemy carries, over its sprite - Burn with the
    // time it has left (a bar), Poison with its growth (one pip per +5 %), Bleed with its count
    // (five pips) - so the three rules can be read in a fight. World sprites like the Target
    // Painter mark, but not parented to the enemy: its transform is scale-fitted to its sprite,
    // which would size the row per enemy. Built on an enemy's first status, then kept and reused
    // with the pooled enemy.
    public sealed class StatusRowView : MonoBehaviour
    {
        private const float IconSize = 0.3f;
        // 0.42 until 2026-12-05: with three statuses, Poison's and Bleed's 0.38-wide pip rows ran into one line.
        private const float SlotWidth = 0.52f;
        private const float PipSize = 0.06f;
        private const float PipGap = 0.02f;
        private const int MaxPips = StatusEffectRuntime.PoisonMaxSteps;
        private const int SortingOrder = 40;

        // The running bleed's tick count (5, more with the Status Duration upgrade), for its "n/N" text.
        private int _bleedTotal = StatusEffectRuntime.BleedTicks;

        private static readonly StatusEffectType[] Shown = { StatusEffectType.Burn, StatusEffectType.Poison, StatusEffectType.Bleed };
        private static readonly CardTagType[] Tags = { CardTagType.Burn, CardTagType.Poison, CardTagType.Bleed };

        // Art_and_VFX.md: orange-red is Burn, acid yellow Poison (green is healing); Bleed is deep crimson.
        private static readonly Color[] Tones =
        {
            new Color(1f, 0.55f, 0.18f, 1f),
            new Color(0.85f, 0.95f, 0.3f, 1f),
            new Color(0.86f, 0.12f, 0.24f, 1f)
        };

        private static readonly Color EmptyPip = new Color(0.08f, 0.09f, 0.12f, 0.85f);
        private static readonly Color Backdrop = new Color(0.04f, 0.05f, 0.08f, 0.7f);
        private static readonly Sprite[] IconCache = new Sprite[3];
        private static Sprite _unitSprite;

        private CombatHitReceiver _receiver;
        private SpriteRenderer _bodySprite;
        private Transform[] _slots;
        private SpriteRenderer[][] _pips;
        private TextMesh[] _counts;
        private int[] _shownValues;

#if UNITY_EDITOR
        public static int DebugFullRows;
        public static CombatHitReceiver DebugLastFullRow;
        private int _debugShownCount;
#endif

        public static StatusRowView Create(CombatHitReceiver receiver, SpriteRenderer bodySprite)
        {
            var row = new GameObject("StatusRow").AddComponent<StatusRowView>();
            row._receiver = receiver;
            row._bodySprite = bodySprite;
            row.Build();
            return row;
        }

        private void Build()
        {
            var unit = _unitSprite != null ? _unitSprite : (_unitSprite = DebugSpriteFactory.CreateSquare(DebugSpriteFactory.UnitPixelsPerUnit));
            _slots = new Transform[Shown.Length];
            _pips = new SpriteRenderer[Shown.Length][];
            _counts = new TextMesh[Shown.Length];
            _shownValues = new int[Shown.Length];

            for (var slot = 0; slot < Shown.Length; slot++)
            {
                var root = new GameObject(Shown[slot].ToString()).transform;
                root.SetParent(transform, false);
                _slots[slot] = root;

                var backdrop = CreateRenderer(root, DebugSpriteFactory.ResolveSoftShadowSprite(), Backdrop, SortingOrder);
                backdrop.transform.localScale = Vector3.one * (IconSize * 1.5f);

                var icon = CreateRenderer(root, ResolveIcon(slot), Color.white, SortingOrder + 1);
                var size = icon.sprite != null ? Mathf.Max(icon.sprite.bounds.size.x, icon.sprite.bounds.size.y) : 1f;
                icon.transform.localScale = Vector3.one * (IconSize / Mathf.Max(0.01f, size));

                _counts[slot] = CreateCount(root, Tones[slot]);
                _shownValues[slot] = int.MinValue;
                _pips[slot] = new SpriteRenderer[MaxPips];

                for (var pip = 0; pip < MaxPips; pip++)
                {
                    var renderer = CreateRenderer(root, unit, EmptyPip, SortingOrder + 1);
                    renderer.transform.localScale = new Vector3(PipSize, PipSize, 1f);
                    _pips[slot][pip] = renderer;
                }
            }
        }

        private void LateUpdate()
        {
            if (_receiver == null)
            {
                Destroy(gameObject);
                return;
            }

            var alive = _receiver.isActiveAndEnabled && _receiver.IsAlive;
            var count = 0;

            for (var slot = 0; slot < Shown.Length; slot++)
            {
                StatusEffectRuntime status = null;
                var active = alive && _receiver.TryGetStatus(Shown[slot], out status);
                _slots[slot].gameObject.SetActive(active);

                if (active)
                {
                    FillPips(slot, status);
                    count++;
                }
            }

#if UNITY_EDITOR
            // Autopilot `cards` (OPEN_TOPICS "Status effects, the rest"): each time a row fills with all three.
            if (count == Shown.Length && _debugShownCount < Shown.Length)
            {
                DebugFullRows++;
                DebugLastFullRow = _receiver;
            }

            _debugShownCount = count;
#endif

            if (count == 0)
            {
                return;
            }

            // Centred over the sprite's top edge, in slot order.
            var top = _bodySprite != null ? _bodySprite.bounds.max.y : _receiver.transform.position.y + 0.5f;
            transform.position = new Vector3(_receiver.transform.position.x, top + IconSize * 0.75f, 0f);
            var x = -(count - 1) * SlotWidth * 0.5f;

            for (var slot = 0; slot < Shown.Length; slot++)
            {
                if (_slots[slot].gameObject.activeSelf)
                {
                    _slots[slot].localPosition = new Vector3(x, 0f, 0f);
                    x += SlotWidth;
                }
            }
        }

        private void FillPips(int slot, StatusEffectRuntime status)
        {
            var pips = _pips[slot];
            var tone = Tones[slot];

            switch (Shown[slot])
            {
                case StatusEffectType.Burn:
                    // One bar under the icon that runs down with the burn, and its seconds.
                    PlaceBar(pips, tone, status.RemainingFraction);
                    SetCount(slot, Mathf.CeilToInt(status.RemainingSeconds * 10f));
                    break;
                case StatusEffectType.Poison:
                    PlacePips(pips, StatusEffectRuntime.PoisonMaxSteps, status.PoisonSteps, tone, 2);
                    SetCount(slot, status.PoisonSteps);
                    break;
                default:
                    _bleedTotal = Mathf.Min(MaxPips, status.BleedTickCount);
                    PlacePips(pips, _bleedTotal, status.Ticks, tone, 1);
                    SetCount(slot, status.Ticks);
                    break;
            }
        }

        // The text changes only when its number does: no string per frame per enemy.
        private void SetCount(int slot, int value)
        {
            if (_shownValues[slot] == value)
            {
                return;
            }

            _shownValues[slot] = value;

            switch (Shown[slot])
            {
                case StatusEffectType.Burn:
                    _counts[slot].text = (value / 10f).ToString("0.0") + " s";
                    break;
                case StatusEffectType.Poison:
                    _counts[slot].text = value > 0 ? "+" + (value * 5) + " %" : string.Empty;
                    break;
                default:
                    _counts[slot].text = value + "/" + _bleedTotal;
                    break;
            }
        }

        private static TextMesh CreateCount(Transform parent, Color tone)
        {
            var countObject = new GameObject("Count");
            countObject.transform.SetParent(parent, false);
            countObject.transform.localPosition = new Vector3(0f, -IconSize * 0.75f - 2f * (PipSize + PipGap) - 0.07f, 0f);
            var text = countObject.AddComponent<TextMesh>();
            text.fontSize = 48;
            text.characterSize = 0.022f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontStyle = FontStyle.Bold;
            text.color = tone;

            // A TextMesh made in code has no font and no material and would draw nothing.
            var font = Heartforge.UI.UIFontResolver.Resolve();
            var renderer = countObject.GetComponent<MeshRenderer>();

            if (font != null)
            {
                text.font = font;
                renderer.sharedMaterial = font.material;
            }

            renderer.sortingOrder = SortingOrder + 1;
            return text;
        }

        private static void PlaceBar(SpriteRenderer[] pips, Color tone, float fraction)
        {
            const float width = SlotWidth * 0.8f;
            var bar = pips[0];
            bar.gameObject.SetActive(true);
            bar.color = tone;
            bar.transform.localScale = new Vector3(Mathf.Max(0.01f, width * fraction), PipSize, 1f);
            bar.transform.localPosition = new Vector3(-width * 0.5f + width * fraction * 0.5f, -IconSize * 0.75f, 0f);

            for (var index = 1; index < pips.Length; index++)
            {
                pips[index].gameObject.SetActive(false);
            }
        }

        // rows: Poison's ten steps sit in two rows of five, so they fit under one icon.
        private static void PlacePips(SpriteRenderer[] pips, int total, int filled, Color tone, int rows)
        {
            var perRow = Mathf.CeilToInt(total / (float)rows);
            var rowWidth = perRow * PipSize + (perRow - 1) * PipGap;

            for (var index = 0; index < pips.Length; index++)
            {
                var pip = pips[index];
                var shown = index < total;
                pip.gameObject.SetActive(shown);

                if (!shown)
                {
                    continue;
                }

                var row = index / perRow;
                var column = index % perRow;
                pip.color = index < filled ? tone : EmptyPip;
                pip.transform.localScale = new Vector3(PipSize, PipSize, 1f);
                pip.transform.localPosition = new Vector3(-rowWidth * 0.5f + PipSize * 0.5f + column * (PipSize + PipGap),
                    -IconSize * 0.75f - row * (PipSize + PipGap), 0f);
            }
        }

        private static Sprite ResolveIcon(int slot)
        {
            return IconCache[slot] != null ? IconCache[slot] : (IconCache[slot] = CardTagIconAtlas.ResolveIcon(Tags[slot]));
        }

        private static SpriteRenderer CreateRenderer(Transform parent, Sprite sprite, Color color, int order)
        {
            var renderer = new GameObject("Part").AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent, false);
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = order;
            return renderer;
        }
    }
}
