using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Coop;
using Heartforge.Gameplay.Shared;
using Heartforge.UI;
using Heartforge.UI.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.Gameplay.Towers
{
    // UI proposal 2 (playtest 2026-09-21): "i dont like the current selection how to chose to build a
    // tower. I miss e.g. information what the towers are able of and what are there pro/cons."
    //
    // The comparison line answered "what can it do"; this answers "which one", by showing the whole
    // roster at once whenever the player stands on an empty slot during an Intermission. The
    // selected tower is drawn large with its strengths and weaknesses, the others small. Previous/Next
    // Tower Type moves the selection and Interact builds - no new input.
    //
    // Playtest 2026-12-09 (C4): the cards are CardFace cards (CardFaceBuilder), the same face as the
    // reward and shop screens, and the numbers are the built tower's own - cards, Alloy upgrades,
    // skills and the slot's trait included - instead of the TowerData base values.
    //
    // It owns its own screen-space canvas rather than living in HUDCanvas.unity, because it is a
    // transient overlay with no authored layout to respect, and it must not be parented onto
    // CombatRuntime itself (see the shared-GameObject Canvas gotcha).
    public sealed class TowerBuildBrowserPresenter : MonoBehaviour
    {
        // Playtest 2026-09-27: "the slots are overlaid by the tower card - find a better position".
        // The browser floated 150px above the bottom edge at 300px tall, which put it squarely over
        // the arena's tower-slot row - so the one thing the player is choosing *for* was hidden by
        // the thing they were choosing *from*. Dropping it onto the bottom edge and shrinking the
        // large card frees about 190px of arena height, which clears the slot row on every stage
        // without moving the browser somewhere the eye does not already go during a build.
        //
        // The bottom-centre strip is free: the weapon-slot HUD sits bottom-left and the wave HUD
        // top-right, so this does not trade one overlap for another.
        //
        // Owner 2026-12-06: the selected card grows again, to 340 tall, so the strengths and weaknesses
        // are not cut. The cards keep the card frame's aspect (CardFrameArt.Aspect), so the frame art is
        // never stretched.
        private const float LargeCardHeight = 340f;
        private static readonly Vector2 LargeCardSize = new Vector2(LargeCardHeight * CardFrameArt.Aspect, LargeCardHeight);
        private static readonly Vector2 SmallCardSize = new Vector2(140f, 140f / CardFrameArt.Aspect);

        // The row sits between the weapon-slot HUD (right edge about x 422) and the Intermission bar
        // (left edge about x 1235) instead of on the screen's centre, where its right end covered the
        // bar's "ENTER Continue" (1080p shot 2026-12-06).
        private const float RowCentreOffset = -130f;
        private const float CardGap = 12f;
        private const float BottomOffset = 18f;
        // Above the hint line, with room for the price plate that overlaps the large card's bottom edge.
        private const float RowBottom = 44f;
        private const int MaxCards = 6;

        private static readonly Color LockedTint = new Color(0.42f, 0.44f, 0.48f, 1f);
        private static readonly Color PlateTextColor = new Color(0.93f, 0.95f, 0.98f, 1f);

        // On the card's cream face: the CardFace gain and cost colours.
        private const string StrengthHex = "#1F7A33";
        private const string WeaknessHex = "#B82B1C";

        // Local co-op (E6): one browser per player, a smaller copy beside that player's slot, in their
        // colour. Solo keeps the bottom row above.
        private const float CoopScale = 0.55f;
        private const float CoopSlotClearance = 70f;
        private const float CoopEdgeMargin = 16f;
        private const float SeatLabelHeight = 48f;

        [SerializeField] private TowerService _towerService;
        private int _seat;
        private RectTransform _root;

        private readonly TowerCard[] _cards = new TowerCard[MaxCards];
        private readonly List<CardEffectLine> _lines = new List<CardEffectLine>(CardFaceBuilder.LineCount);
        private CanvasGroup _canvasGroup;
        private RectTransform _row;
        private Text _hintText;
        private Sprite _barSprite;
        private Font _font;
        private bool _built;
        private float _refreshTimer;

        // Affordability changes while the browser is open (pickups land during an Intermission),
        // so the cards are refreshed on a short timer as well as on selection changes.
        private const float RefreshIntervalSeconds = 0.25f;
        private TowerData _lastSelected;
        private TowerRuntimeController _lastUpgradeTarget;
        private TowerUpgradePanel _upgradePanel;
        private Camera _camera;

        // Playtest 2026-12-09 round 2 (R1): two guests at neighbouring slots got overlapping browsers.
        // Every browser registers here, so a higher seat can step clear of the lower seats' rows, and
        // the notice strip can wait while any row is open. Round 3: `_placed` is whatever the seat shows,
        // its row or its upgrade card, so cards and rows of different seats step clear of each other too.
        private static readonly List<TowerBuildBrowserPresenter> s_browsers = new List<TowerBuildBrowserPresenter>();
        private static readonly List<Rect> s_taken = new List<Rect>(4);
        private Rect _placed;
        private float _rowWidth;

        public static bool AnyOpen => s_browsers.Exists(browser => browser.IsOpen);

        // The autopilot's GUEST BUILD line logs these (rows and upgrade cards) to prove none overlap.
        public static List<Rect> OpenRects()
        {
            var rects = new List<Rect>();

            foreach (var browser in s_browsers)
            {
                if (browser.Shows)
                {
                    rects.Add(browser._placed);
                }
            }

            return rects;
        }

        private bool IsOpen => _canvasGroup != null && _canvasGroup.alpha > 0f;

        private bool Shows => IsOpen || (_upgradePanel != null && _upgradePanel.IsShowing);

        // Lower seats keep their place and higher ones step aside, so rows and cards settle within a
        // frame or two instead of pushing each other back and forth.
        private List<Rect> LowerSeatsTaken()
        {
            s_taken.Clear();

            foreach (var other in s_browsers)
            {
                if (other != this && other._seat < _seat && other.Shows)
                {
                    s_taken.Add(other._placed);
                }
            }

            return s_taken;
        }

        public void Bind(TowerService towerService, int seat = 0)
        {
            _towerService = towerService;
            _seat = seat;
        }

        private void OnEnable()
        {
            s_browsers.Add(this);
        }

        private void OnDisable()
        {
            s_browsers.Remove(this);
        }

        private void Start()
        {
            if (_towerService == null)
            {
                _towerService = GetComponent<TowerService>();
            }
        }

        private void LateUpdate()
        {
            if (_towerService == null)
            {
                return;
            }

            var previous = _towerService.ServeSeat(_seat);

            try
            {
                Tick(_towerService.HasSeat(_seat));
            }
            finally
            {
                _towerService.ServeSeat(previous);
            }
        }

        // Everything below reads the TowerService for this browser's seat (LateUpdate serves it).
        private void Tick(bool seated)
        {
            var isActive = seated && _towerService.IsBuildBrowserActive;
            var upgradeTarget = !isActive && seated ? _towerService.UpgradeCandidate : null;

            if (isActive || upgradeTarget != null)
            {
                HandleCardClick(upgradeTarget != null);
            }

            // Built tower under the player: the upgrade panel beside that tower (TOWERS_AND_MAP
            // P2-1); the roster row and its hint stay hidden.
            if (upgradeTarget != null)
            {
                EnsureBuilt();
                _canvasGroup.alpha = 0f;
                _lastSelected = null;
                _refreshTimer -= Time.unscaledDeltaTime;

                if (upgradeTarget != _lastUpgradeTarget || _refreshTimer <= 0f)
                {
                    _lastUpgradeTarget = upgradeTarget;
                    _refreshTimer = RefreshIntervalSeconds;
                    _upgradePanel.Refresh(upgradeTarget, _towerService, _towerService.SelectedSlotIndex);
                }

                _upgradePanel.Place(upgradeTarget.transform.position, ResolveCamera(), CoopSession.IsActive ? LowerSeatsTaken() : null,
                    CoopSession.IsActive || Heartforge.Gameplay.Coop.Online.NetSession.IsRunning);
                _placed = _upgradePanel.Placed;
                return;
            }

            _lastUpgradeTarget = null;

            if (_upgradePanel != null)
            {
                _upgradePanel.Hide();
            }

            if (!isActive)
            {
                if (_canvasGroup != null && _canvasGroup.alpha > 0f)
                {
                    _canvasGroup.alpha = 0f;
                    _lastSelected = null;
                }

                return;
            }

            EnsureBuilt();
            _canvasGroup.alpha = 1f;

            if (CoopSession.IsActive)
            {
                PlaceBesideSlot();
            }

            var selected = _towerService.SelectedBuildTower;
            _refreshTimer -= Time.unscaledDeltaTime;

            if (selected != _lastSelected || _refreshTimer <= 0f)
            {
                _lastSelected = selected;
                _refreshTimer = RefreshIntervalSeconds;
                Refresh(selected);
            }
        }

        // Playtest 2026-09-29: "check that I can click with the mouse everywhere." Clicking a card
        // selects that tower; clicking the card that is already selected builds it, as Interact
        // does. On a built tower the one card is the upgrade, and clicking it upgrades. The
        // gameplay scene has no EventSystem, so the cards are hit-tested here.
        private void HandleCardClick(bool upgradeMode)
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;

            // The mouse is P1's; a guest's browser answers its own pad only.
            if (!_built || _seat != 0 || mouse == null || !mouse.leftButton.wasPressedThisFrame)
            {
                return;
            }

            var pointer = mouse.position.ReadValue();

            if (upgradeMode)
            {
                if (_upgradePanel != null && RectTransformUtility.RectangleContainsScreenPoint(_upgradePanel.Root, pointer, null)
                    && _towerService.CanHandleInteract)
                {
                    _towerService.HandleInteract();
                }

                return;
            }

            var towers = _towerService.CatalogTowers;

            for (var index = 0; index < _cards.Length; index++)
            {
                var card = _cards[index];

                if (card == null || !card.Root.gameObject.activeInHierarchy
                    || !RectTransformUtility.RectangleContainsScreenPoint(card.Root, pointer, null))
                {
                    continue;
                }

                var tower = towers != null && index < towers.Length ? towers[index] : null;

                if (tower == _towerService.SelectedBuildTower)
                {
                    if (_towerService.CanHandleInteract)
                    {
                        _towerService.HandleInteract();
                    }
                }
                else
                {
                    _towerService.TrySelectBuildTower(tower);
                }

                return;
            }
        }

        private void EnsureBuilt()
        {
            if (_built)
            {
                return;
            }

            _built = true;
            _font = UIFontResolver.Resolve();
            _barSprite = DebugSpriteFactory.CreateSquare(100f);

            var canvasObject = new GameObject("TowerBuildBrowserCanvas" + (_seat > 0 ? "_P" + (_seat + 1) : string.Empty), typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            // Above the HUD, below the relic callout (450) and the modal overlays.
            canvas.sortingOrder = 300;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var rootObject = new GameObject("TowerBuildBrowser", typeof(RectTransform), typeof(CanvasGroup));
            rootObject.transform.SetParent(canvasObject.transform, false);
            var root = rootObject.GetComponent<RectTransform>();
            root.anchorMin = new Vector2(0.5f, 0f);
            root.anchorMax = new Vector2(0.5f, 0f);
            root.pivot = new Vector2(0.5f, 0f);
            root.anchoredPosition = new Vector2(RowCentreOffset, BottomOffset);
            root.sizeDelta = new Vector2(1200f, LargeCardHeight + RowBottom + 6f);
            _canvasGroup = rootObject.GetComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = false;
            _canvasGroup.interactable = false;

            var rowObject = new GameObject("Cards", typeof(RectTransform));
            rowObject.transform.SetParent(root, false);
            _row = rowObject.GetComponent<RectTransform>();
            _row.anchorMin = new Vector2(0.5f, 0f);
            _row.anchorMax = new Vector2(0.5f, 0f);
            _row.pivot = new Vector2(0.5f, 0f);
            _row.anchoredPosition = new Vector2(0f, RowBottom);
            _row.sizeDelta = new Vector2(1200f, LargeCardHeight);

            _hintText = ProceduralUIBuilder.CreateText("Hint", root, 20, FontStyle.Normal, TextAnchor.MiddleCenter, PlateTextColor, _font);
            _hintText.raycastTarget = false;
            _hintText.resizeTextForBestFit = true;
            _hintText.resizeTextMinSize = 10;
            _hintText.resizeTextMaxSize = 20;
            var hintRect = _hintText.rectTransform;
            hintRect.anchorMin = new Vector2(0f, 0f);
            hintRect.anchorMax = new Vector2(1f, 0f);
            hintRect.pivot = new Vector2(0.5f, 0f);
            hintRect.anchoredPosition = Vector2.zero;
            hintRect.sizeDelta = new Vector2(0f, 30f);
            var hintShadow = _hintText.gameObject.AddComponent<Shadow>();
            hintShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            hintShadow.effectDistance = new Vector2(2f, -2f);

            for (var index = 0; index < MaxCards; index++)
            {
                _cards[index] = CreateCard(index);
            }

            _upgradePanel = new TowerUpgradePanel(canvasObject.GetComponent<RectTransform>(), _font, _barSprite);
            _root = root;

            if (CoopSession.IsActive)
            {
                BuildCoopLayout();
            }
        }

        // Centre-anchored and scaled down, so PlaceBesideSlot can put it anywhere; "P2" above the row and
        // the hint in the seat's colour, never colour alone.
        private void BuildCoopLayout()
        {
            var colour = CoopSession.Colours[Mathf.Clamp(_seat, 0, CoopSession.Colours.Length - 1)];
            var label = "P" + (_seat + 1);
            _root.anchorMin = new Vector2(0.5f, 0.5f);
            _root.anchorMax = new Vector2(0.5f, 0.5f);
            _root.localScale = new Vector3(CoopScale, CoopScale, 1f);
            _hintText.color = colour;

            var seatText = ProceduralUIBuilder.CreateText("Seat", _root, 40, FontStyle.Bold, TextAnchor.LowerCenter, colour, _font);
            seatText.raycastTarget = false;
            seatText.text = label;
            var seatRect = seatText.rectTransform;
            seatRect.anchorMin = new Vector2(0.5f, 1f);
            seatRect.anchorMax = new Vector2(0.5f, 1f);
            seatRect.pivot = new Vector2(0.5f, 0f);
            seatRect.anchoredPosition = Vector2.zero;
            seatRect.sizeDelta = new Vector2(240f, SeatLabelHeight);
            var seatShadow = seatText.gameObject.AddComponent<Shadow>();
            seatShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            seatShadow.effectDistance = new Vector2(2f, -2f);

            _upgradePanel.Tint(colour, label);
        }

        private void PlaceBesideSlot()
        {
            var camera = ResolveCamera();
            var canvas = _root != null ? _root.parent as RectTransform : null;

            if (camera == null || canvas == null
                || !RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas,
                    camera.WorldToScreenPoint(_towerService.GetSlotPosition(_towerService.SelectedSlotIndex)), null, out var slot))
            {
                return;
            }

            // The cards' own width, not the 1200 root: the cards are what overlap (the hint is narrower).
            var size = new Vector2(_rowWidth > 0f ? _rowWidth : _root.sizeDelta.x, _root.sizeDelta.y + SeatLabelHeight) * CoopScale;
            var half = canvas.rect.size * 0.5f;
            var position = SeparateCoopRow(CoopRowPosition(slot, half, size), half, size, LowerSeatsTaken());
            _root.anchoredPosition = position;
            _placed = RowRect(position, size);
        }

        // The co-op row's bottom-centre (canvas-centre coordinates): above the slot when it fits there,
        // else below it, and always whole on screen.
        public static Vector2 CoopRowPosition(Vector2 slot, Vector2 half, Vector2 size)
        {
            var y = slot.y + CoopSlotClearance;

            if (y + size.y > half.y - CoopEdgeMargin)
            {
                y = slot.y - CoopSlotClearance - size.y;
            }

            return ClampOnScreen(new Vector2(slot.x, y), half, size);
        }

        // The row at `wanted` if it is clear of every `taken` row, else the nearest on-screen spot beside,
        // above or below one of them that is clear of all; `wanted` itself when none is.
        public static Vector2 SeparateCoopRow(Vector2 wanted, Vector2 half, Vector2 size, IReadOnlyList<Rect> taken)
        {
            if (IsClear(RowRect(wanted, size), taken))
            {
                return wanted;
            }

            var best = wanted;
            var bestDistance = float.MaxValue;

            foreach (var other in taken)
            {
                var candidates = new[]
                {
                    new Vector2(other.xMin - CoopEdgeMargin - size.x * 0.5f, wanted.y),
                    new Vector2(other.xMax + CoopEdgeMargin + size.x * 0.5f, wanted.y),
                    new Vector2(wanted.x, other.yMax + CoopEdgeMargin),
                    new Vector2(wanted.x, other.yMin - CoopEdgeMargin - size.y),
                };

                foreach (var candidate in candidates)
                {
                    var position = ClampOnScreen(candidate, half, size);
                    var distance = (position - wanted).sqrMagnitude;

                    if (distance < bestDistance && IsClear(RowRect(position, size), taken))
                    {
                        best = position;
                        bestDistance = distance;
                    }
                }
            }

            return best;
        }

        private static Vector2 ClampOnScreen(Vector2 position, Vector2 half, Vector2 size)
        {
            return new Vector2(
                Mathf.Clamp(position.x, -half.x + size.x * 0.5f + CoopEdgeMargin, half.x - size.x * 0.5f - CoopEdgeMargin),
                Mathf.Clamp(position.y, -half.y + CoopEdgeMargin, half.y - size.y - CoopEdgeMargin));
        }

        private static Rect RowRect(Vector2 bottomCentre, Vector2 size)
        {
            return new Rect(bottomCentre.x - size.x * 0.5f, bottomCentre.y, size.x, size.y);
        }

        private static bool IsClear(Rect row, IReadOnlyList<Rect> taken)
        {
            foreach (var other in taken)
            {
                if (row.Overlaps(other))
                {
                    return false;
                }
            }

            return true;
        }

        private Camera ResolveCamera()
        {
            if (_camera == null)
            {
                _camera = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();
            }

            return _camera;
        }

        private void Refresh(TowerData selected)
        {
            var towers = _towerService.CatalogTowers;
            var count = towers != null ? Mathf.Min(towers.Length, MaxCards) : 0;
            var totalWidth = 0f;

            for (var index = 0; index < count; index++)
            {
                totalWidth += (towers[index] == selected ? LargeCardSize.x : SmallCardSize.x) + (index > 0 ? CardGap : 0f);
            }

            _rowWidth = totalWidth;
            var cursor = -totalWidth * 0.5f;

            for (var index = 0; index < _cards.Length; index++)
            {
                var card = _cards[index];
                var tower = index < count ? towers[index] : null;
                card.Root.gameObject.SetActive(tower != null);

                if (tower == null)
                {
                    continue;
                }

                var isSelected = tower == selected;
                var size = isSelected ? LargeCardSize : SmallCardSize;
                card.Root.sizeDelta = size;
                card.Root.anchoredPosition = new Vector2(cursor + size.x * 0.5f, 0f);
                cursor += size.x + CardGap;
                ApplyCard(card, tower, isSelected);
            }

            // The mouse drives P1's browser only, so a guest's hint offers no click.
            var mouse = _seat == 0;
            _hintText.text = LocalizationService.Resolve(
                _towerService.PreviousTowerTypeKeyLabel + " / " + _towerService.NextTowerTypeKeyLabel + (mouse ? " or click" : "") + "  choose tower     " + _towerService.BuildInteractKeyLabel + (mouse ? " or click again" : "") + "  build     " + _towerService.LoadoutKeyLabel + "  weapons",
                _towerService.PreviousTowerTypeKeyLabel + " / " + _towerService.NextTowerTypeKeyLabel + (mouse ? " oder Klick" : "") + "  Turm wählen     " + _towerService.BuildInteractKeyLabel + (mouse ? " oder erneut klicken" : "") + "  bauen     " + _towerService.LoadoutKeyLabel + "  Waffen");
        }

        private void ApplyCard(TowerCard card, TowerData tower, bool isSelected)
        {
            var isUnlocked = _towerService.IsTowerUnlocked(tower);
            var cost = _towerService.ResolveBuildCost(tower);
            var wallet = _towerService.CurrentScrap;
            var canAfford = isUnlocked && wallet >= cost;
            var model = BuildModel(tower, isSelected, isUnlocked, cost, wallet);
            card.Face.Apply(model, isSelected, !canAfford);

            // The tower's own art where a stat card shows its stat icon.
            var icon = TowerRuntimeController.ResolveSprite(tower);
            card.HeroIcon.sprite = icon;
            card.HeroIcon.enabled = icon != null;
            card.HeroIcon.color = isUnlocked ? Color.white : LockedTint;

            // Range has no stat icon; an empty well reads better than a borrowed one.
            card.RangeIcon.enabled = false;

            // CardFaceView shows prose only on a face without lines; this card has both, the prose in
            // the band below the lines. The shortfall is the cost line's own, so the text under the
            // plate stays off.
            var prose = isSelected ? DescribeStrengths(tower) : string.Empty;
            card.Prose.gameObject.SetActive(prose.Length > 0);
            card.Prose.text = prose;
            card.NeedMore.gameObject.SetActive(false);
        }

        // The selected card: live DPS, range, fire interval, cost against the wallet, the price plate.
        // A small card: name, art and live DPS, the cost on its ribbon - enough to compare at a glance.
        private CardFaceModel BuildModel(TowerData tower, bool isSelected, bool isUnlocked, int cost, int wallet)
        {
            var dps = _towerService.PreviewBuildDps(tower).ToString("0.0");
            var hero = new CardEffectLine(CardStat.TowerDamage, dps, isSelected ? LocalizationService.Resolve("damage per second (one target)", "Schaden pro Sekunde (ein Ziel)") : LocalizationService.Resolve("DPS", "SPS"),
                CardEffectPolarity.Neutral, string.Empty, CardEffectKey.None, 0f);
            var ribbon = !isUnlocked ? LocalizationService.Resolve("Locked", "Gesperrt")
                : isSelected ? LocalizationService.Resolve("Tower", "Turm")
                : LocalizationService.Resolve("Cost ", "Kosten ") + cost;
            var badge = isUnlocked ? new CardFaceBadge(CardFaceBadgeKind.None, string.Empty) : new CardFaceBadge(CardFaceBadgeKind.Locked, LocalizationService.Resolve("LOCKED", "GESPERRT"));
            _lines.Clear();

            if (isSelected)
            {
                _lines.Add(new CardEffectLine(CardStat.TowerFireRate, _towerService.PreviewBuildFireInterval(tower).ToString("0.00") + " s",
                    LocalizationService.Resolve("fire interval", "Feuerintervall"), CardEffectPolarity.Neutral, string.Empty, CardEffectKey.None, 0f));
                _lines.Add(new CardEffectLine(CardStat.TowerDamage, _towerService.PreviewBuildRange(tower).ToString("0.0"),
                    LocalizationService.Resolve("range", "Reichweite"), CardEffectPolarity.Neutral, string.Empty, CardEffectKey.None, 0f));
                _lines.Add(isUnlocked
                    ? new CardEffectLine(CardStat.Scrap, cost.ToString(), DescribeWallet(cost, wallet),
                        wallet >= cost ? CardEffectPolarity.Neutral : CardEffectPolarity.Cost, string.Empty, CardEffectKey.None, 0f)
                    : new CardEffectLine(CardStat.Scrap, string.Empty, LocalizationService.Resolve("unlock in Progression", "im Fortschritt freischalten"),
                        CardEffectPolarity.Cost, string.Empty, CardEffectKey.None, 0f));
            }

            return new CardFaceModel(
                tower.DisplayName,
                isUnlocked ? CardRarity.Rare : CardRarity.Common,
                ribbon,
                CardFaceHeroKind.Stat,
                hero,
                null,
                _lines.ToArray(),
                CardFaceModel.NoChips,
                badge,
                string.Empty,
                string.Empty,
                isSelected && isUnlocked ? new CardFacePrice(cost, wallet) : default);
        }

        private static string DescribeWallet(int cost, int wallet)
        {
            return wallet >= cost
                ? LocalizationService.Resolve("cost, you have ", "Kosten, du hast ") + wallet
                : LocalizationService.Resolve("cost, need " + (cost - wallet) + " more", "Kosten, fehlen " + (cost - wallet));
        }

        private static string DescribeStrengths(TowerData tower)
        {
            var text = string.Empty;

            if (!string.IsNullOrWhiteSpace(tower.Strengths))
            {
                text = "<color=" + StrengthHex + ">+ " + tower.Strengths + "</color>";
            }

            if (!string.IsNullOrWhiteSpace(tower.Weaknesses))
            {
                text += (text.Length > 0 ? "\n" : string.Empty) + "<color=" + WeaknessHex + ">- " + tower.Weaknesses + "</color>";
            }

            return text;
        }

        private TowerCard CreateCard(int index)
        {
            var rootObject = new GameObject("TowerCard" + index, typeof(RectTransform));
            rootObject.transform.SetParent(_row, false);
            var root = rootObject.GetComponent<RectTransform>();
            root.anchorMin = new Vector2(0.5f, 0f);
            root.anchorMax = new Vector2(0.5f, 0f);
            root.pivot = new Vector2(0.5f, 0f);

            // Only the selected card glows, or the halos of six cards merge (as on the Progression shelf).
            var face = CardFaceBuilder.Build(root, _font);
            face.IdleGlow = false;
            var body = face.transform.Find("Body");

            // This face is built here, not authored in a scene, so its layout is this presenter's: the
            // three lines move up a little to leave a band for strengths and weaknesses, and the price
            // plate overlaps the card's bottom edge instead of hanging below it, inside the old footprint.
            for (var line = 0; line < CardFaceBuilder.LineCount; line++)
            {
                var top = 0.505f - line * 0.052f;
                SetAnchors((RectTransform)body.Find("Line" + line), 0.19f, top - 0.048f, 0.8f, top);
            }

            var prose = body.Find("Prose").GetComponent<Text>();
            SetAnchors(prose.rectTransform, 0.18f, 0.155f, 0.82f, 0.345f);
            prose.fontStyle = FontStyle.Bold;
            prose.alignment = TextAnchor.MiddleLeft;
            prose.supportRichText = true;
            SetAnchors((RectTransform)face.transform.Find("Price"), 0.27f, -0.035f, 0.73f, 0.07f);

            return new TowerCard(root, face, body.Find("HeroIcon").GetComponent<Image>(), body.Find("Line1/Icon").GetComponent<Image>(),
                prose, face.transform.Find("NeedMore").GetComponent<Text>());
        }

        private static void SetAnchors(RectTransform rect, float minX, float minY, float maxX, float maxY)
        {
            rect.anchorMin = new Vector2(minX, minY);
            rect.anchorMax = new Vector2(maxX, maxY);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private sealed class TowerCard
        {
            public TowerCard(RectTransform root, CardFaceView face, Image heroIcon, Image rangeIcon, Text prose, Text needMore)
            {
                Root = root;
                Face = face;
                HeroIcon = heroIcon;
                RangeIcon = rangeIcon;
                Prose = prose;
                NeedMore = needMore;
            }

            public RectTransform Root { get; }

            public CardFaceView Face { get; }

            public Image HeroIcon { get; }

            public Image RangeIcon { get; }

            public Text Prose { get; }

            public Text NeedMore { get; }
        }
    }
}
