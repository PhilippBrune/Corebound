using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Coop;
using Heartforge.Settings;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.UI.Gameplay
{
    // Playtest 2026-11-17 (Q6): "HP close to death" needed a warning that reaches a player who is
    // looking at the Core, not at the health bar. Below 25 % health a red edge pulses around the
    // screen at about 1 Hz, deeper the closer to death. Its own canvas just under the Core alerts'
    // (90), so a Core hit's blue pulse still reads on top. Off with Settings > Low Health Warning.
    // Local co-op (owner 2026-12-05): every player on this PC has an edge in their own colour. When
    // several are low at once the screen edge is split, not blended - red over cyan would read as
    // neither: the top and bottom bands are cut into one segment per low player in seat order, the
    // first takes the left side and the last the right. One low player still gets the whole frame,
    // so solo is unchanged. Online each PC binds only its own player; friends are NetAvatars.
    public sealed class LowHealthVignette : MonoBehaviour
    {
        private const float Threshold = 0.25f;
        private const float PulsesPerSecond = 1f;
        private const float MaxAlpha = 0.55f;
        private const float Thickness = 0.1f;
        private const int SortingOrder = 89;
        private const int SeatCount = CoopSession.MaxPlayers;

        private static readonly Color[] SeatColours =
        {
            new Color(0.95f, 0.12f, 0.1f, 1f),
            // P2's ring and label are cyan already, so the edge matches them; P3's ring is magenta,
            // but the owner chose yellow for its edge.
            CoopSession.Colours[1],
            new Color(1f, 0.86f, 0.15f, 1f),
        };

        private readonly PlayerCombatController[] _low = new PlayerCombatController[SeatCount];
        private PlayerCombatController _player;
        private SettingsManager _settings;
        private float _nextSettingsLookup;
        private GameObject _overlay;
        private Image[][] _edges;

#if UNITY_EDITOR
        public static float DebugShownSeconds;

        // Per seat (0 = P1): whether its edge showed this frame, for the autopilot's COOP line.
        public static readonly bool[] DebugSeatShown = new bool[SeatCount];
#endif

        public void Bind(PlayerCombatController player)
        {
            _player = player;
        }

        private void Update()
        {
            var count = CollectLowPlayers();
#if UNITY_EDITOR
            for (var seat = 0; seat < SeatCount; seat++)
            {
                DebugSeatShown[seat] = _low[seat] != null;
            }
#endif

            if (count == 0)
            {
                if (_overlay != null && _overlay.activeSelf)
                {
                    _overlay.SetActive(false);
                }

                return;
            }

            EnsureOverlay();
            _overlay.SetActive(true);
#if UNITY_EDITOR
            DebugShownSeconds += Time.deltaTime;
#endif
            var beat = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * PulsesPerSecond * 2f * Mathf.PI);
            var slot = 0;

            for (var seat = 0; seat < SeatCount; seat++)
            {
                var player = _low[seat];
                var edges = _edges[seat];

                if (player == null)
                {
                    for (var index = 0; index < edges.Length; index++)
                    {
                        edges[index].enabled = false;
                    }

                    continue;
                }

                var depth = Mathf.Lerp(1f, 0.55f, player.CurrentHealthNormalized / Threshold);
                var color = SeatColours[seat];
                color.a = MaxAlpha * depth * (0.3f + 0.7f * beat);
                var from = (float)slot / count;
                var to = (float)(slot + 1) / count;
                edges[0].enabled = slot == 0;
                edges[1].enabled = slot == count - 1;
                edges[2].enabled = true;
                edges[3].enabled = true;
                SetSpan(edges[2].rectTransform, from, to);
                SetSpan(edges[3].rectTransform, from, to);

                for (var index = 0; index < edges.Length; index++)
                {
                    edges[index].color = color;
                }

                slot++;
            }
        }

        // Fills _low by seat (P1 the bound player, guests from CoopPlayers) and returns how many are low.
        private int CollectLowPlayers()
        {
            for (var seat = 0; seat < SeatCount; seat++)
            {
                _low[seat] = null;
            }

            if (Time.timeScale <= 0f || !Enabled)
            {
                return 0;
            }

            _low[0] = IsLow(_player) ? _player : null;
            var players = CoopPlayers.All;

            for (var index = 0; index < players.Count; index++)
            {
                var guest = players[index];
                var seat = guest != null && guest.Seat != null ? guest.Seat.Index : 0;

                if (seat > 0 && seat < SeatCount && IsLow(guest))
                {
                    _low[seat] = guest;
                }
            }

            var count = 0;

            for (var seat = 0; seat < SeatCount; seat++)
            {
                count += _low[seat] != null ? 1 : 0;
            }

            return count;
        }

        private static bool IsLow(PlayerCombatController player)
        {
            return player != null && player.IsAlive && player.CurrentHealthNormalized < Threshold;
        }

        private static void SetSpan(RectTransform rect, float from, float to)
        {
            rect.anchorMin = new Vector2(from, rect.anchorMin.y);
            rect.anchorMax = new Vector2(to, rect.anchorMax.y);
        }

        private void OnDestroy()
        {
            if (_overlay != null)
            {
                Destroy(_overlay);
            }
        }

        private bool Enabled
        {
            get
            {
                if (_settings == null && Time.unscaledTime >= _nextSettingsLookup)
                {
                    _nextSettingsLookup = Time.unscaledTime + 2f;
                    _settings = FindFirstObjectByType<SettingsManager>();
                }

                return _settings == null || _settings.RuntimeSettings == null || _settings.RuntimeSettings.ShowLowHealthWarning;
            }
        }

        private void EnsureOverlay()
        {
            if (_overlay != null)
            {
                return;
            }

            // A root object of its own, like CoreThreatPresenter's: a Canvas on a gameplay object
            // would rescale its world-space children.
            _overlay = new GameObject("LowHealthVignette", typeof(RectTransform));
            var canvas = _overlay.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var root = (RectTransform)_overlay.transform;
            _edges = new Image[SeatCount][];

            // Left, right, bottom, top - Update relies on that order. They start hidden.
            for (var seat = 0; seat < SeatCount; seat++)
            {
                var suffix = "_P" + (seat + 1);
                _edges[seat] = new[]
                {
                    CoreThreatPresenter.CreateEdge(root, "EdgeLeft" + suffix, CoreThreatPresenter.HorizontalFadeSprite, new Vector2(0f, 0f), new Vector2(Thickness, 1f), Vector3.one),
                    CoreThreatPresenter.CreateEdge(root, "EdgeRight" + suffix, CoreThreatPresenter.HorizontalFadeSprite, new Vector2(1f - Thickness, 0f), new Vector2(1f, 1f), new Vector3(-1f, 1f, 1f)),
                    CoreThreatPresenter.CreateEdge(root, "EdgeBottom" + suffix, CoreThreatPresenter.VerticalFadeSprite, new Vector2(0f, 0f), new Vector2(1f, Thickness * 1.6f), Vector3.one),
                    CoreThreatPresenter.CreateEdge(root, "EdgeTop" + suffix, CoreThreatPresenter.VerticalFadeSprite, new Vector2(0f, 1f - Thickness * 1.6f), new Vector2(1f, 1f), new Vector3(1f, -1f, 1f)),
                };
            }
        }
    }
}
