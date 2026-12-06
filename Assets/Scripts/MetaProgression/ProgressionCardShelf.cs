using System;
using System.Collections.Generic;
using Heartforge.UI;
using Heartforge.UI.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.MetaProgression
{
    // Unlocks and Upgrades as a shelf of card faces (owner decision 2026-11-30), in the list's
    // place beside the details column. Cards are the reward screen's CardFace, built once per slot
    // and re-applied on every refresh; a row without a face is a full-width label line. Placement
    // comes from ProgressionShelfLayout, the same grid the controller moves the stick on.
    public sealed class ProgressionCardShelf
    {
        // The reward card's 360 x 440 proportions, at a size whose texts stay legible scaled down
        // to a fifth of the list area.
        private static readonly Vector2 FaceSize = new Vector2(260f, 318f);
        private const float Gap = 18f;
        // Room for the selected card's outline and grow (CardFaceView.SelectedScale) at the edges.
        private const float Inset = 12f;
        private const float LabelHeight = 46f;
        // The price chip and "need N more" hang under the card (CardFaceBuilder: down to -0.22 of
        // its height); the cell keeps that room so they never sit on the next line.
        private const float PriceReserve = 0.24f;
        private const string AlloyIconPath = "Assets/Art/Resources/resource_alloy_icon.png";

        private static Sprite _alloyIcon;
        private const int LabelFontSize = 24;

        private readonly ScrollRect _scroll;
        private readonly RectTransform _content;
        private readonly Font _font;
        private readonly List<RectTransform> _slots = new List<RectTransform>();
        private readonly List<CardFaceView> _faces = new List<CardFaceView>();
        private readonly List<Text> _labels = new List<Text>();
        private readonly List<RectTransform> _rowRects = new List<RectTransform>();

        public ProgressionCardShelf(RectTransform panel, Font font, Vector2 offsetMin, Vector2 offsetMax)
        {
            _font = font;
            var viewportObject = new GameObject("ShelfViewport", typeof(RectTransform), typeof(RectMask2D));
            viewportObject.transform.SetParent(panel, false);
            var viewport = (RectTransform)viewportObject.transform;
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = offsetMin;
            viewport.offsetMax = offsetMax;

            var contentObject = new GameObject("ShelfContent", typeof(RectTransform));
            contentObject.transform.SetParent(viewport, false);
            _content = (RectTransform)contentObject.transform;
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.anchoredPosition = Vector2.zero;
            _content.sizeDelta = Vector2.zero;

            _scroll = viewportObject.AddComponent<ScrollRect>();
            _scroll.content = _content;
            _scroll.viewport = viewport;
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            viewportObject.SetActive(false);
        }

        public ScrollRect Scroll => _scroll;

        public bool IsVisible => _scroll.gameObject.activeSelf;

        public void SetVisible(bool visible)
        {
            if (_scroll.gameObject.activeSelf != visible)
            {
                _scroll.gameObject.SetActive(visible);
            }
        }

        // labelColor: the list's colour for a label line by state, selected and owned.
        public void Refresh(IReadOnlyList<MetaProgressionRouteTargetController.DisplayRow> rows,
            Func<MetaProgressionRouteTargetController.RowState, bool, bool, Color> labelColor)
        {
            var isCard = new List<bool>(rows.Count);

            foreach (var row in rows)
            {
                isCard.Add(row.Card != null);
            }

            var cells = ProgressionShelfLayout.Layout(isCard, ProgressionShelfLayout.Columns);
            var width = _scroll.viewport.rect.width - Inset * 2f;
            var cellWidth = (width - (ProgressionShelfLayout.Columns - 1) * Gap) / ProgressionShelfLayout.Columns;
            var scale = cellWidth / FaceSize.x;
            var cellHeight = FaceSize.y * scale * (1f + PriceReserve);

            _rowRects.Clear();
            RectTransform selectedRect = null;
            var cardCount = 0;
            var labelCount = 0;
            var y = Inset;
            var line = -1;
            var lineHeight = 0f;

            for (var index = 0; index < rows.Count; index++)
            {
                var row = rows[index];
                var cell = cells[index];

                if (cell.Line != line)
                {
                    y += lineHeight;
                    line = cell.Line;
                    lineHeight = cell.IsCard ? cellHeight + Gap : LabelHeight;
                }

                RectTransform rect;

                if (cell.IsCard)
                {
                    rect = EnsureSlot(cardCount, scale);
                    Place(rect, new Vector2(Inset + cell.Column * (cellWidth + Gap), -y), new Vector2(cellWidth, cellHeight));
                    var dimmed = row.State != MetaProgressionRouteTargetController.RowState.Available
                        && row.State != MetaProgressionRouteTargetController.RowState.Action;
                    _faces[cardCount].Apply(row.Card, row.IsSelected, dimmed);
                    cardCount++;
                }
                else
                {
                    var label = EnsureLabel(labelCount++);
                    rect = label.rectTransform;
                    Place(rect, new Vector2(Inset, -y), new Vector2(width, LabelHeight));
                    var color = labelColor(row.State, row.IsSelected, row.IsUnlocked);
                    label.color = color;
                    label.text = (row.IsSelected ? "> " : string.Empty) + row.Label;
                    var status = label.transform.GetChild(0).GetComponent<Text>();
                    status.color = color;
                    status.text = row.StatusLabel;
                }

                _rowRects.Add(rect);

                if (row.IsSelected)
                {
                    selectedRect = rect;
                }
            }

            y += lineHeight;

            for (var index = cardCount; index < _slots.Count; index++)
            {
                _slots[index].gameObject.SetActive(false);
            }

            for (var index = labelCount; index < _labels.Count; index++)
            {
                _labels[index].gameObject.SetActive(false);
            }

            _content.sizeDelta = new Vector2(0f, y + Inset);

            if (selectedRect != null)
            {
                UIScrollUtility.ScrollToShow(_scroll, selectedRect);
            }
        }

        // The row under the pointer, among the cards and lines inside the viewport.
        public int HitRow(Vector2 screenPoint)
        {
            if (!IsVisible || !RectTransformUtility.RectangleContainsScreenPoint(_scroll.viewport, screenPoint, null))
            {
                return -1;
            }

            for (var index = 0; index < _rowRects.Count; index++)
            {
                if (RectTransformUtility.RectangleContainsScreenPoint(_rowRects[index], screenPoint, null))
                {
                    return index;
                }
            }

            return -1;
        }

        // A slot is the cell (hit area, scroll target); its Face child is the card at FaceSize,
        // scaled into the cell so the card's own proportions and text sizes hold.
        private RectTransform EnsureSlot(int index, float scale)
        {
            while (_slots.Count <= index)
            {
                var slotObject = new GameObject("ShelfSlot" + _slots.Count, typeof(RectTransform));
                slotObject.transform.SetParent(_content, false);
                var faceObject = new GameObject("Face", typeof(RectTransform));
                faceObject.transform.SetParent(slotObject.transform, false);
                var faceRect = (RectTransform)faceObject.transform;
                faceRect.anchorMin = faceRect.anchorMax = faceRect.pivot = new Vector2(0.5f, 1f);
                faceRect.sizeDelta = FaceSize;
                _slots.Add((RectTransform)slotObject.transform);
                var face = CardFaceView.Ensure(faceRect);
                face.IdleGlow = false;
                face.PriceIconOverride = _alloyIcon != null ? _alloyIcon : _alloyIcon = Heartforge.Gameplay.Shared.DebugSpriteFactory.LoadProjectSprite(AlloyIconPath);
                _faces.Add(face);
            }

            var slot = _slots[index];
            slot.gameObject.SetActive(true);
            slot.GetChild(0).localScale = Vector3.one * scale;
            return slot;
        }

        private Text EnsureLabel(int index)
        {
            while (_labels.Count <= index)
            {
                var label = ProceduralUIBuilder.CreateText("ShelfLabel" + _labels.Count, _content, LabelFontSize, FontStyle.Normal, TextAnchor.MiddleLeft, Color.white, _font);
                label.supportRichText = true;
                var status = ProceduralUIBuilder.CreateText("Status", label.rectTransform, LabelFontSize - 2, FontStyle.Bold, TextAnchor.MiddleRight, Color.white, _font);
                var statusRect = status.rectTransform;
                statusRect.anchorMin = Vector2.zero;
                statusRect.anchorMax = Vector2.one;
                statusRect.offsetMin = Vector2.zero;
                statusRect.offsetMax = Vector2.zero;
                _labels.Add(label);
            }

            _labels[index].gameObject.SetActive(true);
            return _labels[index];
        }

        private static void Place(RectTransform rect, Vector2 topLeft, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = topLeft;
            rect.sizeDelta = size;
        }
    }
}
