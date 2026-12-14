using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using HommClone.Creatures;
using HommClone.Towns;
using HommClone.World.SaveSerialization;

namespace HommClone.World
{
    [Serializable]
    public class ArmySlotSaveData
    {
        public string creatureName;
        public int count;

        public ArmySlotSaveData() { }
        public ArmySlotSaveData(string name, int count)
        {
            this.creatureName = name;
            this.count = count;
        }
    }

    [Serializable]
    public class SecondarySkillSaveData
    {
        public string skillType;
        public int rank;
    }

    [Serializable]
    public class HeroSaveData
    {
        public string heroName;
        public Faction faction;
        public string nativeTownId;
        public float maxMovementPoints;
        public float currentMovementPoints;
        public int level;
        public int currentXP;
        public int xpToNextLevel;
        public int attack;
        public int defense;
        public int spellPower;
        public int knowledge;
        public Vector2Int worldPosition;
        public bool isDead;
        public int adventureSkillTokens;
        public List<ArmySlotSaveData> army = new List<ArmySlotSaveData>();
        public List<SecondarySkillSaveData> secondarySkills = new List<SecondarySkillSaveData>();
        public List<string> unlockedAdventureSkills = new List<string>();
        public List<string> unlockedPerks = new List<string>();
        public List<string> knownSpells = new List<string>();
        public List<string> equippedArtifactIds = new List<string>();
        public List<string> backpackArtifactIds = new List<string>();
    }

    [Serializable]
    public class TownSaveData
    {
        public string townId;
        public string townName;
        public Faction faction;
        public int ownerPlayerIndex;
        public Vector2Int gridPosition;
        public bool hasBuiltToday;
        public List<string> builtBuildingIds = new List<string>();
        public List<DwellingReserveDto> dwellingReserves = new List<DwellingReserveDto>();
        public List<ArmySlotSaveData> garrisonArmy = new List<ArmySlotSaveData>();
    }

    [Serializable]
    public class TileSaveData
    {
        public int x;
        public int y;
        public WorldTileType terrainType;
    }

    [Serializable]
    public class GameSaveData
    {
        public string saveName = "QuickSave";
        public string timestamp = "";
        public string gameMode = "Hotseat";
        public int mapSize = 26;
        public int seed = 12345;
        public WorldMapPreset mapPreset = WorldMapPreset.Medium;
        public WorldMapTemplateType mapTemplate = WorldMapTemplateType.BorderedLands;

        public int currentDay = 1;
        public int currentWeek = 1;
        public int currentMonth = 1;
        public int activePlayerIndex = 1;

        public HeroSaveData player1Hero = new HeroSaveData();
        public HeroSaveData player2Hero = new HeroSaveData();
        public PlayerResources player1Resources = new PlayerResources();
        public PlayerResources player2Resources = new PlayerResources();

        public List<TownSaveData> worldTowns = new List<TownSaveData>();
        public List<GameDataManager.SavedMineData> savedMines = new List<GameDataManager.SavedMineData>();
        public List<GameDataManager.SavedDwellingData> savedDwellings = new List<GameDataManager.SavedDwellingData>();
        public List<Vector2Int> collectedChests = new List<Vector2Int>();
        public List<Vector2Int> collectedPickables = new List<Vector2Int>();
        public List<Vector2Int> collectedArtifacts = new List<Vector2Int>();
        public List<string> visitedLandmarks = new List<string>();
        public List<Vector2Int> defeatedMonsters = new List<Vector2Int>();
        public List<TileSaveData> tileDataList = new List<TileSaveData>();
        public string p1ExploredFog = "";
        public string p2ExploredFog = "";
    }

    [Serializable]
    public class SaveMetadata
    {
        public string saveName;
        public string fileName;
        public string timestamp;
        public string gameMode;
        public int day;
        public int week;
        public int month;
        public string p1HeroName;
        public string p2HeroName;
        public WorldMapPreset mapPreset;
    }

    /// <summary>
    /// Handles full JSON serialization, loading, and file management for saved games.
    /// </summary>
    public static class SaveSystem
    {
        private static string SavesDirectoryPath => Path.Combine(Application.persistentDataPath, "Saves");

        public static string EnsureSavesDirectory()
        {
            string dir = SavesDirectoryPath;
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            return dir;
        }

