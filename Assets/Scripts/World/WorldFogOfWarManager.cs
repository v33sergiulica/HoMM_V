using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using HommClone.Towns;

namespace HommClone.World
{
    /// <summary>
    /// Manages the Fog of War system for the adventure map.
    /// Provides dynamic line-of-sight revelation for heroes, towns, and mines,
    /// while hiding unexplored territory and concealed opponent heroes.
    /// </summary>
    public class WorldFogOfWarManager : MonoBehaviour
    {
        public static WorldFogOfWarManager Instance { get; private set; }

        [Header("Fog Configuration")]
        [SerializeField] private bool enableFogOfWar = true;
        [SerializeField] private int baseHeroSightRadius = 5;
        [SerializeField] private int townSightRadius = 4;
        [SerializeField] private int mineSightRadius = 2;

        private bool[,] _p1Explored;
        private bool[,] _p2Explored;
        private bool[] _p1ExploredFlat;
        private bool[] _p2ExploredFlat;
        private int _gridWidth = 25;
        private int _gridHeight = 25;
        private readonly HashSet<Vector2Int> _lastVisibleTiles = new HashSet<Vector2Int>();

        public event System.Action OnFogOfWarRefreshed;

        public TileFogState GetTileFogState(Vector2Int pos)
        {
            if (!enableFogOfWar) return TileFogState.Visible;
            if (pos.x < 0 || pos.x >= _gridWidth || pos.y < 0 || pos.y >= _gridHeight) return TileFogState.Unexplored;
            if (_lastVisibleTiles.Contains(pos)) return TileFogState.Visible;

            bool[,] explored = GetExploredGrid(GetLocalPlayerIndex());
            if (explored != null && explored.GetLength(0) == _gridWidth && explored.GetLength(1) == _gridHeight && explored[pos.x, pos.y])
            {
                return TileFogState.Explored;
            }
            return TileFogState.Unexplored;
        }

        // Feathered bilinear Fog of War overlay plane (worldY = +0.13f, zero parallax, no collider, no shadows)
        private const float FogPlaneWorldY = 0.13f;
        private const int FogBorderPaddingTiles = 4;
        private const int FogTexelsPerTile = 2;
        private const float ExploredShroudAlpha = 0.0f; // Classic HoMM V: revealed terrain stays crystal clear; enemy heroes remain hidden unless Visible

        private GameObject _fogPlaneObj;
        private Mesh _fogMesh;
        private MeshRenderer _fogPlaneRenderer;
        private Texture2D _fogTexture;
        private Material _fogMaterial;
        private int _fogTexGridWidth = -1;
        private int _fogTexGridHeight = -1;
        private float _fogPlaneTileSize = -1f;
        private float[] _fogAlphaRaw;
        private float[] _fogAlphaTemp;
        private Color32[] _fogPixels;

