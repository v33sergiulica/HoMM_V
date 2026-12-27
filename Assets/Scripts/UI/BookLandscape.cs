using System.Collections.Generic;
using System.Threading.Tasks;
using HommClone.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace HommClone.UI
{
    /// <summary>
    /// Builds the meadow of the hero and creature pages: grass, trees, rocks, and an evening sky over mountains. The
    /// model stands at the origin and the camera looks along z.
    /// </summary>
    internal static class BookLandscape
    {
        public static readonly Color Haze = new Color(0.68f, 0.62f, 0.62f);

        private const float SkyDistance = 110f;
        private const float GroundHalfWidth = 60f;
        private const float GroundNear = -9f;
        private const float GroundFar = 85f;
        private const int GroundPixels = 1024;
        private const int SkyWidth = 1536;
        private const int SkyHeight = 640;

        private static Task<Color32[]> _groundPixels;
        private static Task<Color32[]> _skyPixels;
        private static Texture2D _ground;
        private static Sprite _sky;

        /// <summary>
        /// Paints the two large pictures in the background, so that the first page opens without a pause.
        /// </summary>
        public static void Prepare()
        {
            if (_ground == null) _groundPixels ??= Task.Run(PaintGround);
            if (_sky == null) _skyPixels ??= Task.Run(PaintSky);
        }

        public static bool IsPrepared => (_groundPixels == null || _groundPixels.IsCompleted) && (_skyPixels == null || _skyPixels.IsCompleted);

        public static void Build(Transform parent)
        {
            Prepare();
            var random = new System.Random(4711);
            AddGround(parent);
            AddGrass(parent, random);
            AddTrees(parent, random);
            AddRocks(parent, random);
        }

        private static float Range(System.Random random, float from, float to) => from + (float)random.NextDouble() * (to - from);

        // --- Ground ---

        /// <summary>
        /// Flat where the model stands, with hills further away.
        /// </summary>
        private static float GetHeight(float x, float z)
        {
            float distance = Mathf.Sqrt(x * x + z * z);
            float bumps = 0.10f * (ShapePainter.Noise(x * 0.9f + 50f, z * 0.9f + 50f) - 0.5f) * Mathf.Clamp01(distance * 0.5f - 0.6f);
            float hills = Mathf.SmoothStep(0f, 1f, (distance - 13f) / 45f);
            return bumps + hills * 9f * (ShapePainter.Noise(x * 0.055f + 90f, z * 0.055f + 20f) - 0.30f);
        }

        private static void AddGround(Transform parent)
        {
            const int columns = 120;
            const int rows = 100;
            var vertices = new Vector3[(columns + 1) * (rows + 1)];
            var places = new Vector2[vertices.Length];
            var triangles = new int[columns * rows * 6];
            for (int row = 0, i = 0; row <= rows; row++)
            {
                for (int column = 0; column <= columns; column++, i++)
                {
                    float x = Mathf.Lerp(-GroundHalfWidth, GroundHalfWidth, column / (float)columns);
                    float z = Mathf.Lerp(GroundNear, GroundFar, row / (float)rows);
                    vertices[i] = new Vector3(x, GetHeight(x, z), z);
                    places[i] = new Vector2(x, z) / 11f;
                }
            }
            for (int row = 0, i = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    int corner = row * (columns + 1) + column;
                    triangles[i++] = corner;
                    triangles[i++] = corner + columns + 1;
                    triangles[i++] = corner + 1;
                    triangles[i++] = corner + 1;
                    triangles[i++] = corner + columns + 1;
                    triangles[i++] = corner + columns + 2;
                }
            }
            var mesh = new Mesh { name = "BookGround", vertices = vertices, uv = places, triangles = triangles };
            mesh.RecalculateNormals();
            AddPart(parent, "Ground", mesh, MaterialUtils.CreateURPLitMaterial("Mat_BookGround", Color.white, GetGroundPicture(), 0.04f));
        }

        private static Color32[] PaintGround()
        {
            var pixels = new Color32[GroundPixels * GroundPixels];
            Parallel.For(0, GroundPixels, y =>
            {
                for (int x = 0; x < GroundPixels; x++)
                {
                    float u = x / (float)GroundPixels;
                    float v = y / (float)GroundPixels;
                    float patches = 0.65f * ShapePainter.Noise(u * 7f + 3f, v * 7f + 8f) + 0.35f * ShapePainter.Noise(u * 19f + 40f, v * 19f + 11f);
                    float blades = ShapePainter.Noise(u * 260f, v * 90f + 70f) * 0.6f + ShapePainter.Noise(u * 420f + 9f, v * 420f) * 0.4f;
                    Color grass = Color.Lerp(new Color(0.15f, 0.25f, 0.09f), new Color(0.33f, 0.43f, 0.15f), patches);
                    grass = Color.Lerp(grass, new Color(0.45f, 0.40f, 0.20f), 0.7f * Mathf.Clamp01(patches * 3.2f - 2.0f));
                    pixels[y * GroundPixels + x] = ShapePainter.Shade(grass, 0.55f * (blades - 0.55f));
                }
            });
            return pixels;
        }

        private static Texture2D GetGroundPicture()
        {
            if (_ground != null) return _ground;
            _ground = new Texture2D(GroundPixels, GroundPixels, TextureFormat.RGBA32, true) { name = "BookGround", wrapMode = TextureWrapMode.Mirror, anisoLevel = 8 };
            _ground.SetPixels32(_groundPixels.Result);
            _ground.Apply(true, true);
            _groundPixels = null;
            return _ground;
        }

        // --- Grass ---

        /// <summary>
        /// Blades that are single triangles, all in one mesh. They are thickest near the camera.
        /// </summary>
        private static void AddGrass(Transform parent, System.Random random)
        {
            const int tufts = 15000;
            const int blades = 4;
            var vertices = new List<Vector3>(tufts * blades * 3);
            var places = new List<Vector2>(vertices.Capacity);
            var normals = new List<Vector3>(vertices.Capacity);
            var triangles = new List<int>(vertices.Capacity);
            for (int i = 0; i < tufts; i++)
            {
                float depth = Mathf.Pow((float)random.NextDouble(), 1.7f);
                float z = Mathf.Lerp(-3.6f, 26f, depth);
                float x = Range(random, -1f, 1f) * (3.2f + (z + 6f) * 0.75f) - 0.8f;
                float thickness = ShapePainter.Noise(x * 0.8f + 30f, z * 0.8f + 60f);
                if (random.NextDouble() > thickness * 1.7f) continue;
                float height = Range(random, 0.05f, 0.13f) * (0.7f + thickness) * (1f + Mathf.Clamp01(z / 10f));
                float shade = (float)random.NextDouble();
                var root = new Vector3(x, GetHeight(x, z) - 0.01f, z);
                for (int blade = 0; blade < blades; blade++)
                {
                    float angle = Range(random, 0f, 2f * Mathf.PI);
                    var side = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    Vector3 foot = root + new Vector3(Range(random, -0.05f, 0.05f), 0f, Range(random, -0.05f, 0.05f));
                    Vector3 lean = new Vector3(Range(random, -0.5f, 0.5f), 1f, Range(random, -0.5f, 0.5f)) * height;
                    triangles.Add(vertices.Count);
                    triangles.Add(vertices.Count + 1);
                    triangles.Add(vertices.Count + 2);
                    vertices.Add(foot - side * 0.009f);
                    vertices.Add(foot + lean);
                    vertices.Add(foot + side * 0.009f);
                    places.Add(new Vector2(shade, 0f));
                    places.Add(new Vector2(shade, 1f));
                    places.Add(new Vector2(shade, 0f));
                    for (int corner = 0; corner < 3; corner++) normals.Add(Vector3.up);
                }
            }
            var mesh = new Mesh { name = "BookGrass", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, places);
            mesh.SetTriangles(triangles, 0);

            Material material = MaterialUtils.CreateURPLitMaterial("Mat_BookGrass", Color.white, CreateGrassPicture(), 0.05f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            AddPart(parent, "Grass", mesh, material).shadowCastingMode = ShadowCastingMode.Off;
        }

        private static Texture2D CreateGrassPicture()
        {
            var picture = new Texture2D(16, 8, TextureFormat.RGBA32, false) { name = "BookGrass", wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 16; x++)
            {
                Color tip = Color.Lerp(new Color(0.34f, 0.47f, 0.15f), new Color(0.62f, 0.60f, 0.27f), Mathf.Pow(x / 15f, 2f));
                for (int y = 0; y < 8; y++) picture.SetPixel(x, y, Color.Lerp(new Color(0.12f, 0.21f, 0.07f), tip, y / 7f));
            }
            picture.Apply(false, true);
            return picture;
        }

        // --- Trees ---

        private static void AddTrees(Transform parent, System.Random random)
        {
            Material bark = MaterialUtils.CreateURPLitMaterial("Mat_BookBark", new Color(0.27f, 0.20f, 0.15f), null, 0.06f);
            Mesh trunk = WorldTerrainVisuals.BuildTaperedCylinderMesh("BookTrunk", 0.16f, 0.03f, 4.4f, 8);
            Mesh shortTrunk = WorldTerrainVisuals.BuildTaperedCylinderMesh("BookOakTrunk", 0.24f, 0.10f, 2.4f, 8);
            var pines = new[] { CreatePine(3), CreatePine(8), CreatePine(21) };
            var oaks = new[] { CreateOak(5), CreateOak(14), CreateOak(33) };
            var needles = new[] { CreateLeaves(0.10f, 0.20f, 0.12f), CreateLeaves(0.13f, 0.24f, 0.13f), CreateLeaves(0.17f, 0.25f, 0.12f) };
            var leaves = new[] { CreateLeaves(0.40f, 0.42f, 0.11f), CreateLeaves(0.30f, 0.37f, 0.11f), CreateLeaves(0.50f, 0.42f, 0.13f) };

            var places = new List<Vector2>();
            for (int tries = 0; tries < 900 && places.Count < 95; tries++)
            {
                float z = Mathf.Lerp(7.5f, 58f, Mathf.Pow((float)random.NextDouble(), 1.4f));
                float x = Range(random, -1f, 1f) * (7f + z * 0.8f) - 1f;
                // A clearing around the model that opens towards the mountains
                if (z < 14f && Mathf.Abs(x - 0.6f) < 3.4f) continue;
                if (Mathf.Abs(x - 1.5f) < 1.6f + z * 0.05f) continue;
                var place = new Vector2(x, z);
                if (places.Exists(other => (other - place).sqrMagnitude < 3.6f)) continue;
                places.Add(place);

                // Pines on the left, oaks on the right
                bool isPine = random.NextDouble() < (x < 1f ? 0.80f : 0.22f);
                var tree = new GameObject(isPine ? "Pine" : "Oak").transform;
                tree.SetParent(parent, false);
                tree.localPosition = new Vector3(x, GetHeight(x, z) - 0.05f, z);
                tree.localRotation = Quaternion.Euler(Range(random, -2f, 2f), Range(random, 0f, 360f), Range(random, -2f, 2f));
                tree.localScale = Vector3.one * Range(random, 0.85f, 1.35f);
                AddPart(tree, "Trunk", isPine ? trunk : shortTrunk, bark);
                AddPart(tree, "Leaves", isPine ? pines[random.Next(3)] : oaks[random.Next(3)], isPine ? needles[random.Next(3)] : leaves[random.Next(3)]);
            }
        }

        private static Material CreateLeaves(float red, float green, float blue) =>
            MaterialUtils.CreateURPLitMaterial("Mat_BookLeaves", new Color(red, green, blue), null, 0.05f);

        /// <summary>
        /// Many ragged skirts of branches, one above the other.
        /// </summary>
        private static Mesh CreatePine(int seed)
        {
            var random = new System.Random(seed);
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            const int skirts = 11;
            for (int skirt = 0; skirt < skirts; skirt++)
            {
                float share = skirt / (float)(skirts - 1);
                float top = Mathf.Lerp(1.55f, 5.1f, share);
                float radius = Mathf.Lerp(1.15f, 0.20f, Mathf.Pow(share, 0.85f));
                float drop = Mathf.Lerp(0.62f, 0.50f, share);
                int branches = Mathf.RoundToInt(Mathf.Lerp(13f, 7f, share));
                float turn = Range(random, 0f, 2f * Mathf.PI);
                var tip = new Vector3(0f, top, 0f);
                var under = new Vector3(0f, top - drop * 0.55f, 0f);
                Vector3 previous = Vector3.zero;
                for (int corner = 0; corner <= branches * 2; corner++)
                {
                    float angle = turn + corner * Mathf.PI / branches;
                    bool isOut = corner % 2 == 0;
                    // The last corner closes the skirt
                    var jitter = new System.Random(seed * 1000 + skirt * 100 + corner % (branches * 2));
                    float reach = radius * (isOut ? Range(jitter, 0.86f, 1.15f) : Range(jitter, 0.50f, 0.64f));
                    var point = new Vector3(Mathf.Cos(angle) * reach, top - drop * (isOut ? 1f : 0.62f), Mathf.Sin(angle) * reach);
                    if (corner > 0)
                    {
                        WorldTerrainVisuals.AddFlatTri(vertices, triangles, previous, tip, point);
                        WorldTerrainVisuals.AddFlatTri(vertices, triangles, under, previous, point);
                    }
                    previous = point;
                }
            }
            return WorldTerrainVisuals.FinalizeFlatMesh("BookPine", vertices, triangles);
        }

        private static Mesh CreateOak(int seed)
        {
            var random = new System.Random(seed);
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int i = 0; i < 44; i++)
            {
                float angle = Range(random, 0f, 2f * Mathf.PI);
                float height = Range(random, -0.8f, 1f);
                float reach = 1.45f * Mathf.Sqrt(1f - height * height * 0.92f) * Range(random, 0.55f, 1f);
                var centre = new Vector3(Mathf.Cos(angle) * reach, 3.0f + height * 1.05f, Mathf.Sin(angle) * reach);
                float size = Range(random, 0.34f, 0.60f);
                WorldTerrainVisuals.AppendFacetedBlob(vertices, triangles, centre, new Vector3(size, size * 0.72f, size), random.Next(10000));
            }
            return WorldTerrainVisuals.FinalizeFlatMesh("BookOak", vertices, triangles);
        }

        // --- Rocks ---

        private static void AddRocks(Transform parent, System.Random random)
        {
            Material stone = MaterialUtils.CreateURPLitMaterial("Mat_BookStone", new Color(0.42f, 0.41f, 0.39f), null, 0.08f);
            var rocks = new[] { WorldTerrainVisuals.BuildFacetedBoulderMesh("BookRockA", 101), WorldTerrainVisuals.BuildFacetedBoulderMesh("BookRockB", 277) };
            for (int i = 0; i < 26; i++)
            {
                float z = Range(random, 2.5f, 22f);
                float x = (random.Next(2) == 0 ? -1f : 1f) * Range(random, 2.6f, 5f + z * 0.7f);
                float size = Range(random, 0.35f, 1.5f) * (0.6f + z * 0.05f);
                Transform rock = AddPart(parent, "Rock", rocks[random.Next(2)], stone).transform;
                rock.localPosition = new Vector3(x, GetHeight(x, z) - 0.05f * size, z);
                rock.localRotation = Quaternion.Euler(0f, Range(random, 0f, 360f), 0f);
                rock.localScale = new Vector3(size, size * 0.8f, size);
            }
        }

        private static MeshRenderer AddPart(Transform parent, string partName, Mesh mesh, Material material)
        {
            var part = new GameObject(partName, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(parent, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        // --- Sky ---

        /// <summary>
        /// Hangs the sky in front of the camera, large enough for wide screens.
        /// </summary>
        public static void AddSky(Transform camera)
        {
            var sky = new GameObject("Sky").AddComponent<SpriteRenderer>();
            sky.transform.SetParent(camera, false);
            sky.transform.localPosition = new Vector3(0f, 6f, SkyDistance);
            sky.sprite = GetSkyPicture();
            sky.transform.localScale = new Vector3(1.9f, 1.25f, 1f);
        }

        private static Color32[] PaintSky()
        {
            var pixels = new Color32[SkyWidth * SkyHeight];
            Parallel.For(0, SkyHeight, y =>
            {
                for (int x = 0; x < SkyWidth; x++) pixels[y * SkyWidth + x] = PaintSky(x / (float)SkyHeight, y / (float)SkyHeight);
            });
            return pixels;
        }

        private static Sprite GetSkyPicture()
        {
            if (_sky != null) return _sky;
            var picture = new Texture2D(SkyWidth, SkyHeight, TextureFormat.RGBA32, true) { name = "BookSky", wrapMode = TextureWrapMode.Clamp };
            picture.SetPixels32(_skyPixels.Result);
            picture.Apply(true, true);
            _skyPixels = null;
            _sky = Sprite.Create(picture, new Rect(0f, 0f, SkyWidth, SkyHeight), new Vector2(0.5f, 0.5f), 10f, 0, SpriteMeshType.FullRect);
            return _sky;
        }

        private static Color PaintSky(float x, float y)
        {
            float up = Mathf.Clamp01((y - 0.36f) / 0.6f);
            Color color = Color.Lerp(new Color(0.96f, 0.78f, 0.62f), new Color(0.60f, 0.58f, 0.72f), Mathf.Clamp01(up * 2.6f));
            color = Color.Lerp(color, new Color(0.27f, 0.32f, 0.52f), Mathf.Clamp01(up * 1.3f - 0.25f));
            float clouds = GetLayers(x * 2.2f + 7f, y * 7f + 3f, 5);
            float cover = Mathf.SmoothStep(0f, 1f, (clouds - 0.50f) / 0.22f) * Mathf.Clamp01(up * 6f);
            Color cloud = Color.Lerp(new Color(0.98f, 0.82f, 0.70f), new Color(0.50f, 0.48f, 0.60f), Mathf.Clamp01((clouds - 0.52f) * 5f));
            color = Color.Lerp(color, cloud, cover * 0.72f);

            // Far mountains are paler than near ones
            color = PaintRidge(color, x, y, 0.47f, 0.17f, 2.6f, 11f, new Color(0.60f, 0.58f, 0.68f), 0.30f);
            color = PaintRidge(color, x, y, 0.41f, 0.15f, 3.9f, 42f, new Color(0.46f, 0.47f, 0.54f), 0.12f);
            return PaintRidge(color, x, y, 0.35f, 0.07f, 6f, 73f, new Color(0.33f, 0.38f, 0.34f), 0f);
        }

        private static Color PaintRidge(Color behind, float x, float y, float level, float height, float peaks, float seed, Color stone, float snow)
        {
            float ridge = 0f;
            float share = 1f;
            for (int i = 0; i < 5; i++, share *= 0.5f)
            {
                float noise = ShapePainter.Noise(x * peaks * Mathf.Pow(2.1f, i) + seed, seed + i * 9f);
                ridge += share * (1f - Mathf.Abs(noise * 2f - 1f));
            }
            float top = level + height * (ridge / 1.94f - 0.45f) * 1.6f;
            float inside = Mathf.Clamp01((top - y) * 320f);
            if (inside <= 0f) return behind;
            float depth = top - y;
            float slopes = GetLayers(x * 22f + depth * 14f + seed, y * 16f, 3) - 0.5f;
            Color color = ShapePainter.Shade(stone, slopes * 0.75f);
            if (snow > 0f) color = Color.Lerp(color, new Color(0.94f, 0.90f, 0.93f), Mathf.Clamp01((y - level - height * (0.42f - snow) + slopes * 0.14f) * 24f) * 0.85f);
            color = Color.Lerp(color, new Color(0.74f, 0.66f, 0.65f), Mathf.Clamp01(depth * 3.2f) * 0.7f);
            return Color.Lerp(behind, color, inside);
        }

        private static float GetLayers(float x, float y, int count)
        {
            float sum = 0f;
            float share = 0.5f;
            for (int i = 0; i < count; i++, share *= 0.5f)
            {
                sum += share * ShapePainter.Noise(x, y);
                x = x * 2f + 17f;
                y = y * 2f + 31f;
            }
            return sum / (1f - Mathf.Pow(0.5f, count));
        }
    }
}
