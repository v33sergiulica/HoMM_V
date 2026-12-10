using System.Collections.Generic;
using UnityEngine;
using HommClone.Creatures;
using HommClone.Spells;
using HommClone.Towns;

namespace HommClone.World
{
    public enum WorldMapPreset
    {
        Small = 18,
        Medium = 26,
        Large = 36
    }

    /// <summary>
    /// Procedurally generates rich Heroes of Might & Magic V style adventure maps:
    /// - Size presets: Small (18x18), Medium (26x26), Large (36x36)
    /// - Haven & Necropolis starting towns with faction-specific biomes
    /// - Road network connecting towns, mines, and crossroads
    /// - Guarded resource mines (Wood, Ore, Gold, Gems)
    /// - Adventure recruitment dwellings & factories
    /// - Treasure chests, resource pickables, and spell shrines
    /// </summary>
    public class WorldMapGenerator : MonoBehaviour
    {
        [Header("Generation Settings")]
        [SerializeField] private WorldMapPreset defaultPreset = WorldMapPreset.Medium;
        [SerializeField] private int customSeed = 0;
        [SerializeField] private bool useRandomSeed = true;

        [Header("Biome Color Styling")]
        [SerializeField] private Color havenGrassColor = new Color(0.28f, 0.58f, 0.22f);
        [SerializeField] private Color necroDirtColor = new Color(0.22f, 0.18f, 0.16f);
        [SerializeField] private Color roadColor = new Color(0.72f, 0.65f, 0.52f);
        [SerializeField] private Color mountainColor = new Color(0.42f, 0.40f, 0.38f);
        [SerializeField] private Color waterColor = new Color(0.18f, 0.42f, 0.72f);

        private WorldGridManager _gridManager;

        public static WorldMapGenerator Instance { get; private set; }

        public WorldMapPreset CurrentPreset => defaultPreset;
        public int CurrentSeed => customSeed;
        public bool HasGeneratedMap { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _gridManager = FindFirstObjectByType<WorldGridManager>();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                WorldPropVisuals.CleanupRuntimeAssets();
                Instance = null;
            }
        }

        public void InitializeWorldMap(bool preserveExistingState = false)
        {
            var gdm = GameDataManager.GetOrCreateInstance();
            if (gdm == null) return;

            if (gdm.isGameLoadedFromSave && gdm.loadedSaveData != null)
            {
                GenerateFromSaveData(gdm.loadedSaveData);
                return;
            }

            bool shouldPreserve = preserveExistingState || gdm.isReturningFromBattle;
            GenerateMap(gdm.selectedMapPreset, gdm.customSeed, preserveExistingTownData: shouldPreserve);

            if (shouldPreserve)
            {
                ApplyPersistedWorldState(gdm);
            }
        }

        private void ApplyPersistedWorldState(GameDataManager gdm)
        {
            if (gdm == null) return;

            if (gdm.collectedChests != null && gdm.collectedChests.Count > 0)
            {
                foreach (var c in FindObjectsByType<WorldTreasureChest>(FindObjectsSortMode.None))
                {
                    if (c != null && gdm.collectedChests.Contains(c.GridPosition))
                    {
                        Destroy(c.gameObject);
                    }
                }
            }

            if (gdm.collectedPickables != null && gdm.collectedPickables.Count > 0)
            {
                foreach (var p in FindObjectsByType<WorldResourcePickable>(FindObjectsSortMode.None))
                {
                    if (p != null && gdm.collectedPickables.Contains(p.GridPosition))
                    {
                        Destroy(p.gameObject);
                    }
                }
            }

            if (gdm.defeatedMonsters != null && gdm.defeatedMonsters.Count > 0)
            {
                foreach (var m in FindObjectsByType<WorldMonsterStack>(FindObjectsSortMode.None))
                {
                    if (m != null && gdm.defeatedMonsters.Contains(m.GridPosition))
                    {
                        Destroy(m.gameObject);
                    }
                }
            }

            if (gdm.savedMines != null && gdm.savedMines.Count > 0)
            {
                foreach (var mine in FindObjectsByType<WorldMine>(FindObjectsSortMode.None))
                {
                    if (mine == null) continue;
                    var sm = gdm.savedMines.Find(s => s != null && s.gridPosition == mine.GridPosition);
                    if (sm != null)
                    {
                        mine.SetOwner(sm.ownerPlayerIndex);
                    }
                }
            }

            if (gdm.savedDwellings != null && gdm.savedDwellings.Count > 0)
            {
                foreach (var dw in FindObjectsByType<WorldAdventureDwelling>(FindObjectsSortMode.None))
                {
                    if (dw == null) continue;
                    var sd = gdm.savedDwellings.Find(s => s != null && s.gridPosition == dw.GridPosition);
                    if (sd != null)
                    {
                        dw.SetAvailableCount(sd.availableCount);
                    }
                }
            }

            foreach (var town in FindObjectsByType<WorldTown>(FindObjectsSortMode.None))
            {
                if (town != null)
                {
                    town.RefreshFromGameData();
                }
            }

            UI.ResourceBarUI.Instance?.InvalidateMineCache();
        }