        public bool EnableFogOfWar
        {
            get => enableFogOfWar;
            set
            {
                enableFogOfWar = value;
                RefreshFogOfWar();
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (GameDataManager.Instance != null && _p1Explored != null && _p2Explored != null)
            {
                GameDataManager.Instance.p1ExploredFog = GetExploredString(1);
                GameDataManager.Instance.p2ExploredFog = GetExploredString(2);
            }
            CleanupFogOverlay();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private int _initialFrames = 0;
        private int _lastPlayerIndex = -1;

        private void Start()
        {
            InitializeFogData();
            RefreshFogOfWar();
        }

        private int GetLocalPlayerIndex()
        {
            var net = Network.GameNetManager.Instance;
            if (net != null && net.CurrentMode != Network.NetGameMode.Hotseat)
            {
                return net.LocalPlayerIndex > 0 ? net.LocalPlayerIndex : 1;
            }

            var gdm = GameDataManager.GetOrCreateInstance();
            int active = gdm != null ? gdm.activePlayerIndex : 1;
            return active > 0 ? active : 1;
        }

        private void LateUpdate()
        {
            int localPlayer = GetLocalPlayerIndex();

            if (_initialFrames < 10 || _lastPlayerIndex != localPlayer)
            {
                _initialFrames++;
                _lastPlayerIndex = localPlayer;
                RefreshFogOfWar();
            }
        }

        public static WorldFogOfWarManager GetOrCreateInstance()
        {
            if (Instance == null)
            {
                var existing = FindFirstObjectByType<WorldFogOfWarManager>();
                if (existing != null)
                {
                    Instance = existing;
                }
                else
                {
                    var mapManager = FindFirstObjectByType<WorldMapManager>();
                    GameObject go = mapManager != null ? mapManager.gameObject : new GameObject("WorldFogOfWarManager");
                    Instance = go.AddComponent<WorldFogOfWarManager>();
                }
            }
            return Instance;
        }

        public void InitializeFogData()
        {
            var grid = FindFirstObjectByType<WorldGridManager>();
            if (grid != null)
            {
                _gridWidth = grid.Width;
                _gridHeight = grid.Height;
            }

            bool allocated = false;
            int totalTiles = _gridWidth * _gridHeight;

            if (_p1Explored == null || _p1Explored.GetLength(0) != _gridWidth || _p1Explored.GetLength(1) != _gridHeight ||
                _p1ExploredFlat == null || _p1ExploredFlat.Length != totalTiles)
            {
                _p1Explored = new bool[_gridWidth, _gridHeight];
                _p1ExploredFlat = new bool[totalTiles];
                allocated = true;
            }

            if (_p2Explored == null || _p2Explored.GetLength(0) != _gridWidth || _p2Explored.GetLength(1) != _gridHeight ||
                _p2ExploredFlat == null || _p2ExploredFlat.Length != totalTiles)
            {
                _p2Explored = new bool[_gridWidth, _gridHeight];
                _p2ExploredFlat = new bool[totalTiles];
                allocated = true;
            }

            if (allocated)
            {
                RestoreExploredFromGameData();
            }
        }

        public void ResetFogData()
        {
            var grid = FindFirstObjectByType<WorldGridManager>();
            if (grid != null)
            {
                _gridWidth = grid.Width;
                _gridHeight = grid.Height;
            }

            int totalTiles = _gridWidth * _gridHeight;
            _p1Explored = new bool[_gridWidth, _gridHeight];
            _p2Explored = new bool[_gridWidth, _gridHeight];
            _p1ExploredFlat = new bool[totalTiles];
            _p2ExploredFlat = new bool[totalTiles];
        }

        public void SyncExploredToGameData()
        {
            var gdm = GameDataManager.Instance;
            if (gdm == null || _p1Explored == null || _p2Explored == null) return;
            gdm.p1ExploredFog = GetExploredString(1);
            gdm.p2ExploredFog = GetExploredString(2);
        }

        public void RestoreExploredFromGameData()
        {
            var gdm = GameDataManager.Instance;
            if (gdm == null) return;
            int expectedLength = _gridWidth * _gridHeight;
            if (!string.IsNullOrEmpty(gdm.p1ExploredFog) && gdm.p1ExploredFog.Length == expectedLength)
            {
                ApplyExploredString(_p1Explored, _p1ExploredFlat, gdm.p1ExploredFog);
            }
            if (!string.IsNullOrEmpty(gdm.p2ExploredFog) && gdm.p2ExploredFog.Length == expectedLength)
            {
                ApplyExploredString(_p2Explored, _p2ExploredFlat, gdm.p2ExploredFog);
            }
        }

        private void ApplyExploredString(bool[,] grid, bool[] flatGrid, string data)
        {
            if (grid == null || string.IsNullOrEmpty(data)) return;
            int idx = 0;
            for (int x = 0; x < _gridWidth; x++)
            {
                for (int y = 0; y < _gridHeight; y++)
                {
                    if (idx < data.Length)
                    {
                        bool isExplored = (data[idx] == '1');
                        grid[x, y] = isExplored;
                        if (flatGrid != null)
                        {
                            flatGrid[y * _gridWidth + x] = isExplored;
                        }
                        idx++;
                    }
                }
            }
        }

        /// <summary>
        /// Seeds both Player 1 and Player 2 explored fog grids with their starting
        /// heroes, owned towns, and owned mines so neither player starts under full fog.
        /// </summary>
        public void RevealInitialVisionForAllPlayers()
        {
            InitializeFogData();
            RevealVisionIntoExplored(1, _p1Explored);
            RevealVisionIntoExplored(2, _p2Explored);
            SyncExploredToGameData();
        }

        private bool[,] GetExploredGrid(int playerIndex)
        {
            if (playerIndex == 1) return _p1Explored;
            if (playerIndex == 2) return _p2Explored;
            return null;
        }

        private bool[] GetExploredFlatGrid(int playerIndex)
        {
            if (playerIndex == 1) return _p1ExploredFlat;
            if (playerIndex == 2) return _p2ExploredFlat;
            return null;
        }

        /// <summary>
        /// Returns the active/local player's flat 1D explored grid (indexed by y * width + x)
        /// for zero-allocation O(1) fog checks inside WorldGridManager.FindPath.
        /// Returns null if Fog of War is disabled or not yet sized to match expectedWidth x expectedHeight.
        /// </summary>
        public bool[] GetActiveExploredFlatGrid(int expectedWidth, int expectedHeight)
        {
            if (!enableFogOfWar || expectedWidth <= 0 || expectedHeight <= 0) return null;

            int expectedLen = expectedWidth * expectedHeight;
            if (_gridWidth != expectedWidth || _gridHeight != expectedHeight ||
                _p1ExploredFlat == null || _p1ExploredFlat.Length != expectedLen ||
                _p2ExploredFlat == null || _p2ExploredFlat.Length != expectedLen)
            {
                InitializeFogData();
            }

            if (_gridWidth != expectedWidth || _gridHeight != expectedHeight) return null;

            bool[] flat = GetExploredFlatGrid(GetLocalPlayerIndex());
            return (flat != null && flat.Length == expectedLen) ? flat : null;
        }

        private List<(Vector2Int pos, int radius)> GatherVisionSources(int playerIndex)
        {
            List<(Vector2Int pos, int radius)> visionSources = new List<(Vector2Int, int)>();
            if (playerIndex != 1 && playerIndex != 2) return visionSources;

            var heroes = FindObjectsByType<WorldHero>(FindObjectsSortMode.None);
            foreach (var h in heroes)
            {
                if (h != null && h.PlayerIndex == playerIndex && h.gameObject.activeInHierarchy)
                {
                    int sightRadius = baseHeroSightRadius;
                    var heroData = h.Data;
                    if (heroData != null && heroData.secondarySkills != null)
                    {
                        var logistics = heroData.secondarySkills.Find(s => s != null && s.type == Heroes.SecondarySkillType.Logistics);
                        if (logistics != null)
                        {
                            sightRadius += (int)logistics.rank + 1;
                        }
                    }
                    visionSources.Add((h.GridPosition, sightRadius));
                }
            }

            var towns = FindObjectsByType<WorldTown>(FindObjectsSortMode.None);
            foreach (var t in towns)
            {
                if (t != null && t.OwnerPlayerIndex == playerIndex && t.gameObject.activeInHierarchy)
                {
                    visionSources.Add((t.GridPosition, townSightRadius));
                }
            }

            var mines = FindObjectsByType<WorldMine>(FindObjectsSortMode.None);
            foreach (var m in mines)
            {
                if (m != null && m.OwnerPlayerIndex == playerIndex && m.gameObject.activeInHierarchy)
                {
                    visionSources.Add((m.GridPosition, mineSightRadius));
                }
            }

            return visionSources;
        }

        private HashSet<Vector2Int> RevealVisionIntoExplored(int playerIndex, bool[,] explored)
        {
            HashSet<Vector2Int> visibleTiles = new HashSet<Vector2Int>();
            if (explored == null) return visibleTiles;

            bool[] exploredFlat = GetExploredFlatGrid(playerIndex);
            var visionSources = GatherVisionSources(playerIndex);
            foreach (var src in visionSources)
            {
                int r = src.radius;
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dy = -r; dy <= r; dy++)
                    {
                        if (dx * dx + dy * dy <= r * r)
                        {
                            Vector2Int checkPos = new Vector2Int(src.pos.x + dx, src.pos.y + dy);
                            if (checkPos.x >= 0 && checkPos.x < _gridWidth && checkPos.y >= 0 && checkPos.y < _gridHeight)
                            {
                                visibleTiles.Add(checkPos);
                                explored[checkPos.x, checkPos.y] = true;
                                if (exploredFlat != null)
                                {
                                    exploredFlat[checkPos.y * _gridWidth + checkPos.x] = true;
                                }
                            }
                        }
                    }
                }
            }

            return visibleTiles;
        }

