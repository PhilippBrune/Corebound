using System.Collections.Generic;
using Heartforge.Gameplay.Bosses;
using Heartforge.Gameplay.Shared;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Heartforge.Gameplay.Coop.Online
{
    // Beta pack (owner, 2026-11-24): a boss's warnings on every PC. The host looks at what its bosses
    // have drawn beside them - the shape telegraph, the signature attacks' discs, rings, lanes and crates
    // (BossArenaMarks) - twenty times a second and sends each sprite that changed or went; a client draws
    // the same sprites, and a solid one (a Junk Rain crate) blocks there as on the host. What they hit
    // is still the host's to decide (BossSignatureRunner.Players).
    public sealed class NetBossMarks : MonoBehaviour
    {
        private const float SendSeconds = 0.05f;
        private const int MaxPerMessage = 64;
        private static readonly string[] MarkNames = { "BossMark", "BossJunkCrate", "BossShapeTelegraph" };

        private static NetBossMarks s_instance;

        // For the test logs: the boss sprites drawn on this client right now.
        public static int DrawnCount => s_instance != null ? s_instance._drawn.Count : 0;

        // Host: what each sprite looked like when it was last sent.
        private readonly Dictionary<int, NetMark> _sent = new Dictionary<int, NetMark>();
        private readonly HashSet<int> _seen = new HashSet<int>();
        private readonly HashSet<Transform> _parents = new HashSet<Transform>();
        private readonly List<NetMark> _changed = new List<NetMark>();
        private readonly List<int> _gone = new List<int>();
        private readonly List<SpriteRenderer> _buffer = new List<SpriteRenderer>();
        private float _nextSend;

        // Client: the host's sprites as drawn here.
        private readonly Dictionary<int, SpriteRenderer> _drawn = new Dictionary<int, SpriteRenderer>();

        private void Awake()
        {
            s_instance = this;
        }

        private void Update()
        {
            if (NetSession.IsHost)
            {
                TickHost();
            }
            else if (!NetSession.IsRunning && _drawn.Count > 0)
            {
                Clear();
            }
        }

        private void TickHost()
        {
            if (Time.unscaledTime < _nextSend || NetAvatar.Local == null)
            {
                return;
            }

            _nextSend = Time.unscaledTime + SendSeconds;
            _parents.Clear();
            _seen.Clear();
            _changed.Clear();
            _gone.Clear();

            foreach (var boss in FindObjectsByType<BossRuntimeController>(FindObjectsSortMode.None))
            {
                if (boss.transform.parent != null)
                {
                    _parents.Add(boss.transform.parent);
                }
            }

            // ENEMY_REWORK_2026-11-24: the normal enemies' lines, shells and lanes too.
            if (Heartforge.Gameplay.Enemies.EnemyMarks.ExistingRoot != null)
            {
                _parents.Add(Heartforge.Gameplay.Enemies.EnemyMarks.ExistingRoot);
            }

            foreach (var parent in _parents)
            {
                for (var index = 0; index < parent.childCount; index++)
                {
                    var child = parent.GetChild(index);

                    if (child.gameObject.activeInHierarchy && IsMark(child.name))
                    {
                        Collect(child);
                    }
                }
            }

            foreach (var id in _sent.Keys)
            {
                if (!_seen.Contains(id))
                {
                    _gone.Add(id);
                }
            }

            foreach (var id in _gone)
            {
                _sent.Remove(id);
            }

            for (var start = 0; start < Mathf.Max(_changed.Count, _gone.Count); start += MaxPerMessage)
            {
                NetAvatar.Local.BossMarksRpc(Slice(_changed, start), Slice(_gone, start));
            }
        }

        private void Collect(Transform mark)
        {
            mark.GetComponentsInChildren(false, _buffer);

            foreach (var renderer in _buffer)
            {
                if (!renderer.enabled || renderer.sprite == null)
                {
                    continue;
                }

                var id = renderer.GetInstanceID();
                _seen.Add(id);
                var now = Snapshot(renderer, id);

                if (!_sent.TryGetValue(id, out var before) || !Same(before, now))
                {
                    _sent[id] = now;
                    _changed.Add(now);
                }
            }
        }

        private static bool IsMark(string name)
        {
            foreach (var prefix in MarkNames)
            {
                if (name.StartsWith(prefix, System.StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static NetMark Snapshot(SpriteRenderer renderer, int id)
        {
            var sprite = renderer.sprite;
            var kind = sprite == BossArenaMarks.ResolveDisc() ? NetMark.DiscSprite : NetMark.UnitSprite;
            var path = kind == NetMark.UnitSprite && sprite != BossArenaMarks.ResolveUnit() ? DebugSpriteFactory.PathOf(sprite) : null;
            var transform = renderer.transform;
            return new NetMark
            {
                Id = id,
                Position = transform.position,
                Angle = transform.eulerAngles.z,
                Scale = transform.lossyScale,
                Colour = (Color32)renderer.color,
                Layer = renderer.sortingLayerID,
                Order = (short)renderer.sortingOrder,
                Sprite = path != null ? NetMark.PathSprite : kind,
                Path = new FixedString128Bytes(path ?? string.Empty),
                Solid = SolidSize(renderer),
            };
        }

        // The world width of a square that blocks movement and shots (a crate); 0 for a picture only.
        private static float SolidSize(SpriteRenderer renderer)
        {
            var box = renderer.GetComponent<BoxCollider2D>();
            return box != null && box.enabled && !box.isTrigger ? box.size.x * Mathf.Abs(renderer.transform.lossyScale.x) : 0f;
        }

        private static bool Same(NetMark a, NetMark b)
        {
            return (a.Position - b.Position).sqrMagnitude < 1e-6f && Mathf.Abs(Mathf.DeltaAngle(a.Angle, b.Angle)) < 0.1f
                && (a.Scale - b.Scale).sqrMagnitude < 1e-6f && a.Colour.Equals(b.Colour) && a.Layer == b.Layer && a.Order == b.Order
                && a.Sprite == b.Sprite && a.Path.Equals(b.Path) && Mathf.Approximately(a.Solid, b.Solid);
        }

        private static T[] Slice<T>(List<T> list, int start) => start < list.Count ? list.GetRange(start, Mathf.Min(MaxPerMessage, list.Count - start)).ToArray() : System.Array.Empty<T>();

        // ---- Client -----------------------------------------------------------------------------------

        public static void Draw(NetMark[] marks, int[] gone)
        {
            if (s_instance != null)
            {
                s_instance.Apply(marks, gone);
            }
        }

        private void Apply(NetMark[] marks, int[] gone)
        {
            foreach (var id in gone)
            {
                if (_drawn.TryGetValue(id, out var renderer))
                {
                    _drawn.Remove(id);

                    if (renderer != null)
                    {
                        BossArenaMarks.Remove(renderer.gameObject);
                    }
                }
            }

            foreach (var mark in marks)
            {
                // A scene change took the drawn ones with it.
                if (!_drawn.TryGetValue(mark.Id, out var renderer) || renderer == null)
                {
                    renderer = new GameObject("NetBossMark").AddComponent<SpriteRenderer>();
                    _drawn[mark.Id] = renderer;
                }

                var art = mark.Sprite == NetMark.PathSprite ? DebugSpriteFactory.LoadProjectSprite(mark.Path.ToString()) : null;
                renderer.sprite = art != null ? art : mark.Sprite == NetMark.DiscSprite ? BossArenaMarks.ResolveDisc() : BossArenaMarks.ResolveUnit();
                var transform = renderer.transform;
                transform.SetPositionAndRotation(mark.Position, Quaternion.Euler(0f, 0f, mark.Angle));
                transform.localScale = new Vector3(mark.Scale.x, mark.Scale.y, 1f);
                renderer.color = mark.Colour;
                renderer.sortingLayerID = mark.Layer;
                renderer.sortingOrder = mark.Order;

                if (mark.Solid > 0f)
                {
                    renderer.gameObject.GetOrAdd<BoxCollider2D>().size = Vector2.one * (mark.Solid / Mathf.Max(0.01f, Mathf.Abs(mark.Scale.x)));
                }
            }
        }

        private void Clear()
        {
            foreach (var renderer in _drawn.Values)
            {
                if (renderer != null)
                {
                    BossArenaMarks.Remove(renderer.gameObject);
                }
            }

            _drawn.Clear();
        }
    }

    // One sprite a boss drew on the host.
    public struct NetMark : INetworkSerializable
    {
        public const byte UnitSprite = 0;
        public const byte DiscSprite = 1;
        public const byte PathSprite = 2;

        public int Id;
        public Vector2 Position;
        public float Angle;
        public Vector2 Scale;
        public Color32 Colour;
        public int Layer;
        public short Order;
        public byte Sprite;
        public FixedString128Bytes Path;
        public float Solid;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Id);
            serializer.SerializeValue(ref Position);
            serializer.SerializeValue(ref Angle);
            serializer.SerializeValue(ref Scale);
            serializer.SerializeValue(ref Colour);
            serializer.SerializeValue(ref Layer);
            serializer.SerializeValue(ref Order);
            serializer.SerializeValue(ref Sprite);
            serializer.SerializeValue(ref Path);
            serializer.SerializeValue(ref Solid);
        }
    }
}