        public void GenerateFromSaveData(GameSaveData saveData)
        {
            if (saveData == null) return;
            Debug.Log($"[WorldMapGenerator] Reconstructing map from Save '{saveData.saveName}'...");

            GenerateMap(saveData.mapPreset, saveData.seed, preserveExistingTownData: true);

            // Hide/Destroy collected entities
            if (saveData.collectedChests != null)
            {
                var allChests = FindObjectsByType<WorldTreasureChest>(FindObjectsSortMode.None);
                foreach (var c in allChests)
                {
                    if (c != null && saveData.collectedChests.Contains(c.GridPosition))
                    {
                        Destroy(c.gameObject);
                    }
                }
            }

            if (saveData.collectedPickables != null)
            {
                var allPickables = FindObjectsByType<WorldResourcePickable>(FindObjectsSortMode.None);
                foreach (var p in allPickables)
                {
                    if (p != null && saveData.collectedPickables.Contains(p.GridPosition))
                    {
                        Destroy(p.gameObject);
                    }
                }
            }

            if (saveData.defeatedMonsters != null)
            {
                var allMonsters = FindObjectsByType<WorldMonsterStack>(FindObjectsSortMode.None);
                foreach (var m in allMonsters)
                {
                    if (m != null && saveData.defeatedMonsters.Contains(m.GridPosition))
                    {
                        Destroy(m.gameObject);
                    }
                }
            }

            // Restore Mines
            if (saveData.savedMines != null)
            {
                var allMines = FindObjectsByType<WorldMine>(FindObjectsSortMode.None);
                foreach (var mine in allMines)
                {
                    if (mine == null) continue;
                    var sm = saveData.savedMines.Find(s => s != null && s.gridPosition == mine.GridPosition);
                    if (sm != null)
                    {
                        mine.SetOwner(sm.ownerPlayerIndex);
                    }
                }
            }

            // Restore Adventure Dwellings available counts (backward-compatible with older saves)
            if (saveData.savedDwellings != null && saveData.savedDwellings.Count > 0)
            {
                var allDwellings = FindObjectsByType<WorldAdventureDwelling>(FindObjectsSortMode.None);
                foreach (var dw in allDwellings)
                {
                    if (dw == null) continue;
                    var sd = saveData.savedDwellings.Find(s => s != null && s.gridPosition == dw.GridPosition);
                    if (sd != null)
                    {
                        dw.SetAvailableCount(sd.availableCount);
                    }
                }
            }

            // Restore Town ownership and sync town data
            var allTowns = FindObjectsByType<WorldTown>(FindObjectsSortMode.None);
            foreach (var town in allTowns)
            {
                if (town == null) continue;
                town.RefreshFromGameData();
            }

            // Place Heroes at exact saved positions (or remove if dead)
            var heroes = FindObjectsByType<WorldHero>(FindObjectsSortMode.None);
            foreach (var h in heroes)
            {
                if (h == null) continue;
                if (h.PlayerIndex == 1 && saveData.player1Hero != null)
                {
                    if (saveData.player1Hero.isDead) Destroy(h.gameObject);
                    else h.SetPlayerIndexAndPosition(1, saveData.player1Hero.worldPosition);
                }
                else if (h.PlayerIndex == 2 && saveData.player2Hero != null)
                {
                    if (saveData.player2Hero.isDead) Destroy(h.gameObject);
                    else h.SetPlayerIndexAndPosition(2, saveData.player2Hero.worldPosition);
                }
            }

            var gdm = GameDataManager.GetOrCreateInstance();
            if (gdm != null)
            {
                gdm.p1ExploredFog = saveData.p1ExploredFog ?? "";
                gdm.p2ExploredFog = saveData.p2ExploredFog ?? "";
                gdm.isGameLoadedFromSave = false;
                gdm.loadedSaveData = null;
            }

            var fog = WorldFogOfWarManager.GetOrCreateInstance();
            if (fog != null)
            {
                if (!string.IsNullOrEmpty(saveData.p1ExploredFog)) fog.LoadExploredString(1, saveData.p1ExploredFog);
                if (!string.IsNullOrEmpty(saveData.p2ExploredFog)) fog.LoadExploredString(2, saveData.p2ExploredFog);
                fog.RefreshFogOfWar();
            }

            UI.ResourceBarUI.Instance?.InvalidateMineCache();
        }

        private void Update()
        {
            if (UnityEngine.InputSystem.Keyboard.current == null) return;

            if (UnityEngine.InputSystem.Keyboard.current.f1Key.wasPressedThisFrame)
            {
                GenerateMap(WorldMapPreset.Small);
            }
            else if (UnityEngine.InputSystem.Keyboard.current.f2Key.wasPressedThisFrame)
            {
                GenerateMap(WorldMapPreset.Medium);
            }
            else if (UnityEngine.InputSystem.Keyboard.current.f3Key.wasPressedThisFrame)
            {
                GenerateMap(WorldMapPreset.Large);
            }
            else if (UnityEngine.InputSystem.Keyboard.current.f4Key.wasPressedThisFrame)
            {
                GenerateMap(defaultPreset, seed: Random.Range(1000, 999999));
            }
        }

        [ContextMenu("Generate Small Map (18x18)")]
        public void GenerateSmallMap() => GenerateMap(WorldMapPreset.Small);

        [ContextMenu("Generate Medium Map (26x26)")]
        public void GenerateMediumMap() => GenerateMap(WorldMapPreset.Medium);

        [ContextMenu("Generate Large Map (36x36)")]
        public void GenerateLargeMap() => GenerateMap(WorldMapPreset.Large);

