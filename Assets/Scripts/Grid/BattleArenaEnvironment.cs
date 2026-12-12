using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using HommClone.World;

namespace HommClone.Grid
{
    /// <summary>
    /// Builds and manages the Phase 1 combat arena environment:
    /// - Removes legacy out-of-bounds Dirt cubes in SampleScene
    /// - Continuous 96m x 96m blended natural ground plane at GroundY = +0.50f (no colliders)
    /// - Warm directional sunlight, balanced Trilight ambient fill, and linear horizon fog
    /// - Strictly in-bounds tactical rock/boulder/stump obstacles inside interior grid cells
    /// - Perimeter trees, rocks, bushes, and stumps reusing WorldTerrainVisuals mesh builders
    /// </summary>
    public class BattleArenaEnvironment : MonoBehaviour
    {
        public static BattleArenaEnvironment Instance { get; private set; }

        public const float ArenaGroundY = Tile.ArenaGroundSurfaceY;
        public const float GroundPlaneSize = 96f;
        public static readonly Color HorizonFogColor = new Color(0.56f, 0.63f, 0.58f, 1f);

        private const int GroundTextureResolution = 512;
        private const int IgnoreRaycastLayer = 2;

        private bool _isBuilt = false;
        public bool IsBuilt => _isBuilt;

        private GameObject _groundObj;
        private GameObject _obstaclesRoot;
        private GameObject _perimeterRoot;

        private readonly List<Object> _runtimeAssets = new List<Object>();

        // Shared procedural meshes & materials
        private Mesh _trunkMesh;
        private Mesh _pineCanopyMesh;
        private Mesh _broadleafCanopyMesh;
        private Mesh _boulderMeshA;
        private Mesh _boulderMeshB;
        private Mesh _bushMesh;
        private Mesh _stumpBarkMesh;
        private Mesh _stumpCapMesh;

        private Material _barkMat;
        private Material _stumpCutMat;
        private Material[] _pineMats;
        private Material[] _broadleafMats;
        private Material[] _rockMats;

        public static BattleArenaEnvironment GetOrCreate(GridManager gridManager)
        {
            if (Instance != null) return Instance;

            var existing = FindFirstObjectByType<BattleArenaEnvironment>();
            if (existing != null)
            {
                Instance = existing;
                return Instance;
            }

            GameObject host = new GameObject("[BATTLE_ARENA_ENVIRONMENT]");
            if (gridManager != null && gridManager.transform.parent != null)
            {
                host.transform.SetParent(gridManager.transform.parent, false);
            }
            Instance = host.AddComponent<BattleArenaEnvironment>();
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
            CleanupRuntimeObjectsAndAssets();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// Idempotently builds the combat arena ground, lighting, horizon fog, in-bounds obstacles, and perimeter props.
        /// Safe to call from multiple startup hooks without duplicating geometry.
        /// </summary>
        public void BuildArena(GridManager gridManager, int? explicitSeed = null)
        {
            if (_isBuilt || gridManager == null) return;
            _isBuilt = true;

            int width = gridManager.Width;
            int height = gridManager.Height;
            if (width <= 0 || height <= 0) return;

            int arenaSeed = ResolveArenaSeed(explicitSeed);

            DisableLegacyOutOfBoundsDirt();
            ConfigureTilesForContinuousGround(gridManager, width, height);
            ConfigureLightingAndFog();
            EnsureSharedPropAssets();
            BuildExtendedGroundPlane(gridManager, width, height, arenaSeed);
            BuildInBoundsObstacles(gridManager, width, height, arenaSeed);
            BuildPerimeterProps(gridManager, width, height, arenaSeed);

            Debug.Log($"[BattleArenaEnvironment] Built continuous arena ({width}x{height} grid, seed {arenaSeed}).");
        }

        private static int ResolveArenaSeed(int? explicitSeed)
        {
            if (explicitSeed.HasValue && explicitSeed.Value != 0)
            {
                return explicitSeed.Value;
            }

            var gdm = GameDataManager.Instance;
            if (gdm != null && gdm.TryPeekPendingBattleRngSeed(out int syncedSeed) && syncedSeed != 0)
            {
                return unchecked(syncedSeed ^ 0x4F425354);
            }

            int fallback = unchecked((System.Environment.TickCount * 1664525) ^ 0x2F6E2B1);
            return fallback == 0 ? 1337 : fallback;
        }

        private void DisableLegacyOutOfBoundsDirt()
        {
            GameObject[] roots = gameObject.scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject root = roots[i];
                if (root == null) continue;

                if (root.name == "Dirt" || root.name.StartsWith("DirtPrefab"))
                {
                    root.SetActive(false);
                }
            }
        }

