using System.Collections.Generic;
using UnityEngine;

namespace HommClone.World
{
    /// <summary>
    /// Manages data-only grid storage, spatial tile lookup, and 8-way admissible A* pathfinding
    /// for World Map exploration and Movement Point navigation.
    /// </summary>
    public class WorldGridManager : MonoBehaviour
    {
        public const float MinTerrainMovementCost = 0.75f;
        public const float DiagonalCostMultiplier = 1.41421356f;

        [Header("World Grid Configuration")]
        [SerializeField] private int width = 25;
        [SerializeField] private int height = 25;
        [SerializeField] private float tileSize = 1.2f;

        [Header("Tile Prefab / Base Mesh")]
        [SerializeField] private GameObject tilePrefab;

        private Dictionary<Vector2Int, WorldTile> _grid = new Dictionary<Vector2Int, WorldTile>();

        // Flat 1D data-only tile arrays and reusable generation-stamped A* buffers (sized to width * height)
        private WorldTile[] _flatTiles;
        private WorldTileType[] _tileTypes;
        private WorldObjectType[] _objectTypes;
        private byte[] _zoneIds;

        private float[] _gCost;
        private float[] _fCost;
        private float[] _hCost;
        private int[] _parent;
        private int[] _openStamp;
        private int[] _closedStamp;
        private int[] _heapPos;
        private int[] _heap;
        private int _heapCount;
        private int _currentStamp;
        private int _cachedGridWidth = -1;
        private int _cachedGridHeight = -1;

        // 0..3: cardinal (N, E, S, W); 4..7: diagonal (NE, SE, SW, NW)
        private static readonly int[] NeighborDx = { 0, 1, 0, -1, 1, 1, -1, -1 };
        private static readonly int[] NeighborDy = { 1, 0, -1, 0, 1, -1, -1, 1 };

#if UNITY_EDITOR
        private bool _logPathfindingTiming = false;

        [ContextMenu("Toggle A* Timing Log")]
        private void TogglePathfindingTimingLog()
        {
            _logPathfindingTiming = !_logPathfindingTiming;
            Debug.Log($"[WorldGridManager] A* Timing Log: {(_logPathfindingTiming ? "ENABLED" : "DISABLED")}");
        }
#endif

        public int Width => width;
        public int Height => height;
        public float TileSize => tileSize;
        public bool HasDataGrid => _tileTypes != null && _cachedGridWidth == width && _cachedGridHeight == height && _tileTypes.Length == width * height;

        private void Awake()
        {
            InitializeGrid();
        }

        public void InitializeGrid()
        {
            _grid.Clear();

            // Cleanly discard any pre-baked legacy WorldTile_* children from WorldMapScene.unity once at runtime
            // without modifying the .unity scene asset.
            DestroyLegacyTileChildren();

            EnsurePathfindingBuffers(clearFlatTiles: true);

            if (!HasDataGrid) return;

            for (int y = 0; y < height; y++)
            {
                int rowOffset = y * width;
                for (int x = 0; x < width; x++)
                {
                    _tileTypes[rowOffset + x] = DetermineTerrainType(x, y);
                    _objectTypes[rowOffset + x] = WorldObjectType.None;
                    _zoneIds[rowOffset + x] = 0;
                }
            }
        }

        /// <summary>
        /// Loads a flat row-major WorldTileType[] terrain grid (and optional zone IDs) directly into memory
        /// without instantiating per-tile GameObjects or Colliders.
        /// </summary>
        public void LoadGridData(int newWidth, int newHeight, WorldTileType[] tileTypes, byte[] zoneIds = null)
        {
            if (newWidth <= 0 || newHeight <= 0) return;

            DestroyLegacyTileChildren();
            _grid.Clear();

            width = newWidth;
            height = newHeight;
            EnsurePathfindingBuffers(clearFlatTiles: true);

            int total = width * height;
            if (tileTypes != null && tileTypes.Length >= total)
            {
                System.Array.Copy(tileTypes, 0, _tileTypes, 0, total);
            }
            else
            {
                for (int i = 0; i < total; i++)
                {
                    _tileTypes[i] = WorldTileType.Grass;
                }
            }

            System.Array.Clear(_objectTypes, 0, total);

            if (zoneIds != null && zoneIds.Length >= total)
            {
                System.Array.Copy(zoneIds, 0, _zoneIds, 0, total);
            }
            else
            {
                System.Array.Clear(_zoneIds, 0, total);
            }
        }

