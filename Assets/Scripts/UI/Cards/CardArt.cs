using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Shared;
using UnityEngine;

namespace Heartforge.UI.Cards
{
    // The four card frames, in one place for every screen that draws a card (reward, shop,
    // Records, the relic reveal). REWARD_SHOP_READABILITY_2026-10-19, P1-1/P5-1: Rare turns blue
    // and Legendary amber-gold. Their repaints (Assets 08b / 10b) live beside the originals: painted
    // frames since 2026-12-05 (the recoloured stand-ins of Tools/build_card_frame_standins.py are
    // kept as be_*.png). The originals stay as the fallback.
    public static class CardFrameArt
    {
        public const string CommonPath = "Assets/Art/Cards/Frames/card_frame_common.png";
        public const string RarePath = "Assets/Art/Cards/Frames/card_frame_rare.png";
        public const string EpicPath = "Assets/Art/Cards/Frames/card_frame_epic.png";
        public const string LegendaryPath = "Assets/Art/Cards/Frames/card_frame_legendary.png";
        public const string RareRepaintPath = "Assets/Art/Cards/Frames/card_frame_rare_blue.png";
        public const string LegendaryRepaintPath = "Assets/Art/Cards/Frames/card_frame_legendary_amber.png";

        // PLAYTEST_2026-12-09 C5: Common and Epic repaints in the same style, drawn to the Rare repaint's
        // content area so the one ContentRect fits all four. Until a file exists Load falls back to the original.
        public const string CommonRepaintPath = "Assets/Art/Cards/Frames/card_frame_common_steel.png";
        public const string EpicRepaintPath = "Assets/Art/Cards/Frames/card_frame_epic_violet.png";

        // Each file is a 1113 x 607 canvas with the frame in the middle; this is the union of the
        // four frames' alpha bounds (CardRewardPresenter's measurement of 2026-09-27). Its aspect,
        // 453:553, is the card face's: drawn unsliced at that aspect the frame is never distorted.
        public static readonly Rect ContentRect = new Rect(340f, 25f, 453f, 553f);
        public const float Aspect = 453f / 553f;

        private static readonly Sprite[] Unsliced = new Sprite[4];

        public static Sprite Load(CardRarity rarity)
        {
            var index = Mathf.Clamp((int)rarity, 0, Unsliced.Length - 1);

            if (Unsliced[index] == null)
            {
                Unsliced[index] = Load(rarity, Vector4.zero);
            }

            return Unsliced[index];
        }

        public static Sprite Load(CardRarity rarity, Vector4 border)
        {
            var repaint = RepaintPath(rarity);
            var sprite = repaint != null ? DebugSpriteFactory.LoadProjectSpriteRect(repaint, ContentRect, 100f, border) : null;
            return sprite != null ? sprite : DebugSpriteFactory.LoadProjectSpriteRect(OriginalPath(rarity), ContentRect, 100f, border);
        }

        public static string OriginalPath(CardRarity rarity)
        {
            switch (rarity)
            {
                case CardRarity.Rare:
                    return RarePath;
                case CardRarity.Epic:
                    return EpicPath;
                case CardRarity.Legendary:
                    return LegendaryPath;
                default:
                    return CommonPath;
            }
        }

        private static string RepaintPath(CardRarity rarity)
        {
            switch (rarity)
            {
                case CardRarity.Rare:
                    return RareRepaintPath;
                case CardRarity.Epic:
                    return EpicRepaintPath;
                case CardRarity.Legendary:
                    return LegendaryRepaintPath;
                default:
                    return CommonRepaintPath;
            }
        }
    }

    // One icon per effect, not per tag (suggestion 7): the card stat icon sheet (Asset 118, 4 x 4,
    // CardStat order). Until it is delivered every stat borrows the nearest tag icon, so the face
    // never shows a blank where an icon belongs.
    public static class CardStatIconAtlas
    {
        public const string SheetPath = "Assets/Art/Cards/Icons/card_stat_icon_sheet.png";

        // The Scrap crystal the pickups and the HUD show (Asset 12). The price chips and the
        // wallet always use it, so a price looks like the thing it is paid with.
        public const string CurrencyIconPath = "Assets/Art/Resources/resource_primary_icon.png";
        private const int Columns = 4;
        private const int Rows = 4;

