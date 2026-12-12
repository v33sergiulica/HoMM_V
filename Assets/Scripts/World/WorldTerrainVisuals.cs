using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HommClone.World
{
    /// <summary>
    /// Builds and manages the 3D World Map visual layer without altering 2D grid logic,
    /// pathfinding, tile colliders, or entity heights:
    /// - Single continuous blended ground mesh strictly at worldY = +0.10f
    /// - High-res procedural terrain Texture2D (Color32[] + single SetPixels32/Apply)
    /// - Warm golden-afternoon Directional Light with soft shadows & Trilight ambient fill
    /// - Deterministic low-poly stylized tree & mossy boulder clusters on impassable/border tiles
    /// </summary>
    public class WorldTerrainVisuals : MonoBehaviour
    {
        public static WorldTerrainVisuals Instance { get; private set; }

        public const float WalkableGroundY = 0.10f;
        private const int PixelsPerTile = 28;

        private GameObject _groundObj;
        private Mesh _groundMesh;
        private Texture2D _groundTexture;
        private Material _groundMaterial;

        private GameObject _propsRoot;
        private readonly Dictionary<Vector2Int, List<Renderer>> _obstacleRenderersByTile = new Dictionary<Vector2Int, List<Renderer>>();

        // Runtime-created procedural prop meshes & materials (disposed cleanly in OnDestroy / Rebuild)
        private readonly List<Mesh> _runtimeMeshes = new List<Mesh>();
        private readonly List<Material> _runtimeMaterials = new List<Material>();

        private Mesh _trunkMesh;
        private Mesh _pineCanopyMesh;
        private Mesh _broadleafCanopyMesh;
        private Mesh _boulderMeshA;
        private Mesh _boulderMeshB;

        private Material _barkMat;
        private Material[] _pineMats;
        private Material[] _broadleafMats;
        private Material[] _rockMats;

        public static WorldTerrainVisuals GetOrCreate(WorldGridManager gridManager)
        {
            if (Instance != null) return Instance;

            var existing = FindFirstObjectByType<WorldTerrainVisuals>();
            if (existing != null)
            {
                Instance = existing;
                return Instance;
            }

            GameObject host = new GameObject("[WORLD_TERRAIN_VISUALS]");
            if (gridManager != null && gridManager.transform.parent != null)
            {
                host.transform.SetParent(gridManager.transform.parent, false);
            }
            Instance = host.AddComponent<WorldTerrainVisuals>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            CleanupRuntimeVisuals();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// Rebuilds the continuous blended ground mesh, lighting pass, and obstacle props
        /// for the current WorldGridManager state.
        /// </summary>
        public void RebuildVisuals(WorldGridManager gridManager, int mapSeed)
        {
            if (gridManager == null) return;

            CleanupRuntimeVisuals();
            ConfigureWorldLighting();

            int width = gridManager.Width;
            int height = gridManager.Height;
            float tileSize = gridManager.TileSize;
            if (width <= 0 || height <= 0 || tileSize <= 0f) return;

            // Snapshot tile grid and hide individual tile cube renderers while keeping all BoxColliders intact
            WorldTileType[,] tileGrid = new WorldTileType[width, height];
            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    WorldTile tile = gridManager.GetTileAt(new Vector2Int(x, y));
                    if (tile != null)
                    {
                        tileGrid[x, y] = tile.TileType;
                        tile.SetUseContinuousGround(true);
                    }
                    else
                    {
                        tileGrid[x, y] = WorldTileType.Grass;
                    }
                }
            }

            BuildContinuousGround(tileGrid, width, height, tileSize, mapSeed);
            BuildObstacleProps(tileGrid, width, height, tileSize, mapSeed);
        }

        public void CleanupRuntimeVisuals()
        {
            _obstacleRenderersByTile.Clear();

            if (_groundObj != null)
            {
                SafeDestroy(_groundObj);
                _groundObj = null;
            }
            if (_propsRoot != null)
            {
                SafeDestroy(_propsRoot);
                _propsRoot = null;
            }

            if (_groundMesh != null)
            {
                SafeDestroy(_groundMesh);
                _groundMesh = null;
            }
            if (_groundTexture != null)
            {
                SafeDestroy(_groundTexture);
                _groundTexture = null;
            }
            if (_groundMaterial != null)
            {
                SafeDestroy(_groundMaterial);
                _groundMaterial = null;
            }

            for (int i = 0; i < _runtimeMeshes.Count; i++)
            {
                if (_runtimeMeshes[i] != null) SafeDestroy(_runtimeMeshes[i]);
            }
            _runtimeMeshes.Clear();

            for (int i = 0; i < _runtimeMaterials.Count; i++)
            {
                if (_runtimeMaterials[i] != null) SafeDestroy(_runtimeMaterials[i]);
            }
            _runtimeMaterials.Clear();

            _trunkMesh = null;
            _pineCanopyMesh = null;
            _broadleafCanopyMesh = null;
            _boulderMeshA = null;
            _boulderMeshB = null;
            _barkMat = null;
            _pineMats = null;
            _broadleafMats = null;
            _rockMats = null;
        }

        /// <summary>
        /// Toggles obstacle tree/boulder visibility based on Fog of War exploration state
        /// so unexplored borders and forests remain completely concealed under black fog.
        /// </summary>
        public void UpdateObstacleFogVisibility(bool[,] explored, int gridWidth, int gridHeight)
        {
            if (explored == null || _obstacleRenderersByTile.Count == 0) return;

            foreach (var kvp in _obstacleRenderersByTile)
            {
                Vector2Int pos = kvp.Key;
                bool isDiscovered = pos.x >= 0 && pos.x < gridWidth && pos.y >= 0 && pos.y < gridHeight && explored[pos.x, pos.y];
                List<Renderer> list = kvp.Value;
                if (list == null) continue;

                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] != null) list[i].enabled = isDiscovered;
                }
            }
        }

        public void RevealAllObstacles()
        {
            foreach (var kvp in _obstacleRenderersByTile)
            {
                List<Renderer> list = kvp.Value;
                if (list == null) continue;

                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] != null) list[i].enabled = true;
                }
            }
        }

        #region Lighting Pass
        private void ConfigureWorldLighting()
        {
            Light sun = null;
            Light[] allLights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < allLights.Length; i++)
            {
                if (allLights[i] != null && allLights[i].type == LightType.Directional && allLights[i].gameObject.activeInHierarchy)
                {
                    sun = allLights[i];
                    break;
                }
            }

            if (sun == null)
            {
                GameObject sunObj = new GameObject("WorldSunLight");
                sunObj.transform.SetParent(transform, false);
                sun = sunObj.AddComponent<Light>();
                sun.type = LightType.Directional;
            }

            // Warm golden-afternoon sunlight (#FFF1D6) with soft grounded shadows
            sun.color = new Color(1.0f, 0.945f, 0.839f, 1.0f);
            sun.intensity = 1.25f;
            sun.transform.rotation = Quaternion.Euler(50f, 35f, 0f);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.65f;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.35f;

            // Balanced Trilight ambient fill (cool-green shadow fill, warm midtones, dark earth bounce)
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.45f, 0.56f, 0.53f, 1.0f);
            RenderSettings.ambientEquatorColor = new Color(0.54f, 0.51f, 0.43f, 1.0f);
            RenderSettings.ambientGroundColor = new Color(0.19f, 0.21f, 0.16f, 1.0f);
            RenderSettings.fog = false;
        }
        #endregion

        #region Continuous Blended Ground Mesh & Procedural Texture
        private void BuildContinuousGround(WorldTileType[,] tileGrid, int width, int height, float tileSize, int mapSeed)
        {
            _groundTexture = GenerateBlendedGroundTexture(tileGrid, width, height, mapSeed);

            _groundMaterial = MaterialUtils.CreateURPLitMaterial(
                "Mat_WorldGround_Continuous",
                Color.white,
                _groundTexture,
                smoothness: 0.12f,
                metallic: 0.0f
            );

            float minX = -0.5f * tileSize;
            float maxX = (width - 0.5f) * tileSize;
            float minZ = -0.5f * tileSize;
            float maxZ = (height - 0.5f) * tileSize;

            _groundMesh = new Mesh
            {
                name = "Mesh_WorldGround_Continuous"
            };

            _groundMesh.vertices = new Vector3[]
            {
                new Vector3(minX, WalkableGroundY, minZ),
                new Vector3(minX, WalkableGroundY, maxZ),
                new Vector3(maxX, WalkableGroundY, maxZ),
                new Vector3(maxX, WalkableGroundY, minZ)
            };

            _groundMesh.normals = new Vector3[]
            {
                Vector3.up, Vector3.up, Vector3.up, Vector3.up
            };

            _groundMesh.uv = new Vector2[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f)
            };

            _groundMesh.triangles = new int[] { 0, 1, 2, 0, 2, 3 };
            _groundMesh.RecalculateBounds();

            _groundObj = new GameObject("[WORLD_GROUND_MESH]");
            _groundObj.transform.SetParent(transform, false);

            MeshFilter mf = _groundObj.AddComponent<MeshFilter>();
            mf.sharedMesh = _groundMesh;

            MeshRenderer mr = _groundObj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _groundMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        private Texture2D GenerateBlendedGroundTexture(WorldTileType[,] tileGrid, int width, int height, int mapSeed)
        {
            int texW = width * PixelsPerTile;
            int texH = height * PixelsPerTile;

            Texture2D tex = new Texture2D(texW, texH, TextureFormat.RGBA32, mipChain: true)
            {
                name = "Tex_WorldGround_Blended",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 8
            };

            Color32[] pixels = new Color32[texW * texH];

            // Deterministic Perlin noise offsets from mapSeed (kept moderate to avoid float precision loss)
            float s1 = ((mapSeed & 1023) * 0.37f) + 13.7f;
            float s2 = (((mapSeed >> 5) & 1023) * 0.41f) + 41.3f;
            float s3 = (((mapSeed >> 10) & 1023) * 0.29f) + 73.1f;
            float s4 = (((mapSeed >> 3) & 1023) * 0.53f) + 19.9f;

            float invPpt = 1.0f / PixelsPerTile;
            int maxXIdx = width - 1;
            int maxYIdx = height - 1;

            // Rich HoMM V-inspired earthy color anchors (linear-friendly matte tones, no neon greens)
            // Grass layers
            const float gDeepR = 0.16f, gDeepG = 0.27f, gDeepB = 0.11f;
            const float gOliveR = 0.27f, gOliveG = 0.39f, gOliveB = 0.15f;
            const float gSunR = 0.40f, gSunG = 0.46f, gSunB = 0.19f;

            // Dirt / Necro earth layers
            const float dDarkR = 0.21f, dDarkG = 0.17f, dDarkB = 0.13f;
            const float dMidR = 0.33f, dMidG = 0.27f, dMidB = 0.20f;
            const float dWarmR = 0.43f, dWarmG = 0.36f, dWarmB = 0.26f;

            // Cobblestone road layers
            const float rStoneDarkR = 0.46f, rStoneDarkG = 0.41f, rStoneDarkB = 0.34f;
            const float rStoneLightR = 0.63f, rStoneLightG = 0.57f, rStoneLightB = 0.46f;
            const float rMortarR = 0.31f, rMortarG = 0.27f, rMortarB = 0.21f;

            // Forest floor (under mountain trees/rocks)
            const float fDarkR = 0.12f, fDarkG = 0.19f, fDarkB = 0.10f;
            const float fMossR = 0.22f, fMossG = 0.27f, fMossB = 0.16f;

            // Water & bank
            const float wBankR = 0.35f, wBankG = 0.33f, wBankB = 0.23f;
            const float wShallowR = 0.14f, wShallowG = 0.34f, wShallowB = 0.39f;
            const float wDeepR = 0.08f, wDeepG = 0.20f, wDeepB = 0.31f;

            for (int py = 0; py < texH; py++)
            {
                float gy = (py + 0.5f) * invPpt - 0.5f;
                int rowOffset = py * texW;

                for (int px = 0; px < texW; px++)
                {
                    float gx = (px + 0.5f) * invPpt - 0.5f;

                    // Multi-octave organic noise fields
                    float nLow = Mathf.PerlinNoise(gx * 0.26f + s1, gy * 0.26f + s2);
                    float nMid = Mathf.PerlinNoise(gx * 0.85f + s3, gy * 0.85f + s4);
                    float nFine = Mathf.PerlinNoise(gx * 3.1f + s2, gy * 3.1f + s1);
                    float nWarpX = Mathf.PerlinNoise(gx * 0.92f + s4, gy * 0.92f + s3) - 0.5f;
                    float nWarpY = Mathf.PerlinNoise(gx * 0.92f + s2 + 11.1f, gy * 0.92f + s1 + 7.3f) - 0.5f;

                    // Fast deterministic micro-grain hash in [-0.045, +0.045]
                    int hash = (px * 374761393) ^ (py * 668265263) ^ mapSeed;
                    hash = (hash ^ (hash >> 13)) * 1274126177;
                    float microGrain = (((hash ^ (hash >> 16)) & 255) * (1f / 255f) - 0.5f) * 0.075f;

                    // Domain-warped terrain weights for organic non-rectangular transitions
                    float wx = gx + nWarpX * 0.46f;
                    float wy = gy + nWarpY * 0.46f;

                    int x0 = Mathf.FloorToInt(wx);
                    int y0 = Mathf.FloorToInt(wy);
                    float fx = SmoothStep01(wx - x0);
                    float fy = SmoothStep01(wy - y0);

                    int cx0 = x0 < 0 ? 0 : (x0 > maxXIdx ? maxXIdx : x0);
                    int cy0 = y0 < 0 ? 0 : (y0 > maxYIdx ? maxYIdx : y0);
                    int cx1 = (x0 + 1) < 0 ? 0 : ((x0 + 1) > maxXIdx ? maxXIdx : (x0 + 1));
                    int cy1 = (y0 + 1) < 0 ? 0 : ((y0 + 1) > maxYIdx ? maxYIdx : (y0 + 1));

                    float b00 = (1f - fx) * (1f - fy);
                    float b10 = fx * (1f - fy);
                    float b01 = (1f - fx) * fy;
                    float b11 = fx * fy;

                    float wGrass = 0f, wDirt = 0f, wWater = 0f, wMountain = 0f;
                    AccumulateTerrainWeight(tileGrid[cx0, cy0], b00, ref wGrass, ref wDirt, ref wWater, ref wMountain);
                    AccumulateTerrainWeight(tileGrid[cx1, cy0], b10, ref wGrass, ref wDirt, ref wWater, ref wMountain);
                    AccumulateTerrainWeight(tileGrid[cx0, cy1], b01, ref wGrass, ref wDirt, ref wWater, ref wMountain);
                    AccumulateTerrainWeight(tileGrid[cx1, cy1], b11, ref wGrass, ref wDirt, ref wWater, ref wMountain);

                    // Tighter domain warp for cobblestone roads so paths stay legible while edges feather organically
                    float rwx = gx + nWarpX * 0.24f;
                    float rwy = gy + nWarpY * 0.24f;
                    int rx0 = Mathf.FloorToInt(rwx);
                    int ry0 = Mathf.FloorToInt(rwy);
                    float rfx = SmoothStep01(rwx - rx0);
                    float rfy = SmoothStep01(rwy - ry0);
                    int rcx0 = rx0 < 0 ? 0 : (rx0 > maxXIdx ? maxXIdx : rx0);
                    int rcy0 = ry0 < 0 ? 0 : (ry0 > maxYIdx ? maxYIdx : ry0);
                    int rcx1 = (rx0 + 1) < 0 ? 0 : ((rx0 + 1) > maxXIdx ? maxXIdx : (rx0 + 1));
                    int rcy1 = (ry0 + 1) < 0 ? 0 : ((ry0 + 1) > maxYIdx ? maxYIdx : (ry0 + 1));

                    float rawRoad =
                        (tileGrid[rcx0, rcy0] == WorldTileType.Road ? (1f - rfx) * (1f - rfy) : 0f) +
                        (tileGrid[rcx1, rcy0] == WorldTileType.Road ? rfx * (1f - rfy) : 0f) +
                        (tileGrid[rcx0, rcy1] == WorldTileType.Road ? (1f - rfx) * rfy : 0f) +
                        (tileGrid[rcx1, rcy1] == WorldTileType.Road ? rfx * rfy : 0f);

                    // 1) Rich Layered Grass
                    float grassBlend1 = Mathf.Clamp01(nLow * 0.72f + nMid * 0.28f);
                    float grassSunMask = SmoothStepRange(0.56f, 0.86f, nLow * 0.65f + nMid * 0.35f);
                    float grR = Mathf.Lerp(gDeepR, gOliveR, grassBlend1);
                    float grG = Mathf.Lerp(gDeepG, gOliveG, grassBlend1);
                    float grB = Mathf.Lerp(gDeepB, gOliveB, grassBlend1);
                    grR = Mathf.Lerp(grR, gSunR, grassSunMask * 0.65f) + (nFine - 0.5f) * 0.06f;
                    grG = Mathf.Lerp(grG, gSunG, grassSunMask * 0.65f) + (nFine - 0.5f) * 0.07f;
                    grB = Mathf.Lerp(grB, gSunB, grassSunMask * 0.65f) + (nFine - 0.5f) * 0.04f;

                    // 2) Organic Dirt / Necropolis Earth
                    float dirtMix = Mathf.Clamp01(nLow * 0.55f + nMid * 0.45f);
                    float dirtWarm = SmoothStepRange(0.55f, 0.85f, nFine * 0.5f + nMid * 0.5f);
                    float diR = Mathf.Lerp(Mathf.Lerp(dDarkR, dMidR, dirtMix), dWarmR, dirtWarm * 0.45f);
                    float diG = Mathf.Lerp(Mathf.Lerp(dDarkG, dMidG, dirtMix), dWarmG, dirtWarm * 0.45f);
                    float diB = Mathf.Lerp(Mathf.Lerp(dDarkB, dMidB, dirtMix), dWarmB, dirtWarm * 0.45f);

                    // 3) Forest Floor under Impassable / Mountain Borders
                    float fMix = Mathf.Clamp01(nMid * 0.6f + nFine * 0.4f);
                    float foR = Mathf.Lerp(fDarkR, fMossR, fMix);
                    float foG = Mathf.Lerp(fDarkG, fMossG, fMix);
                    float foB = Mathf.Lerp(fDarkB, fMossB, fMix);

                    // Combine base biome terrain (Grass + Dirt + Forest Floor)
                    float baseSum = wGrass + wDirt + wMountain;
                    float outR, outG, outB;
                    if (baseSum > 0.0001f)
                    {
                        float invSum = 1f / baseSum;
                        outR = (grR * wGrass + diR * wDirt + foR * wMountain) * invSum;
                        outG = (grG * wGrass + diG * wDirt + foG * wMountain) * invSum;
                        outB = (grB * wGrass + diB * wDirt + foB * wMountain) * invSum;
                    }
                    else
                    {
                        outR = grR;
                        outG = grG;
                        outB = grB;
                    }

                    // 4) Organic Water with Sandy/Mossy Shoreline Feathering
                    if (wWater > 0.02f)
                    {
                        float bankWeight = SmoothStepRange(0.05f, 0.32f, wWater) * (1f - SmoothStepRange(0.32f, 0.62f, wWater));
                        outR = Mathf.Lerp(outR, wBankR + (nFine - 0.5f) * 0.05f, bankWeight * 0.85f);
                        outG = Mathf.Lerp(outG, wBankG + (nFine - 0.5f) * 0.05f, bankWeight * 0.85f);
                        outB = Mathf.Lerp(outB, wBankB + (nFine - 0.5f) * 0.04f, bankWeight * 0.85f);

                        float waterFill = SmoothStepRange(0.30f, 0.62f, wWater);
                        if (waterFill > 0.001f)
                        {
                            float depth = SmoothStepRange(0.50f, 0.92f, wWater);
                            float ripple = (Mathf.PerlinNoise(gx * 4.5f + s1, gy * 2.4f + s3) - 0.5f) * 0.06f;
                            float waR = Mathf.Lerp(wShallowR, wDeepR, depth) + ripple;
                            float waG = Mathf.Lerp(wShallowG, wDeepG, depth) + ripple * 1.1f;
                            float waB = Mathf.Lerp(wShallowB, wDeepB, depth) + ripple * 1.2f;

                            outR = Mathf.Lerp(outR, waR, waterFill);
                            outG = Mathf.Lerp(outG, waG, waterFill);
                            outB = Mathf.Lerp(outB, waB, waterFill);
                        }
                    }

                    // 5) Organic Cobblestone Road + Dusty Dirt Shoulder Blending
                    if (rawRoad > 0.04f)
                    {
                        // Soft dirt/gravel transition shoulder around roads
                        float shoulder = SmoothStepRange(0.06f, 0.42f, rawRoad);
                        outR = Mathf.Lerp(outR, diR * 1.08f, shoulder * 0.68f);
                        outG = Mathf.Lerp(outG, diG * 1.06f, shoulder * 0.68f);
                        outB = Mathf.Lerp(outB, diB * 1.02f, shoulder * 0.68f);

                        // Cobblestone core with noise-feathered organic edges
                        float cobbleMask = SmoothStepRange(0.34f, 0.68f, rawRoad + (nFine - 0.5f) * 0.18f);
                        if (cobbleMask > 0.001f)
                        {
                            // Staggered rounded cobblestone cell pattern
                            float cellScaleY = 4.5f;
                            float cellScaleX = 3.8f;
                            float cy = gy * cellScaleY;
                            int row = Mathf.FloorToInt(cy);
                            float cx = gx * cellScaleX + ((row & 1) == 0 ? 0f : 0.5f);
                            int col = Mathf.FloorToInt(cx);

                            float lx = (cx - col) - 0.5f;
                            float ly = (cy - row) - 0.5f;
                            // Slight per-stone organic irregularity
                            int stoneHash = (col * 73856093) ^ (row * 19349663) ^ mapSeed;
                            float toneVar = ((stoneHash & 255) * (1f / 255f));
                            float distSq = lx * lx * 1.15f + ly * ly * 1.35f;
                            float stoneCore = 1f - SmoothStepRange(0.14f, 0.25f, distSq + (nFine - 0.5f) * 0.05f);

                            float stR = Mathf.Lerp(rStoneDarkR, rStoneLightR, toneVar * 0.7f + nMid * 0.3f);
                            float stG = Mathf.Lerp(rStoneDarkG, rStoneLightG, toneVar * 0.7f + nMid * 0.3f);
                            float stB = Mathf.Lerp(rStoneDarkB, rStoneLightB, toneVar * 0.7f + nMid * 0.3f);

                            float roadR = Mathf.Lerp(rMortarR, stR, stoneCore);
                            float roadG = Mathf.Lerp(rMortarG, stG, stoneCore);
                            float roadB = Mathf.Lerp(rMortarB, stB, stoneCore);

                            outR = Mathf.Lerp(outR, roadR, cobbleMask);
                            outG = Mathf.Lerp(outG, roadG, cobbleMask);
                            outB = Mathf.Lerp(outB, roadB, cobbleMask);
                        }
                    }

                    // Apply subtle micro-grain variation across all land surfaces (less on deep water)
                    float grainAmt = microGrain * (1f - Mathf.Clamp01(wWater) * 0.65f);
                    outR = Mathf.Clamp01(outR + grainAmt);
                    outG = Mathf.Clamp01(outG + grainAmt * 0.95f);
                    outB = Mathf.Clamp01(outB + grainAmt * 0.85f);

                    pixels[rowOffset + px] = new Color32(
                        (byte)(outR * 255f),
                        (byte)(outG * 255f),
                        (byte)(outB * 255f),
                        255
                    );
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            return tex;
        }

        private static void AccumulateTerrainWeight(WorldTileType type, float w, ref float wGrass, ref float wDirt, ref float wWater, ref float wMountain)
        {
            switch (type)
            {
                case WorldTileType.Dirt:
                    wDirt += w;
                    break;
                case WorldTileType.Water:
                    wWater += w;
                    break;
                case WorldTileType.Mountain:
                    wMountain += w;
                    break;
                case WorldTileType.Road:
                    // Road overlays on top of an earthy grass/dirt base so shoulders blend naturally
                    wGrass += w * 0.65f;
                    wDirt += w * 0.35f;
                    break;
                default:
                    wGrass += w;
                    break;
            }
        }

        private static float SmoothStep01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        private static float SmoothStepRange(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
        #endregion

        #region Stylized Low-Poly Trees & Mossy Boulders
        private void BuildObstacleProps(WorldTileType[,] tileGrid, int width, int height, float tileSize, int mapSeed)
        {
            _propsRoot = new GameObject("[TERRAIN_PROPS]");
            _propsRoot.transform.SetParent(transform, false);

            GameObject treePrefab = Resources.Load<GameObject>("Props/Tree");
            GameObject rockPrefab = Resources.Load<GameObject>("Props/Rock");

            if (treePrefab == null || rockPrefab == null)
            {
                EnsureProceduralPropAssets();
            }

            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    if (tileGrid[x, y] != WorldTileType.Mountain) continue;

                    Vector2Int pos = new Vector2Int(x, y);
                    Vector3 tileCenter = new Vector3(x * tileSize, WalkableGroundY, y * tileSize);

                    // Deterministic per-tile seeded RNG (does not affect UnityEngine.Random gameplay RNG)
                    int tileSeed = unchecked((mapSeed * 73856093) ^ (x * 19349663) ^ (y * 83492791) ^ 0x51A7);
                    System.Random rng = new System.Random(tileSeed);

                    bool isBorder = (x == 0 || y == 0 || x == width - 1 || y == height - 1);
                    int clusterCount = isBorder ? rng.Next(2, 4) : rng.Next(2, 4); // 2-3 clustered props per tile

                    List<Renderer> tileRenderers = new List<Renderer>(clusterCount * 2);

                    for (int i = 0; i < clusterCount; i++)
                    {
                        // Distribute items cleanly inside tile footprint with organic jitter
                        float baseAngle = (i * (Mathf.PI * 2f / clusterCount)) + (float)rng.NextDouble() * 1.1f;
                        float dist = (0.14f + (float)rng.NextDouble() * 0.24f) * tileSize;
                        float jx = Mathf.Cos(baseAngle) * dist;
                        float jz = Mathf.Sin(baseAngle) * dist;

                        Vector3 spawnPos = new Vector3(tileCenter.x + jx, WalkableGroundY - 0.02f, tileCenter.z + jz);
                        float rotY = (float)rng.NextDouble() * 360f;
                        float tiltX = ((float)rng.NextDouble() - 0.5f) * 8f;
                        float tiltZ = ((float)rng.NextDouble() - 0.5f) * 8f;

                        // Mix of trees (~70%) and mossy boulders (~30%), guaranteeing varied organic clusters
                        bool spawnRock = (i == clusterCount - 1 && rng.NextDouble() < 0.65) || (rng.NextDouble() < 0.22);

                        GameObject propObj;
                        if (spawnRock)
                        {
                            float scale = 0.68f + (float)rng.NextDouble() * 0.48f;
                            propObj = SpawnRockProp(rockPrefab, spawnPos, rotY, tiltX, tiltZ, scale, rng);
                        }
                        else
                        {
                            float scale = 0.78f + (float)rng.NextDouble() * 0.46f;
                            propObj = SpawnTreeProp(treePrefab, spawnPos, rotY, tiltX * 0.6f, tiltZ * 0.6f, scale, rng);
                        }

                        if (propObj != null)
                        {
                            propObj.transform.SetParent(_propsRoot.transform, true);
                            StripCollidersAndConfigureShadows(propObj, tileRenderers);
                        }
                    }

                    _obstacleRenderersByTile[pos] = tileRenderers;
                }
            }
        }

        private GameObject SpawnTreeProp(GameObject treePrefab, Vector3 worldPos, float rotY, float tiltX, float tiltZ, float scale, System.Random rng)
        {
            if (treePrefab != null)
            {
                GameObject inst = Instantiate(treePrefab, worldPos, Quaternion.Euler(tiltX, rotY, tiltZ));
                inst.transform.localScale = Vector3.one * scale;
                return inst;
            }

            bool isPine = rng.NextDouble() < 0.62;
            GameObject root = new GameObject(isPine ? "Prop_PineTree" : "Prop_BroadleafTree");
            root.transform.position = worldPos;
            root.transform.rotation = Quaternion.Euler(tiltX, rotY, tiltZ);
            root.transform.localScale = new Vector3(
                scale * (0.92f + (float)rng.NextDouble() * 0.16f),
                scale * (0.90f + (float)rng.NextDouble() * 0.24f),
                scale * (0.92f + (float)rng.NextDouble() * 0.16f)
            );

            // Trunk
            GameObject trunkObj = new GameObject("Trunk");
            trunkObj.transform.SetParent(root.transform, false);
            trunkObj.AddComponent<MeshFilter>().sharedMesh = _trunkMesh;
            trunkObj.AddComponent<MeshRenderer>().sharedMaterial = _barkMat;

            // Foliage canopy
            GameObject canopyObj = new GameObject("Canopy");
            canopyObj.transform.SetParent(root.transform, false);
            if (isPine)
            {
                canopyObj.AddComponent<MeshFilter>().sharedMesh = _pineCanopyMesh;
                canopyObj.AddComponent<MeshRenderer>().sharedMaterial = _pineMats[rng.Next(_pineMats.Length)];
            }
            else
            {
                canopyObj.AddComponent<MeshFilter>().sharedMesh = _broadleafCanopyMesh;
                canopyObj.AddComponent<MeshRenderer>().sharedMaterial = _broadleafMats[rng.Next(_broadleafMats.Length)];
            }

            return root;
        }

        private GameObject SpawnRockProp(GameObject rockPrefab, Vector3 worldPos, float rotY, float tiltX, float tiltZ, float scale, System.Random rng)
        {
            if (rockPrefab != null)
            {
                GameObject inst = Instantiate(rockPrefab, worldPos, Quaternion.Euler(tiltX, rotY, tiltZ));
                inst.transform.localScale = Vector3.one * scale;
                return inst;
            }

            GameObject rockObj = new GameObject("Prop_MossyBoulder");
            rockObj.transform.position = worldPos;
            rockObj.transform.rotation = Quaternion.Euler(tiltX, rotY, tiltZ);
            rockObj.transform.localScale = new Vector3(
                scale * (0.90f + (float)rng.NextDouble() * 0.32f),
                scale * (0.62f + (float)rng.NextDouble() * 0.30f),
                scale * (0.85f + (float)rng.NextDouble() * 0.30f)
            );

            rockObj.AddComponent<MeshFilter>().sharedMesh = (rng.Next(2) == 0) ? _boulderMeshA : _boulderMeshB;
            rockObj.AddComponent<MeshRenderer>().sharedMaterial = _rockMats[rng.Next(_rockMats.Length)];

            return rockObj;
        }

        private static void StripCollidersAndConfigureShadows(GameObject propObj, List<Renderer> collector)
        {
            Collider[] colliders = propObj.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null)
                {
                    colliders[i].enabled = false;
                    SafeDestroy(colliders[i]);
                }
            }

            Renderer[] renderers = propObj.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
                collector.Add(r);
            }
        }

        private void EnsureProceduralPropAssets()
        {
            if (_barkMat != null) return;

            // Materials (all URP Lit, matte stylized look)
            _barkMat = RegisterMaterial(MaterialUtils.CreateURPLitMaterial("Mat_Prop_Bark", new Color(0.28f, 0.19f, 0.12f, 1f), smoothness: 0.10f));

            _pineMats = new Material[]
            {
                RegisterMaterial(MaterialUtils.CreateURPLitMaterial("Mat_Prop_Pine_Deep", new Color(0.13f, 0.26f, 0.12f, 1f), smoothness: 0.14f)),
                RegisterMaterial(MaterialUtils.CreateURPLitMaterial("Mat_Prop_Pine_Rich", new Color(0.18f, 0.33f, 0.14f, 1f), smoothness: 0.14f)),
                RegisterMaterial(MaterialUtils.CreateURPLitMaterial("Mat_Prop_Pine_Olive", new Color(0.22f, 0.36f, 0.15f, 1f), smoothness: 0.14f))
            };

            _broadleafMats = new Material[]
            {
                RegisterMaterial(MaterialUtils.CreateURPLitMaterial("Mat_Prop_Oak_Lush", new Color(0.22f, 0.38f, 0.14f, 1f), smoothness: 0.16f)),
                RegisterMaterial(MaterialUtils.CreateURPLitMaterial("Mat_Prop_Oak_Warm", new Color(0.30f, 0.43f, 0.16f, 1f), smoothness: 0.16f)),
                RegisterMaterial(MaterialUtils.CreateURPLitMaterial("Mat_Prop_Oak_Dark", new Color(0.16f, 0.31f, 0.12f, 1f), smoothness: 0.15f))
            };

            _rockMats = new Material[]
            {
                RegisterMaterial(MaterialUtils.CreateURPLitMaterial("Mat_Prop_Rock_Slate", new Color(0.36f, 0.38f, 0.36f, 1f), smoothness: 0.16f)),
                RegisterMaterial(MaterialUtils.CreateURPLitMaterial("Mat_Prop_Rock_Mossy", new Color(0.31f, 0.36f, 0.29f, 1f), smoothness: 0.14f)),
                RegisterMaterial(MaterialUtils.CreateURPLitMaterial("Mat_Prop_Rock_Granite", new Color(0.43f, 0.43f, 0.39f, 1f), smoothness: 0.18f))
            };

            // Meshes (flat-shaded stylized low-poly geometry)
            _trunkMesh = RegisterMesh(BuildTaperedCylinderMesh("Mesh_Prop_Trunk", bottomRadius: 0.095f, topRadius: 0.055f, height: 0.42f, sides: 6));
            _pineCanopyMesh = RegisterMesh(BuildLayeredPineCanopyMesh("Mesh_Prop_PineCanopy"));
            _broadleafCanopyMesh = RegisterMesh(BuildBroadleafCanopyMesh("Mesh_Prop_BroadleafCanopy"));
            _boulderMeshA = RegisterMesh(BuildFacetedBoulderMesh("Mesh_Prop_BoulderA", seed: 101));
            _boulderMeshB = RegisterMesh(BuildFacetedBoulderMesh("Mesh_Prop_BoulderB", seed: 277));
        }

        private Mesh RegisterMesh(Mesh m)
        {
            if (m != null) _runtimeMeshes.Add(m);
            return m;
        }

        private Material RegisterMaterial(Material mat)
        {
            if (mat != null) _runtimeMaterials.Add(mat);
            return mat;
        }

        internal static Mesh BuildTaperedCylinderMesh(string meshName, float bottomRadius, float topRadius, float height, int sides)
        {
            List<Vector3> verts = new List<Vector3>();
            List<int> tris = new List<int>();

            float step = Mathf.PI * 2f / sides;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * step;
                float a1 = (i + 1) * step;

                Vector3 b0 = new Vector3(Mathf.Cos(a0) * bottomRadius, 0f, Mathf.Sin(a0) * bottomRadius);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * bottomRadius, 0f, Mathf.Sin(a1) * bottomRadius);
                Vector3 t0 = new Vector3(Mathf.Cos(a0) * topRadius, height, Mathf.Sin(a0) * topRadius);
                Vector3 t1 = new Vector3(Mathf.Cos(a1) * topRadius, height, Mathf.Sin(a1) * topRadius);

                AddFlatTri(verts, tris, b0, t0, t1);
                AddFlatTri(verts, tris, b0, t1, b1);
            }

            return FinalizeFlatMesh(meshName, verts, tris);
        }

        internal static Mesh BuildLayeredPineCanopyMesh(string meshName)
        {
            List<Vector3> verts = new List<Vector3>();
            List<int> tris = new List<int>();

            // 3 stacked tapered low-poly tiers with slight angular twist for organic pine silhouette
            AppendConeTier(verts, tris, baseY: 0.28f, tipY: 0.82f, radius: 0.42f, sides: 7, angleOffset: 0.0f);
            AppendConeTier(verts, tris, baseY: 0.56f, tipY: 1.06f, radius: 0.33f, sides: 7, angleOffset: 0.35f);
            AppendConeTier(verts, tris, baseY: 0.82f, tipY: 1.26f, radius: 0.22f, sides: 6, angleOffset: 0.72f);

            return FinalizeFlatMesh(meshName, verts, tris);
        }

        private static void AppendConeTier(List<Vector3> verts, List<int> tris, float baseY, float tipY, float radius, int sides, float angleOffset)
        {
            Vector3 tip = new Vector3(0f, tipY, 0f);
            Vector3 baseCenter = new Vector3(0f, baseY, 0f);
            float step = Mathf.PI * 2f / sides;

            for (int i = 0; i < sides; i++)
            {
                float a0 = i * step + angleOffset;
                float a1 = (i + 1) * step + angleOffset;

                Vector3 v0 = new Vector3(Mathf.Cos(a0) * radius, baseY, Mathf.Sin(a0) * radius);
                Vector3 v1 = new Vector3(Mathf.Cos(a1) * radius, baseY, Mathf.Sin(a1) * radius);

                // Outer sloped facet
                AddFlatTri(verts, tris, v0, tip, v1);
                // Underside cap
                AddFlatTri(verts, tris, baseCenter, v0, v1);
            }
        }

        internal static Mesh BuildBroadleafCanopyMesh(string meshName)
        {
            List<Vector3> verts = new List<Vector3>();
            List<int> tris = new List<int>();

            // 3 overlapping low-poly faceted clusters forming a rich deciduous crown
            AppendFacetedBlob(verts, tris, center: new Vector3(0f, 0.74f, 0f), scale: new Vector3(0.42f, 0.34f, 0.42f), seed: 11);
            AppendFacetedBlob(verts, tris, center: new Vector3(0.19f, 0.62f, 0.12f), scale: new Vector3(0.28f, 0.24f, 0.28f), seed: 29);
            AppendFacetedBlob(verts, tris, center: new Vector3(-0.18f, 0.64f, -0.10f), scale: new Vector3(0.29f, 0.25f, 0.27f), seed: 53);

            return FinalizeFlatMesh(meshName, verts, tris);
        }

        internal static Mesh BuildFacetedBoulderMesh(string meshName, int seed)
        {
            List<Vector3> verts = new List<Vector3>();
            List<int> tris = new List<int>();

            AppendFacetedBlob(verts, tris, center: new Vector3(0f, 0.20f, 0f), scale: new Vector3(0.36f, 0.26f, 0.32f), seed: seed, flattenBottomY: 0.0f);
            // Small companion stone nestled beside main boulder
            AppendFacetedBlob(verts, tris, center: new Vector3(0.24f, 0.10f, 0.14f), scale: new Vector3(0.16f, 0.13f, 0.15f), seed: seed + 17, flattenBottomY: 0.0f);

            return FinalizeFlatMesh(meshName, verts, tris);
        }

        internal static void AppendFacetedBlob(List<Vector3> verts, List<int> tris, Vector3 center, Vector3 scale, int seed, float? flattenBottomY = null)
        {
            // Base icosahedron (12 vertices, 20 crisp low-poly faces)
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            Vector3[] raw = new Vector3[]
            {
                new Vector3(-1,  t,  0), new Vector3( 1,  t,  0), new Vector3(-1, -t,  0), new Vector3( 1, -t,  0),
                new Vector3( 0, -1,  t), new Vector3( 0,  1,  t), new Vector3( 0, -1, -t), new Vector3( 0,  1, -t),
                new Vector3( t,  0, -1), new Vector3( t,  0,  1), new Vector3(-t,  0, -1), new Vector3(-t,  0,  1)
            };

            System.Random rng = new System.Random(seed);
            Vector3[] displaced = new Vector3[raw.Length];
            for (int i = 0; i < raw.Length; i++)
            {
                Vector3 n = raw[i].normalized;
                float jitter = 0.84f + (float)rng.NextDouble() * 0.32f;
                Vector3 p = center + Vector3.Scale(n * jitter, scale);
                if (flattenBottomY.HasValue && p.y < flattenBottomY.Value)
                {
                    p.y = flattenBottomY.Value;
                }
                displaced[i] = p;
            }

            int[] faces = new int[]
            {
                0,11,5,  0,5,1,   0,1,7,   0,7,10,  0,10,11,
                1,5,9,   5,11,4,  11,10,2, 10,7,6,  7,1,8,
                3,9,4,   3,4,2,   3,2,6,   3,6,8,   3,8,9,
                4,9,5,   2,4,11,  6,2,10,  8,6,7,   9,8,1
            };

            for (int i = 0; i < faces.Length; i += 3)
            {
                Vector3 a = displaced[faces[i]];
                Vector3 b = displaced[faces[i + 1]];
                Vector3 c = displaced[faces[i + 2]];

                // Enforce outward winding relative to blob center
                Vector3 faceCenter = (a + b + c) * (1f / 3f) - center;
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), faceCenter) < 0f)
                {
                    AddFlatTri(verts, tris, a, c, b);
                }
                else
                {
                    AddFlatTri(verts, tris, a, b, c);
                }
            }
        }

        internal static void AddFlatTri(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, Vector3 c)
        {
            int idx = verts.Count;
            verts.Add(a);
            verts.Add(b);
            verts.Add(c);
            tris.Add(idx);
            tris.Add(idx + 1);
            tris.Add(idx + 2);
        }

        internal static Mesh FinalizeFlatMesh(string meshName, List<Vector3> verts, List<int> tris)
        {
            Mesh mesh = new Mesh
            {
                name = meshName
            };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void SafeDestroy(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
        #endregion
    }
}