        /// <summary>
        /// Recalculates field of view and updates tile and entity visibility
        /// for the local player.
        /// </summary>
        public void RefreshFogOfWar()
        {
            var grid = FindFirstObjectByType<WorldGridManager>();
            if (grid == null) return;

            InitializeFogData();

            int localPlayer = GetLocalPlayerIndex();
            _lastPlayerIndex = localPlayer;

            bool[,] explored = GetExploredGrid(localPlayer);
            if (explored == null) return;

            // If Fog of War is disabled, reveal entire map
            if (!enableFogOfWar)
            {
                RevealAllMap(grid);
                return;
            }

            // 1 & 2. Gather vision sources, mark directly visible tiles, and update explored status
            HashSet<Vector2Int> visibleTiles = RevealVisionIntoExplored(localPlayer, explored);
            _lastVisibleTiles.Clear();
            foreach (var vt in visibleTiles) _lastVisibleTiles.Add(vt);

            // 3. Apply Fog state to all grid tiles
            for (int x = 0; x < _gridWidth; x++)
            {
                for (int y = 0; y < _gridHeight; y++)
                {
                    Vector2Int pos = new Vector2Int(x, y);
                    WorldTile tile = grid.GetTileAt(pos);
                    if (tile != null)
                    {
                        if (visibleTiles.Contains(pos))
                        {
                            tile.SetFogState(TileFogState.Visible);
                        }
                        else if (explored[x, y])
                        {
                            tile.SetFogState(TileFogState.Explored);
                        }
                        else
                        {
                            tile.SetFogState(TileFogState.Unexplored);
                        }
                    }
                }
            }

            // 4. Update feathered bilinear Fog of War overlay plane
            UpdateFogOverlayTexture(grid, visibleTiles, explored);

            // 5. Update visibility of Dynamic Map Objects & Obstacle Props
            UpdateEntitiesVisibility(visibleTiles, explored, localPlayer);

            // 6. Persist explored fog to GameDataManager across scene transitions
            SyncExploredToGameData();

            OnFogOfWarRefreshed?.Invoke();
        }

