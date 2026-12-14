using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HommClone.World
{
    /// <summary>
    /// Cached CPU geometry for a procedural low-poly obstacle mesh so chunk rebuilding
    /// transforms vertices directly into a combined multi-submesh Mesh with zero GameObject overhead.
    /// </summary>
    internal sealed class CachedPropGeometry
    {
        public readonly Vector3[] Vertices;
        public readonly Vector3[] Normals;
        public readonly int[] Triangles;

        public CachedPropGeometry(Mesh mesh)
        {
            if (mesh != null)
            {
                Vertices = mesh.vertices;
                Normals = mesh.normals;
                Triangles = mesh.triangles;
            }
            else
            {
                Vertices = System.Array.Empty<Vector3>();
                Normals = System.Array.Empty<Vector3>();
                Triangles = System.Array.Empty<int>();
            }
        }
    }

    /// <summary>
    /// Represents a single 16x16 (or clamped edge) tile chunk on the World Map.
    /// Owns:
    /// - 1 ground quad MeshRenderer whose seamless world-space 192x192 (+1px gutter) texture
    ///   is generated lazily only when the chunk becomes explored (dark shroud material before then).
    /// - 1 combined multi-submesh obstacle MeshRenderer containing only explored trees & boulders.
    /// </summary>
    internal sealed class WorldTerrainChunk
    {
        public const int ChunkSize = 16;
        public const int PixelsPerTile = 12;
        public const int MaterialSlotCount = 10; // 0: bark, 1-3: pine, 4-6: broadleaf, 7-9: rock

        public readonly int ChunkX;
        public readonly int ChunkY;
        public readonly int StartX;
        public readonly int StartY;
        public readonly int TileWidth;
        public readonly int TileHeight;

        private GameObject _chunkRoot;
        private GameObject _groundObj;
        private Mesh _groundMesh;
        private MeshRenderer _groundRenderer;
        private Texture2D _groundTexture;
        private Material _groundMaterial;
        private bool _hasGroundTexture;

        private GameObject _obstacleObj;
        private Mesh _obstacleMesh;
        private MeshFilter _obstacleFilter;
        private MeshRenderer _obstacleRenderer;
        private int _lastRevealedObstacleCount = -1;
        private int _lastRevealedObstacleHash = 0;

        // Shared scratch buffers across all chunk rebuilds (single-threaded main thread)
        private static readonly List<Vector3> ScratchVerts = new List<Vector3>(8192);
        private static readonly List<Vector3> ScratchNorms = new List<Vector3>(8192);
        private static readonly List<int>[] ScratchSubTris = CreateSubmeshLists();
        private static readonly List<Material> ScratchActiveMats = new List<Material>(MaterialSlotCount);
        private static Color32[] _scratchGroundPixels;

        private static List<int>[] CreateSubmeshLists()
        {
            var arr = new List<int>[MaterialSlotCount];
            for (int i = 0; i < MaterialSlotCount; i++)
            {
                arr[i] = new List<int>(2048);
            }
            return arr;
        }

        public WorldTerrainChunk(
            Transform parent,
            int chunkX,
            int chunkY,
            int startX,
            int startY,
            int tileWidth,
            int tileHeight,
            float tileSize,
            Material unexploredGroundMaterial)
        {
            ChunkX = chunkX;
            ChunkY = chunkY;
            StartX = startX;
            StartY = startY;
            TileWidth = tileWidth;
            TileHeight = tileHeight;

            _chunkRoot = new GameObject($"Chunk_{chunkX}_{chunkY}");
            _chunkRoot.transform.SetParent(parent, false);

            BuildGroundQuad(tileSize, unexploredGroundMaterial);
            BuildObstacleHolder();
        }

        private void BuildGroundQuad(float tileSize, Material initialMat)
        {
            float minX = (StartX - 0.5f) * tileSize;
            float maxX = (StartX + TileWidth - 0.5f) * tileSize;
            float minZ = (StartY - 0.5f) * tileSize;
            float maxZ = (StartY + TileHeight - 0.5f) * tileSize;
            float y = WorldTerrainVisuals.WalkableGroundY;

            // 1-texel seamless border gutter on every edge so adjacent chunks sample identical boundary texels
            int texW = TileWidth * PixelsPerTile + 2;
            int texH = TileHeight * PixelsPerTile + 2;
            float uMin = 1f / texW;
            float uMax = (texW - 1f) / (float)texW;
            float vMin = 1f / texH;
            float vMax = (texH - 1f) / (float)texH;

            _groundMesh = new Mesh { name = $"Mesh_GroundChunk_{ChunkX}_{ChunkY}" };
            _groundMesh.vertices = new Vector3[]
            {
                new Vector3(minX, y, minZ),
                new Vector3(minX, y, maxZ),
                new Vector3(maxX, y, maxZ),
                new Vector3(maxX, y, minZ)
            };
            _groundMesh.normals = new Vector3[]
            {
                Vector3.up, Vector3.up, Vector3.up, Vector3.up
            };
            _groundMesh.uv = new Vector2[]
            {
                new Vector2(uMin, vMin),
                new Vector2(uMin, vMax),
                new Vector2(uMax, vMax),
                new Vector2(uMax, vMin)
            };
            _groundMesh.triangles = new int[] { 0, 1, 2, 0, 2, 3 };
            _groundMesh.RecalculateBounds();

            _groundObj = new GameObject("Ground");
            _groundObj.transform.SetParent(_chunkRoot.transform, false);

            MeshFilter mf = _groundObj.AddComponent<MeshFilter>();
            mf.sharedMesh = _groundMesh;

            _groundRenderer = _groundObj.AddComponent<MeshRenderer>();
            _groundRenderer.sharedMaterial = initialMat;
            _groundRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _groundRenderer.receiveShadows = true;
        }

        private void BuildObstacleHolder()
        {
            _obstacleObj = new GameObject("Obstacles");
            _obstacleObj.transform.SetParent(_chunkRoot.transform, false);

            _obstacleFilter = _obstacleObj.AddComponent<MeshFilter>();
            _obstacleRenderer = _obstacleObj.AddComponent<MeshRenderer>();
            _obstacleRenderer.shadowCastingMode = ShadowCastingMode.On;
            _obstacleRenderer.receiveShadows = true;
            _obstacleRenderer.enabled = false;
        }

        /// <summary>
        /// Refreshes this chunk's ground texture (lazily once explored) and combined static obstacle mesh.
        /// </summary>
        public void RefreshForExploration(
            WorldTileType[] tileTypes,
            int mapWidth,
            int mapHeight,
            float tileSize,
            int mapSeed,
            bool[] exploredFlat,
            bool revealAll,
            CachedPropGeometry trunkGeom,
            CachedPropGeometry pineGeom,
            CachedPropGeometry broadleafGeom,
            CachedPropGeometry boulderAGeom,
            CachedPropGeometry boulderBGeom,
            Material[] sharedMaterials,
            byte[] zoneIds = null,
            byte centralZoneId = 0)
        {
            if (tileTypes == null || mapWidth <= 0 || mapHeight <= 0) return;

            bool anyExploredNearChunk = revealAll;
            if (!anyExploredNearChunk && exploredFlat != null)
            {
                // Expand check by 1 tile around chunk so feathered fog edges never reveal an unbuilt dark chunk
                int checkMinX = Mathf.Max(0, StartX - 1);
                int checkMaxX = Mathf.Min(mapWidth - 1, StartX + TileWidth);
                int checkMinY = Mathf.Max(0, StartY - 1);
                int checkMaxY = Mathf.Min(mapHeight - 1, StartY + TileHeight);

                for (int y = checkMinY; y <= checkMaxY && !anyExploredNearChunk; y++)
                {
                    int rowOffset = y * mapWidth;
                    for (int x = checkMinX; x <= checkMaxX; x++)
                    {
                        if (exploredFlat[rowOffset + x])
                        {
                            anyExploredNearChunk = true;
                            break;
                        }
                    }
                }
            }

            if (anyExploredNearChunk && !_hasGroundTexture)
            {
                BuildGroundTexture(tileTypes, mapWidth, mapHeight, mapSeed, zoneIds, centralZoneId);
            }

            // Compute fast visibility signature for mountain tiles in this chunk to skip redundant mesh rebuilds
            int revealedCount = 0;
            int revealedHash = 17;
            int endX = StartX + TileWidth;
            int endY = StartY + TileHeight;

            for (int y = StartY; y < endY; y++)
            {
                int rowOffset = y * mapWidth;
                for (int x = StartX; x < endX; x++)
                {
                    int idx = rowOffset + x;
                    if (tileTypes[idx] != WorldTileType.Mountain) continue;
                    if (revealAll || (exploredFlat != null && exploredFlat[idx]))
                    {
                        revealedCount++;
                        revealedHash = unchecked(revealedHash * 31 + idx);
                    }
                }
            }

            if (revealedCount == _lastRevealedObstacleCount && revealedHash == _lastRevealedObstacleHash)
            {
                return;
            }

            _lastRevealedObstacleCount = revealedCount;
            _lastRevealedObstacleHash = revealedHash;

            if (revealedCount == 0)
            {
                if (_obstacleRenderer != null) _obstacleRenderer.enabled = false;
                if (_obstacleMesh != null) _obstacleMesh.Clear();
                return;
            }

            RebuildObstacleMesh(
                tileTypes,
                mapWidth,
                mapHeight,
                tileSize,
                mapSeed,
                exploredFlat,
                revealAll,
                trunkGeom,
                pineGeom,
                broadleafGeom,
                boulderAGeom,
                boulderBGeom,
                sharedMaterials
            );
        }

        private void BuildGroundTexture(WorldTileType[] tileTypes, int mapWidth, int mapHeight, int mapSeed, byte[] zoneIds = null, byte centralZoneId = 0)
        {
            int texW = TileWidth * PixelsPerTile + 2;
            int texH = TileHeight * PixelsPerTile + 2;
            int pixelCount = texW * texH;

            if (_scratchGroundPixels == null || _scratchGroundPixels.Length < pixelCount)
            {
                _scratchGroundPixels = new Color32[pixelCount];
            }

            Color32[] pixels = (_scratchGroundPixels.Length == pixelCount)
                ? _scratchGroundPixels
                : new Color32[pixelCount];

            // Deterministic Perlin noise offsets from mapSeed (identical world-space formula across all chunks)
            float s1 = ((mapSeed & 1023) * 0.37f) + 13.7f;
            float s2 = (((mapSeed >> 5) & 1023) * 0.41f) + 41.3f;
            float s3 = (((mapSeed >> 10) & 1023) * 0.29f) + 73.1f;
            float s4 = (((mapSeed >> 3) & 1023) * 0.53f) + 19.9f;

            float invPpt = 1.0f / PixelsPerTile;
            int maxXIdx = mapWidth - 1;
            int maxYIdx = mapHeight - 1;
            int worldPixelBaseX = StartX * PixelsPerTile - 1;
            int worldPixelBaseY = StartY * PixelsPerTile - 1;
            bool hasZones = zoneIds != null && zoneIds.Length >= mapWidth * mapHeight;

            // Biome 0 (P1 Haven Homeland): Lush emerald meadow grass with warm dirt patches
            const float hGrassDeepR = 0.11f, hGrassDeepG = 0.29f, hGrassDeepB = 0.10f;
            const float hGrassMidR  = 0.21f, hGrassMidG  = 0.44f, hGrassMidB  = 0.14f;
            const float hGrassSunR  = 0.37f, hGrassSunG  = 0.52f, hGrassSunB  = 0.18f;
            const float hDirtDarkR  = 0.24f, hDirtDarkG  = 0.19f, hDirtDarkB  = 0.13f;
            const float hDirtMidR   = 0.37f, hDirtMidG   = 0.29f, hDirtMidB   = 0.19f;
            const float hDirtWarmR  = 0.48f, hDirtWarmG  = 0.39f, hDirtWarmB  = 0.26f;
            const float hForDarkR   = 0.09f, hForDarkG   = 0.20f, hForDarkB   = 0.09f;
            const float hForMossR   = 0.19f, hForMossG   = 0.30f, hForMossB   = 0.14f;

            // Biome 1 (P2 Necropolis Homeland): Dark blighted ashen soil with sickly mossy olive/slate patches
            const float nGrassDeepR = 0.14f, nGrassDeepG = 0.18f, nGrassDeepB = 0.13f;
            const float nGrassMidR  = 0.21f, nGrassMidG  = 0.26f, nGrassMidB  = 0.17f;
            const float nGrassSunR  = 0.24f, nGrassSunG  = 0.28f, nGrassSunB  = 0.22f;
            const float nDirtDarkR  = 0.12f, nDirtDarkG  = 0.12f, nDirtDarkB  = 0.13f;
            const float nDirtMidR   = 0.20f, nDirtMidG   = 0.20f, nDirtMidB   = 0.20f;
            const float nDirtWarmR  = 0.28f, nDirtWarmG  = 0.28f, nDirtWarmB  = 0.26f;
            const float nForDarkR   = 0.09f, nForDarkG   = 0.10f, nForDarkB   = 0.11f;
            const float nForMossR   = 0.16f, nForMossG   = 0.19f, nForMossB   = 0.16f;

            // Biome 2 (Central Treasure Zone): Rich dark volcanic/slate highland earth with warm golden-brown rock veins
            const float cGrassDeepR = 0.14f, cGrassDeepG = 0.13f, cGrassDeepB = 0.16f;
            const float cGrassMidR  = 0.22f, cGrassMidG  = 0.20f, cGrassMidB  = 0.22f;
            const float cGrassVeinR = 0.44f, cGrassVeinG = 0.31f, cGrassVeinB = 0.16f;
            const float cDirtDarkR  = 0.15f, cDirtDarkG  = 0.12f, cDirtDarkB  = 0.13f;
            const float cDirtMidR   = 0.25f, cDirtMidG   = 0.19f, cDirtMidB   = 0.16f;
            const float cDirtWarmR  = 0.45f, cDirtWarmG  = 0.32f, cDirtWarmB  = 0.17f;
            const float cForDarkR   = 0.10f, cForDarkG   = 0.09f, cForDarkB   = 0.12f;
            const float cForMossR   = 0.27f, cForMossG   = 0.20f, cForMossB   = 0.15f;

            // Biome 3 (Flank / Expansion Zones): Rugged autumn highland ochre & mossy grass
            const float fGrassDeepR = 0.23f, fGrassDeepG = 0.27f, fGrassDeepB = 0.11f;
            const float fGrassMidR  = 0.39f, fGrassMidG  = 0.36f, fGrassMidB  = 0.15f;
            const float fGrassSunR  = 0.52f, fGrassSunG  = 0.39f, fGrassSunB  = 0.16f;
            const float fDirtDarkR  = 0.24f, fDirtDarkG  = 0.17f, fDirtDarkB  = 0.11f;
            const float fDirtMidR   = 0.36f, fDirtMidG   = 0.26f, fDirtMidB   = 0.15f;
            const float fDirtWarmR  = 0.48f, fDirtWarmG  = 0.35f, fDirtWarmB  = 0.19f;
            const float fForDarkR   = 0.17f, fForDarkG   = 0.19f, fForDarkB   = 0.09f;
            const float fForMossR   = 0.31f, fForMossG   = 0.26f, fForMossB   = 0.13f;

            // Crisp cobblestone Road palette (readable across every biome)
            const float rStoneDarkR = 0.48f, rStoneDarkG = 0.43f, rStoneDarkB = 0.36f;
            const float rStoneLightR = 0.66f, rStoneLightG = 0.60f, rStoneLightB = 0.49f;
            const float rMortarR = 0.31f, rMortarG = 0.27f, rMortarB = 0.22f;

            const float wBankR = 0.35f, wBankG = 0.33f, wBankB = 0.23f;
            const float wShallowR = 0.14f, wShallowG = 0.34f, wShallowB = 0.39f;
            const float wDeepR = 0.08f, wDeepG = 0.20f, wDeepB = 0.31f;

            for (int py = 0; py < texH; py++)
            {
                int wpy = worldPixelBaseY + py;
                float gy = (wpy + 0.5f) * invPpt - 0.5f;
                int rowOffset = py * texW;

                for (int px = 0; px < texW; px++)
                {
                    int wpx = worldPixelBaseX + px;
                    float gx = (wpx + 0.5f) * invPpt - 0.5f;

                    float nLow = Mathf.PerlinNoise(gx * 0.26f + s1, gy * 0.26f + s2);
                    float nMid = Mathf.PerlinNoise(gx * 0.85f + s3, gy * 0.85f + s4);
                    float nFine = Mathf.PerlinNoise(gx * 3.1f + s2, gy * 3.1f + s1);
                    float nWarpX = Mathf.PerlinNoise(gx * 0.92f + s4, gy * 0.92f + s3) - 0.5f;
                    float nWarpY = Mathf.PerlinNoise(gx * 0.92f + s2 + 11.1f, gy * 0.92f + s1 + 7.3f) - 0.5f;

                    int hash = unchecked((wpx * 374761393) ^ (wpy * 668265263) ^ mapSeed);
                    hash = unchecked((hash ^ (hash >> 13)) * 1274126177);
                    float microGrain = (((hash ^ (hash >> 16)) & 255) * (1f / 255f) - 0.5f) * 0.075f;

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
                    AccumulateTerrainWeight(tileTypes[cy0 * mapWidth + cx0], b00, ref wGrass, ref wDirt, ref wWater, ref wMountain);
                    AccumulateTerrainWeight(tileTypes[cy0 * mapWidth + cx1], b10, ref wGrass, ref wDirt, ref wWater, ref wMountain);
                    AccumulateTerrainWeight(tileTypes[cy1 * mapWidth + cx0], b01, ref wGrass, ref wDirt, ref wWater, ref wMountain);
                    AccumulateTerrainWeight(tileTypes[cy1 * mapWidth + cx1], b11, ref wGrass, ref wDirt, ref wWater, ref wMountain);

                    // Seamless world-space smooth biome kernel (noise-dithered across zone edges & chunk gutters)
                    float bw0 = 0f, bw1 = 0f, bw2 = 0f, bw3 = 0f;
                    if (hasZones)
                    {
                        float bwx = gx + nWarpX * 0.78f;
                        float bwy = gy + nWarpY * 0.78f;
                        int bx0 = Mathf.FloorToInt(bwx);
                        int by0 = Mathf.FloorToInt(bwy);
                        float bfx = SmoothStep01(bwx - bx0);
                        float bfy = SmoothStep01(bwy - by0);

                        int bcx0 = bx0 < 0 ? 0 : (bx0 > maxXIdx ? maxXIdx : bx0);
                        int bcy0 = by0 < 0 ? 0 : (by0 > maxYIdx ? maxYIdx : by0);
                        int bcx1 = (bx0 + 1) < 0 ? 0 : ((bx0 + 1) > maxXIdx ? maxXIdx : (bx0 + 1));
                        int bcy1 = (by0 + 1) < 0 ? 0 : ((by0 + 1) > maxYIdx ? maxYIdx : (by0 + 1));

                        AccumulateBiomeWeight(zoneIds[bcy0 * mapWidth + bcx0], centralZoneId, (1f - bfx) * (1f - bfy) * 0.56f, ref bw0, ref bw1, ref bw2, ref bw3);
                        AccumulateBiomeWeight(zoneIds[bcy0 * mapWidth + bcx1], centralZoneId, bfx * (1f - bfy) * 0.56f, ref bw0, ref bw1, ref bw2, ref bw3);
                        AccumulateBiomeWeight(zoneIds[bcy1 * mapWidth + bcx0], centralZoneId, (1f - bfx) * bfy * 0.56f, ref bw0, ref bw1, ref bw2, ref bw3);
                        AccumulateBiomeWeight(zoneIds[bcy1 * mapWidth + bcx1], centralZoneId, bfx * bfy * 0.56f, ref bw0, ref bw1, ref bw2, ref bw3);

                        // Outer 4-tap cardinal feather (+/-0.95 tiles in world space) for smooth cross-border transitions
                        int kMidX = Mathf.Clamp(Mathf.RoundToInt(bwx), 0, maxXIdx);
                        int kMidY = Mathf.Clamp(Mathf.RoundToInt(bwy), 0, maxYIdx);
                        int kMinX = Mathf.Clamp(Mathf.RoundToInt(bwx - 0.95f), 0, maxXIdx);
                        int kMaxX = Mathf.Clamp(Mathf.RoundToInt(bwx + 0.95f), 0, maxXIdx);
                        int kMinY = Mathf.Clamp(Mathf.RoundToInt(bwy - 0.95f), 0, maxYIdx);
                        int kMaxY = Mathf.Clamp(Mathf.RoundToInt(bwy + 0.95f), 0, maxYIdx);

                        AccumulateBiomeWeight(zoneIds[kMidY * mapWidth + kMinX], centralZoneId, 0.11f, ref bw0, ref bw1, ref bw2, ref bw3);
                        AccumulateBiomeWeight(zoneIds[kMidY * mapWidth + kMaxX], centralZoneId, 0.11f, ref bw0, ref bw1, ref bw2, ref bw3);
                        AccumulateBiomeWeight(zoneIds[kMinY * mapWidth + kMidX], centralZoneId, 0.11f, ref bw0, ref bw1, ref bw2, ref bw3);
                        AccumulateBiomeWeight(zoneIds[kMaxY * mapWidth + kMidX], centralZoneId, 0.11f, ref bw0, ref bw1, ref bw2, ref bw3);
                    }
                    else
                    {
                        bw0 = 1f;
                    }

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
                        (tileTypes[rcy0 * mapWidth + rcx0] == WorldTileType.Road ? (1f - rfx) * (1f - rfy) : 0f) +
                        (tileTypes[rcy0 * mapWidth + rcx1] == WorldTileType.Road ? rfx * (1f - rfy) : 0f) +
                        (tileTypes[rcy1 * mapWidth + rcx0] == WorldTileType.Road ? (1f - rfx) * rfy : 0f) +
                        (tileTypes[rcy1 * mapWidth + rcx1] == WorldTileType.Road ? rfx * rfy : 0f);

                    float grassBlend1 = Mathf.Clamp01(nLow * 0.72f + nMid * 0.28f);
                    float grassSunMask = SmoothStepRange(0.56f, 0.86f, nLow * 0.65f + nMid * 0.35f);
                    float dirtMix = Mathf.Clamp01(nLow * 0.55f + nMid * 0.45f);
                    float dirtWarm = SmoothStepRange(0.55f, 0.85f, nFine * 0.5f + nMid * 0.5f);
                    float fMix = Mathf.Clamp01(nMid * 0.6f + nFine * 0.4f);

                    // Ridge-style vein mask for Central Treasure volcanic golden-brown mineral seams
                    float veinRaw = 1f - Mathf.Abs(nMid * 2f - 1f);
                    float veinMask = SmoothStepRange(0.70f, 0.96f, veinRaw * 0.75f + nFine * 0.25f);

                    float grR = 0f, grG = 0f, grB = 0f;
                    float diR = 0f, diG = 0f, diB = 0f;
                    float foR = 0f, foG = 0f, foB = 0f;

                    if (bw0 > 0.001f)
                    {
                        float tR = Mathf.Lerp(Mathf.Lerp(hGrassDeepR, hGrassMidR, grassBlend1), hGrassSunR, grassSunMask * 0.65f);
                        float tG = Mathf.Lerp(Mathf.Lerp(hGrassDeepG, hGrassMidG, grassBlend1), hGrassSunG, grassSunMask * 0.65f);
                        float tB = Mathf.Lerp(Mathf.Lerp(hGrassDeepB, hGrassMidB, grassBlend1), hGrassSunB, grassSunMask * 0.65f);
                        grR += tR * bw0; grG += tG * bw0; grB += tB * bw0;

                        diR += Mathf.Lerp(Mathf.Lerp(hDirtDarkR, hDirtMidR, dirtMix), hDirtWarmR, dirtWarm * 0.45f) * bw0;
                        diG += Mathf.Lerp(Mathf.Lerp(hDirtDarkG, hDirtMidG, dirtMix), hDirtWarmG, dirtWarm * 0.45f) * bw0;
                        diB += Mathf.Lerp(Mathf.Lerp(hDirtDarkB, hDirtMidB, dirtMix), hDirtWarmB, dirtWarm * 0.45f) * bw0;

                        foR += Mathf.Lerp(hForDarkR, hForMossR, fMix) * bw0;
                        foG += Mathf.Lerp(hForDarkG, hForMossG, fMix) * bw0;
                        foB += Mathf.Lerp(hForDarkB, hForMossB, fMix) * bw0;
                    }

                    if (bw1 > 0.001f)
                    {
                        float tR = Mathf.Lerp(Mathf.Lerp(nGrassDeepR, nGrassMidR, grassBlend1), nGrassSunR, grassSunMask * 0.55f);
                        float tG = Mathf.Lerp(Mathf.Lerp(nGrassDeepG, nGrassMidG, grassBlend1), nGrassSunG, grassSunMask * 0.55f);
                        float tB = Mathf.Lerp(Mathf.Lerp(nGrassDeepB, nGrassMidB, grassBlend1), nGrassSunB, grassSunMask * 0.55f);
                        grR += tR * bw1; grG += tG * bw1; grB += tB * bw1;

                        diR += Mathf.Lerp(Mathf.Lerp(nDirtDarkR, nDirtMidR, dirtMix), nDirtWarmR, dirtWarm * 0.45f) * bw1;
                        diG += Mathf.Lerp(Mathf.Lerp(nDirtDarkG, nDirtMidG, dirtMix), nDirtWarmG, dirtWarm * 0.45f) * bw1;
                        diB += Mathf.Lerp(Mathf.Lerp(nDirtDarkB, nDirtMidB, dirtMix), nDirtWarmB, dirtWarm * 0.45f) * bw1;

                        foR += Mathf.Lerp(nForDarkR, nForMossR, fMix) * bw1;
                        foG += Mathf.Lerp(nForDarkG, nForMossG, fMix) * bw1;
                        foB += Mathf.Lerp(nForDarkB, nForMossB, fMix) * bw1;
                    }

                    if (bw2 > 0.001f)
                    {
                        float tR = Mathf.Lerp(Mathf.Lerp(cGrassDeepR, cGrassMidR, grassBlend1), cGrassVeinR, veinMask * 0.72f);
                        float tG = Mathf.Lerp(Mathf.Lerp(cGrassDeepG, cGrassMidG, grassBlend1), cGrassVeinG, veinMask * 0.72f);
                        float tB = Mathf.Lerp(Mathf.Lerp(cGrassDeepB, cGrassMidB, grassBlend1), cGrassVeinB, veinMask * 0.72f);
                        grR += tR * bw2; grG += tG * bw2; grB += tB * bw2;

                        diR += Mathf.Lerp(Mathf.Lerp(cDirtDarkR, cDirtMidR, dirtMix), cDirtWarmR, Mathf.Max(dirtWarm * 0.45f, veinMask * 0.65f)) * bw2;
                        diG += Mathf.Lerp(Mathf.Lerp(cDirtDarkG, cDirtMidG, dirtMix), cDirtWarmG, Mathf.Max(dirtWarm * 0.45f, veinMask * 0.65f)) * bw2;
                        diB += Mathf.Lerp(Mathf.Lerp(cDirtDarkB, cDirtMidB, dirtMix), cDirtWarmB, Mathf.Max(dirtWarm * 0.45f, veinMask * 0.65f)) * bw2;

                        foR += Mathf.Lerp(cForDarkR, cForMossR, fMix) * bw2;
                        foG += Mathf.Lerp(cForDarkG, cForMossG, fMix) * bw2;
                        foB += Mathf.Lerp(cForDarkB, cForMossB, fMix) * bw2;
                    }

                    if (bw3 > 0.001f)
                    {
                        float tR = Mathf.Lerp(Mathf.Lerp(fGrassDeepR, fGrassMidR, grassBlend1), fGrassSunR, grassSunMask * 0.68f);
                        float tG = Mathf.Lerp(Mathf.Lerp(fGrassDeepG, fGrassMidG, grassBlend1), fGrassSunG, grassSunMask * 0.68f);
                        float tB = Mathf.Lerp(Mathf.Lerp(fGrassDeepB, fGrassMidB, grassBlend1), fGrassSunB, grassSunMask * 0.68f);
                        grR += tR * bw3; grG += tG * bw3; grB += tB * bw3;

                        diR += Mathf.Lerp(Mathf.Lerp(fDirtDarkR, fDirtMidR, dirtMix), fDirtWarmR, dirtWarm * 0.50f) * bw3;
                        diG += Mathf.Lerp(Mathf.Lerp(fDirtDarkG, fDirtMidG, dirtMix), fDirtWarmG, dirtWarm * 0.50f) * bw3;
                        diB += Mathf.Lerp(Mathf.Lerp(fDirtDarkB, fDirtMidB, dirtMix), fDirtWarmB, dirtWarm * 0.50f) * bw3;

                        foR += Mathf.Lerp(fForDarkR, fForMossR, fMix) * bw3;
                        foG += Mathf.Lerp(fForDarkG, fForMossG, fMix) * bw3;
                        foB += Mathf.Lerp(fForDarkB, fForMossB, fMix) * bw3;
                    }

                    grR += (nFine - 0.5f) * 0.055f;
                    grG += (nFine - 0.5f) * 0.065f;
                    grB += (nFine - 0.5f) * 0.040f;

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

                    if (rawRoad > 0.04f)
                    {
                        float shoulder = SmoothStepRange(0.06f, 0.42f, rawRoad);
                        outR = Mathf.Lerp(outR, diR * 1.08f, shoulder * 0.68f);
                        outG = Mathf.Lerp(outG, diG * 1.06f, shoulder * 0.68f);
                        outB = Mathf.Lerp(outB, diB * 1.02f, shoulder * 0.68f);

                        float cobbleMask = SmoothStepRange(0.34f, 0.68f, rawRoad + (nFine - 0.5f) * 0.18f);
                        if (cobbleMask > 0.001f)
                        {
                            float cellScaleY = 4.5f;
                            float cellScaleX = 3.8f;
                            float cy = gy * cellScaleY;
                            int row = Mathf.FloorToInt(cy);
                            float cx = gx * cellScaleX + ((row & 1) == 0 ? 0f : 0.5f);
                            int col = Mathf.FloorToInt(cx);

                            float lx = (cx - col) - 0.5f;
                            float ly = (cy - row) - 0.5f;
                            int stoneHash = unchecked((col * 73856093) ^ (row * 19349663) ^ mapSeed);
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

            _groundTexture = new Texture2D(texW, texH, TextureFormat.RGBA32, mipChain: true)
            {
                name = $"Tex_WorldGround_Chunk_{ChunkX}_{ChunkY}",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 4
            };
            _groundTexture.SetPixels32(pixels);
            _groundTexture.Apply(updateMipmaps: true, makeNoLongerReadable: true);

            _groundMaterial = MaterialUtils.CreateURPLitMaterial(
                $"Mat_WorldGround_Chunk_{ChunkX}_{ChunkY}",
                Color.white,
                _groundTexture,
                smoothness: 0.12f,
                metallic: 0.0f
            );

            if (_groundRenderer != null)
            {
                _groundRenderer.sharedMaterial = _groundMaterial;
            }
            _hasGroundTexture = true;
        }

        private void RebuildObstacleMesh(
            WorldTileType[] tileTypes,
            int mapWidth,
            int mapHeight,
            float tileSize,
            int mapSeed,
            bool[] exploredFlat,
            bool revealAll,
            CachedPropGeometry trunkGeom,
            CachedPropGeometry pineGeom,
            CachedPropGeometry broadleafGeom,
            CachedPropGeometry boulderAGeom,
            CachedPropGeometry boulderBGeom,
            Material[] sharedMaterials)
        {
            ScratchVerts.Clear();
            ScratchNorms.Clear();
            for (int m = 0; m < MaterialSlotCount; m++)
            {
                ScratchSubTris[m].Clear();
            }

            int endX = StartX + TileWidth;
            int endY = StartY + TileHeight;

            for (int x = StartX; x < endX; x++)
            {
                for (int y = StartY; y < endY; y++)
                {
                    int idx = y * mapWidth + x;
                    if (tileTypes[idx] != WorldTileType.Mountain) continue;
                    if (!revealAll && (exploredFlat == null || !exploredFlat[idx])) continue;

                    Vector3 tileCenter = new Vector3(x * tileSize, WorldTerrainVisuals.WalkableGroundY, y * tileSize);

                    int tileSeed = unchecked((mapSeed * 73856093) ^ (x * 19349663) ^ (y * 83492791) ^ 0x51A7);
                    System.Random rng = new System.Random(tileSeed);

                    int clusterCount = rng.Next(2, 4);
                    for (int i = 0; i < clusterCount; i++)
                    {
                        float baseAngle = (i * (Mathf.PI * 2f / clusterCount)) + (float)rng.NextDouble() * 1.1f;
                        float dist = (0.14f + (float)rng.NextDouble() * 0.24f) * tileSize;
                        float jx = Mathf.Cos(baseAngle) * dist;
                        float jz = Mathf.Sin(baseAngle) * dist;

                        Vector3 spawnPos = new Vector3(tileCenter.x + jx, WorldTerrainVisuals.WalkableGroundY - 0.02f, tileCenter.z + jz);
                        float rotY = (float)rng.NextDouble() * 360f;
                        float tiltX = ((float)rng.NextDouble() - 0.5f) * 8f;
                        float tiltZ = ((float)rng.NextDouble() - 0.5f) * 8f;

                        bool spawnRock = (i == clusterCount - 1 && rng.NextDouble() < 0.65) || (rng.NextDouble() < 0.22);

                        if (spawnRock)
                        {
                            float scale = 0.68f + (float)rng.NextDouble() * 0.48f;
                            Vector3 rockScale = new Vector3(
                                scale * (0.90f + (float)rng.NextDouble() * 0.32f),
                                scale * (0.62f + (float)rng.NextDouble() * 0.30f),
                                scale * (0.85f + (float)rng.NextDouble() * 0.30f)
                            );
                            CachedPropGeometry rockGeom = (rng.Next(2) == 0) ? boulderAGeom : boulderBGeom;
                            int rockMatSlot = 7 + rng.Next(3);
                            Quaternion rot = Quaternion.Euler(tiltX, rotY, tiltZ);
                            AppendTransformed(rockGeom, spawnPos, rot, rockScale, ScratchSubTris[rockMatSlot]);
                        }
                        else
                        {
                            float scale = 0.78f + (float)rng.NextDouble() * 0.46f;
                            bool isPine = rng.NextDouble() < 0.62;
                            Vector3 treeScale = new Vector3(
                                scale * (0.92f + (float)rng.NextDouble() * 0.16f),
                                scale * (0.90f + (float)rng.NextDouble() * 0.24f),
                                scale * (0.92f + (float)rng.NextDouble() * 0.16f)
                            );
                            Quaternion rot = Quaternion.Euler(tiltX * 0.6f, rotY, tiltZ * 0.6f);

                            // Trunk (material slot 0)
                            AppendTransformed(trunkGeom, spawnPos, rot, treeScale, ScratchSubTris[0]);

                            // Canopy (pine slots 1..3, broadleaf slots 4..6)
                            if (isPine)
                            {
                                int pineSlot = 1 + rng.Next(3);
                                AppendTransformed(pineGeom, spawnPos, rot, treeScale, ScratchSubTris[pineSlot]);
                            }
                            else
                            {
                                int oakSlot = 4 + rng.Next(3);
                                AppendTransformed(broadleafGeom, spawnPos, rot, treeScale, ScratchSubTris[oakSlot]);
                            }
                        }
                    }
                }
            }

            if (ScratchVerts.Count == 0)
            {
                if (_obstacleRenderer != null) _obstacleRenderer.enabled = false;
                if (_obstacleMesh != null) _obstacleMesh.Clear();
                return;
            }

            if (_obstacleMesh == null)
            {
                _obstacleMesh = new Mesh { name = $"Mesh_ObstaclesChunk_{ChunkX}_{ChunkY}" };
            }
            else
            {
                _obstacleMesh.Clear();
            }

            _obstacleMesh.indexFormat = ScratchVerts.Count > 60000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            _obstacleMesh.SetVertices(ScratchVerts);
            _obstacleMesh.SetNormals(ScratchNorms);

            ScratchActiveMats.Clear();
            int activeSubmeshes = 0;
            for (int m = 0; m < MaterialSlotCount; m++)
            {
                if (ScratchSubTris[m].Count > 0)
                {
                    activeSubmeshes++;
                }
            }

            _obstacleMesh.subMeshCount = activeSubmeshes;
            int subIdx = 0;
            for (int m = 0; m < MaterialSlotCount; m++)
            {
                if (ScratchSubTris[m].Count > 0)
                {
                    _obstacleMesh.SetTriangles(ScratchSubTris[m], subIdx++);
                    ScratchActiveMats.Add(sharedMaterials != null && m < sharedMaterials.Length ? sharedMaterials[m] : null);
                }
            }

            _obstacleMesh.RecalculateBounds();
            _obstacleFilter.sharedMesh = _obstacleMesh;
            _obstacleRenderer.sharedMaterials = ScratchActiveMats.ToArray();
            _obstacleRenderer.enabled = true;
        }

        private static void AppendTransformed(
            CachedPropGeometry geom,
            Vector3 pos,
            Quaternion rot,
            Vector3 scale,
            List<int> targetTris)
        {
            if (geom == null || geom.Vertices.Length == 0) return;

            int baseVert = ScratchVerts.Count;
            Vector3[] srcVerts = geom.Vertices;
            Vector3[] srcNorms = geom.Normals;
            int[] srcTris = geom.Triangles;

            float invSx = Mathf.Abs(scale.x) > 0.0001f ? 1f / scale.x : 1f;
            float invSy = Mathf.Abs(scale.y) > 0.0001f ? 1f / scale.y : 1f;
            float invSz = Mathf.Abs(scale.z) > 0.0001f ? 1f / scale.z : 1f;

            for (int i = 0; i < srcVerts.Length; i++)
            {
                Vector3 v = srcVerts[i];
                v.x *= scale.x;
                v.y *= scale.y;
                v.z *= scale.z;
                ScratchVerts.Add(pos + rot * v);

                Vector3 n = i < srcNorms.Length ? srcNorms[i] : Vector3.up;
                n.x *= invSx;
                n.y *= invSy;
                n.z *= invSz;
                ScratchNorms.Add((rot * n).normalized);
            }

            for (int i = 0; i < srcTris.Length; i++)
            {
                targetTris.Add(baseVert + srcTris[i]);
            }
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
                    wGrass += w * 0.65f;
                    wDirt += w * 0.35f;
                    break;
                default:
                    wGrass += w;
                    break;
            }
        }

        private static void AccumulateBiomeWeight(byte zoneId, byte centralZoneId, float w, ref float bw0, ref float bw1, ref float bw2, ref float bw3)
        {
            if (zoneId <= 1)
            {
                bw0 += w; // Zone 0/1: P1 Haven Homeland (lush emerald meadow)
            }
            else if (zoneId == 2)
            {
                bw1 += w; // Zone 2: P2 Necropolis Homeland (blighted ashen soil + sickly moss)
            }
            else if (centralZoneId > 2 && zoneId == centralZoneId)
            {
                bw2 += w; // Central Treasure Zone (volcanic slate highland + golden-brown rock veins)
            }
            else
            {
                bw3 += w; // Flank / Expansion Zones (rugged autumn ochre & mossy highland)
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

        public void Dispose()
        {
            if (_chunkRoot != null)
            {
                SafeDestroy(_chunkRoot);
                _chunkRoot = null;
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
            if (_obstacleMesh != null)
            {
                SafeDestroy(_obstacleMesh);
                _obstacleMesh = null;
            }
            _groundObj = null;
            _groundRenderer = null;
            _obstacleObj = null;
            _obstacleFilter = null;
            _obstacleRenderer = null;
            _hasGroundTexture = false;
            _lastRevealedObstacleCount = -1;
            _lastRevealedObstacleHash = 0;
        }

        private static void SafeDestroy(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }
    }
}
