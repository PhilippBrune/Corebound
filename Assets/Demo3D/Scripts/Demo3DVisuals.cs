using System.Collections.Generic;
using Heartforge.Gameplay.Shared;
using UnityEngine;

namespace Heartforge.Demo3D
{
    // Turns the game's 2D sprites into 3D-scene pieces: camera-facing billboards for everything that
    // stands (characters, towers, the Core crystal), flat quads for what lies on the floor (shots,
    // pads, blob shadows), and small mesh helpers for the arena geometry.
    public static class Demo3DVisuals
    {
        private static Material s_lit;
        private static Material s_billboard;
        private static Material s_glow;
        private static Material s_soft;
        private static readonly Dictionary<Texture, Material> BillboardMaterials = new Dictionary<Texture, Material>();
        private static readonly Dictionary<Texture, Material> SoftMaterials = new Dictionary<Texture, Material>();
        private static readonly Dictionary<string, Mesh> QuadMeshes = new Dictionary<string, Mesh>();

        public static void Init(Material lit, Material billboard, Material glow, Material soft)
        {
            s_lit = lit;
            s_billboard = billboard;
            s_glow = glow;
            s_soft = soft;
            BillboardMaterials.Clear();
            SoftMaterials.Clear();
            QuadMeshes.Clear();
        }

        public static Vector3 World(Vector2 point, float height = 0f) => new Vector3(point.x, height, point.y);

        public static Vector2 Plane(Vector3 point) => new Vector2(point.x, point.z);

        public static Sprite LoadSprite(string path, float longerSide)
        {
            var sprite = DebugSpriteFactory.LoadProjectSpriteTrimmed(path, longerSide);

            if (sprite == null)
            {
                Debug.LogWarning("[Demo3D] sprite missing: " + path);
            }

            return sprite;
        }

        public static Sprite LoadSpriteRect(string path, Rect rect, float longerSide)
        {
            return DebugSpriteFactory.LoadProjectSpriteRect(path, rect, Mathf.Max(rect.width, rect.height) / longerSide);
        }

        // A repeatable texture cut out of an atlas (pixel rect, origin bottom-left).
        public static Texture2D Crop(string path, RectInt rect)
        {
            var source = DebugSpriteFactory.LoadTextureFromProjectFile(path);

            if (source == null)
            {
                Debug.LogWarning("[Demo3D] texture missing: " + path);
                return null;
            }

            var texture = new Texture2D(rect.width, rect.height, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
                name = source.name + "_crop"
            };
            texture.SetPixels(source.GetPixels(rect.x, rect.y, rect.width, rect.height));
            texture.Apply(true);
            Object.Destroy(source);
            return texture;
        }

        public static Material Lit(Color color, Texture texture = null, float smoothness = 0.25f)
        {
            var material = new Material(s_lit) { color = color, mainTexture = texture };
            material.SetFloat("_Smoothness", smoothness);
            return material;
        }

        public static Material Glow(Color color) => new Material(s_glow) { color = color };

        // Transparent, unlit: lanes, blob shadows, decals. A new material per call; callers keep it.
        public static Material Soft(Color color, Texture texture = null) => new Material(s_soft) { color = color, mainTexture = texture };

        private static Material SoftMaterial(Texture texture)
        {
            if (!SoftMaterials.TryGetValue(texture, out var material))
            {
                material = Soft(Color.white, texture);
                SoftMaterials[texture] = material;
            }

            return material;
        }

        private static Material BillboardMaterial(Texture texture)
        {
            if (!BillboardMaterials.TryGetValue(texture, out var material))
            {
                material = new Material(s_billboard) { mainTexture = texture };
                BillboardMaterials[texture] = material;
            }

            return material;
        }

        // A standing sprite: pivot at its feet (pivotY 0) or its middle (0.5), always facing the camera.
        public static Transform Billboard(Transform parent, string name, Sprite sprite, float pivotY = 0f, Material material = null)
        {
            var visual = Quad(parent, name, sprite, false, pivotY, material);

            if (visual != null)
            {
                visual.gameObject.AddComponent<Billboard>();
            }

            return visual;
        }

        // A sprite lying on the floor at the given height, its right pointing along +x.
        public static Transform Flat(Transform parent, string name, Sprite sprite, float height, Material material = null)
        {
            var visual = Quad(parent, name, sprite, true, 0.5f, material);

            if (visual != null)
            {
                visual.localPosition = new Vector3(0f, height, 0f);
            }

            return visual;
        }