        public static GameSaveData CreateSaveDataSnapshot(string saveName = "QuickSave")
        {
            var gdm = GameDataManager.GetOrCreateInstance();
            if (gdm == null) return null;

            // Update heroes positions from actual active scene instances before saving
            var reg = WorldEntityRegistry.Instance;
            if (reg != null)
            {
                reg.EnsureSceneSyncedOnce();
                var heroes = reg.Heroes;
                for (int i = 0; i < heroes.Count; i++)
                {
                    var h = heroes[i];
                    if (h == null) continue;
                    if (h.PlayerIndex == 1 && gdm.player1Hero != null && h.GridPosition != Vector2Int.zero)
                    {
                        gdm.player1Hero.worldPosition = h.GridPosition;
                    }
                    else if (h.PlayerIndex == 2 && gdm.player2Hero != null && h.GridPosition != Vector2Int.zero)
                    {
                        gdm.player2Hero.worldPosition = h.GridPosition;
                    }
                }
            }
            else
            {
                WorldHero[] sceneHeroes = UnityEngine.Object.FindObjectsByType<WorldHero>(FindObjectsSortMode.None);
                foreach (var h in sceneHeroes)
                {
                    if (h == null) continue;
                    if (h.PlayerIndex == 1 && gdm.player1Hero != null && h.GridPosition != Vector2Int.zero)
                    {
                        gdm.player1Hero.worldPosition = h.GridPosition;
                    }
                    else if (h.PlayerIndex == 2 && gdm.player2Hero != null && h.GridPosition != Vector2Int.zero)
                    {
                        gdm.player2Hero.worldPosition = h.GridPosition;
                    }
                }
            }

            GameSaveData data = new GameSaveData
            {
                saveName = saveName,
                timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                gameMode = gdm.gameMode.ToString(),
                mapSize = gdm.selectedMapSize,
                seed = gdm.customSeed,
                mapPreset = gdm.selectedMapPreset,
                mapTemplate = gdm.selectedMapTemplate,
                currentDay = gdm.currentDay,
                currentWeek = gdm.currentWeek,
                currentMonth = gdm.currentMonth,
                activePlayerIndex = gdm.activePlayerIndex,
                player1Resources = CloneResources(gdm.player1Resources),
                player2Resources = CloneResources(gdm.player2Resources),
                savedMines = new List<GameDataManager.SavedMineData>(gdm.savedMines ?? new List<GameDataManager.SavedMineData>()),
                savedDwellings = CloneSavedDwellings(gdm.savedDwellings),
                collectedChests = new List<Vector2Int>(gdm.collectedChests ?? new List<Vector2Int>()),
                collectedPickables = new List<Vector2Int>(gdm.collectedPickables ?? new List<Vector2Int>()),
                collectedArtifacts = new List<Vector2Int>(gdm.collectedArtifacts ?? new List<Vector2Int>()),
                visitedLandmarks = new List<string>(gdm.visitedLandmarks ?? new List<string>()),
                defeatedMonsters = new List<Vector2Int>(gdm.defeatedMonsters ?? new List<Vector2Int>())
            };

            // Snapshot live scene adventure dwellings (syncs to both save snapshot and GameDataManager)
            WorldAdventureDwelling[] sceneDwellings = UnityEngine.Object.FindObjectsByType<WorldAdventureDwelling>(FindObjectsSortMode.None);
            foreach (var dw in sceneDwellings)
            {
                if (dw == null) continue;
                int safeCount = Mathf.Max(0, dw.AvailableCount);
                gdm.SaveDwellingCount(dw.GridPosition, safeCount);
                var existing = data.savedDwellings.Find(d => d != null && d.gridPosition == dw.GridPosition);
                if (existing != null)
                {
                    existing.availableCount = safeCount;
                }
                else
                {
                    data.savedDwellings.Add(new GameDataManager.SavedDwellingData
                    {
                        gridPosition = dw.GridPosition,
                        availableCount = safeCount
                    });
                }
            }

            // Save Fog of War
            var fogManager = WorldFogOfWarManager.Instance;
            if (fogManager != null)
            {
                data.p1ExploredFog = fogManager.GetExploredString(1);
                data.p2ExploredFog = fogManager.GetExploredString(2);
            }

            // Convert Heroes
            data.player1Hero = ConvertHeroToSave(gdm.player1Hero);
            data.player2Hero = ConvertHeroToSave(gdm.player2Hero);

            // Convert Towns
            data.worldTowns = new List<TownSaveData>();
            if (gdm.worldTowns != null)
            {
                foreach (var town in gdm.worldTowns)
                {
                    if (town == null) continue;
                    TownSaveData tData = new TownSaveData
                    {
                        townId = town.townId,
                        townName = town.townName,
                        faction = town.faction,
                        ownerPlayerIndex = town.ownerPlayerIndex,
                        gridPosition = town.gridPosition,
                        hasBuiltToday = town.hasBuiltToday,
                        builtBuildingIds = new List<string>(town.builtBuildingIds ?? new List<string>()),
                        dwellingReserves = ConvertDwellingReservesToSave(town.dwellingReserves),
                        garrisonArmy = new List<ArmySlotSaveData>()
                    };

                    if (town.garrisonArmy != null)
                    {
                        foreach (var slot in town.garrisonArmy)
                        {
                            if (slot != null && slot.creatureData != null && slot.count > 0)
                            {
                                tData.garrisonArmy.Add(new ArmySlotSaveData(slot.creatureData.CreatureName, slot.count));
                            }
                            else
                            {
                                tData.garrisonArmy.Add(new ArmySlotSaveData("", 0));
                            }
                        }
                    }

                    data.worldTowns.Add(tData);
                }
            }

            // Keep tileDataList empty for schema compatibility (maps reconstruct deterministically from seed + preset/size/template)
            data.tileDataList = new List<TileSaveData>();

            return data;
        }

        public static bool SaveGame(string saveName = "QuickSave")
        {
            try
            {
                EnsureSavesDirectory();
                GameSaveData data = CreateSaveDataSnapshot(saveName);
                if (data == null) return false;

                string json = JsonUtility.ToJson(data, true);
                string filePath = Path.Combine(SavesDirectoryPath, $"{saveName}.json");
                File.WriteAllText(filePath, json);

                Debug.Log($"[SaveSystem] Successfully saved game '{saveName}' to {filePath}");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveSystem] Error saving game '{saveName}': {ex.Message}");
                return false;
            }
        }

