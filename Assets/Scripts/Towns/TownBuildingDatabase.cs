using System.Collections.Generic;
using HommClone.Creatures;

namespace HommClone.Towns
{
    public static class TownBuildingDatabase
    {
        private static Dictionary<string, TownBuildingDefinition> _allBuildings;
        private static Dictionary<Faction, List<TownBuildingDefinition>> _treesByFaction;

        public static readonly Faction[] PlayableFactions =
        {
            Faction.Haven,
            Faction.Necropolis,
            Faction.Inferno,
            Faction.Sylvan,
            Faction.Dungeon,
            Faction.Academy,
            Faction.Fortress
        };

        public static bool IsPlayableFaction(Faction faction)
        {
            switch (faction)
            {
                case Faction.Haven:
                case Faction.Necropolis:
                case Faction.Inferno:
                case Faction.Sylvan:
                case Faction.Dungeon:
                case Faction.Academy:
                case Faction.Fortress:
                    return true;
                default:
                    return false;
            }
        }

        public static List<string> GetStarterBuildingIds(Faction faction)
        {
            EnsureInitialized();
            var tree = GetBuildingTreeForFaction(faction);
            var starters = new List<string>(2);
            if (tree != null)
            {
                string vhId = null;
                string fortId = null;
                for (int i = 0; i < tree.Count; i++)
                {
                    var def = tree[i];
                    if (def == null) continue;
                    if (def.buildingType == TownBuildingType.VillageHall && vhId == null) vhId = def.buildingId;
                    if (def.buildingType == TownBuildingType.Fort && fortId == null) fortId = def.buildingId;
                }
                if (!string.IsNullOrEmpty(vhId)) starters.Add(vhId);
                if (!string.IsNullOrEmpty(fortId)) starters.Add(fortId);
            }

            if (starters.Count == 0)
            {
                starters.Add("village_hall");
                starters.Add("fort");
            }
            return starters;
        }

