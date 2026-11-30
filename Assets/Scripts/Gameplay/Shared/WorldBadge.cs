using Heartforge.UI;
using Heartforge.UI.Cards;
using UnityEngine;

namespace Heartforge.Gameplay.Shared
{
    // A small labelled pill in the world: a tower's level, a slot's trait, what is still to come out
    // of a gate (TOWERS_AND_MAP_2026-10-22, P1/P3/P5). A dark plate with a coloured outline and one
    // TextMesh line, sized to its text. Not a child of what it labels: towers rotate to aim.
    public sealed class WorldBadge
    {
        // Plate is a 9-sliced UI sprite with 22 px corners at 100 px per unit; drawn at half scale the
        // corners are 0.11 units, which a 0.3-unit pill can hold.
        private const float PlateScale = 0.5f;
        private const float PaddingX = 0.14f;
        private const int SortingOrder = 40;

        private readonly GameObject _root;
        private readonly SpriteRenderer _plate;
        private readonly SpriteRenderer _outline;
        private readonly TextMesh _text;
        private readonly MeshRenderer _textRenderer;
        private readonly float _height;
        private string _shown;

        public WorldBadge(Transform parent, string name, float height = 0.32f, float characterSize = 0.036f)
        {
            _height = height;
            _root = new GameObject(name);
            _root.transform.SetParent(parent, false);

            _plate = CreatePlate("Plate", CardFaceSprites.Plate, SortingOrder);
            _outline = CreatePlate("Outline", CardFaceSprites.Outline, SortingOrder + 1);

            var textObject = new GameObject("Text");
            textObject.transform.SetParent(_root.transform, false);
            _text = textObject.AddComponent<TextMesh>();
            _text.fontSize = 48;
            _text.characterSize = characterSize;
            _text.anchor = TextAnchor.MiddleCenter;
            _text.alignment = TextAlignment.Center;
            _text.fontStyle = FontStyle.Bold;
            _textRenderer = textObject.GetComponent<MeshRenderer>();

            // A TextMesh made in code has no font and no material and would draw nothing.
            var font = UIFontResolver.Resolve();

            if (font != null)
            {
                _text.font = font;
                _textRenderer.sharedMaterial = font.material;
            }

            _textRenderer.sortingOrder = SortingOrder + 2;
        }

        public GameObject Root => _root;

        public Vector2 Size => _plate.size * PlateScale;

        public Vector3 Position
        {
            get => _root.transform.position;
            set => _root.transform.position = value;
        }

        public void Show(Vector3 position, string label, Color tone)
        {
            _root.transform.position = position;
            _root.SetActive(true);
            _text.color = Color.white;
            _outline.color = tone;
            _plate.color = new Color(0.03f, 0.05f, 0.08f, 0.86f);

            if (label == _shown)
            {
                return;
            }

            _shown = label;
            _text.text = label;
            var width = _textRenderer.bounds.size.x + PaddingX * 2f;
            var size = new Vector2(Mathf.Max(width, _height), _height) / PlateScale;
            _plate.size = size;
            _outline.size = size;
        }

        public void Hide()
        {
            _root.SetActive(false);
        }

        public void Destroy()
        {
            if (_root != null)
            {
                _root.SetActive(false);
                Object.Destroy(_root);
            }
        }

        private SpriteRenderer CreatePlate(string name, Sprite sprite, int order)
        {
            var plateObject = new GameObject(name);
            plateObject.transform.SetParent(_root.transform, false);
            plateObject.transform.localScale = Vector3.one * PlateScale;
            var renderer = plateObject.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.drawMode = SpriteDrawMode.Sliced;
            renderer.sortingOrder = order;
            return renderer;
        }
    }
}