        [ContextMenu("Generate World Map Grid")]
        public void GenerateWorldGrid()
        {
            ClearWorldGrid();
            EnsurePathfindingBuffers(clearFlatTiles: true);

            for (int y = 0; y < height; y++)
            {
                int rowOffset = y * width;
                for (int x = 0; x < width; x++)
                {
                    _tileTypes[rowOffset + x] = DetermineTerrainType(x, y);
                    _objectTypes[rowOffset + x] = WorldObjectType.None;
                    _zoneIds[rowOffset + x] = 0;
                }
            }

            Debug.Log($"[WorldGridManager] Generated data-only World Map Grid ({width}x{height}, {width * height} tiles).");
        }

        [ContextMenu("Clear World Map Grid")]
        public void ClearWorldGrid()
        {
            WorldTerrainVisuals.Instance?.CleanupRuntimeVisuals();
            _grid.Clear();
            if (_flatTiles != null) System.Array.Clear(_flatTiles, 0, _flatTiles.Length);
            if (_tileTypes != null) System.Array.Clear(_tileTypes, 0, _tileTypes.Length);
            if (_objectTypes != null) System.Array.Clear(_objectTypes, 0, _objectTypes.Length);
            if (_zoneIds != null) System.Array.Clear(_zoneIds, 0, _zoneIds.Length);
            DestroyLegacyTileChildren();
        }