        public static TownBuildingDefinition GetBuildingById(string id)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(id)) return null;
            _allBuildings.TryGetValue(id, out var def);
            return def;
        }

        public static List<TownBuildingDefinition> GetBuildingTreeForFaction(Faction faction)
        {
            EnsureInitialized();
            if (_treesByFaction.TryGetValue(faction, out var list) && list != null)
            {
                return list;
            }
            return _treesByFaction[Faction.Haven];
        }

        private static void EnsureInitialized()
        {
            if (_allBuildings != null) return;

            _allBuildings = new Dictionary<string, TownBuildingDefinition>();
            _treesByFaction = new Dictionary<Faction, List<TownBuildingDefinition>>();

            for (int i = 0; i < PlayableFactions.Length; i++)
            {
                _treesByFaction[PlayableFactions[i]] = new List<TownBuildingDefinition>();
            }

            BuildHavenTree();
            BuildNecropolisTree();
            BuildInfernoTree();
            BuildSylvanTree();
            BuildDungeonTree();
            BuildAcademyTree();
            BuildFortressTree();
        }

        // =========================================================================
        // 1. HAVEN (5x6 Grid - Preserves all legacy Haven buildingIds & aliases)
        // =========================================================================
        private static void BuildHavenTree()
        {
            const Faction f = Faction.Haven;

            // Col 0: Economy Spine (r0..r3)
            Register(f, new TownBuildingDefinition(
                "village_hall", "Village Hall", "Foundation of your Haven settlement. Generates 500 gold daily.",
                "VH", TownBuildingCategory.Economy, TownBuildingType.VillageHall,
                col: 0, row: 0, reqTownLvl: 0, cost: new BuildingCost(0), prereqs: null, dailyIncome: 500));

            Register(f, new TownBuildingDefinition(
                "town_hall", "Town Hall", "Increases daily town gold income to 1,000 gold.",
                "TH", TownBuildingCategory.Economy, TownBuildingType.TownHall,
                col: 0, row: 1, reqTownLvl: 3, cost: new BuildingCost(2500, 5, 5),
                prereqs: new List<string> { "village_hall", "tavern" }, dailyIncome: 1000));

            Register(f, new TownBuildingDefinition(
                "city_hall", "City Hall", "Increases daily town gold income to 2,000 gold.",
                "CH", TownBuildingCategory.Economy, TownBuildingType.CityHall,
                col: 0, row: 2, reqTownLvl: 9, cost: new BuildingCost(5000, 10, 10, 2),
                prereqs: new List<string> { "town_hall", "mage_guild_1", "marketplace", "blacksmith" }, dailyIncome: 2000));

            Register(f, new TownBuildingDefinition(
                "capitol", "Capitol", "Crown jewel of your realm. Generates 4,000 gold daily.",
                "CAP", TownBuildingCategory.Economy, TownBuildingType.Capitol,
                col: 0, row: 3, reqTownLvl: 15, cost: new BuildingCost(10000, 15, 15, 5),
                prereqs: new List<string> { "city_hall", "castle" }, dailyIncome: 4000));

            // Col 1: Tavern (r0), Fortification Spine (r1..r3), T6 Cavalier (r5)
            Register(f, new TownBuildingDefinition(
                "tavern", "Tavern", "Increases garrison morale by +1 and allows hiring heroes.",
                "TAV", TownBuildingCategory.Utility, TownBuildingType.Tavern,
                col: 1, row: 0, reqTownLvl: 0, cost: new BuildingCost(1000, 5)));

            Register(f, new TownBuildingDefinition(
                "fort", "Fort", "Defensive stone walls that enable military dwelling construction.",
                "FRT", TownBuildingCategory.Fortification, TownBuildingType.Fort,
                col: 1, row: 1, reqTownLvl: 0, cost: new BuildingCost(5000, 10, 10)));

            Register(f, new TownBuildingDefinition(
                "citadel", "Citadel", "Increases weekly creature growth by +50% and adds a central tower.",
                "CIT", TownBuildingCategory.Fortification, TownBuildingType.Citadel,
                col: 1, row: 2, reqTownLvl: 6, cost: new BuildingCost(5000, 5, 5),
                prereqs: new List<string> { "fort" }, growthBonus: 0.50f));

            Register(f, new TownBuildingDefinition(
                "castle", "Castle", "Doubles weekly creature growth (+100%) and adds flanking towers.",
                "CAS", TownBuildingCategory.Fortification, TownBuildingType.Castle,
                col: 1, row: 3, reqTownLvl: 12, cost: new BuildingCost(10000, 10, 10),
                prereqs: new List<string> { "citadel" }, growthBonus: 1.00f));

            RegisterDwellingPair(f,
                "dwelling_haven_t6", "Training Ground", "Allows recruitment of Tier 6 Cavaliers (+2 weekly).",
                "dwelling_haven_t6_up", "Hall of Heroes", "Unlocks Paladin and Champion upgrades for Cavaliers.",
                col: 1, row: 5, tier: 6, weeklyGrowth: 2,
                baseReqLvl: 12, upgReqLvl: 14,
                baseCost: new BuildingCost(8000, 10, 10, 4), upgCost: new BuildingCost(10000, 10, 10, 6),
                basePrereqs: new List<string> { "castle", "dwelling_haven_t5" });

            // Col 2: Blacksmith (r0), Single-Square Mage Guild L1..5 (r1), T5 Priest (r3), T7 Angel (r5)
            Register(f, new TownBuildingDefinition(
                "blacksmith", "Blacksmith", "Equips visiting heroes with warmachines and siege repairs.",
                "BSM", TownBuildingCategory.Utility, TownBuildingType.Blacksmith,
                col: 2, row: 0, reqTownLvl: 0, cost: new BuildingCost(1000, 5),
                prereqs: new List<string> { "village_hall" }));

            RegisterMageGuildChain(f, "mage_guild", "Mage Guild", "Light and Destructive", col: 2, row: 1);

            RegisterDwellingPair(f,
                "dwelling_haven_t5", "Monastery", "Allows recruitment of Tier 5 Priests (+3 weekly).",
                "dwelling_haven_t5_up", "Cathedral", "Unlocks Inquisitor and Zealot upgrades for Priests.",
                col: 2, row: 3, tier: 5, weeklyGrowth: 3,
                baseReqLvl: 9, upgReqLvl: 11,
                baseCost: new BuildingCost(4500, 5, 5, 2), upgCost: new BuildingCost(6000, 5, 5, 4),
                basePrereqs: new List<string> { "mage_guild_1", "dwelling_haven_t4" });

            RegisterDwellingPair(f,
                "dwelling_haven_t7", "Altar of Light", "Allows recruitment of Tier 7 Angels (+1 weekly).",
                "dwelling_haven_t7_up", "Sanctuary of Angels", "Unlocks Archangel and Seraph upgrades for Angels.",
                col: 2, row: 5, tier: 7, weeklyGrowth: 1,
                baseReqLvl: 15, upgReqLvl: 18,
                baseCost: new BuildingCost(15000, 15, 15, 10), upgCost: new BuildingCost(20000, 20, 20, 15),
                basePrereqs: new List<string> { "dwelling_haven_t5", "castle" });

            // Col 3: Marketplace (r0), Resource Silo (r1), Faction Special (r3)
            Register(f, new TownBuildingDefinition(
                "marketplace", "Marketplace", "Enables resource trading with improved kingdom exchange rates.",
                "MKT", TownBuildingCategory.Utility, TownBuildingType.Marketplace,
                col: 3, row: 0, reqTownLvl: 0, cost: new BuildingCost(1000, 5),
                prereqs: new List<string> { "village_hall" }));

            Register(f, new TownBuildingDefinition(
                "resource_silo", "Resource Silo", "Generates bonus strategic resources for your kingdom daily.",
                "SIL", TownBuildingCategory.Utility, TownBuildingType.ResourceSilo,
                col: 3, row: 1, reqTownLvl: 6, cost: new BuildingCost(5000, 5, 5),
                prereqs: new List<string> { "marketplace" }));

            Register(f, new TownBuildingDefinition(
                "haven_hall_of_glory", "Hall of Glory", "Inspires Haven armies and bolsters garrison training.",
                "SPC", TownBuildingCategory.Special, TownBuildingType.FactionSpecial1,
                col: 3, row: 3, reqTownLvl: 9, cost: new BuildingCost(3000, 5, 5, 2),
                prereqs: new List<string> { "resource_silo" }));

            // Col 4: Dwellings T1 (r0) -> T2 (r1) -> T3 (r2) -> T4 (r4)
            RegisterDwellingPair(f,
                "dwelling_t1", "Peasant Hut", "Allows recruitment of Tier 1 Peasants (+22 weekly).",
                "dwelling_t1_up", "Conscript Barracks", "Unlocks Conscript and Brute upgrades for Peasants.",
                col: 4, row: 0, tier: 1, weeklyGrowth: 22,
                baseReqLvl: 0, upgReqLvl: 3,
                baseCost: new BuildingCost(500), upgCost: new BuildingCost(1000, 5),
                basePrereqs: new List<string> { "fort" },
                legacyBaseAlias: "dwelling_haven_t1", legacyUpgAlias: "dwelling_haven_t1_up");

            RegisterDwellingPair(f,
                "dwelling_t2", "Archer Tower", "Allows recruitment of Tier 2 Archers (+12 weekly).",
                "dwelling_t2_up", "Marksman Tower", "Unlocks Marksman and Crossbowman upgrades for Archers.",
                col: 4, row: 1, tier: 2, weeklyGrowth: 12,
                baseReqLvl: 3, upgReqLvl: 5,
                baseCost: new BuildingCost(1000, 5), upgCost: new BuildingCost(1500, 5, 5),
                basePrereqs: new List<string> { "dwelling_t1" },
                legacyBaseAlias: "dwelling_haven_t2", legacyUpgAlias: "dwelling_haven_t2_up");

            RegisterDwellingPair(f,
                "dwelling_t3", "Footman Barracks", "Allows recruitment of Tier 3 Footmen (+10 weekly).",
                "dwelling_t3_up", "Squire Grounds", "Unlocks Squire and Vindicator upgrades for Footmen.",
                col: 4, row: 2, tier: 3, weeklyGrowth: 10,
                baseReqLvl: 3, upgReqLvl: 6,
                baseCost: new BuildingCost(1500, 5, 5), upgCost: new BuildingCost(2500, 5, 5),
                basePrereqs: new List<string> { "dwelling_t2", "blacksmith" },
                legacyBaseAlias: "dwelling_haven_t3", legacyUpgAlias: "dwelling_haven_t3_up");

            RegisterDwellingPair(f,
                "dwelling_haven_t4", "Griffin Tower", "Allows recruitment of Tier 4 Griffins (+5 weekly).",
                "dwelling_haven_t4_up", "Imperial Aviary", "Unlocks Imperial Griffin and Battle Griffin upgrades.",
                col: 4, row: 4, tier: 4, weeklyGrowth: 5,
                baseReqLvl: 6, upgReqLvl: 9,
                baseCost: new BuildingCost(3000, 5, 5, 1), upgCost: new BuildingCost(4000, 5, 5, 2),
                basePrereqs: new List<string> { "dwelling_t3" });
        }

        // =========================================================================
        // 2. NECROPOLIS (5x6 Grid - Preserves all legacy necro_* buildingIds)
        // =========================================================================
        private static void BuildNecropolisTree()
        {
            const Faction f = Faction.Necropolis;

            // Col 0: Economy Spine (r0..r3)
            Register(f, new TownBuildingDefinition(
                "necro_village_hall", "Cursed Hall", "Foundation of your Necropolis. Generates 500 gold daily.",
                "VH", TownBuildingCategory.Economy, TownBuildingType.VillageHall,
                col: 0, row: 0, reqTownLvl: 0, cost: new BuildingCost(0), prereqs: null, dailyIncome: 500));

            Register(f, new TownBuildingDefinition(
                "necro_town_hall", "Necro Town Hall", "Increases daily town gold income to 1,000 gold.",
                "TH", TownBuildingCategory.Economy, TownBuildingType.TownHall,
                col: 0, row: 1, reqTownLvl: 3, cost: new BuildingCost(2500, 5, 5),
                prereqs: new List<string> { "necro_village_hall", "necro_tavern" }, dailyIncome: 1000));

            Register(f, new TownBuildingDefinition(
                "necro_city_hall", "Necro City Hall", "Increases daily town gold income to 2,000 gold.",
                "CH", TownBuildingCategory.Economy, TownBuildingType.CityHall,
                col: 0, row: 2, reqTownLvl: 9, cost: new BuildingCost(5000, 10, 10, 2),
                prereqs: new List<string> { "necro_town_hall", "necro_mage_guild_1", "necro_marketplace", "necro_blacksmith" }, dailyIncome: 2000));

            Register(f, new TownBuildingDefinition(
                "necro_capitol", "Necro Capitol", "Supreme dark citadel. Generates 4,000 gold daily.",
                "CAP", TownBuildingCategory.Economy, TownBuildingType.Capitol,
                col: 0, row: 3, reqTownLvl: 15, cost: new BuildingCost(10000, 15, 15, 5),
                prereqs: new List<string> { "necro_city_hall", "necro_castle" }, dailyIncome: 4000));

            // Col 1: Tavern (r0), Single-Square Mage Guild L1..5 (r1), T5 Lich (r3), T7 Bone Dragon (r5)
            Register(f, new TownBuildingDefinition(
                "necro_tavern", "Tomb Tavern", "Allows recruiting dark heroes and bolsters garrison resolve.",
                "TAV", TownBuildingCategory.Utility, TownBuildingType.Tavern,
                col: 1, row: 0, reqTownLvl: 0, cost: new BuildingCost(1000, 5)));

            RegisterMageGuildChain(f, "necro_mage_guild", "Mage Guild", "Dark and Summoning", col: 1, row: 1);

            RegisterDwellingPair(f,
                "dwelling_necro_t5", "Unholy Sepulcher", "Allows recruitment of Tier 5 Liches (+3 weekly).",
                "dwelling_necro_t5_up", "Lich Vault", "Unlocks Archlich and Lich Master upgrades for Liches.",
                col: 1, row: 3, tier: 5, weeklyGrowth: 3,
                baseReqLvl: 9, upgReqLvl: 11,
                baseCost: new BuildingCost(4500, 5, 5, 2), upgCost: new BuildingCost(6000, 5, 5, 4),
                basePrereqs: new List<string> { "necro_mage_guild_1", "dwelling_necro_t4" });

            RegisterDwellingPair(f,
                "dwelling_necro_t7", "Dragon Vault", "Allows recruitment of Tier 7 Bone Dragons (+1 weekly).",
                "dwelling_necro_t7_up", "Boneyard", "Unlocks Spectral Dragon and Ghost Dragon upgrades.",
                col: 1, row: 5, tier: 7, weeklyGrowth: 1,
                baseReqLvl: 15, upgReqLvl: 18,
                baseCost: new BuildingCost(15000, 15, 15, 10), upgCost: new BuildingCost(20000, 20, 20, 15),
                basePrereqs: new List<string> { "dwelling_necro_t5", "necro_castle" });

            // Col 2: Blacksmith (r0), Fortification Spine (r1..r3), T6 Wight (r5)
            Register(f, new TownBuildingDefinition(
                "necro_blacksmith", "Dark Blacksmith", "Forges siege engines and bone-clad warmachines.",
                "BSM", TownBuildingCategory.Utility, TownBuildingType.Blacksmith,
                col: 2, row: 0, reqTownLvl: 0, cost: new BuildingCost(1000, 5),
                prereqs: new List<string> { "necro_village_hall" }));

            Register(f, new TownBuildingDefinition(
                "necro_fort", "Bone Fort", "Provides ossuary walls and enables undead dwelling construction.",
                "FRT", TownBuildingCategory.Fortification, TownBuildingType.Fort,
                col: 2, row: 1, reqTownLvl: 0, cost: new BuildingCost(5000, 10, 10)));

            Register(f, new TownBuildingDefinition(
                "necro_citadel", "Citadel of Death", "Increases weekly undead growth by +50% and adds a dark tower.",
                "CIT", TownBuildingCategory.Fortification, TownBuildingType.Citadel,
                col: 2, row: 2, reqTownLvl: 6, cost: new BuildingCost(5000, 5, 5),
                prereqs: new List<string> { "necro_fort" }, growthBonus: 0.50f));

            Register(f, new TownBuildingDefinition(
                "necro_castle", "Necropolis Castle", "Doubles weekly undead growth (+100%) and adds flanking bone towers.",
                "CAS", TownBuildingCategory.Fortification, TownBuildingType.Castle,
                col: 2, row: 3, reqTownLvl: 12, cost: new BuildingCost(10000, 10, 10),
                prereqs: new List<string> { "necro_citadel" }, growthBonus: 1.00f));

            RegisterDwellingPair(f,
                "dwelling_necro_t6", "Mausoleum", "Allows recruitment of Tier 6 Wights (+2 weekly).",
                "dwelling_necro_t6_up", "Hall of Darkness", "Unlocks Wraith and Banshee upgrades for Wights.",
                col: 2, row: 5, tier: 6, weeklyGrowth: 2,
                baseReqLvl: 12, upgReqLvl: 14,
                baseCost: new BuildingCost(8000, 10, 10, 4), upgCost: new BuildingCost(10000, 10, 10, 6),
                basePrereqs: new List<string> { "necro_castle", "dwelling_necro_t5" });

            // Col 3: Marketplace (r0), Silo (r1), Necromancy Amplifier (r3)
            Register(f, new TownBuildingDefinition(
                "necro_marketplace", "Black Market", "Enables resource trading with shadowy merchants.",
                "MKT", TownBuildingCategory.Utility, TownBuildingType.Marketplace,
                col: 3, row: 0, reqTownLvl: 0, cost: new BuildingCost(1000, 5),
                prereqs: new List<string> { "necro_village_hall" }));

            Register(f, new TownBuildingDefinition(
                "necro_silo", "Cursed Silo", "Generates bonus strategic resources for your kingdom daily.",
                "SIL", TownBuildingCategory.Utility, TownBuildingType.ResourceSilo,
                col: 3, row: 1, reqTownLvl: 6, cost: new BuildingCost(5000, 5, 5),
                prereqs: new List<string> { "necro_marketplace" }));

            Register(f, new TownBuildingDefinition(
                "necro_amplifier", "Necromancy Amplifier", "Amplifies dark energy for all allied necromancers.",
                "SPC", TownBuildingCategory.Special, TownBuildingType.FactionSpecial1,
                col: 3, row: 3, reqTownLvl: 6, cost: new BuildingCost(3000, 5, 5, 2),
                prereqs: new List<string> { "necro_silo", "necro_mage_guild_1" }));

            // Col 4: Dwellings T1 (r0) -> T2 (r1) -> T3 (r2) -> T4 (r4)
            RegisterDwellingPair(f,
                "dwelling_necro_t1", "Graveyard", "Allows recruitment of Tier 1 Skeletons (+20 weekly).",
                "dwelling_necro_t1_up", "Cursed Crypt", "Unlocks Skeleton Archer and Skeleton Warrior upgrades.",
                col: 4, row: 0, tier: 1, weeklyGrowth: 20,
                baseReqLvl: 0, upgReqLvl: 3,
                baseCost: new BuildingCost(500), upgCost: new BuildingCost(1000, 5),
                basePrereqs: new List<string> { "necro_fort" });

            RegisterDwellingPair(f,
                "dwelling_necro_t2", "Rotting Tomb", "Allows recruitment of Tier 2 Zombies (+15 weekly).",
                "dwelling_necro_t2_up", "Plague Tomb", "Unlocks Plague Zombie and Rot Zombie upgrades.",
                col: 4, row: 1, tier: 2, weeklyGrowth: 15,
                baseReqLvl: 3, upgReqLvl: 5,
                baseCost: new BuildingCost(1000, 5), upgCost: new BuildingCost(1500, 5, 5),
                basePrereqs: new List<string> { "dwelling_necro_t1" });

            RegisterDwellingPair(f,
                "dwelling_necro_t3", "Haunted Spire", "Allows recruitment of Tier 3 Ghosts (+9 weekly).",
                "dwelling_necro_t3_up", "Specter Spire", "Unlocks Spectre and Poltergeist upgrades for Ghosts.",
                col: 4, row: 2, tier: 3, weeklyGrowth: 9,
                baseReqLvl: 3, upgReqLvl: 6,
                baseCost: new BuildingCost(1500, 5, 5), upgCost: new BuildingCost(2500, 5, 5),
                basePrereqs: new List<string> { "dwelling_necro_t2", "necro_blacksmith" });

            RegisterDwellingPair(f,
                "dwelling_necro_t4", "Vampire Mansion", "Allows recruitment of Tier 4 Vampires (+5 weekly).",
                "dwelling_necro_t4_up", "Blood Palace", "Unlocks Vampire Lord and Vampire Prince upgrades.",
                col: 4, row: 4, tier: 4, weeklyGrowth: 5,
                baseReqLvl: 6, upgReqLvl: 9,
                baseCost: new BuildingCost(3000, 5, 5, 1), upgCost: new BuildingCost(4000, 5, 5, 2),
                basePrereqs: new List<string> { "dwelling_necro_t3" });
        }

        // =========================================================================
        // 3. INFERNO (5x6 Grid - Center Demonic Spine + Brimstone Magic)
        // =========================================================================
        private static void BuildInfernoTree()
        {
            const Faction f = Faction.Inferno;

            // Col 0: Economy Spine (r0..r3)
            Register(f, new TownBuildingDefinition(
                "inf_village_hall", "Infernal Hall", "Foundation of your Inferno stronghold. Generates 500 gold daily.",
                "VH", TownBuildingCategory.Economy, TownBuildingType.VillageHall,
                col: 0, row: 0, reqTownLvl: 0, cost: new BuildingCost(0), prereqs: null, dailyIncome: 500));

            Register(f, new TownBuildingDefinition(
                "inf_town_hall", "Hall of Torment", "Increases daily town gold income to 1,000 gold.",
                "TH", TownBuildingCategory.Economy, TownBuildingType.TownHall,
                col: 0, row: 1, reqTownLvl: 3, cost: new BuildingCost(2500, 5, 5),
                prereqs: new List<string> { "inf_village_hall", "inf_tavern" }, dailyIncome: 1000));

            Register(f, new TownBuildingDefinition(
                "inf_city_hall", "Citadel of Flame", "Increases daily town gold income to 2,000 gold.",
                "CH", TownBuildingCategory.Economy, TownBuildingType.CityHall,
                col: 0, row: 2, reqTownLvl: 9, cost: new BuildingCost(5000, 10, 10, 2),
                prereqs: new List<string> { "inf_town_hall", "inf_mage_guild_1", "inf_marketplace", "inf_blacksmith" }, dailyIncome: 2000));

            Register(f, new TownBuildingDefinition(
                "inf_capitol", "Demon Capitol", "Seat of Sheogh dominion. Generates 4,000 gold daily.",
                "CAP", TownBuildingCategory.Economy, TownBuildingType.Capitol,
                col: 0, row: 3, reqTownLvl: 15, cost: new BuildingCost(10000, 15, 15, 5),
                prereqs: new List<string> { "inf_city_hall", "inf_castle" }, dailyIncome: 4000));

            // Col 1: Tavern (r0), Fortification Spine (r1..r3), T7 Devil (r5)
            Register(f, new TownBuildingDefinition(
                "inf_tavern", "Brimstone Tavern", "Recruits demonic warlords and fuels infernal fury.",
                "TAV", TownBuildingCategory.Utility, TownBuildingType.Tavern,
                col: 1, row: 0, reqTownLvl: 0, cost: new BuildingCost(1000, 5)));

            Register(f, new TownBuildingDefinition(
                "inf_fort", "Infernal Fort", "Obsidian walls that enable demonic dwelling construction.",
                "FRT", TownBuildingCategory.Fortification, TownBuildingType.Fort,
                col: 1, row: 1, reqTownLvl: 0, cost: new BuildingCost(5000, 10, 10)));

            Register(f, new TownBuildingDefinition(
                "inf_citadel", "Brimstone Citadel", "Increases weekly demon growth by +50% with fiery ramparts.",
                "CIT", TownBuildingCategory.Fortification, TownBuildingType.Citadel,
                col: 1, row: 2, reqTownLvl: 6, cost: new BuildingCost(5000, 5, 5),
                prereqs: new List<string> { "inf_fort" }, growthBonus: 0.50f));

            Register(f, new TownBuildingDefinition(
                "inf_castle", "Obsidian Castle", "Doubles weekly demon growth (+100%) with hellfire towers.",
                "CAS", TownBuildingCategory.Fortification, TownBuildingType.Castle,
                col: 1, row: 3, reqTownLvl: 12, cost: new BuildingCost(10000, 10, 10),
                prereqs: new List<string> { "inf_citadel" }, growthBonus: 1.00f));

            RegisterDwellingPair(f,
                "dwelling_inf_t7", "Forsaken Palace", "Allows recruitment of Tier 7 Devils (+1 weekly).",
                "dwelling_inf_t7_up", "Abyssal Palace", "Unlocks Arch Devil and Arch Demon upgrades.",
                col: 1, row: 5, tier: 7, weeklyGrowth: 1,
                baseReqLvl: 15, upgReqLvl: 18,
                baseCost: new BuildingCost(15000, 15, 15, 10), upgCost: new BuildingCost(20000, 20, 20, 15),
                basePrereqs: new List<string> { "inf_castle", "dwelling_inf_t6" });

            // Col 2: Center Demonic Dwellings T1 (r0) -> T2 (r1) -> T3 (r2) -> T5 Charger (r4)
            RegisterDwellingPair(f,
                "dwelling_inf_t1", "Imp Crucible", "Allows recruitment of Tier 1 Imps (+16 weekly).",
                "dwelling_inf_t1_up", "Familiar Foundry", "Unlocks Familiar and Vermin upgrades for Imps.",
                col: 2, row: 0, tier: 1, weeklyGrowth: 16,
                baseReqLvl: 0, upgReqLvl: 3,
                baseCost: new BuildingCost(500), upgCost: new BuildingCost(1000, 5),
                basePrereqs: new List<string> { "inf_fort" });

            RegisterDwellingPair(f,
                "dwelling_inf_t2", "Demon Gate", "Allows recruitment of Tier 2 Horned Demons (+15 weekly).",
                "dwelling_inf_t2_up", "Overseer Gate", "Unlocks Horned Overseer and Horned Grunt upgrades.",
                col: 2, row: 1, tier: 2, weeklyGrowth: 15,
                baseReqLvl: 3, upgReqLvl: 5,
                baseCost: new BuildingCost(1000, 5), upgCost: new BuildingCost(1500, 5, 5),
                basePrereqs: new List<string> { "dwelling_inf_t1" });

            RegisterDwellingPair(f,
                "dwelling_inf_t3", "Kennel", "Allows recruitment of Tier 3 Hell Hounds (+8 weekly).",
                "dwelling_inf_t3_up", "Cerberus Kennel", "Unlocks Cerberus and Firehound upgrades.",
                col: 2, row: 2, tier: 3, weeklyGrowth: 8,
                baseReqLvl: 3, upgReqLvl: 6,
                baseCost: new BuildingCost(1500, 5, 5), upgCost: new BuildingCost(2500, 5, 5),
                basePrereqs: new List<string> { "dwelling_inf_t2", "inf_blacksmith" });

            RegisterDwellingPair(f,
                "dwelling_inf_t5", "Hellfire Stables", "Allows recruitment of Tier 5 Hell Chargers (+3 weekly).",
                "dwelling_inf_t5_up", "Nightmare Stables", "Unlocks Nightmare and Hell Stallion upgrades.",
                col: 2, row: 4, tier: 5, weeklyGrowth: 3,
                baseReqLvl: 9, upgReqLvl: 11,
                baseCost: new BuildingCost(4500, 5, 5, 2), upgCost: new BuildingCost(6000, 5, 5, 4),
                basePrereqs: new List<string> { "dwelling_inf_t3", "dwelling_inf_t4" });

            // Col 3: Blacksmith (r0), Single-Square Mage Guild L1..5 (r1), T4 Succubus (r3), T6 Pit Fiend (r5)
            Register(f, new TownBuildingDefinition(
                "inf_blacksmith", "Infernal Forge", "Builds infernal siege weapons and ammo carts.",
                "BSM", TownBuildingCategory.Utility, TownBuildingType.Blacksmith,
                col: 3, row: 0, reqTownLvl: 0, cost: new BuildingCost(1000, 5),
                prereqs: new List<string> { "inf_village_hall" }));

            RegisterMageGuildChain(f, "inf_mage_guild", "Mage Guild", "Destructive and Dark", col: 3, row: 1);

            RegisterDwellingPair(f,
                "dwelling_inf_t4", "Hall of Temptation", "Allows recruitment of Tier 4 Succubi (+5 weekly).",
                "dwelling_inf_t4_up", "Hall of Intrigue", "Unlocks Succubus Mistress and Seducer upgrades.",
                col: 3, row: 3, tier: 4, weeklyGrowth: 5,
                baseReqLvl: 6, upgReqLvl: 9,
                baseCost: new BuildingCost(3000, 5, 5, 1), upgCost: new BuildingCost(4000, 5, 5, 2),
                basePrereqs: new List<string> { "inf_mage_guild_1", "dwelling_inf_t2" });

            RegisterDwellingPair(f,
                "dwelling_inf_t6", "Demon Pit", "Allows recruitment of Tier 6 Pit Fiends (+2 weekly).",
                "dwelling_inf_t6_up", "Pit of Despair", "Unlocks Pit Lord and Pit Spawn upgrades.",
                col: 3, row: 5, tier: 6, weeklyGrowth: 2,
                baseReqLvl: 12, upgReqLvl: 14,
                baseCost: new BuildingCost(8000, 10, 10, 4), upgCost: new BuildingCost(10000, 10, 10, 6),
                basePrereqs: new List<string> { "dwelling_inf_t4", "inf_citadel" });

            // Col 4: Marketplace (r0), Resource Silo (r1), Infernal Loom (r3)
            Register(f, new TownBuildingDefinition(
                "inf_marketplace", "Demon Market", "Trades plundered wealth across dark caravans.",
                "MKT", TownBuildingCategory.Utility, TownBuildingType.Marketplace,
                col: 4, row: 0, reqTownLvl: 0, cost: new BuildingCost(1000, 5),
                prereqs: new List<string> { "inf_village_hall" }));

            Register(f, new TownBuildingDefinition(
                "inf_silo", "Brimstone Silo", "Generates bonus strategic resources for Sheogh daily.",
                "SIL", TownBuildingCategory.Utility, TownBuildingType.ResourceSilo,
                col: 4, row: 1, reqTownLvl: 6, cost: new BuildingCost(5000, 5, 5),
                prereqs: new List<string> { "inf_marketplace" }));

            Register(f, new TownBuildingDefinition(
                "inf_infernal_loom", "Infernal Loom", "Channels demonic gating energies across the stronghold.",
                "SPC", TownBuildingCategory.Special, TownBuildingType.FactionSpecial1,
                col: 4, row: 3, reqTownLvl: 9, cost: new BuildingCost(3000, 5, 5, 2),
                prereqs: new List<string> { "inf_silo" }));
        }

        // =========================================================================
        // 4. SYLVAN (5x6 Grid - Woodland Groves + Elven Magic)
        // =========================================================================
        private static void BuildSylvanTree()
        {
            const Faction f = Faction.Sylvan;

            // Col 0: Economy Spine (r0..r3)
            Register(f, new TownBuildingDefinition(
                "syl_village_hall", "Village Glade", "Foundation of your Sylvan haven. Generates 500 gold daily.",
                "VH", TownBuildingCategory.Economy, TownBuildingType.VillageHall,
                col: 0, row: 0, reqTownLvl: 0, cost: new BuildingCost(0), prereqs: null, dailyIncome: 500));

            Register(f, new TownBuildingDefinition(
                "syl_town_hall", "Town Glade", "Increases daily town gold income to 1,000 gold.",
                "TH", TownBuildingCategory.Economy, TownBuildingType.TownHall,
                col: 0, row: 1, reqTownLvl: 3, cost: new BuildingCost(2500, 5, 5),
                prereqs: new List<string> { "syl_village_hall", "syl_tavern" }, dailyIncome: 1000));

            Register(f, new TownBuildingDefinition(
                "syl_city_hall", "Elder Hall", "Increases daily town gold income to 2,000 gold.",
                "CH", TownBuildingCategory.Economy, TownBuildingType.CityHall,
                col: 0, row: 2, reqTownLvl: 9, cost: new BuildingCost(5000, 10, 10, 2),
                prereqs: new List<string> { "syl_town_hall", "syl_mage_guild_1", "syl_marketplace", "syl_blacksmith" }, dailyIncome: 2000));

            Register(f, new TownBuildingDefinition(
                "syl_capitol", "Sylvan Capitol", "Heart of Irollan. Generates 4,000 gold daily.",
                "CAP", TownBuildingCategory.Economy, TownBuildingType.Capitol,
                col: 0, row: 3, reqTownLvl: 15, cost: new BuildingCost(10000, 15, 15, 5),
                prereqs: new List<string> { "syl_city_hall", "syl_castle" }, dailyIncome: 4000));

            // Col 1: Tavern (r0), Fortification Spine (r1..r3), T7 Green Dragon (r5)
            Register(f, new TownBuildingDefinition(
                "syl_tavern", "Woodland Tavern", "Recruits elven rangers and raises garrison morale.",
                "TAV", TownBuildingCategory.Utility, TownBuildingType.Tavern,
                col: 1, row: 0, reqTownLvl: 0, cost: new BuildingCost(1000, 5)));

            Register(f, new TownBuildingDefinition(
                "syl_fort", "Briar Fort", "Living timber walls enabling woodland dwelling construction.",
                "FRT", TownBuildingCategory.Fortification, TownBuildingType.Fort,
                col: 1, row: 1, reqTownLvl: 0, cost: new BuildingCost(5000, 10, 10)));

            Register(f, new TownBuildingDefinition(
                "syl_citadel", "Sylvan Citadel", "Increases weekly forest growth by +50% with watchtowers.",
                "CIT", TownBuildingCategory.Fortification, TownBuildingType.Citadel,
                col: 1, row: 2, reqTownLvl: 6, cost: new BuildingCost(5000, 5, 5),
                prereqs: new List<string> { "syl_fort" }, growthBonus: 0.50f));

            Register(f, new TownBuildingDefinition(
                "syl_castle", "Emerald Castle", "Doubles weekly forest growth (+100%) with ancient spires.",
                "CAS", TownBuildingCategory.Fortification, TownBuildingType.Castle,
                col: 1, row: 3, reqTownLvl: 12, cost: new BuildingCost(10000, 10, 10),
                prereqs: new List<string> { "syl_citadel" }, growthBonus: 1.00f));

            RegisterDwellingPair(f,
                "dwelling_syl_t7", "Dragon Altar", "Allows recruitment of Tier 7 Green Dragons (+1 weekly).",
                "dwelling_syl_t7_up", "Emerald Sanctuary", "Unlocks Emerald Dragon and Crystal Dragon upgrades.",
                col: 1, row: 5, tier: 7, weeklyGrowth: 1,
                baseReqLvl: 15, upgReqLvl: 18,
                baseCost: new BuildingCost(15000, 15, 15, 10), upgCost: new BuildingCost(20000, 20, 20, 15),
                basePrereqs: new List<string> { "syl_castle", "dwelling_syl_t6" });

            // Col 2: Blacksmith (r0), Single-Square Mage Guild L1..5 (r1), T4 Druid (r2), T5 Unicorn (r4)
            Register(f, new TownBuildingDefinition(
                "syl_blacksmith", "Elven Fletcher", "Supplies elven ballistas and ammunition carts.",
                "BSM", TownBuildingCategory.Utility, TownBuildingType.Blacksmith,
                col: 2, row: 0, reqTownLvl: 0, cost: new BuildingCost(1000, 5),
                prereqs: new List<string> { "syl_village_hall" }));

            RegisterMageGuildChain(f, "syl_mage_guild", "Mage Guild", "Light and Destructive", col: 2, row: 1);

            RegisterDwellingPair(f,
                "dwelling_syl_t4", "Stone Circle", "Allows recruitment of Tier 4 Druids (+4 weekly).",
                "dwelling_syl_t4_up", "High Circle", "Unlocks Druid Elder and High Druid upgrades.",
                col: 2, row: 2, tier: 4, weeklyGrowth: 4,
                baseReqLvl: 6, upgReqLvl: 9,
                baseCost: new BuildingCost(3000, 5, 5, 1), upgCost: new BuildingCost(4000, 5, 5, 2),
                basePrereqs: new List<string> { "syl_mage_guild_1", "dwelling_syl_t3" });

            RegisterDwellingPair(f,
                "dwelling_syl_t5", "Unicorn Glade", "Allows recruitment of Tier 5 Unicorns (+3 weekly).",
                "dwelling_syl_t5_up", "Silver Glade", "Unlocks Silver Unicorn and Pristine Unicorn upgrades.",
                col: 2, row: 4, tier: 5, weeklyGrowth: 3,
                baseReqLvl: 9, upgReqLvl: 11,
                baseCost: new BuildingCost(4500, 5, 5, 2), upgCost: new BuildingCost(6000, 5, 5, 4),
                basePrereqs: new List<string> { "dwelling_syl_t4" });

            // Col 3: Marketplace (r0), Silo (r1), Avengers Guild (r3), T6 Treant (r5)
            Register(f, new TownBuildingDefinition(
                "syl_marketplace", "Forest Market", "Exchanges timber and gems with woodland traders.",
                "MKT", TownBuildingCategory.Utility, TownBuildingType.Marketplace,
                col: 3, row: 0, reqTownLvl: 0, cost: new BuildingCost(1000, 5),
                prereqs: new List<string> { "syl_village_hall" }));

            Register(f, new TownBuildingDefinition(
                "syl_silo", "Sylvan Silo", "Generates bonus strategic resources for Irollan daily.",
                "SIL", TownBuildingCategory.Utility, TownBuildingType.ResourceSilo,
                col: 3, row: 1, reqTownLvl: 6, cost: new BuildingCost(5000, 5, 5),
                prereqs: new List<string> { "syl_marketplace" }));

            Register(f, new TownBuildingDefinition(
                "syl_avengers_guild", "Avengers Guild", "Trains rangers to strike favored foes with deadly precision.",
                "SPC", TownBuildingCategory.Special, TownBuildingType.FactionSpecial1,
                col: 3, row: 3, reqTownLvl: 9, cost: new BuildingCost(3000, 5, 5, 2),
                prereqs: new List<string> { "syl_silo" }));

            RegisterDwellingPair(f,
                "dwelling_syl_t6", "Ancient Grove", "Allows recruitment of Tier 6 Treants (+2 weekly).",
                "dwelling_syl_t6_up", "Savage Grove", "Unlocks Ancient Treant and Savage Treant upgrades.",
                col: 3, row: 5, tier: 6, weeklyGrowth: 2,
                baseReqLvl: 12, upgReqLvl: 14,
                baseCost: new BuildingCost(8000, 10, 10, 4), upgCost: new BuildingCost(10000, 10, 10, 6),
                basePrereqs: new List<string> { "syl_avengers_guild", "syl_citadel" });

            // Col 4: Dwellings T1 (r0) -> T2 (r1) -> T3 (r3)
            RegisterDwellingPair(f,
                "dwelling_syl_t1", "Blossom Nursery", "Allows recruitment of Tier 1 Pixies (+10 weekly).",
                "dwelling_syl_t1_up", "Sprite Tree", "Unlocks Sprite and Dryad upgrades for Pixies.",
                col: 4, row: 0, tier: 1, weeklyGrowth: 10,
                baseReqLvl: 0, upgReqLvl: 3,
                baseCost: new BuildingCost(500), upgCost: new BuildingCost(1000, 5),
                basePrereqs: new List<string> { "syl_fort" });

            RegisterDwellingPair(f,
                "dwelling_syl_t2", "War Pavilion", "Allows recruitment of Tier 2 Blade Dancers (+9 weekly).",
                "dwelling_syl_t2_up", "Wind Arena", "Unlocks War Dancer and Wind Dancer upgrades.",
                col: 4, row: 1, tier: 2, weeklyGrowth: 9,
                baseReqLvl: 3, upgReqLvl: 5,
                baseCost: new BuildingCost(1000, 5), upgCost: new BuildingCost(1500, 5, 5),
                basePrereqs: new List<string> { "dwelling_syl_t1" });

            RegisterDwellingPair(f,
                "dwelling_syl_t3", "Hunters Cabin", "Allows recruitment of Tier 3 Hunters (+7 weekly).",
                "dwelling_syl_t3_up", "Arcane Lodge", "Unlocks Master Hunter and Arcane Archer upgrades.",
                col: 4, row: 3, tier: 3, weeklyGrowth: 7,
                baseReqLvl: 3, upgReqLvl: 6,
                baseCost: new BuildingCost(1500, 5, 5), upgCost: new BuildingCost(2500, 5, 5),
                basePrereqs: new List<string> { "dwelling_syl_t2", "syl_blacksmith" });
        }

        // =========================================================================
        // 5. DUNGEON (5x6 Grid - Shadow Sorcery Spine + Underdark Beasts)
        // =========================================================================
        private static void BuildDungeonTree()
        {
            const Faction f = Faction.Dungeon;

            // Col 0: Economy Spine (r0..r3)
            Register(f, new TownBuildingDefinition(
                "dng_village_hall", "Cavern Hall", "Foundation of your Dungeon hold. Generates 500 gold daily.",
                "VH", TownBuildingCategory.Economy, TownBuildingType.VillageHall,
                col: 0, row: 0, reqTownLvl: 0, cost: new BuildingCost(0), prereqs: null, dailyIncome: 500));

            Register(f, new TownBuildingDefinition(
                "dng_town_hall", "Shadow Town Hall", "Increases daily town gold income to 1,000 gold.",
                "TH", TownBuildingCategory.Economy, TownBuildingType.TownHall,
                col: 0, row: 1, reqTownLvl: 3, cost: new BuildingCost(2500, 5, 5),
                prereqs: new List<string> { "dng_village_hall", "dng_tavern" }, dailyIncome: 1000));

            Register(f, new TownBuildingDefinition(
                "dng_city_hall", "Obsidian City Hall", "Increases daily town gold income to 2,000 gold.",
                "CH", TownBuildingCategory.Economy, TownBuildingType.CityHall,
                col: 0, row: 2, reqTownLvl: 9, cost: new BuildingCost(5000, 10, 10, 2),
                prereqs: new List<string> { "dng_town_hall", "dng_mage_guild_1", "dng_marketplace", "dng_blacksmith" }, dailyIncome: 2000));

            Register(f, new TownBuildingDefinition(
                "dng_capitol", "Underdark Capitol", "Crown of Ygg-Chall. Generates 4,000 gold daily.",
                "CAP", TownBuildingCategory.Economy, TownBuildingType.Capitol,
                col: 0, row: 3, reqTownLvl: 15, cost: new BuildingCost(10000, 15, 15, 5),
                prereqs: new List<string> { "dng_city_hall", "dng_castle" }, dailyIncome: 4000));

            // Col 1: Tavern (r0), Single-Square Mage Guild L1..5 (r1), T6 Shadow Witch (r3), T7 Shadow Dragon (r5)
            Register(f, new TownBuildingDefinition(
                "dng_tavern", "Shadow Tavern", "Recruits dark-elf warlocks and bolsters covert operations.",
                "TAV", TownBuildingCategory.Utility, TownBuildingType.Tavern,
                col: 1, row: 0, reqTownLvl: 0, cost: new BuildingCost(1000, 5)));

            RegisterMageGuildChain(f, "dng_mage_guild", "Mage Guild", "Destructive and Dark", col: 1, row: 1);

            RegisterDwellingPair(f,
                "dwelling_dng_t6", "Temple of Matriarchs", "Allows recruitment of Tier 6 Shadow Witches (+2 weekly).",
                "dwelling_dng_t6_up", "Sanctum of Mistresses", "Unlocks Shadow Matriarch and Shadow Mistress upgrades.",
                col: 1, row: 3, tier: 6, weeklyGrowth: 2,
                baseReqLvl: 12, upgReqLvl: 14,
                baseCost: new BuildingCost(8000, 10, 10, 4), upgCost: new BuildingCost(10000, 10, 10, 6),
                basePrereqs: new List<string> { "dng_mage_guild_1", "dng_citadel" });

            RegisterDwellingPair(f,
                "dwelling_dng_t7", "Dragon Spire", "Allows recruitment of Tier 7 Shadow Dragons (+1 weekly).",
                "dwelling_dng_t7_up", "Black Dragon Vault", "Unlocks Black Dragon and Red Dragon upgrades.",
                col: 1, row: 5, tier: 7, weeklyGrowth: 1,
                baseReqLvl: 15, upgReqLvl: 18,
                baseCost: new BuildingCost(15000, 15, 15, 10), upgCost: new BuildingCost(20000, 20, 20, 15),
                basePrereqs: new List<string> { "dwelling_dng_t6", "dng_castle" });

            // Col 2: Blacksmith (r0), Fortification Spine (r1..r3), Altar of Elements (r5)
            Register(f, new TownBuildingDefinition(
                "dng_blacksmith", "Dark Forge", "Tempers underdark steel and equips siege engines.",
                "BSM", TownBuildingCategory.Utility, TownBuildingType.Blacksmith,
                col: 2, row: 0, reqTownLvl: 0, cost: new BuildingCost(1000, 5),
                prereqs: new List<string> { "dng_village_hall" }));

            Register(f, new TownBuildingDefinition(
                "dng_fort", "Cavern Fort", "Carved stone battlements enabling underdark dwellings.",
                "FRT", TownBuildingCategory.Fortification, TownBuildingType.Fort,
                col: 2, row: 1, reqTownLvl: 0, cost: new BuildingCost(5000, 10, 10)));

            Register(f, new TownBuildingDefinition(
                "dng_citadel", "Obsidian Citadel", "Increases weekly creature growth by +50%.",
                "CIT", TownBuildingCategory.Fortification, TownBuildingType.Citadel,
                col: 2, row: 2, reqTownLvl: 6, cost: new BuildingCost(5000, 5, 5),
                prereqs: new List<string> { "dng_fort" }, growthBonus: 0.50f));

            Register(f, new TownBuildingDefinition(
                "dng_castle", "Shadow Castle", "Doubles weekly creature growth (+100%) with dark spires.",
                "CAS", TownBuildingCategory.Fortification, TownBuildingType.Castle,
                col: 2, row: 3, reqTownLvl: 12, cost: new BuildingCost(10000, 10, 10),
                prereqs: new List<string> { "dng_citadel" }, growthBonus: 1.00f));

            Register(f, new TownBuildingDefinition(
                "dng_altar_of_elements", "Altar of Elements", "Amplifies elemental chain damage for Dungeon warlocks.",
                "SPC", TownBuildingCategory.Special, TownBuildingType.FactionSpecial1,
                col: 2, row: 5, reqTownLvl: 9, cost: new BuildingCost(3000, 5, 5, 2),
                prereqs: new List<string> { "dng_castle" }));

            // Col 3: Marketplace (r0), Silo (r1), T3 Minotaur (r2), T4 Raider (r4)
            Register(f, new TownBuildingDefinition(
                "dng_marketplace", "Dark Market", "Exchanges underdark gems and ore with shadow guilds.",
                "MKT", TownBuildingCategory.Utility, TownBuildingType.Marketplace,
                col: 3, row: 0, reqTownLvl: 0, cost: new BuildingCost(1000, 5),
                prereqs: new List<string> { "dng_village_hall" }));

            Register(f, new TownBuildingDefinition(
                "dng_silo", "Subterranean Silo", "Generates bonus strategic resources daily.",
                "SIL", TownBuildingCategory.Utility, TownBuildingType.ResourceSilo,
                col: 3, row: 1, reqTownLvl: 6, cost: new BuildingCost(5000, 5, 5),
                prereqs: new List<string> { "dng_marketplace" }));

            RegisterDwellingPair(f,
                "dwelling_dng_t3", "Labyrinth", "Allows recruitment of Tier 3 Minotaurs (+6 weekly).",
                "dwelling_dng_t3_up", "Taskmaster Arena", "Unlocks Minotaur Guard and Taskmaster upgrades.",
                col: 3, row: 2, tier: 3, weeklyGrowth: 6,
                baseReqLvl: 3, upgReqLvl: 6,
                baseCost: new BuildingCost(1500, 5, 5), upgCost: new BuildingCost(2500, 5, 5),
                basePrereqs: new List<string> { "dwelling_dng_t2", "dng_blacksmith" });

            RegisterDwellingPair(f,
                "dwelling_dng_t4", "Dark Burrow", "Allows recruitment of Tier 4 Dark Raiders (+4 weekly).",
                "dwelling_dng_t4_up", "Grim Stables", "Unlocks Grim Raider and Brisk Raider upgrades.",
                col: 3, row: 4, tier: 4, weeklyGrowth: 4,
                baseReqLvl: 6, upgReqLvl: 9,
                baseCost: new BuildingCost(3000, 5, 5, 1), upgCost: new BuildingCost(4000, 5, 5, 2),
                basePrereqs: new List<string> { "dwelling_dng_t3" });

            // Col 4: Dwellings T1 (r0) -> T2 (r1) -> T5 Hydra (r4)
            RegisterDwellingPair(f,
                "dwelling_dng_t1", "Thieves Den", "Allows recruitment of Tier 1 Scouts (+7 weekly).",
                "dwelling_dng_t1_up", "Assassin Guild", "Unlocks Assassin and Stalker upgrades for Scouts.",
                col: 4, row: 0, tier: 1, weeklyGrowth: 7,
                baseReqLvl: 0, upgReqLvl: 3,
                baseCost: new BuildingCost(500), upgCost: new BuildingCost(1000, 5),
                basePrereqs: new List<string> { "dng_fort" });

            RegisterDwellingPair(f,
                "dwelling_dng_t2", "Blood Arena", "Allows recruitment of Tier 2 Blood Maidens (+5 weekly).",
                "dwelling_dng_t2_up", "Temple of Furies", "Unlocks Blood Fury and Blood Sister upgrades.",
                col: 4, row: 1, tier: 2, weeklyGrowth: 5,
                baseReqLvl: 3, upgReqLvl: 5,
                baseCost: new BuildingCost(1000, 5), upgCost: new BuildingCost(1500, 5, 5),
                basePrereqs: new List<string> { "dwelling_dng_t1" });

            RegisterDwellingPair(f,
                "dwelling_dng_t5", "Hydra Pond", "Allows recruitment of Tier 5 Hydras (+3 weekly).",
                "dwelling_dng_t5_up", "Abyssal Pond", "Unlocks Deep Hydra and Foul Hydra upgrades.",
                col: 4, row: 4, tier: 5, weeklyGrowth: 3,
                baseReqLvl: 9, upgReqLvl: 11,
                baseCost: new BuildingCost(4500, 5, 5, 2), upgCost: new BuildingCost(6000, 5, 5, 4),
                basePrereqs: new List<string> { "dwelling_dng_t2", "dng_citadel" });
        }

        // =========================================================================
        // 6. ACADEMY (5x6 Grid - Artificer Forge Spine + Arcane Library)
        // =========================================================================
        private static void BuildAcademyTree()
        {
            const Faction f = Faction.Academy;

            // Col 0: Economy Spine (r0..r3)
            Register(f, new TownBuildingDefinition(
                "acad_village_hall", "Academy Hall", "Foundation of your Silver City. Generates 500 gold daily.",
                "VH", TownBuildingCategory.Economy, TownBuildingType.VillageHall,
                col: 0, row: 0, reqTownLvl: 0, cost: new BuildingCost(0), prereqs: null, dailyIncome: 500));

            Register(f, new TownBuildingDefinition(
                "acad_town_hall", "Silver Town Hall", "Increases daily town gold income to 1,000 gold.",
                "TH", TownBuildingCategory.Economy, TownBuildingType.TownHall,
                col: 0, row: 1, reqTownLvl: 3, cost: new BuildingCost(2500, 5, 5),
                prereqs: new List<string> { "acad_village_hall", "acad_tavern" }, dailyIncome: 1000));

            Register(f, new TownBuildingDefinition(
                "acad_city_hall", "Arcane City Hall", "Increases daily town gold income to 2,000 gold.",
                "CH", TownBuildingCategory.Economy, TownBuildingType.CityHall,
                col: 0, row: 2, reqTownLvl: 9, cost: new BuildingCost(5000, 10, 10, 2),
                prereqs: new List<string> { "acad_town_hall", "acad_mage_guild_1", "acad_marketplace", "acad_blacksmith" }, dailyIncome: 2000));

            Register(f, new TownBuildingDefinition(
                "acad_capitol", "Silver Capitol", "Pinnacle of the Silver Cities. Generates 4,000 gold daily.",
                "CAP", TownBuildingCategory.Economy, TownBuildingType.Capitol,
                col: 0, row: 3, reqTownLvl: 15, cost: new BuildingCost(10000, 15, 15, 5),
                prereqs: new List<string> { "acad_city_hall", "acad_castle" }, dailyIncome: 4000));

            // Col 1: Tavern (r0), Single-Square Mage Guild L1..5 (r1), Arcane Library (r2), T5 Djinn (r4)
            Register(f, new TownBuildingDefinition(
                "acad_tavern", "Scholars Tavern", "Recruits wizard heroes and raises garrison morale.",
                "TAV", TownBuildingCategory.Utility, TownBuildingType.Tavern,
                col: 1, row: 0, reqTownLvl: 0, cost: new BuildingCost(1000, 5)));

            RegisterMageGuildChain(f, "acad_mage_guild", "Mage Guild", "Summoning and Destructive", col: 1, row: 1);

            Register(f, new TownBuildingDefinition(
                "acad_arcane_library", "Arcane Library", "Expands arcane research and spell mastery for visiting wizards.",
                "SPC", TownBuildingCategory.Special, TownBuildingType.FactionSpecial1,
                col: 1, row: 2, reqTownLvl: 6, cost: new BuildingCost(3000, 5, 5, 2),
                prereqs: new List<string> { "acad_mage_guild_1" }));

            RegisterDwellingPair(f,
                "dwelling_acad_t5", "Silver Pavilion", "Allows recruitment of Tier 5 Djinns (+3 weekly).",
                "dwelling_acad_t5_up", "Sultan Pavilion", "Unlocks Djinn Sultan and Djinn Vizier upgrades.",
                col: 1, row: 4, tier: 5, weeklyGrowth: 3,
                baseReqLvl: 9, upgReqLvl: 11,
                baseCost: new BuildingCost(4500, 5, 5, 2), upgCost: new BuildingCost(6000, 5, 5, 4),
                basePrereqs: new List<string> { "acad_arcane_library" });

            // Col 2: Blacksmith (r0) -> T3 Golem (r1) -> T4 Mage (r3) -> T7 Colossus (r5)
            Register(f, new TownBuildingDefinition(
                "acad_blacksmith", "Artificer Forge", "Crafts mechanical warmachines and golem plating.",
                "BSM", TownBuildingCategory.Utility, TownBuildingType.Blacksmith,
                col: 2, row: 0, reqTownLvl: 0, cost: new BuildingCost(1000, 5),
                prereqs: new List<string> { "acad_village_hall" }));

            RegisterDwellingPair(f,
                "dwelling_acad_t3", "Golem Foundry", "Allows recruitment of Tier 3 Iron Golems (+9 weekly).",
                "dwelling_acad_t3_up", "Steel Foundry", "Unlocks Steel Golem and Magnetic Golem upgrades.",
                col: 2, row: 1, tier: 3, weeklyGrowth: 9,
                baseReqLvl: 3, upgReqLvl: 6,
                baseCost: new BuildingCost(1500, 5, 5), upgCost: new BuildingCost(2500, 5, 5),
                basePrereqs: new List<string> { "acad_blacksmith", "dwelling_acad_t2" });

            RegisterDwellingPair(f,
                "dwelling_acad_t4", "Mage Tower", "Allows recruitment of Tier 4 Mages (+5 weekly).",
                "dwelling_acad_t4_up", "Archmage Tower", "Unlocks Archmage and Battle Mage upgrades.",
                col: 2, row: 3, tier: 4, weeklyGrowth: 5,
                baseReqLvl: 6, upgReqLvl: 9,
                baseCost: new BuildingCost(3000, 5, 5, 1), upgCost: new BuildingCost(4000, 5, 5, 2),
                basePrereqs: new List<string> { "dwelling_acad_t3", "acad_mage_guild_1" });

            RegisterDwellingPair(f,
                "dwelling_acad_t7", "Cloud Colosseum", "Allows recruitment of Tier 7 Colossi (+1 weekly).",
                "dwelling_acad_t7_up", "Storm Spire", "Unlocks Titan and Storm Titan upgrades.",
                col: 2, row: 5, tier: 7, weeklyGrowth: 1,
                baseReqLvl: 15, upgReqLvl: 18,
                baseCost: new BuildingCost(15000, 15, 15, 10), upgCost: new BuildingCost(20000, 20, 20, 15),
                basePrereqs: new List<string> { "dwelling_acad_t4", "acad_castle" });

            // Col 3: Marketplace (r0) -> Silo (r1), Fortification Spine (r2..r4)
            Register(f, new TownBuildingDefinition(
                "acad_marketplace", "Bazaar", "Enables desert caravan trading at favored rates.",
                "MKT", TownBuildingCategory.Utility, TownBuildingType.Marketplace,
                col: 3, row: 0, reqTownLvl: 0, cost: new BuildingCost(1000, 5),
                prereqs: new List<string> { "acad_village_hall" }));

            Register(f, new TownBuildingDefinition(
                "acad_silo", "Alchemical Silo", "Generates bonus strategic resources daily.",
                "SIL", TownBuildingCategory.Utility, TownBuildingType.ResourceSilo,
                col: 3, row: 1, reqTownLvl: 6, cost: new BuildingCost(5000, 5, 5),
                prereqs: new List<string> { "acad_marketplace" }));

            Register(f, new TownBuildingDefinition(
                "acad_fort", "Silver Fort", "Warded marble walls enabling construct and wizard dwellings.",
                "FRT", TownBuildingCategory.Fortification, TownBuildingType.Fort,
                col: 3, row: 2, reqTownLvl: 0, cost: new BuildingCost(5000, 10, 10)));

            Register(f, new TownBuildingDefinition(
                "acad_citadel", "Arcane Citadel", "Increases weekly creature growth by +50%.",
                "CIT", TownBuildingCategory.Fortification, TownBuildingType.Citadel,
                col: 3, row: 3, reqTownLvl: 6, cost: new BuildingCost(5000, 5, 5),
                prereqs: new List<string> { "acad_fort" }, growthBonus: 0.50f));

            Register(f, new TownBuildingDefinition(
                "acad_castle", "Sky Castle", "Doubles weekly creature growth (+100%) with arcane turrets.",
                "CAS", TownBuildingCategory.Fortification, TownBuildingType.Castle,
                col: 3, row: 4, reqTownLvl: 12, cost: new BuildingCost(10000, 10, 10),
                prereqs: new List<string> { "acad_citadel" }, growthBonus: 1.00f));

            // Col 4: Dwellings T1 (r0) -> T2 (r1) -> T6 Rakshasa (r4)
            RegisterDwellingPair(f,
                "dwelling_acad_t1", "Gremlin Workshop", "Allows recruitment of Tier 1 Gremlins (+20 weekly).",
                "dwelling_acad_t1_up", "Master Workshop", "Unlocks Master Gremlin and Gremlin Saboteur upgrades.",
                col: 4, row: 0, tier: 1, weeklyGrowth: 20,
                baseReqLvl: 0, upgReqLvl: 3,
                baseCost: new BuildingCost(500), upgCost: new BuildingCost(1000, 5),
                basePrereqs: new List<string> { "acad_fort" });

            RegisterDwellingPair(f,
                "dwelling_acad_t2", "Stone Parapet", "Allows recruitment of Tier 2 Stone Gargoyles (+14 weekly).",
                "dwelling_acad_t2_up", "Obsidian Parapet", "Unlocks Obsidian Gargoyle and Elemental Gargoyle upgrades.",
                col: 4, row: 1, tier: 2, weeklyGrowth: 14,
                baseReqLvl: 3, upgReqLvl: 5,
                baseCost: new BuildingCost(1000, 5), upgCost: new BuildingCost(1500, 5, 5),
                basePrereqs: new List<string> { "dwelling_acad_t1" });

            RegisterDwellingPair(f,
                "dwelling_acad_t6", "Golden Pavilion", "Allows recruitment of Tier 6 Rakshasa Ranis (+2 weekly).",
                "dwelling_acad_t6_up", "Raja Palace", "Unlocks Rakshasa Raja and Rakshasa Kshatra upgrades.",
                col: 4, row: 4, tier: 6, weeklyGrowth: 2,
                baseReqLvl: 12, upgReqLvl: 14,
                baseCost: new BuildingCost(8000, 10, 10, 4), upgCost: new BuildingCost(10000, 10, 10, 6),
                basePrereqs: new List<string> { "dwelling_acad_t2", "acad_citadel" });
        }

        // =========================================================================
        // 7. FORTRESS (5x6 Grid - Dwarven Runes & Mountain Holds)
        // =========================================================================
        private static void BuildFortressTree()
        {
            const Faction f = Faction.Fortress;

            // Col 0: Economy Spine (r0..r3)
            Register(f, new TownBuildingDefinition(
                "frt_village_hall", "Clan Hall", "Foundation of your Dwarven hold. Generates 500 gold daily.",
                "VH", TownBuildingCategory.Economy, TownBuildingType.VillageHall,
                col: 0, row: 0, reqTownLvl: 0, cost: new BuildingCost(0), prereqs: null, dailyIncome: 500));

            Register(f, new TownBuildingDefinition(
                "frt_town_hall", "Great Hold", "Increases daily town gold income to 1,000 gold.",
                "TH", TownBuildingCategory.Economy, TownBuildingType.TownHall,
                col: 0, row: 1, reqTownLvl: 3, cost: new BuildingCost(2500, 5, 5),
                prereqs: new List<string> { "frt_village_hall", "frt_tavern" }, dailyIncome: 1000));

            Register(f, new TownBuildingDefinition(
                "frt_city_hall", "Mountain City Hall", "Increases daily town gold income to 2,000 gold.",
                "CH", TownBuildingCategory.Economy, TownBuildingType.CityHall,
                col: 0, row: 2, reqTownLvl: 9, cost: new BuildingCost(5000, 10, 10, 2),
                prereqs: new List<string> { "frt_town_hall", "frt_mage_guild_1", "frt_marketplace", "frt_blacksmith" }, dailyIncome: 2000));

            Register(f, new TownBuildingDefinition(
                "frt_capitol", "High King Capitol", "Throne of Grimheim. Generates 4,000 gold daily.",
                "CAP", TownBuildingCategory.Economy, TownBuildingType.Capitol,
                col: 0, row: 3, reqTownLvl: 15, cost: new BuildingCost(10000, 15, 15, 5),
                prereqs: new List<string> { "frt_city_hall", "frt_castle" }, dailyIncome: 4000));

            // Col 1: Tavern (r0), Fortification Spine (r1..r3), T7 Fire Dragon (r5)
            Register(f, new TownBuildingDefinition(
                "frt_tavern", "Mead Hall", "Recruits dwarven runemages and bolsters clan morale.",
                "TAV", TownBuildingCategory.Utility, TownBuildingType.Tavern,
                col: 1, row: 0, reqTownLvl: 0, cost: new BuildingCost(1000, 5)));

            Register(f, new TownBuildingDefinition(
                "frt_fort", "Stone Fort", "Deep-cut granite walls enabling dwarven dwelling construction.",
                "FRT", TownBuildingCategory.Fortification, TownBuildingType.Fort,
                col: 1, row: 1, reqTownLvl: 0, cost: new BuildingCost(5000, 10, 10)));

            Register(f, new TownBuildingDefinition(
                "frt_citadel", "Runic Citadel", "Increases weekly clan growth by +50% with rune towers.",
                "CIT", TownBuildingCategory.Fortification, TownBuildingType.Citadel,
                col: 1, row: 2, reqTownLvl: 6, cost: new BuildingCost(5000, 5, 5),
                prereqs: new List<string> { "frt_fort" }, growthBonus: 0.50f));

            Register(f, new TownBuildingDefinition(
                "frt_castle", "Mountain Castle", "Doubles weekly clan growth (+100%) with fortress bastions.",
                "CAS", TownBuildingCategory.Fortification, TownBuildingType.Castle,
                col: 1, row: 3, reqTownLvl: 12, cost: new BuildingCost(10000, 10, 10),
                prereqs: new List<string> { "frt_citadel" }, growthBonus: 1.00f));

            RegisterDwellingPair(f,
                "dwelling_frt_t7", "Magma Lair", "Allows recruitment of Tier 7 Fire Dragons (+1 weekly).",
                "dwelling_frt_t7_up", "Lava Vault", "Unlocks Magma Dragon and Lava Dragon upgrades.",
                col: 1, row: 5, tier: 7, weeklyGrowth: 1,
                baseReqLvl: 15, upgReqLvl: 18,
                baseCost: new BuildingCost(15000, 15, 15, 10), upgCost: new BuildingCost(20000, 20, 20, 15),
                basePrereqs: new List<string> { "frt_castle", "dwelling_frt_t6" });

            // Col 2: Blacksmith (r0), Single-Square Rune Shrine / Mage Guild L1..5 (r1), T5 Rune Priest (r3), T6 Thane (r5)
            Register(f, new TownBuildingDefinition(
                "frt_blacksmith", "Runic Smithy", "Forges dwarven siege gear and reinforced ammo carts.",
                "BSM", TownBuildingCategory.Utility, TownBuildingType.Blacksmith,
                col: 2, row: 0, reqTownLvl: 0, cost: new BuildingCost(1000, 5),
                prereqs: new List<string> { "frt_village_hall" }));

            RegisterMageGuildChain(f, "frt_mage_guild", "Rune Shrine", "Destructive and Light", col: 2, row: 1);

            RegisterDwellingPair(f,
                "dwelling_frt_t5", "Runic Temple", "Allows recruitment of Tier 5 Rune Priests (+3 weekly).",
                "dwelling_frt_t5_up", "Hall of Keepers", "Unlocks Rune Patriarch and Rune Keeper upgrades.",
                col: 2, row: 3, tier: 5, weeklyGrowth: 3,
                baseReqLvl: 9, upgReqLvl: 11,
                baseCost: new BuildingCost(4500, 5, 5, 2), upgCost: new BuildingCost(6000, 5, 5, 4),
                basePrereqs: new List<string> { "frt_mage_guild_1", "dwelling_frt_t4" });

            RegisterDwellingPair(f,
                "dwelling_frt_t6", "Hall of Thanes", "Allows recruitment of Tier 6 Thanes (+2 weekly).",
                "dwelling_frt_t6_up", "Thunder Hall", "Unlocks Flame Lord and Thunder Thane upgrades.",
                col: 2, row: 5, tier: 6, weeklyGrowth: 2,
                baseReqLvl: 12, upgReqLvl: 14,
                baseCost: new BuildingCost(8000, 10, 10, 4), upgCost: new BuildingCost(10000, 10, 10, 6),
                basePrereqs: new List<string> { "dwelling_frt_t5", "frt_citadel" });

            // Col 3: Marketplace (r0) -> Silo (r1), T4 Brawler (r2), Runic Forge (r4)
            Register(f, new TownBuildingDefinition(
                "frt_marketplace", "Clan Market", "Trades mountain ore and precious gems across holds.",
                "MKT", TownBuildingCategory.Utility, TownBuildingType.Marketplace,
                col: 3, row: 0, reqTownLvl: 0, cost: new BuildingCost(1000, 5),
                prereqs: new List<string> { "frt_village_hall" }));

            Register(f, new TownBuildingDefinition(
                "frt_silo", "Mountain Silo", "Generates bonus strategic resources for Grimheim daily.",
                "SIL", TownBuildingCategory.Utility, TownBuildingType.ResourceSilo,
                col: 3, row: 1, reqTownLvl: 6, cost: new BuildingCost(5000, 5, 5),
                prereqs: new List<string> { "frt_marketplace" }));

            RegisterDwellingPair(f,
                "dwelling_frt_t4", "Brawler Arena", "Allows recruitment of Tier 4 Brawlers (+6 weekly).",
                "dwelling_frt_t4_up", "Battlerager Hall", "Unlocks Berserker and Battlerager upgrades.",
                col: 3, row: 2, tier: 4, weeklyGrowth: 6,
                baseReqLvl: 6, upgReqLvl: 9,
                baseCost: new BuildingCost(3000, 5, 5, 1), upgCost: new BuildingCost(4000, 5, 5, 2),
                basePrereqs: new List<string> { "dwelling_frt_t2", "frt_blacksmith" });

            Register(f, new TownBuildingDefinition(
                "frt_runic_forge", "Runic Forge", "Empowers dwarven heroes with ancient mountain runes.",
                "SPC", TownBuildingCategory.Special, TownBuildingType.FactionSpecial1,
                col: 3, row: 4, reqTownLvl: 9, cost: new BuildingCost(3000, 5, 5, 2),
                prereqs: new List<string> { "dwelling_frt_t4" }));

            // Col 4: Dwellings T1 (r0) -> T2 (r1) -> T3 Bear Rider (r3)
            RegisterDwellingPair(f,
                "dwelling_frt_t1", "Guardhouse", "Allows recruitment of Tier 1 Defenders (+18 weekly).",
                "dwelling_frt_t1_up", "Mountain Bastion", "Unlocks Shieldguard and Mountain Guard upgrades.",
                col: 4, row: 0, tier: 1, weeklyGrowth: 18,
                baseReqLvl: 0, upgReqLvl: 3,
                baseCost: new BuildingCost(500), upgCost: new BuildingCost(1000, 5),
                basePrereqs: new List<string> { "frt_fort" });

            RegisterDwellingPair(f,
                "dwelling_frt_t2", "Spear Hall", "Allows recruitment of Tier 2 Spearwielders (+14 weekly).",
                "dwelling_frt_t2_up", "Harpooner Lodge", "Unlocks Skirmisher and Harpooner upgrades.",
                col: 4, row: 1, tier: 2, weeklyGrowth: 14,
                baseReqLvl: 3, upgReqLvl: 5,
                baseCost: new BuildingCost(1000, 5), upgCost: new BuildingCost(1500, 5, 5),
                basePrereqs: new List<string> { "dwelling_frt_t1" });

            RegisterDwellingPair(f,
                "dwelling_frt_t3", "Bear Pen", "Allows recruitment of Tier 3 Bear Riders (+7 weekly).",
                "dwelling_frt_t3_up", "Whitebear Lodge", "Unlocks Blackbear Rider and Whitebear Rider upgrades.",
                col: 4, row: 3, tier: 3, weeklyGrowth: 7,
                baseReqLvl: 6, upgReqLvl: 8,
                baseCost: new BuildingCost(1500, 5, 5), upgCost: new BuildingCost(2500, 5, 5),
                basePrereqs: new List<string> { "dwelling_frt_t2" });
        }

        // =========================================================================
        // REGISTRATION HELPERS (SINGLE-SQUARE MAGE GUILD & DWELLINGS)
        // =========================================================================
        private static void RegisterMageGuildChain(
            Faction faction,
            string idPrefix,
            string displayBaseName,
            string schoolFlavor,
            int col,
            int row)
        {
            string id1 = idPrefix + "_1";
            string id2 = idPrefix + "_2";
            string id3 = idPrefix + "_3";
            string id4 = idPrefix + "_4";
            string id5 = idPrefix + "_5";

            Register(faction, new TownBuildingDefinition(
                id1, displayBaseName + " Level 1",
                $"Teaches Level 1 {schoolFlavor} spells to visiting heroes.",
                "MG1", TownBuildingCategory.Magic, TownBuildingType.MageGuild1,
                col: col, row: row, reqTownLvl: 0,
                cost: new BuildingCost(2000, 5, 5), prereqs: null));

            Register(faction, new TownBuildingDefinition(
                id2, displayBaseName + " Level 2",
                $"Upgrades to Level 2, teaching Level 2 {schoolFlavor} spells.",
                "MG2", TownBuildingCategory.Magic, TownBuildingType.MageGuild2,
                col: col, row: row, reqTownLvl: 3,
                cost: new BuildingCost(3000, 5, 5, 2), prereqs: new List<string> { id1 }));

            Register(faction, new TownBuildingDefinition(
                id3, displayBaseName + " Level 3",
                $"Upgrades to Level 3, teaching Level 3 {schoolFlavor} spells.",
                "MG3", TownBuildingCategory.Magic, TownBuildingType.MageGuild3,
                col: col, row: row, reqTownLvl: 6,
                cost: new BuildingCost(4000, 6, 6, 4), prereqs: new List<string> { id2 }));

            Register(faction, new TownBuildingDefinition(
                id4, displayBaseName + " Level 4",
                $"Upgrades to Level 4, teaching powerful Level 4 {schoolFlavor} spells.",
                "MG4", TownBuildingCategory.Magic, TownBuildingType.MageGuild4,
                col: col, row: row, reqTownLvl: 9,
                cost: new BuildingCost(6000, 8, 8, 6), prereqs: new List<string> { id3 }));

            Register(faction, new TownBuildingDefinition(
                id5, displayBaseName + " Level 5",
                $"Upgrades to Level 5, unlocking supreme master {schoolFlavor} spells.",
                "MG5", TownBuildingCategory.Magic, TownBuildingType.MageGuild5,
                col: col, row: row, reqTownLvl: 12,
                cost: new BuildingCost(8000, 10, 10, 10), prereqs: new List<string> { id4 }));
        }

        private static void RegisterDwellingPair(
            Faction faction,
            string baseId,
            string baseName,
            string baseDesc,
            string upgId,
            string upgName,
            string upgDesc,
            int col,
            int row,
            int tier,
            int weeklyGrowth,
            int baseReqLvl,
            int upgReqLvl,
            BuildingCost baseCost,
            BuildingCost upgCost,
            List<string> basePrereqs,
            string legacyBaseAlias = null,
            string legacyUpgAlias = null)
        {
            TownBuildingType baseType = GetDwellingType(tier, upgraded: false);
            TownBuildingType upgType = GetDwellingType(tier, upgraded: true);

            var baseDef = new TownBuildingDefinition(
                baseId, baseName, baseDesc,
                "T" + tier, TownBuildingCategory.Dwelling, baseType,
                col: col, row: row, reqTownLvl: baseReqLvl,
                cost: baseCost, prereqs: basePrereqs,
                creatureTier: tier, isUpgraded: false, weeklyGrowth: weeklyGrowth);
            Register(faction, baseDef);
            if (!string.IsNullOrEmpty(legacyBaseAlias))
            {
                _allBuildings[legacyBaseAlias] = baseDef;
            }

            var upgDef = new TownBuildingDefinition(
                upgId, upgName, upgDesc,
                "T" + tier + "+", TownBuildingCategory.Dwelling, upgType,
                col: col, row: row, reqTownLvl: upgReqLvl,
                cost: upgCost, prereqs: new List<string> { baseId },
                creatureTier: tier, isUpgraded: true, weeklyGrowth: weeklyGrowth);
            Register(faction, upgDef);
            if (!string.IsNullOrEmpty(legacyUpgAlias))
            {
                _allBuildings[legacyUpgAlias] = upgDef;
            }
        }

        private static TownBuildingType GetDwellingType(int tier, bool upgraded)
        {
            switch (tier)
            {
                case 1: return upgraded ? TownBuildingType.DwellingTier1_Upgraded : TownBuildingType.DwellingTier1;
                case 2: return upgraded ? TownBuildingType.DwellingTier2_Upgraded : TownBuildingType.DwellingTier2;
                case 3: return upgraded ? TownBuildingType.DwellingTier3_Upgraded : TownBuildingType.DwellingTier3;
                case 4: return upgraded ? TownBuildingType.DwellingTier4_Upgraded : TownBuildingType.DwellingTier4;
                case 5: return upgraded ? TownBuildingType.DwellingTier5_Upgraded : TownBuildingType.DwellingTier5;
                case 6: return upgraded ? TownBuildingType.DwellingTier6_Upgraded : TownBuildingType.DwellingTier6;
                default: return upgraded ? TownBuildingType.DwellingTier7_Upgraded : TownBuildingType.DwellingTier7;
            }
        }

        private static void Register(Faction faction, TownBuildingDefinition building)
        {
            if (building == null || string.IsNullOrEmpty(building.buildingId)) return;
            _allBuildings[building.buildingId] = building;
            if (!_treesByFaction.TryGetValue(faction, out var list))
            {
                list = new List<TownBuildingDefinition>();
                _treesByFaction[faction] = list;
            }
            list.Add(building);
        }
    }
}
