using System;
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
    /// Procedurally generates Heroes of Might & Magic V style adventure maps using
    /// WorldMapBlueprint + data-only WorldGridManager + 16x16 chunked WorldTerrainVisuals.
    /// Caches the active blueprint on GameDataManager for fast Battle-return reconstruction.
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
        }

        private void ApplyPersistedWorldState(GameDataManager gdm)
        {
            if (gdm == null) return;

            var reg = WorldEntityRegistry.GetOrCreateInstance();
            reg.EnsureSceneSyncedOnce();

            if (gdm.collectedChests != null && gdm.collectedChests.Count > 0)
            {
                for (int i = reg.Chests.Count - 1; i >= 0; i--)
                {
                    var c = reg.Chests[i];
                    if (c != null && gdm.IsChestCollected(c.GridPosition))
                    {
                        Destroy(c.gameObject);
                    }
                }
            }

            if (gdm.collectedPickables != null && gdm.collectedPickables.Count > 0)
            {
                for (int i = reg.Pickables.Count - 1; i >= 0; i--)
                {
                    var p = reg.Pickables[i];
                    if (p != null && gdm.IsPickableCollected(p.GridPosition))
                    {
                        Destroy(p.gameObject);
                    }
                }
            }

            if (gdm.collectedArtifacts != null && gdm.collectedArtifacts.Count > 0)
            {
                for (int i = reg.Artifacts.Count - 1; i >= 0; i--)
                {
                    var a = reg.Artifacts[i];
                    if (a != null && gdm.IsArtifactCollected(a.GridPosition))
                    {
                        Destroy(a.gameObject);
                    }
                }
            }

            if (gdm.visitedLandmarks != null && gdm.visitedLandmarks.Count > 0)
            {
                for (int i = reg.Landmarks.Count - 1; i >= 0; i--)
                {
                    var lm = reg.Landmarks[i];
                    if (lm != null && lm.LandmarkType == WorldLandmarkType.Campfire &&
                        gdm.IsLandmarkVisited(WorldAdventureLandmark.GetVisitKey(WorldLandmarkType.Campfire, lm.GridPosition, 0, gdm.currentWeek)))
                    {
                        lm.gameObject.SetActive(false);
                        Destroy(lm.gameObject);
                    }
                }
            }

            if (gdm.defeatedMonsters != null && gdm.defeatedMonsters.Count > 0)
            {
                for (int i = reg.Monsters.Count - 1; i >= 0; i--)
                {
                    var m = reg.Monsters[i];
                    if (m != null && gdm.IsMonsterDefeated(m.GridPosition))
                    {
                        Destroy(m.gameObject);
                    }
                }
            }

            for (int i = 0; i < reg.Mines.Count; i++)
            {
                var mine = reg.Mines[i];
                if (mine == null) continue;
                int savedOwner = gdm.GetSavedMineOwner(mine.GridPosition, mine.OwnerPlayerIndex);
                if (savedOwner != mine.OwnerPlayerIndex)
                {
                    mine.SetOwner(savedOwner);
                }
            }

            for (int i = 0; i < reg.Dwellings.Count; i++)
            {
                var dw = reg.Dwellings[i];
                if (dw == null) continue;
                if (gdm.TryGetSavedDwellingCount(dw.GridPosition, out int savedCount))
                {
                    dw.SetAvailableCount(savedCount);
                }
            }

            for (int i = 0; i < reg.Towns.Count; i++)
            {
                if (reg.Towns[i] != null)
                {
                    reg.Towns[i].RefreshFromGameData();
                }
            }

            UI.ResourceBarUI.Instance?.InvalidateMineCache();
        }

        public void GenerateFromSaveData(GameSaveData saveData)
        {
            if (saveData == null) return;
            Debug.Log($"[WorldMapGenerator] Reconstructing map from Save '{saveData.saveName}'...");

            var gdm = GameDataManager.GetOrCreateInstance();
            if (gdm != null)
            {
                gdm.selectedMapPreset = saveData.mapPreset;
                gdm.selectedMapSize = saveData.mapSize > 0 ? saveData.mapSize : (int)saveData.mapPreset;
                gdm.selectedMapTemplate = saveData.mapTemplate;
                gdm.customSeed = saveData.seed;
                gdm.InvalidateDeltaCaches();
            }

            GenerateMap(saveData.mapPreset, saveData.seed, preserveExistingTownData: true);
            ApplyPersistedWorldState(gdm);

            // Place Heroes at exact saved positions (or remove if dead)
            var reg = WorldEntityRegistry.GetOrCreateInstance();
            reg.EnsureSceneSyncedOnce();
            for (int i = reg.Heroes.Count - 1; i >= 0; i--)
            {
                var h = reg.Heroes[i];
                if (h == null) continue;
                if (h.PlayerIndex == 1 && saveData.player1Hero != null)
                {
                    if (saveData.player1Hero.isDead) Destroy(h.gameObject);
                    else
                    {
                        Vector2Int pos = saveData.player1Hero.worldPosition;
                        WorldTown blockingTown = reg.FindTownOccupyingTile(pos);
                        if (blockingTown != null) pos = blockingTown.GetBestApproachPosition(_gridManager);
                        saveData.player1Hero.worldPosition = pos;
                        if (gdm != null && gdm.player1Hero != null) gdm.player1Hero.worldPosition = pos;
                        h.SetPlayerIndexAndPosition(1, pos);
                    }
                }
                else if (h.PlayerIndex == 2 && saveData.player2Hero != null)
                {
                    if (saveData.player2Hero.isDead) Destroy(h.gameObject);
                    else
                    {
                        Vector2Int pos = saveData.player2Hero.worldPosition;
                        WorldTown blockingTown = reg.FindTownOccupyingTile(pos);
                        if (blockingTown != null) pos = blockingTown.GetBestApproachPosition(_gridManager);
                        saveData.player2Hero.worldPosition = pos;
                        if (gdm != null && gdm.player2Hero != null) gdm.player2Hero.worldPosition = pos;
                        h.SetPlayerIndexAndPosition(2, pos);
                    }
                }
            }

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
                GenerateMapWithTier(WorldMapPreset.Small, WorldMapSizeTier.Tiny);
            }
            else if (UnityEngine.InputSystem.Keyboard.current.f2Key.wasPressedThisFrame)
            {
                GenerateMapWithTier(WorldMapPreset.Medium, WorldMapSizeTier.Small);
            }
            else if (UnityEngine.InputSystem.Keyboard.current.f3Key.wasPressedThisFrame)
            {
                GenerateMapWithTier(WorldMapPreset.Large, WorldMapSizeTier.Medium);
            }
            else if (UnityEngine.InputSystem.Keyboard.current.f4Key.wasPressedThisFrame)
            {
                GenerateMap(defaultPreset, seed: UnityEngine.Random.Range(1000, 999999));
            }
        }

        private void GenerateMapWithTier(WorldMapPreset preset, WorldMapSizeTier tier)
        {
            var gdm = GameDataManager.Instance;
            if (gdm != null)
            {
                gdm.selectedMapPreset = preset;
                gdm.selectedMapSizeTier = tier;
                gdm.selectedMapSize = (int)tier;
                gdm.cachedMapBlueprint = null;
                gdm.pendingCustomBlueprint = null;
            }
            GenerateMap(preset);
        }

        [ContextMenu("Generate Tiny Map (72x72)")]
        public void GenerateSmallMap() => GenerateMapWithTier(WorldMapPreset.Small, WorldMapSizeTier.Tiny);

        [ContextMenu("Generate Small Map (96x96)")]
        public void GenerateMediumMap() => GenerateMapWithTier(WorldMapPreset.Medium, WorldMapSizeTier.Small);

        [ContextMenu("Generate Medium Map (136x136)")]
        public void GenerateLargeMap() => GenerateMapWithTier(WorldMapPreset.Large, WorldMapSizeTier.Medium);

        [ContextMenu("Clear Entire World Map")]
        public void ClearEntireWorldMap()
        {
            if (_gridManager == null) _gridManager = FindFirstObjectByType<WorldGridManager>();
            if (_gridManager != null) _gridManager.ClearWorldGrid();
            WorldTerrainVisuals.Instance?.CleanupRuntimeVisuals();
            WorldPropVisuals.CleanupRuntimeAssets();
            WorldPathPreviewVisual.Instance?.Clear();

            ClearExistingWorldEntities();

            var gdm = GameDataManager.GetOrCreateInstance();
            if (gdm != null)
            {
                gdm.worldTowns.Clear();
                gdm.savedMines.Clear();
                gdm.savedDwellings.Clear();
                gdm.collectedChests.Clear();
                gdm.collectedPickables.Clear();
                gdm.collectedArtifacts.Clear();
                gdm.visitedLandmarks.Clear();
                gdm.defeatedMonsters.Clear();
                gdm.cachedMapBlueprint = null;
                gdm.pendingCustomBlueprint = null;
                gdm.InvalidateDeltaCaches();
                gdm.p1ExploredFog = "";
                gdm.p2ExploredFog = "";
            }

            HasGeneratedMap = false;
            UI.ResourceBarUI.Instance?.InvalidateMineCache();
            Debug.Log("[WorldMapGenerator] Entire World Map cleared successfully!");
        }

        public void GenerateMap(WorldMapPreset preset, int seed = -1, bool preserveExistingTownData = false)
        {
            defaultPreset = preset;
            var gdm = GameDataManager.GetOrCreateInstance();

            if (_gridManager == null) _gridManager = FindFirstObjectByType<WorldGridManager>();
            if (_gridManager == null)
            {
                Debug.LogError("[WorldMapGenerator] WorldGridManager not found in scene!");
                return;
            }

            Faction p1Faction = gdm != null ? gdm.player1Faction : Faction.Haven;
            Faction p2Faction = gdm != null ? gdm.player2Faction : Faction.Necropolis;
            if (gdm != null && gdm.player1Hero != null) p1Faction = gdm.player1Hero.faction;
            if (gdm != null && gdm.player2Hero != null) p2Faction = gdm.player2Hero.faction;

            // 0. Saved Map Launch path: directly load pendingCustomBlueprint without regenerating
            if (gdm != null && gdm.pendingCustomBlueprint != null)
            {
                WorldMapBlueprint customBp = gdm.pendingCustomBlueprint;
                gdm.pendingCustomBlueprint = null;
                gdm.cachedMapBlueprint = customBp;
                gdm.selectedMapSize = customBp.width;
                gdm.selectedMapSizeTier = customBp.sizeTier;
                gdm.selectedMapTemplate = customBp.templateType;
                gdm.customSeed = customBp.seed;
                customSeed = customBp.seed;
                HasGeneratedMap = true;

                UI.WorldNotificationUI.ShowNotification(
                    "SAVED MAP LOADED",
                    $"<b>{customBp.mapName}</b> ({customBp.width}x{customBp.height})\n{WorldZoneGraphGenerator.GetTemplateDisplayName(customBp.templateType)}",
                    accentColor: new Color(0.2f, 0.85f, 1f)
                );

                InstantiateFromBlueprint(customBp, preserveExistingTownData);
                return;
            }

            WorldMapSizeTier resolvedTier = ResolveEffectiveSizeTier(gdm, preset);
            int mapSize = (int)resolvedTier;
            int finalSeed = seed >= 0 ? seed : (useRandomSeed ? UnityEngine.Random.Range(1000, 999999) : customSeed);
            customSeed = finalSeed;
            HasGeneratedMap = true;

            WorldMapTemplateType template = gdm != null ? gdm.selectedMapTemplate : WorldMapTemplateType.BorderedLands;

            // 1. Fast Battle-return path: reuse cached WorldMapBlueprint on GameDataManager (0 ms RMG!)
            WorldMapBlueprint blueprint = null;
            bool reusedBlueprint = false;
            if (preserveExistingTownData && gdm != null && gdm.cachedMapBlueprint != null &&
                gdm.cachedMapBlueprint.Matches(finalSeed, mapSize, mapSize, template, p1Faction, p2Faction))
            {
                blueprint = gdm.cachedMapBlueprint;
                reusedBlueprint = true;
                Debug.Log($"[WorldMapGenerator] Reusing cached WorldMapBlueprint ({mapSize}x{mapSize}, {template}, Seed {finalSeed}) for fast scene restoration.");
            }
            else if (preserveExistingTownData && gdm != null && gdm.cachedMapBlueprint != null &&
                     gdm.cachedMapBlueprint.seed == finalSeed && gdm.cachedMapBlueprint.width == mapSize)
            {
                // Also support battle return on a Saved Map played with different factions than original save metadata
                blueprint = gdm.cachedMapBlueprint;
                reusedBlueprint = true;
            }
            else
            {
                Debug.Log($"[WorldMapGenerator] Generating HoMM V Zone-Graph Map: {WorldZoneGraphGenerator.GetSizeTierShortLabel(resolvedTier)} {template} (Seed {finalSeed})...");
                var allCreatures = SaveSystem.GetAllCreatures();
                if (allCreatures == null || allCreatures.Count == 0)
                {
                    allCreatures = new List<CreatureData>(Resources.FindObjectsOfTypeAll<CreatureData>());
                }
                var candidates = WorldZoneGraphGenerator.BuildCandidatesFromUnityAssets(allCreatures);

                var allSpells = SpellCatalog.GetAllSpells();
                var spellNames = new List<string>(allSpells.Count);
                for (int i = 0; i < allSpells.Count; i++)
                {
                    if (allSpells[i] != null && !string.IsNullOrEmpty(allSpells[i].SpellName) && !spellNames.Contains(allSpells[i].SpellName))
                    {
                        spellNames.Add(allSpells[i].SpellName);
                    }
                }

                blueprint = WorldZoneGraphGenerator.GenerateBlueprint(
                    finalSeed,
                    resolvedTier,
                    template,
                    p1Faction,
                    p2Faction,
                    candidates,
                    spellNames
                );

                if (gdm != null)
                {
                    gdm.selectedMapSize = mapSize;
                    gdm.selectedMapSizeTier = resolvedTier;
                    gdm.cachedMapBlueprint = blueprint;
                }
            }

            if (!reusedBlueprint)
            {
                UI.WorldNotificationUI.ShowNotification(
                    "MAP GENERATED",
                    $"<b>{WorldZoneGraphGenerator.GetSizeTierShortLabel(resolvedTier)} - {WorldZoneGraphGenerator.GetTemplateDisplayName(template)}</b>\nSeed: <color=#88DDFF>{finalSeed}</color>",
                    accentColor: new Color(0.2f, 0.8f, 1f)
                );
            }

            InstantiateFromBlueprint(blueprint, preserveExistingTownData);
        }

        private static WorldMapSizeTier ResolveEffectiveSizeTier(GameDataManager gdm, WorldMapPreset preset)
        {
            if (gdm != null)
            {
                if (gdm.selectedMapSize >= 72)
                {
                    WorldMapSizeTier bySize = ResolveSizeTier(gdm.selectedMapSize);
                    return WorldZoneGraphGenerator.IsSizeTierUnlockedV1(bySize) ? bySize : WorldMapSizeTier.Large;
                }
                if (WorldZoneGraphGenerator.IsSizeTierUnlockedV1(gdm.selectedMapSizeTier))
                {
                    return gdm.selectedMapSizeTier;
                }
            }
            return GameDataManager.MapPresetToSizeTier(preset);
        }

        /// <summary>
        /// Instantiates data-only grid, 16x16 chunked terrain visuals, and live world entities
        /// directly from a WorldMapBlueprint. Skips spawning already-collected/defeated deltas upfront.
        /// </summary>
        public void InstantiateFromBlueprint(WorldMapBlueprint blueprint, bool preserveExistingState)
        {
            if (blueprint == null) return;
            if (_gridManager == null) _gridManager = FindFirstObjectByType<WorldGridManager>();
            if (_gridManager == null) return;

            var gdm = GameDataManager.GetOrCreateInstance();
            var reg = WorldEntityRegistry.GetOrCreateInstance();

            // 1. Clear previous entities & reset registry
            ClearExistingWorldEntities();
            reg.ClearAll();
            reg.MarkBootstrapped();
            WorldPathPreviewVisual.Instance?.Clear();

            // 2. Load data-only terrain grid (zero per-tile Cube GameObjects, zero reflection)
            WorldTileType[] terrain = blueprint.GetTerrain();
            byte[] zones = blueprint.GetZones();
            _gridManager.LoadGridData(blueprint.width, blueprint.height, terrain, zones);

            // 3. Build 16x16 chunked terrain scaffold (ground textures & combined obstacles populate lazily on fog reveal)
            WorldTerrainVisuals.GetOrCreate(_gridManager).RebuildVisuals(_gridManager, blueprint.seed);

            // 4. Prepare category folders once (never overwritten by subsequent spawns)
            Transform townCat = GetOrCreateCategory("[TOWNS]");
            Transform heroCat = GetOrCreateCategory("[HEROES]");
            Transform mineCat = GetOrCreateCategory("[MINES & RESOURCES]");
            Transform dwCat = GetOrCreateCategory("[DWELLINGS & SHRINES]");
            Transform monCat = GetOrCreateCategory("[MONSTER STACKS]");
            Transform chestCat = GetOrCreateCategory("[CHESTS & PICKABLES]");

            // Resolve creature & spell lookup tables once for O(1)/O(N) lookup
            var allCreatures = SaveSystem.GetAllCreatures();
            if (allCreatures == null || allCreatures.Count == 0)
            {
                allCreatures = new List<CreatureData>(Resources.FindObjectsOfTypeAll<CreatureData>());
            }
            var creatureByName = new Dictionary<string, CreatureData>(allCreatures.Count);
            for (int i = 0; i < allCreatures.Count; i++)
            {
                var c = allCreatures[i];
                if (c != null && !string.IsNullOrEmpty(c.CreatureName) && !creatureByName.ContainsKey(c.CreatureName))
                {
                    creatureByName[c.CreatureName] = c;
                }
            }

            var allSpells = new List<Spell>(SpellCatalog.GetAllSpells());
            var spellByName = new Dictionary<string, Spell>(allSpells.Count);
            for (int i = 0; i < allSpells.Count; i++)
            {
                var s = allSpells[i];
                if (s != null && !string.IsNullOrEmpty(s.SpellName) && !spellByName.ContainsKey(s.SpellName))
                {
                    spellByName[s.SpellName] = s;
                }
            }

            bool keepExistingTownData = preserveExistingState || (gdm != null && gdm.isGameLoadedFromSave);
            if (gdm != null && !keepExistingTownData)
            {
                if (gdm.worldTowns == null) gdm.worldTowns = new List<TownData>();
                gdm.worldTowns.Clear();
            }

            // 5. Spawn entities from blueprint, skipping already-collected/defeated entries before instantiation
            var entities = blueprint.entities;
            for (int i = 0; i < entities.Count; i++)
            {
                BlueprintEntity e = entities[i];
                if (e == null) continue;
                Vector2Int pos = e.GridPosition;

                switch (e.kind)
                {
                    case BlueprintEntityKind.Town:
                    {
                        Faction townFaction = e.faction;
                        int owner = e.ownerPlayerIndex;
                        string tId = !string.IsNullOrEmpty(e.townId) ? e.townId : $"town_{pos.x}_{pos.y}";
                        if (!keepExistingTownData && gdm != null)
                        {
                            if (owner == 1) townFaction = gdm.player1Faction;
                            else if (owner == 2) townFaction = gdm.player2Faction;
                        }
                        string tName = !string.IsNullOrEmpty(e.townName) && (owner == 0 || keepExistingTownData)
                            ? e.townName
                            : GameDataManager.GetDefaultTownName(townFaction, owner);

                        if (gdm != null)
                        {
                            if (!keepExistingTownData)
                            {
                                gdm.worldTowns.Add(new TownData(tId, tName, townFaction, owner, pos));
                            }
                            else
                            {
                                var savedTown = gdm.GetTownById(tId) ?? gdm.GetTownAtPosition(pos);
                                if (savedTown != null)
                                {
                                    savedTown.gridPosition = pos;
                                    townFaction = savedTown.faction;
                                    owner = savedTown.ownerPlayerIndex;
                                    if (!string.IsNullOrEmpty(savedTown.townName)) tName = savedTown.townName;
                                }
                                else
                                {
                                    gdm.worldTowns.Add(new TownData(tId, tName, townFaction, owner, pos));
                                }
                            }
                        }

                        GameObject tObj = new GameObject($"Town_{townFaction}_P{owner} [X:{pos.x}, Y:{pos.y}]");
                        tObj.transform.SetParent(townCat, false);
                        var townComp = tObj.AddComponent<WorldTown>();
                        townComp.SetPositionAndOwner(pos, owner, tId, tName, townFaction);
                        reg.RegisterTown(townComp);
                        break;
                    }

                    case BlueprintEntityKind.Mine:
                    {
                        int owner = (preserveExistingState && gdm != null)
                            ? gdm.GetSavedMineOwner(pos, e.ownerPlayerIndex)
                            : e.ownerPlayerIndex;

                        GameObject mineObj = new GameObject($"Mine_{e.resourceType} [X:{pos.x}, Y:{pos.y}]");
                        mineObj.transform.SetParent(mineCat, false);
                        var mine = mineObj.AddComponent<WorldMine>();
                        mine.Initialize(e.resourceType, e.amount, pos, owner: owner);
                        reg.RegisterMine(mine);
                        break;
                    }

                    case BlueprintEntityKind.AdventureDwelling:
                    {
                        CreatureData cData = ResolveCreature(e.creatureId, creatureByName, allCreatures);
                        int initialCount = e.amount;
                        if (preserveExistingState && gdm != null && gdm.TryGetSavedDwellingCount(pos, out int savedCount))
                        {
                            initialCount = savedCount;
                        }

                        GameObject dwObj = new GameObject($"Dwelling_{e.faction} [X:{pos.x}, Y:{pos.y}]");
                        dwObj.transform.SetParent(dwCat, false);
                        var dw = dwObj.AddComponent<WorldAdventureDwelling>();
                        dw.Initialize(cData, initialCount, e.secondaryAmount, e.tertiaryAmount, pos, e.label);
                        reg.RegisterDwelling(dw);
                        break;
                    }

                    case BlueprintEntityKind.SpellShrine:
                    {
                        Spell spell = ResolveSpell(e.spellId, spellByName, allSpells);
                        if (spell == null) break;

                        GameObject shrineObj = new GameObject($"Shrine_{spell.SpellName} [X:{pos.x}, Y:{pos.y}]");
                        shrineObj.transform.SetParent(dwCat, false);
                        var shrine = shrineObj.AddComponent<WorldSpellShrine>();
                        shrine.Initialize(spell, pos, string.IsNullOrEmpty(e.label) ? $"Shrine of {spell.SpellName}" : e.label);
                        reg.RegisterShrine(shrine);
                        break;
                    }

                    case BlueprintEntityKind.MonsterStack:
                    {
                        if (preserveExistingState && gdm != null && gdm.IsMonsterDefeated(pos))
                        {
                            break;
                        }
                        CreatureData guard = ResolveCreature(e.creatureId, creatureByName, allCreatures);
                        GameObject monObj = new GameObject($"Monster_{e.label} [X:{pos.x}, Y:{pos.y}]");
                        monObj.transform.SetParent(monCat, false);
                        var mStack = monObj.AddComponent<WorldMonsterStack>();
                        mStack.Initialize(guard, e.count, pos);
                        reg.RegisterMonster(mStack);
                        break;
                    }

                    case BlueprintEntityKind.TreasureChest:
                    {
                        if (preserveExistingState && gdm != null && gdm.IsChestCollected(pos))
                        {
                            break;
                        }
                        GameObject chestObj = new GameObject($"Chest_Treasure [X:{pos.x}, Y:{pos.y}]");
                        chestObj.transform.SetParent(chestCat, false);
                        var chest = chestObj.AddComponent<WorldTreasureChest>();
                        chest.Initialize(pos, goldValue: e.amount, expValue: e.secondaryAmount);
                        reg.RegisterChest(chest);
                        break;
                    }

                    case BlueprintEntityKind.ResourcePickable:
                    {
                        if (preserveExistingState && gdm != null && gdm.IsPickableCollected(pos))
                        {
                            break;
                        }
                        GameObject pickObj = new GameObject($"Resource_{e.resourceType}_{e.amount} [X:{pos.x}, Y:{pos.y}]");
                        pickObj.transform.SetParent(chestCat, false);
                        var pick = pickObj.AddComponent<WorldResourcePickable>();
                        pick.Initialize(e.resourceType, e.amount, pos);
                        reg.RegisterPickable(pick);
                        break;
                    }

                    case BlueprintEntityKind.ArtifactPickable:
                    {
                        if (preserveExistingState && gdm != null && gdm.IsArtifactCollected(pos))
                        {
                            break;
                        }
                        GameObject artObj = new GameObject($"Artifact_{e.artifactId} [X:{pos.x}, Y:{pos.y}]");
                        artObj.transform.SetParent(chestCat, false);
                        var art = artObj.AddComponent<WorldArtifactPickable>();
                        art.Initialize(e.artifactId, pos);
                        reg.RegisterArtifact(art);
                        break;
                    }

                    case BlueprintEntityKind.AdventureLandmark:
                    {
                        if (preserveExistingState && gdm != null && e.landmarkType == WorldLandmarkType.Campfire &&
                            gdm.IsLandmarkVisited(WorldAdventureLandmark.GetVisitKey(WorldLandmarkType.Campfire, pos, 0, gdm.currentWeek)))
                        {
                            break;
                        }
                        Transform targetCat = e.landmarkType == WorldLandmarkType.Campfire ? chestCat : dwCat;
                        GameObject lmObj = new GameObject($"Landmark_{e.landmarkType} [X:{pos.x}, Y:{pos.y}]");
                        lmObj.transform.SetParent(targetCat, false);
                        var lm = lmObj.AddComponent<WorldAdventureLandmark>();
                        lm.Initialize(e.landmarkType, pos, e.amount, e.resourceType, e.secondaryAmount);
                        reg.RegisterLandmark(lm);
                        break;
                    }
                }
            }

            // 6. Spawn Heroes at Town Entrances (or persisted worldPosition)
            SpawnHeroes(heroCat, blueprint.Player1Spawn, blueprint.Player2Spawn, reg);

            // 7. Refresh caches, camera, UI, and Fog of War (triggers lazy build of explored chunks only!)
            UI.ResourceBarUI.Instance?.InvalidateMineCache();

            var mapManager = WorldMapManager.Instance;
            if (mapManager == null) mapManager = FindFirstObjectByType<WorldMapManager>();
            if (mapManager != null)
            {
                mapManager.InvalidatePathQueryLookups();
                mapManager.FocusCameraOnActiveHero();
                mapManager.UpdateUI();
            }

            var fog = WorldFogOfWarManager.GetOrCreateInstance();
            if (fog != null)
            {
                if (!preserveExistingState)
                {
                    if (gdm != null)
                    {
                        gdm.p1ExploredFog = "";
                        gdm.p2ExploredFog = "";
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

            Debug.Log($"[WorldMapGenerator] World instantiated from blueprint ({blueprint.width}x{blueprint.height}, entities={blueprint.entities.Count}).");
        }

        private WorldMapBlueprint BuildLegacyBlueprint(int mapSize, int finalSeed, WorldMapTemplateType template, Faction p1Faction, Faction p2Faction)
        {
            System.Random rng = new System.Random(finalSeed);

            var blueprint = new WorldMapBlueprint
            {
                mapId = $"map_{finalSeed}_{mapSize}_{(int)template}",
                mapName = $"Seed {finalSeed} ({mapSize}x{mapSize})",
                createdUtc = DateTime.UtcNow.ToString("o"),
                seed = finalSeed,
                width = mapSize,
                height = mapSize,
                sizeTier = ResolveSizeTier(mapSize),
                templateType = template,
                player1Faction = p1Faction,
                player2Faction = p2Faction
            };

            // 1. Reserve Town Coordinates & Footprints inside opposite quadrants (3x3 body + front gate at y - 2)
            int halfSize = mapSize / 2;
            Vector2Int p1TownPos = ResolveQuadrantTownPosition(
                preferred: new Vector2Int(4, 4),
                minX: 3, maxX: Mathf.Max(3, halfSize - 1),
                minY: 4, maxY: Mathf.Max(4, halfSize - 1),
                mapSize: mapSize
            );
            Vector2Int p1Entrance = new Vector2Int(p1TownPos.x, Mathf.Max(1, p1TownPos.y - 2));

            Vector2Int p2TownPos = ResolveQuadrantTownPosition(
                preferred: new Vector2Int(mapSize - 5, mapSize - 5),
                minX: halfSize, maxX: Mathf.Max(halfSize, mapSize - 4),
                minY: halfSize + 1, maxY: Mathf.Max(halfSize + 1, mapSize - 4),
                mapSize: mapSize
            );
            Vector2Int p2Entrance = new Vector2Int(p2TownPos.x, Mathf.Max(1, p2TownPos.y - 2));

            blueprint.p1SpawnX = p1Entrance.x;
            blueprint.p1SpawnY = p1Entrance.y;
            blueprint.p2SpawnX = p2Entrance.x;
            blueprint.p2SpawnY = p2Entrance.y;

            HashSet<Vector2Int> reservedTownTiles = new HashSet<Vector2Int>();
            ReserveTownFootprint(reservedTownTiles, p1TownPos, p1Entrance, mapSize);
            ReserveTownFootprint(reservedTownTiles, p2TownPos, p2Entrance, mapSize);

            // 2. Terrain & Road Network
            HashSet<Vector2Int> roadTiles = BuildRoadNetwork(mapSize, p1Entrance, p2Entrance);
            HashSet<Vector2Int> mountainTiles = BuildMountainBorders(mapSize, roadTiles, reservedTownTiles);
            HashSet<Vector2Int> waterTiles = BuildRiversAndLakes(mapSize, roadTiles, mountainTiles, reservedTownTiles, p1TownPos, p2TownPos);

            WorldTileType p1BaseTerrain = p1Faction == Faction.Necropolis ? WorldTileType.Dirt : WorldTileType.Grass;
            WorldTileType p2BaseTerrain = p2Faction == Faction.Necropolis ? WorldTileType.Dirt : WorldTileType.Grass;

            WorldTileType[] terrain = new WorldTileType[mapSize * mapSize];
            byte[] zones = new byte[mapSize * mapSize];
            for (int y = 0; y < mapSize; y++)
            {
                int row = y * mapSize;
                for (int x = 0; x < mapSize; x++)
                {
                    Vector2Int pos = new Vector2Int(x, y);
                    WorldTileType t;
                    float distToP1 = Vector2Int.Distance(pos, p1TownPos);
                    float distToP2 = Vector2Int.Distance(pos, p2TownPos);
                    byte zone = (distToP1 <= distToP2) ? (byte)1 : (byte)2;

                    if (roadTiles.Contains(pos)) t = WorldTileType.Road;
                    else if (mountainTiles.Contains(pos)) t = WorldTileType.Mountain;
                    else if (waterTiles.Contains(pos)) t = WorldTileType.Water;
                    else t = (zone == 1) ? p1BaseTerrain : p2BaseTerrain;

                    terrain[row + x] = t;
                    zones[row + x] = zone;
                }
            }

            blueprint.SetTerrain(terrain);
            blueprint.SetZones(zones);

            HashSet<Vector2Int> occupied = new HashSet<Vector2Int>(roadTiles);
            foreach (var m in mountainTiles) occupied.Add(m);
            foreach (var w in waterTiles) occupied.Add(w);
            occupied.Add(p1TownPos);
            occupied.Add(p1Entrance);
            occupied.Add(p2TownPos);
            occupied.Add(p2Entrance);

            // 3. Towns
            blueprint.entities.Add(new BlueprintEntity
            {
                kind = BlueprintEntityKind.Town,
                x = p1TownPos.x,
                y = p1TownPos.y,
                ownerPlayerIndex = 1,
                faction = p1Faction,
                townId = "town_p1",
                townName = GameDataManager.GetDefaultTownName(p1Faction, 1)
            });
            blueprint.entities.Add(new BlueprintEntity
            {
                kind = BlueprintEntityKind.Town,
                x = p2TownPos.x,
                y = p2TownPos.y,
                ownerPlayerIndex = 2,
                faction = p2Faction,
                townId = "town_p2",
                townName = GameDataManager.GetDefaultTownName(p2Faction, 2)
            });

            // 4. Guarded Mines (all 6 now survive thanks to fixed GetOrCreateCategory!)
            var creatures = SaveSystem.GetAllCreatures();
            if (creatures == null || creatures.Count == 0)
            {
                creatures = new List<CreatureData>(Resources.FindObjectsOfTypeAll<CreatureData>());
            }
            CreatureData t2Guard = creatures.Find(c => c != null && c.Tier == 2) ?? (creatures.Count > 0 ? creatures[0] : null);
            CreatureData t1Guard = creatures.Find(c => c != null && c.Tier == 1) ?? (creatures.Count > 0 ? creatures[0] : null);
            string t2GuardName = t2Guard != null ? t2Guard.CreatureName : "";
            string t1GuardName = t1Guard != null ? t1Guard.CreatureName : "";

            AddGuardedMineToBlueprint(blueprint, ResourceType.Wood, 2, new Vector2Int(p1TownPos.x + 2, p1TownPos.y), t2GuardName, 15, occupied);
            AddGuardedMineToBlueprint(blueprint, ResourceType.Ore, 2, new Vector2Int(p1TownPos.x, p1TownPos.y + 2), t2GuardName, 15, occupied);
            AddGuardedMineToBlueprint(blueprint, ResourceType.Wood, 2, new Vector2Int(p2TownPos.x - 2, p2TownPos.y), t2GuardName, 18, occupied);
            AddGuardedMineToBlueprint(blueprint, ResourceType.Ore, 2, new Vector2Int(p2TownPos.x, p2TownPos.y - 2), t2GuardName, 18, occupied);

            Vector2Int center = new Vector2Int(mapSize / 2, mapSize / 2);
            AddGuardedMineToBlueprint(blueprint, ResourceType.Gold, 1000, new Vector2Int(center.x - 2, center.y + 2), t2GuardName, 25, occupied);
            AddGuardedMineToBlueprint(blueprint, ResourceType.Gems, 1, new Vector2Int(center.x + 2, center.y - 2), t2GuardName, 10, occupied);

            // 5. Adventure Dwellings
            CreatureData p1T1 = creatures.Find(c => c != null && c.FactionType == p1Faction && c.Tier == 1)
                             ?? creatures.Find(c => c != null && c.FactionType == p1Faction);
            CreatureData p2T1 = creatures.Find(c => c != null && c.FactionType == p2Faction && c.Tier == 1)
                             ?? creatures.Find(c => c != null && c.FactionType == p2Faction);

            if (p1T1 != null)
            {
                Vector2Int dPos = new Vector2Int(p1TownPos.x + 3, p1TownPos.y + 1);
                occupied.Add(dPos);
                blueprint.entities.Add(new BlueprintEntity
                {
                    kind = BlueprintEntityKind.AdventureDwelling,
                    x = dPos.x,
                    y = dPos.y,
                    faction = p1Faction,
                    creatureId = p1T1.CreatureName,
                    amount = 20,
                    secondaryAmount = 15,
                    tertiaryAmount = 22,
                    label = p1Faction == Faction.Necropolis ? "Ancient Crypt" : "Peasant Hut"
                });
            }

            if (p2T1 != null)
            {
                Vector2Int dPos = new Vector2Int(p2TownPos.x - 3, p2TownPos.y - 1);
                occupied.Add(dPos);
                blueprint.entities.Add(new BlueprintEntity
                {
                    kind = BlueprintEntityKind.AdventureDwelling,
                    x = dPos.x,
                    y = dPos.y,
                    faction = p2Faction,
                    creatureId = p2T1.CreatureName,
                    amount = 25,
                    secondaryAmount = 20,
                    tertiaryAmount = 22,
                    label = p2Faction == Faction.Necropolis ? "Ancient Crypt" : "Peasant Hut"
                });
            }

            // 6. Spell Shrine
            var allSpells = SpellCatalog.GetAllSpells();
            if (allSpells.Count > 0 && allSpells[0] != null)
            {
                Vector2Int shrinePos = new Vector2Int(center.x - 3, center.y);
                occupied.Add(shrinePos);
                blueprint.entities.Add(new BlueprintEntity
                {
                    kind = BlueprintEntityKind.SpellShrine,
                    x = shrinePos.x,
                    y = shrinePos.y,
                    spellId = allSpells[0].SpellName,
                    label = $"Shrine of {allSpells[0].SpellName}"
                });
            }

            // 7. Central Chokepoint Guard
            Vector2Int chokepoint = center + new Vector2Int(1, 0);
            occupied.Add(chokepoint);
            blueprint.entities.Add(new BlueprintEntity
            {
                kind = BlueprintEntityKind.MonsterStack,
                x = chokepoint.x,
                y = chokepoint.y,
                creatureId = t1GuardName,
                count = 25,
                label = "Chokepoint"
            });

            // 8. Treasure Chests & Resource Pickables (scaled mildly with mapSize)
            int count = (mapSize <= 18) ? 8 : (mapSize <= 26 ? 16 : (mapSize <= 36 ? 28 : Mathf.Clamp(mapSize, 36, 120)));
            int placed = 0;
            int maxAttempts = count * 12;
            int attempt = 0;
            while (placed < count && attempt++ < maxAttempts)
            {
                int rx = rng.Next(2, mapSize - 2);
                int ry = rng.Next(2, mapSize - 2);
                Vector2Int pos = new Vector2Int(rx, ry);
                if (occupied.Contains(pos)) continue;

                occupied.Add(pos);
                placed++;

                if (placed % 3 == 0)
                {
                    blueprint.entities.Add(new BlueprintEntity
                    {
                        kind = BlueprintEntityKind.TreasureChest,
                        x = pos.x,
                        y = pos.y,
                        amount = 1500,
                        secondaryAmount = 1000
                    });
                }
                else
                {
                    ResourceType rType = (ResourceType)(placed % 4);
                    int qty = rType == ResourceType.Gold ? 500 : (rType == ResourceType.Gems ? 2 : 5);
                    blueprint.entities.Add(new BlueprintEntity
                    {
                        kind = BlueprintEntityKind.ResourcePickable,
                        x = pos.x,
                        y = pos.y,
                        resourceType = rType,
                        amount = qty
                    });
                }
            }

            return blueprint;
        }

        private static void AddGuardedMineToBlueprint(
            WorldMapBlueprint blueprint,
            ResourceType type,
            int income,
            Vector2Int pos,
            string guardCreatureName,
            int guardCount,
            HashSet<Vector2Int> occupied)
        {
            occupied.Add(pos);
            blueprint.entities.Add(new BlueprintEntity
            {
                kind = BlueprintEntityKind.Mine,
                x = pos.x,
                y = pos.y,
                resourceType = type,
                amount = income,
                ownerPlayerIndex = 0
            });

            Vector2Int guardPos = new Vector2Int(pos.x, Mathf.Max(1, pos.y - 1));
            occupied.Add(guardPos);
            blueprint.entities.Add(new BlueprintEntity
            {
                kind = BlueprintEntityKind.MonsterStack,
                x = guardPos.x,
                y = guardPos.y,
                creatureId = guardCreatureName,
                count = guardCount,
                label = $"Guard_{type}"
            });
        }

        private static WorldMapSizeTier ResolveSizeTier(int mapSize)
        {
            if (mapSize <= 72) return WorldMapSizeTier.Tiny;
            if (mapSize <= 96) return WorldMapSizeTier.Small;
            if (mapSize <= 136) return WorldMapSizeTier.Medium;
            if (mapSize <= 176) return WorldMapSizeTier.Large;
            if (mapSize <= 216) return WorldMapSizeTier.ExtraLarge;
            if (mapSize <= 256) return WorldMapSizeTier.Huge;
            return WorldMapSizeTier.Impossible;
        }

        private static CreatureData ResolveCreature(string creatureName, Dictionary<string, CreatureData> byName, List<CreatureData> all)
        {
            if (!string.IsNullOrEmpty(creatureName) && byName.TryGetValue(creatureName, out CreatureData exact))
            {
                return exact;
            }
            return all.Count > 0 ? all[0] : null;
        }

        private static Spell ResolveSpell(string spellName, Dictionary<string, Spell> byName, List<Spell> all)
        {
            Spell resolved = SpellCatalog.ResolveByName(spellName);
            if (resolved != null) return resolved;

            if (!string.IsNullOrEmpty(spellName) && byName.TryGetValue(spellName, out Spell exact))
            {
                return exact;
            }
            return all.Count > 0 ? all[0] : null;
        }

        private HashSet<Vector2Int> BuildRoadNetwork(int size, Vector2Int start, Vector2Int end)
        {
            HashSet<Vector2Int> roads = new HashSet<Vector2Int>();
            Vector2Int center = new Vector2Int(size / 2, size / 2);

            Vector2Int cur = start;
            roads.Add(cur);
            while (cur.x != center.x) { cur.x += (center.x > cur.x ? 1 : -1); roads.Add(cur); }
            while (cur.y != center.y) { cur.y += (center.y > cur.y ? 1 : -1); roads.Add(cur); }

            while (cur.x != end.x) { cur.x += (end.x > cur.x ? 1 : -1); roads.Add(cur); }
            while (cur.y != end.y) { cur.y += (end.y > cur.y ? 1 : -1); roads.Add(cur); }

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

            Vector2Int best = new Vector2Int(
                Mathf.Clamp(preferred.x, clampedMinX, clampedMaxX),
                Mathf.Clamp(preferred.y, clampedMinY, clampedMaxY)
            );
            float bestDist = float.MaxValue;
            for (int x = clampedMinX; x <= clampedMaxX; x++)
            {
                for (int y = clampedMinY; y <= clampedMaxY; y++)
                {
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
        /// <summary>
        /// Reuses an existing active category folder if present so multiple spawns into the same
        /// category never wipe out previously created mines, dwellings, or monster guards.
        /// </summary>
        private Transform GetOrCreateCategory(string categoryName)
        {
            Transform existing = transform.Find(categoryName);
            if (existing != null && existing.gameObject.activeSelf)
            {
                return existing;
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

        private void SpawnHeroes(Transform heroCat, Vector2Int p1Pos, Vector2Int p2Pos, WorldEntityRegistry reg)
        {
            var gdm = GameDataManager.GetOrCreateInstance();
            Vector2Int finalP1Pos = (gdm != null && gdm.player1Hero != null && gdm.player1Hero.worldPosition != Vector2Int.zero && gdm.player1Hero.worldPosition != new Vector2Int(-1, -1))
                ? gdm.player1Hero.worldPosition
                : p1Pos;

            Vector2Int finalP2Pos = (gdm != null && gdm.player2Hero != null && gdm.player2Hero.worldPosition != Vector2Int.zero && gdm.player2Hero.worldPosition != new Vector2Int(-1, -1))
                ? gdm.player2Hero.worldPosition
                : p2Pos;

            // Ensure legacy saves or edge spawns never place a hero inside a 3x3 town body
            if (reg != null)
            {
                WorldTown p1BlockingTown = reg.FindTownOccupyingTile(finalP1Pos);
                if (p1BlockingTown != null) finalP1Pos = p1BlockingTown.GetBestApproachPosition(_gridManager);

                WorldTown p2BlockingTown = reg.FindTownOccupyingTile(finalP2Pos);
                if (p2BlockingTown != null) finalP2Pos = p2BlockingTown.GetBestApproachPosition(_gridManager);
            }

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

            if (gdm == null || gdm.player1Hero == null || !gdm.player1Hero.isDead)
            {
                GameObject h1Obj = new GameObject($"Hero_P1_{p1HeroLabel} [X:{finalP1Pos.x}, Y:{finalP1Pos.y}]");
                h1Obj.transform.SetParent(heroCat, false);
                WorldHero p1Hero = h1Obj.AddComponent<WorldHero>();
                p1Hero.SetPlayerIndexAndPosition(1, finalP1Pos);
                reg?.RegisterHero(p1Hero);
            }

            if (gdm == null || gdm.player2Hero == null || !gdm.player2Hero.isDead)
            {
                GameObject h2Obj = new GameObject($"Hero_P2_{p2HeroLabel} [X:{finalP2Pos.x}, Y:{finalP2Pos.y}]");
                h2Obj.transform.SetParent(heroCat, false);
                WorldHero p2Hero = h2Obj.AddComponent<WorldHero>();
                p2Hero.SetPlayerIndexAndPosition(2, finalP2Pos);
                reg?.RegisterHero(p2Hero);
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

            // Cleanup any stray orphan entities in scene (deactivate immediately so deferred Destroy cannot leak)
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

            foreach (var art in FindObjectsByType<WorldArtifactPickable>(FindObjectsSortMode.None))
                if (art.transform.parent == null || !art.transform.IsChildOf(transform)) { art.gameObject.SetActive(false); if (Application.isPlaying) Destroy(art.gameObject); else DestroyImmediate(art.gameObject); }

            foreach (var lm in FindObjectsByType<WorldAdventureLandmark>(FindObjectsSortMode.None))
                if (lm.transform.parent == null || !lm.transform.IsChildOf(transform)) { lm.gameObject.SetActive(false); if (Application.isPlaying) Destroy(lm.gameObject); else DestroyImmediate(lm.gameObject); }

            foreach (var mon in FindObjectsByType<WorldMonsterStack>(FindObjectsSortMode.None))
                if (mon.transform.parent == null || !mon.transform.IsChildOf(transform)) { mon.gameObject.SetActive(false); if (Application.isPlaying) Destroy(mon.gameObject); else DestroyImmediate(mon.gameObject); }

            foreach (var tile in FindObjectsByType<WorldTile>(FindObjectsSortMode.None))
            {
                if (tile != null)
                {
                    tile.gameObject.SetActive(false);
                    if (Application.isPlaying) Destroy(tile.gameObject);
                    else DestroyImmediate(tile.gameObject);
                }
            }
        }
    }
}
