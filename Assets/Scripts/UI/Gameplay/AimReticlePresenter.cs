using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Waves;
using Heartforge.Input;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.UI.Gameplay
{
    // Replaces the OS mouse pointer with a reticle that reports weapon state (OPEN_TOPICS 3.1 of 2026-09-29 in git history,
    // owner chose option 3).
    //
    // Second design, playtest 2026-09-29: "the mouse changes look strange - implement another
    // way / visual." The first reticle was four loose dashes in world space that spread apart
    // while the weapon cooled. At a glance they read as a glitch rather than a pointer, and their
    // size followed the camera, not the screen.
    //
    // This one is the shape players already read as "aim here": a dot inside a ring.
    //  - The dot is the exact aim point and never moves or changes size.
    //  - The ring's bright arc is the magazine. It drains as you fire and refills, grey, during a
    //    reload - so "am I about to run dry" is answered where the player is already looking.
    //  - Over a live enemy the whole reticle turns red and the ring tightens slightly.
    // It is drawn on its own screen-space canvas, so it is crisp and the same size at any zoom.
    //
    // While a menu is open (pause, reward, shop, loadout) the reticle hides and the Windows pointer
    // comes back. The world-space version stayed hidden under those overlays with the OS pointer
    // also hidden, which left a mouse player clicking blind.
    //
    // Third step, playtest 2026-09-29 ("the aim jumps for some frames"), owner chose OPEN_TOPICS 3.1 (2026-09-29, git history)
    // option 1: with a mouse the reticle is a *hardware* cursor. A canvas image is placed once per
    // rendered frame, so any frame hitch shows as the reticle lagging and then jumping; Windows draws
    // a hardware cursor itself at the display's refresh rate, whatever the game's frame time. The
    // weapon state survives: the cursor image is swapped between pre-drawn variants (magazine arc in
    // MagazineSteps steps, ready / on target / reloading), and only when the variant changes.
    // With a gamepad there is no pointer to replace, so the canvas reticle orbits the player as
    // before. The two root causes of the jumps are fixed at the source as well: stick drift no longer
    // flips the input device (HeartforgeInputReader), and save writes no longer block the frame on
    // every kill (LocalProfileSaveManager).
    //
    // Fourth step, owner 2026-12-14 (PLAYTEST_2026-12-09 Round 3, S2): the delivered combat ring (Asset 156) is the base
    // of both reticles, with the magazine arc drawn thinner inside it. Without the file the drawn reticle stays.
    public sealed class AimReticlePresenter : MonoBehaviour
    {
        private const float OrbitRadius = 1.35f;
        private const int CanvasSortingOrder = 400;
        private const int RingTextureSize = 128;
        private const float RingSize = 46f;
        private const float DotSize = 8f;
        private const float TargetRingScale = 0.86f;

        private const string RingArtPath = "Assets/Art/UI/Cursor/cursor_combat.png";
        private const string RingArtPathLarge = "Assets/Art/UI/Cursor/cursor_combat_64.png";
        // Same threshold as PointerGate's menu arrow, so both cursors switch to 64 px together.
        private const int LargeCursorScreenHeight = 1440;
        // The art's steel ring starts at radius ~10 of 32 and its tick tips reach in to ~8.3; the arc sits inside both.
        private const float ArtArcOuter = 7.4f;
        private const float ArtArcWidth = 1.8f;
        // Canvas sizes over the art: 52 units puts the ring about where the drawn one was; the arc's outer edge
        // (0.46 of its image) lands at 7.4 / 32 of the art, as in the cursor.
        private const float ArtRingSize = 52f;
        private const float ArtArcSize = 26f;

        private static readonly Color ReadyColor = new Color(1f, 0.8f, 0.38f, 1f);
        private static readonly Color ReloadColor = new Color(0.72f, 0.78f, 0.88f, 0.9f);
        private static readonly Color TargetColor = new Color(1f, 0.36f, 0.3f, 1f);
        private static readonly Color BackingColor = new Color(0f, 0f, 0f, 0.5f);
        private static readonly Color TargetArtTint = Color.Lerp(Color.white, TargetColor, 0.6f);

        [SerializeField] private PlayerCombatController _playerCombatController;
        [SerializeField] private UnityEngine.Object _inputReaderSource;

        // Matches the enemy layer test the soft-aim scan already uses: anything with a
        // CombatHitReceiver that is alive and is not the player.
        [SerializeField] private float _targetProbeRadius = 0.55f;

        private readonly Collider2D[] _probeBuffer = new Collider2D[8];

        private Canvas _canvas;
        private RectTransform _canvasRect;
        private RectTransform _root;
        private Image _ringArt;
        private Image _ringBacking;
        private Image _ammoArc;
        private Image _dot;
        private Image _dotBacking;
        private Texture2D _ringTexture;
        private Texture2D _dotTexture;
        private Texture2D _ringArtTexture;
        private Camera _camera;
        private bool _cursorHidden;

        // Hardware cursor variants, built on first use. 32 px is the size every Windows cursor path
        // accepts without rescaling; tall screens get the 64 px ring like the menu arrow.
        private const int CursorSize = 32;
        private const int MagazineSteps = 12;
        private readonly System.Collections.Generic.Dictionary<int, Texture2D> _cursorTextures =
            new System.Collections.Generic.Dictionary<int, Texture2D>();
        private int _appliedCursorKey = -1;
        private Color32[] _cursorArt;
        private int _cursorSize = CursorSize;
        private bool _cursorArtLoaded;

        // A local co-op guest (playtest 2026-12-09, E1): always the canvas reticle at their own aim, in
        // their seat colour. Only P1 owns the OS cursor, so a guest never sets or hides it.
        private bool _guest;
        private Color _readyColor = ReadyColor;

        private IInputReader InputReader => _inputReaderSource as IInputReader;

        private void Awake()
        {
            if (_playerCombatController == null)
            {
                var own = GetComponent<PlayerCombatController>();
                _playerCombatController = own != null ? own : Heartforge.Gameplay.Combat.PlayerCombatController.FindPrimary();
            }

            var seat = _playerCombatController != null ? _playerCombatController.Seat : null;

            if (seat != null)
            {
                _guest = true;
                _readyColor = seat.Colour;
                _inputReaderSource = seat.Reader;
            }

            if (_inputReaderSource == null && !_guest)
            {
                _inputReaderSource = Heartforge.Input.HeartforgeInputReader.FindPrimary();
            }

            BuildReticle();
        }

        private void OnDisable()
        {
            ApplyDefaultCursor();
            RestoreCursor();

            if (_canvas != null)
            {
                _canvas.enabled = false;
            }
        }

        private void OnEnable()
        {
            if (_canvas != null)
            {
                _canvas.enabled = true;
            }
        }

        private void OnDestroy()
        {
            ApplyDefaultCursor();
            RestoreCursor();

            if (_canvas != null)
            {
                Destroy(_canvas.gameObject);
            }

            if (_ringTexture != null)
            {
                Destroy(_ringTexture);
            }

            if (_dotTexture != null)
            {
                Destroy(_dotTexture);
            }

            if (_ringArtTexture != null)
            {
                Destroy(_ringArtTexture);
            }

            foreach (var texture in _cursorTextures.Values)
            {
                if (texture != null)
                {
                    Destroy(texture);
                }
            }

            _cursorTextures.Clear();
        }

        private void BuildReticle()
        {
            // Its own canvas rather than a child of the HUD: the HUD canvases live in additive
            // scenes that load a frame late (CLAUDE.md), and the reticle must exist from frame one.
            // Parented to the player and built with its components in the constructor, exactly as
            // WeaponHudPresenter does it. The first version was a scene-root object with the
            // components added afterwards; it reported itself active, enabled and ordered and
            // still never drew a pixel (checked 2026-09-29 with a magenta test quad). The cause
            // was not isolated - this is the construction that is known to render.
            var canvasObject = new GameObject("AimReticleCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);
            _canvas = canvasObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = CanvasSortingOrder;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _canvasRect = canvasObject.GetComponent<RectTransform>();

            var rootObject = new GameObject("AimReticle", typeof(RectTransform));
            rootObject.transform.SetParent(_canvasRect, false);
            _root = rootObject.GetComponent<RectTransform>();
            _root.anchorMin = new Vector2(0.5f, 0.5f);
            _root.anchorMax = new Vector2(0.5f, 0.5f);
            _root.sizeDelta = Vector2.zero;

            _ringTexture = CreateRingTexture(RingTextureSize, 0.36f, 0.46f);
            _dotTexture = CreateRingTexture(32, 0f, 0.42f);
            var ringSprite = Sprite.Create(_ringTexture, new Rect(0f, 0f, RingTextureSize, RingTextureSize), new Vector2(0.5f, 0.5f), 100f);
            var dotSprite = Sprite.Create(_dotTexture, new Rect(0f, 0f, 32f, 32f), new Vector2(0.5f, 0.5f), 100f);

            // The 64 px file: the canvas ring is drawn larger than 32 px from 1080p up.
            _ringArtTexture = Heartforge.Gameplay.Shared.DebugSpriteFactory.LoadTextureFromProjectFile(RingArtPathLarge);

            if (_ringArtTexture != null)
            {
                var artSprite = Sprite.Create(_ringArtTexture, new Rect(0f, 0f, _ringArtTexture.width, _ringArtTexture.height), new Vector2(0.5f, 0.5f), 100f);
                _ringArt = CreateImage("RingArt", artSprite, ArtRingSize, Color.white);
            }

            // A dark copy one size up behind each bright part, so the reticle reads on the pale
            // stage floors as well as the dark ones. Inside the art it backs only the filled arc,
            // so the middle of the ring stays see-through.
            var arcSize = _ringArt != null ? ArtArcSize : RingSize;
            _ringBacking = CreateImage("RingBacking", ringSprite, arcSize + (_ringArt != null ? 3f : 5f), BackingColor);
            _ammoArc = CreateImage("AmmoArc", ringSprite, arcSize, ReadyColor);
            MakeMagazineFill(_ammoArc);

            if (_ringArt != null)
            {
                MakeMagazineFill(_ringBacking);
            }

            _dotBacking = CreateImage("DotBacking", dotSprite, DotSize + 4f, BackingColor);
            _dot = CreateImage("Dot", dotSprite, DotSize, ReadyColor);
        }

        private static void MakeMagazineFill(Image image)
        {
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Radial360;
            image.fillOrigin = (int)Image.Origin360.Top;
            image.fillClockwise = false;
        }

        private Image CreateImage(string name, Sprite sprite, float size, Color color)
        {
            var imageObject = new GameObject(name, typeof(RectTransform), typeof(Image));
            imageObject.transform.SetParent(_root, false);
            var image = imageObject.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            image.rectTransform.sizeDelta = new Vector2(size, size);
            return image;
        }

        // An anti-aliased ring (or, with inner 0, a disc) as a fraction of the texture's radius.
        private static Texture2D CreateRingTexture(int size, float innerFraction, float outerFraction)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[size * size];
            var centre = (size - 1) * 0.5f;
            var inner = innerFraction * size;
            var outer = outerFraction * size;

            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var distance = Mathf.Sqrt((x - centre) * (x - centre) + (y - centre) * (y - centre));
                    var alpha = Mathf.Clamp01(outer - distance + 0.5f);

                    if (inner > 0f)
                    {
                        alpha = Mathf.Min(alpha, Mathf.Clamp01(distance - inner + 0.5f));
                    }

                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            texture.hideFlags = HideFlags.DontSave;
            return texture;
        }

        private void LateUpdate()
        {
            if (_playerCombatController == null || _root == null)
            {
                return;
            }

            if (_camera == null)
            {
                _camera = Camera.main;
            }

            var menuOpen = IsPointerMenuOpen();
            var reader = InputReader;
            var usingGamepad = reader != null && reader.IsUsingGamepad;

            // The canvas reticle is the gamepad's; the mouse gets the hardware cursor below.
            _root.gameObject.SetActive(!menuOpen && (usingGamepad || _guest));

            if (menuOpen)
            {
                ApplyDefaultCursor();
                RestoreCursor();
                return;
            }

            var origin = (Vector2)_playerCombatController.transform.position;
            var screenPoint = ResolveAimScreenPoint(reader, usingGamepad, origin, out var worldPoint);
            var reloading = _playerCombatController.IsPrimaryReloading;
            var onTarget = !reloading && IsAimingAtEnemy(worldPoint);

            if (!usingGamepad && !_guest)
            {
                RestoreCursor();
                var fraction = reloading ? _playerCombatController.PrimaryReloadProgress : _playerCombatController.PrimaryAmmoNormalized;
                ApplyHardwareCursor(reloading ? 2 : onTarget ? 1 : 0, Mathf.RoundToInt(Mathf.Clamp01(fraction) * MagazineSteps));
                return;
            }

            if (!_guest)
            {
                ApplyDefaultCursor();
                HideCursor();
            }

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screenPoint, null, out var local))
            {
                _root.anchoredPosition = local;
            }

            var accent = onTarget ? TargetColor : _readyColor;

            _ammoArc.fillAmount = reloading ? _playerCombatController.PrimaryReloadProgress : _playerCombatController.PrimaryAmmoNormalized;
            // Ignored unless the backing is the art version's filled image.
            _ringBacking.fillAmount = _ammoArc.fillAmount;
            _ammoArc.color = reloading ? ReloadColor : accent;
            _dot.color = reloading ? ReloadColor : accent;

            var ringScale = onTarget ? TargetRingScale : 1f;
            _ammoArc.rectTransform.localScale = Vector3.one * ringScale;
            _ringBacking.rectTransform.localScale = Vector3.one * ringScale;

            if (_ringArt != null)
            {
                _ringArt.color = onTarget ? TargetArtTint : Color.white;
                _ringArt.rectTransform.localScale = Vector3.one * ringScale;
            }
        }

        // state: 0 ready, 1 on target, 2 reloading. step: 0..MagazineSteps of the arc.
        private void ApplyHardwareCursor(int state, int step)
        {
            var key = state * 100 + step;

            if (key == _appliedCursorKey)
            {
                return;
            }

            if (!_cursorArtLoaded)
            {
                LoadCursorArt();
            }

            if (!_cursorTextures.TryGetValue(key, out var texture) || texture == null)
            {
                texture = CreateCursorTexture(_cursorArt, _cursorSize, state == 2 ? ReloadColor : state == 1 ? TargetColor : ReadyColor, step / (float)MagazineSteps, state == 1);
                _cursorTextures[key] = texture;
            }

            // Hotspot at the ring's centre: (16, 16) or (32, 32).
            Heartforge.Input.PointerGate.SetCursorImage(texture, new Vector2(_cursorSize * 0.5f, _cursorSize * 0.5f), "reticle");
            _appliedCursorKey = key;
        }

        // Once, on the first hardware cursor (guests never get here). Without a usable file _cursorArt stays null
        // and the cursor is the drawn 32 px reticle.
        private void LoadCursorArt()
        {
            _cursorArtLoaded = true;
            var art = Screen.height >= LargeCursorScreenHeight
                ? _ringArtTexture
                : Heartforge.Gameplay.Shared.DebugSpriteFactory.LoadTextureFromProjectFile(RingArtPath);

            if (art == null)
            {
                return;
            }

            if (art.width == art.height)
            {
                _cursorSize = art.width;
                _cursorArt = art.GetPixels32();
            }

            if (art != _ringArtTexture)
            {
                Destroy(art);
            }
        }

        private void ApplyDefaultCursor()
        {
            if (_appliedCursorKey == -1)
            {
                return;
            }

            Heartforge.Input.PointerGate.ApplyDefaultCursor();
            _appliedCursorKey = -1;
        }

        // The same picture as the canvas reticle, drawn into a cursor-sized texture: the bright magazine
        // arc from the top counter-clockwise over a dark backing, and the centre dot. Over the ring art
        // (size x size, bottom row first) the arc is thinner and inside the steel ring, backed only where
        // it is filled, and on target the art turns red. Without the art the arc is the ring, with a full
        // backing ring, drawn tighter on target as the canvas version scales it.
        private static Texture2D CreateCursorTexture(Color32[] art, int size, Color accent, float fill, bool onTarget)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Point;
            var pixels = new Color32[size * size];
            var scale = size / (float)CursorSize;
            var centre = (size - 1) * 0.5f;
            var hasArt = art != null;
            var outer = (hasArt ? ArtArcOuter : onTarget ? 12.5f : 14.5f) * scale;
            var inner = outer - (hasArt ? ArtArcWidth : 3.2f) * scale;
            var pad = (hasArt ? 1f : 1.2f) * scale;
            var backingOuter = outer + pad;
            var backingInner = inner - pad;
            var dotRadius = (hasArt ? 1.8f : 2.2f) * scale;
            var dotBackingRadius = (hasArt ? 2.8f : 3.6f) * scale;

            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var dx = x - centre;
                    var dy = y - centre;
                    var distance = Mathf.Sqrt(dx * dx + dy * dy);
                    var color = new Color(0f, 0f, 0f, 0f);

                    // Angle measured from the top, counter-clockwise, 0..1 - the Image fill origin
                    // and direction the canvas reticle uses.
                    var angle = Mathf.Atan2(-dx, dy) / (Mathf.PI * 2f);

                    if (angle < 0f)
                    {
                        angle += 1f;
                    }

                    if (!hasArt || angle <= fill)
                    {
                        var backing = Mathf.Min(Mathf.Clamp01(backingOuter - distance + 0.5f), Mathf.Clamp01(distance - backingInner + 0.5f));
                        color = Color.Lerp(color, BackingColor, backing);
                        color.a = Mathf.Max(color.a, backing * BackingColor.a);
                    }

                    if (hasArt)
                    {
                        Color artColor = art[y * size + x];
                        color = Over(onTarget ? TintTowardsTarget(artColor) : artColor, color);
                    }

                    var ring = Mathf.Min(Mathf.Clamp01(outer - distance + 0.5f), Mathf.Clamp01(distance - inner + 0.5f));

                    if (ring > 0f && angle <= fill)
                    {
                        color = Color.Lerp(color, accent, ring);
                        color.a = Mathf.Max(color.a, ring * accent.a);
                    }

                    var dotBacking = Mathf.Clamp01(dotBackingRadius - distance + 0.5f);
                    color = Color.Lerp(color, BackingColor, dotBacking);
                    color.a = Mathf.Max(color.a, dotBacking * BackingColor.a);
                    var dot = Mathf.Clamp01(dotRadius - distance + 0.5f);
                    color = Color.Lerp(color, accent, dot);
                    color.a = Mathf.Max(color.a, dot);

                    pixels[y * size + x] = color;
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            texture.hideFlags = HideFlags.DontSave;
            return texture;
        }

        // Keeps the steel's shading but shifts it to the target red, brighter than a plain multiply would leave it.
        private static Color TintTowardsTarget(Color color)
        {
            var luminance = color.r * 0.3f + color.g * 0.59f + color.b * 0.11f;
            var red = new Color(
                Mathf.Min(1f, TargetColor.r * luminance * 1.6f),
                Mathf.Min(1f, TargetColor.g * luminance * 1.6f),
                Mathf.Min(1f, TargetColor.b * luminance * 1.6f),
                color.a);
            return Color.Lerp(color, red, 0.6f);
        }

        private static Color Over(Color top, Color bottom)
        {
            var alpha = top.a + bottom.a * (1f - top.a);

            if (alpha <= 0f)
            {
                return Color.clear;
            }

            var rgb = ((Vector4)top * top.a + (Vector4)bottom * (bottom.a * (1f - top.a))) / alpha;
            return new Color(rgb.x, rgb.y, rgb.z, alpha);
        }

        // Menus that are driven by the pointer. Pause, run-end and tutorial beats hold the
        // time-scale guard and the loadout panel has its own flag. The reward screen and the shop
        // are asked directly: their UIManager registrations point at a root that stays at alpha 0
        // while the visible content lives in the additive canvas scenes, so "is a blocking panel
        // visible" answered no with the reward cards on screen (checked 2026-09-29).
        private Heartforge.Gameplay.Cards.CardRewardController _rewardController;
        private Heartforge.Gameplay.Shop.ShopService _shopService;
        private float _nextServiceLookup;

        private bool IsPointerMenuOpen()
        {
            if (GameplayTimeScaleGuard.IsHeld || WeaponLoadoutPanelPresenter.IsOpen)
            {
                return true;
            }

            if ((_rewardController == null || _shopService == null) && Time.unscaledTime >= _nextServiceLookup)
            {
                _nextServiceLookup = Time.unscaledTime + 1f;
                _rewardController = _rewardController != null ? _rewardController : FindFirstObjectByType<Heartforge.Gameplay.Cards.CardRewardController>();
                _shopService = _shopService != null ? _shopService : FindFirstObjectByType<Heartforge.Gameplay.Shop.ShopService>();
            }

            if ((_rewardController != null && _rewardController.IsOpen) || (_shopService != null && _shopService.IsOpen))
            {
                return true;
            }

            var manager = UIManager.Instance;
            return manager != null && manager.HasBlockingPanelVisible;
        }

        private Vector2 ResolveAimScreenPoint(IInputReader reader, bool usingGamepad, Vector2 origin, out Vector2 worldPoint)
        {
            worldPoint = origin;

            if (reader == null || _camera == null)
            {
                return _camera != null ? (Vector2)_camera.WorldToScreenPoint(origin) : Vector2.zero;
            }

            // PlayerAimResolver reads Aim as a *screen position* in mouse mode and as a direction on
            // a stick - the same distinction that once made every gamepad shot fly at a screen
            // corner. Keeping both branches explicit here avoids repeating that mistake.
            if (usingGamepad)
            {
                var direction = reader.Aim;
                worldPoint = origin + (direction.sqrMagnitude > 0.01f ? direction.normalized : Vector2.right) * OrbitRadius;
                return _camera.WorldToScreenPoint(worldPoint);
            }

            var screen = reader.Aim;
            var world = _camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -_camera.transform.position.z));
            worldPoint = new Vector2(world.x, world.y);
            return screen;
        }

        private bool IsAimingAtEnemy(Vector2 aimPoint)
        {
            var count = Physics2D.OverlapCircleNonAlloc(aimPoint, _targetProbeRadius, _probeBuffer);

            for (var index = 0; index < count; index++)
            {
                var collider = _probeBuffer[index];

                if (collider == null)
                {
                    continue;
                }

                var receiver = (collider.attachedRigidbody != null ? collider.attachedRigidbody.GetComponent<CombatHitReceiver>() : null)
                    ?? collider.GetComponent<CombatHitReceiver>();

                if (receiver != null && receiver.IsAlive && receiver.gameObject != _playerCombatController.gameObject)
                {
                    return true;
                }
            }

            return false;
        }

        private void HideCursor()
        {
            if (_cursorHidden)
            {
                return;
            }

            Heartforge.Input.PointerGate.HiddenByGameplay = true;
            _cursorHidden = true;
        }

        private void RestoreCursor()
        {
            if (!_cursorHidden)
            {
                return;
            }

            // Restored on disable and whenever a menu opens, so the player is never left without
            // a pointer where one is needed.
            Heartforge.Input.PointerGate.HiddenByGameplay = false;
            _cursorHidden = false;
        }
    }
}