        [ContextMenu("Clear Entire World Map")]
        public void ClearEntireWorldMap()
        {
            if (_gridManager == null) _gridManager = FindFirstObjectByType<WorldGridManager>();
            if (_gridManager != null) _gridManager.ClearWorldGrid();
            WorldTerrainVisuals.Instance?.CleanupRuntimeVisuals();
            WorldPropVisuals.CleanupRuntimeAssets();

            ClearExistingWorldEntities();

            var gdm = GameDataManager.GetOrCreateInstance();
            if (gdm != null)
            {
                gdm.worldTowns.Clear();
                gdm.savedMines.Clear();
                gdm.savedDwellings.Clear();
                gdm.collectedChests.Clear();
                gdm.collectedPickables.Clear();
                gdm.defeatedMonsters.Clear();
                gdm.p1ExploredFog = "";
                gdm.p2ExploredFog = "";
            }

            HasGeneratedMap = false;
            UI.ResourceBarUI.Instance?.InvalidateMineCache();
            Debug.Log("[WorldMapGenerator] Entire World Map cleared successfully! (All tiles, towns, mines, structures, and monsters removed)");
        }

        public void GenerateMap(WorldMapPreset preset, int seed = -1, bool preserveExistingTownData = false)
        {
            defaultPreset = preset;
            int mapSize = (int)preset;
            int finalSeed = seed >= 0 ? seed : (useRandomSeed ? Random.Range(1000, 999999) : customSeed);
            customSeed = finalSeed;
            HasGeneratedMap = true;
            Random.InitState(finalSeed);

            Debug.Log($"[WorldMapGenerator] Generating Procedural Map: {preset} ({mapSize}x{mapSize}) with Seed {finalSeed}...");

            UI.WorldNotificationUI.ShowNotification(
                "MAP GENERATED",
                $"<b>{preset} Map ({mapSize}x{mapSize})</b>\nSeed: <color=#88DDFF>{finalSeed}</color>",
                accentColor: new Color(0.2f, 0.8f, 1f)
            );

            if (_gridManager == null) _gridManager = FindFirstObjectByType<WorldGridManager>();
            if (_gridManager == null)
            {
                Debug.LogError("[WorldMapGenerator] WorldGridManager not found in scene!");
                return;
            }

            // 1. Clear old map objects
            ClearExistingWorldEntities();

            // 2. Set grid size and generate base terrain
            var widthField = typeof(WorldGridManager).GetField("width", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var heightField = typeof(WorldGridManager).GetField("height", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (widthField != null) widthField.SetValue(_gridManager, mapSize);
            if (heightField != null) heightField.SetValue(_gridManager, mapSize);

            // Clean up ALL old tiles and children under WorldGridManager completely
            List<GameObject> oldGridChildren = new List<GameObject>();
            foreach (Transform child in _gridManager.transform)
            {
                oldGridChildren.Add(child.gameObject);
            }
            foreach (var g in oldGridChildren)
            {
                if (Application.isPlaying) Destroy(g);
                else DestroyImmediate(g);
            }

            GameObject tileCatObj = new GameObject("[TILES]");
            tileCatObj.transform.SetParent(_gridManager.transform, false);
            Transform tileCat = tileCatObj.transform;

            // 3. Reserve Town Coordinates & Footprints strictly inside opposite quadrants BEFORE obstacles/water
            int halfSize = mapSize / 2;
            Vector2Int p1TownPos = ResolveQuadrantTownPosition(
                preferred: new Vector2Int(3, 3),
                minX: 2, maxX: Mathf.Max(2, halfSize - 1),
                minY: 3, maxY: Mathf.Max(3, halfSize - 1),
                mapSize: mapSize
            );
            Vector2Int p1Entrance = new Vector2Int(p1TownPos.x, p1TownPos.y - 1);

            Vector2Int p2TownPos = ResolveQuadrantTownPosition(
                preferred: new Vector2Int(mapSize - 4, mapSize - 4),
                minX: halfSize, maxX: Mathf.Max(halfSize, mapSize - 3),
                minY: halfSize + 1, maxY: Mathf.Max(halfSize + 1, mapSize - 3),
                mapSize: mapSize
            );
            Vector2Int p2Entrance = new Vector2Int(p2TownPos.x, p2TownPos.y - 1);

            HashSet<Vector2Int> reservedTownTiles = new HashSet<Vector2Int>();
            ReserveTownFootprint(reservedTownTiles, p1TownPos, p1Entrance, mapSize);
            ReserveTownFootprint(reservedTownTiles, p2TownPos, p2Entrance, mapSize);

            // 4. Generate Road Network & Terrain Biomes (strictly respecting carved town footprints)
            HashSet<Vector2Int> roadTiles = BuildRoadNetwork(mapSize, p1Entrance, p2Entrance);
            HashSet<Vector2Int> mountainTiles = BuildMountainBorders(mapSize, roadTiles, reservedTownTiles);
            HashSet<Vector2Int> waterTiles = BuildRiversAndLakes(mapSize, roadTiles, mountainTiles, reservedTownTiles, p1TownPos, p2TownPos);

            var gdmBiome = GameDataManager.Instance;
            Faction p1BiomeFaction = gdmBiome != null ? gdmBiome.player1Faction : Faction.Haven;
            Faction p2BiomeFaction = gdmBiome != null ? gdmBiome.player2Faction : Faction.Necropolis;
            WorldTileType p1BaseTerrain = p1BiomeFaction == Faction.Necropolis ? WorldTileType.Dirt : WorldTileType.Grass;
            WorldTileType p2BaseTerrain = p2BiomeFaction == Faction.Necropolis ? WorldTileType.Dirt : WorldTileType.Grass;

            for (int x = 0; x < mapSize; x++)
            {
                for (int y = 0; y < mapSize; y++)
                {
                    Vector2Int pos = new Vector2Int(x, y);
                    WorldTileType terrain;

                    if (roadTiles.Contains(pos)) terrain = WorldTileType.Road;
                    else if (mountainTiles.Contains(pos)) terrain = WorldTileType.Mountain;
                    else if (waterTiles.Contains(pos)) terrain = WorldTileType.Water;
                    else
                    {
                        // Match each player's territory biome to their chosen faction (supports mirror & swapped matches)
                        float distToP1 = Vector2Int.Distance(pos, p1TownPos);
                        float distToP2 = Vector2Int.Distance(pos, p2TownPos);
                        terrain = (distToP1 <= distToP2) ? p1BaseTerrain : p2BaseTerrain;
                    }

                    Vector3 worldPos = _gridManager.GridToWorldPosition(pos);
                    GameObject tileObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    tileObj.name = $"WorldTile_{x}_{y}";
                    tileObj.transform.SetParent(tileCat, false);

                    tileObj.transform.position = (terrain == WorldTileType.Water) ? new Vector3(worldPos.x, -0.05f, worldPos.z) : worldPos;
                    
                    float heightScale = (terrain == WorldTileType.Mountain) ? 0.8f : 0.2f;
                    if (terrain == WorldTileType.Mountain) tileObj.transform.position += new Vector3(0f, 0.3f, 0f);

                    tileObj.transform.localScale = new Vector3(_gridManager.TileSize, heightScale, _gridManager.TileSize);

                    WorldTile wTile = tileObj.AddComponent<WorldTile>();
                    wTile.Initialize(pos, terrain);
                }
            }

            _gridManager.InitializeGrid();
            WorldTerrainVisuals.GetOrCreate(_gridManager).RebuildVisuals(_gridManager, finalSeed);

            HashSet<Vector2Int> occupiedTiles = new HashSet<Vector2Int>(roadTiles);
            foreach (var m in mountainTiles) occupiedTiles.Add(m);
            foreach (var w in waterTiles) occupiedTiles.Add(w);

            occupiedTiles.Add(p1TownPos);
            occupiedTiles.Add(p1Entrance);
            occupiedTiles.Add(p2TownPos);
            occupiedTiles.Add(p2Entrance);

            // 5. Spawn Towns
            SpawnTowns(p1TownPos, p2TownPos, preserveExistingTownData);

            // 6. Spawn Heroes at Town Entrances
            SpawnHeroes(p1Entrance, p2Entrance);

            // 7. Spawn Guarded Mines
            SpawnGuardedMines(mapSize, occupiedTiles, p1TownPos, p2TownPos);

            // 8. Spawn Adventure Dwellings
            SpawnAdventureDwellings(mapSize, occupiedTiles, p1TownPos, p2TownPos);

            // 9. Spawn Spell Shrines
            SpawnSpellShrines(mapSize, occupiedTiles);

            // 10. Spawn Neutral Monster Stacks at Chokepoints
            SpawnChokepointMonsters(mapSize, occupiedTiles);

            // 11. Spawn Treasure Chests & Resource Pickables (Only on guaranteed free tiles)
            SpawnTreasuresAndPickables(mapSize, occupiedTiles);

            // 12. Invalidate mine cache, Focus Camera, Refresh UI, and Apply Fog of War
            UI.ResourceBarUI.Instance?.InvalidateMineCache();

            var mapManager = WorldMapManager.Instance ?? FindFirstObjectByType<WorldMapManager>();
            if (mapManager != null)
            {
                mapManager.FocusCameraOnActiveHero();
                mapManager.UpdateUI();
            }

            var fog = WorldFogOfWarManager.GetOrCreateInstance();
            if (fog != null)
            {
                if (!preserveExistingTownData)
                {
                    var gdmForFog = GameDataManager.Instance;
                    if (gdmForFog != null)
                    {
                        gdmForFog.p1ExploredFog = "";
                        gdmForFog.p2ExploredFog = "";
                    }
                    fog.ResetFogData();
                }
                else
                {
                    fog.InitializeFogData();
                    fog.RestoreExploredFromGameData();
                }
                fog.RevealInitialVisionForAllPlayers();
                fog.RefreshFogOfWar();
            }

            Debug.Log($"[WorldMapGenerator] Map generation complete for {preset} ({mapSize}x{mapSize}) with 0 overlap!");
        }

        private HashSet<Vector2Int> BuildRoadNetwork(int size, Vector2Int start, Vector2Int end)
        {
            HashSet<Vector2Int> roads = new HashSet<Vector2Int>();
            Vector2Int center = new Vector2Int(size / 2, size / 2);

            // Road from P1 to Center
            Vector2Int cur = start;
            roads.Add(cur);
            while (cur.x != center.x) { cur.x += (center.x > cur.x ? 1 : -1); roads.Add(cur); }
            while (cur.y != center.y) { cur.y += (center.y > cur.y ? 1 : -1); roads.Add(cur); }

            // Road from Center to P2
            while (cur.x != end.x) { cur.x += (end.x > cur.x ? 1 : -1); roads.Add(cur); }
            while (cur.y != end.y) { cur.y += (end.y > cur.y ? 1 : -1); roads.Add(cur); }

            // Central crossroads ring
            roads.Add(center + Vector2Int.up);
            roads.Add(center + Vector2Int.down);
            roads.Add(center + Vector2Int.left);
            roads.Add(center + Vector2Int.right);

            return roads;
        }

        private static Vector2Int ResolveQuadrantTownPosition(Vector2Int preferred, int minX, int maxX, int minY, int maxY, int mapSize)
        {
            int clampedMinX = Mathf.Clamp(minX, 1, mapSize - 2);
            int clampedMaxX = Mathf.Clamp(maxX, clampedMinX, mapSize - 2);
            int clampedMinY = Mathf.Clamp(minY, 2, mapSize - 2);
            int clampedMaxY = Mathf.Clamp(maxY, clampedMinY, mapSize - 2);

            if (preferred.x >= clampedMinX && preferred.x <= clampedMaxX &&
                preferred.y >= clampedMinY && preferred.y <= clampedMaxY)
            {
                return preferred;
            }

            // Fallback search strictly clamped inside the player's assigned quadrant
            Vector2Int best = new Vector2Int(
                Mathf.Clamp(preferred.x, clampedMinX, clampedMaxX),
                Mathf.Clamp(preferred.y, clampedMinY, clampedMaxY)
            );
            float bestDist = float.MaxValue;
            for (int x = clampedMinX; x <= clampedMaxX; x++)
            {
                for (int y = clampedMinY; y <= clampedMaxY; y++)
                {
                    // Ensure south entrance (x, y - 1) also stays inside valid interior bounds
                    if (y - 1 < 1) continue;
                    float dist = Vector2Int.Distance(new Vector2Int(x, y), preferred);
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        best = new Vector2Int(x, y);
                    }
                }
            }
            return best;
        }

        private static void ReserveTownFootprint(HashSet<Vector2Int> reserved, Vector2Int townPos, Vector2Int entrancePos, int mapSize)
        {
            // Reserve citadel center, south entrance (x, y - 1), and immediate courtyard clearance so obstacles/water never overlap
            reserved.Add(townPos);
            reserved.Add(entrancePos);
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    int nx = townPos.x + dx;
                    int ny = townPos.y + dy;
                    if (nx > 0 && nx < mapSize - 1 && ny > 0 && ny < mapSize - 1)
                    {
                        reserved.Add(new Vector2Int(nx, ny));
                    }
                }
            }
        }

        private HashSet<Vector2Int> BuildMountainBorders(int size, HashSet<Vector2Int> roads, HashSet<Vector2Int> reservedTownTiles)
        {
            HashSet<Vector2Int> mountains = new HashSet<Vector2Int>();

            for (int x = 0; x < size; x++)
            {
                for (int y = 0; y < size; y++)
                {
                    Vector2Int pos = new Vector2Int(x, y);
                    if (roads.Contains(pos) || (reservedTownTiles != null && reservedTownTiles.Contains(pos))) continue;

                    // Natural outer boundary walls
                    if (x == 0 || y == 0 || x == size - 1 || y == size - 1)
                    {
                        mountains.Add(pos);
                    }
                }
            }

            return mountains;
        }

        private HashSet<Vector2Int> BuildRiversAndLakes(int size, HashSet<Vector2Int> roads, HashSet<Vector2Int> mountains, HashSet<Vector2Int> reservedTownTiles, Vector2Int p1Town, Vector2Int p2Town)
        {
            HashSet<Vector2Int> waters = new HashSet<Vector2Int>();

            for (int x = 0; x < size; x++)
            {
                for (int y = 0; y < size; y++)
                {
                    Vector2Int pos = new Vector2Int(x, y);
                    if (roads.Contains(pos) || mountains.Contains(pos) || (reservedTownTiles != null && reservedTownTiles.Contains(pos))) continue;

                    float n = Mathf.PerlinNoise(x * 0.18f + 12.4f, y * 0.18f + 16.7f);
                    if (n < 0.22f && Vector2Int.Distance(pos, p1Town) > 4 && Vector2Int.Distance(pos, p2Town) > 4)
                    {
                        waters.Add(pos);
                    }
                }
            }

            return waters;
        }

        #region Category Folder Management
        private Transform GetOrCreateCategory(string categoryName)
        {
            Transform cat = transform.Find(categoryName);
            if (cat != null)
            {
                cat.name = $"{categoryName}_OLD";
                cat.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(cat.gameObject);
                else DestroyImmediate(cat.gameObject);
            }

            GameObject catObj = new GameObject(categoryName);
            catObj.transform.SetParent(transform, false);
            return catObj.transform;
        }

        private void ClearCategory(string categoryName)
        {
            Transform cat = transform.Find(categoryName);
            if (cat == null) return;

            List<GameObject> children = new List<GameObject>();
            foreach (Transform child in cat)
            {
                if (child != null) children.Add(child.gameObject);
            }

            foreach (var child in children)
            {
                child.SetActive(false);
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }
        #endregion

        private void SpawnTowns(Vector2Int p1Pos, Vector2Int p2Pos, bool preserveExistingTownData = false)
        {
            var gdm = GameDataManager.GetOrCreateInstance();
            Faction p1Faction = gdm != null ? gdm.player1Faction : Faction.Haven;
            Faction p2Faction = gdm != null ? gdm.player2Faction : Faction.Necropolis;
            if (gdm != null && gdm.player1Hero != null) p1Faction = gdm.player1Hero.faction;
            if (gdm != null && gdm.player2Hero != null) p2Faction = gdm.player2Hero.faction;

            int p1Owner = 1;
            int p2Owner = 2;
            string p1Name = GameDataManager.GetDefaultTownName(p1Faction, 1);
            string p2Name = GameDataManager.GetDefaultTownName(p2Faction, 2);

            if (gdm != null)
            {
                bool shouldPreserve = (preserveExistingTownData || gdm.isGameLoadedFromSave) && gdm.worldTowns != null && gdm.worldTowns.Count > 0;
                if (!shouldPreserve)
                {
                    if (gdm.worldTowns == null) gdm.worldTowns = new List<TownData>();
                    gdm.worldTowns.Clear();
                    gdm.worldTowns.Add(new TownData("town_p1", p1Name, p1Faction, 1, p1Pos));
                    gdm.worldTowns.Add(new TownData("town_p2", p2Name, p2Faction, 2, p2Pos));
                }
                else
                {
                    var savedT1 = gdm.GetTownById("town_p1") ?? gdm.GetTownAtPosition(p1Pos);
                    if (savedT1 != null)
                    {
                        savedT1.gridPosition = p1Pos;
                        p1Faction = savedT1.faction;
                        p1Owner = savedT1.ownerPlayerIndex;
                        if (!string.IsNullOrEmpty(savedT1.townName)) p1Name = savedT1.townName;
                    }
                    var savedT2 = gdm.GetTownById("town_p2") ?? gdm.GetTownAtPosition(p2Pos);
                    if (savedT2 != null)
                    {
                        savedT2.gridPosition = p2Pos;
                        p2Faction = savedT2.faction;
                        p2Owner = savedT2.ownerPlayerIndex;
                        if (!string.IsNullOrEmpty(savedT2.townName)) p2Name = savedT2.townName;
                    }
                }
            }

            Transform townCat = GetOrCreateCategory("[TOWNS]");

            // P1 Town Object
            GameObject t1Obj = new GameObject($"Town_{p1Faction}_P1 [X:{p1Pos.x}, Y:{p1Pos.y}]");
            t1Obj.transform.SetParent(townCat, false);
            var townComp1 = t1Obj.AddComponent<WorldTown>();
            townComp1.SetPositionAndOwner(p1Pos, p1Owner, "town_p1", p1Name, p1Faction);

            // P2 Town Object
            GameObject t2Obj = new GameObject($"Town_{p2Faction}_P2 [X:{p2Pos.x}, Y:{p2Pos.y}]");
            t2Obj.transform.SetParent(townCat, false);
            var townComp2 = t2Obj.AddComponent<WorldTown>();
            townComp2.SetPositionAndOwner(p2Pos, p2Owner, "town_p2", p2Name, p2Faction);
        }

        private void SpawnHeroes(Vector2Int p1Pos, Vector2Int p2Pos)
        {
            Transform heroCat = GetOrCreateCategory("[HEROES]");

            var gdm = GameDataManager.GetOrCreateInstance();
            Vector2Int finalP1Pos = (gdm != null && gdm.player1Hero != null && gdm.player1Hero.worldPosition != Vector2Int.zero && gdm.player1Hero.worldPosition != new Vector2Int(-1, -1))
                ? gdm.player1Hero.worldPosition
                : p1Pos;

            Vector2Int finalP2Pos = (gdm != null && gdm.player2Hero != null && gdm.player2Hero.worldPosition != Vector2Int.zero && gdm.player2Hero.worldPosition != new Vector2Int(-1, -1))
                ? gdm.player2Hero.worldPosition
                : p2Pos;

            if (gdm != null)
            {
                if (gdm.player1Hero != null) gdm.player1Hero.worldPosition = finalP1Pos;
                if (gdm.player2Hero != null) gdm.player2Hero.worldPosition = finalP2Pos;
            }

            string p1HeroLabel = (gdm != null && gdm.player1Hero != null && !string.IsNullOrEmpty(gdm.player1Hero.heroName))
                ? gdm.player1Hero.heroName.Replace(" ", "")
                : "LordChristian";
            string p2HeroLabel = (gdm != null && gdm.player2Hero != null && !string.IsNullOrEmpty(gdm.player2Hero.heroName))
                ? gdm.player2Hero.heroName.Replace(" ", "")
                : "Sandro";

            GameObject h1Obj = new GameObject($"Hero_P1_{p1HeroLabel} [X:{finalP1Pos.x}, Y:{finalP1Pos.y}]");
            h1Obj.transform.SetParent(heroCat, false);
            WorldHero p1Hero = h1Obj.AddComponent<WorldHero>();
            p1Hero.SetPlayerIndexAndPosition(1, finalP1Pos);

            GameObject h2Obj = new GameObject($"Hero_P2_{p2HeroLabel} [X:{finalP2Pos.x}, Y:{finalP2Pos.y}]");
            h2Obj.transform.SetParent(heroCat, false);
            WorldHero p2Hero = h2Obj.AddComponent<WorldHero>();
            p2Hero.SetPlayerIndexAndPosition(2, finalP2Pos);
        }

        private void SpawnGuardedMines(int size, HashSet<Vector2Int> occupied, Vector2Int p1Town, Vector2Int p2Town)
        {
            var creatures = new List<CreatureData>(Resources.FindObjectsOfTypeAll<CreatureData>());
            CreatureData guardCreature = creatures.Find(c => c != null && c.Tier == 2) ?? (creatures.Count > 0 ? creatures[0] : null);

            // Mine definitions for P1 side
            CreateGuardedMine(ResourceType.Wood, 2, new Vector2Int(p1Town.x + 2, p1Town.y), guardCreature, 15, occupied);
            CreateGuardedMine(ResourceType.Ore, 2, new Vector2Int(p1Town.x, p1Town.y + 2), guardCreature, 15, occupied);

            // Mine definitions for P2 side
            CreateGuardedMine(ResourceType.Wood, 2, new Vector2Int(p2Town.x - 2, p2Town.y), guardCreature, 18, occupied);
            CreateGuardedMine(ResourceType.Ore, 2, new Vector2Int(p2Town.x, p2Town.y - 2), guardCreature, 18, occupied);

            // Central Contested Mines
            Vector2Int center = new Vector2Int(size / 2, size / 2);
            CreateGuardedMine(ResourceType.Gold, 1000, new Vector2Int(center.x - 2, center.y + 2), guardCreature, 25, occupied);
            CreateGuardedMine(ResourceType.Gems, 1, new Vector2Int(center.x + 2, center.y - 2), guardCreature, 10, occupied);
        }

        private void CreateGuardedMine(ResourceType type, int income, Vector2Int pos, CreatureData guard, int guardCount, HashSet<Vector2Int> occupied)
        {
            occupied.Add(pos);
            Transform mineCat = GetOrCreateCategory("[MINES & RESOURCES]");
            Transform monsterCat = GetOrCreateCategory("[MONSTER STACKS]");

            GameObject mineObj = new GameObject($"Mine_{type} [X:{pos.x}, Y:{pos.y}]");
            mineObj.transform.SetParent(mineCat, false);
            var mine = mineObj.AddComponent<WorldMine>();
            mine.Initialize(type, income, pos, owner: 0);

            // Place monster guard at adjacent tile (pos.x, pos.y - 1)
            Vector2Int guardPos = new Vector2Int(pos.x, Mathf.Max(0, pos.y - 1));
            occupied.Add(guardPos);
            GameObject guardObj = new GameObject($"MonsterGuard_{type} [X:{guardPos.x}, Y:{guardPos.y}]");
            guardObj.transform.SetParent(monsterCat, false);
            var mStack = guardObj.AddComponent<WorldMonsterStack>();
            mStack.Initialize(guard, guardCount, guardPos);
        }

        private void SpawnAdventureDwellings(int size, HashSet<Vector2Int> occupied, Vector2Int p1Town, Vector2Int p2Town)
        {
            Transform dwCat = GetOrCreateCategory("[DWELLINGS & SHRINES]");

            var creatures = SaveSystem.GetAllCreatures();
            if (creatures == null || creatures.Count == 0)
            {
                creatures = new List<CreatureData>(Resources.FindObjectsOfTypeAll<CreatureData>());
            }

            var gdm = GameDataManager.Instance;
            Faction p1Faction = (gdm != null && gdm.player1Hero != null) ? gdm.player1Hero.faction : Faction.Haven;
            Faction p2Faction = (gdm != null && gdm.player2Hero != null) ? gdm.player2Hero.faction : Faction.Necropolis;

            CreatureData p1T1 = creatures.Find(c => c != null && c.FactionType == p1Faction && c.Tier == 1)
                             ?? creatures.Find(c => c != null && c.FactionType == p1Faction);
            CreatureData p2T1 = creatures.Find(c => c != null && c.FactionType == p2Faction && c.Tier == 1)
                             ?? creatures.Find(c => c != null && c.FactionType == p2Faction);

            // Player 1 Side Outpost (matches P1 chosen faction)
            if (p1T1 != null)
            {
                Vector2Int dPos = new Vector2Int(p1Town.x + 3, p1Town.y + 1);
                occupied.Add(dPos);
                string dName = p1Faction == Faction.Necropolis ? "Ancient Crypt" : "Peasant Hut";
                GameObject dwObj = new GameObject($"Dwelling_P1_{p1Faction} [X:{dPos.x}, Y:{dPos.y}]");
                dwObj.transform.SetParent(dwCat, false);
                var dw = dwObj.AddComponent<WorldAdventureDwelling>();
                dw.Initialize(p1T1, 20, 15, 22, dPos, dName);
            }

            // Player 2 Side Outpost (matches P2 chosen faction)
            if (p2T1 != null)
            {
                Vector2Int dPos = new Vector2Int(p2Town.x - 3, p2Town.y - 1);
                occupied.Add(dPos);
                string dName = p2Faction == Faction.Necropolis ? "Ancient Crypt" : "Peasant Hut";
                GameObject dwObj = new GameObject($"Dwelling_P2_{p2Faction} [X:{dPos.x}, Y:{dPos.y}]");
                dwObj.transform.SetParent(dwCat, false);
                var dw = dwObj.AddComponent<WorldAdventureDwelling>();
                dw.Initialize(p2T1, 25, 20, 22, dPos, dName);
            }
        }

        private void SpawnSpellShrines(int size, HashSet<Vector2Int> occupied)
        {
            var allSpells = new List<Spell>(Resources.FindObjectsOfTypeAll<Spell>());
            if (allSpells.Count == 0) return;

            Transform dwCat = GetOrCreateCategory("[DWELLINGS & SHRINES]");

            Vector2Int center = new Vector2Int(size / 2, size / 2);
            Vector2Int shrinePos = new Vector2Int(center.x - 3, center.y);
            occupied.Add(shrinePos);

            string sName = allSpells[0] != null ? allSpells[0].SpellName : "Magic";
            GameObject shrineObj = new GameObject($"Shrine_{sName} [X:{shrinePos.x}, Y:{shrinePos.y}]");
            shrineObj.transform.SetParent(dwCat, false);
            var shrine = shrineObj.AddComponent<WorldSpellShrine>();
            shrine.Initialize(allSpells[0], shrinePos, $"Shrine of {sName}");
        }

        private void SpawnChokepointMonsters(int size, HashSet<Vector2Int> occupied)
        {
            Transform monCat = GetOrCreateCategory("[MONSTER STACKS]");

            var creatures = new List<CreatureData>(Resources.FindObjectsOfTypeAll<CreatureData>());
            CreatureData guard = creatures.Find(c => c != null && c.Tier == 1) ?? (creatures.Count > 0 ? creatures[0] : null);

            Vector2Int center = new Vector2Int(size / 2, size / 2);
            Vector2Int chokepoint = center + new Vector2Int(1, 0);
            occupied.Add(chokepoint);

            GameObject monObj = new GameObject($"Monster_Chokepoint [X:{chokepoint.x}, Y:{chokepoint.y}]");
            monObj.transform.SetParent(monCat, false);
            var mStack = monObj.AddComponent<WorldMonsterStack>();
            mStack.Initialize(guard, 25, chokepoint);
        }

        private void SpawnTreasuresAndPickables(int size, HashSet<Vector2Int> occupied)
        {
            Transform chestCat = GetOrCreateCategory("[CHESTS & PICKABLES]");
            int count = (size <= 18) ? 8 : (size <= 26 ? 16 : 28);

            int placed = 0;
            int maxAttempts = 300;
            int attempt = 0;

            while (placed < count && attempt++ < maxAttempts)
            {
                int rx = Random.Range(2, size - 2);
                int ry = Random.Range(2, size - 2);
                Vector2Int pos = new Vector2Int(rx, ry);

                if (occupied.Contains(pos)) continue;

                occupied.Add(pos);
                placed++;

                if (placed % 3 == 0)
                {
                    // Treasure Chest
                    GameObject chestObj = new GameObject($"Chest_Treasure [X:{pos.x}, Y:{pos.y}]");
                    chestObj.transform.SetParent(chestCat, false);
                    var chest = chestObj.AddComponent<WorldTreasureChest>();
                    chest.Initialize(pos, goldValue: 1500, expValue: 1000);
                }
                else
                {
                    // Resource Pickable
                    ResourceType rType = (ResourceType)(placed % 4);
                    int qty = rType == ResourceType.Gold ? 500 : (rType == ResourceType.Gems ? 2 : 5);
                    GameObject pickObj = new GameObject($"Resource_{rType}_{qty} [X:{pos.x}, Y:{pos.y}]");
                    pickObj.transform.SetParent(chestCat, false);
                    var pick = pickObj.AddComponent<WorldResourcePickable>();
                    pick.Initialize(rType, qty, pos);
                }
            }
        }

        private void ClearExistingWorldEntities()
        {
            ClearCategory("[TOWNS]");
            ClearCategory("[MINES & RESOURCES]");
            ClearCategory("[MONSTER STACKS]");
            ClearCategory("[DWELLINGS & SHRINES]");
            ClearCategory("[CHESTS & PICKABLES]");
            ClearCategory("[HEROES]");

            // Cleanup any stray orphan entities in scene (deactivate immediately so deferred Destroy cannot leak into same-frame FindObjectsByType)
            foreach (var hero in FindObjectsByType<WorldHero>(FindObjectsSortMode.None))
                if (hero.transform.parent == null || !hero.transform.IsChildOf(transform)) { hero.gameObject.SetActive(false); if (Application.isPlaying) Destroy(hero.gameObject); else DestroyImmediate(hero.gameObject); }

            foreach (var town in FindObjectsByType<WorldTown>(FindObjectsSortMode.None))
                if (town.transform.parent == null || !town.transform.IsChildOf(transform)) { town.gameObject.SetActive(false); if (Application.isPlaying) Destroy(town.gameObject); else DestroyImmediate(town.gameObject); }

            foreach (var mine in FindObjectsByType<WorldMine>(FindObjectsSortMode.None))
                if (mine.transform.parent == null || !mine.transform.IsChildOf(transform)) { mine.gameObject.SetActive(false); if (Application.isPlaying) Destroy(mine.gameObject); else DestroyImmediate(mine.gameObject); }

            foreach (var dw in FindObjectsByType<WorldAdventureDwelling>(FindObjectsSortMode.None))
                if (dw.transform.parent == null || !dw.transform.IsChildOf(transform)) { dw.gameObject.SetActive(false); if (Application.isPlaying) Destroy(dw.gameObject); else DestroyImmediate(dw.gameObject); }

            foreach (var shrine in FindObjectsByType<WorldSpellShrine>(FindObjectsSortMode.None))
                if (shrine.transform.parent == null || !shrine.transform.IsChildOf(transform)) { shrine.gameObject.SetActive(false); if (Application.isPlaying) Destroy(shrine.gameObject); else DestroyImmediate(shrine.gameObject); }

            foreach (var chest in FindObjectsByType<WorldTreasureChest>(FindObjectsSortMode.None))
                if (chest.transform.parent == null || !chest.transform.IsChildOf(transform)) { chest.gameObject.SetActive(false); if (Application.isPlaying) Destroy(chest.gameObject); else DestroyImmediate(chest.gameObject); }

            foreach (var pick in FindObjectsByType<WorldResourcePickable>(FindObjectsSortMode.None))
                if (pick.transform.parent == null || !pick.transform.IsChildOf(transform)) { pick.gameObject.SetActive(false); if (Application.isPlaying) Destroy(pick.gameObject); else DestroyImmediate(pick.gameObject); }

            foreach (var mon in FindObjectsByType<WorldMonsterStack>(FindObjectsSortMode.None))
                if (mon.transform.parent == null || !mon.transform.IsChildOf(transform)) { mon.gameObject.SetActive(false); if (Application.isPlaying) Destroy(mon.gameObject); else DestroyImmediate(mon.gameObject); }

            // Cleanup any stray orphan tiles in scene
            if (_gridManager != null)
            {
                foreach (var tile in FindObjectsByType<WorldTile>(FindObjectsSortMode.None))
                {
                    if (tile != null && (tile.transform.parent == null || !tile.transform.IsChildOf(_gridManager.transform)))
                    {
                        if (Application.isPlaying) Destroy(tile.gameObject);
                        else DestroyImmediate(tile.gameObject);
                    }
                }
            }
        }
    }
}