        /// <summary>
        /// Updates ONLY a remote opponent hero's visibility under the local player's current line-of-sight
        /// without revealing or mutating any local Fog of War tiles around the remote hero.
        /// </summary>
        public void RefreshRemoteHeroVisibility(WorldHero remoteHero)
        {
            if (remoteHero == null) return;

            if (!enableFogOfWar)
            {
                SetObjectRenderersEnabled(remoteHero.gameObject, true);
                return;
            }

            var net = Network.GameNetManager.Instance;
            var gdm = GameDataManager.GetOrCreateInstance();
            int localPlayer = (net != null && net.CurrentMode != Network.NetGameMode.Hotseat)
                ? net.LocalPlayerIndex
                : (gdm != null ? gdm.activePlayerIndex : 1);
            if (localPlayer <= 0) localPlayer = 1;

            if (remoteHero.PlayerIndex == localPlayer)
            {
                SetObjectRenderersEnabled(remoteHero.gameObject, true);
                return;
            }

            Vector2Int targetPos = remoteHero.GridPosition;
            bool isInLocalSight = false;

            var heroes = FindObjectsByType<WorldHero>(FindObjectsSortMode.None);
            foreach (var h in heroes)
            {
                if (h == null || h.PlayerIndex != localPlayer || !h.gameObject.activeInHierarchy) continue;
                int sightRadius = baseHeroSightRadius;
                var heroData = h.Data;
                if (heroData != null && heroData.secondarySkills != null)
                {
                    var logistics = heroData.secondarySkills.Find(s => s != null && s.type == Heroes.SecondarySkillType.Logistics);
                    if (logistics != null)
                    {
                        sightRadius += (int)logistics.rank + 1;
                    }
                }

                int dx = targetPos.x - h.GridPosition.x;
                int dy = targetPos.y - h.GridPosition.y;
                if (dx * dx + dy * dy <= sightRadius * sightRadius)
                {
                    isInLocalSight = true;
                    break;
                }
            }

            if (!isInLocalSight)
            {
                var towns = FindObjectsByType<WorldTown>(FindObjectsSortMode.None);
                foreach (var t in towns)
                {
                    if (t == null || t.OwnerPlayerIndex != localPlayer) continue;
                    int dx = targetPos.x - t.GridPosition.x;
                    int dy = targetPos.y - t.GridPosition.y;
                    if (dx * dx + dy * dy <= townSightRadius * townSightRadius)
                    {
                        isInLocalSight = true;
                        break;
                    }
                }
            }

            if (!isInLocalSight)
            {
                var mines = FindObjectsByType<WorldMine>(FindObjectsSortMode.None);
                foreach (var m in mines)
                {
                    if (m == null || m.OwnerPlayerIndex != localPlayer) continue;
                    int dx = targetPos.x - m.GridPosition.x;
                    int dy = targetPos.y - m.GridPosition.y;
                    if (dx * dx + dy * dy <= mineSightRadius * mineSightRadius)
                    {
                        isInLocalSight = true;
                        break;
                    }
                }
            }

            SetObjectRenderersEnabled(remoteHero.gameObject, isInLocalSight);
        }

