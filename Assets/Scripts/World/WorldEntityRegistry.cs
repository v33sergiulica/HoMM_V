using System.Collections.Generic;
using UnityEngine;
using HommClone.Towns;

namespace HommClone.World
{
    /// <summary>
    /// Lightweight scene-scoped runtime registry of all World Map gameplay entities.
    /// Eliminates repeated FindObjectsByType sweeps across pathfinding, Fog of War,
    /// Minimap rendering, and encounter queries.
    /// </summary>
    public class WorldEntityRegistry : MonoBehaviour
    {
        public static WorldEntityRegistry Instance { get; private set; }

        private readonly List<WorldHero> _heroes = new List<WorldHero>(4);
        private readonly List<WorldTown> _towns = new List<WorldTown>(8);
        private readonly List<WorldMine> _mines = new List<WorldMine>(32);
        private readonly List<WorldResourcePickable> _pickables = new List<WorldResourcePickable>(128);
        private readonly List<WorldTreasureChest> _chests = new List<WorldTreasureChest>(64);
        private readonly List<WorldSpellShrine> _shrines = new List<WorldSpellShrine>(16);
        private readonly List<WorldAdventureDwelling> _dwellings = new List<WorldAdventureDwelling>(32);
        private readonly List<WorldMonsterStack> _monsters = new List<WorldMonsterStack>(128);
        private readonly List<WorldArtifactPickable> _artifacts = new List<WorldArtifactPickable>(32);
        private readonly List<WorldAdventureLandmark> _landmarks = new List<WorldAdventureLandmark>(64);

        private bool _hasBootstrappedScene = false;
        private int _version = 0;

        public IReadOnlyList<WorldHero> Heroes => _heroes;
        public IReadOnlyList<WorldTown> Towns => _towns;
        public IReadOnlyList<WorldMine> Mines => _mines;
        public IReadOnlyList<WorldResourcePickable> Pickables => _pickables;
        public IReadOnlyList<WorldTreasureChest> Chests => _chests;
        public IReadOnlyList<WorldSpellShrine> Shrines => _shrines;
        public IReadOnlyList<WorldAdventureDwelling> Dwellings => _dwellings;
        public IReadOnlyList<WorldMonsterStack> Monsters => _monsters;
        public IReadOnlyList<WorldArtifactPickable> Artifacts => _artifacts;
        public IReadOnlyList<WorldAdventureLandmark> Landmarks => _landmarks;
        public int Version => _version;

