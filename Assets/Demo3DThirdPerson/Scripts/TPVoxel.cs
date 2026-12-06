using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Heartforge.Demo3DTP
{
    // Turns a top-down sprite into a voxel model: the sprite is box-filtered down to a small grid, every
    // opaque cell becomes a column of cubes (taller toward the middle of the silhouette, so the figure
    // reads as a body, not a cut-out), and the whole thing is one mesh. The sprite lies on the ground
    // the way the 2D game draws it from above: image x is local x, image y is local z, height is y.
    // Each cube carries its cell's colour as vertex colour and as a UV into a point-filtered texture of
    // the grid - URP's Lit shader ignores vertex colour, and the particle shaders that read it cast no
    // shadows.
    public static class TPVoxel
    {
        public sealed class Grid
        {
            public int Width;
            public int Height;
            public Color32[] Colors;
            public int[] Heights; // cubes per cell, 0 = empty

            public int CubeCount
            {
                get
                {
                    var total = 0;

                    foreach (var height in Heights)
                    {
                        total += height;
                    }

                    return total;
                }
            }
        }

        public sealed class Model
        {
            public Mesh Mesh;
            public Material Material;
            public int Cubes;
        }

        private const float Brightness = 1.8f;

        private static readonly Dictionary<Sprite, Model> Cache = new Dictionary<Sprite, Model>();

        // Box filter to at most longSide cells on the longer side. A cell is opaque when its mean alpha
        // reaches alphaThreshold; its colour is the alpha-weighted mean of its pixels.
        public static Grid Downsample(Color32[] pixels, int width, int height, int longSide, float alphaThreshold = 0.5f)
        {
            var step = Mathf.Max(1f, Mathf.Max(width, height) / (float)Mathf.Max(1, longSide));
            var gridWidth = Mathf.Max(1, Mathf.RoundToInt(width / step));
            var gridHeight = Mathf.Max(1, Mathf.RoundToInt(height / step));
            var grid = new Grid { Width = gridWidth, Height = gridHeight, Colors = new Color32[gridWidth * gridHeight], Heights = new int[gridWidth * gridHeight] };

            for (var cellY = 0; cellY < gridHeight; cellY++)
            {
                for (var cellX = 0; cellX < gridWidth; cellX++)
                {
                    var x0 = Mathf.FloorToInt(cellX * width / (float)gridWidth);
                    var x1 = Mathf.Max(x0 + 1, Mathf.FloorToInt((cellX + 1) * width / (float)gridWidth));
                    var y0 = Mathf.FloorToInt(cellY * height / (float)gridHeight);
                    var y1 = Mathf.Max(y0 + 1, Mathf.FloorToInt((cellY + 1) * height / (float)gridHeight));
                    float r = 0f, g = 0f, b = 0f, alpha = 0f;
                    var count = 0;

                    for (var y = y0; y < y1 && y < height; y++)
                    {
                        for (var x = x0; x < x1 && x < width; x++)
                        {
                            var pixel = pixels[y * width + x];
                            var weight = pixel.a / 255f;
                            r += pixel.r * weight;
                            g += pixel.g * weight;
                            b += pixel.b * weight;
                            alpha += weight;
                            count++;
                        }
                    }

                    var index = cellY * gridWidth + cellX;

                    if (count == 0 || alpha / count < alphaThreshold)
                    {
                        continue;
                    }

                    grid.Colors[index] = new Color32((byte)(r / alpha), (byte)(g / alpha), (byte)(b / alpha), 255);
                    grid.Heights[index] = 1;
                }
            }

            return grid;
        }

        // Column heights from the silhouette: 1 at the rim, one more per cell inward, up to maxDepth.
        public static void Dome(Grid grid, int maxDepth)
        {
            var distance = new int[grid.Heights.Length];

            for (var index = 0; index < distance.Length; index++)
            {
                distance[index] = grid.Heights[index] > 0 ? int.MaxValue / 2 : 0;
            }

            // Two-pass city-block distance to the nearest empty cell (outside the grid counts as empty).
            for (var y = 0; y < grid.Height; y++)
            {
                for (var x = 0; x < grid.Width; x++)
                {
                    var index = y * grid.Width + x;

                    if (distance[index] == 0)
                    {
                        continue;
                    }

                    var left = x > 0 ? distance[index - 1] : 0;
                    var down = y > 0 ? distance[index - grid.Width] : 0;
                    distance[index] = Mathf.Min(distance[index], Mathf.Min(left, down) + 1);
                }
            }

            for (var y = grid.Height - 1; y >= 0; y--)
            {
                for (var x = grid.Width - 1; x >= 0; x--)
                {
                    var index = y * grid.Width + x;

                    if (distance[index] == 0)
                    {
                        continue;
                    }

                    var right = x < grid.Width - 1 ? distance[index + 1] : 0;
                    var up = y < grid.Height - 1 ? distance[index + grid.Width] : 0;
                    distance[index] = Mathf.Min(distance[index], Mathf.Min(right, up) + 1);
                    grid.Heights[index] = Mathf.Clamp(distance[index], 1, maxDepth);
                }
            }
        }

        // One mesh of all cubes; faces between two filled cubes are left out. Centred on x and z, its
        // base at y = 0. cubes: how many cubes it holds (the sum of the column heights).
        public static Mesh BuildMesh(Grid grid, float cellSize, float cubeHeight, out int cubes)
        {
            var vertices = new List<Vector3>();
            var colors = new List<Color32>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            var offset = new Vector3(-grid.Width * cellSize * 0.5f, 0f, -grid.Height * cellSize * 0.5f);
            cubes = 0;

            for (var y = 0; y < grid.Height; y++)
            {
                for (var x = 0; x < grid.Width; x++)
                {
                    var height = grid.Heights[y * grid.Width + x];
                    var color = grid.Colors[y * grid.Width + x];
                    var uv = new Vector2((x + 0.5f) / grid.Width, (y + 0.5f) / grid.Height);

                    for (var level = 0; level < height; level++)
                    {
                        cubes++;
                        var min = offset + new Vector3(x * cellSize, level * cubeHeight, y * cellSize);
                        var max = min + new Vector3(cellSize, cubeHeight, cellSize);

                        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
                        {
                            var start = vertices.Count;
                            vertices.Add(a);
                            vertices.Add(b);
                            vertices.Add(c);
                            vertices.Add(d);

                            for (var corner = 0; corner < 4; corner++)
                            {
                                colors.Add(color);
                                uvs.Add(uv);
                            }

                            triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                        }

                        // Each face wound clockwise seen from outside (Unity's front face).
                        if (HeightAt(grid, x - 1, y) <= level)
                        {
                            Face(new Vector3(min.x, min.y, max.z), new Vector3(min.x, max.y, max.z), new Vector3(min.x, max.y, min.z), new Vector3(min.x, min.y, min.z));
                        }

                        if (HeightAt(grid, x + 1, y) <= level)
                        {
                            Face(new Vector3(max.x, min.y, min.z), new Vector3(max.x, max.y, min.z), new Vector3(max.x, max.y, max.z), new Vector3(max.x, min.y, max.z));
                        }

                        if (HeightAt(grid, x, y - 1) <= level)
                        {
                            Face(new Vector3(min.x, min.y, min.z), new Vector3(min.x, max.y, min.z), new Vector3(max.x, max.y, min.z), new Vector3(max.x, min.y, min.z));
                        }

                        if (HeightAt(grid, x, y + 1) <= level)
                        {
                            Face(new Vector3(max.x, min.y, max.z), new Vector3(max.x, max.y, max.z), new Vector3(min.x, max.y, max.z), new Vector3(min.x, min.y, max.z));
                        }

                        if (level == height - 1)
                        {
                            Face(new Vector3(min.x, max.y, min.z), new Vector3(min.x, max.y, max.z), new Vector3(max.x, max.y, max.z), new Vector3(max.x, max.y, min.z));
                        }

                        if (level == 0)
                        {
                            Face(new Vector3(min.x, min.y, min.z), new Vector3(max.x, min.y, min.z), new Vector3(max.x, min.y, max.z), new Vector3(min.x, min.y, max.z));
                        }
                    }
                }
            }

            var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static int HeightAt(Grid grid, int x, int y)
        {
            return x < 0 || y < 0 || x >= grid.Width || y >= grid.Height ? 0 : grid.Heights[y * grid.Width + x];
        }

        // The cached model for a sprite: longSide cells across its longer side, columns up to maxDepth
        // cubes, each cube cubeHeightFactor times as tall as it is wide. The sprite's world size is kept.
        public static Model FromSprite(Sprite sprite, int longSide, int maxDepth, float cubeHeightFactor, Material litTemplate)
        {
            if (sprite == null)
            {
                return null;
            }

            if (Cache.TryGetValue(sprite, out var cached))
            {
                return cached;
            }

            var rect = sprite.rect;
            var pixels = sprite.texture.GetPixels32();
            var region = new Color32[(int)rect.width * (int)rect.height];

            for (var y = 0; y < (int)rect.height; y++)
            {
                System.Array.Copy(pixels, ((int)rect.y + y) * sprite.texture.width + (int)rect.x, region, y * (int)rect.width, (int)rect.width);
            }

            var grid = Downsample(region, (int)rect.width, (int)rect.height, longSide);
            Dome(grid, maxDepth);
            var cellSize = rect.width / sprite.pixelsPerUnit / grid.Width;
            var mesh = BuildMesh(grid, cellSize, cellSize * cubeHeightFactor, out var cubes);
            mesh.name = sprite.name + "_voxels";

            var texture = new Texture2D(grid.Width, grid.Height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = sprite.name + "_voxelColors" };
            // The art is drawn dark (slate, rust) for a lit 2D floor; under the 3D sun the averaged cells
            // read near black, so the texture is lifted. The vertex colours keep the plain averages.
            texture.SetPixels32(System.Array.ConvertAll(grid.Colors, color => (Color32)(((Color)color) * Brightness)));
            texture.Apply(false);
            var material = new Material(litTemplate) { mainTexture = texture, color = Color.white };
            material.SetFloat("_Smoothness", 0.3f);

            var model = new Model { Mesh = mesh, Material = material, Cubes = cubes };
            Cache[sprite] = model;
            Debug.Log("[Demo3DTP] VOXEL " + sprite.texture.name + ": " + grid.Width + "x" + grid.Height + " cells, " + cubes + " cubes, " + mesh.vertexCount + " vertices");
            return model;
        }

        public static void ClearCache() => Cache.Clear();
    }
}
