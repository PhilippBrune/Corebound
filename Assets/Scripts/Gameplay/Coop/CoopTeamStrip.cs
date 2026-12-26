using System.Collections.Generic;
using Heartforge.Gameplay.Combat;
using Heartforge.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.Gameplay.Coop
{
    // Playtest 0.2.0: "multiplayer should also show the HP of the other players" - owner, on the
    // mockup coop_team_health_mockup.jpg: "looks good, but it is in the map, place it different".
    // The teammates' rows sit in the HUD's top band, between P1's Vitals block and the wave block,
    // measured from those two at runtime so it fits every aspect; only below the Vitals when the
    // gap is too narrow. The scene's HUD keeps its own layout - this reads it, never moves it.
    public sealed class CoopTeamStrip : MonoBehaviour
    {
        private const float RowHeight = 52f;
        private const float BarHeight = 10f;
        private const float Gap = 16f;
        private const float MaxWidth = 240f;
        private const float MinWidth = 150f;
        private static readonly Color BarBack = new Color(0.16f, 0.19f, 0.25f, 0.95f);
        private static readonly Color Healthy = new Color(0.41f, 0.86f, 0.5f, 1f);
        private static readonly Color Low = new Color(0.94f, 0.36f, 0.32f, 1f);

        private sealed class Row
        {
            public PlayerCombatController Player;
            public Heartforge.Gameplay.Coop.Online.NetAvatar Remote;
            public CoopSession.Seat Seat;
            public RectTransform Root;
            public Text Label;
            public Text Value;
            public Text Note;
            public GameObject Back;
            public RectTransform Fill;
        }

        private readonly List<Row> _rows = new List<Row>();
        private Canvas _canvas;
        private RectTransform _strip;
        private RectTransform _vitals;
        private RectTransform _waveBlock;

        public void Add(PlayerCombatController player, CoopSession.Seat seat)
        {
            EnsureBuilt();
            var font = UIFontResolver.Resolve();
            var root = MenuKit.AddGroup(_strip, "Teammate_" + seat.Label);
            var plate = MenuKit.AddImage(root, null, new Color(0.04f, 0.06f, 0.1f, 0.82f));
            MenuKit.Stretch(plate.rectTransform);
            var row = new Row
            {
                Player = player,
                Seat = seat,
                Root = root,
                Label = MenuKit.AddText(root, font, 18, FontStyle.Bold, TextAnchor.MiddleLeft, seat.Colour, 10f, 4f, 120f, 24f),
                Value = MenuKit.AddText(root, font, 17, FontStyle.Bold, TextAnchor.MiddleRight, MenuKit.Ink, 0f, 4f, 0f, 24f),
            };
            var back = MenuKit.AddImage(root, null, BarBack);
            row.Fill = MenuKit.AddImage(root, null, Healthy).rectTransform;
            row.Label.text = seat.Label;
            row.Fill.name = "Fill";
            back.name = "Back";
            row.Back = back.gameObject;
            row.Note = AddNote(root, font);
            _rows.Add(row);
        }

        // Online (owner, 2026-11-24: "neither player sees the other's health"): a player on another PC,
        // with their name and health from their avatar.
        public bool Has(Heartforge.Gameplay.Coop.Online.NetAvatar remote) => _rows.Exists(row => row.Remote == remote);

        public void AddRemote(Heartforge.Gameplay.Coop.Online.NetAvatar remote)
        {
            EnsureBuilt();
            var font = UIFontResolver.Resolve();
            var root = MenuKit.AddGroup(_strip, "Remote_" + remote.OwnerClientId);
            var plate = MenuKit.AddImage(root, null, new Color(0.04f, 0.06f, 0.1f, 0.82f));
            MenuKit.Stretch(plate.rectTransform);
            var row = new Row
            {
                Remote = remote,
                Root = root,
                Label = MenuKit.AddText(root, font, 18, FontStyle.Bold, TextAnchor.MiddleLeft, remote.Colour, 10f, 4f, 150f, 24f),
                Value = MenuKit.AddText(root, font, 17, FontStyle.Bold, TextAnchor.MiddleRight, MenuKit.Ink, 0f, 4f, 0f, 24f),
            };
            var back = MenuKit.AddImage(root, null, BarBack);
            row.Fill = MenuKit.AddImage(root, null, Healthy).rectTransform;
            row.Fill.name = "Fill";
            back.name = "Back";
            row.Back = back.gameObject;
            row.Note = AddNote(root, font);
            // A name shrinks to its place beside "AM BODEN" or the percentage.
            row.Label.horizontalOverflow = HorizontalWrapMode.Wrap;
            row.Label.verticalOverflow = VerticalWrapMode.Truncate;
            row.Label.resizeTextForBestFit = true;
            row.Label.resizeTextMinSize = 11;
            row.Label.resizeTextMaxSize = 18;
            _rows.Add(row);
        }

        // A fallen player's second line, in the empty health bar's place.
        private static Text AddNote(RectTransform root, Font font)
        {
            return MenuKit.AddText(root, font, 14, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, 10f, 28f, 140f, 20f);
        }

        private void EnsureBuilt()
        {
            if (_canvas != null)
            {
                return;
            }

            var canvasObject = new GameObject("CoopTeamStrip");
            canvasObject.transform.SetParent(transform, false);
            _canvas = canvasObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 120;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _strip = MenuKit.AddGroup(canvasObject.GetComponent<RectTransform>(), "Strip");
        }

        private void LateUpdate()
        {
            if (_canvas == null || _rows.Count == 0)
            {
                return;
            }

            if (_vitals == null || _waveBlock == null)
            {
                _vitals = GameObject.Find("Vitals")?.transform as RectTransform;
                _waveBlock = GameObject.Find("WaveBlock")?.transform as RectTransform;
            }

            // A friend who left takes their row with them.
            for (var index = _rows.Count - 1; index >= 0; index--)
            {
                if (_rows[index].Player == null && _rows[index].Remote == null)
                {
                    Destroy(_rows[index].Root.gameObject);
                    _rows.RemoveAt(index);
                }
            }

            Layout(out var width);

            for (var index = 0; index < _rows.Count; index++)
            {
                var row = _rows[index];
                MenuKit.Place(row.Root, 0f, index * (RowHeight + 6f), width, RowHeight);
                MenuKit.Place(row.Value.rectTransform, width - 110f, 4f, 100f, 24f);
                MenuKit.Place((RectTransform)row.Back.transform, 10f, RowHeight - BarHeight - 10f, width - 20f, BarHeight);

                var remote = row.Remote;
                var alive = remote != null ? remote.IsAlive : row.Player != null && row.Player.IsAlive;
                var health = !alive ? 0f : remote != null ? Mathf.Clamp01(remote.Health) : Mathf.Clamp01(row.Player.CurrentHealthNormalized);

                if (remote != null)
                {
                    row.Label.text = remote.DisplayNameOrSeat();
                    MenuKit.Place(row.Label.rectTransform, 10f, 4f, width - 124f, 24f);
                }

                MenuKit.Place(row.Fill, 10f, RowHeight - BarHeight - 10f, Mathf.Max(0f, (width - 20f) * health), BarHeight);
                row.Fill.GetComponent<Image>().color = health < 0.3f ? Low : Healthy;
                row.Value.text = alive ? Mathf.RoundToInt(health * 100f) + " %"
                    : LocalizationService.Resolve("DOWN", "AM BODEN");
                row.Note.text = alive ? string.Empty : LocalizationService.Resolve("back after the wave", "nach der Welle zurück");
                row.Back.SetActive(alive);
                row.Value.color = alive ? MenuKit.Ink : Low;
            }
        }

        // Between the Vitals block and the wave block when that gap is wide enough, else under the
        // Vitals block. Overlay canvases put world corners in screen pixels.
        private void Layout(out float width)
        {
            var scale = _canvas.scaleFactor > 0f ? _canvas.scaleFactor : 1f;
            var left = 22f + 448f + Gap;
            var top = 18f;
            width = MaxWidth;

            if (_vitals != null)
            {
                var vitals = new Vector3[4];
                _vitals.GetWorldCorners(vitals);
                var right = vitals[2].x / scale + Gap;
                var waveLeft = float.MaxValue;

                if (_waveBlock != null && _waveBlock.gameObject.activeInHierarchy)
                {
                    var wave = new Vector3[4];
                    _waveBlock.GetWorldCorners(wave);
                    waveLeft = wave[0].x / scale - Gap;
                }

                var room = waveLeft - right;
                top = (Screen.height - vitals[1].y) / scale;

                if (room >= MinWidth)
                {
                    left = right;
                    width = Mathf.Min(MaxWidth, room);
                }
                else
                {
                    left = vitals[0].x / scale;
                    top = (Screen.height - vitals[0].y) / scale + 8f;
                }
            }

            MenuKit.Place(_strip, left, top, width, _rows.Count * (RowHeight + 6f));
        }
    }
}