        private void UpdateEntitiesVisibility(HashSet<Vector2Int> visibleTiles, bool[,] explored, int localPlayer)
        {
            // Opponent heroes: ONLY visible in direct line-of-sight (visibleTiles)
            var heroes = FindObjectsByType<WorldHero>(FindObjectsSortMode.None);
            foreach (var h in heroes)
            {
                if (h != null && h.PlayerIndex != localPlayer)
                {
                    bool isVisible = visibleTiles.Contains(h.GridPosition);
                    SetObjectRenderersEnabled(h.gameObject, isVisible);
                }
                else if (h != null && h.PlayerIndex == localPlayer)
                {
                    SetObjectRenderersEnabled(h.gameObject, true);
                }
            }

            // Monster Stacks: Visible if explored or currently in sight
            var monsters = FindObjectsByType<WorldMonsterStack>(FindObjectsSortMode.None);
            foreach (var m in monsters)
            {
                if (m != null)
                {
                    bool isDiscovered = IsPosExplored(m.GridPosition, explored);
                    SetObjectRenderersEnabled(m.gameObject, isDiscovered);
                }
            }

            // Pickable Resources: Visible if explored
            var pickables = FindObjectsByType<WorldResourcePickable>(FindObjectsSortMode.None);
            foreach (var p in pickables)
            {
                if (p != null)
                {
                    bool isDiscovered = IsPosExplored(p.GridPosition, explored);
                    SetObjectRenderersEnabled(p.gameObject, isDiscovered);
                }
            }

            // Treasure Chests: Visible if explored
            var chests = FindObjectsByType<WorldTreasureChest>(FindObjectsSortMode.None);
            foreach (var c in chests)
            {
                if (c != null)
                {
                    bool isDiscovered = IsPosExplored(c.GridPosition, explored);
                    SetObjectRenderersEnabled(c.gameObject, isDiscovered);
                }
            }

            // Adventure Dwellings: Visible if explored
            var dwellings = FindObjectsByType<WorldAdventureDwelling>(FindObjectsSortMode.None);
            foreach (var d in dwellings)
            {
                if (d != null)
                {
                    bool isDiscovered = IsPosExplored(d.GridPosition, explored);
                    SetObjectRenderersEnabled(d.gameObject, isDiscovered);
                }
            }

            // Magic Shrines: Visible if explored
            var shrines = FindObjectsByType<WorldSpellShrine>(FindObjectsSortMode.None);
            foreach (var s in shrines)
            {
                if (s != null)
                {
                    bool isDiscovered = IsPosExplored(s.GridPosition, explored);
                    SetObjectRenderersEnabled(s.gameObject, isDiscovered);
                }
            }

            // Mines: Visible if explored or currently in direct sight
            var mines = FindObjectsByType<WorldMine>(FindObjectsSortMode.None);
            foreach (var m in mines)
            {
                if (m != null)
                {
                    bool isDiscovered = IsPosExplored(m.GridPosition, explored);
                    SetObjectRenderersEnabled(m.gameObject, isDiscovered);
                }
            }

            // Towns: Visible if explored, owned, or in direct sight
            var towns = FindObjectsByType<WorldTown>(FindObjectsSortMode.None);
            foreach (var t in towns)
            {
                if (t != null)
                {
                    bool isDiscovered = (t.OwnerPlayerIndex == localPlayer) || IsPosExplored(t.GridPosition, explored);
                    SetObjectRenderersEnabled(t.gameObject, isDiscovered);
                }
            }

            // Stylized Terrain Obstacles (Trees & Boulders): Hidden when unexplored
            WorldTerrainVisuals.Instance?.UpdateObstacleFogVisibility(explored, _gridWidth, _gridHeight);
        }

