using System.Collections.Generic;
using UnityEngine;

namespace HommClone.World
{
    /// <summary>
    /// Manages grid generation, spatial tile lookup, and A* pathfinding
    /// for World Map exploration and Movement Point navigation.
    /// </summary>
    public class WorldGridManager : MonoBehaviour
    {
        [Header("World Grid Configuration")]
        [SerializeField] private int width = 25;
        [SerializeField] private int height = 25;
        [SerializeField] private float tileSize = 1.2f;

        [Header("Tile Prefab / Base Mesh")]
        [SerializeField] private GameObject tilePrefab;

        private Dictionary<Vector2Int, WorldTile> _grid = new Dictionary<Vector2Int, WorldTile>();

        // Flat 1D tile cache and reusable generation-stamped A* buffers (sized to width * height)
        private WorldTile[] _flatTiles;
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

        private static readonly int[] NeighborDx = { 0, 1, 0, -1 };
        private static readonly int[] NeighborDy = { 1, 0, -1, 0 };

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

        private void Awake()
        {
            InitializeGrid();
        }

        public void InitializeGrid()
        {
            _grid.Clear();
            EnsurePathfindingBuffers(clearFlatTiles: true);
            WorldTile[] childTiles = GetComponentsInChildren<WorldTile>();

            if (childTiles.Length > 0)
            {
                foreach (WorldTile tile in childTiles)
                {
                    Vector2Int pos = tile.GridPosition;
                    _grid[pos] = tile;
                    SetFlatTile(pos, tile);
                    tile.Initialize(pos, tile.TileType);
                }
                Debug.Log($"[WorldGridManager] Cached {childTiles.Length} existing World Tiles from scene.");
            }
            else
            {
                GenerateWorldGrid();
            }
        }

        [ContextMenu("Generate World Map Grid")]
        public void GenerateWorldGrid()
        {
            ClearWorldGrid();
            EnsurePathfindingBuffers(clearFlatTiles: true);

            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    Vector2Int pos = new Vector2Int(x, y);
                    Vector3 worldPos = GridToWorldPosition(pos);

                    GameObject tileObj;
                    if (tilePrefab != null)
                    {
                        tileObj = Instantiate(tilePrefab, worldPos, Quaternion.identity, transform);
                    }
                    else
                    {
                        tileObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        tileObj.transform.position = worldPos;
                        tileObj.transform.localScale = new Vector3(tileSize, 0.2f, tileSize);
                        tileObj.transform.SetParent(transform);

                        // Use URP or Standard shader fallback to prevent magenta error material
                        Renderer r = tileObj.GetComponent<Renderer>();
                        if (r != null)
                        {
                            MaterialUtils.SetRendererColor(r, Color.white);
                        }
                    }

                    tileObj.name = $"WorldTile_{x}_{y}";
                    WorldTile wTile = tileObj.GetComponent<WorldTile>();
                    if (wTile == null) wTile = tileObj.AddComponent<WorldTile>();

                    WorldTileType terrainType = DetermineTerrainType(x, y);
                    wTile.Initialize(pos, terrainType);

                    _grid[pos] = wTile;
                    SetFlatTile(pos, wTile);
                }
            }