        public static WorldEntityRegistry GetOrCreateInstance()
        {
            if (Instance != null) return Instance;

            var existing = FindFirstObjectByType<WorldEntityRegistry>();
            if (existing != null)
            {
                Instance = existing;
                return Instance;
            }

            var mapManager = FindFirstObjectByType<WorldMapManager>();
            GameObject host = mapManager != null ? mapManager.gameObject : new GameObject("[WORLD_ENTITY_REGISTRY]");
            Instance = host.AddComponent<WorldEntityRegistry>();
            return Instance;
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
            ClearAll();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void ClearAll()
        {
            _heroes.Clear();
            _towns.Clear();
            _mines.Clear();
            _pickables.Clear();
            _chests.Clear();
            _shrines.Clear();
            _dwellings.Clear();
            _monsters.Clear();
            _artifacts.Clear();
            _landmarks.Clear();
            _hasBootstrappedScene = false;
            _version++;
        }

        /// <summary>
        /// Performs a one-time bootstrap sweep if any pre-placed scene entities existed
        /// before the registry was created. Subsequent lifecycle updates are O(1) push/remove.
        /// </summary>
        public void EnsureSceneSyncedOnce()
        {
            if (_hasBootstrappedScene) return;
            _hasBootstrappedScene = true;

            foreach (var h in FindObjectsByType<WorldHero>(FindObjectsSortMode.None)) RegisterHero(h);
            foreach (var t in FindObjectsByType<WorldTown>(FindObjectsSortMode.None)) RegisterTown(t);
            foreach (var m in FindObjectsByType<WorldMine>(FindObjectsSortMode.None)) RegisterMine(m);
            foreach (var p in FindObjectsByType<WorldResourcePickable>(FindObjectsSortMode.None)) RegisterPickable(p);
            foreach (var c in FindObjectsByType<WorldTreasureChest>(FindObjectsSortMode.None)) RegisterChest(c);
            foreach (var s in FindObjectsByType<WorldSpellShrine>(FindObjectsSortMode.None)) RegisterShrine(s);
            foreach (var d in FindObjectsByType<WorldAdventureDwelling>(FindObjectsSortMode.None)) RegisterDwelling(d);
            foreach (var ms in FindObjectsByType<WorldMonsterStack>(FindObjectsSortMode.None)) RegisterMonster(ms);
            foreach (var a in FindObjectsByType<WorldArtifactPickable>(FindObjectsSortMode.None)) RegisterArtifact(a);
            foreach (var lm in FindObjectsByType<WorldAdventureLandmark>(FindObjectsSortMode.None)) RegisterLandmark(lm);
        }

        public void MarkBootstrapped()
        {
            _hasBootstrappedScene = true;
        }

        public void RegisterHero(WorldHero hero) => RegisterItem(_heroes, hero);
        public void UnregisterHero(WorldHero hero) => UnregisterItem(_heroes, hero);

        public void RegisterTown(WorldTown town) => RegisterItem(_towns, town);
        public void UnregisterTown(WorldTown town) => UnregisterItem(_towns, town);

        public void RegisterMine(WorldMine mine) => RegisterItem(_mines, mine);
        public void UnregisterMine(WorldMine mine) => UnregisterItem(_mines, mine);

        public void RegisterPickable(WorldResourcePickable pickable) => RegisterItem(_pickables, pickable);
        public void UnregisterPickable(WorldResourcePickable pickable) => UnregisterItem(_pickables, pickable);

        public void RegisterChest(WorldTreasureChest chest) => RegisterItem(_chests, chest);
        public void UnregisterChest(WorldTreasureChest chest) => UnregisterItem(_chests, chest);

        public void RegisterShrine(WorldSpellShrine shrine) => RegisterItem(_shrines, shrine);
        public void UnregisterShrine(WorldSpellShrine shrine) => UnregisterItem(_shrines, shrine);

        public void RegisterDwelling(WorldAdventureDwelling dwelling) => RegisterItem(_dwellings, dwelling);
        public void UnregisterDwelling(WorldAdventureDwelling dwelling) => UnregisterItem(_dwellings, dwelling);

        public void RegisterMonster(WorldMonsterStack monster) => RegisterItem(_monsters, monster);
        public void UnregisterMonster(WorldMonsterStack monster) => UnregisterItem(_monsters, monster);

        public void RegisterArtifact(WorldArtifactPickable artifact) => RegisterItem(_artifacts, artifact);
        public void UnregisterArtifact(WorldArtifactPickable artifact) => UnregisterItem(_artifacts, artifact);

        public void RegisterLandmark(WorldAdventureLandmark landmark) => RegisterItem(_landmarks, landmark);
        public void UnregisterLandmark(WorldAdventureLandmark landmark) => UnregisterItem(_landmarks, landmark);

        public void PruneDestroyed()
        {
            PruneList(_heroes);
            PruneList(_towns);
            PruneList(_mines);
            PruneList(_pickables);
            PruneList(_chests);
            PruneList(_shrines);
            PruneList(_dwellings);
            PruneList(_monsters);
            PruneList(_artifacts);
            PruneList(_landmarks);
        }

        public WorldHero FindHeroByPlayer(int playerIndex)
        {
            EnsureSceneSyncedOnce();
            for (int i = _heroes.Count - 1; i >= 0; i--)
            {
                WorldHero h = _heroes[i];
                if (h == null)
                {
                    _heroes.RemoveAt(i);
                    continue;
                }
                if (h.PlayerIndex == playerIndex) return h;
            }
            return null;
        }

        public WorldTown FindTownAt(Vector2Int pos, int ownerFilter = -1)
        {
            EnsureSceneSyncedOnce();
            for (int i = _towns.Count - 1; i >= 0; i--)
            {
                WorldTown t = _towns[i];
                if (t == null)
                {
                    _towns.RemoveAt(i);
                    continue;
                }
                if ((t.GridPosition == pos || t.ContainsFootprintTile(pos)) && (ownerFilter < 0 || t.OwnerPlayerIndex == ownerFilter))
                {
                    return t;
                }
            }
            return null;
        }

        public WorldTown FindTownOccupyingTile(Vector2Int pos, int ownerFilter = -1)
        {
            return FindTownAt(pos, ownerFilter);
        }

        public WorldTown FindTownByEntrance(Vector2Int pos, int ownerFilter = -1)
        {
            EnsureSceneSyncedOnce();
            for (int i = _towns.Count - 1; i >= 0; i--)
            {
                WorldTown t = _towns[i];
                if (t == null)
                {
                    _towns.RemoveAt(i);
                    continue;
                }
                if (t.EntrancePosition == pos && (ownerFilter < 0 || t.OwnerPlayerIndex == ownerFilter))
                {
                    return t;
                }
            }
            return null;
        }

        public WorldTown FindTownByIdOrPos(string townId, Vector2Int pos)
        {
            EnsureSceneSyncedOnce();
            for (int i = _towns.Count - 1; i >= 0; i--)
            {
                WorldTown t = _towns[i];
                if (t == null)
                {
                    _towns.RemoveAt(i);
                    continue;
                }
                if ((!string.IsNullOrEmpty(townId) && t.TownId == townId) || t.GridPosition == pos)
                {
                    return t;
                }
            }
            return null;
        }

        private void RegisterItem<T>(List<T> list, T item) where T : Object
        {
            if (item == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                if (ReferenceEquals(list[i], item)) return;
            }
            list.Add(item);
            _version++;
        }

        private void UnregisterItem<T>(List<T> list, T item) where T : Object
        {
            if (item == null) return;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(list[i], item) || list[i] == null)
                {
                    int last = list.Count - 1;
                    list[i] = list[last];
                    list.RemoveAt(last);
                    _version++;
                }
            }
        }

        private static void PruneList<T>(List<T> list) where T : Object
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i] == null)
                {
                    int last = list.Count - 1;
                    list[i] = list[last];
                    list.RemoveAt(last);
                }
            }
        }
    }
}