        private bool IsPosExplored(Vector2Int pos, bool[,] explored)
        {
            if (pos.x >= 0 && pos.x < _gridWidth && pos.y >= 0 && pos.y < _gridHeight)
            {
                return explored[pos.x, pos.y];
            }
            return false;
        }

        private void SetObjectRenderersEnabled(GameObject obj, bool enabled)
        {
            if (obj == null) return;
            var renderers = obj.GetComponentsInChildren<Renderer>(true);
            foreach (var r in renderers)
            {
                if (r != null) r.enabled = enabled;
            }
            var colliders = obj.GetComponentsInChildren<Collider>(true);
            foreach (var col in colliders)
            {
                if (col != null) col.enabled = enabled;
            }
            var canvases = obj.GetComponentsInChildren<Canvas>(true);
            foreach (var canvas in canvases)
            {
                if (canvas != null) canvas.enabled = enabled;
            }
        }

        private void RevealAllMap(WorldGridManager grid)
        {
            for (int x = 0; x < _gridWidth; x++)
            {
                for (int y = 0; y < _gridHeight; y++)
                {
                    var tile = grid.GetTileAt(new Vector2Int(x, y));
                    if (tile != null) tile.SetFogState(TileFogState.Visible);
                }
            }

            if (_fogPlaneRenderer != null)
            {
                _fogPlaneRenderer.enabled = false;
            }

            // Show all gameplay entities & terrain props without touching hidden base tile cube renderers
            foreach (var h in FindObjectsByType<WorldHero>(FindObjectsSortMode.None))
                if (h != null) SetObjectRenderersEnabled(h.gameObject, true);
            foreach (var m in FindObjectsByType<WorldMonsterStack>(FindObjectsSortMode.None))
                if (m != null) SetObjectRenderersEnabled(m.gameObject, true);
            foreach (var p in FindObjectsByType<WorldResourcePickable>(FindObjectsSortMode.None))
                if (p != null) SetObjectRenderersEnabled(p.gameObject, true);
            foreach (var c in FindObjectsByType<WorldTreasureChest>(FindObjectsSortMode.None))
                if (c != null) SetObjectRenderersEnabled(c.gameObject, true);
            foreach (var d in FindObjectsByType<WorldAdventureDwelling>(FindObjectsSortMode.None))
                if (d != null) SetObjectRenderersEnabled(d.gameObject, true);
            foreach (var s in FindObjectsByType<WorldSpellShrine>(FindObjectsSortMode.None))
                if (s != null) SetObjectRenderersEnabled(s.gameObject, true);
            foreach (var mine in FindObjectsByType<WorldMine>(FindObjectsSortMode.None))
                if (mine != null) SetObjectRenderersEnabled(mine.gameObject, true);
            foreach (var t in FindObjectsByType<WorldTown>(FindObjectsSortMode.None))
                if (t != null) SetObjectRenderersEnabled(t.gameObject, true);

            WorldTerrainVisuals.Instance?.RevealAllObstacles();
            OnFogOfWarRefreshed?.Invoke();
        }

