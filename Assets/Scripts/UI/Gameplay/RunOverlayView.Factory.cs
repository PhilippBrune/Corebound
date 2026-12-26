using System.Collections.Generic;
using Heartforge.Gameplay.Factory;
using Heartforge.UI.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.UI.Gameplay
{
    // Slice 17 P4 (FACTORY_DISPLAY 2026-12-07, D3): where the Scrap came from - one row per Factory node, dormant
    // ones greyed with their reason. One builder, two hosts: the pause menu's Factory tab and a run-end page.
    public sealed partial class RunOverlayView
    {
        // shortcut: 14 rows hold all four chains installed (7 + 2 + 2 + 3); a fifth chain needs a scroll window like ShowPerks.
        private const int FactoryMaxRows = 14;

        private FactoryTable _pauseFactory;
        private FactoryTable _endFactory;
        private Text _factoryTitle;
        private Text _factorySubtitle;

        // The pause menu's Factory tab.
        public void ShowFactory(IReadOnlyList<FactoryRow> rows)
        {
            _pauseFactory.Show(rows);
        }

        private RectTransform BuildFactoryRunEndPage()
        {
            var page = MenuKit.AddGroup(_panel, "Factory");
            _factoryTitle = Text(page, 42, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Accent, Side, 102f, 1400f, 64f);
            _factorySubtitle = Text(page, 22, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, Side, 168f, 1400f, 36f);
            _endFactory = BuildFactoryPage(page, DamageRowsTop - 22f, 40f);
            page.gameObject.SetActive(false);
            return page;
        }

        private void ShowFactoryPage(Summary summary)
        {
            var run = 0;

            foreach (var row in summary.Factory)
            {
                run += row.Run;
            }

            _factoryTitle.text = LocalizationService.Resolve("FACTORY", "FABRIK");
            _factorySubtitle.text = LocalizationService.Resolve("Scrap the Factory made this run: ", "Schrott, den die Fabrik in diesem Run gemacht hat: ") + run;
            _endFactory.Show(summary.Factory);
        }

        private FactoryTable BuildFactoryPage(RectTransform parent, float top, float rowHeight)
        {
            return new FactoryTable(this, parent, top, rowHeight);
        }

        // Source | Rate | This stage | Run, then a total line under the last row.
        private sealed class FactoryTable
        {
            private const float RateLeft = 780f;
            private const float StageLeft = 1110f;
            private const float RunLeft = 1300f;
            private const float NumberWidth = 170f;

            private readonly RectTransform _root;
            private readonly Cell[] _rows = new Cell[FactoryMaxRows + 1];

            public FactoryTable(RunOverlayView view, RectTransform parent, float top, float rowHeight)
            {
                _root = MenuKit.AddGroup(parent, "FactoryTable");
                var header = new Cell(view, _root, top, 26f, 17, FontStyle.Bold);
                header.Set(LocalizationService.Resolve("SOURCE", "QUELLE"), LocalizationService.Resolve("BASE RATE", "GRUNDRATE"),
                    LocalizationService.Resolve("THIS STAGE", "DIESE STAGE"), LocalizationService.Resolve("RUN", "RUN"), MenuKit.Secondary);
                var rule = MenuKit.AddImage(_root, CardFaceSprites.Plate, MenuKit.EdgeColor);
                MenuKit.Place(rule.rectTransform, Side, top + 30f, ContentWidth, 2f);

                for (var index = 0; index < _rows.Length; index++)
                {
                    _rows[index] = new Cell(view, _root, top + 38f + index * rowHeight, rowHeight, 19, FontStyle.Normal);
                }
            }

            public void Show(IReadOnlyList<FactoryRow> rows)
            {
                _root.gameObject.SetActive(true);
                var shown = Mathf.Min(rows.Count, FactoryMaxRows);
                var stage = 0;
                var run = 0;

                for (var index = 0; index < shown; index++)
                {
                    var row = rows[index];
                    stage += row.Stage;
                    run += row.Run;
                    var label = row.IsDormant ? row.Label + "   <i>" + row.DormantReason + "</i>" : row.Label;
                    _rows[index].Set(label, row.Rate, Amount(row.Stage, row.IsDormant), Amount(row.Run, row.IsDormant), row.IsDormant ? MenuKit.Secondary : MenuKit.Ink);
                }

                // The total sits right under the last row, so a short list keeps it close.
                _rows[shown].Set(LocalizationService.Resolve("<b>Total</b>", "<b>Gesamt</b>"), string.Empty, "<b>" + stage + "</b>", "<b>" + run + "</b>", MenuKit.Accent);

                for (var index = shown + 1; index < _rows.Length; index++)
                {
                    _rows[index].Set(string.Empty, string.Empty, string.Empty, string.Empty, MenuKit.Ink);
                }
            }

            public void Hide()
            {
                _root.gameObject.SetActive(false);
            }

            private static string Amount(int amount, bool dormant)
            {
                return dormant && amount <= 0 ? "–" : amount.ToString();
            }

            private sealed class Cell
            {
                private readonly Text _source;
                private readonly Text _rate;
                private readonly Text _stage;
                private readonly Text _run;

                public Cell(RunOverlayView view, RectTransform parent, float top, float height, int size, FontStyle style)
                {
                    _source = view.Text(parent, size, style, TextAnchor.MiddleLeft, MenuKit.Ink, Side, top, RateLeft - 20f, height);
                    _rate = view.Text(parent, size, style, TextAnchor.MiddleLeft, MenuKit.Ink, Side + RateLeft, top, StageLeft - RateLeft - 20f, height);
                    _stage = view.Text(parent, size, style, TextAnchor.MiddleRight, MenuKit.Ink, Side + StageLeft, top, NumberWidth, height);
                    _run = view.Text(parent, size, style, TextAnchor.MiddleRight, MenuKit.Ink, Side + RunLeft, top, NumberWidth, height);
                }

                public void Set(string source, string rate, string stage, string run, Color tone)
                {
                    _source.text = source;
                    _rate.text = rate;
                    _stage.text = stage;
                    _run.text = run;
                    _source.color = tone;
                    _rate.color = tone;
                    _stage.color = tone;
                    _run.color = tone;
                }
            }
        }
    }
}
