using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using HommClone.Towns;

namespace HommClone.World
{
    /// <summary>
    /// Manages incremental Fog of War for scalable World Maps (up to 176x176+):
    /// - O(1) flat explored & visible grids
    /// - Dirty-rect feathered bilinear Fog overlay texture updates
    /// - Incremental dirty-chunk notifications to WorldTerrainVisuals
    /// - Registry-backed entity visibility with state caching (zero per-step FindObjectsByType)
    /// - Compact RLE/bitset serialization synced only on turn switch, battle transition, save, or unload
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
        private bool[] _visibleFlat;
        private int _gridWidth = 25;
        private int _gridHeight = 25;
        private readonly HashSet<Vector2Int> _lastVisibleTiles = new HashSet<Vector2Int>();

        // Entity visibility cache keyed by GameObject instance ID to avoid redundant GetComponentsInChildren sweeps
        private readonly Dictionary<int, bool> _entityVisibilityCache = new Dictionary<int, bool>(256);

        public event System.Action OnFogOfWarRefreshed;
        public event System.Action<int, int, int, int> OnFogOfWarDirtyRect;

        // Feathered bilinear Fog of War overlay plane (worldY = +0.13f, zero parallax, no collider, no shadows)
        private const float FogPlaneWorldY = 0.13f;
        private const int FogBorderPaddingTiles = 4;
        private const int FogTexelsPerTile = 2;
        private const float ExploredShroudAlpha = 0.0f;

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
        private Color32[] _fogDirtyBlockScratch;

        private WorldGridManager _cachedGrid;
        private bool _hasPerformedInitialRefresh = false;
        private int _lastPlayerIndex = -1;

        public bool EnableFogOfWar
        {
            get => enableFogOfWar;
            set
            {
                enableFogOfWar = value;
                RefreshFogOfWar();
            }
        }

        public TileFogState GetTileFogState(Vector2Int pos)
        {
            if (!enableFogOfWar) return TileFogState.Visible;
            if (pos.x < 0 || pos.x >= _gridWidth || pos.y < 0 || pos.y >= _gridHeight) return TileFogState.Unexplored;

            int idx = pos.y * _gridWidth + pos.x;
            if (_visibleFlat != null && (uint)idx < (uint)_visibleFlat.Length && _visibleFlat[idx])
            {
                return TileFogState.Visible;
            }

            bool[] exploredFlat = GetExploredFlatGrid(GetLocalPlayerIndex());
            if (exploredFlat != null && (uint)idx < (uint)exploredFlat.Length && exploredFlat[idx])
            {
                return TileFogState.Explored;
            }
            return TileFogState.Unexplored;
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
            if (GameDataManager.Instance != null && _p1ExploredFlat != null && _p2ExploredFlat != null)
            {
                GameDataManager.Instance.p1ExploredFog = GetExploredString(1);
                GameDataManager.Instance.p2ExploredFog = GetExploredString(2);
            }
            CleanupFogOverlay();
            _entityVisibilityCache.Clear();
            if (Instance == this)
            {
                Instance = null;
            }
        }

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