        public static bool LoadGame(string saveName)
        {
            try
            {
                string filePath = Path.Combine(SavesDirectoryPath, $"{saveName}.json");
                if (!File.Exists(filePath))
                {
                    Debug.LogWarning($"[SaveSystem] Save file not found: {filePath}");
                    return false;
                }

                string json = File.ReadAllText(filePath);
                GameSaveData data = JsonUtility.FromJson<GameSaveData>(json);
                if (data == null) return false;

                var gdm = GameDataManager.GetOrCreateInstance();
                if (gdm == null) return false;

                // Load Settings
                gdm.isGameLoadedFromSave = true;
                gdm.loadedSaveData = data;
                gdm.isReturningFromBattle = false;
                gdm.ClearPendingSiege();
                gdm.selectedMapPreset = data.mapPreset;
                gdm.selectedMapSize = data.mapSize > 0 ? data.mapSize : (int)data.mapPreset;
                gdm.selectedMapTemplate = data.mapTemplate;
                gdm.customSeed = data.seed;
                gdm.cachedMapBlueprint = null;
                gdm.currentDay = data.currentDay;
                gdm.currentWeek = data.currentWeek;
                gdm.currentMonth = data.currentMonth;
                gdm.activePlayerIndex = data.activePlayerIndex;
                gdm.player1Resources = CloneResources(data.player1Resources);
                gdm.player2Resources = CloneResources(data.player2Resources);
                gdm.savedMines = new List<GameDataManager.SavedMineData>(data.savedMines ?? new List<GameDataManager.SavedMineData>());
                gdm.savedDwellings = CloneSavedDwellings(data.savedDwellings);
                gdm.collectedChests = new List<Vector2Int>(data.collectedChests ?? new List<Vector2Int>());
                gdm.collectedPickables = new List<Vector2Int>(data.collectedPickables ?? new List<Vector2Int>());
                gdm.collectedArtifacts = new List<Vector2Int>(data.collectedArtifacts ?? new List<Vector2Int>());
                gdm.visitedLandmarks = new List<string>(data.visitedLandmarks ?? new List<string>());
                gdm.defeatedMonsters = new List<Vector2Int>(data.defeatedMonsters ?? new List<Vector2Int>());
                gdm.InvalidateDeltaCaches();

                // Restore Heroes
                RestoreHeroFromSave(gdm.player1Hero, data.player1Hero);
                RestoreHeroFromSave(gdm.player2Hero, data.player2Hero);
                if (gdm.player1Hero != null) gdm.player1Faction = gdm.player1Hero.faction;
                if (gdm.player2Hero != null) gdm.player2Faction = gdm.player2Hero.faction;

                // Restore Towns
                if (gdm.worldTowns == null) gdm.worldTowns = new List<TownData>();
                gdm.worldTowns.Clear();
                var allCreatures = GetAllCreatures();
                if (data.worldTowns != null)
                {
                    foreach (var tData in data.worldTowns)
                    {
                        if (tData == null) continue;
                        gdm.worldTowns.Add(RestoreTownFromSave(tData, allCreatures));
                    }
                }

                Debug.Log($"[SaveSystem] Loaded save '{saveName}'. Transitioning to WorldMapScene...");
                SceneManager.LoadScene("WorldMapScene");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveSystem] Error loading game '{saveName}': {ex.Message}");
                return false;
            }
        }

        public static List<SaveMetadata> GetAvailableSaves()
        {
            List<SaveMetadata> list = new List<SaveMetadata>();
            try
            {
                EnsureSavesDirectory();
                string[] files = Directory.GetFiles(SavesDirectoryPath, "*.json");
                foreach (var file in files)
                {
                    try
                    {
                        string json = File.ReadAllText(file);
                        GameSaveData data = JsonUtility.FromJson<GameSaveData>(json);
                        if (data != null)
                        {
                            list.Add(new SaveMetadata
                            {
                                saveName = data.saveName,
                                fileName = Path.GetFileNameWithoutExtension(file),
                                timestamp = data.timestamp,
                                gameMode = data.gameMode,
                                day = data.currentDay,
                                week = data.currentWeek,
                                month = data.currentMonth,
                                p1HeroName = data.player1Hero != null ? data.player1Hero.heroName : "Knight",
                                p2HeroName = data.player2Hero != null ? data.player2Hero.heroName : "Necromancer",
                                mapPreset = data.mapPreset
                            });
                        }
                    }
                    catch { }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveSystem] Error getting saves: {ex.Message}");
            }
            return list;
        }

        public static bool DeleteSave(string saveName)
        {
            try
            {
                string filePath = Path.Combine(SavesDirectoryPath, $"{saveName}.json");
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                    return true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveSystem] Error deleting save: {ex.Message}");
            }
            return false;
        }

        public static void ClearQuickSave()
        {
            DeleteSave("QuickSave");
        }

        public static string GetCurrentGameStateJson()
        {
            try
            {
                GameSaveData snapshot = CreateSaveDataSnapshot("NetworkSync");
                return JsonUtility.ToJson(snapshot);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveSystem] Error creating Game State JSON: {ex.Message}");
                return "";
            }
        }

        public static bool ApplyGameStateFromJson(string json)
        {
            try
            {
                if (string.IsNullOrEmpty(json)) return false;
                GameSaveData data = JsonUtility.FromJson<GameSaveData>(json);
                if (data == null) return false;

                var gdm = GameDataManager.GetOrCreateInstance();
                if (gdm == null) return false;

                // Load Settings
                gdm.selectedMapPreset = data.mapPreset;
                gdm.selectedMapSize = data.mapSize > 0 ? data.mapSize : (int)data.mapPreset;
                gdm.selectedMapTemplate = data.mapTemplate;
                gdm.customSeed = data.seed;
                gdm.currentDay = data.currentDay;
                gdm.currentWeek = data.currentWeek;
                gdm.currentMonth = data.currentMonth;
                gdm.activePlayerIndex = data.activePlayerIndex;
                gdm.player1Resources = CloneResources(data.player1Resources);
                gdm.player2Resources = CloneResources(data.player2Resources);
                gdm.savedMines = new List<GameDataManager.SavedMineData>(data.savedMines ?? new List<GameDataManager.SavedMineData>());
                gdm.savedDwellings = CloneSavedDwellings(data.savedDwellings);
                gdm.collectedChests = new List<Vector2Int>(data.collectedChests ?? new List<Vector2Int>());
                gdm.collectedPickables = new List<Vector2Int>(data.collectedPickables ?? new List<Vector2Int>());
                gdm.collectedArtifacts = new List<Vector2Int>(data.collectedArtifacts ?? new List<Vector2Int>());
                gdm.visitedLandmarks = new List<string>(data.visitedLandmarks ?? new List<string>());
                gdm.defeatedMonsters = new List<Vector2Int>(data.defeatedMonsters ?? new List<Vector2Int>());
                gdm.InvalidateDeltaCaches();

                // Restore Heroes
                RestoreHeroFromSave(gdm.player1Hero, data.player1Hero);
                RestoreHeroFromSave(gdm.player2Hero, data.player2Hero);
                if (gdm.player1Hero != null) gdm.player1Faction = gdm.player1Hero.faction;
                if (gdm.player2Hero != null) gdm.player2Faction = gdm.player2Hero.faction;

                // Restore Towns
                if (gdm.worldTowns == null) gdm.worldTowns = new List<TownData>();
                gdm.worldTowns.Clear();
                var allCreatures = GetAllCreatures();
                if (data.worldTowns != null)
                {
                    foreach (var tData in data.worldTowns)
                    {
                        if (tData == null) continue;
                        gdm.worldTowns.Add(RestoreTownFromSave(tData, allCreatures));
                    }
                }

                // If map not generated or seed/preset differs, generate map preserving synced town state
                var mapGen = WorldMapGenerator.Instance ?? UnityEngine.Object.FindFirstObjectByType<WorldMapGenerator>();
                if (mapGen != null && (!mapGen.HasGeneratedMap || mapGen.CurrentSeed != data.seed || mapGen.CurrentPreset != data.mapPreset))
                {
                    Debug.Log($"[SaveSystem] Generating map to match Host seed: {data.seed} (Preset: {data.mapPreset})");
                    mapGen.GenerateMap(data.mapPreset, data.seed, preserveExistingTownData: true);
                }

                // Synchronize World Map Scene Entities (Heroes, Towns, Mines, Chests, Pickables, Monsters, Fog)
                SynchronizeWorldEntities(data, gdm);

                var mapMan = WorldMapManager.Instance ?? UnityEngine.Object.FindFirstObjectByType<WorldMapManager>();
                if (mapMan != null)
                {
                    mapMan.FocusCameraOnActiveHero();
                    mapMan.UpdateUI();
                }

                Debug.Log($"[SaveSystem] Applied Game State JSON: Day {data.currentDay}, Active Player: {data.activePlayerIndex}");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveSystem] Error applying game state from json: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Host-authoritative merge for a Client (Player 2) turn submission.
        /// Merges ONLY Player 2's resources, hero, P2-owned towns, P2 fog, and monotonic world deltas
        /// while preserving Host-owned calendar, map configuration, Player 1 hero/resources/towns/fog.
        /// </summary>
        public static bool MergeClientTurnStateFromJson(string json, int clientPlayerIndex = 2)
        {
            try
            {
                if (string.IsNullOrEmpty(json) || clientPlayerIndex != 2) return false;
                GameSaveData data = JsonUtility.FromJson<GameSaveData>(json);
                if (data == null) return false;

                var gdm = GameDataManager.GetOrCreateInstance();
                if (gdm == null) return false;

                MergeClientTurnDataOnly(data, gdm, clientPlayerIndex);
                SynchronizeClientTurnEntities(data, gdm, clientPlayerIndex);

                Debug.Log($"[SaveSystem] Merged Client (P{clientPlayerIndex}) turn state onto Host (Host Day {gdm.currentDay}, Active Player {gdm.activePlayerIndex}).");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveSystem] Error merging client turn state from json: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Applies pre-PvP battle synchronization directly into GameDataManager before loading BattleScene,
        /// avoiding redundant WorldMap tile regeneration right before scene unload.
        /// When received by Host from Client, merges ONLY Player 2 state (Host-authoritative).
        /// When received by Client from Host, applies Host's full authoritative state.
        /// </summary>
        public static bool ApplyPreBattleSyncFromJson(string json, bool isFromClient, int clientPlayerIndex = 2)
        {
            try
            {
                if (string.IsNullOrEmpty(json)) return false;
                GameSaveData data = JsonUtility.FromJson<GameSaveData>(json);
                if (data == null) return false;

                var gdm = GameDataManager.GetOrCreateInstance();
                if (gdm == null) return false;

                if (isFromClient)
                {
                    if (clientPlayerIndex != 2) return false;
                    MergeClientTurnDataOnly(data, gdm, clientPlayerIndex);
                    if (!string.IsNullOrEmpty(data.p2ExploredFog) && WorldFogOfWarManager.Instance != null)
                    {
                        WorldFogOfWarManager.Instance.LoadExploredString(clientPlayerIndex, data.p2ExploredFog);
                    }
                    Debug.Log($"[SaveSystem] Applied pre-PvP Client (P{clientPlayerIndex}) merge onto Host.");
                    return true;
                }

                gdm.selectedMapPreset = data.mapPreset;
                gdm.selectedMapSize = data.mapSize > 0 ? data.mapSize : (int)data.mapPreset;
                gdm.selectedMapTemplate = data.mapTemplate;
                gdm.customSeed = data.seed;
                gdm.currentDay = data.currentDay;
                gdm.currentWeek = data.currentWeek;
                gdm.currentMonth = data.currentMonth;
                gdm.activePlayerIndex = data.activePlayerIndex;
                gdm.player1Resources = CloneResources(data.player1Resources);
                gdm.player2Resources = CloneResources(data.player2Resources);
                gdm.savedMines = new List<GameDataManager.SavedMineData>(data.savedMines ?? new List<GameDataManager.SavedMineData>());
                gdm.savedDwellings = CloneSavedDwellings(data.savedDwellings);
                gdm.collectedChests = new List<Vector2Int>(data.collectedChests ?? new List<Vector2Int>());
                gdm.collectedPickables = new List<Vector2Int>(data.collectedPickables ?? new List<Vector2Int>());
                gdm.collectedArtifacts = new List<Vector2Int>(data.collectedArtifacts ?? new List<Vector2Int>());
                gdm.visitedLandmarks = new List<string>(data.visitedLandmarks ?? new List<string>());
                gdm.defeatedMonsters = new List<Vector2Int>(data.defeatedMonsters ?? new List<Vector2Int>());
                gdm.InvalidateDeltaCaches();

                RestoreHeroFromSave(gdm.player1Hero, data.player1Hero);
                RestoreHeroFromSave(gdm.player2Hero, data.player2Hero);
                if (gdm.player1Hero != null) gdm.player1Faction = gdm.player1Hero.faction;
                if (gdm.player2Hero != null) gdm.player2Faction = gdm.player2Hero.faction;

                if (gdm.worldTowns == null) gdm.worldTowns = new List<TownData>();
                gdm.worldTowns.Clear();
                var allCreatures = GetAllCreatures();
                if (data.worldTowns != null)
                {
                    foreach (var tData in data.worldTowns)
                    {
                        if (tData == null) continue;
                        gdm.worldTowns.Add(RestoreTownFromSave(tData, allCreatures));
                    }
                }

                if (WorldFogOfWarManager.Instance != null)
                {
                    if (!string.IsNullOrEmpty(data.p1ExploredFog)) WorldFogOfWarManager.Instance.LoadExploredString(1, data.p1ExploredFog);
                    if (!string.IsNullOrEmpty(data.p2ExploredFog)) WorldFogOfWarManager.Instance.LoadExploredString(2, data.p2ExploredFog);
                }

                Debug.Log($"[SaveSystem] Applied pre-PvP Host authoritative state on Client (Day {data.currentDay}, Active P{data.activePlayerIndex}).");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveSystem] Error applying pre-battle sync from json: {ex.Message}");
                return false;
            }
        }

        private static void MergeClientTurnDataOnly(GameSaveData data, GameDataManager gdm, int clientPlayerIndex)
        {
            // 1. Merge Player 2 Resources only
            if (data.player2Resources != null)
            {
                if (gdm.player2Resources == null) gdm.player2Resources = new PlayerResources();
                gdm.player2Resources.gold = data.player2Resources.gold;
                gdm.player2Resources.wood = data.player2Resources.wood;
                gdm.player2Resources.ore = data.player2Resources.ore;
                gdm.player2Resources.gems = data.player2Resources.gems;
            }

            // 2. Merge Player 2 Hero only
            if (data.player2Hero != null)
            {
                RestoreHeroFromSave(gdm.player2Hero, data.player2Hero);
                if (gdm.player2Hero != null) gdm.player2Faction = gdm.player2Hero.faction;
            }

            // 3. Merge Towns owned by Player 2 (or neutral towns claimed by Player 2); never overwrite Player 1 towns
            if (data.worldTowns != null && gdm.worldTowns != null)
            {
                var allCreatures = GetAllCreatures();
                foreach (var tData in data.worldTowns)
                {
                    if (tData == null || string.IsNullOrEmpty(tData.townId)) continue;
                    var existingTown = gdm.worldTowns.Find(t => t != null && t.townId == tData.townId);
                    if (existingTown == null) continue;

                    bool isClientOwned = existingTown.ownerPlayerIndex == clientPlayerIndex;
                    bool isNeutralClaimedByClient = existingTown.ownerPlayerIndex == 0 && tData.ownerPlayerIndex == clientPlayerIndex;
                    if (!isClientOwned && !isNeutralClaimedByClient) continue;

                    existingTown.ownerPlayerIndex = clientPlayerIndex;
                    existingTown.hasBuiltToday = tData.hasBuiltToday;
                    existingTown.builtBuildingIds = new List<string>(tData.builtBuildingIds ?? new List<string>());
                    existingTown.dwellingReserves = RestoreDwellingReservesFromSave(tData.dwellingReserves);

                    if (tData.garrisonArmy != null && tData.garrisonArmy.Count > 0)
                    {
                        existingTown.garrisonArmy = new List<ArmySlot>();
                        foreach (var gSlot in tData.garrisonArmy)
                        {
                            if (gSlot == null)
                            {
                                existingTown.garrisonArmy.Add(new ArmySlot(null, 0));
                                continue;
                            }
                            var cData = !string.IsNullOrEmpty(gSlot.creatureName)
                                ? allCreatures.Find(c => c != null && c.CreatureName == gSlot.creatureName)
                                : null;
                            existingTown.garrisonArmy.Add(new ArmySlot(cData, gSlot.count));
                        }
                    }
                }
            }

            // 4. Merge world deltas monotonically (union removals; only accept mines claimed by Player 2)
            if (data.collectedChests != null)
            {
                foreach (var pos in data.collectedChests)
                {
                    gdm.MarkChestCollected(pos);
                }
            }

            if (data.collectedPickables != null)
            {
                foreach (var pos in data.collectedPickables)
                {
                    gdm.MarkPickableCollected(pos);
                }
            }

            if (data.collectedArtifacts != null)
            {
                foreach (var pos in data.collectedArtifacts)
                {
                    gdm.MarkArtifactCollected(pos);
                }
            }

            if (data.visitedLandmarks != null)
            {
                foreach (var key in data.visitedLandmarks)
                {
                    gdm.MarkLandmarkVisited(key);
                }
            }

            if (data.defeatedMonsters != null)
            {
                foreach (var pos in data.defeatedMonsters)
                {
                    gdm.MarkMonsterDefeated(pos);
                }
            }

            if (data.savedMines != null)
            {
                foreach (var mine in data.savedMines)
                {
                    if (mine != null && mine.ownerPlayerIndex == clientPlayerIndex)
                    {
                        gdm.SaveMineOwner(mine.gridPosition, clientPlayerIndex);
                    }
                }
            }

            if (data.savedDwellings != null)
            {
                if (gdm.savedDwellings == null) gdm.savedDwellings = new List<GameDataManager.SavedDwellingData>();
                foreach (var dw in data.savedDwellings)
                {
                    if (dw == null) continue;
                    int incomingCount = Mathf.Max(0, dw.availableCount);
                    var existing = gdm.savedDwellings.Find(d => d != null && d.gridPosition == dw.gridPosition);
                    if (existing != null)
                    {
                        existing.availableCount = Mathf.Min(Mathf.Max(0, existing.availableCount), incomingCount);
                    }
                    else
                    {
                        gdm.savedDwellings.Add(new GameDataManager.SavedDwellingData
                        {
                            gridPosition = dw.gridPosition,
                            availableCount = incomingCount
                        });
                    }
                }
                gdm.InvalidateDeltaCaches();
            }
        }

        private static void SynchronizeClientTurnEntities(GameSaveData data, GameDataManager gdm, int clientPlayerIndex)
        {
            if (data == null || gdm == null) return;

            // 1. Sync only Player 2 hero position/death in scene
            if (data.player2Hero != null)
            {
                WorldHero[] allHeroes = UnityEngine.Object.FindObjectsByType<WorldHero>(FindObjectsSortMode.None);
                foreach (var h in allHeroes)
                {
                    if (h == null || h.PlayerIndex != clientPlayerIndex) continue;

                    if (gdm.player2Hero != null && gdm.player2Hero.isDead)
                    {
                        UnityEngine.Object.Destroy(h.gameObject);
                    }
                    else if (data.player2Hero.worldPosition != new Vector2Int(-1, -1))
                    {
                        h.SetGridPosition(data.player2Hero.worldPosition);
                    }
                }
            }

            // 1b. Refresh scene towns owned by Player 2 (including newly claimed neutral towns)
            WorldTown[] allTowns = UnityEngine.Object.FindObjectsByType<WorldTown>(FindObjectsSortMode.None);
            foreach (var town in allTowns)
            {
                if (town == null) continue;
                var townData = gdm.GetTownById(town.TownId) ?? gdm.GetTownAtPosition(town.GridPosition);
                if (townData != null && townData.ownerPlayerIndex == clientPlayerIndex)
                {
                    town.RefreshFromGameData();
                }
            }

            // 2. Sync only mines claimed by Player 2
            if (data.savedMines != null)
            {
                WorldMine[] allMines = UnityEngine.Object.FindObjectsByType<WorldMine>(FindObjectsSortMode.None);
                foreach (var mine in allMines)
                {
                    if (mine == null) continue;
                    var saved = data.savedMines.Find(m => m != null && m.gridPosition == mine.GridPosition && m.ownerPlayerIndex == clientPlayerIndex);
                    if (saved != null)
                    {
                        mine.SetOwner(clientPlayerIndex);
                    }
                }
                UI.ResourceBarUI.Instance?.InvalidateMineCache();
            }

            // 2b. Sync adventure dwelling available counts monotonically (lowered when client recruited)
            if (gdm.savedDwellings != null && gdm.savedDwellings.Count > 0)
            {
                WorldAdventureDwelling[] allDwellings = UnityEngine.Object.FindObjectsByType<WorldAdventureDwelling>(FindObjectsSortMode.None);
                foreach (var dw in allDwellings)
                {
                    if (dw == null) continue;
                    var saved = gdm.savedDwellings.Find(d => d != null && d.gridPosition == dw.GridPosition);
                    if (saved != null)
                    {
                        int clamped = Mathf.Min(Mathf.Max(0, dw.AvailableCount), Mathf.Max(0, saved.availableCount));
                        dw.SetAvailableCount(clamped);
                        saved.availableCount = clamped;
                    }
                }
            }

            // 3. Remove newly collected chests, pickables, and defeated monsters
            if (gdm.collectedChests != null && gdm.collectedChests.Count > 0)
            {
                WorldTreasureChest[] allChests = UnityEngine.Object.FindObjectsByType<WorldTreasureChest>(FindObjectsSortMode.None);
                foreach (var chest in allChests)
                {
                    if (chest != null && gdm.collectedChests.Contains(chest.GridPosition))
                    {
                        UnityEngine.Object.Destroy(chest.gameObject);
                    }
                }
            }

            if (gdm.collectedPickables != null && gdm.collectedPickables.Count > 0)
            {
                WorldResourcePickable[] allPickables = UnityEngine.Object.FindObjectsByType<WorldResourcePickable>(FindObjectsSortMode.None);
                foreach (var pick in allPickables)
                {
                    if (pick != null && gdm.collectedPickables.Contains(pick.GridPosition))
                    {
                        UnityEngine.Object.Destroy(pick.gameObject);
                    }
                }
            }

            if (gdm.collectedArtifacts != null && gdm.collectedArtifacts.Count > 0)
            {
                WorldArtifactPickable[] allArts = UnityEngine.Object.FindObjectsByType<WorldArtifactPickable>(FindObjectsSortMode.None);
                foreach (var art in allArts)
                {
                    if (art != null && gdm.collectedArtifacts.Contains(art.GridPosition))
                    {
                        UnityEngine.Object.Destroy(art.gameObject);
                    }
                }
            }

            if (gdm.visitedLandmarks != null && gdm.visitedLandmarks.Count > 0)
            {
                WorldAdventureLandmark[] allLandmarks = UnityEngine.Object.FindObjectsByType<WorldAdventureLandmark>(FindObjectsSortMode.None);
                foreach (var lm in allLandmarks)
                {
                    if (lm != null && lm.LandmarkType == WorldLandmarkType.Campfire &&
                        gdm.IsLandmarkVisited(WorldAdventureLandmark.GetVisitKey(WorldLandmarkType.Campfire, lm.GridPosition, 0, gdm.currentWeek)))
                    {
                        lm.gameObject.SetActive(false);
                        UnityEngine.Object.Destroy(lm.gameObject);
                    }
                }
            }

            if (gdm.defeatedMonsters != null && gdm.defeatedMonsters.Count > 0)
            {
                WorldMonsterStack[] allMonsters = UnityEngine.Object.FindObjectsByType<WorldMonsterStack>(FindObjectsSortMode.None);
                foreach (var mon in allMonsters)
                {
                    if (mon != null && gdm.defeatedMonsters.Contains(mon.GridPosition))
                    {
                        UnityEngine.Object.Destroy(mon.gameObject);
                    }
                }
            }

            // 4. Sync only Player 2 Fog of War
            if (!string.IsNullOrEmpty(data.p2ExploredFog))
            {
                var fog = WorldFogOfWarManager.GetOrCreateInstance();
                if (fog != null)
                {
                    fog.LoadExploredString(clientPlayerIndex, data.p2ExploredFog);
                }
            }
        }

        private static void SynchronizeWorldEntities(GameSaveData data, GameDataManager gdm)
        {
            if (data == null) return;

            // 1. Sync Heroes positions and death state in scene
            WorldHero[] allHeroes = UnityEngine.Object.FindObjectsByType<WorldHero>(FindObjectsSortMode.None);
            foreach (var h in allHeroes)
            {
                if (h == null) continue;
                if (h.PlayerIndex == 1 && data.player1Hero != null)
                {
                    if (gdm != null && gdm.player1Hero != null && gdm.player1Hero.isDead)
                    {
                        UnityEngine.Object.Destroy(h.gameObject);
                    }
                    else
                    {
                        h.SetGridPosition(data.player1Hero.worldPosition);
                    }
                }
                else if (h.PlayerIndex == 2 && data.player2Hero != null)
                {
                    if (gdm != null && gdm.player2Hero != null && gdm.player2Hero.isDead)
                    {
                        UnityEngine.Object.Destroy(h.gameObject);
                    }
                    else
                    {
                        h.SetGridPosition(data.player2Hero.worldPosition);
                    }
                }
            }

            // 1b. Re-bind all scene towns to updated GameDataManager.worldTowns
            WorldTown[] allTowns = UnityEngine.Object.FindObjectsByType<WorldTown>(FindObjectsSortMode.None);
            foreach (var town in allTowns)
            {
                if (town != null)
                {
                    town.RefreshFromGameData();
                }
            }

            // 2. Sync Mines ownership
            if (data.savedMines != null)
            {
                WorldMine[] allMines = UnityEngine.Object.FindObjectsByType<WorldMine>(FindObjectsSortMode.None);
                foreach (var mine in allMines)
                {
                    if (mine == null) continue;
                    var saved = data.savedMines.Find(m => m != null && m.gridPosition == mine.GridPosition);
                    if (saved != null)
                    {
                        mine.SetOwner(saved.ownerPlayerIndex);
                    }
                }
            }
            UI.ResourceBarUI.Instance?.InvalidateMineCache();

            // 2b. Sync Adventure Dwellings available counts
            if (data.savedDwellings != null && data.savedDwellings.Count > 0)
            {
                WorldAdventureDwelling[] allDwellings = UnityEngine.Object.FindObjectsByType<WorldAdventureDwelling>(FindObjectsSortMode.None);
                foreach (var dw in allDwellings)
                {
                    if (dw == null) continue;
                    var saved = data.savedDwellings.Find(d => d != null && d.gridPosition == dw.GridPosition);
                    if (saved != null)
                    {
                        dw.SetAvailableCount(saved.availableCount);
                    }
                }
            }

            // 3. Remove Collected Chests & Pickables
            if (data.collectedChests != null)
            {
                WorldTreasureChest[] allChests = UnityEngine.Object.FindObjectsByType<WorldTreasureChest>(FindObjectsSortMode.None);
                foreach (var chest in allChests)
                {
                    if (chest != null && data.collectedChests.Contains(chest.GridPosition))
                    {
                        UnityEngine.Object.Destroy(chest.gameObject);
                    }
                }
            }

            if (data.collectedPickables != null)
            {
                WorldResourcePickable[] allPickables = UnityEngine.Object.FindObjectsByType<WorldResourcePickable>(FindObjectsSortMode.None);
                foreach (var pick in allPickables)
                {
                    if (pick != null && data.collectedPickables.Contains(pick.GridPosition))
                    {
                        UnityEngine.Object.Destroy(pick.gameObject);
                    }
                }
            }

            if (data.collectedArtifacts != null)
            {
                WorldArtifactPickable[] allArts = UnityEngine.Object.FindObjectsByType<WorldArtifactPickable>(FindObjectsSortMode.None);
                foreach (var art in allArts)
                {
                    if (art != null && data.collectedArtifacts.Contains(art.GridPosition))
                    {
                        UnityEngine.Object.Destroy(art.gameObject);
                    }
                }
            }

            if (data.visitedLandmarks != null && data.visitedLandmarks.Count > 0)
            {
                HashSet<string> visitedSet = new HashSet<string>(data.visitedLandmarks);
                WorldAdventureLandmark[] allLandmarks = UnityEngine.Object.FindObjectsByType<WorldAdventureLandmark>(FindObjectsSortMode.None);
                foreach (var lm in allLandmarks)
                {
                    if (lm != null && lm.LandmarkType == WorldLandmarkType.Campfire &&
                        visitedSet.Contains(WorldAdventureLandmark.GetVisitKey(WorldLandmarkType.Campfire, lm.GridPosition, 0, data.currentWeek)))
                    {
                        lm.gameObject.SetActive(false);
                        UnityEngine.Object.Destroy(lm.gameObject);
                    }
                }
            }

            // 4. Remove Defeated Monster Stacks
            if (data.defeatedMonsters != null)
            {
                WorldMonsterStack[] allMonsters = UnityEngine.Object.FindObjectsByType<WorldMonsterStack>(FindObjectsSortMode.None);
                foreach (var mon in allMonsters)
                {
                    if (mon != null && data.defeatedMonsters.Contains(mon.GridPosition))
                    {
                        UnityEngine.Object.Destroy(mon.gameObject);
                    }
                }
            }

            // 5. Restore Fog of War
            var fog = WorldFogOfWarManager.GetOrCreateInstance();
            if (fog != null)
            {
                if (!string.IsNullOrEmpty(data.p1ExploredFog)) fog.LoadExploredString(1, data.p1ExploredFog);
                if (!string.IsNullOrEmpty(data.p2ExploredFog)) fog.LoadExploredString(2, data.p2ExploredFog);
                fog.RefreshFogOfWar();
            }
        }

        private static List<GameDataManager.SavedDwellingData> CloneSavedDwellings(List<GameDataManager.SavedDwellingData> source)
        {
            var result = new List<GameDataManager.SavedDwellingData>();
            if (source == null) return result;
            foreach (var d in source)
            {
                if (d == null) continue;
                result.Add(new GameDataManager.SavedDwellingData
                {
                    gridPosition = d.gridPosition,
                    availableCount = Mathf.Max(0, d.availableCount)
                });
            }
            return result;
        }

        private static PlayerResources CloneResources(PlayerResources source)
        {
            if (source == null) return new PlayerResources();
            return new PlayerResources
            {
                gold = source.gold,
                wood = source.wood,
                ore = source.ore,
                gems = source.gems
            };
        }

        private static List<DwellingReserveDto> ConvertDwellingReservesToSave(List<DwellingReserveEntry> reserves)
        {
            var result = new List<DwellingReserveDto>();
            if (reserves == null) return SaveSerializationRules.CreateDefaultDwellingReserves();

            foreach (var entry in reserves)
            {
                if (entry == null) continue;
                result.Add(new DwellingReserveDto(entry.tier, entry.isUpgraded, SaveSerializationRules.ClampNonNegative(entry.availableCount)));
            }
            return SaveSerializationRules.NormalizeDwellingReserves(result);
        }

        private static List<DwellingReserveEntry> RestoreDwellingReservesFromSave(List<DwellingReserveDto> savedReserves)
        {
            var normalized = SaveSerializationRules.NormalizeDwellingReserves(savedReserves);
            var result = new List<DwellingReserveEntry>(normalized.Count);
            foreach (var entry in normalized)
            {
                result.Add(new DwellingReserveEntry(entry.tier, entry.isUpgraded, entry.availableCount));
            }
            return result;
        }

        private static TownData RestoreTownFromSave(TownSaveData tData, List<CreatureData> allCreatures)
        {
            TownData t = new TownData(tData.townId, tData.townName, tData.faction, tData.ownerPlayerIndex, tData.gridPosition)
            {
                hasBuiltToday = tData.hasBuiltToday,
                builtBuildingIds = new List<string>(tData.builtBuildingIds ?? new List<string>()),
                dwellingReserves = RestoreDwellingReservesFromSave(tData.dwellingReserves)
            };

            if (tData.garrisonArmy != null && tData.garrisonArmy.Count > 0)
            {
                t.garrisonArmy = new List<ArmySlot>();
                foreach (var gSlot in tData.garrisonArmy)
                {
                    if (gSlot == null)
                    {
                        t.garrisonArmy.Add(new ArmySlot(null, 0));
                        continue;
                    }
                    var cData = !string.IsNullOrEmpty(gSlot.creatureName)
                        ? allCreatures.Find(c => c != null && c.CreatureName == gSlot.creatureName)
                        : null;
                    t.garrisonArmy.Add(new ArmySlot(cData, gSlot.count));
                }
            }

            return t;
        }

        private static HeroSaveData ConvertHeroToSave(HeroData hero)
        {
            if (hero == null) return new HeroSaveData();
            int safeLevel = SaveSerializationRules.ClampLevel(hero.level);
            HeroSaveData s = new HeroSaveData
            {
                heroName = hero.heroName,
                faction = hero.faction,
                nativeTownId = hero.nativeTownId,
                maxMovementPoints = SaveSerializationRules.ResolveMaxMovementPoints(hero.maxMovementPoints),
                currentMovementPoints = hero.currentMovementPoints,
                level = safeLevel,
                currentXP = SaveSerializationRules.ClampNonNegative(hero.currentXP),
                xpToNextLevel = SaveSerializationRules.ResolveXpToNextLevel(hero.xpToNextLevel, safeLevel),
                attack = hero.attack,
                defense = hero.defense,
                spellPower = hero.spellPower,
                knowledge = hero.knowledge,
                worldPosition = hero.worldPosition,
                isDead = hero.isDead,
                adventureSkillTokens = SaveSerializationRules.ClampNonNegative(hero.adventureSkillTokens),
                unlockedAdventureSkills = new List<string>(hero.unlockedAdventureSkills ?? new List<string>()),
                unlockedPerks = new List<string>(hero.unlockedPerks ?? new List<string>())
            };

            if (hero.army != null)
            {
                foreach (var slot in hero.army)
                {
                    if (slot != null && slot.creatureData != null)
                    {
                        s.army.Add(new ArmySlotSaveData(slot.creatureData.CreatureName, slot.count));
                    }
                }
            }

            if (hero.secondarySkills != null)
            {
                foreach (var skill in hero.secondarySkills)
                {
                    if (skill != null)
                    {
                        s.secondarySkills.Add(new SecondarySkillSaveData { skillType = skill.type.ToString(), rank = (int)skill.rank });
                    }
                }
            }

            if (hero.knownSpells != null)
            {
                foreach (var spell in hero.knownSpells)
                {
                    if (spell != null) s.knownSpells.Add(spell.SpellName);
                }
            }

            if (hero.equippedArtifacts != null)
            {
                foreach (var a in hero.equippedArtifacts)
                {
                    if (a != null && !string.IsNullOrEmpty(a.id)) s.equippedArtifactIds.Add(a.id);
                }
            }

            if (hero.backpack != null)
            {
                foreach (var a in hero.backpack)
                {
                    if (a != null && !string.IsNullOrEmpty(a.id)) s.backpackArtifactIds.Add(a.id);
                }
            }

            return s;
        }

        public static List<CreatureData> GetAllCreatures()
        {
            List<CreatureData> list = new List<CreatureData>(Resources.LoadAll<CreatureData>(""));
            if (list.Count == 0)
            {
                list.AddRange(Resources.FindObjectsOfTypeAll<CreatureData>());
            }
#if UNITY_EDITOR
            if (list.Count == 0)
            {
                string[] guids = UnityEditor.AssetDatabase.FindAssets("t:CreatureData");
                foreach (string guid in guids)
                {
                    string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                    CreatureData c = UnityEditor.AssetDatabase.LoadAssetAtPath<CreatureData>(path);
                    if (c != null && !list.Contains(c)) list.Add(c);
                }
            }
#endif
            return list;
        }

        private static void RestoreHeroFromSave(HeroData hero, HeroSaveData s)
        {
            if (hero == null || s == null) return;
            int safeLevel = SaveSerializationRules.ClampLevel(s.level);
            hero.heroName = s.heroName;
            hero.faction = s.faction;
            hero.nativeTownId = s.nativeTownId;
            hero.maxMovementPoints = SaveSerializationRules.ResolveMaxMovementPoints(s.maxMovementPoints);
            hero.currentMovementPoints = s.currentMovementPoints < 0f ? 0f : s.currentMovementPoints;
            hero.level = safeLevel;
            hero.currentXP = SaveSerializationRules.ClampNonNegative(s.currentXP);
            hero.xpToNextLevel = SaveSerializationRules.ResolveXpToNextLevel(s.xpToNextLevel, safeLevel);
            hero.attack = s.attack;
            hero.defense = s.defense;
            hero.spellPower = s.spellPower;
            hero.knowledge = s.knowledge;
            hero.worldPosition = s.worldPosition;
            hero.isDead = s.isDead;
            hero.adventureSkillTokens = SaveSerializationRules.ClampNonNegative(s.adventureSkillTokens);
            hero.unlockedAdventureSkills = new List<string>(s.unlockedAdventureSkills ?? new List<string>());
            hero.unlockedPerks = new List<string>(s.unlockedPerks ?? new List<string>());

            // Reconnect Creature Data ScriptableObjects
            var allCreatures = GetAllCreatures();
            if (hero.army == null) hero.army = new List<ArmySlot>();
            hero.army.Clear();
            if (s.army != null)
            {
                foreach (var slotSave in s.army)
                {
                    if (slotSave == null || string.IsNullOrEmpty(slotSave.creatureName) || slotSave.count <= 0) continue;
                    var cData = allCreatures.Find(c => c != null && c.CreatureName == slotSave.creatureName);
                    if (cData != null)
                    {
                        hero.army.Add(new ArmySlot(cData, slotSave.count));
                    }
                }
            }

            // Restore Secondary Skills
            if (hero.secondarySkills == null) hero.secondarySkills = new List<HommClone.Heroes.SecondarySkillSlot>();
            hero.secondarySkills.Clear();
            if (s.secondarySkills != null)
            {
                foreach (var skSave in s.secondarySkills)
                {
                    if (skSave != null && Enum.TryParse<HommClone.Heroes.SecondarySkillType>(skSave.skillType, out var type))
                    {
                        hero.secondarySkills.Add(new HommClone.Heroes.SecondarySkillSlot(type, (HommClone.Heroes.SkillRank)skSave.rank));
                    }
                }
            }

            // Restore Spells
            var allSpells = new List<HommClone.Spells.Spell>(Resources.FindObjectsOfTypeAll<HommClone.Spells.Spell>());
            if (hero.knownSpells == null) hero.knownSpells = new List<HommClone.Spells.Spell>();
            hero.knownSpells.Clear();
            if (s.knownSpells != null)
            {
                foreach (var spName in s.knownSpells)
                {
                    var sp = allSpells.Find(spell => spell != null && spell.SpellName == spName);
                    if (sp != null) hero.knownSpells.Add(sp);
                }
            }

            // Restore Equipped & Backpack Artifacts using the same ArtifactData.id lookup
            var allArtifacts = HommClone.Artifacts.ArtifactCatalog.GetAllArtifacts();
            if (hero.equippedArtifacts == null) hero.equippedArtifacts = new List<HommClone.Artifacts.ArtifactData>();
            hero.equippedArtifacts.Clear();
            if (s.equippedArtifactIds != null)
            {
                foreach (var aId in s.equippedArtifactIds)
                {
                    if (string.IsNullOrEmpty(aId)) continue;
                    var art = allArtifacts.Find(a => a != null && a.id == aId);
                    if (art != null) hero.equippedArtifacts.Add(art);
                }
            }

            if (hero.backpack == null) hero.backpack = new List<HommClone.Artifacts.ArtifactData>();
            hero.backpack.Clear();
            if (s.backpackArtifactIds != null)
            {
                foreach (var aId in s.backpackArtifactIds)
                {
                    if (string.IsNullOrEmpty(aId)) continue;
                    var art = allArtifacts.Find(a => a != null && a.id == aId);
                    if (art != null) hero.backpack.Add(art);
                }
            }
        }
    }
}
