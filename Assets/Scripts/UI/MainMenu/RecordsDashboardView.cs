using System.Collections.Generic;
using Heartforge.SaveSystem;
using Heartforge.UI.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.UI.MainMenu
{
    // MAIN_MENU_2026-10-26 P6-1, the Records Runs tab as a dashboard: six number tiles, the runs as
    // a table with a WON / LOST chip and the loadout as icons, and the best run under it. Drawn
    // inside RecordsPanelView's grid band; the other tabs are unchanged.
    public sealed class RecordsDashboardView
    {
        private const int Rows = 6;
        private const float TileHeight = 96f;
        private const float HeaderGap = 22f;
        private const float RowHeight = 54f;
        private const float RowGap = 6f;

        // Column starts as fractions of the width: when, result, reached, time, kills, ended by, loadout.
        private static readonly float[] Columns = { 0f, 0.135f, 0.235f, 0.37f, 0.44f, 0.51f, 0.68f };

        private readonly Font _font;
        private readonly RectTransform _root;
        private readonly Tile[] _tiles = new Tile[6];
        private readonly Text[] _headers = new Text[7];
        private readonly Row[] _rows = new Row[Rows];
        private readonly Text _best;
        private readonly Text _empty;

        // Endless: five of the run rows, a switch for your runs / Global / Friends, and a compact
        // leaderboard table - the top 10 and, below it, the player's own place.
        private const int EndlessRunRows = 5;
        private const int BoardRows = 11;
        private const float SwitchHeight = 36f;
        private const float BoardRowHeight = 29f;
        private static readonly float[] BoardColumns = { 0f, 0.07f, 0.42f, 0.64f, 0.76f };
        private readonly Text[] _views = new Text[3];
        private readonly Image _viewUnderline;
        private readonly BoardRow[] _boardRows = new BoardRow[BoardRows];

        private float _left;
        private float _top;
        private float _width;

        public RecordsDashboardView(RectTransform parent)
        {
            _font = UIFontResolver.Resolve();
            _root = MenuKit.AddGroup(parent, "RecordsDashboard");

            for (var index = 0; index < _tiles.Length; index++)
            {
                _tiles[index] = new Tile(_root, _font);
            }

            for (var index = 0; index < _headers.Length; index++)
            {
                _headers[index] = MenuKit.AddText(_root, _font, 15, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Secondary, 0f, 0f, 10f, 10f);
            }

            for (var index = 0; index < _rows.Length; index++)
            {
                _rows[index] = new Row(_root, _font);
            }

            for (var index = 0; index < _views.Length; index++)
            {
                _views[index] = MenuKit.AddText(_root, _font, 22, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Secondary, 0f, 0f, 10f, 10f);
            }

            _viewUnderline = MenuKit.AddImage(_root, null, MenuKit.Accent);

            for (var index = 0; index < _boardRows.Length; index++)
            {
                _boardRows[index] = new BoardRow(_root, _font);
            }

            _best = MenuKit.AddText(_root, _font, 20, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Accent, 0f, 0f, 10f, 10f);
            _empty = MenuKit.AddText(_root, _font, 20, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, 0f, 0f, 10f, 10f);
            _root.gameObject.SetActive(false);
        }

        // The band RecordsPanelView gives its grid: distances from the panel's top-left.
        public void Layout(float left, float top, float width)
        {
            _left = left;
            _top = top;
            _width = width;
        }

        public void Hide()
        {
            _root.gameObject.SetActive(false);
        }

        public void Show(IRecordsViewSource source)
        {
            _root.gameObject.SetActive(true);
            ShowEndlessParts(false);
            var statistics = source.RecordsStatistics;
            var history = source.RecordsHistory;
            var tileWidth = (_width - 5 * 18f) / 6f;
            var values = new[]
            {
                (statistics != null ? statistics.TotalRunsStarted : 0).ToString(),
                (statistics != null ? statistics.TotalRunsCompleted : 0).ToString(),
                (statistics != null ? statistics.TotalRunsFailed : 0).ToString(),
                (statistics != null ? statistics.TotalEnemyKills : 0).ToString(),
                (statistics != null ? statistics.HighestStageReached : 0).ToString(),
                Heartforge.Gameplay.Waves.RunTimerService.Format(statistics != null ? (float)statistics.TotalPlaytimeSeconds : 0f),
            };

            // HEAT_LEVELS: once a run is won on Heat, the deepest-stage tile shows the best Heat won.
            var bestHeat = BestHeatWon(history);
            var labels = new[]
            {
                LocalizationService.Resolve("runs started", "Runs gestartet"),
                LocalizationService.Resolve("won", "gewonnen"),
                LocalizationService.Resolve("lost", "verloren"),
                LocalizationService.Resolve("enemies defeated", "Gegner besiegt"),
                LocalizationService.Resolve("deepest stage", "tiefste Stage"),
                LocalizationService.Resolve("played", "gespielt"),
            };

            if (bestHeat > 0)
            {
                values[4] = Heartforge.Gameplay.Waves.HeatRules.Label(bestHeat);
                labels[4] = LocalizationService.Resolve("best Heat won", "höchste gewonnene Hitze");
            }

            for (var index = 0; index < _tiles.Length; index++)
            {
                _tiles[index].Show(values[index], labels[index], _left + index * (tileWidth + 18f), _top, tileWidth);
            }

            var headerTop = _top + TileHeight + HeaderGap;
            var headerTexts = new[]
            {
                LocalizationService.Resolve("WHEN", "WANN"), LocalizationService.Resolve("RESULT", "ERGEBNIS"),
                LocalizationService.Resolve("REACHED", "ERREICHT"), LocalizationService.Resolve("TIME", "ZEIT"),
                LocalizationService.Resolve("KILLS", "KILLS"), LocalizationService.Resolve("ENDED BY", "ENDE DURCH"),
                LocalizationService.Resolve("LOADOUT", "AUSRÜSTUNG"),
            };

            for (var index = 0; index < _headers.Length; index++)
            {
                _headers[index].text = headerTexts[index];
                MenuKit.Place(_headers[index].rectTransform, _left + 18f + Columns[index] * _width, headerTop, 200f, 24f);
            }

            var entries = history != null ? history.Entries : null;
            var count = entries != null ? Mathf.Min(entries.Count, Rows) : 0;

            for (var index = 0; index < _rows.Length; index++)
            {
                var top = headerTop + 32f + index * (RowHeight + RowGap);
                _rows[index].Show(index < count ? entries[index] : null, source, _left, top, _width, false);
            }

            _empty.gameObject.SetActive(count == 0);
            _empty.text = LocalizationService.Resolve(
                "No finished runs yet - a run is recorded when it is won or lost.",
                "Noch keine beendeten Runs - ein Run wird aufgezeichnet, wenn er gewonnen oder verloren ist.");
            MenuKit.Place(_empty.rectTransform, _left + 18f, headerTop + 40f, _width, 30f);

            var best = history != null ? history.BestRun : null;
            _best.gameObject.SetActive(best != null);

            if (best != null)
            {
                _best.text = LocalizationService.Resolve("Best   Stage ", "Bester   Stage ") + best.StageReached
                    + ", " + Heartforge.Gameplay.Waves.WaveManager.WaveLabel(best.WaveReached)
                    + LocalizationService.Resolve("   in ", "   in ") + Heartforge.Gameplay.Waves.RunTimerService.Format(best.ElapsedActiveSeconds);
                MenuKit.Place(_best.rectTransform, _left + 4f, headerTop + 32f + Rows * (RowHeight + RowGap) + 6f, _width, 30f);
            }
        }

        // The view switch's label under the pointer, or -1.
        public int HitEndlessView(Vector2 pointer)
        {
            for (var index = 0; index < _views.Length; index++)
            {
                if (_views[index].gameObject.activeInHierarchy && MenuKit.Contains(_views[index].rectTransform, pointer))
                {
                    return index;
                }
            }

            return -1;
        }

        private static int BestHeatWon(RunHistorySaveData history)
        {
            var best = 0;
            var entries = history != null ? history.Entries : null;

            for (var index = 0; entries != null && index < entries.Count; index++)
            {
                if (entries[index].Outcome == RunOutcome.Completed)
                {
                    best = Mathf.Max(best, entries[index].HeatLevel);
                }
            }

            return best;
        }

        public void ShowEndless(IRecordsViewSource source)
        {
            _root.gameObject.SetActive(true);
            var history = source.RecordsHistory;
            var entries = history != null ? history.EndlessEntries : null;
            var best = history != null ? history.BestEndless : null;
            var own = Heartforge.Platform.SteamPlatform.EndlessOwnRow;
            var longest = 0f;
            var bosses = 0;

            // shortcut: totals over the kept entries (newest 50 and the best), exact until then.
            for (var index = 0; entries != null && index < entries.Count; index++)
            {
                longest = Mathf.Max(longest, entries[index].ElapsedActiveSeconds);
                bosses += entries[index].BossesBeaten;
            }

            var tileWidth = (_width - 5 * 18f) / 6f;
            var values = new[]
            {
                best != null ? LocalizationService.Resolve("round ", "Runde ") + best.EndlessRound : "-",
                best != null ? "Stage " + best.StageReached + " · " + Heartforge.Gameplay.Waves.WaveManager.WaveLabel(best.WaveReached) : "-",
                Heartforge.Gameplay.Waves.RunTimerService.Format(longest),
                bosses.ToString(),
                (entries != null ? entries.Count : 0).ToString(),
                own.HasValue ? "#" + own.Value.Rank : "-",
            };
            var labels = new[]
            {
                LocalizationService.Resolve("furthest", "am weitesten"),
                LocalizationService.Resolve("reached there", "dort erreicht"),
                LocalizationService.Resolve("longest run", "längster Run"),
                LocalizationService.Resolve("bosses beaten", "Bosse besiegt"),
                LocalizationService.Resolve("Endless runs", "Endless-Runs"),
                LocalizationService.Resolve("global place", "globaler Platz"),
            };

            for (var index = 0; index < _tiles.Length; index++)
            {
                _tiles[index].Show(values[index], labels[index], _left + index * (tileWidth + 18f), _top, tileWidth);
            }

            ShowEndlessParts(true);
            var view = source.RecordsEndlessView;
            var switchTop = _top + TileHeight + 12f;
            var viewNames = new[]
            {
                LocalizationService.Resolve("Your runs", "Deine Runs"), "Global", LocalizationService.Resolve("Friends", "Freunde"),
            };

            for (var index = 0; index < _views.Length; index++)
            {
                _views[index].text = viewNames[index];
                _views[index].color = index == view ? MenuKit.Accent : MenuKit.Secondary;
                MenuKit.Place(_views[index].rectTransform, _left + 18f + index * 220f, switchTop, 200f, SwitchHeight);
            }

            MenuKit.Place(_viewUnderline.rectTransform, _left + 18f + view * 220f, switchTop + SwitchHeight, 160f, 3f);
            var headerTop = switchTop + SwitchHeight + 14f;

            if (view == 0)
            {
                ShowEndlessRuns(source, entries, best, headerTop);
            }
            else
            {
                ShowBoard(view == 2, own, headerTop);
            }
        }

        private void ShowEndlessRuns(IRecordsViewSource source, IReadOnlyList<RunHistoryEntry> entries, RunHistoryEntry best, float headerTop)
        {
            var headerTexts = new[]
            {
                LocalizationService.Resolve("WHEN", "WANN"), LocalizationService.Resolve("ROUND", "RUNDE"),
                LocalizationService.Resolve("REACHED", "ERREICHT"), LocalizationService.Resolve("TIME", "ZEIT"),
                // Playtest 2026-11-22: no "ended by" - an Endless run only ever ends one way.
                LocalizationService.Resolve("BOSSES", "BOSSE"), string.Empty,
                LocalizationService.Resolve("LOADOUT", "AUSRÜSTUNG"),
            };
            PlaceHeaders(headerTexts, Columns, headerTop);

            for (var index = 0; index < _boardRows.Length; index++)
            {
                _boardRows[index].Hide();
            }

            var count = entries != null ? Mathf.Min(entries.Count, EndlessRunRows) : 0;

            for (var index = 0; index < _rows.Length; index++)
            {
                var top = headerTop + 32f + index * (RowHeight + RowGap);
                _rows[index].Show(index < count ? entries[index] : null, source, _left, top, _width, true);
            }

            ShowMessage(count == 0 ? LocalizationService.Resolve(
                "No Endless runs yet - Endless opens after your first won run.",
                "Noch keine Endless-Runs - Endless öffnet nach deinem ersten gewonnenen Run.") : null, headerTop);
            _best.gameObject.SetActive(best != null);

            if (best != null)
            {
                _best.text = LocalizationService.Resolve("Best   round ", "Bester   Runde ") + best.EndlessRound + ", Stage " + best.StageReached
                    + ", " + Heartforge.Gameplay.Waves.WaveManager.WaveLabel(best.WaveReached)
                    + LocalizationService.Resolve("   in ", "   in ") + Heartforge.Gameplay.Waves.RunTimerService.Format(best.ElapsedActiveSeconds);
                MenuKit.Place(_best.rectTransform, _left + 4f, headerTop + 32f + EndlessRunRows * (RowHeight + RowGap) + 6f, _width, 30f);
            }
        }

        private void ShowBoard(bool friends, Heartforge.Platform.SteamPlatform.LeaderboardRow? own, float headerTop)
        {
            var headerTexts = new[]
            {
                LocalizationService.Resolve("PLACE", "PLATZ"), LocalizationService.Resolve("PLAYER", "SPIELER"),
                LocalizationService.Resolve("REACHED", "ERREICHT"), LocalizationService.Resolve("TIME", "ZEIT"),
                LocalizationService.Resolve("BOSSES", "BOSSE"), string.Empty, string.Empty,
            };
            PlaceHeaders(headerTexts, BoardColumns, headerTop);
            _best.gameObject.SetActive(false);

            for (var index = 0; index < _rows.Length; index++)
            {
                _rows[index].Show(null, null, 0f, 0f, 0f, true);
            }

            var rows = Heartforge.Platform.SteamPlatform.EndlessRows(friends);
            var shown = 0;
            var selfShown = false;

            for (var index = 0; index < rows.Count && shown < BoardRows - 1; index++, shown++)
            {
                selfShown |= rows[index].IsSelf;
                _boardRows[shown].Show(rows[index], _left, headerTop + 32f + shown * (BoardRowHeight + 2f), _width);
            }

            // Your own place under the top 10, a little apart, when it is not among them.
            if (!friends && !selfShown && own.HasValue && rows.Count > 0)
            {
                _boardRows[shown].Show(own.Value, _left, headerTop + 32f + shown * (BoardRowHeight + 2f) + 8f, _width);
                shown++;
            }

            for (var index = shown; index < _boardRows.Length; index++)
            {
                _boardRows[index].Hide();
            }

            ShowMessage(DescribeBoardState(Heartforge.Platform.SteamPlatform.EndlessBoardState(friends), friends), headerTop);
        }

        private static string DescribeBoardState(Heartforge.Platform.SteamPlatform.BoardState state, bool friends)
        {
            switch (state)
            {
                case Heartforge.Platform.SteamPlatform.BoardState.SteamOff:
                    return LocalizationService.Resolve("Steam is not active - the leaderboard needs the game started through Steam.",
                        "Steam ist nicht aktiv - die Bestenliste braucht ein Spiel, das über Steam gestartet wurde.");
                case Heartforge.Platform.SteamPlatform.BoardState.Loading:
                    return LocalizationService.Resolve("Loading the leaderboard...", "Bestenliste wird geladen...");
                case Heartforge.Platform.SteamPlatform.BoardState.Empty:
                    return friends
                        ? LocalizationService.Resolve("None of your friends has an Endless run yet.", "Noch keiner deiner Freunde hat einen Endless-Run.")
                        : LocalizationService.Resolve("No entries yet - finish an Endless run to set the first.", "Noch keine Einträge - beende einen Endless-Run für den ersten.");
                default:
                    return null;
            }
        }

        private void PlaceHeaders(string[] texts, float[] columns, float headerTop)
        {
            for (var index = 0; index < _headers.Length; index++)
            {
                _headers[index].text = texts[index];
                _headers[index].gameObject.SetActive(!string.IsNullOrEmpty(texts[index]) && index < columns.Length);

                if (index < columns.Length)
                {
                    MenuKit.Place(_headers[index].rectTransform, _left + 18f + columns[index] * _width, headerTop, 200f, 24f);
                }
            }
        }

        private void ShowMessage(string message, float headerTop)
        {
            _empty.gameObject.SetActive(!string.IsNullOrEmpty(message));
            _empty.text = message ?? string.Empty;
            MenuKit.Place(_empty.rectTransform, _left + 18f, headerTop + 40f, _width, 30f);
        }

        private void ShowEndlessParts(bool visible)
        {
            for (var index = 0; index < _views.Length; index++)
            {
                _views[index].gameObject.SetActive(visible);
            }

            _viewUnderline.gameObject.SetActive(visible);

            for (var index = 0; !visible && index < _boardRows.Length; index++)
            {
                _boardRows[index].Hide();
            }

            for (var index = 0; !visible && index < _headers.Length; index++)
            {
                _headers[index].gameObject.SetActive(true);
            }
        }

        private sealed class BoardRow
        {
            private readonly RectTransform _root;
            private readonly Image _plate;
            private readonly Text[] _cells = new Text[5];

            public BoardRow(RectTransform parent, Font font)
            {
                _root = MenuKit.AddGroup(parent, "BoardRow");
                _plate = MenuKit.AddImage(_root, CardFaceSprites.Plate, MenuKit.WellColor);

                for (var index = 0; index < _cells.Length; index++)
                {
                    _cells[index] = MenuKit.AddText(_root, font, 17, index == 1 ? FontStyle.Bold : FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Ink, 0f, 0f, 10f, 10f);
                }

                _root.gameObject.SetActive(false);
            }

            public void Hide()
            {
                _root.gameObject.SetActive(false);
            }

            public void Show(Heartforge.Platform.SteamPlatform.LeaderboardRow row, float left, float top, float width)
            {
                _root.gameObject.SetActive(true);
                MenuKit.Place(_plate.rectTransform, left, top, width, BoardRowHeight);
                var (round, stage, wave) = Heartforge.Gameplay.Waves.EndlessRules.Decode(row.Score);
                var texts = new[]
                {
                    "#" + row.Rank,
                    row.Name,
                    LocalizationService.Resolve("round ", "Runde ") + round + "  ·  Stage " + stage + "  ·  " + Heartforge.Gameplay.Waves.WaveManager.WaveLabel(wave),
                    Heartforge.Gameplay.Waves.RunTimerService.Format(row.Seconds),
                    row.Bosses.ToString(),
                };

                for (var index = 0; index < _cells.Length; index++)
                {
                    _cells[index].text = texts[index];
                    _cells[index].color = row.IsSelf ? MenuKit.Accent : MenuKit.Ink;
                    var cellWidth = index + 1 < BoardColumns.Length ? (BoardColumns[index + 1] - BoardColumns[index]) * width - 12f : 200f;
                    MenuKit.Place(_cells[index].rectTransform, left + 18f + BoardColumns[index] * width, top, cellWidth, BoardRowHeight);
                }
            }
        }

        private sealed class Tile
        {
            private readonly Image _plate;
            private readonly Image _outline;
            private readonly Text _value;
            private readonly Text _label;

            public Tile(RectTransform parent, Font font)
            {
                _outline = MenuKit.AddWell(parent, 0f, 0f, 10f, 10f, out _plate);
                _value = MenuKit.AddText(parent, font, 36, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink, 0f, 0f, 10f, 10f);
                _label = MenuKit.AddText(parent, font, 16, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, 0f, 0f, 10f, 10f);
            }

            public void Show(string value, string label, float left, float top, float width)
            {
                MenuKit.Place(_plate.rectTransform, left, top, width, TileHeight);
                MenuKit.Place(_outline.rectTransform, left, top, width, TileHeight);
                MenuKit.Place(_value.rectTransform, left + 20f, top + 10f, width - 30f, 48f);
                MenuKit.Place(_label.rectTransform, left + 20f, top + 60f, width - 30f, 24f);
                _value.text = value;
                // "Stage 3 · wave 4" (Endless) is twice a number's length.
                _value.fontSize = value.Length > 10 ? 24 : 36;
                _label.text = label;
            }
        }

        private sealed class Row
        {
            private const int MaxIcons = 6;

            private readonly RectTransform _root;
            private readonly Image _plate;
            private readonly Text[] _cells = new Text[5];
            private readonly MenuKit.Chip _result;
            private readonly Image[] _icons = new Image[MaxIcons];

            public Row(RectTransform parent, Font font)
            {
                _root = MenuKit.AddGroup(parent, "RunRow");
                _plate = MenuKit.AddImage(_root, CardFaceSprites.Plate, MenuKit.WellColor);

                for (var index = 0; index < _cells.Length; index++)
                {
                    _cells[index] = MenuKit.AddText(_root, font, 19, index == 1 ? FontStyle.Bold : FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Ink, 0f, 0f, 10f, 10f);
                }

                _result = new MenuKit.Chip(_root, font, 14);

                for (var index = 0; index < _icons.Length; index++)
                {
                    _icons[index] = MenuKit.AddImage(_root, null, Color.white);
                    _icons[index].preserveAspect = true;
                }
            }

            // endless: the chip shows the round and the kills column the bosses beaten.
            public void Show(RunHistoryEntry entry, IRecordsViewSource source, float left, float top, float width, bool endless)
            {
                _root.gameObject.SetActive(entry != null);

                if (entry == null)
                {
                    return;
                }

                MenuKit.Place(_plate.rectTransform, left, top, width, RowHeight);
                var won = entry.Outcome == RunOutcome.Completed;
                var texts = new[]
                {
                    entry.StartedUtc.ToLocalTime().ToString("dd MMM HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                    LocalizationService.Resolve("Stage ", "Stage ") + entry.StageReached + "  ·  " + Heartforge.Gameplay.Waves.WaveManager.WaveLabel(entry.WaveReached),
                    Heartforge.Gameplay.Waves.RunTimerService.Format(entry.ElapsedActiveSeconds),
                    endless ? entry.BossesBeaten.ToString() : entry.EnemiesKilled.ToString(),
                    endless ? string.Empty
                        : string.IsNullOrEmpty(entry.EndedByLabel) ? (won ? LocalizationService.Resolve("Run completed", "Run abgeschlossen") : string.Empty) : entry.EndedByLabel,
                };
                var columns = new[] { 0, 2, 3, 4, 5 };

                for (var index = 0; index < _cells.Length; index++)
                {
                    _cells[index].text = texts[index];
                    _cells[index].color = index == 4 && !won ? new Color(1f, 0.67f, 0.59f, 1f) : MenuKit.Ink;
                    MenuKit.Place(_cells[index].rectTransform, left + 18f + Columns[columns[index]] * width, top, 260f, RowHeight);
                }

                if (endless)
                {
                    _result.Show(LocalizationService.Resolve("ROUND ", "RUNDE ") + entry.EndlessRound + (entry.CoopPlayers > 1 ? " · " + entry.CoopPlayers + "P" : string.Empty),
                        MenuKit.Accent, left + 18f + Columns[1] * width, top + 12f);
                }
                else
                {
                    // HEAT_LEVELS: the run's Heat beside its result ("WON · H4").
                    _result.Show((won ? LocalizationService.Resolve("WON", "GEWONNEN") : LocalizationService.Resolve("LOST", "VERLOREN"))
                        + (entry.HeatLevel > 0 ? " · H" + entry.HeatLevel : string.Empty)
                        + (entry.CoopPlayers > 1 ? " · " + entry.CoopPlayers + "P" : string.Empty),
                        won ? MenuKit.Better : MenuKit.Worse, left + 18f + Columns[1] * width, top + 12f);
                }

                var shown = 0;

                for (var index = 0; entry.WeaponIds != null && index < entry.WeaponIds.Count && shown < MaxIcons; index++)
                {
                    var weapon = source.FindWeapon(entry.WeaponIds[index]);
                    var sprite = weapon != null && weapon.Presentation != null ? weapon.Presentation.ResolveIconSprite() : null;

                    if (sprite == null)
                    {
                        continue;
                    }

                    var tier = entry.WeaponTiers != null && index < entry.WeaponTiers.Count ? entry.WeaponTiers[index] : 0;
                    _icons[shown].sprite = sprite;
                    _icons[shown].color = tier > 0 ? Color.Lerp(Color.white, CardRarityPalette.Resolve((Heartforge.Gameplay.Cards.CardRarity)Mathf.Clamp(tier, 0, 3)), 0.35f) : Color.white;
                    _icons[shown].gameObject.SetActive(true);
                    MenuKit.Place(_icons[shown].rectTransform, left + 18f + Columns[6] * width + shown * 46f, top + 9f, 38f, 36f);
                    shown++;
                }

                for (var index = shown; index < _icons.Length; index++)
                {
                    _icons[index].gameObject.SetActive(false);
                }
            }
        }
    }
}