        private void DestroyLegacyTileChildren()
        {
            if (transform.childCount == 0) return;

            List<GameObject> children = new List<GameObject>(transform.childCount);
            foreach (Transform child in transform)
            {
                if (child != null) children.Add(child.gameObject);
            }

            for (int i = 0; i < children.Count; i++)
            {
                GameObject child = children[i];
                if (child == null) continue;
                child.SetActive(false);
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }

        private WorldTileType DetermineTerrainType(int x, int y)
        {
            if (x == 0 || y == 0 || x == width - 1 || y == height - 1)
            {
                return WorldTileType.Mountain;
            }

            float noise = Mathf.PerlinNoise(x * 0.15f + 1.2f, y * 0.15f + 3.4f);
            if (noise < 0.25f) return WorldTileType.Water;
            if (noise > 0.72f) return WorldTileType.Mountain;

            if (y == 5 && x > 2 && x < width - 3) return WorldTileType.Road;

            return (noise > 0.5f) ? WorldTileType.Dirt : WorldTileType.Grass;
        }

        public Vector3 GridToWorldPosition(Vector2Int gridPos)
        {
            return new Vector3(gridPos.x * tileSize, 0f, gridPos.y * tileSize);
        }

        public Vector3 GetTileWorldPosition(Vector2Int gridPos) => GridToWorldPosition(gridPos);

        public Vector2Int WorldToGridPosition(Vector3 worldPos)
        {
            int x = Mathf.RoundToInt(worldPos.x / tileSize);
            int y = Mathf.RoundToInt(worldPos.z / tileSize);
            return new Vector2Int(x, y);
        }

        public bool IsValidGridPosition(Vector2Int gridPos)
        {
            return gridPos.x >= 0 && gridPos.x < width && gridPos.y >= 0 && gridPos.y < height;
        }

        public bool IsValidGridPosition(int x, int y)
        {
            return x >= 0 && x < width && y >= 0 && y < height;
        }

        public WorldTileType GetTileType(int x, int y)
        {
            if (_tileTypes != null && _cachedGridWidth == width && _cachedGridHeight == height &&
                x >= 0 && x < width && y >= 0 && y < height)
            {
                return _tileTypes[y * width + x];
            }
            WorldTile legacy = GetTileAt(new Vector2Int(x, y));
            return legacy != null ? legacy.TileType : WorldTileType.Mountain;
        }

        public WorldTileType GetTileType(Vector2Int pos) => GetTileType(pos.x, pos.y);

        public WorldTileType[] GetTileTypesArray() => _tileTypes;

        public byte GetZoneId(int x, int y)
        {
            if (_zoneIds != null && _cachedGridWidth == width && _cachedGridHeight == height &&
                x >= 0 && x < width && y >= 0 && y < height)
            {
                return _zoneIds[y * width + x];
            }
            return 0;
        }

        public WorldObjectType GetObjectType(int x, int y)
        {
            if (_objectTypes != null && _cachedGridWidth == width && _cachedGridHeight == height &&
                x >= 0 && x < width && y >= 0 && y < height)
            {
                return _objectTypes[y * width + x];
            }
            return WorldObjectType.None;
        }

        public void SetObjectType(Vector2Int pos, WorldObjectType objType)
        {
            if (_objectTypes != null && _cachedGridWidth == width && _cachedGridHeight == height &&
                pos.x >= 0 && pos.x < width && pos.y >= 0 && pos.y < height)
            {
                _objectTypes[pos.y * width + pos.x] = objType;
            }
        }

        public static bool IsTerrainPassable(WorldTileType tileType)
        {
            return tileType != WorldTileType.Water && tileType != WorldTileType.Mountain;
        }

        public bool IsPassable(int x, int y)
        {
            if (x < 0 || x >= width || y < 0 || y >= height) return false;
            return IsTerrainPassable(GetTileType(x, y));
        }

        public bool IsPassable(Vector2Int pos) => IsPassable(pos.x, pos.y);

        public static float GetBaseTerrainCost(WorldTileType tileType)
        {
            switch (tileType)
            {
                case WorldTileType.Road: return 0.75f;
                case WorldTileType.Grass: return 1.0f;
                case WorldTileType.Dirt: return 1.25f;
                case WorldTileType.Water: return 999f;
                case WorldTileType.Mountain: return 999f;
                default: return 1.0f;
            }
        }

        public float GetMovementCost(int x, int y) => GetBaseTerrainCost(GetTileType(x, y));

        public float GetMovementCost(Vector2Int pos) => GetBaseTerrainCost(GetTileType(pos.x, pos.y));

        /// <summary>
        /// Single source of truth for step Movement Point cost across A*, path preview,
        /// executable move truncation, and WorldHero movement execution.
        /// </summary>
        public static float GetStepMovementCost(HeroData heroData, WorldTileType tileType, bool isDiagonal)
        {
            float baseCost = GetBaseTerrainCost(tileType);
            if (heroData != null && baseCost > 1.0f && baseCost < 500f)
            {
                float discount = Mathf.Clamp01(heroData.GetPathfindingDiscount());
                baseCost = 1.0f + (baseCost - 1.0f) * (1.0f - discount);
            }
            return isDiagonal ? (baseCost * DiagonalCostMultiplier) : baseCost;
        }

        public static bool IsStepDiagonal(Vector2Int from, Vector2Int to)
        {
            return from.x != to.x && from.y != to.y;
        }

        public WorldTile GetTileAt(Vector2Int gridPos)
        {
            if (_flatTiles != null && _cachedGridWidth == width && _cachedGridHeight == height &&
                gridPos.x >= 0 && gridPos.x < width && gridPos.y >= 0 && gridPos.y < height)
            {
                return _flatTiles[gridPos.y * width + gridPos.x];
            }
            if (_grid.TryGetValue(gridPos, out WorldTile tile))
            {
                return tile;
            }
            return null;
        }

        private void EnsurePathfindingBuffers(bool clearFlatTiles = false)
        {
            int totalTiles = width * height;
            if (totalTiles <= 0) return;

            bool resized = _flatTiles == null || _flatTiles.Length != totalTiles ||
                           _tileTypes == null || _tileTypes.Length != totalTiles ||
                           _cachedGridWidth != width || _cachedGridHeight != height;

            if (resized)
            {
                _flatTiles = new WorldTile[totalTiles];
                _tileTypes = new WorldTileType[totalTiles];
                _objectTypes = new WorldObjectType[totalTiles];
                _zoneIds = new byte[totalTiles];

                _gCost = new float[totalTiles];
                _fCost = new float[totalTiles];
                _hCost = new float[totalTiles];
                _parent = new int[totalTiles];
                _openStamp = new int[totalTiles];
                _closedStamp = new int[totalTiles];
                _heapPos = new int[totalTiles];
                _heap = new int[totalTiles];
                _currentStamp = 0;
                _heapCount = 0;
                _cachedGridWidth = width;
                _cachedGridHeight = height;

                if (!clearFlatTiles && _grid.Count > 0)
                {
                    foreach (var kvp in _grid)
                    {
                        Vector2Int pos = kvp.Key;
                        if (pos.x >= 0 && pos.x < width && pos.y >= 0 && pos.y < height)
                        {
                            int idx = pos.y * width + pos.x;
                            _flatTiles[idx] = kvp.Value;
                            if (kvp.Value != null) _tileTypes[idx] = kvp.Value.TileType;
                        }
                    }
                }
            }
            else if (clearFlatTiles)
            {
                System.Array.Clear(_flatTiles, 0, totalTiles);
            }
        }

        private int NextPathStamp()
        {
            if (_currentStamp == int.MaxValue)
            {
                System.Array.Clear(_openStamp, 0, _openStamp.Length);
                System.Array.Clear(_closedStamp, 0, _closedStamp.Length);
                _currentStamp = 1;
            }
            else
            {
                _currentStamp++;
            }
            return _currentStamp;
        }

        /// <summary>
        /// Admissible 8-way octile heuristic weighted by MinTerrainMovementCost (Road = 0.75f)
        /// so A* never overestimates along road networks and always finds optimal paths.
        /// </summary>
        private static float ComputeHeuristic(int ax, int ay, int bx, int by)
        {
            int dx = ax >= bx ? (ax - bx) : (bx - ax);
            int dy = ay >= by ? (ay - by) : (by - ay);
            int diag = dx < dy ? dx : dy;
            int straight = dx + dy - (diag << 1);
            return (straight + diag * DiagonalCostMultiplier) * MinTerrainMovementCost;
        }

        private void HeapPush(int tileIndex)
        {
            int pos = _heapCount++;
            _heap[pos] = tileIndex;
            _heapPos[tileIndex] = pos;
            SiftUp(pos);
        }

        private int HeapPop()
        {
            int root = _heap[0];
            _heapPos[root] = -1;
            _heapCount--;
            if (_heapCount > 0)
            {
                int last = _heap[_heapCount];
                _heap[0] = last;
                _heapPos[last] = 0;
                SiftDown(0);
            }
            return root;
        }

        private void HeapDecreaseKey(int tileIndex)
        {
            int pos = _heapPos[tileIndex];
            if (pos > 0)
            {
                SiftUp(pos);
            }
        }

        private void SiftUp(int pos)
        {
            int tileIndex = _heap[pos];
            float f = _fCost[tileIndex];
            float h = _hCost[tileIndex];

            while (pos > 0)
            {
                int parentPos = (pos - 1) >> 1;
                int parentTile = _heap[parentPos];
                float pf = _fCost[parentTile];
                if (f < pf || (f == pf && h < _hCost[parentTile]))
                {
                    _heap[pos] = parentTile;
                    _heapPos[parentTile] = pos;
                    pos = parentPos;
                }
                else
                {
                    break;
                }
            }

            _heap[pos] = tileIndex;
            _heapPos[tileIndex] = pos;
        }

        private void SiftDown(int pos)
        {
            int tileIndex = _heap[pos];
            float f = _fCost[tileIndex];
            float h = _hCost[tileIndex];
            int half = _heapCount >> 1;

            while (pos < half)
            {
                int left = (pos << 1) + 1;
                int bestChild = left;
                int bestTile = _heap[left];
                float bestF = _fCost[bestTile];
                float bestH = _hCost[bestTile];

                int right = left + 1;
                if (right < _heapCount)
                {
                    int rightTile = _heap[right];
                    float rightF = _fCost[rightTile];
                    float rightH = _hCost[rightTile];
                    if (rightF < bestF || (rightF == bestF && rightH < bestH))
                    {
                        bestChild = right;
                        bestTile = rightTile;
                        bestF = rightF;
                        bestH = rightH;
                    }
                }

                if (bestF < f || (bestF == f && bestH < h))
                {
                    _heap[pos] = bestTile;
                    _heapPos[bestTile] = pos;
                    pos = bestChild;
                }
                else
                {
                    break;
                }
            }

            _heap[pos] = tileIndex;
            _heapPos[tileIndex] = pos;
        }

        #region 8-Way Admissible A* Pathfinding for Movement Points
        public class PathNode
        {
            public Vector2Int pos;
            public float gCost;
            public float hCost;
            public PathNode parent;
            public float FCost => gCost + hCost;

            public PathNode(Vector2Int pos, float gCost, float hCost, PathNode parent)
            {
                this.pos = pos;
                this.gCost = gCost;
                this.hCost = hCost;
                this.parent = parent;
            }
        }

        public List<Vector2Int> FindPath(Vector2Int start, Vector2Int target, bool blockUnexploredFog = false)
        {
            List<Vector2Int> path = new List<Vector2Int>();
            if (width <= 0 || height <= 0) return path;

            EnsurePathfindingBuffers();

            if (!IsValidGridPosition(start) || !IsValidGridPosition(target)) return path;

            int gridWidth = width;
            int gridHeight = height;
            int targetX = target.x;
            int targetY = target.y;
            int targetIndex = targetY * gridWidth + targetX;

            if (!IsTerrainPassable(_tileTypes[targetIndex])) return path;

            WorldFogOfWarManager fogManager = blockUnexploredFog ? WorldFogOfWarManager.Instance : null;
            bool[] exploredFogFlat = (fogManager != null && fogManager.EnableFogOfWar)
                ? fogManager.GetActiveExploredFlatGrid(gridWidth, gridHeight)
                : null;
            bool enforceFog = blockUnexploredFog && fogManager != null && fogManager.EnableFogOfWar && exploredFogFlat != null;

            if (enforceFog && !exploredFogFlat[targetIndex]) return path;

            int startIndex = start.y * gridWidth + start.x;
            if (startIndex == targetIndex)
            {
                path.Add(start);
                return path;
            }

#if UNITY_EDITOR
            long startTicks = _logPathfindingTiming ? System.Diagnostics.Stopwatch.GetTimestamp() : 0L;
            int expandedNodes = 0;
#endif

            int stamp = NextPathStamp();
            _heapCount = 0;

            var gdm = GameDataManager.Instance;
            if (gdm == null) gdm = GameDataManager.GetOrCreateInstance();
            HeroData activeHeroData = gdm != null ? gdm.GetActiveHero() : null;

            WorldMapManager mapManager = WorldMapManager.Instance;
            if (mapManager == null) mapManager = FindFirstObjectByType<WorldMapManager>();
            bool hasEncounterLookup = mapManager != null && mapManager.PrepareEncounterLookup(gridWidth, gridHeight);

            // Solid world objects (3x3 towns, mines, shrines, dwellings, landmarks, pickups, chests, artifacts, monsters, enemy heroes)
            // are strictly non-traversable; callers resolve a walkable stop-in-front tile before pathing.
            if (hasEncounterLookup && mapManager.IsSolidObjectTileFast(targetIndex))
            {
                return path;
            }

            float startH = ComputeHeuristic(start.x, start.y, targetX, targetY);
            _gCost[startIndex] = 0f;
            _hCost[startIndex] = startH;
            _fCost[startIndex] = startH;
            _parent[startIndex] = -1;
            _openStamp[startIndex] = stamp;
            HeapPush(startIndex);

            while (_heapCount > 0)
            {
                int currentIndex = HeapPop();
#if UNITY_EDITOR
                expandedNodes++;
#endif

                if (currentIndex == targetIndex)
                {
                    int pathLength = 0;
                    int trace = currentIndex;
                    while (trace != -1)
                    {
                        pathLength++;
                        trace = _parent[trace];
                    }

                    path = new List<Vector2Int>(pathLength);
                    trace = currentIndex;
                    while (trace != -1)
                    {
                        int ty = trace / gridWidth;
                        int tx = trace - ty * gridWidth;
                        path.Add(new Vector2Int(tx, ty));
                        trace = _parent[trace];
                    }
                    path.Reverse();

#if UNITY_EDITOR
                    if (_logPathfindingTiming)
                    {
                        double elapsedMs = (System.Diagnostics.Stopwatch.GetTimestamp() - startTicks) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                        Debug.Log($"[WorldGridManager] A* {start}->{target}: {elapsedMs:F4} ms | expanded={expandedNodes} | steps={path.Count}");
                    }
#endif
                    return path;
                }

                _closedStamp[currentIndex] = stamp;

                int cy = currentIndex / gridWidth;
                int cx = currentIndex - cy * gridWidth;
                float currentG = _gCost[currentIndex];

                for (int d = 0; d < 8; d++)
                {
                    int nx = cx + NeighborDx[d];
                    int ny = cy + NeighborDy[d];
                    if (nx < 0 || nx >= gridWidth || ny < 0 || ny >= gridHeight) continue;

                    int neighborIndex = ny * gridWidth + nx;
                    if (_closedStamp[neighborIndex] == stamp) continue;
                    if (enforceFog && !exploredFogFlat[neighborIndex]) continue;

                    WorldTileType nType = _tileTypes[neighborIndex];
                    if (!IsTerrainPassable(nType)) continue;

                    // Solid world object collision: never route through towns, mines, shrines, monsters, pickups, or enemy heroes
                    if (hasEncounterLookup && mapManager.IsSolidObjectTileFast(neighborIndex))
                    {
                        continue;
                    }

                    bool isDiagonal = d >= 4;
                    if (isDiagonal)
                    {
                        // Strict no-corner-cutting on BOTH impassable terrain AND solid/blocking objects (and unexplored fog)
                        int adjA = cy * gridWidth + nx;
                        int adjB = ny * gridWidth + cx;

                        if (!IsTerrainPassable(_tileTypes[adjA]) || !IsTerrainPassable(_tileTypes[adjB]))
                        {
                            continue;
                        }
                        if (enforceFog && (!exploredFogFlat[adjA] || !exploredFogFlat[adjB]))
                        {
                            continue;
                        }
                        if (hasEncounterLookup &&
                            (mapManager.IsDiagonalBlockerFast(adjA) || mapManager.IsDiagonalBlockerFast(adjB)))
                        {
                            continue;
                        }
                    }

                    float stepCost = GetStepMovementCost(activeHeroData, nType, isDiagonal);

                    // Add high movement penalty for battle encounter tiles unless it is the final target destination
                    if (neighborIndex != targetIndex && hasEncounterLookup && mapManager.IsEncounterTileFast(neighborIndex))
                    {
                        stepCost += 50f;
                    }

                    float newGCost = currentG + stepCost;

                    if (_openStamp[neighborIndex] != stamp)
                    {
                        float h = ComputeHeuristic(nx, ny, targetX, targetY);
                        _gCost[neighborIndex] = newGCost;
                        _hCost[neighborIndex] = h;
                        _fCost[neighborIndex] = newGCost + h;
                        _parent[neighborIndex] = currentIndex;
                        _openStamp[neighborIndex] = stamp;
                        HeapPush(neighborIndex);
                    }
                    else if (newGCost < _gCost[neighborIndex])
                    {
                        _gCost[neighborIndex] = newGCost;
                        _fCost[neighborIndex] = newGCost + _hCost[neighborIndex];
                        _parent[neighborIndex] = currentIndex;
                        HeapDecreaseKey(neighborIndex);
                    }
                }
            }

#if UNITY_EDITOR
            if (_logPathfindingTiming)
            {
                double elapsedMs = (System.Diagnostics.Stopwatch.GetTimestamp() - startTicks) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                Debug.Log($"[WorldGridManager] A* {start}->{target} (unreachable): {elapsedMs:F4} ms | expanded={expandedNodes}");
            }
#endif
            return path;
        }

        public List<Vector2Int> GetNeighbors(Vector2Int pos)
        {
            List<Vector2Int> neighbors = new List<Vector2Int>(8);
            for (int d = 0; d < 8; d++)
            {
                int nx = pos.x + NeighborDx[d];
                int ny = pos.y + NeighborDy[d];
                if (nx >= 0 && nx < width && ny >= 0 && ny < height)
                {
                    neighbors.Add(new Vector2Int(nx, ny));
                }
            }
            return neighbors;
        }

        public float CalculatePathMovementCost(List<Vector2Int> path)
        {
            var gdm = GameDataManager.Instance;
            HeroData heroData = gdm != null ? gdm.GetActiveHero() : null;
            return CalculatePathMovementCost(path, heroData);
        }

        public float CalculatePathMovementCost(List<Vector2Int> path, HeroData heroData)
        {
            if (path == null || path.Count <= 1) return 0f;
            float totalCost = 0f;
            for (int i = 1; i < path.Count; i++)
            {
                Vector2Int prev = path[i - 1];
                Vector2Int cur = path[i];
                if (!IsValidGridPosition(cur)) continue;
                bool isDiag = IsStepDiagonal(prev, cur);
                totalCost += GetStepMovementCost(heroData, GetTileType(cur), isDiag);
            }
            return totalCost;
        }
        #endregion
    }
}
