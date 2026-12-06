using System.Collections.Generic;
using Heartforge.Gameplay.Resources;
using Heartforge.Gameplay.Waves;
using Heartforge.Input;
using Heartforge.UI;
using UnityEngine;

namespace Heartforge.Gameplay.Shared
{
    // TOWERS_AND_MAP Q15: the barricade sockets of the current layout. Between waves the player
    // stands at one and presses Interact: a barricade rises across that lane for Scrap (free while a
    // paid one stands lowered elsewhere), or a raised one lowers for nothing. Raised barricades are
    // solid and close their edge of the lane graph; a raise that would cut a gate off is refused.
    // Lives on the arena's visuals root, so a new stage builds a new set.
    public sealed class BarricadeSockets : MonoBehaviour, IInteractHandler
    {
        private const float InteractRadius = 1.15f;
        private const float BarricadeLength = 1.7f;
        private const float BarricadeThickness = 0.42f;
        private static readonly Color SocketTone = new Color(0.35f, 0.86f, 1f, 1f);
        private static readonly Color RaisedTone = new Color(0.24f, 0.3f, 0.38f, 1f);

        private readonly List<SocketView> _sockets = new List<SocketView>();
        private WaveManager _waveManager;
        private ResourceWalletService _wallet;
        private HeartforgeInputReader _reader;
        private Transform _player;
        private WorldBadge _prompt;
        private int _nearSocket = -1;
        private string _mirroredBarricades;

        private void Start()
        {
            if (!ArenaLayoutRuntime.BarricadesAvailable)
            {
                enabled = false;
                return;
            }

            _waveManager = FindFirstObjectByType<WaveManager>();
            _wallet = FindFirstObjectByType<ResourceWalletService>();
            var player = FindFirstObjectByType<Heartforge.Gameplay.Player.PlayerController>();
            _player = player != null ? player.transform : null;

            // The reader in the player's scene - MainMenu carries one too (CLAUDE.md).
            foreach (var reader in FindObjectsByType<HeartforgeInputReader>(FindObjectsSortMode.None))
            {
                if (_reader == null || (_waveManager != null && reader.gameObject.scene == _waveManager.gameObject.scene))
                {
                    _reader = reader;
                }
            }

            var variant = ArenaLayoutRuntime.Variant;

            for (var socket = 0; socket < variant.SocketCount; socket++)
            {
                _sockets.Add(new SocketView(transform, socket, variant.SocketPosition(socket), variant.SocketAcross(socket)));
            }

            _prompt = new WorldBadge(transform, "BarricadePrompt", 0.34f, 0.034f);
            _prompt.Hide();

            if (_reader != null)
            {
                _reader.InteractPressed += OnInteractPressed;
            }

            InteractRouter.Register(this);
            ArenaLayoutRuntime.Changed += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            if (_reader != null)
            {
                _reader.InteractPressed -= OnInteractPressed;
            }

            InteractRouter.Unregister(this);
            ArenaLayoutRuntime.Changed -= Refresh;
            _prompt?.Destroy();
        }

        private void OnInteractPressed()
        {
            InteractRouter.Dispatch();
        }

        public InteractPriority InteractPriority => InteractPriority.Barricade;

        public bool CanHandleInteract => _nearSocket >= 0 && IsIntermission;

        private bool IsIntermission => _waveManager != null && _waveManager.State == WaveState.Intermission;