            Debug.Log($"[WorldGridManager] Generated World Map Grid ({width}x{height}) with {width * height} tiles.");
        }

        [ContextMenu("Clear World Map Grid")]
        public void ClearWorldGrid()
        {
            WorldTerrainVisuals.Instance?.CleanupRuntimeVisuals();
            _grid.Clear();
            if (_flatTiles != null)
            {
                System.Array.Clear(_flatTiles, 0, _flatTiles.Length);
            }
            List<GameObject> children = new List<GameObject>();
            foreach (Transform child in transform)
            {
                children.Add(child.gameObject);
            }

            foreach (GameObject child in children)
            {
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }

        private WorldTileType DetermineTerrainType(int x, int y)
        {
            // Map boundaries as mountains/water
            if (x == 0 || y == 0 || x == width - 1 || y == height - 1)
            {
                return (x + y) % 2 == 0 ? WorldTileType.Mountain : WorldTileType.Water;
            }

            // Perlin noise terrain distribution
            float noise = Mathf.PerlinNoise(x * 0.15f + 1.2f, y * 0.15f + 3.4f);
            if (noise < 0.25f) return WorldTileType.Water;
            if (noise > 0.72f) return WorldTileType.Mountain;

            // Road sample strip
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

        private void SetFlatTile(Vector2Int pos, WorldTile tile)
        {
            if (_flatTiles != null && _cachedGridWidth == width && _cachedGridHeight == height &&
                pos.x >= 0 && pos.x < width && pos.y >= 0 && pos.y < height)
            {
                _flatTiles[pos.y * width + pos.x] = tile;
            }
        }

        private void EnsurePathfindingBuffers(bool clearFlatTiles = false)
        {
            int totalTiles = width * height;
            if (totalTiles <= 0) return;

            bool resized = _flatTiles == null || _flatTiles.Length != totalTiles ||
                           _cachedGridWidth != width || _cachedGridHeight != height;

            if (resized)
            {
                _flatTiles = new WorldTile[totalTiles];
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
                            _flatTiles[pos.y * width + pos.x] = kvp.Value;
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

        private static float ComputeHeuristic(int ax, int ay, int bx, int by)
        {
            float dx = ax - bx;
            float dy = ay - by;
            return (float)System.Math.Sqrt(dx * dx + dy * dy);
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

        #region A* Pathfinding for Movement Points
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

            WorldTile targetTile = _flatTiles[targetIndex];
            if (targetTile == null || !targetTile.IsPassable) return path;

            // Resolve flat O(1) fog lookup once before the A* hot loop (fails open cleanly if fog is disabled or uninitialized)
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

            // Cache hero pathfinding discount once before the A* loop
            var gdm = GameDataManager.Instance ?? GameDataManager.GetOrCreateInstance();
            var activeHeroData = gdm != null ? gdm.GetActiveHero() : null;
            bool hasHeroDiscount = activeHeroData != null;
            float discountMultiplier = hasHeroDiscount ? (1.0f - activeHeroData.GetPathfindingDiscount()) : 1.0f;

            // Prepare frame-scoped O(1) encounter lookup once before the A* loop
            WorldMapManager mapManager = WorldMapManager.Instance ?? FindFirstObjectByType<WorldMapManager>();
            bool hasEncounterLookup = mapManager != null && mapManager.PrepareEncounterLookup(gridWidth, gridHeight);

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

                for (int d = 0; d < 4; d++)
                {
                    int nx = cx + NeighborDx[d];
                    int ny = cy + NeighborDy[d];
                    if (nx < 0 || nx >= gridWidth || ny < 0 || ny >= gridHeight) continue;

                    int neighborIndex = ny * gridWidth + nx;
                    if (_closedStamp[neighborIndex] == stamp) continue;
                    if (enforceFog && !exploredFogFlat[neighborIndex]) continue;

                    WorldTile nTile = _flatTiles[neighborIndex];
                    if (nTile == null || !nTile.IsPassable) continue;

                    float baseCost = nTile.MovementCost;
                    float stepCost = (hasHeroDiscount && baseCost > 1.0f)
                        ? 1.0f + (baseCost - 1.0f) * discountMultiplier
                        : baseCost;

                    // Add high movement penalty for battle encounter tiles unless it is the final target destination
                    if (neighborIndex != targetIndex && hasEncounterLookup && mapManager.IsEncounterTileFast(neighborIndex))
                    {
                        stepCost += 50f; // High penalty to force A* to find safe detours around monsters/battles!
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
            List<Vector2Int> neighbors = new List<Vector2Int>(4);
            for (int d = 0; d < 4; d++)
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
            if (path == null || path.Count <= 1) return 0f;
            float totalCost = 0f;
            for (int i = 1; i < path.Count; i++)
            {
                WorldTile tile = GetTileAt(path[i]);
                if (tile != null) totalCost += tile.MovementCost;
            }
            return totalCost;
        }
        #endregion
    }
}
