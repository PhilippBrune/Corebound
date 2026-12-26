using System;
using Heartforge.Gameplay.Cards;
using Heartforge.UI.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.UI.MainMenu
{
    // Records > Cards (0.4.4 G11): the selected card at full size over the grid, the reward screen's own face with
    // its texts beside it. A card not found yet is the grid's blurred card enlarged, with how to find it.
    internal sealed class RecordsCardOverlay
    {
        private static readonly Vector2 FaceSize = new Vector2(360f, 440f);
        private const float FaceScale = 1.3f;
        // The grid's cell, so the blurred card is the same picture three times as large.
        private static readonly Vector2 BlurSize = new Vector2(116f, 142f);
        private const float CardLeft = 330f;
        private const float CardTop = 215f;
        private const float TextLeft = 890f;
        private const float TextWidth = 600f;
        private const float ArrowSize = 90f;

        private readonly RectTransform _root;
        private readonly RectTransform _slot;
        private readonly Text _title;
        private readonly Text _facts;
        private readonly Text _body;
        private readonly Text _previous;
        private readonly Text _next;
        private readonly Action<RectTransform, RecordsCardEntry, Vector2> _buildBlurred;
        private CardFaceView _face;
        private RectTransform _blurred;
        private CardData _blurredCard;

        public RecordsCardOverlay(RectTransform parent, Action<RectTransform, RecordsCardEntry, Vector2> buildBlurred)
        {
            _buildBlurred = buildBlurred;
            var font = ProceduralUIBuilder.ResolveFont();
            _root = MenuKit.AddGroup(parent, "CardOverlay");

            // Inside the panel's frame; the footer below stays readable.
            var plate = MenuKit.AddImage(_root, CardFaceSprites.Plate, MenuKit.PlateColor);
            MenuKit.Stretch(plate.rectTransform);
            plate.rectTransform.offsetMin = new Vector2(150f, 150f);
            plate.rectTransform.offsetMax = new Vector2(-150f, -100f);

            _slot = MenuKit.AddGroup(_root, "CardSlot");
            MenuKit.Place(_slot, CardLeft, CardTop, FaceSize.x, FaceSize.y);
            _slot.localScale = Vector3.one * FaceScale;

            _title = MenuKit.AddText(_root, font, 38, FontStyle.Bold, TextAnchor.LowerLeft, MenuKit.Accent, TextLeft, CardTop, TextWidth, 96f);
            _title.horizontalOverflow = HorizontalWrapMode.Wrap;
            _facts = MenuKit.AddText(_root, font, 23, FontStyle.Normal, TextAnchor.UpperLeft, MenuKit.Secondary, TextLeft, CardTop + 112f, TextWidth, 110f);
            _facts.horizontalOverflow = HorizontalWrapMode.Wrap;
            _facts.lineSpacing = 1.2f;
            _body = MenuKit.AddText(_root, font, 24, FontStyle.Normal, TextAnchor.UpperLeft, MenuKit.Ink, TextLeft, CardTop + 236f, TextWidth, 330f);
            _body.horizontalOverflow = HorizontalWrapMode.Wrap;
            _body.lineSpacing = 1.15f;

            _previous = MenuKit.AddText(_root, font, 44, FontStyle.Bold, TextAnchor.MiddleCenter, MenuKit.Accent, 190f, CardTop + 240f, ArrowSize, ArrowSize);
            _previous.text = "◄";
            _next = MenuKit.AddText(_root, font, 44, FontStyle.Bold, TextAnchor.MiddleCenter, MenuKit.Accent, 1520f, CardTop + 240f, ArrowSize, ArrowSize);
            _next.text = "►";
            _root.gameObject.SetActive(false);
        }

        public bool IsVisible => _root.gameObject.activeInHierarchy;

        public void Show(IRecordsViewSource source)
        {
            var visible = source.RecordsCardOpen;
            _root.gameObject.SetActive(visible);

            if (!visible)
            {
                return;
            }

            _root.SetAsLastSibling();
            var index = source.RecordsSelectedCard;
            var entry = source.RecordsShownCards[index];
            var card = entry.Card;
            _previous.gameObject.SetActive(index > 0);
            _next.gameObject.SetActive(index < source.RecordsShownCards.Count - 1);
            _facts.text = CardFacePresentation.RarityLabel(card.Rarity) + Tags(card);

            if (entry.Collected)
            {
                ShowFace(card);
                _title.text = card.DisplayName;
                _facts.text += "\n" + source.DescribeFoundCard(card);
                return;
            }

            _title.text = "???";
            _body.text = source.DescribeMissingCard(card);
            ShowBlurred(entry);
        }

        public void HandleClick(IRecordsViewSource source, Vector2 pointer)
        {
            if (MenuKit.Contains(_previous.rectTransform, pointer))
            {
                source.TryStepRecordsCard(-1);
            }
            else if (MenuKit.Contains(_next.rectTransform, pointer))
            {
                source.TryStepRecordsCard(1);
            }
            else if (!MenuKit.Contains(_slot, pointer))
            {
                source.TryCloseRecordsCard();
            }
        }

        private void ShowFace(CardData card)
        {
            var model = CardFacePresentation.Build(card, card.Rarity, CardFaceContext.Empty).WithoutOffer();
            _face = _face != null ? _face : CardFaceView.Ensure(_slot);
            _face.gameObject.SetActive(true);
            _face.Apply(model, false, false);
            _body.text = CardFacePresentation.FooterText(model);

            if (_blurred != null)
            {
                _blurred.gameObject.SetActive(false);
            }
        }

        private void ShowBlurred(RecordsCardEntry entry)
        {
            if (_face != null)
            {
                _face.gameObject.SetActive(false);
            }

            if (_blurred == null || _blurredCard != entry.Card)
            {
                if (_blurred != null)
                {
                    _blurred.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(_blurred.gameObject);
                }

                _blurredCard = entry.Card;
                _blurred = MenuKit.AddGroup(_slot, "Blurred");
                MenuKit.Place(_blurred, 0f, 0f, BlurSize.x, BlurSize.y);
                _blurred.localScale = Vector3.one * (FaceSize.y / BlurSize.y);
                // The blurred card is half transparent; without a backing the grid behind showed through.
                MenuKit.Stretch(MenuKit.AddImage(_blurred, null, new Color(0.055f, 0.075f, 0.115f, 1f)).rectTransform);
                _buildBlurred(_blurred, entry, BlurSize);

                // At this size the blurred name can be read.
                foreach (var label in _blurred.GetComponentsInChildren<Text>(true))
                {
                    label.enabled = false;
                }
            }

            _blurred.gameObject.SetActive(true);
        }

        private static string Tags(CardData card)
        {
            var text = string.Empty;

            for (var index = 0; card.Tags != null && index < card.Tags.Length; index++)
            {
                text += "   ·   " + CardFacePresentation.TagLabel(card.Tags[index], card.IsWeaponCard);
            }

            return text;
        }
    }
}
