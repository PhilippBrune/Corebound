using System.Collections;
using Heartforge.Audio;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Shared;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.UI.Cards
{
    // One card face, the same on the reward screen and in the shop (REWARD_SHOP_READABILITY_2026-10-19,
    // P4-1: "one card face for both screens"). It is the CardFace prefab placed in every slot of
    // RewardCanvas.unity and ShopCanvas.unity, so its layout is edited in one file; the presenters
    // only hand it a CardFaceModel. A slot without one (a scene not updated yet, the procedural
    // fallback panel) gets the same hierarchy from CardFaceBuilder at runtime.
    //
    // Everything moving here runs on unscaled time: neither screen changes Time.timeScale today,
    // and a reveal must not freeze if one ever does.
    public sealed class CardFaceView : MonoBehaviour
    {
        public const string ObjectName = "CardFace";
        private const string TowerUpgradeIconPath = "Assets/Art/UI/HUD/shop_tower_upgrade_icon.png";
        private const string RevealFlashPath = "Assets/Art/Combat/VFX/vfx_card_reveal_flash.png";

        private const float SelectedScale = 1.045f;
        private const float RevealSeconds = 0.24f;
        private const float RevealFlashSeconds = 0.5f;
        private const float ShimmerPeriodSeconds = 3.4f;
        private const float ShakeSeconds = 0.32f;
        private const float ShakeAmplitude = 9f;

        private static readonly Color Ink = new Color(0.16f, 0.13f, 0.1f, 1f);
        private static readonly Color SoftInk = new Color(0.3f, 0.25f, 0.2f, 1f);
        private static readonly Color GainColor = new Color(0.12f, 0.48f, 0.2f, 1f);
        private static readonly Color CostColor = new Color(0.72f, 0.17f, 0.11f, 1f);
        private static readonly Color TitleColor = new Color(0.98f, 0.96f, 0.9f, 1f);
        private static readonly Color DarkLabel = new Color(0.08f, 0.1f, 0.14f, 1f);
        private static readonly Color NewBadge = new Color(0.4f, 0.86f, 0.76f, 1f);
        private static readonly Color StackBadge = new Color(1f, 0.82f, 0.5f, 1f);
        private static readonly Color SetBadge = new Color(1f, 0.66f, 0.22f, 1f);
        private static readonly Color ReplacesBadge = new Color(0.86f, 0.3f, 0.24f, 1f);
        private static readonly Color OwnedBadge = new Color(0.42f, 0.86f, 0.5f, 1f);
        private static readonly Color LockedBadge = new Color(0.36f, 0.38f, 0.44f, 1f);
        private static readonly Color ChipLit = new Color(1f, 0.86f, 0.58f, 0.97f);
        private static readonly Color ChipUnlit = new Color(0.86f, 0.83f, 0.77f, 0.6f);
        private static readonly Color PriceFill = new Color(0.07f, 0.09f, 0.13f, 0.94f);
        private static readonly Color Affordable = new Color(0.42f, 0.88f, 0.48f, 1f);
        private static readonly Color Unaffordable = new Color(1f, 0.42f, 0.36f, 1f);
        private static readonly Color DimmedFrame = new Color(0.56f, 0.56f, 0.6f, 1f);

        [SerializeField] private CanvasGroup _group;
        [SerializeField] private RectTransform _body;
        [SerializeField] private Image _glow;
        [SerializeField] private Image _outline;
        [SerializeField] private Image _frame;
        [SerializeField] private RectTransform _shimmerMask;
        [SerializeField] private Image _shimmer;
        [SerializeField] private Text _title;
        [SerializeField] private Image _ribbon;
        [SerializeField] private Text _ribbonText;
        [SerializeField] private Image _badge;
        [SerializeField] private Text _badgeText;
        [SerializeField] private Image _firstFind;
        [SerializeField] private Text _firstFindText;
        [SerializeField] private Image _heroIcon;
        [SerializeField] private Text _heroValue;
        [SerializeField] private Text _heroLabel;
        [SerializeField] private Image _bigIcon;
        [SerializeField] private RectTransform[] _lineRows;
        [SerializeField] private Image[] _lineIcons;
        [SerializeField] private Text[] _lineLabels;
        [SerializeField] private Text[] _lineValues;
        [SerializeField] private Text _prose;
        [SerializeField] private Image[] _chips;
        [SerializeField] private Image[] _chipIcons;
        [SerializeField] private Text[] _chipLabels;
        [SerializeField] private Image _flash;
        [SerializeField] private RectTransform _price;
        [SerializeField] private Image _priceBorder;
        [SerializeField] private Image _priceFill;
        [SerializeField] private Image _priceIcon;
        [SerializeField] private Text _priceText;
        [SerializeField] private Text _needMore;

        private static Sprite _towerUpgradeIcon;
        private static Sprite _revealFlash;
        private static Heartforge.Settings.SettingsManager _settings;
        private static float _nextSettingsSearch;

        private CardFaceModel _model;
        private bool _selected;
        private bool _dimmed;
        private float _revealScale = 1f;
        private Vector2 _priceRestPosition;
        private Coroutine _reveal;
        private Coroutine _shake;

        public CardFaceModel Model => _model;

        // The Progression shelf (2026-11-30) packs many cards close together: there only the
        // selected card glows, or the halos merge into one coloured sheet.
        public bool IdleGlow { get; set; } = true;

        // The price chip's currency icon when it is not Scrap (the shelf prices in Alloy).
        public Sprite PriceIconOverride { get; set; }

        // Finds the slot's CardFace, or builds one if the scene does not carry it yet.
        public static CardFaceView Ensure(RectTransform slot)
        {
            if (slot == null)
            {
                return null;
            }

            var existing = slot.Find(ObjectName);
            var view = existing != null ? existing.GetComponent<CardFaceView>() : null;

            if (view != null || !Application.isPlaying)
            {
                return view;
            }

            return CardFaceBuilder.Build(slot, UIFontResolver.Resolve());
        }

        internal void Bind(CardFaceBuilder.Parts parts)
        {
            _group = parts.Group;
            _body = parts.Body;
            _glow = parts.Glow;
            _outline = parts.Outline;
            _frame = parts.Frame;
            _shimmerMask = parts.ShimmerMask;
            _shimmer = parts.Shimmer;
            _title = parts.Title;
            _ribbon = parts.Ribbon;
            _ribbonText = parts.RibbonText;
            _badge = parts.Badge;
            _badgeText = parts.BadgeText;
            _firstFind = parts.FirstFind;
            _firstFindText = parts.FirstFindText;
            _heroIcon = parts.HeroIcon;
            _heroValue = parts.HeroValue;
            _heroLabel = parts.HeroLabel;
            _bigIcon = parts.BigIcon;
            _lineRows = parts.LineRows;
            _lineIcons = parts.LineIcons;
            _lineLabels = parts.LineLabels;
            _lineValues = parts.LineValues;
            _prose = parts.Prose;
            _chips = parts.Chips;
            _chipIcons = parts.ChipIcons;
            _chipLabels = parts.ChipLabels;
            _flash = parts.Flash;
            _price = parts.Price;
            _priceBorder = parts.PriceBorder;
            _priceFill = parts.PriceFill;
            _priceIcon = parts.PriceIcon;
            _priceText = parts.PriceText;
            _needMore = parts.NeedMore;

            // A face built at runtime ran Awake before it had its parts.
            _priceRestPosition = _price.anchoredPosition;
        }

        private void Awake()
        {
            if (_price != null)
            {
                _priceRestPosition = _price.anchoredPosition;
            }
        }

        // selected: the slot the cursor or the stick is on. dimmed: a shop offer the wallet cannot pay.
        public void Apply(CardFaceModel model, bool selected, bool dimmed)
        {
            _model = model;
            _selected = selected;
            _dimmed = dimmed;

            if (model == null)
            {
                return;
            }

            AssignSprites();
            var rarityColor = CardRarityPalette.Resolve(model.Rarity);
            _frame.sprite = CardFrameArt.Load(model.Rarity);
            _frame.color = dimmed ? DimmedFrame : Color.white;
            // A soft halo, not a slab: grey Common glows least, the selected card most.
            var glow = selected ? (dimmed ? 0.12f : 0.78f) : IdleGlow ? (dimmed ? 0.12f : 0.36f) : 0f;
            _glow.color = WithAlpha(rarityColor, model.Rarity == CardRarity.Common && !selected ? glow * 0.4f : glow);
            _outline.gameObject.SetActive(selected);
            _outline.color = rarityColor;
            // Mid-reveal the reveal owns the alpha; a selection change must not pop the card in.
            if (_reveal == null)
            {
                _group.alpha = dimmed ? 0.82f : 1f;
            }

            _title.text = model.Title;
            _ribbon.color = rarityColor;
            _ribbonText.text = model.RarityLabel.ToUpperInvariant();
            _ribbonText.color = model.Rarity == CardRarity.Rare || model.Rarity == CardRarity.Epic ? Color.white : DarkLabel;

            ApplyBadge(model.Badge);
            ApplyFirstFind(model.FirstFind);
            ApplyHero(model);
            ApplyLines(model);
            ApplyChips(model);
            ApplyPrice(model.Price);
            _shimmerMask.gameObject.SetActive(model.Rarity >= CardRarity.Epic && !dimmed);
            ApplyScale();
        }

        // Cards land left to right; a Rare-or-better card holds a beat longer and flashes, a
        // Legendary rings (suggestion 3). Called once per opening, not per selection change.
        public void PlayReveal(float delay)
        {
            if (!isActiveAndEnabled || _model == null)
            {
                return;
            }

            if (_reveal != null)
            {
                StopCoroutine(_reveal);
            }

            _reveal = StartCoroutine(Reveal(delay, _model.Rarity));
        }

        // A refused purchase shakes the price, so "not enough Scrap" is felt, not only read.
        public void ShakePrice()
        {
            if (!isActiveAndEnabled || _price == null || !_price.gameObject.activeSelf)
            {
                return;
            }

            if (_shake != null)
            {
                StopCoroutine(_shake);
            }

            _shake = StartCoroutine(Shake());
        }

        public static float RevealDelay(int slotIndex, CardRarity rarity)
        {
            return slotIndex * 0.12f + (rarity >= CardRarity.Rare ? 0.12f : 0f) + (rarity == CardRarity.Legendary ? 0.18f : 0f);
        }

        private void OnDisable()
        {
            _reveal = null;
            _shake = null;
            _revealScale = 1f;

            if (_group != null)
            {
                _group.alpha = _dimmed ? 0.82f : 1f;
            }

            if (_price != null)
            {
                _price.anchoredPosition = _priceRestPosition;
            }
        }

        private void Update()
        {
            if (_model == null || _shimmerMask == null || !_shimmerMask.gameObject.activeSelf)
            {
                return;
            }

            // A slow band across Epic and Legendary faces, scaled by Effects Intensity.
            var slotOffset = transform.parent != null ? transform.parent.GetSiblingIndex() * 0.21f : 0f;
            var phase = Mathf.Repeat(Time.unscaledTime / ShimmerPeriodSeconds + slotOffset, 1f);
            var band = _shimmer.rectTransform;
            band.anchorMin = new Vector2(Mathf.Lerp(-0.45f, 1.15f, phase), -0.2f);
            band.anchorMax = new Vector2(band.anchorMin.x + 0.3f, 1.2f);
            var strength = (_model.Rarity == CardRarity.Legendary ? 0.3f : 0.2f) * EffectsIntensity();
            _shimmer.color = WithAlpha(CardRarityPalette.Resolve(_model.Rarity), strength * Mathf.Sin(phase * Mathf.PI));
        }

        private IEnumerator Reveal(float delay, CardRarity rarity)
        {
            _group.alpha = 0f;
            _revealScale = 0.9f;
            ApplyScale();
            var waited = 0f;

            while (waited < delay)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            PlayRevealCue(rarity);
            var intensity = EffectsIntensity();
            var showFlash = rarity >= CardRarity.Rare && _flash.sprite != null;
            _flash.gameObject.SetActive(showFlash);
            var elapsed = 0f;
            var targetAlpha = _dimmed ? 0.82f : 1f;

            while (elapsed < RevealFlashSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                var t = Mathf.Clamp01(elapsed / RevealSeconds);
                _group.alpha = targetAlpha * t;
                _revealScale = Mathf.Lerp(0.9f, 1f, 1f - (1f - t) * (1f - t));
                ApplyScale();

                if (showFlash)
                {
                    var flash = 1f - Mathf.Clamp01(elapsed / RevealFlashSeconds);
                    _flash.color = WithAlpha(rarity == CardRarity.Legendary ? Color.white : CardRarityPalette.Resolve(rarity), flash * intensity);
                }

                yield return null;
            }

            _group.alpha = targetAlpha;
            _revealScale = 1f;
            ApplyScale();
            _flash.gameObject.SetActive(false);
            _reveal = null;
        }

        private IEnumerator Shake()
        {
            var elapsed = 0f;

            while (elapsed < ShakeSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                var falloff = 1f - elapsed / ShakeSeconds;
                _price.anchoredPosition = _priceRestPosition + new Vector2(Mathf.Sin(elapsed * 70f) * ShakeAmplitude * falloff, 0f);
                yield return null;
            }

            _price.anchoredPosition = _priceRestPosition;
            _shake = null;
        }

        private static void PlayRevealCue(CardRarity rarity)
        {
            var theme = UIManager.Instance != null ? UIManager.Instance.DefaultTheme : null;

            if (theme == null || rarity < CardRarity.Rare)
            {
                return;
            }

            var cue = rarity == CardRarity.Legendary && theme.CardRevealLegendaryCue != null ? theme.CardRevealLegendaryCue : theme.CardRevealRareCue;
            var now = Time.unscaledTime;

            if (StacksOnLastReveal(cue, now, _lastRevealCue, _lastRevealTime))
            {
                Debug.Log("[Cards] reveal cue skipped: " + (cue != null ? cue.name : "none") + " already rang this moment");
                return;
            }

            _lastRevealCue = cue;
            _lastRevealTime = now;
            AudioManager.PlayCueStatic(cue);
        }

        // Co-op bands reveal the same slot with the same delay, so up to three identical cues fired in one
        // frame (PLAYTEST_2026-12-09 R2). Solo's same-cue reveals are 0.12 s apart by RevealDelay, so a
        // window well under that only ever catches the simultaneous ones.
        private const float RevealCueStackSeconds = 0.05f;
        private static object _lastRevealCue;
        private static float _lastRevealTime;

        // A negative gap is a new Play session (unscaledTime restarts while statics may survive).
        public static bool StacksOnLastReveal(object cue, float now, object lastCue, float lastTime)
        {
            var gap = now - lastTime;
            return cue != null && ReferenceEquals(cue, lastCue) && gap >= 0f && gap < RevealCueStackSeconds;
        }

        private void ApplyScale()
        {
            if (_body != null)
            {
                _body.localScale = Vector3.one * (_revealScale * (_selected && !_dimmed ? SelectedScale : 1f));
            }
        }

        private static readonly Color FirstFindPlate = new Color(1f, 0.8f, 0.32f, 1f);

        private void ApplyFirstFind(bool show)
        {
            if (_firstFind == null && show)
            {
                CardFaceBuilder.AddFirstFind(_body, _badgeText.font, out _firstFind, out _firstFindText);
            }

            if (_firstFind == null)
            {
                return;
            }

            _firstFind.gameObject.SetActive(show);
            AssignIfMissing(_firstFind, CardFaceSprites.Plate);
            _firstFind.color = FirstFindPlate;
            _firstFindText.color = DarkLabel;
            _firstFindText.text = LocalizationService.Resolve("FIRST FIND", "ERSTFUND");
        }

        private void ApplyBadge(CardFaceBadge badge)
        {
            var show = badge.Kind != CardFaceBadgeKind.None;
            _badge.gameObject.SetActive(show);

            if (!show)
            {
                return;
            }

            _badgeText.text = badge.Text;

            switch (badge.Kind)
            {
                case CardFaceBadgeKind.New:
                    _badge.color = NewBadge;
                    _badgeText.color = DarkLabel;
                    break;
                case CardFaceBadgeKind.Set:
                    _badge.color = SetBadge;
                    _badgeText.color = DarkLabel;
                    break;
                case CardFaceBadgeKind.Replaces:
                    _badge.color = ReplacesBadge;
                    _badgeText.color = Color.white;
                    break;
                case CardFaceBadgeKind.Owned:
                    _badge.color = OwnedBadge;
                    _badgeText.color = DarkLabel;
                    break;
                case CardFaceBadgeKind.Locked:
                    _badge.color = LockedBadge;
                    _badgeText.color = Color.white;
                    break;
                default:
                    _badge.color = StackBadge;
                    _badgeText.color = DarkLabel;
                    break;
            }
        }

        private void ApplyHero(CardFaceModel model)
        {
            var isStat = model.HeroKind == CardFaceHeroKind.Stat || model.HeroKind == CardFaceHeroKind.Text;
            _heroIcon.gameObject.SetActive(isStat);
            _heroValue.gameObject.SetActive(isStat);
            _heroLabel.gameObject.SetActive(model.HeroKind == CardFaceHeroKind.Stat);

            if (isStat)
            {
                _heroIcon.sprite = CardStatIconAtlas.Resolve(model.Hero.Stat);
                _heroIcon.enabled = _heroIcon.sprite != null;
                // A mechanic with no number ("fires a full ring") puts its words where the number goes.
                _heroValue.text = model.HeroKind == CardFaceHeroKind.Stat ? model.Hero.Value : Capitalize(model.Hero.Label);
                _heroValue.resizeTextMaxSize = model.HeroKind == CardFaceHeroKind.Stat ? 52 : 24;
                _heroValue.color = Ink;
                _heroLabel.text = model.Hero.Label;
            }

            var big = model.HeroKind == CardFaceHeroKind.Weapon
                ? (model.Weapon != null && model.Weapon.Presentation != null ? model.Weapon.Presentation.ResolveIconSprite() : null)
                : model.HeroKind == CardFaceHeroKind.TowerUpgrade ? TowerUpgradeIcon : null;
            _bigIcon.sprite = big;
            _bigIcon.gameObject.SetActive(big != null);
        }

        private void ApplyLines(CardFaceModel model)
        {
            for (var index = 0; index < _lineRows.Length; index++)
            {
                var show = index < model.Lines.Count;
                _lineRows[index].gameObject.SetActive(show);

                if (!show)
                {
                    continue;
                }

                var line = model.Lines[index];
                _lineIcons[index].sprite = CardStatIconAtlas.Resolve(line.Stat);
                _lineIcons[index].enabled = _lineIcons[index].sprite != null;
                _lineLabels[index].text = Capitalize(line.Label);
                _lineValues[index].text = line.Value;
                _lineValues[index].color = line.Polarity == CardEffectPolarity.Gain ? GainColor : line.Polarity == CardEffectPolarity.Cost ? CostColor : SoftInk;
            }

            // A face with no effect lines (a tower upgrade) carries its prose instead.
            var showProse = model.Lines.Count == 0 && !string.IsNullOrWhiteSpace(model.Prose);
            _prose.gameObject.SetActive(showProse);
            _prose.text = showProse ? model.Prose : string.Empty;
        }

        private void ApplyChips(CardFaceModel model)
        {
            for (var index = 0; index < _chips.Length; index++)
            {
                var show = index < model.Chips.Count;
                _chips[index].gameObject.SetActive(show);

                if (!show)
                {
                    continue;
                }

                var chip = model.Chips[index];
                _chips[index].color = chip.IsLit ? ChipLit : ChipUnlit;
                _chipIcons[index].sprite = CardTagIconAtlas.ResolveIcon(chip.Tag);
                _chipIcons[index].enabled = _chipIcons[index].sprite != null;
                _chipLabels[index].text = chip.Label;
                _chipLabels[index].color = chip.IsLit ? Ink : SoftInk;
            }
        }

        private void ApplyPrice(CardFacePrice price)
        {
            _price.gameObject.SetActive(price.HasPrice);
            _needMore.gameObject.SetActive(price.HasPrice && !price.IsAffordable);

            if (!price.HasPrice)
            {
                return;
            }

            var tone = price.IsAffordable ? Affordable : Unaffordable;
            _priceBorder.color = tone;
            _priceFill.color = PriceFill;
            _priceIcon.sprite = PriceIconOverride != null ? PriceIconOverride : CardStatIconAtlas.CurrencyIcon;
            _priceIcon.enabled = _priceIcon.sprite != null;
            _priceText.text = price.Cost.ToString();
            _priceText.color = tone;
            _needMore.text = LocalizationService.Resolve("need " + price.Missing + " more", "fehlen noch " + price.Missing);
            _needMore.color = tone;
        }

        // Runtime-made sprites are assigned here, never saved into the prefab or a scene.
        private void AssignSprites()
        {
            AssignIfMissing(_glow, CardFaceSprites.Glow);
            AssignIfMissing(_outline, CardFaceSprites.Outline);
            AssignIfMissing(_ribbon, CardFaceSprites.Plate);
            AssignIfMissing(_badge, CardFaceSprites.Plate);
            AssignIfMissing(_priceBorder, CardFaceSprites.Plate);
            AssignIfMissing(_priceFill, CardFaceSprites.Plate);
            AssignIfMissing(_shimmer, CardFaceSprites.Band);

            for (var index = 0; index < _chips.Length; index++)
            {
                AssignIfMissing(_chips[index], CardFaceSprites.Plate);
            }

            if (_flash.sprite == null)
            {
                _flash.sprite = _revealFlash != null ? _revealFlash : _revealFlash = DebugSpriteFactory.LoadProjectSprite(RevealFlashPath);
            }
        }

        private static void AssignIfMissing(Image image, Sprite sprite)
        {
            if (image != null && image.sprite == null)
            {
                image.sprite = sprite;
            }
        }

        private static Sprite TowerUpgradeIcon => _towerUpgradeIcon != null ? _towerUpgradeIcon : _towerUpgradeIcon = DebugSpriteFactory.LoadProjectSprite(TowerUpgradeIconPath);

        private static float EffectsIntensity()
        {
            // Looked up at most once a second: in a scene without settings (SampleScene opened
            // directly) a search per frame per shimmering card would be waste.
            if (_settings == null && Time.unscaledTime >= _nextSettingsSearch)
            {
                _nextSettingsSearch = Time.unscaledTime + 1f;
                _settings = FindFirstObjectByType<Heartforge.Settings.SettingsManager>();
            }

            var intensity = _settings != null && _settings.RuntimeSettings != null ? _settings.RuntimeSettings.EffectsIntensity : 1f;
            return Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(intensity));
        }

        private static string Capitalize(string text)
        {
            return string.IsNullOrEmpty(text) ? string.Empty : char.ToUpperInvariant(text[0]) + text.Substring(1);
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }
    }
}