            var gdm = GameDataManager.Instance;
            if (gdm == null) gdm = GameDataManager.GetOrCreateInstance();
            int active = gdm != null ? gdm.activePlayerIndex : 1;
            return active > 0 ? active : 1;
        }

        private void LateUpdate()
        {
            int localPlayer = GetLocalPlayerIndex();
            if (!_hasPerformedInitialRefresh || _lastPlayerIndex != localPlayer)
            {
                _hasPerformedInitialRefresh = true;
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

        private WorldGridManager ResolveGrid()
        {
            if (_cachedGrid == null) _cachedGrid = FindFirstObjectByType<WorldGridManager>();
            return _cachedGrid;
        }

        public void InitializeFogData()
        {
            var grid = ResolveGrid();
            if (grid != null)
            {
                _gridWidth = grid.Width;
                _gridHeight = grid.Height;
            }

            bool allocated = false;
            int totalTiles = _gridWidth * _gridHeight;
            if (totalTiles <= 0) return;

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

            if (_visibleFlat == null || _visibleFlat.Length != totalTiles)
            {
                _visibleFlat = new bool[totalTiles];
            }

            if (allocated)
            {
                _entityVisibilityCache.Clear();
                RestoreExploredFromGameData();
            }
        }

        public void ResetFogData()
        {
            var grid = ResolveGrid();
            if (grid != null)
            {
                _gridWidth = grid.Width;
                _gridHeight = grid.Height;
            }

            int totalTiles = Mathf.Max(1, _gridWidth * _gridHeight);
            _p1Explored = new bool[_gridWidth, _gridHeight];
            _p2Explored = new bool[_gridWidth, _gridHeight];
            _p1ExploredFlat = new bool[totalTiles];
            _p2ExploredFlat = new bool[totalTiles];
            _visibleFlat = new bool[totalTiles];
            _lastVisibleTiles.Clear();
            _entityVisibilityCache.Clear();
            _hasPerformedInitialRefresh = false;
        }

        public void SyncExploredToGameData()
        {
            var gdm = GameDataManager.Instance;
            if (gdm == null || _p1ExploredFlat == null || _p2ExploredFlat == null) return;
            gdm.p1ExploredFog = GetExploredString(1);
            gdm.p2ExploredFog = GetExploredString(2);
        }

        public void RestoreExploredFromGameData()
        {
            var gdm = GameDataManager.Instance;
            if (gdm == null) return;
            if (!string.IsNullOrEmpty(gdm.p1ExploredFog))
            {
                WorldMapBlueprint.DecodeFogExplored(gdm.p1ExploredFog, _p1Explored, _p1ExploredFlat, _gridWidth, _gridHeight);
            }
            if (!string.IsNullOrEmpty(gdm.p2ExploredFog))
            {
                WorldMapBlueprint.DecodeFogExplored(gdm.p2ExploredFog, _p2Explored, _p2ExploredFlat, _gridWidth, _gridHeight);
            }
        }

        /// <summary>
        /// Seeds both Player 1 and Player 2 explored fog grids with their starting
        /// heroes, owned towns, and owned mines so neither player starts under full fog.
        /// </summary>
        public void RevealInitialVisionForAllPlayers()
        {
            InitializeFogData();
            RevealVisionIntoExplored(1, _p1Explored, _p1ExploredFlat, markVisible: false, out _, out _, out _, out _);
            RevealVisionIntoExplored(2, _p2Explored, _p2ExploredFlat, markVisible: false, out _, out _, out _, out _);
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

        private int ComputeHeroSightRadius(WorldHero hero)
        {
            int sightRadius = baseHeroSightRadius;
            var heroData = hero != null ? hero.Data : null;
            if (heroData != null && heroData.secondarySkills != null)
            {
                for (int i = 0; i < heroData.secondarySkills.Count; i++)
                {
                    var s = heroData.secondarySkills[i];
                    if (s != null && s.type == Heroes.SecondarySkillType.Logistics)
                    {
                        sightRadius += (int)s.rank + 1;
                        break;
                    }
                }
            }
            if (heroData != null && heroData.HasScouting())
            {
                sightRadius += 2;
            }
            return sightRadius;
        }

        private List<(Vector2Int pos, int radius)> GatherVisionSources(int playerIndex)
        {
            List<(Vector2Int pos, int radius)> visionSources = new List<(Vector2Int, int)>(16);
            if (playerIndex != 1 && playerIndex != 2) return visionSources;

            var reg = WorldEntityRegistry.GetOrCreateInstance();
            reg.EnsureSceneSyncedOnce();

            var heroes = reg.Heroes;
            for (int i = 0; i < heroes.Count; i++)
            {
                var h = heroes[i];
                if (h != null && h.PlayerIndex == playerIndex && h.gameObject.activeInHierarchy)
                {
                    visionSources.Add((h.GridPosition, ComputeHeroSightRadius(h)));
                }
            }

            var towns = reg.Towns;
            for (int i = 0; i < towns.Count; i++)
            {
                var t = towns[i];
                if (t != null && t.OwnerPlayerIndex == playerIndex && t.gameObject.activeInHierarchy)
                {
                    visionSources.Add((t.GridPosition, townSightRadius));
                }
            }

            var mines = reg.Mines;
            for (int i = 0; i < mines.Count; i++)
            {
                var m = mines[i];
                if (m != null && m.OwnerPlayerIndex == playerIndex && m.gameObject.activeInHierarchy)
                {
                    visionSources.Add((m.GridPosition, mineSightRadius));
                }
            }

            return visionSources;
        }

        private bool RevealVisionIntoExplored(
            int playerIndex,
            bool[,] explored,
            bool[] exploredFlat,
            bool markVisible,
            out int dirtyMinX,
            out int dirtyMinY,
            out int dirtyMaxX,
            out int dirtyMaxY)
        {
            dirtyMinX = int.MaxValue;
            dirtyMinY = int.MaxValue;
            dirtyMaxX = int.MinValue;
            dirtyMaxY = int.MinValue;

            if (explored == null || exploredFlat == null) return false;

            if (markVisible)
            {
                if (_visibleFlat != null) System.Array.Clear(_visibleFlat, 0, _visibleFlat.Length);
                _lastVisibleTiles.Clear();
            }

            bool anyNewlyExplored = false;
            var visionSources = GatherVisionSources(playerIndex);

            for (int s = 0; s < visionSources.Count; s++)
            {
                Vector2Int origin = visionSources[s].pos;
                int r = visionSources[s].radius;
                int rSq = r * r;

                int minX = Mathf.Max(0, origin.x - r);
                int maxX = Mathf.Min(_gridWidth - 1, origin.x + r);
                int minY = Mathf.Max(0, origin.y - r);
                int maxY = Mathf.Min(_gridHeight - 1, origin.y + r);

                for (int y = minY; y <= maxY; y++)
                {
                    int dy = y - origin.y;
                    int dySq = dy * dy;
                    int rowOffset = y * _gridWidth;

                    for (int x = minX; x <= maxX; x++)
                    {
                        int dx = x - origin.x;
                        if (dx * dx + dySq > rSq) continue;

                        int idx = rowOffset + x;
                        if (markVisible)
                        {
                            _visibleFlat[idx] = true;
                            _lastVisibleTiles.Add(new Vector2Int(x, y));
                        }

                        if (!exploredFlat[idx])
                        {
                            exploredFlat[idx] = true;
                            explored[x, y] = true;
                            anyNewlyExplored = true;
                            if (x < dirtyMinX) dirtyMinX = x;
                            if (y < dirtyMinY) dirtyMinY = y;
                            if (x > dirtyMaxX) dirtyMaxX = x;
                            if (y > dirtyMaxY) dirtyMaxY = y;
                        }
                    }
                }
            }

            return anyNewlyExplored;
        }

        /// <summary>
        /// Fast incremental Fog of War update invoked per hero step:
        /// updates ONLY the newly revealed dirty rect in the fog texture, touched 16x16 terrain chunks,
        /// minimap dirty rect, and changed entity visibility. Does NOT allocate fog strings on every step.
        /// </summary>
        public void RefreshFogOfWarIncremental(WorldHero movingHero)
        {
            var grid = ResolveGrid();
            if (grid == null) return;

            if (!enableFogOfWar)
            {
                return;
            }

            InitializeFogData();

            int localPlayer = GetLocalPlayerIndex();
            if (_lastPlayerIndex != localPlayer || _fogPlaneObj == null || _fogTexGridWidth != grid.Width || _fogTexGridHeight != grid.Height)
            {
                RefreshFogOfWar();
                return;
            }

            bool[,] explored = GetExploredGrid(localPlayer);
            bool[] exploredFlat = GetExploredFlatGrid(localPlayer);
            if (explored == null || exploredFlat == null) return;

            bool anyNewlyExplored = RevealVisionIntoExplored(
                localPlayer,
                explored,
                exploredFlat,
                markVisible: true,
                out int dirtyMinX,
                out int dirtyMinY,
                out int dirtyMaxX,
                out int dirtyMaxY
            );

            if (anyNewlyExplored)
            {
                UpdateFogOverlayTextureRect(grid, exploredFlat, dirtyMinX, dirtyMinY, dirtyMaxX, dirtyMaxY);
                WorldTerrainVisuals.Instance?.MarkDirtyRect(dirtyMinX, dirtyMinY, dirtyMaxX, dirtyMaxY, exploredFlat, revealAll: false);
                UpdateEntitiesVisibility(exploredFlat, localPlayer, forceAll: false);
                OnFogOfWarDirtyRect?.Invoke(dirtyMinX, dirtyMinY, dirtyMaxX, dirtyMaxY);
            }
            else
            {
                // Even if no new tile was explored, enemy hero direct line-of-sight can change as our hero steps
                UpdateOpponentHeroesVisibilityOnly(localPlayer);
            }
        }

        /// <summary>
        /// Full Fog of War recalculation used on scene start, turn switch, save load, or FoW toggle.
        /// </summary>
        public void RefreshFogOfWar()
        {
            var grid = ResolveGrid();
            if (grid == null) return;

            InitializeFogData();

            int localPlayer = GetLocalPlayerIndex();
            _lastPlayerIndex = localPlayer;
            _hasPerformedInitialRefresh = true;

            bool[,] explored = GetExploredGrid(localPlayer);
            bool[] exploredFlat = GetExploredFlatGrid(localPlayer);
            if (explored == null || exploredFlat == null) return;

            if (!enableFogOfWar)
            {
                RevealAllMap();
                return;
            }

            RevealVisionIntoExplored(localPlayer, explored, exploredFlat, markVisible: true, out _, out _, out _, out _);

            UpdateFogOverlayTextureRect(grid, exploredFlat, 0, 0, _gridWidth - 1, _gridHeight - 1);
            WorldTerrainVisuals.Instance?.UpdateObstacleFogVisibilityFlat(exploredFlat, _gridWidth, _gridHeight);
            UpdateEntitiesVisibility(exploredFlat, localPlayer, forceAll: true);

            OnFogOfWarRefreshed?.Invoke();
        }

        public void RefreshRemoteHeroVisibility(WorldHero remoteHero)
        {
            if (remoteHero == null) return;

            if (!enableFogOfWar)
            {
                SetObjectRenderersEnabledCached(remoteHero.gameObject, true, force: false);
                return;
            }

            int localPlayer = GetLocalPlayerIndex();
            if (remoteHero.PlayerIndex == localPlayer)
            {
                SetObjectRenderersEnabledCached(remoteHero.gameObject, true, force: false);
                return;
            }

            Vector2Int targetPos = remoteHero.GridPosition;
            bool isInLocalSight = false;

            var visionSources = GatherVisionSources(localPlayer);
            for (int i = 0; i < visionSources.Count; i++)
            {
                int dx = targetPos.x - visionSources[i].pos.x;
                int dy = targetPos.y - visionSources[i].pos.y;
                int r = visionSources[i].radius;
                if (dx * dx + dy * dy <= r * r)
                {
                    isInLocalSight = true;
                    break;
                }
            }

            SetObjectRenderersEnabledCached(remoteHero.gameObject, isInLocalSight, force: false);
        }

        private void UpdateOpponentHeroesVisibilityOnly(int localPlayer)
        {
            var reg = WorldEntityRegistry.GetOrCreateInstance();
            reg.EnsureSceneSyncedOnce();
            var heroes = reg.Heroes;
            for (int i = 0; i < heroes.Count; i++)
            {
                var h = heroes[i];
                if (h == null) continue;
                if (h.PlayerIndex != localPlayer)
                {
                    bool isVis = IsPosVisibleFlat(h.GridPosition);
                    SetObjectRenderersEnabledCached(h.gameObject, isVis, force: false);
                }
            }
        }

        private void UpdateEntitiesVisibility(bool[] exploredFlat, int localPlayer, bool forceAll)
        {
            var reg = WorldEntityRegistry.GetOrCreateInstance();
            reg.EnsureSceneSyncedOnce();

            // Opponent heroes: ONLY visible in direct line-of-sight
            var heroes = reg.Heroes;
            for (int i = 0; i < heroes.Count; i++)
            {
                var h = heroes[i];
                if (h == null) continue;
                bool visible = h.PlayerIndex == localPlayer || IsPosVisibleFlat(h.GridPosition);
                SetObjectRenderersEnabledCached(h.gameObject, visible, forceAll);
            }

            var monsters = reg.Monsters;
            for (int i = 0; i < monsters.Count; i++)
            {
                var m = monsters[i];
                if (m != null) SetObjectRenderersEnabledCached(m.gameObject, IsPosExploredFlat(m.GridPosition, exploredFlat), forceAll);
            }

            var pickables = reg.Pickables;
            for (int i = 0; i < pickables.Count; i++)
            {
                var p = pickables[i];
                if (p != null) SetObjectRenderersEnabledCached(p.gameObject, IsPosExploredFlat(p.GridPosition, exploredFlat), forceAll);
            }

            var chests = reg.Chests;
            for (int i = 0; i < chests.Count; i++)
            {
                var c = chests[i];
                if (c != null) SetObjectRenderersEnabledCached(c.gameObject, IsPosExploredFlat(c.GridPosition, exploredFlat), forceAll);
            }

            var artifacts = reg.Artifacts;
            for (int i = 0; i < artifacts.Count; i++)
            {
                var a = artifacts[i];
                if (a != null) SetObjectRenderersEnabledCached(a.gameObject, IsPosExploredFlat(a.GridPosition, exploredFlat), forceAll);
            }

            var landmarks = reg.Landmarks;
            for (int i = 0; i < landmarks.Count; i++)
            {
                var lm = landmarks[i];
                if (lm != null) SetObjectRenderersEnabledCached(lm.gameObject, IsPosExploredFlat(lm.GridPosition, exploredFlat), forceAll);
            }

            var dwellings = reg.Dwellings;
            for (int i = 0; i < dwellings.Count; i++)
            {
                var d = dwellings[i];
                if (d != null) SetObjectRenderersEnabledCached(d.gameObject, IsPosExploredFlat(d.GridPosition, exploredFlat), forceAll);
            }

            var shrines = reg.Shrines;
            for (int i = 0; i < shrines.Count; i++)
            {
                var s = shrines[i];
                if (s != null) SetObjectRenderersEnabledCached(s.gameObject, IsPosExploredFlat(s.GridPosition, exploredFlat), forceAll);
            }

            var mines = reg.Mines;
            for (int i = 0; i < mines.Count; i++)
            {
                var m = mines[i];
                if (m != null) SetObjectRenderersEnabledCached(m.gameObject, IsPosExploredFlat(m.GridPosition, exploredFlat), forceAll);
            }

            var towns = reg.Towns;
            for (int i = 0; i < towns.Count; i++)
            {
                var t = towns[i];
                if (t != null)
                {
                    bool isDiscovered = (t.OwnerPlayerIndex == localPlayer) || IsTownFootprintExploredFlat(t, exploredFlat);
                    SetObjectRenderersEnabledCached(t.gameObject, isDiscovered, forceAll);
                }
            }
        }

        private bool IsTownFootprintExploredFlat(Towns.WorldTown town, bool[] exploredFlat)
        {
            if (town == null) return false;
            Vector2Int c = town.GridPosition;
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (IsPosExploredFlat(new Vector2Int(c.x + dx, c.y + dy), exploredFlat))
                    {
                        return true;
                    }
                }
            }
            return IsPosExploredFlat(town.EntrancePosition, exploredFlat);
        }

        private bool IsPosVisibleFlat(Vector2Int pos)
        {
            if (_visibleFlat == null || pos.x < 0 || pos.x >= _gridWidth || pos.y < 0 || pos.y >= _gridHeight) return false;
            return _visibleFlat[pos.y * _gridWidth + pos.x];
        }

        private bool IsPosExploredFlat(Vector2Int pos, bool[] exploredFlat)
        {
            if (exploredFlat == null || pos.x < 0 || pos.x >= _gridWidth || pos.y < 0 || pos.y >= _gridHeight) return false;
            return exploredFlat[pos.y * _gridWidth + pos.x];
        }

        private void SetObjectRenderersEnabledCached(GameObject obj, bool enabled, bool force)
        {
            if (obj == null) return;
            int id = obj.GetInstanceID();
            if (!force && _entityVisibilityCache.TryGetValue(id, out bool prev) && prev == enabled)
            {
                return;
            }
            _entityVisibilityCache[id] = enabled;

            var renderers = obj.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null) renderers[i].enabled = enabled;
            }
            var colliders = obj.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null) colliders[i].enabled = enabled;
            }
            var canvases = obj.GetComponentsInChildren<Canvas>(true);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] != null) canvases[i].enabled = enabled;
            }
        }

        /// <summary>
        /// Invalidates cached visibility state for an entity whose visual children were just built or rebuilt
        /// (e.g., WorldMonsterStack 3D creature visuals) and immediately applies current Fog of War visibility.
        /// </summary>
        public void RefreshEntityVisibility(GameObject obj, Vector2Int gridPos)
        {
            if (obj == null) return;
            _entityVisibilityCache.Remove(obj.GetInstanceID());

            if (!enableFogOfWar)
            {
                SetObjectRenderersEnabledCached(obj, true, force: true);
                return;
            }

            if (!_hasPerformedInitialRefresh) return;

            int localPlayer = GetLocalPlayerIndex();
            bool[] exploredFlat = GetExploredFlatGrid(localPlayer);
            bool visible = IsPosExploredFlat(gridPos, exploredFlat);
            SetObjectRenderersEnabledCached(obj, visible, force: true);
        }

        private void RevealAllMap()
        {
            if (_fogPlaneRenderer != null)
            {
                _fogPlaneRenderer.enabled = false;
            }

            var reg = WorldEntityRegistry.GetOrCreateInstance();
            reg.EnsureSceneSyncedOnce();

            for (int i = 0; i < reg.Heroes.Count; i++) if (reg.Heroes[i] != null) SetObjectRenderersEnabledCached(reg.Heroes[i].gameObject, true, force: true);
            for (int i = 0; i < reg.Monsters.Count; i++) if (reg.Monsters[i] != null) SetObjectRenderersEnabledCached(reg.Monsters[i].gameObject, true, force: true);
            for (int i = 0; i < reg.Pickables.Count; i++) if (reg.Pickables[i] != null) SetObjectRenderersEnabledCached(reg.Pickables[i].gameObject, true, force: true);
            for (int i = 0; i < reg.Chests.Count; i++) if (reg.Chests[i] != null) SetObjectRenderersEnabledCached(reg.Chests[i].gameObject, true, force: true);
            for (int i = 0; i < reg.Artifacts.Count; i++) if (reg.Artifacts[i] != null) SetObjectRenderersEnabledCached(reg.Artifacts[i].gameObject, true, force: true);
            for (int i = 0; i < reg.Landmarks.Count; i++) if (reg.Landmarks[i] != null) SetObjectRenderersEnabledCached(reg.Landmarks[i].gameObject, true, force: true);
            for (int i = 0; i < reg.Dwellings.Count; i++) if (reg.Dwellings[i] != null) SetObjectRenderersEnabledCached(reg.Dwellings[i].gameObject, true, force: true);
            for (int i = 0; i < reg.Shrines.Count; i++) if (reg.Shrines[i] != null) SetObjectRenderersEnabledCached(reg.Shrines[i].gameObject, true, force: true);
            for (int i = 0; i < reg.Mines.Count; i++) if (reg.Mines[i] != null) SetObjectRenderersEnabledCached(reg.Mines[i].gameObject, true, force: true);
            for (int i = 0; i < reg.Towns.Count; i++) if (reg.Towns[i] != null) SetObjectRenderersEnabledCached(reg.Towns[i].gameObject, true, force: true);

            WorldTerrainVisuals.Instance?.RevealAllObstacles();
            OnFogOfWarRefreshed?.Invoke();
        }

        #region Feathered Bilinear Fog Overlay (Dirty-Rect Partial Updates)
        private bool EnsureFogOverlay(WorldGridManager grid)
        {
            if (grid == null) return false;
            int w = grid.Width;
            int h = grid.Height;
            float tileSize = grid.TileSize;
            if (w <= 0 || h <= 0 || tileSize <= 0f) return false;

            if (_fogPlaneObj != null
                && _fogTexture != null
                && _fogMaterial != null
                && _fogTexGridWidth == w
                && _fogTexGridHeight == h
                && Mathf.Approximately(_fogPlaneTileSize, tileSize))
            {
                return false;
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

            for (int i = 0; i < _fogAlphaRaw.Length; i++)
            {
                _fogAlphaRaw[i] = 1.0f;
                _fogAlphaTemp[i] = 1.0f;
                _fogPixels[i] = new Color32(6, 6, 8, 255);
            }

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

            _fogMesh = new Mesh { name = "Mesh_WorldFogOfWar_Overlay" };
            _fogMesh.vertices = new Vector3[]
            {
                new Vector3(minX, FogPlaneWorldY, minZ),
                new Vector3(minX, FogPlaneWorldY, maxZ),
                new Vector3(maxX, FogPlaneWorldY, maxZ),
                new Vector3(maxX, FogPlaneWorldY, minZ)
            };
            _fogMesh.normals = new Vector3[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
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
            return true;
        }

        private void UpdateFogOverlayTextureRect(WorldGridManager grid, bool[] exploredFlat, int dirtyMinX, int dirtyMinY, int dirtyMaxX, int dirtyMaxY)
        {
            bool newlyAllocated = EnsureFogOverlay(grid);
            if (_fogTexture == null || _fogPixels == null || _fogPlaneRenderer == null) return;

            _fogPlaneRenderer.enabled = true;

            int texW = _fogTexture.width;
            int texH = _fogTexture.height;
            int padTexels = FogBorderPaddingTiles * FogTexelsPerTile;

            bool isFullUpdate = newlyAllocated ||
                                (dirtyMinX <= 0 && dirtyMinY <= 0 && dirtyMaxX >= _gridWidth - 1 && dirtyMaxY >= _gridHeight - 1);

            if (isFullUpdate)
            {
                dirtyMinX = 0;
                dirtyMinY = 0;
                dirtyMaxX = _gridWidth - 1;
                dirtyMaxY = _gridHeight - 1;
                for (int i = 0; i < _fogAlphaRaw.Length; i++) _fogAlphaRaw[i] = 1.0f;
            }
            else
            {
                dirtyMinX = Mathf.Clamp(dirtyMinX, 0, _gridWidth - 1);
                dirtyMinY = Mathf.Clamp(dirtyMinY, 0, _gridHeight - 1);
                dirtyMaxX = Mathf.Clamp(dirtyMaxX, 0, _gridWidth - 1);
                dirtyMaxY = Mathf.Clamp(dirtyMaxY, 0, _gridHeight - 1);
            }

            // Stamp dirty tile region into 2x2 sub-texels
            for (int y = dirtyMinY; y <= dirtyMaxY; y++)
            {
                int gridRow = y * _gridWidth;
                int baseTy = padTexels + y * FogTexelsPerTile;
                for (int x = dirtyMinX; x <= dirtyMaxX; x++)
                {
                    float alpha = (exploredFlat != null && exploredFlat[gridRow + x]) ? ExploredShroudAlpha : 1.0f;
                    int baseTx = padTexels + x * FogTexelsPerTile;
                    for (int oy = 0; oy < FogTexelsPerTile; oy++)
                    {
                        int rowOffset = (baseTy + oy) * texW + baseTx;
                        for (int ox = 0; ox < FogTexelsPerTile; ox++)
                        {
                            _fogAlphaRaw[rowOffset + ox] = alpha;
                        }
                    }
                }
            }

            // Separable 1-pass feather blur [0.25, 0.50, 0.25] ONLY across dirty texel rect (+2 texel blur halo)
            int txMin = isFullUpdate ? 0 : Mathf.Max(0, padTexels + dirtyMinX * FogTexelsPerTile - 2);
            int txMax = isFullUpdate ? texW - 1 : Mathf.Min(texW - 1, padTexels + (dirtyMaxX + 1) * FogTexelsPerTile + 1);
            int tyMin = isFullUpdate ? 0 : Mathf.Max(0, padTexels + dirtyMinY * FogTexelsPerTile - 2);
            int tyMax = isFullUpdate ? texH - 1 : Mathf.Min(texH - 1, padTexels + (dirtyMaxY + 1) * FogTexelsPerTile + 1);

            int hTyMin = Mathf.Max(0, tyMin - 1);
            int hTyMax = Mathf.Min(texH - 1, tyMax + 1);

            for (int ty = hTyMin; ty <= hTyMax; ty++)
            {
                int row = ty * texW;
                for (int tx = txMin; tx <= txMax; tx++)
                {
                    if (tx == 0 || tx == texW - 1)
                    {
                        _fogAlphaTemp[row + tx] = 1.0f;
                    }
                    else
                    {
                        _fogAlphaTemp[row + tx] =
                            _fogAlphaRaw[row + tx - 1] * 0.25f +
                            _fogAlphaRaw[row + tx] * 0.50f +
                            _fogAlphaRaw[row + tx + 1] * 0.25f;
                    }
                }
            }

            const byte fogR = 6;
            const byte fogG = 6;
            const byte fogB = 8;

            if (isFullUpdate)
            {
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
            else
            {
                int blockW = txMax - txMin + 1;
                int blockH = tyMax - tyMin + 1;
                int blockLen = blockW * blockH;
                if (_fogDirtyBlockScratch == null || _fogDirtyBlockScratch.Length != blockLen)
                {
                    _fogDirtyBlockScratch = new Color32[blockLen];
                }

                for (int by = 0; by < blockH; by++)
                {
                    int ty = tyMin + by;
                    int row = ty * texW;
                    int outRow = by * blockW;
                    bool isOuterY = ty == 0 || ty == texH - 1;
                    for (int bx = 0; bx < blockW; bx++)
                    {
                        int tx = txMin + bx;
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

                        if (tx < padTexels - 1 || tx >= texW - padTexels + 1 || ty < padTexels - 1 || ty >= texH - padTexels + 1)
                        {
                            smoothedAlpha = 1.0f;
                        }

                        byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(smoothedAlpha * 255f), 0, 255);
                        Color32 pxCol = new Color32(fogR, fogG, fogB, a);
                        _fogPixels[row + tx] = pxCol;
                        _fogDirtyBlockScratch[outRow + bx] = pxCol;
                    }
                }

                _fogTexture.SetPixels32(txMin, tyMin, blockW, blockH, _fogDirtyBlockScratch);
                _fogTexture.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            }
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
            _fogDirtyBlockScratch = null;
        }
        #endregion

        public string GetExploredString(int playerIndex)
        {
            bool[] flat = GetExploredFlatGrid(playerIndex);
            if (flat == null || _gridWidth <= 0 || _gridHeight <= 0) return "";
            return WorldMapBlueprint.EncodeFogExplored(flat, _gridWidth, _gridHeight);
        }

        public void LoadExploredString(int playerIndex, string data)
        {
            if (string.IsNullOrEmpty(data)) return;
            InitializeFogData();
            bool[,] grid2D = GetExploredGrid(playerIndex);
            bool[] flat = GetExploredFlatGrid(playerIndex);
            if (grid2D == null || flat == null) return;

            WorldMapBlueprint.DecodeFogExplored(data, grid2D, flat, _gridWidth, _gridHeight);
            SyncExploredToGameData();
            RefreshFogOfWar();
        }
    }
}