        public void HandleInteract()
        {
            var socket = _nearSocket;

            if (socket < 0)
            {
                return;
            }

            // Online, the host raises and lowers them (COOP_ONLINE step 5); this copy shows what it did.
            var follower = Heartforge.Gameplay.Coop.Online.NetSession.IsFollower;
            var avatar = Heartforge.Gameplay.Coop.Online.NetAvatar.Local;

            if (ArenaLayoutRuntime.IsRaised(socket))
            {
                if (follower)
                {
                    avatar?.RequestBarricadeRpc(socket, false, 0);
                    return;
                }

                ArenaLayoutRuntime.Lower(socket);
                return;
            }

            if (ArenaLayoutRuntime.CanRaise(socket) != ArenaLayoutRuntime.RaiseRefusal.None)
            {
                return;
            }

            var cost = ArenaLayoutRuntime.NextRaiseCost;

            if (cost > 0 && (_wallet == null || !_wallet.TrySpend(cost)))
            {
                return;
            }

            if (follower)
            {
                avatar?.RequestBarricadeRpc(socket, true, cost);
                return;
            }

            ArenaLayoutRuntime.Raise(socket, cost > 0);
            Debug.Log("[Arena] barricade raised on socket " + socket + (cost > 0 ? " for " + cost + " Scrap" : " (moved)")
                + ", " + ArenaLayoutRuntime.RaisedCount + "/" + ArenaLayoutRuntime.MaxBarricades);
        }

        private void Update()
        {
            var host = Heartforge.Gameplay.Coop.Online.NetSession.IsFollower ? Heartforge.Gameplay.Coop.Online.NetAvatar.Host : null;

            if (host != null && host.Barricades != _mirroredBarricades && ArenaLayoutRuntime.MirrorBarricades(host.Barricades))
            {
                _mirroredBarricades = host.Barricades;
            }

            _nearSocket = -1;

            if (_player == null || !IsIntermission)
            {
                _prompt.Hide();
                return;
            }

            var best = InteractRadius;

            for (var index = 0; index < _sockets.Count; index++)
            {
                var distance = Vector2.Distance(_player.position, _sockets[index].Position);

                if (distance < best)
                {
                    best = distance;
                    _nearSocket = index;
                }
            }

            if (_nearSocket < 0)
            {
                _prompt.Hide();
                return;
            }

            _prompt.Show((Vector3)(_sockets[_nearSocket].Position + Vector2.up * 0.9f), DescribePrompt(_nearSocket, out var tone), tone);
        }

        private string DescribePrompt(int socket, out Color tone)
        {
            var key = Heartforge.UI.Cards.CardScreenGlyphs.Key(_reader, "Gameplay", "Interact", "Y", "E");
            var count = "  ·  " + ArenaLayoutRuntime.RaisedCount + "/" + ArenaLayoutRuntime.MaxBarricades;
            tone = SocketTone;

            if (ArenaLayoutRuntime.IsRaised(socket))
            {
                return key + LocalizationService.Resolve("  Lower barricade (free)", "  Barrikade senken (kostenlos)") + count;
            }

            switch (ArenaLayoutRuntime.CanRaise(socket))
            {
                case ArenaLayoutRuntime.RaiseRefusal.Limit:
                    tone = MenuKit.Worse;
                    return LocalizationService.Resolve("All barricades stand - lower one first", "Alle Barrikaden stehen - erst eine senken") + count;
                case ArenaLayoutRuntime.RaiseRefusal.CutsGate:
                    tone = MenuKit.Worse;
                    return LocalizationService.Resolve("A gate would have no way left", "Ein Tor hätte keinen Weg mehr");
            }

            var cost = ArenaLayoutRuntime.NextRaiseCost;
            return key + LocalizationService.Resolve("  Raise barricade", "  Barrikade errichten")
                + (cost > 0 ? "  ·  " + cost + LocalizationService.Resolve(" Scrap", " Schrott") : LocalizationService.Resolve("  ·  free", "  ·  kostenlos")) + count;
        }

        private void Refresh()
        {
            for (var index = 0; index < _sockets.Count; index++)
            {
                _sockets[index].Apply(ArenaLayoutRuntime.IsRaised(index));
            }
        }