        private static void ConfigureTilesForContinuousGround(GridManager gridManager, int width, int height)
        {
            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    Tile tile = gridManager.GetTileAt(new Vector2Int(x, y));
                    if (tile != null)
                    {
                        tile.SetObstacle(false);
                        tile.SetUseContinuousGround(true);
                    }
                }
            }
        }

        private void ConfigureLightingAndFog()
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
                GameObject sunObj = new GameObject("BattleSunLight");
                sunObj.transform.SetParent(transform, false);
                sun = sunObj.AddComponent<Light>();
                sun.type = LightType.Directional;
            }

            sun.color = new Color(1.0f, 0.945f, 0.845f, 1.0f);
            sun.intensity = 1.22f;
            sun.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.65f;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.35f;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.47f, 0.56f, 0.54f, 1.0f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.52f, 0.44f, 1.0f);
            RenderSettings.ambientGroundColor = new Color(0.20f, 0.22f, 0.16f, 1.0f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = HorizonFogColor;
            RenderSettings.fogStartDistance = 24f;
            RenderSettings.fogEndDistance = 52f;

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.clearFlags = CameraClearFlags.SolidColor;
                mainCam.backgroundColor = HorizonFogColor;
            }
        }

        #region Extended Continuous Ground Plane
        private void BuildExtendedGroundPlane(GridManager gridManager, int width, int height, int seed)
        {
            Vector3 arenaCenter = ComputeArenaCenter(gridManager, width, height);
            float halfSize = GroundPlaneSize * 0.5f;

            float minX = arenaCenter.x - halfSize;
            float maxX = arenaCenter.x + halfSize;
            float minZ = arenaCenter.z - halfSize;
            float maxZ = arenaCenter.z + halfSize;

            Texture2D groundTex = GenerateArenaGroundTexture(
                GroundTextureResolution,
                minX, maxX,
                minZ, maxZ,
                arenaMinX: -0.5f,
                arenaMaxX: width - 0.5f,
                arenaMinZ: -0.5f,
                arenaMaxZ: height - 0.5f,
                seed: seed
            );
            _runtimeAssets.Add(groundTex);

            Material groundMat = MaterialUtils.CreateURPLitMaterial(
                "Mat_BattleArena_Ground",
                Color.white,
                groundTex,
                smoothness: 0.12f,
                metallic: 0.0f
            );
            _runtimeAssets.Add(groundMat);

            Mesh groundMesh = new Mesh { name = "Mesh_BattleArena_ExtendedGround" };
            groundMesh.vertices = new Vector3[]
            {
                new Vector3(minX, ArenaGroundY, minZ),
                new Vector3(minX, ArenaGroundY, maxZ),
                new Vector3(maxX, ArenaGroundY, maxZ),
                new Vector3(maxX, ArenaGroundY, minZ)
            };
            groundMesh.normals = new Vector3[]
            {
                Vector3.up, Vector3.up, Vector3.up, Vector3.up
            };
            groundMesh.uv = new Vector2[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f)
            };
            groundMesh.triangles = new int[] { 0, 1, 2, 0, 2, 3 };
            groundMesh.RecalculateBounds();
            _runtimeAssets.Add(groundMesh);

            _groundObj = new GameObject("BattleArena_ExtendedGround");
            _groundObj.layer = IgnoreRaycastLayer;
            _groundObj.transform.SetParent(transform, false);

            _groundObj.AddComponent<MeshFilter>().sharedMesh = groundMesh;
            MeshRenderer mr = _groundObj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = groundMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        private static Texture2D GenerateArenaGroundTexture(
            int texSize,
            float minX, float maxX,
            float minZ, float maxZ,
            float arenaMinX, float arenaMaxX,
            float arenaMinZ, float arenaMaxZ,
            int seed)
        {
            Texture2D tex = new Texture2D(texSize, texSize, TextureFormat.RGBA32, mipChain: true)
            {
                name = "Tex_BattleArena_Ground",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 8
            };

            Color32[] pixels = new Color32[texSize * texSize];

            float s1 = ((seed & 1023) * 0.37f) + 17.3f;
            float s2 = (((seed >> 5) & 1023) * 0.41f) + 43.9f;
            float s3 = (((seed >> 10) & 1023) * 0.29f) + 71.1f;
            float s4 = (((seed >> 3) & 1023) * 0.53f) + 29.7f;

            // Natural HoMM V earthy meadow, worn battleground earth, and outer woodland floor tones
            const float gDeepR = 0.17f, gDeepG = 0.28f, gDeepB = 0.12f;
            const float gOliveR = 0.28f, gOliveG = 0.40f, gOliveB = 0.16f;
            const float gSunR = 0.41f, gSunG = 0.46f, gSunB = 0.20f;

            const float dDarkR = 0.24f, dDarkG = 0.20f, dDarkB = 0.14f;
            const float dMidR = 0.35f, dMidG = 0.29f, dMidB = 0.20f;

            const float fDarkR = 0.13f, fDarkG = 0.20f, fDarkB = 0.11f;
            const float fMossR = 0.21f, fMossG = 0.28f, fMossB = 0.15f;

            float spanX = maxX - minX;
            float spanZ = maxZ - minZ;
            float invRes = 1f / texSize;

            for (int py = 0; py < texSize; py++)
            {
                float vz = (py + 0.5f) * invRes;
                float wz = minZ + vz * spanZ;
                int rowOffset = py * texSize;

                for (int px = 0; px < texSize; px++)
                {
                    float vx = (px + 0.5f) * invRes;
                    float wx = minX + vx * spanX;

                    float nBroad = Mathf.PerlinNoise(wx * 0.08f + s1, wz * 0.08f + s2);
                    float nMid = Mathf.PerlinNoise(wx * 0.28f + s3, wz * 0.28f + s4);
                    float nFine = Mathf.PerlinNoise(wx * 1.15f + s2, wz * 1.15f + s1);
                    float nWarp = (Mathf.PerlinNoise(wx * 0.22f + s4, wz * 0.22f + s3) - 0.5f) * 2.2f;

                    int hash = (px * 374761393) ^ (py * 668265263) ^ seed;
                    hash = (hash ^ (hash >> 13)) * 1274126177;
                    float microGrain = (((hash ^ (hash >> 16)) & 255) * (1f / 255f) - 0.5f) * 0.065f;

                    // Layered meadow grass base
                    float gMix = Mathf.Clamp01(nBroad * 0.65f + nMid * 0.35f);
                    float gSun = SmoothStepRange(0.54f, 0.85f, nBroad * 0.6f + nMid * 0.4f);
                    float outR = Mathf.Lerp(gDeepR, gOliveR, gMix);
                    float outG = Mathf.Lerp(gDeepG, gOliveG, gMix);
                    float outB = Mathf.Lerp(gDeepB, gOliveB, gMix);
                    outR = Mathf.Lerp(outR, gSunR, gSun * 0.58f) + (nFine - 0.5f) * 0.055f;
                    outG = Mathf.Lerp(outG, gSunG, gSun * 0.58f) + (nFine - 0.5f) * 0.065f;
                    outB = Mathf.Lerp(outB, gSunB, gSun * 0.58f) + (nFine - 0.5f) * 0.035f;

                    // Signed distance outside playable arena box
                    float dx = Mathf.Max(0f, Mathf.Max(arenaMinX - wx, wx - arenaMaxX));
                    float dz = Mathf.Max(0f, Mathf.Max(arenaMinZ - wz, wz - arenaMaxZ));
                    float outsideDist = Mathf.Sqrt(dx * dx + dz * dz);

                    // Subtle trodden earthy patches inside and around the playable battlefield
                    float arenaMask = 1f - SmoothStepRange(0.0f, 3.8f, outsideDist + nWarp * 0.45f);
                    float dirtPatch = SmoothStepRange(0.42f, 0.78f, nMid * 0.65f + nFine * 0.35f) * arenaMask * 0.48f;
                    float dMix = Mathf.Clamp01(nBroad * 0.5f + nFine * 0.5f);
                    float diR = Mathf.Lerp(dDarkR, dMidR, dMix);
                    float diG = Mathf.Lerp(dDarkG, dMidG, dMix);
                    float diB = Mathf.Lerp(dDarkB, dMidB, dMix);

                    outR = Mathf.Lerp(outR, diR, dirtPatch);
                    outG = Mathf.Lerp(outG, diG, dirtPatch);
                    outB = Mathf.Lerp(outB, diB, dirtPatch);

                    // Subtle transition to deeper woodland floor further outside the clearing
                    float forestMask = SmoothStepRange(4.5f, 18.0f, outsideDist + nWarp);
                    float fMix = Mathf.Clamp01(nMid * 0.55f + nFine * 0.45f);
                    float foR = Mathf.Lerp(fDarkR, fMossR, fMix);
                    float foG = Mathf.Lerp(fDarkG, fMossG, fMix);
                    float foB = Mathf.Lerp(fDarkB, fMossB, fMix);

                    outR = Mathf.Lerp(outR, foR, forestMask * 0.55f);
                    outG = Mathf.Lerp(outG, foG, forestMask * 0.55f);
                    outB = Mathf.Lerp(outB, foB, forestMask * 0.55f);

                    outR = Mathf.Clamp01(outR + microGrain);
                    outG = Mathf.Clamp01(outG + microGrain * 0.95f);
                    outB = Mathf.Clamp01(outB + microGrain * 0.85f);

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
        #endregion

        #region Strictly In-Bounds Tactical Obstacles
        private void BuildInBoundsObstacles(GridManager gridManager, int width, int height, int seed)
        {
            _obstaclesRoot = new GameObject("BattleArena_Obstacles");
            _obstaclesRoot.layer = IgnoreRaycastLayer;
            _obstaclesRoot.transform.SetParent(transform, false);

            bool isVerticalLayout = width < height;

            // Safe interior zone keeping standard (2-row) and Tactics (3-row) deployment edges completely clear
            int minCol, maxCol, minRow, maxRow;
            if (isVerticalLayout)
            {
                // 10x12 layout: P1 deploys y in [0..2], P2 deploys y in [9..11]; obstacles strictly in x in [1..8], y in [3..8]
                minCol = Mathf.Clamp(1, 0, width - 1);
                maxCol = Mathf.Clamp(width - 2, minCol, width - 1);
                minRow = Mathf.Clamp(3, 0, height - 1);
                maxRow = Mathf.Clamp(height - 4, minRow, height - 1);
            }
            else
            {
                // Horizontal layout: P1 deploys x in [0..2], P2 deploys x in [width-3..width-1]
                minCol = Mathf.Clamp(3, 0, width - 1);
                maxCol = Mathf.Clamp(width - 4, minCol, width - 1);
                minRow = Mathf.Clamp(1, 0, height - 1);
                maxRow = Mathf.Clamp(height - 2, minRow, height - 1);
            }

            if (maxCol < minCol || maxRow < minRow) return;

            System.Random rng = new System.Random(unchecked(seed ^ 0x1A2B3C4D));
            bool[,] blocked = new bool[width, height];
            HashSet<Vector2Int> obstacleCells = new HashSet<Vector2Int>();

            // 1. Place one strictly in-bounds 2x2 rock outcrop cluster
            int maxAnchorX = Mathf.Min(maxCol - 1, width - 2);
            int maxAnchorY = Mathf.Min(maxRow - 1, height - 2);
            int minAnchorY = isVerticalLayout ? minRow : Mathf.Min(minRow + 1, maxAnchorY);

            if (maxAnchorX >= minCol && maxAnchorY >= minAnchorY)
            {
                int bx = rng.Next(minCol, maxAnchorX + 1);
                int by = rng.Next(minAnchorY, maxAnchorY + 1);

                Vector2Int[] cluster = new Vector2Int[]
                {
                    new Vector2Int(bx, by),
                    new Vector2Int(bx + 1, by),
                    new Vector2Int(bx, by + 1),
                    new Vector2Int(bx + 1, by + 1)
                };

                bool allValid = true;
                for (int i = 0; i < cluster.Length; i++)
                {
                    if (!gridManager.IsPositionInBounds(cluster[i]) || gridManager.GetTileAt(cluster[i]) == null)
                    {
                        allValid = false;
                        break;
                    }
                }

                if (allValid)
                {
                    for (int i = 0; i < cluster.Length; i++)
                    {
                        Vector2Int c = cluster[i];
                        blocked[c.x, c.y] = true;
                        obstacleCells.Add(c);
                        Tile t = gridManager.GetTileAt(c);
                        if (t != null) t.SetObstacle(true);
                    }

                    Vector3 centerPos = ComputeClusterWorldCenter(gridManager, cluster);
                    SpawnObstacleCluster2x2(centerPos, rng);
                }
            }

            // 2. Place 3-4 strictly in-bounds 1x1 rock/boulder/stump obstacles with open 2-tile lane guarantee
            int singleTargetCount = rng.Next(3, 5);
            int placedSingles = 0;
            int attempts = 0;
            const int maxAttempts = 80;

            while (placedSingles < singleTargetCount && attempts < maxAttempts)
            {
                attempts++;
                int x = rng.Next(minCol, maxCol + 1);
                int y = rng.Next(minRow, maxRow + 1);
                Vector2Int pos = new Vector2Int(x, y);

                if (!gridManager.IsPositionInBounds(pos) || blocked[x, y]) continue;
                Tile tile = gridManager.GetTileAt(pos);
                if (tile == null) continue;

                // Keep spacing between obstacles so units can maneuver cleanly
                if (IsAdjacentToAny(pos, obstacleCells, minChebyshevDist: 2)) continue;

                blocked[x, y] = true;
                bool lanesOpen = isVerticalLayout
                    ? HasOpenLargeUnitLanesVertical(blocked, width, height, minRow, maxRow, requiredLanes: 2)
                    : HasOpenLargeUnitLanes(blocked, width, height, minCol, maxCol, requiredLanes: 2);
                if (!lanesOpen)
                {
                    blocked[x, y] = false;
                    continue;
                }

                obstacleCells.Add(pos);
                tile.SetObstacle(true);

                Vector3 cellCenter = new Vector3(tile.transform.position.x, ArenaGroundY, tile.transform.position.z);
                SpawnObstacleSingle1x1(cellCenter, rng, placedSingles);
                placedSingles++;
            }
        }

        private static bool HasOpenLargeUnitLanesVertical(bool[,] blocked, int width, int height, int minRow, int maxRow, int requiredLanes)
        {
            int openLanes = 0;
            int x = 0;
            while (x < width - 1)
            {
                bool laneClear = true;
                for (int y = minRow; y <= maxRow; y++)
                {
                    if (blocked[x, y] || blocked[x + 1, y])
                    {
                        laneClear = false;
                        break;
                    }
                }

                if (laneClear)
                {
                    openLanes++;
                    if (openLanes >= requiredLanes) return true;
                    x += 2;
                }
                else
                {
                    x++;
                }
            }
            return openLanes >= requiredLanes;
        }

        private static bool IsAdjacentToAny(Vector2Int candidate, HashSet<Vector2Int> existing, int minChebyshevDist)
        {
            foreach (Vector2Int pos in existing)
            {
                int dist = Mathf.Max(Mathf.Abs(candidate.x - pos.x), Mathf.Abs(candidate.y - pos.y));
                if (dist < minChebyshevDist) return true;
            }
            return false;
        }

        private static bool HasOpenLargeUnitLanes(bool[,] blocked, int width, int height, int minCol, int maxCol, int requiredLanes)
        {
            int openLanes = 0;
            int y = 0;
            while (y < height - 1)
            {
                bool laneClear = true;
                for (int x = minCol; x <= maxCol; x++)
                {
                    if (blocked[x, y] || blocked[x, y + 1])
                    {
                        laneClear = false;
                        break;
                    }
                }

                if (laneClear)
                {
                    openLanes++;
                    if (openLanes >= requiredLanes) return true;
                    y += 2;
                }
                else
                {
                    y++;
                }
            }
            return openLanes >= requiredLanes;
        }

        private static Vector3 ComputeClusterWorldCenter(GridManager gridManager, Vector2Int[] cells)
        {
            Vector3 sum = Vector3.zero;
            int count = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                Tile t = gridManager.GetTileAt(cells[i]);
                if (t != null)
                {
                    sum += t.transform.position;
                    count++;
                }
            }
            if (count == 0) return new Vector3(0f, ArenaGroundY, 0f);
            Vector3 avg = sum / count;
            return new Vector3(avg.x, ArenaGroundY, avg.z);
        }

        private void SpawnObstacleCluster2x2(Vector3 centerPos, System.Random rng)
        {
            GameObject clusterRoot = new GameObject("Obstacle_2x2_RockOutcrop");
            clusterRoot.layer = IgnoreRaycastLayer;
            clusterRoot.transform.SetParent(_obstaclesRoot.transform, false);
            clusterRoot.transform.position = centerPos;

            // Main central boulder (fitted cleanly inside 2x2 = 2.0m x 2.0m footprint)
            SpawnBoulderPart(
                clusterRoot.transform,
                "MainBoulder",
                new Vector3(-0.08f, -0.02f, 0.04f),
                Quaternion.Euler(NextRange(rng, -5f, 5f), NextRange(rng, 0f, 360f), NextRange(rng, -5f, 5f)),
                new Vector3(1.42f, 1.15f, 1.32f),
                _boulderMeshA,
                _rockMats[rng.Next(_rockMats.Length)]
            );

            // Secondary angled stone nestled inside the 2x2 footprint
            SpawnBoulderPart(
                clusterRoot.transform,
                "SideBoulder",
                new Vector3(0.42f, -0.02f, -0.34f),
                Quaternion.Euler(NextRange(rng, -6f, 6f), NextRange(rng, 0f, 360f), NextRange(rng, -6f, 6f)),
                new Vector3(0.88f, 0.72f, 0.84f),
                _boulderMeshB,
                _rockMats[rng.Next(_rockMats.Length)]
            );

            // Small companion rock on opposite corner
            SpawnBoulderPart(
                clusterRoot.transform,
                "CornerStone",
                new Vector3(-0.46f, -0.02f, -0.38f),
                Quaternion.Euler(NextRange(rng, -6f, 6f), NextRange(rng, 0f, 360f), NextRange(rng, -6f, 6f)),
                new Vector3(0.62f, 0.48f, 0.58f),
                _boulderMeshA,
                _rockMats[rng.Next(_rockMats.Length)]
            );

            // Mossy shrub accent tucked tightly against the stones
            SpawnBushPart(
                clusterRoot.transform,
                "MossyShrub",
                new Vector3(0.36f, -0.02f, 0.36f),
                NextRange(rng, 0f, 360f),
                new Vector3(0.62f, 0.52f, 0.62f),
                _broadleafMats[rng.Next(_broadleafMats.Length)]
            );
        }

        private void SpawnObstacleSingle1x1(Vector3 cellCenter, System.Random rng, int variantIndex)
        {
            int style = (variantIndex + rng.Next(3)) % 3;

            if (style == 0)
            {
                // Single mossy boulder fitted inside 1x1 cell (max footprint <= 0.78m)
                GameObject root = new GameObject("Obstacle_1x1_Boulder");
                root.layer = IgnoreRaycastLayer;
                root.transform.SetParent(_obstaclesRoot.transform, false);
                root.transform.position = cellCenter;

                SpawnBoulderPart(
                    root.transform,
                    "Boulder",
                    new Vector3(NextRange(rng, -0.04f, 0.04f), -0.02f, NextRange(rng, -0.04f, 0.04f)),
                    Quaternion.Euler(NextRange(rng, -6f, 6f), NextRange(rng, 0f, 360f), NextRange(rng, -6f, 6f)),
                    new Vector3(0.88f, 0.78f, 0.84f),
                    (rng.Next(2) == 0) ? _boulderMeshA : _boulderMeshB,
                    _rockMats[rng.Next(_rockMats.Length)]
                );
            }
            else if (style == 1)
            {
                // Cut tree stump with mossy companion pebble (max footprint <= 0.76m)
                GameObject root = new GameObject("Obstacle_1x1_Stump");
                root.layer = IgnoreRaycastLayer;
                root.transform.SetParent(_obstaclesRoot.transform, false);
                root.transform.position = cellCenter;

                SpawnStumpPart(
                    root.transform,
                    "Stump",
                    new Vector3(-0.04f, -0.02f, 0.02f),
                    NextRange(rng, 0f, 360f),
                    new Vector3(1.05f, 1.0f, 1.05f)
                );

                SpawnBoulderPart(
                    root.transform,
                    "RootStone",
                    new Vector3(0.22f, -0.02f, -0.18f),
                    Quaternion.Euler(0f, NextRange(rng, 0f, 360f), 0f),
                    new Vector3(0.38f, 0.30f, 0.36f),
                    _boulderMeshB,
                    _rockMats[rng.Next(_rockMats.Length)]
                );
            }
            else
            {
                // Twin jagged rock formation + small bush tuft (max footprint <= 0.78m)
                GameObject root = new GameObject("Obstacle_1x1_RockCluster");
                root.layer = IgnoreRaycastLayer;
                root.transform.SetParent(_obstaclesRoot.transform, false);
                root.transform.position = cellCenter;

                SpawnBoulderPart(
                    root.transform,
                    "RockA",
                    new Vector3(-0.08f, -0.02f, 0.05f),
                    Quaternion.Euler(NextRange(rng, -7f, 7f), NextRange(rng, 0f, 360f), NextRange(rng, -7f, 7f)),
                    new Vector3(0.76f, 0.86f, 0.72f),
                    _boulderMeshB,
                    _rockMats[rng.Next(_rockMats.Length)]
                );

                SpawnBushPart(
                    root.transform,
                    "Tuft",
                    new Vector3(0.18f, -0.02f, -0.15f),
                    NextRange(rng, 0f, 360f),
                    new Vector3(0.42f, 0.36f, 0.42f),
                    _pineMats[rng.Next(_pineMats.Length)]
                );
            }
        }
        #endregion

        #region Perimeter Environment Props
        private void BuildPerimeterProps(GridManager gridManager, int width, int height, int seed)
        {
            _perimeterRoot = new GameObject("BattleArena_PerimeterProps");
            _perimeterRoot.layer = IgnoreRaycastLayer;
            _perimeterRoot.transform.SetParent(transform, false);

            System.Random rng = new System.Random(unchecked(seed ^ 0x6D2B79F5));

            // Symmetric clearance rectangle around the 10x12 playable grid + sideline heroes on all 4 sides
            float clearMinX = -2.5f;
            float clearMaxX = width + 1.5f;
            float clearMinZ = -3.5f;
            float clearMaxZ = height + 2.5f;

            // Tall trees stay at least 6m outside the grid bounds [-0.5..width-0.5, -0.5..height-0.5]
            // on ALL four sides so 360-degree camera orbiting is never blocked by foreground trees
            float treeClearMinX = -6.5f;
            float treeClearMaxX = width + 5.5f;
            float treeClearMinZ = -6.5f;
            float treeClearMaxZ = height + 5.5f;

            // 1. Symmetric 360-degree outer woodland tree ring beyond 6m clearance on all four sides
            int treeClusters = 92;
            int spawnedTrees = 0;
            int attempts = 0;
            List<Vector2> placedTreePositions = new List<Vector2>(treeClusters);

            while (spawnedTrees < treeClusters && attempts < 750)
            {
                attempts++;
                float px = NextRange(rng, -30f, width + 29f);
                float pz = NextRange(rng, -30f, height + 29f);

                // Keep tall trees strictly at least 6m outside the grid on all four sides
                if (px > treeClearMinX && px < treeClearMaxX && pz > treeClearMinZ && pz < treeClearMaxZ) continue;

                // Avoid stacking trees directly on top of one another
                Vector2 candidate = new Vector2(px, pz);
                if (IsTooClose(candidate, placedTreePositions, minDistSq: 5.2f)) continue;

                placedTreePositions.Add(candidate);
                spawnedTrees++;

                float edgeDist = DistanceOutsideBox(px, pz, treeClearMinX, treeClearMaxX, treeClearMinZ, treeClearMaxZ);
                float scale = Mathf.Lerp(1.25f, 2.35f, Mathf.Clamp01(edgeDist / 16f)) * NextRange(rng, 0.85f, 1.18f);

                SpawnPerimeterTree(
                    new Vector3(px, ArenaGroundY - 0.03f, pz),
                    NextRange(rng, 0f, 360f),
                    NextRange(rng, -3.5f, 3.5f),
                    NextRange(rng, -3.5f, 3.5f),
                    scale,
                    rng
                );

                // Occasionally tuck a companion bush or mossy boulder at the tree base
                if (rng.NextDouble() < 0.45)
                {
                    float angle = NextRange(rng, 0f, Mathf.PI * 2f);
                    float dist = NextRange(rng, 0.9f, 1.7f);
                    Vector3 detailPos = new Vector3(px + Mathf.Cos(angle) * dist, ArenaGroundY - 0.02f, pz + Mathf.Sin(angle) * dist);
                    if (!(detailPos.x > clearMinX && detailPos.x < clearMaxX && detailPos.z > clearMinZ && detailPos.z < clearMaxZ))
                    {
                        if (rng.NextDouble() < 0.55)
                        {
                            float bScale = NextRange(rng, 0.75f, 1.25f);
                            SpawnBushPart(
                                _perimeterRoot.transform,
                                "Perimeter_Bush",
                                detailPos,
                                NextRange(rng, 0f, 360f),
                                new Vector3(bScale, bScale * 0.82f, bScale),
                                _broadleafMats[rng.Next(_broadleafMats.Length)]
                            );
                        }
                        else
                        {
                            float rScale = NextRange(rng, 0.85f, 1.55f);
                            SpawnBoulderPart(
                                _perimeterRoot.transform,
                                "Perimeter_Rock",
                                detailPos,
                                Quaternion.Euler(NextRange(rng, -6f, 6f), NextRange(rng, 0f, 360f), NextRange(rng, -6f, 6f)),
                                new Vector3(rScale, rScale * 0.72f, rScale * 0.92f),
                                (rng.Next(2) == 0) ? _boulderMeshA : _boulderMeshB,
                                _rockMats[rng.Next(_rockMats.Length)]
                            );
                        }
                    }
                }
            }

            // 2. Low rocks, bushes, and stumps framing all 4 sides outside the inner clearance buffer
            int lowPropsTarget = 48;
            int lowPropsPlaced = 0;
            attempts = 0;
            while (lowPropsPlaced < lowPropsTarget && attempts < 360)
            {
                attempts++;
                float px = NextRange(rng, -16f, width + 15f);
                float pz = NextRange(rng, -16f, height + 15f);

                if (px > clearMinX && px < clearMaxX && pz > clearMinZ && pz < clearMaxZ) continue;

                // Keep low details close to the clearing so they frame all 4 sides naturally
                float edgeDist = DistanceOutsideBox(px, pz, clearMinX, clearMaxX, clearMinZ, clearMaxZ);
                if (edgeDist > 12f) continue;

                Vector3 pos = new Vector3(px, ArenaGroundY - 0.02f, pz);
                int kind = rng.Next(3);
                if (kind == 0)
                {
                    float s = NextRange(rng, 0.70f, 1.35f);
                    SpawnBoulderPart(
                        _perimeterRoot.transform,
                        "Perimeter_LowBoulder",
                        pos,
                        Quaternion.Euler(NextRange(rng, -6f, 6f), NextRange(rng, 0f, 360f), NextRange(rng, -6f, 6f)),
                        new Vector3(s, s * 0.65f, s * 0.90f),
                        (rng.Next(2) == 0) ? _boulderMeshA : _boulderMeshB,
                        _rockMats[rng.Next(_rockMats.Length)]
                    );
                }
                else if (kind == 1)
                {
                    float s = NextRange(rng, 0.65f, 1.15f);
                    SpawnBushPart(
                        _perimeterRoot.transform,
                        "Perimeter_LowBush",
                        pos,
                        NextRange(rng, 0f, 360f),
                        new Vector3(s, s * 0.72f, s),
                        _broadleafMats[rng.Next(_broadleafMats.Length)]
                    );
                }
                else
                {
                    float s = NextRange(rng, 0.85f, 1.25f);
                    SpawnStumpPart(
                        _perimeterRoot.transform,
                        "Perimeter_Stump",
                        pos,
                        NextRange(rng, 0f, 360f),
                        new Vector3(s, s * 0.95f, s)
                    );
                }

                lowPropsPlaced++;
            }
        }

        private void SpawnPerimeterTree(Vector3 worldPos, float rotY, float tiltX, float tiltZ, float scale, System.Random rng)
        {
            bool isPine = rng.NextDouble() < 0.62;
            GameObject root = new GameObject(isPine ? "Perimeter_PineTree" : "Perimeter_OakTree");
            root.layer = IgnoreRaycastLayer;
            root.transform.SetParent(_perimeterRoot.transform, false);
            root.transform.position = worldPos;
            root.transform.rotation = Quaternion.Euler(tiltX, rotY, tiltZ);
            root.transform.localScale = new Vector3(
                scale * NextRange(rng, 0.92f, 1.08f),
                scale * NextRange(rng, 0.90f, 1.16f),
                scale * NextRange(rng, 0.92f, 1.08f)
            );

            GameObject trunkObj = new GameObject("Trunk");
            trunkObj.layer = IgnoreRaycastLayer;
            trunkObj.transform.SetParent(root.transform, false);
            trunkObj.AddComponent<MeshFilter>().sharedMesh = _trunkMesh;
            MeshRenderer trunkMr = trunkObj.AddComponent<MeshRenderer>();
            trunkMr.sharedMaterial = _barkMat;
            trunkMr.shadowCastingMode = ShadowCastingMode.On;
            trunkMr.receiveShadows = true;

            GameObject canopyObj = new GameObject("Canopy");
            canopyObj.layer = IgnoreRaycastLayer;
            canopyObj.transform.SetParent(root.transform, false);
            canopyObj.AddComponent<MeshFilter>().sharedMesh = isPine ? _pineCanopyMesh : _broadleafCanopyMesh;
            MeshRenderer canopyMr = canopyObj.AddComponent<MeshRenderer>();
            canopyMr.sharedMaterial = isPine
                ? _pineMats[rng.Next(_pineMats.Length)]
                : _broadleafMats[rng.Next(_broadleafMats.Length)];
            canopyMr.shadowCastingMode = ShadowCastingMode.On;
            canopyMr.receiveShadows = true;
        }
        #endregion

        #region Shared Procedural Prop Builders (Reusing WorldTerrainVisuals)
        private void EnsureSharedPropAssets()
        {
            if (_barkMat != null) return;

            _barkMat = RegisterAsset(MaterialUtils.CreateURPLitMaterial("Mat_BattleProp_Bark", new Color(0.28f, 0.19f, 0.12f, 1f), smoothness: 0.10f));
            _stumpCutMat = RegisterAsset(MaterialUtils.CreateURPLitMaterial("Mat_BattleProp_StumpCut", new Color(0.56f, 0.44f, 0.28f, 1f), smoothness: 0.12f));

            _pineMats = new Material[]
            {
                RegisterAsset(MaterialUtils.CreateURPLitMaterial("Mat_BattleProp_PineDeep", new Color(0.13f, 0.26f, 0.12f, 1f), smoothness: 0.14f)),
                RegisterAsset(MaterialUtils.CreateURPLitMaterial("Mat_BattleProp_PineRich", new Color(0.18f, 0.33f, 0.14f, 1f), smoothness: 0.14f)),
                RegisterAsset(MaterialUtils.CreateURPLitMaterial("Mat_BattleProp_PineOlive", new Color(0.22f, 0.36f, 0.15f, 1f), smoothness: 0.14f))
            };

            _broadleafMats = new Material[]
            {
                RegisterAsset(MaterialUtils.CreateURPLitMaterial("Mat_BattleProp_OakLush", new Color(0.22f, 0.38f, 0.14f, 1f), smoothness: 0.16f)),
                RegisterAsset(MaterialUtils.CreateURPLitMaterial("Mat_BattleProp_OakWarm", new Color(0.30f, 0.43f, 0.16f, 1f), smoothness: 0.16f)),
                RegisterAsset(MaterialUtils.CreateURPLitMaterial("Mat_BattleProp_OakDark", new Color(0.16f, 0.31f, 0.12f, 1f), smoothness: 0.15f))
            };

            _rockMats = new Material[]
            {
                RegisterAsset(MaterialUtils.CreateURPLitMaterial("Mat_BattleProp_RockSlate", new Color(0.36f, 0.38f, 0.36f, 1f), smoothness: 0.16f)),
                RegisterAsset(MaterialUtils.CreateURPLitMaterial("Mat_BattleProp_RockMossy", new Color(0.31f, 0.36f, 0.29f, 1f), smoothness: 0.14f)),
                RegisterAsset(MaterialUtils.CreateURPLitMaterial("Mat_BattleProp_RockGranite", new Color(0.43f, 0.43f, 0.39f, 1f), smoothness: 0.18f))
            };

            // Reuse exact WorldTerrainVisuals low-poly mesh geometry builders
            _trunkMesh = RegisterAsset(WorldTerrainVisuals.BuildTaperedCylinderMesh("Mesh_BattleProp_Trunk", bottomRadius: 0.095f, topRadius: 0.055f, height: 0.42f, sides: 6));
            _pineCanopyMesh = RegisterAsset(WorldTerrainVisuals.BuildLayeredPineCanopyMesh("Mesh_BattleProp_PineCanopy"));
            _broadleafCanopyMesh = RegisterAsset(WorldTerrainVisuals.BuildBroadleafCanopyMesh("Mesh_BattleProp_OakCanopy"));
            _boulderMeshA = RegisterAsset(WorldTerrainVisuals.BuildFacetedBoulderMesh("Mesh_BattleProp_BoulderA", seed: 101));
            _boulderMeshB = RegisterAsset(WorldTerrainVisuals.BuildFacetedBoulderMesh("Mesh_BattleProp_BoulderB", seed: 277));
            _bushMesh = RegisterAsset(BuildLowBushMesh("Mesh_BattleProp_Bush"));
            _stumpBarkMesh = RegisterAsset(WorldTerrainVisuals.BuildTaperedCylinderMesh("Mesh_BattleProp_StumpBark", bottomRadius: 0.29f, topRadius: 0.21f, height: 0.36f, sides: 8));
            _stumpCapMesh = RegisterAsset(BuildTopCapDiscMesh("Mesh_BattleProp_StumpCap", radius: 0.208f, yHeight: 0.361f, sides: 8));
        }

        private void SpawnBoulderPart(Transform parent, string name, Vector3 localPos, Quaternion localRot, Vector3 localScale, Mesh mesh, Material mat)
        {
            GameObject go = new GameObject(name);
            go.layer = IgnoreRaycastLayer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
        }

        private void SpawnBushPart(Transform parent, string name, Vector3 localPos, float rotY, Vector3 localScale, Material mat)
        {
            GameObject go = new GameObject(name);
            go.layer = IgnoreRaycastLayer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);
            go.transform.localScale = localScale;

            go.AddComponent<MeshFilter>().sharedMesh = _bushMesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
        }

        private void SpawnStumpPart(Transform parent, string name, Vector3 localPos, float rotY, Vector3 localScale)
        {
            GameObject root = new GameObject(name);
            root.layer = IgnoreRaycastLayer;
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);
            root.transform.localScale = localScale;

            GameObject barkObj = new GameObject("StumpBark");
            barkObj.layer = IgnoreRaycastLayer;
            barkObj.transform.SetParent(root.transform, false);
            barkObj.AddComponent<MeshFilter>().sharedMesh = _stumpBarkMesh;
            MeshRenderer barkMr = barkObj.AddComponent<MeshRenderer>();
            barkMr.sharedMaterial = _barkMat;
            barkMr.shadowCastingMode = ShadowCastingMode.On;
            barkMr.receiveShadows = true;

            GameObject capObj = new GameObject("StumpCutTop");
            capObj.layer = IgnoreRaycastLayer;
            capObj.transform.SetParent(root.transform, false);
            capObj.AddComponent<MeshFilter>().sharedMesh = _stumpCapMesh;
            MeshRenderer capMr = capObj.AddComponent<MeshRenderer>();
            capMr.sharedMaterial = _stumpCutMat;
            capMr.shadowCastingMode = ShadowCastingMode.On;
            capMr.receiveShadows = true;
        }

        private static Mesh BuildLowBushMesh(string meshName)
        {
            List<Vector3> verts = new List<Vector3>();
            List<int> tris = new List<int>();

            WorldTerrainVisuals.AppendFacetedBlob(verts, tris, center: new Vector3(0f, 0.22f, 0f), scale: new Vector3(0.36f, 0.28f, 0.34f), seed: 41, flattenBottomY: 0f);
            WorldTerrainVisuals.AppendFacetedBlob(verts, tris, center: new Vector3(0.22f, 0.16f, 0.12f), scale: new Vector3(0.24f, 0.20f, 0.24f), seed: 73, flattenBottomY: 0f);
            WorldTerrainVisuals.AppendFacetedBlob(verts, tris, center: new Vector3(-0.20f, 0.17f, -0.10f), scale: new Vector3(0.25f, 0.21f, 0.23f), seed: 97, flattenBottomY: 0f);

            return WorldTerrainVisuals.FinalizeFlatMesh(meshName, verts, tris);
        }

        private static Mesh BuildTopCapDiscMesh(string meshName, float radius, float yHeight, int sides)
        {
            List<Vector3> verts = new List<Vector3>();
            List<int> tris = new List<int>();

            Vector3 center = new Vector3(0f, yHeight, 0f);
            float step = Mathf.PI * 2f / sides;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * step;
                float a1 = (i + 1) * step;
                Vector3 v0 = new Vector3(Mathf.Cos(a0) * radius, yHeight, Mathf.Sin(a0) * radius);
                Vector3 v1 = new Vector3(Mathf.Cos(a1) * radius, yHeight, Mathf.Sin(a1) * radius);
                WorldTerrainVisuals.AddFlatTri(verts, tris, center, v1, v0);
            }

            return WorldTerrainVisuals.FinalizeFlatMesh(meshName, verts, tris);
        }
        #endregion

        #region Helpers & Cleanup
        private static Vector3 ComputeArenaCenter(GridManager gridManager, int width, int height)
        {
            Tile minTile = gridManager.GetTileAt(new Vector2Int(0, 0));
            Tile maxTile = gridManager.GetTileAt(new Vector2Int(width - 1, height - 1));
            if (minTile != null && maxTile != null)
            {
                Vector3 mid = (minTile.transform.position + maxTile.transform.position) * 0.5f;
                return new Vector3(mid.x, ArenaGroundY, mid.z);
            }
            return new Vector3((width - 1) * 0.5f, ArenaGroundY, (height - 1) * 0.5f);
        }

        private static float DistanceOutsideBox(float x, float z, float minX, float maxX, float minZ, float maxZ)
        {
            float dx = Mathf.Max(0f, Mathf.Max(minX - x, x - maxX));
            float dz = Mathf.Max(0f, Mathf.Max(minZ - z, z - maxZ));
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static bool IsTooClose(Vector2 candidate, List<Vector2> existing, float minDistSq)
        {
            for (int i = 0; i < existing.Count; i++)
            {
                if ((candidate - existing[i]).sqrMagnitude < minDistSq) return true;
            }
            return false;
        }

        private static float NextRange(System.Random rng, float min, float max)
        {
            return min + (float)rng.NextDouble() * (max - min);
        }

        private static float SmoothStepRange(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private T RegisterAsset<T>(T asset) where T : Object
        {
            if (asset != null) _runtimeAssets.Add(asset);
            return asset;
        }

        private void CleanupRuntimeObjectsAndAssets()
        {
            if (_groundObj != null) { SafeDestroy(_groundObj); _groundObj = null; }
            if (_obstaclesRoot != null) { SafeDestroy(_obstaclesRoot); _obstaclesRoot = null; }
            if (_perimeterRoot != null) { SafeDestroy(_perimeterRoot); _perimeterRoot = null; }

            for (int i = 0; i < _runtimeAssets.Count; i++)
            {
                if (_runtimeAssets[i] != null) SafeDestroy(_runtimeAssets[i]);
            }
            _runtimeAssets.Clear();

            _trunkMesh = null;
            _pineCanopyMesh = null;
            _broadleafCanopyMesh = null;
            _boulderMeshA = null;
            _boulderMeshB = null;
            _bushMesh = null;
            _stumpBarkMesh = null;
            _stumpCapMesh = null;
            _barkMat = null;
            _stumpCutMat = null;
            _pineMats = null;
            _broadleafMats = null;
            _rockMats = null;
            _isBuilt = false;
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
