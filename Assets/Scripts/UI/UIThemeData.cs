using Heartforge.Audio;
using Heartforge.Gameplay.Cards;
using UnityEngine;

namespace Heartforge.UI
{
    [CreateAssetMenu(menuName = "Heartforge/UI/UI Theme Data", fileName = "UIThemeData")]
    public sealed class UIThemeData : ScriptableObject
    {
        [SerializeField] private Font _font;
        [SerializeField] private Color _primaryTextColor = Color.white;
        [SerializeField] private Color _secondaryTextColor = new Color(0.82f, 0.9f, 1f, 1f);
        [SerializeField] private Color _accentColor = new Color(1f, 0.82f, 0.32f, 1f);
        [SerializeField] private Sprite _panelFrameSprite;

        // REWARD_SHOP_READABILITY_2026-10-19, P1-1: one rarity colour language on every card surface
        // - grey, blue, violet, amber-gold, the order players know, and amber is already this game's
        // "valuable" colour (the Core). Read by the card face, the price chip, the loadout slots and
        // Records through CardRarityPalette.
        [Header("Rarity")]
        [SerializeField] private Color _commonColor = new Color(0.69f, 0.722f, 0.761f, 1f);
        [SerializeField] private Color _rareColor = new Color(0.31f, 0.639f, 1f, 1f);
        [SerializeField] private Color _epicColor = new Color(0.69f, 0.424f, 1f, 1f);
        [SerializeField] private Color _legendaryColor = new Color(1f, 0.702f, 0.278f, 1f);

        // A Rare-or-better card lands with a sting, a Legendary with a longer chime (P5-1). Both play
        // a synthesized tone until the recorded cue (Audio 30 / 31) is added to the asset.
        [SerializeField] private AudioCueData _cardRevealRareCue;
        [SerializeField] private AudioCueData _cardRevealLegendaryCue;

        // PLAYTEST_2026-12-17 T6: the last five seconds of a timed choice tick (the menu's navigate
        // click); the final second is higher and louder.
        [SerializeField] private AudioCueData _choiceTickCue;
        [SerializeField] private AudioCueData _choiceTickLastCue;

        public Font Font => _font;

        public Color PrimaryTextColor => _primaryTextColor;

        public Color SecondaryTextColor => _secondaryTextColor;

        public Color AccentColor => _accentColor;

        public Sprite PanelFrameSprite => _panelFrameSprite;

        public AudioCueData CardRevealRareCue => _cardRevealRareCue;

        public AudioCueData CardRevealLegendaryCue => _cardRevealLegendaryCue;

        public AudioCueData ChoiceTickCue => _choiceTickCue;

        public AudioCueData ChoiceTickLastCue => _choiceTickLastCue;

        public Color RarityColor(CardRarity rarity)
        {
            switch (rarity)
            {
                case CardRarity.Rare:
                    return _rareColor;
                case CardRarity.Epic:
                    return _epicColor;
                case CardRarity.Legendary:
                    return _legendaryColor;
                default:
                    return _commonColor;
            }
        }
    }
}