        // Asset 148: barricade_set.png, the open socket in the left half, the raised barricade in the
        // right, each centred in its 512 px cell with the posts 480 px apart outside to outside - 2 units
        // here, so they stand just past the ends of the 1.7-unit barricade. Without the file the posts,
        // bar and slab below are drawn instead.
        private const string BarricadeSetPath = "Assets/Art/Environment/Arena/barricade_set.png";
        private const float ArtPixelsPerUnit = 240f;

        // A socket: two posts and a faint bar while open; a solid barricade across the lane once raised.
        private sealed class SocketView
        {
            private readonly GameObject _marker;
            private readonly GameObject _barricade;

            public SocketView(Transform parent, int index, Vector2 position, Vector2 across)
            {
                Position = position;
                var angle = Mathf.Atan2(across.y, across.x) * Mathf.Rad2Deg;
                var socketArt = DebugSpriteFactory.LoadProjectAtlasCellSprite(BarricadeSetPath, 0, 0, 2, 1, ArtPixelsPerUnit);
                var raisedArt = DebugSpriteFactory.LoadProjectAtlasCellSprite(BarricadeSetPath, 1, 0, 2, 1, ArtPixelsPerUnit);
                _marker = new GameObject("BarricadeSocket_" + index);
                _marker.transform.SetParent(parent, false);
                _marker.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, angle));
                var bar = _marker.AddComponent<SpriteRenderer>();
                bar.sprite = DebugSpriteFactory.CreateSquare(DebugSpriteFactory.UnitPixelsPerUnit);
                bar.color = new Color(SocketTone.r, SocketTone.g, SocketTone.b, 0.35f);
                bar.sortingOrder = -6;
                _marker.transform.localScale = new Vector3(BarricadeLength, 0.08f, 1f);

                if (socketArt != null)
                {
                    bar.sprite = socketArt;
                    bar.color = Color.white;
                    _marker.transform.localScale = Vector3.one;
                }

                for (var side = -1; side <= 1 && socketArt == null; side += 2)
                {
                    var post = new GameObject("Post");
                    post.transform.SetParent(parent, false);
                    post.transform.position = position + across * (BarricadeLength * 0.5f * side);
                    post.transform.localScale = Vector3.one * 0.26f;
                    var renderer = post.AddComponent<SpriteRenderer>();
                    renderer.sprite = DebugSpriteFactory.ResolveSoftShadowSprite();
                    renderer.color = SocketTone;
                    renderer.sortingOrder = -5;
                }

                _barricade = new GameObject("Barricade_" + index);
                _barricade.transform.SetParent(parent, false);
                _barricade.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, angle));
                var body = _barricade.AddComponent<SpriteRenderer>();
                body.sprite = DebugSpriteFactory.CreateSquare(DebugSpriteFactory.UnitPixelsPerUnit);
                body.color = RaisedTone;
                body.sortingOrder = -4;
                _barricade.transform.localScale = new Vector3(BarricadeLength, BarricadeThickness, 1f);
                var collider = _barricade.AddComponent<BoxCollider2D>();
                collider.size = Vector2.one;

                if (raisedArt != null)
                {
                    // Same footprint as the slab: the collider carries the size the scale gave it.
                    body.sprite = raisedArt;
                    body.color = Color.white;
                    _barricade.transform.localScale = Vector3.one;
                    collider.size = new Vector2(BarricadeLength, BarricadeThickness);
                    _barricade.SetActive(false);
                    return;
                }

                var edge = new GameObject("Edge");
                edge.transform.SetParent(_barricade.transform, false);
                edge.transform.localScale = new Vector3(1f, 0.2f, 1f);
                var edgeRenderer = edge.AddComponent<SpriteRenderer>();
                edgeRenderer.sprite = body.sprite;
                edgeRenderer.color = SocketTone;
                edgeRenderer.sortingOrder = -3;
                _barricade.SetActive(false);
            }

            public Vector2 Position { get; }

            public void Apply(bool raised)
            {
                _marker.SetActive(!raised);
                _barricade.SetActive(raised);
            }
        }
    }
}
