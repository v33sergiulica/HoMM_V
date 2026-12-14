using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HommClone.World
{
    /// <summary>
    /// Builds and manages the chunked 3D World Map visual layer without per-tile GameObjects:
    /// - 16x16 WorldTerrainChunk grid strictly at worldY = +0.10f
    /// - Lazy seamless world-space 192x192 (+1px gutter) procedural ground textures per explored chunk
    /// - Warm golden-afternoon Directional Light with soft shadows & Trilight ambient fill
    /// - Combined multi-submesh low-poly stylized tree & mossy boulder meshes per explored chunk
    /// </summary>
    public class WorldTerrainVisuals : MonoBehaviour
    {
        public static WorldTerrainVisuals Instance { get; private set; }

        public const float WalkableGroundY = 0.10f;

        private GameObject _chunksRoot;
        private WorldTerrainChunk[] _chunks;
        private int _chunkCountX;
        private int _chunkCountY;

        private WorldTileType[] _cachedTileTypes;
        private byte[] _cachedZoneIds;
        private byte _centralZoneId;
        private int _mapWidth;
        private int _mapHeight;
        private float _tileSize;
        private int _mapSeed;

        // Runtime-created procedural prop meshes & materials (disposed cleanly in OnDestroy / Rebuild)
        private readonly List<Mesh> _runtimeMeshes = new List<Mesh>();
        private readonly List<Material> _runtimeMaterials = new List<Material>();

        private Mesh _trunkMesh;
        private Mesh _pineCanopyMesh;
        private Mesh _broadleafCanopyMesh;
        private Mesh _boulderMeshA;
        private Mesh _boulderMeshB;

        private CachedPropGeometry _trunkGeom;
        private CachedPropGeometry _pineGeom;
        private CachedPropGeometry _broadleafGeom;
        private CachedPropGeometry _boulderAGeom;
        private CachedPropGeometry _boulderBGeom;

        private Material _unexploredGroundMat;
        private Material _barkMat;
        private Material[] _pineMats;
        private Material[] _broadleafMats;
        private Material[] _rockMats;
        private Material[] _sharedObstacleMaterials;

        public int ChunkCountX => _chunkCountX;
        public int ChunkCountY => _chunkCountY;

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
        /// Rebuilds the 16x16 chunked ground & obstacle scaffold and lighting pass
        /// for the current WorldGridManager state. Chunk textures and combined obstacle meshes
        /// populate lazily as Fog of War reveals tiles (or immediately if Fog of War is disabled).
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

            _mapWidth = width;
            _mapHeight = height;
            _tileSize = tileSize;
            _mapSeed = mapSeed;

            int totalTiles = width * height;
            _cachedTileTypes = new WorldTileType[totalTiles];
            _cachedZoneIds = new byte[totalTiles];
            for (int y = 0; y < height; y++)
            {
                int rowOffset = y * width;
                for (int x = 0; x < width; x++)
                {
                    int idx = rowOffset + x;
                    _cachedTileTypes[idx] = gridManager.GetTileType(x, y);
                    _cachedZoneIds[idx] = gridManager.GetZoneId(x, y);
                }
            }
            _centralZoneId = DetectCentralZoneId(_cachedZoneIds, width, height);

            // Hide any legacy per-tile renderers if present in Editor/fallback scenes
            WorldTile[] legacyTiles = gridManager.GetComponentsInChildren<WorldTile>(true);
            for (int i = 0; i < legacyTiles.Length; i++)
            {
                if (legacyTiles[i] != null)
                {
                    legacyTiles[i].SetUseContinuousGround(true);
                }
            }

            EnsureProceduralPropAssets();

            _chunksRoot = new GameObject("[WORLD_TERRAIN_CHUNKS]");
            _chunksRoot.transform.SetParent(transform, false);

            _chunkCountX = (width + WorldTerrainChunk.ChunkSize - 1) / WorldTerrainChunk.ChunkSize;
            _chunkCountY = (height + WorldTerrainChunk.ChunkSize - 1) / WorldTerrainChunk.ChunkSize;
            _chunks = new WorldTerrainChunk[_chunkCountX * _chunkCountY];

            for (int cy = 0; cy < _chunkCountY; cy++)
            {
                int startY = cy * WorldTerrainChunk.ChunkSize;
                int tileH = Mathf.Min(WorldTerrainChunk.ChunkSize, height - startY);
                for (int cx = 0; cx < _chunkCountX; cx++)
                {
                    int startX = cx * WorldTerrainChunk.ChunkSize;
                    int tileW = Mathf.Min(WorldTerrainChunk.ChunkSize, width - startX);
                    _chunks[cy * _chunkCountX + cx] = new WorldTerrainChunk(
                        _chunksRoot.transform,
                        cx,
                        cy,
                        startX,
                        startY,
                        tileW,
                        tileH,
                        tileSize,
                        _unexploredGroundMat
                    );
                }
            }

            // If Fog of War is explicitly disabled right now, reveal immediately
            var fog = WorldFogOfWarManager.Instance;
            if (fog != null && !fog.EnableFogOfWar)
            {
                RevealAllObstacles();
            }
        }

        public void CleanupRuntimeVisuals()
        {
            if (_chunks != null)
            {
                for (int i = 0; i < _chunks.Length; i++)
                {
                    if (_chunks[i] != null) _chunks[i].Dispose();
                }
                _chunks = null;
            }
            _chunkCountX = 0;
            _chunkCountY = 0;
            _cachedTileTypes = null;
            _cachedZoneIds = null;
            _centralZoneId = 0;
            _mapWidth = 0;
            _mapHeight = 0;

            if (_chunksRoot != null)
            {
                SafeDestroy(_chunksRoot);
                _chunksRoot = null;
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
            _trunkGeom = null;
            _pineGeom = null;
            _broadleafGeom = null;
            _boulderAGeom = null;
            _boulderBGeom = null;
            _unexploredGroundMat = null;
            _barkMat = null;
            _pineMats = null;
            _broadleafMats = null;
            _rockMats = null;
            _sharedObstacleMaterials = null;
        }

        /// <summary>
        /// Incrementally refreshes ONLY the 16x16 chunks overlapping [minX..maxX, minY..maxY]
        /// (expanded by 1 tile so feathered Fog of War borders never uncover unbuilt chunks).
        /// </summary>
        public void MarkDirtyRect(int minX, int minY, int maxX, int maxY, bool[] exploredFlat, bool revealAll = false)
        {
            if (_chunks == null || _cachedTileTypes == null || _mapWidth <= 0 || _mapHeight <= 0) return;

            int clampedMinX = Mathf.Clamp(minX - 1, 0, _mapWidth - 1);
            int clampedMinY = Mathf.Clamp(minY - 1, 0, _mapHeight - 1);
            int clampedMaxX = Mathf.Clamp(maxX + 1, 0, _mapWidth - 1);
            int clampedMaxY = Mathf.Clamp(maxY + 1, 0, _mapHeight - 1);

            int cMinX = clampedMinX / WorldTerrainChunk.ChunkSize;
            int cMaxX = clampedMaxX / WorldTerrainChunk.ChunkSize;
            int cMinY = clampedMinY / WorldTerrainChunk.ChunkSize;
            int cMaxY = clampedMaxY / WorldTerrainChunk.ChunkSize;

            for (int cy = cMinY; cy <= cMaxY && cy < _chunkCountY; cy++)
            {
                int rowOffset = cy * _chunkCountX;
                for (int cx = cMinX; cx <= cMaxX && cx < _chunkCountX; cx++)
                {
                    WorldTerrainChunk chunk = _chunks[rowOffset + cx];
                    if (chunk == null) continue;

                    chunk.RefreshForExploration(
                        _cachedTileTypes,
                        _mapWidth,
                        _mapHeight,
                        _tileSize,
                        _mapSeed,
                        exploredFlat,
                        revealAll,
                        _trunkGeom,
                        _pineGeom,
                        _broadleafGeom,
                        _boulderAGeom,
                        _boulderBGeom,
                        _sharedObstacleMaterials,
                        _cachedZoneIds,
                        _centralZoneId
                    );
                }
            }
        }

        private static byte DetectCentralZoneId(byte[] zoneIds, int width, int height)
        {
            if (zoneIds == null || zoneIds.Length < width * height || width <= 0 || height <= 0) return 0;

            int midX = width / 2;
            int midY = height / 2;
            int minX = Mathf.Max(0, midX - 3);
            int maxX = Mathf.Min(width - 1, midX + 3);
            int minY = Mathf.Max(0, midY - 3);
            int maxY = Mathf.Min(height - 1, midY + 3);

            int[] counts = new int[256];
            byte bestId = 0;
            int bestCount = 0;

            for (int y = minY; y <= maxY; y++)
            {
                int row = y * width;
                for (int x = minX; x <= maxX; x++)
                {
                    byte zid = zoneIds[row + x];
                    if (zid <= 2) continue;
                    int c = ++counts[zid];
                    if (c > bestCount)
                    {
                        bestCount = c;
                        bestId = zid;
                    }
                }
            }

            return bestId;
        }

        /// <summary>
        /// Refreshes all chunks from a flat row-major explored array (used on player turn switch or full fog load).
        /// </summary>
        public void UpdateObstacleFogVisibilityFlat(bool[] exploredFlat, int gridWidth, int gridHeight)
        {
            if (_chunks == null || exploredFlat == null || gridWidth != _mapWidth || gridHeight != _mapHeight) return;
            MarkDirtyRect(0, 0, gridWidth - 1, gridHeight - 1, exploredFlat, revealAll: false);
        }

        /// <summary>
        /// Legacy 2D bool[,] signature preserved for backward compatibility.
        /// </summary>
        public void UpdateObstacleFogVisibility(bool[,] explored, int gridWidth, int gridHeight)
        {
            if (explored == null || _chunks == null || gridWidth != _mapWidth || gridHeight != _mapHeight) return;

            bool[] flat = new bool[gridWidth * gridHeight];
            for (int y = 0; y < gridHeight; y++)
            {
                int rowOffset = y * gridWidth;
                for (int x = 0; x < gridWidth; x++)
                {
                    flat[rowOffset + x] = explored[x, y];
                }
            }
            MarkDirtyRect(0, 0, gridWidth - 1, gridHeight - 1, flat, revealAll: false);
        }

        public void RevealAllObstacles()
        {
            if (_chunks == null || _mapWidth <= 0 || _mapHeight <= 0) return;
            MarkDirtyRect(0, 0, _mapWidth - 1, _mapHeight - 1, exploredFlat: null, revealAll: true);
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

        #region Procedural Obstacle Geometry & Shared Materials
        private void EnsureProceduralPropAssets()
        {
            if (_barkMat != null) return;

            // Unexplored chunk ground material matches the obsidian fog shroud (#060608)
            _unexploredGroundMat = RegisterMaterial(MaterialUtils.CreateURPLitMaterial(
                "Mat_WorldGround_UnexploredChunk",
                new Color(0.0235f, 0.0235f, 0.0314f, 1f),
                smoothness: 0.0f,
                metallic: 0.0f
            ));

            // Shared URP Lit materials for combined obstacle submeshes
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

            _sharedObstacleMaterials = new Material[WorldTerrainChunk.MaterialSlotCount];
            _sharedObstacleMaterials[0] = _barkMat;
            _sharedObstacleMaterials[1] = _pineMats[0];
            _sharedObstacleMaterials[2] = _pineMats[1];
            _sharedObstacleMaterials[3] = _pineMats[2];
            _sharedObstacleMaterials[4] = _broadleafMats[0];
            _sharedObstacleMaterials[5] = _broadleafMats[1];
            _sharedObstacleMaterials[6] = _broadleafMats[2];
            _sharedObstacleMaterials[7] = _rockMats[0];
            _sharedObstacleMaterials[8] = _rockMats[1];
            _sharedObstacleMaterials[9] = _rockMats[2];

            // Pre-build flat-shaded stylized low-poly template meshes and cache CPU vertex arrays
            _trunkMesh = RegisterMesh(BuildTaperedCylinderMesh("Mesh_Prop_Trunk", bottomRadius: 0.095f, topRadius: 0.055f, height: 0.42f, sides: 6));
            _pineCanopyMesh = RegisterMesh(BuildLayeredPineCanopyMesh("Mesh_Prop_PineCanopy"));
            _broadleafCanopyMesh = RegisterMesh(BuildBroadleafCanopyMesh("Mesh_Prop_BroadleafCanopy"));
            _boulderMeshA = RegisterMesh(BuildFacetedBoulderMesh("Mesh_Prop_BoulderA", seed: 101));
            _boulderMeshB = RegisterMesh(BuildFacetedBoulderMesh("Mesh_Prop_BoulderB", seed: 277));

            _trunkGeom = new CachedPropGeometry(_trunkMesh);
            _pineGeom = new CachedPropGeometry(_pineCanopyMesh);
            _broadleafGeom = new CachedPropGeometry(_broadleafCanopyMesh);
            _boulderAGeom = new CachedPropGeometry(_boulderMeshA);
            _boulderBGeom = new CachedPropGeometry(_boulderMeshB);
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

                AddFlatTri(verts, tris, v0, tip, v1);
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
            AppendFacetedBlob(verts, tris, center: new Vector3(0.24f, 0.10f, 0.14f), scale: new Vector3(0.16f, 0.13f, 0.15f), seed: seed + 17, flattenBottomY: 0.0f);

            return FinalizeFlatMesh(meshName, verts, tris);
        }

        internal static void AppendFacetedBlob(List<Vector3> verts, List<int> tris, Vector3 center, Vector3 scale, int seed, float? flattenBottomY = null)
        {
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
