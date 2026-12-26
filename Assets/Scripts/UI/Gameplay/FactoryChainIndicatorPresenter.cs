using Heartforge.Gameplay.Factory;
using Heartforge.Gameplay.Shared;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.UI.Gameplay
{
    // OPEN_TOPICS 2.2 (closed; the 2026-09-29 OPEN_TOPICS in git history), half one: "is it on?"
    //
    // The Factory's amplifier paid out with nothing on screen to say it existed, so a player could
    // build towers, receive a better rate on everything the chain made, and never learn that the
    // two were connected. Vision section 5.5 asks that a player can recognise a system is working.
    //
    // This is the readout: a pip per chain tier, and the live amplifier multiplier beside it. It
    // also finally wires factory_chain_tier_indicator.png, which has been finished and unreferenced
    // since it was delivered.
    //
    // Deliberately small and in a corner. The Factory is a supporting system by design boundary 2,
    // and a large always-on panel for it would be exactly the clutter section 19 warns about. The
    // whole row hides when there is no tier and no bonus, so a run that ignores the Factory sees
    // nothing at all.
    public sealed class FactoryChainIndicatorPresenter : MonoBehaviour
    {
        private const string IndicatorSpritePath = "Assets/Art/UI/HUD/factory_chain_tier_indicator.png";
        private const float RefreshIntervalSeconds = 0.35f;
        private const int MaxPips = 4;

        // Playtest 2026-12-09 A11: the PNG is one 4-segment strip (two lit, two dark) in a 911 px square, so
        // drawing the whole file per pip showed four specks. Each pip is now one segment cut out of it:
        // the second segment is the lit art, the third the dark one (Unity rects count from the bottom).
        private static readonly Rect LitSegmentRect = new Rect(275f, 326f, 181f, 258f);
        private static readonly Rect DimSegmentRect = new Rect(457f, 326f, 181f, 258f);
        private static readonly Vector2 PipSize = new Vector2(27f, 38f);
        private const float TextGap = 8f;

        // Falls back to the old constant when the theme asset has no accent set.
        private static Color PipLitColor => ProceduralUIBuilder.ResolveAccentColor();
        private static readonly Color PipDimColor = new Color(0.4f, 0.45f, 0.52f, 0.55f);
        private Sprite _litSprite;
        private Sprite _dimSprite;

        // The HUD's Scrap counter colour (HUDCanvas ScrapText), so "+46" reads as Scrap.
        private static readonly Color ScrapColor = new Color(1f, 0.86f, 0.55f, 1f);

        [SerializeField] private FactoryService _factoryService;

        private RectTransform _root;
        private Image[] _pips;
        private Text _bonusText;

        // Slice 17 P4 (FACTORY_DISPLAY D1, D2): what the Factory paid this wave, reset at the next wave start.
        private Text _scrapText;
        private float _refreshTimer;

        public void Build(RectTransform parent, Font font)
        {
            Build(parent, font, Vector2.zero, new Vector2(18f, 18f));
        }

        // anchor is also the pivot: (0,0) is the fallback HUD's bottom-left corner, (1,0) the authored Economy group's.
        public void Build(RectTransform parent, Font font, Vector2 anchor, Vector2 position)
        {
            if (parent == null || _root != null)
            {
                return;
            }

            var rootObject = new GameObject("FactoryChainIndicator", typeof(RectTransform));
            rootObject.transform.SetParent(parent, false);
            _root = rootObject.GetComponent<RectTransform>();
            _root.anchorMin = anchor;
            _root.anchorMax = anchor;
            _root.pivot = anchor;
            _root.anchoredPosition = position;
            _root.sizeDelta = new Vector2(280f, 22f);

            _litSprite = DebugSpriteFactory.LoadProjectSpriteRect(IndicatorSpritePath, LitSegmentRect);
            _dimSprite = DebugSpriteFactory.LoadProjectSpriteRect(IndicatorSpritePath, DimSegmentRect);
            _pips = new Image[MaxPips];

            for (var index = 0; index < MaxPips; index++)
            {
                var pipObject = new GameObject("Pip" + index, typeof(RectTransform), typeof(Image));
                pipObject.transform.SetParent(_root, false);
                var pip = pipObject.GetComponent<Image>();
                pip.sprite = _dimSprite;
                pip.raycastTarget = false;
                var rect = pip.rectTransform;
                rect.anchorMin = new Vector2(0f, 0.5f);
                rect.anchorMax = new Vector2(0f, 0.5f);
                rect.pivot = new Vector2(0f, 0.5f);
                rect.sizeDelta = PipSize;
                rect.anchoredPosition = new Vector2(index * PipSize.x, 0f);
                _pips[index] = pip;
            }

            // First presenter migrated onto ProceduralUIBuilder (CLOSED_TOPICS §C 3.1). The accent
             // colour now comes from UIThemeData instead of a local constant, which is the whole
             // point of the unification - the theme asset finally describes something.
            _bonusText = ProceduralUIBuilder.CreateText(
                "FactoryBonus", _root, 18, FontStyle.Bold, TextAnchor.MiddleLeft, ProceduralUIBuilder.ResolveAccentColor());
            var textRect = _bonusText.rectTransform;
            textRect.anchorMin = new Vector2(0f, 0.5f);
            textRect.anchorMax = new Vector2(0f, 0.5f);
            textRect.pivot = new Vector2(0f, 0.5f);
            textRect.sizeDelta = new Vector2(80f, 24f);
            textRect.anchoredPosition = new Vector2(MaxPips * PipSize.x + TextGap, 0f);
            _bonusText.raycastTarget = false;

            _scrapText = ProceduralUIBuilder.CreateText("FactoryScrap", _root, 18, FontStyle.Bold, TextAnchor.MiddleLeft, ScrapColor);
            var scrapRect = _scrapText.rectTransform;
            scrapRect.anchorMin = new Vector2(0f, 0.5f);
            scrapRect.anchorMax = new Vector2(0f, 0.5f);
            scrapRect.pivot = new Vector2(0f, 0.5f);
            scrapRect.sizeDelta = new Vector2(80f, 24f);
            _scrapText.raycastTarget = false;

            Refresh();
        }

        private void Update()
        {
            if (_root == null)
            {
                return;
            }

            _refreshTimer -= Time.unscaledDeltaTime;

            if (_refreshTimer > 0f)
            {
                return;
            }

            _refreshTimer = RefreshIntervalSeconds;
            Refresh();
        }

        private void Refresh()
        {
            if (_factoryService == null)
            {
                _factoryService = FindFirstObjectByType<FactoryService>();
            }

            var tier = _factoryService != null ? _factoryService.HighestChainTier : 0;
            var multiplier = _factoryService != null ? _factoryService.ActiveAmplifierMultiplier : 1f;
            var hasBonus = multiplier > 1.001f;
            var waveScrap = RunFactoryLedger.WaveTotal;
            var show = tier > 0 || hasBonus || waveScrap > 0;

            if (_root.gameObject.activeSelf != show)
            {
                _root.gameObject.SetActive(show);
            }

            if (!show)
            {
                return;
            }

            for (var index = 0; index < _pips.Length; index++)
            {
                if (_pips[index] != null)
                {
                    // The lit and dark art carry their own colour; a missing file falls back to tinted squares.
                    var lit = index < tier;
                    _pips[index].sprite = lit ? _litSprite : _dimSprite;
                    _pips[index].color = _litSprite != null ? Color.white : lit ? PipLitColor : PipDimColor;
                }
            }

            if (_bonusText != null)
            {
                // The multiplier only appears while an amplifier is actually live, so its presence
                // is itself the answer to "is it on?".
                _bonusText.text = hasBonus ? "x" + multiplier.ToString("0.0#") : string.Empty;
            }

            if (_scrapText != null)
            {
                // An online follower's ledger is not the host's payout; P8b may carry the host's number.
                var counted = waveScrap > 0 && !Heartforge.Gameplay.Coop.Online.NetSession.IsFollower;
                _scrapText.text = counted ? "+" + waveScrap : string.Empty;
                _scrapText.rectTransform.anchoredPosition = new Vector2(
                    MaxPips * PipSize.x + TextGap + (hasBonus && _bonusText != null ? _bonusText.preferredWidth + TextGap : 0f), 0f);
            }
        }
    }
}