        #region Feathered Bilinear Fog Overlay
        private void EnsureFogOverlay(WorldGridManager grid)
        {
            if (grid == null) return;
            int w = grid.Width;
            int h = grid.Height;
            float tileSize = grid.TileSize;
            if (w <= 0 || h <= 0 || tileSize <= 0f) return;

            if (_fogPlaneObj != null
                && _fogTexture != null
                && _fogMaterial != null
                && _fogTexGridWidth == w
                && _fogTexGridHeight == h
                && Mathf.Approximately(_fogPlaneTileSize, tileSize))
            {
                return;
            }

            CleanupFogOverlay();

            _fogTexGridWidth = w;
            _fogTexGridHeight = h;
            _fogPlaneTileSize = tileSize;

            int paddedW = (w + FogBorderPaddingTiles * 2) * FogTexelsPerTile;
            int paddedH = (h + FogBorderPaddingTiles * 2) * FogTexelsPerTile;

            _fogTexture = new Texture2D(paddedW, paddedH, TextureFormat.RGBA32, mipChain: false)
            {
                name = "Tex_WorldFogOfWar_Bilinear",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            _fogAlphaRaw = new float[paddedW * paddedH];
            _fogAlphaTemp = new float[paddedW * paddedH];
            _fogPixels = new Color32[paddedW * paddedH];

            _fogMaterial = MaterialUtils.CreateURPTransparentUnlitMaterial(
                "Mat_WorldFogOfWar_Overlay",
                Color.white,
                _fogTexture,
                renderQueue: 3100
            );

            float minX = (-0.5f - FogBorderPaddingTiles) * tileSize;
            float maxX = (w - 0.5f + FogBorderPaddingTiles) * tileSize;
            float minZ = (-0.5f - FogBorderPaddingTiles) * tileSize;
            float maxZ = (h - 0.5f + FogBorderPaddingTiles) * tileSize;

            _fogMesh = new Mesh
            {
                name = "Mesh_WorldFogOfWar_Overlay"
            };
            _fogMesh.vertices = new Vector3[]
            {
                new Vector3(minX, FogPlaneWorldY, minZ),
                new Vector3(minX, FogPlaneWorldY, maxZ),
                new Vector3(maxX, FogPlaneWorldY, maxZ),
                new Vector3(maxX, FogPlaneWorldY, minZ)
            };
            _fogMesh.normals = new Vector3[]
            {
                Vector3.up, Vector3.up, Vector3.up, Vector3.up
            };
            _fogMesh.uv = new Vector2[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f)
            };
            _fogMesh.triangles = new int[] { 0, 1, 2, 0, 2, 3 };
            _fogMesh.RecalculateBounds();

            _fogPlaneObj = new GameObject("[WORLD_FOG_OF_WAR_PLANE]");
            _fogPlaneObj.transform.SetParent(transform, false);

            MeshFilter mf = _fogPlaneObj.AddComponent<MeshFilter>();
            mf.sharedMesh = _fogMesh;

            _fogPlaneRenderer = _fogPlaneObj.AddComponent<MeshRenderer>();
            _fogPlaneRenderer.sharedMaterial = _fogMaterial;
            _fogPlaneRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _fogPlaneRenderer.receiveShadows = false;
        }

