using System.Collections.Generic;
using UnityEngine;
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
        private int _gridWidth = 25;
        private int _gridHeight = 25;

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

            if (_p1Explored == null || _p1Explored.GetLength(0) != _gridWidth || _p1Explored.GetLength(1) != _gridHeight)
            {
                _p1Explored = new bool[_gridWidth, _gridHeight];
                allocated = true;
            }

            if (_p2Explored == null || _p2Explored.GetLength(0) != _gridWidth || _p2Explored.GetLength(1) != _gridHeight)
            {
                _p2Explored = new bool[_gridWidth, _gridHeight];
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

            _p1Explored = new bool[_gridWidth, _gridHeight];
            _p2Explored = new bool[_gridWidth, _gridHeight];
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
                ApplyExploredString(_p1Explored, gdm.p1ExploredFog);
            }
            if (!string.IsNullOrEmpty(gdm.p2ExploredFog) && gdm.p2ExploredFog.Length == expectedLength)
            {
                ApplyExploredString(_p2Explored, gdm.p2ExploredFog);
            }
        }

        private void ApplyExploredString(bool[,] grid, string data)
        {
            if (grid == null || string.IsNullOrEmpty(data)) return;
            int idx = 0;
            for (int x = 0; x < _gridWidth; x++)
            {
                for (int y = 0; y < _gridHeight; y++)
                {
                    if (idx < data.Length)
                    {
                        grid[x, y] = (data[idx] == '1');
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

            // 4. Update visibility of Dynamic Map Objects
            UpdateEntitiesVisibility(visibleTiles, explored, localPlayer);

            // 5. Persist explored fog to GameDataManager across scene transitions
            SyncExploredToGameData();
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

            // Show all entities
            var allRenderers = FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            foreach (var r in allRenderers)
            {
                if (r != null) r.enabled = true;
            }
        }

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
            ApplyExploredString(grid, data);
            SyncExploredToGameData();
            RefreshFogOfWar();
        }
    }
}