        public static Transform Quad(Transform parent, string name, Sprite sprite, bool flat, float pivotY, Material material = null)
        {
            if (sprite == null)
            {
                return null;
            }

            var visual = new GameObject(name).transform;
            visual.SetParent(parent, false);
            visual.gameObject.AddComponent<MeshFilter>().sharedMesh = QuadMesh(sprite, flat, pivotY);
            var renderer = visual.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material != null ? material : flat ? SoftMaterial(sprite.texture) : BillboardMaterial(sprite.texture);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return visual;
        }

        private static Mesh QuadMesh(Sprite sprite, bool flat, float pivotY)
        {
            var key = sprite.GetInstanceID() + (flat ? "f" : "b") + pivotY;

            if (QuadMeshes.TryGetValue(key, out var cached))
            {
                return cached;
            }

            var rect = sprite.rect;
            var width = rect.width / sprite.pixelsPerUnit;
            var height = rect.height / sprite.pixelsPerUnit;
            var bottom = -height * pivotY;
            var corners = new[]
            {
                new Vector2(-width * 0.5f, bottom), new Vector2(width * 0.5f, bottom),
                new Vector2(width * 0.5f, bottom + height), new Vector2(-width * 0.5f, bottom + height)
            };
            var texture = sprite.texture;
            var u0 = rect.xMin / texture.width;
            var u1 = rect.xMax / texture.width;
            var v0 = rect.yMin / texture.height;
            var v1 = rect.yMax / texture.height;
            var mesh = new Mesh { name = sprite.name + "_quad" };
            mesh.SetVertices(System.Array.ConvertAll(corners, corner => flat ? new Vector3(corner.x, 0f, corner.y) : new Vector3(corner.x, corner.y, 0f)));
            mesh.SetUVs(0, new[] { new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1) });
            mesh.SetTriangles(new[] { 0, 3, 2, 0, 2, 1 }, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            QuadMeshes[key] = mesh;
            return mesh;
        }

        // A cube without its collider (the demo has no physics).
        public static Transform Box(Transform parent, string name, Vector3 center, Vector3 size, Material material, float yaw = 0f)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(box.GetComponent<Collider>());
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.SetLocalPositionAndRotation(center, Quaternion.Euler(0f, yaw, 0f));
            box.transform.localScale = size;
            box.GetComponent<MeshRenderer>().sharedMaterial = material;
            return box.transform;
        }

        public static Transform Cylinder(Transform parent, string name, Vector3 center, float diameter, float height, Material material)
        {
            var cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(cylinder.GetComponent<Collider>());
            cylinder.name = name;
            cylinder.transform.SetParent(parent, false);
            cylinder.transform.localPosition = center;
            cylinder.transform.localScale = new Vector3(diameter, height * 0.5f, diameter);
            cylinder.GetComponent<MeshRenderer>().sharedMaterial = material;
            return cylinder.transform;
        }

        public static Transform MeshObject(Transform parent, string name, Mesh mesh, Material material, bool castShadows = true)
        {
            var host = new GameObject(name);
            host.transform.SetParent(parent, false);
            host.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = host.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return host.transform;
        }
    }

    // Faces the demo camera every frame (rotation only, so a flipped x scale survives).
    public sealed class Billboard : MonoBehaviour
    {
        public static Transform Camera;

        private void LateUpdate()
        {
            if (Camera != null)
            {
                transform.rotation = Camera.rotation;
            }
        }
    }

    // Collects quads and triangles; each face is wound so that it faces `normal`.
    public sealed class MeshBuilder
    {
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<int> _triangles = new List<int>();

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector2 uvA, Vector2 uvB, Vector2 uvC, Vector2 uvD)
        {
            var start = _vertices.Count;
            _vertices.AddRange(new[] { a, b, c, d });
            _uvs.AddRange(new[] { uvA, uvB, uvC, uvD });
            var facing = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) >= 0f;
            _triangles.AddRange(facing
                ? new[] { start, start + 1, start + 2, start, start + 2, start + 3 }
                : new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Vector2 uvA, Vector2 uvB, Vector2 uvC)
        {
            var start = _vertices.Count;
            _vertices.AddRange(new[] { a, b, c });
            _uvs.AddRange(new[] { uvA, uvB, uvC });
            var facing = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) >= 0f;
            _triangles.AddRange(facing ? new[] { start, start + 1, start + 2 } : new[] { start, start + 2, start + 1 });
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(_vertices);
            mesh.SetUVs(0, _uvs);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