        private static bool? _sheetAvailable;
        private static Sprite _currencyIcon;

        // The stat sheet's Scrap cell once it exists: the same violet crystal, cut tight, so it reads
        // at chip and HUD size (the pickup file carries wide transparent margins - first HUD capture,
        // 2026-10-21, showed it as a speck).
        public static Sprite CurrencyIcon
        {
            get
            {
                if (_currencyIcon == null)
                {
                    _currencyIcon = SheetAvailable
                        ? DebugSpriteFactory.LoadProjectAtlasCellSprite(SheetPath, (int)CardStat.Scrap % Columns, (int)CardStat.Scrap / Columns, Columns, Rows)
                        : null;
                    _currencyIcon = _currencyIcon != null ? _currencyIcon : DebugSpriteFactory.LoadProjectSprite(CurrencyIconPath);
                }

                return _currencyIcon;
            }
        }

        public static Sprite Resolve(CardStat stat)
        {
            var index = (int)stat;

            if (index < Columns * Rows && SheetAvailable)
            {
                var cell = DebugSpriteFactory.LoadProjectAtlasCellSprite(SheetPath, index % Columns, index / Columns, Columns, Rows);

                if (cell != null)
                {
                    return cell;
                }
            }

            if (stat == CardStat.Scrap && CurrencyIcon != null)
            {
                return CurrencyIcon;
            }

            // Without the sheet a stat borrows the nearest tag icon.

            return CardTagIconAtlas.ResolveIcon(FallbackTag(stat));
        }

        // Asked once per session: a missing file would otherwise be re-read from disk per icon.
        private static bool SheetAvailable
        {
            get
            {
                if (_sheetAvailable == null)
                {
                    _sheetAvailable = DebugSpriteFactory.ResolveProjectAtlasSize(SheetPath) != Vector2Int.zero;
                }

                return _sheetAvailable.Value;
            }
        }

        public static CardTagType FallbackTag(CardStat stat)
        {
            switch (stat)
            {
                case CardStat.CritChance:
                case CardStat.CritDamage:
                    return CardTagType.Critical;
                case CardStat.Projectiles:
                case CardStat.Pierce:
                    return CardTagType.Projectile;
                case CardStat.TowerDamage:
                case CardStat.TowerFireRate:
                    return CardTagType.Tower;
                case CardStat.Scrap:
                case CardStat.ShopCost:
                    return CardTagType.Resource;
                case CardStat.Core:
                case CardStat.Health:
                case CardStat.Shield:
                case CardStat.Speed:
                case CardStat.Signature:
                    return CardTagType.Support;
                case CardStat.Drone:
                    return CardTagType.Summon;
                case CardStat.Status:
                    return CardTagType.StatusEffect;
                case CardStat.Poison:
                    return CardTagType.Poison;
                case CardStat.Shock:
                    return CardTagType.Shock;
                case CardStat.Burn:
                    return CardTagType.Burn;
                case CardStat.Freeze:
                    return CardTagType.Freeze;
                default:
                    return CardTagType.Weapon;
            }
        }
    }

    // The rarity colour language (P1-1), read from the theme so it is tuned in one asset.
    public static class CardRarityPalette
    {
        private static readonly Color Common = new Color(0.69f, 0.722f, 0.761f, 1f);
        private static readonly Color Rare = new Color(0.31f, 0.639f, 1f, 1f);
        private static readonly Color Epic = new Color(0.69f, 0.424f, 1f, 1f);
        private static readonly Color Legendary = new Color(1f, 0.702f, 0.278f, 1f);

        public static Color Resolve(CardRarity rarity)
        {
            var theme = UIManager.Instance != null ? UIManager.Instance.DefaultTheme : null;

            if (theme != null)
            {
                return theme.RarityColor(rarity);
            }

            switch (rarity)
            {
                case CardRarity.Rare:
                    return Rare;
                case CardRarity.Epic:
                    return Epic;
                case CardRarity.Legendary:
                    return Legendary;
                default:
                    return Common;
            }
        }
    }
}