        private void UpdateFogOverlayTexture(WorldGridManager grid, HashSet<Vector2Int> visibleTiles, bool[,] explored)
        {
            EnsureFogOverlay(grid);
            if (_fogTexture == null || _fogPixels == null || _fogPlaneRenderer == null) return;

            _fogPlaneRenderer.enabled = true;

            int texW = _fogTexture.width;
            int texH = _fogTexture.height;
            int padTexels = FogBorderPaddingTiles * FogTexelsPerTile;

            // Fill entire padded canvas with solid black fog (alpha = 1.0)
            for (int i = 0; i < _fogAlphaRaw.Length; i++)
            {
                _fogAlphaRaw[i] = 1.0f;
            }

            // Stamp interior tile visibility into the 2x2 sub-texels per tile
            for (int x = 0; x < _gridWidth; x++)
            {
                int baseTx = padTexels + x * FogTexelsPerTile;
                for (int y = 0; y < _gridHeight; y++)
                {
                    Vector2Int pos = new Vector2Int(x, y);
                    float alpha;
                    if (visibleTiles != null && visibleTiles.Contains(pos))
                    {
                        alpha = 0.0f;
                    }
                    else if (explored != null && explored[x, y])
                    {
                        alpha = ExploredShroudAlpha;
                    }
                    else
                    {
                        alpha = 1.0f;
                    }

                    int baseTy = padTexels + y * FogTexelsPerTile;
                    for (int oy = 0; oy < FogTexelsPerTile; oy++)
                    {
                        int rowOffset = (baseTy + oy) * texW;
                        for (int ox = 0; ox < FogTexelsPerTile; ox++)
                        {
                            _fogAlphaRaw[rowOffset + baseTx + ox] = alpha;
                        }
                    }
                }
            }

            // Separable 1-pass feather blur [0.25, 0.50, 0.25] for soft organic HoMM V fog edges
            // Horizontal pass -> _fogAlphaTemp
            for (int ty = 0; ty < texH; ty++)
            {
                int row = ty * texW;
                _fogAlphaTemp[row] = 1.0f;
                _fogAlphaTemp[row + texW - 1] = 1.0f;
                for (int tx = 1; tx < texW - 1; tx++)
                {
                    _fogAlphaTemp[row + tx] =
                        _fogAlphaRaw[row + tx - 1] * 0.25f +
                        _fogAlphaRaw[row + tx] * 0.50f +
                        _fogAlphaRaw[row + tx + 1] * 0.25f;
                }
            }

            // Vertical pass + pack RGBA32 (#060608 obsidian RGB + feathered alpha)
            const byte fogR = 6;
            const byte fogG = 6;
            const byte fogB = 8;

            for (int ty = 0; ty < texH; ty++)
            {
                int row = ty * texW;
                bool isOuterY = ty == 0 || ty == texH - 1;
                for (int tx = 0; tx < texW; tx++)
                {
                    float smoothedAlpha;
                    if (isOuterY || tx == 0 || tx == texW - 1)
                    {
                        smoothedAlpha = 1.0f;
                    }
                    else
                    {
                        smoothedAlpha =
                            _fogAlphaTemp[(ty - 1) * texW + tx] * 0.25f +
                            _fogAlphaTemp[row + tx] * 0.50f +
                            _fogAlphaTemp[(ty + 1) * texW + tx] * 0.25f;
                    }

                    // Keep outer perimeter margin firmly black so map borders melt smoothly into #060608 void
                    if (tx < padTexels - 1 || tx >= texW - padTexels + 1 || ty < padTexels - 1 || ty >= texH - padTexels + 1)
                    {
                        smoothedAlpha = 1.0f;
                    }

                    byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(smoothedAlpha * 255f), 0, 255);
                    _fogPixels[row + tx] = new Color32(fogR, fogG, fogB, a);
                }
            }

            _fogTexture.SetPixels32(_fogPixels);
            _fogTexture.Apply(updateMipmaps: false, makeNoLongerReadable: false);
        }

        private void CleanupFogOverlay()
        {
            if (_fogPlaneObj != null)
            {
                if (Application.isPlaying) Destroy(_fogPlaneObj);
                else DestroyImmediate(_fogPlaneObj);
                _fogPlaneObj = null;
                _fogPlaneRenderer = null;
            }
            if (_fogMesh != null)
            {
                if (Application.isPlaying) Destroy(_fogMesh);
                else DestroyImmediate(_fogMesh);
                _fogMesh = null;
            }
            if (_fogMaterial != null)
            {
                if (Application.isPlaying) Destroy(_fogMaterial);
                else DestroyImmediate(_fogMaterial);
                _fogMaterial = null;
            }
            if (_fogTexture != null)
            {
                if (Application.isPlaying) Destroy(_fogTexture);
                else DestroyImmediate(_fogTexture);
                _fogTexture = null;
            }
            _fogTexGridWidth = -1;
            _fogTexGridHeight = -1;
            _fogPlaneTileSize = -1f;
            _fogAlphaRaw = null;
            _fogAlphaTemp = null;
            _fogPixels = null;
        }
        #endregion

        public string GetExploredString(int playerIndex)
        {
            bool[,] grid = GetExploredGrid(playerIndex);
            if (grid == null) return "";
            var sb = new System.Text.StringBuilder(_gridWidth * _gridHeight);
            for (int x = 0; x < _gridWidth; x++)
            {
                for (int y = 0; y < _gridHeight; y++)
                {
                    sb.Append(grid[x, y] ? '1' : '0');
                }
            }
            return sb.ToString();
        }

        public void LoadExploredString(int playerIndex, string data)
        {
            if (string.IsNullOrEmpty(data)) return;
            InitializeFogData();
            bool[,] grid = GetExploredGrid(playerIndex);
            if (grid == null) return;
            ApplyExploredString(grid, GetExploredFlatGrid(playerIndex), data);
            SyncExploredToGameData();
            RefreshFogOfWar();
        }
    }
}
