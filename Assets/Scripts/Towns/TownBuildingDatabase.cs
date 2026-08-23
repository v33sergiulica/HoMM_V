using System.Collections.Generic;
using UnityEngine;
using HommClone.Creatures;

namespace HommClone.Towns
{
    public static class TownBuildingDatabase
    {
        private static Dictionary<string, TownBuildingDefinition> _allBuildings;
        private static List<TownBuildingDefinition> _havenTree;
        private static List<TownBuildingDefinition> _necropolisTree;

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
            if (faction == Faction.Necropolis) return _necropolisTree;
            return _havenTree;
        }

        private static void EnsureInitialized()
        {
            if (_allBuildings != null) return;

            _allBuildings = new Dictionary<string, TownBuildingDefinition>();
            _havenTree = new List<TownBuildingDefinition>();
            _necropolisTree = new List<TownBuildingDefinition>();

            BuildSharedAndHavenTree();
            BuildNecropolisTree();
        }

        private static void BuildSharedAndHavenTree()
        {
            // --- COLUMN 0: ECONOMY ---
            RegisterHaven(new TownBuildingDefinition(
                "village_hall", "Village Hall", "The foundation of your town. Generates 500 gold daily.",
                "🏛️", TownBuildingCategory.Economy, TownBuildingType.VillageHall,
                col: 0, row: 0, reqTownLvl: 0,
                cost: new BuildingCost(0),
                prereqs: null,
                dailyIncome: 500
            ));

            RegisterHaven(new TownBuildingDefinition(
                "town_hall", "Town Hall", "Increases town gold income to 1,000 gold daily.",
                "🏛️+", TownBuildingCategory.Economy, TownBuildingType.TownHall,
                col: 0, row: 1, reqTownLvl: 3,
                cost: new BuildingCost(2500, 5, 5),
                prereqs: new List<string> { "village_hall", "tavern" },
                dailyIncome: 1000
            ));

            RegisterHaven(new TownBuildingDefinition(
                "city_hall", "City Hall", "Increases town gold income to 2,000 gold daily.",
                "🏛️⭐", TownBuildingCategory.Economy, TownBuildingType.CityHall,
                col: 0, row: 2, reqTownLvl: 9,
                cost: new BuildingCost(5000, 10, 10, 2),
                prereqs: new List<string> { "town_hall", "mage_guild_1", "marketplace", "blacksmith" },
                dailyIncome: 2000
            ));

            RegisterHaven(new TownBuildingDefinition(
                "capitol", "Capitol", "The crown jewel of your kingdom. Generates 4,000 gold daily. Limit 1 per player.",
                "👑", TownBuildingCategory.Economy, TownBuildingType.Capitol,
                col: 0, row: 3, reqTownLvl: 15,
                cost: new BuildingCost(10000, 15, 15, 5),
                prereqs: new List<string> { "city_hall", "castle" },
                dailyIncome: 4000
            ));

            // --- COLUMN 1: FORTIFICATIONS ---
            RegisterHaven(new TownBuildingDefinition(
                "fort", "Fort", "Provides defensive walls, a moat, and enables creature dwelling construction.",
                "🏰", TownBuildingCategory.Fortification, TownBuildingType.Fort,
                col: 1, row: 0, reqTownLvl: 0,
                cost: new BuildingCost(5000, 10, 10),
                prereqs: null
            ));

            RegisterHaven(new TownBuildingDefinition(
                "citadel", "Citadel", "Increases weekly creature growth by +50% and adds a central defensive arrow tower.",
                "🏰+", TownBuildingCategory.Fortification, TownBuildingType.Citadel,
                col: 1, row: 1, reqTownLvl: 6,
                cost: new BuildingCost(5000, 5, 5),
                prereqs: new List<string> { "fort" },
                growthBonus: 0.50f
            ));

            RegisterHaven(new TownBuildingDefinition(
                "castle", "Castle", "Doubles creature growth (+100% total) and adds two extra defensive flanking towers.",
                "🏰⭐", TownBuildingCategory.Fortification, TownBuildingType.Castle,
                col: 1, row: 2, reqTownLvl: 12,
                cost: new BuildingCost(10000, 10, 10),
                prereqs: new List<string> { "citadel" },
                growthBonus: 1.00f
            ));

            // --- COLUMN 2: MAGIC ---
            RegisterHaven(new TownBuildingDefinition(
                "mage_guild_1", "Mage Guild Level 1", "Teaches 5 Level 1 spells to visiting heroes.",
                "🔮1", TownBuildingCategory.Magic, TownBuildingType.MageGuild1,
                col: 2, row: 0, reqTownLvl: 0,
                cost: new BuildingCost(2000, 5, 5),
                prereqs: null
            ));

            RegisterHaven(new TownBuildingDefinition(
                "mage_guild_2", "Mage Guild Level 2", "Teaches 4 Level 2 spells to visiting heroes.",
                "🔮2", TownBuildingCategory.Magic, TownBuildingType.MageGuild2,
                col: 2, row: 1, reqTownLvl: 3,
                cost: new BuildingCost(3000, 5, 5, 2),
                prereqs: new List<string> { "mage_guild_1" }
            ));

            RegisterHaven(new TownBuildingDefinition(
                "mage_guild_3", "Mage Guild Level 3", "Teaches 3 Level 3 spells to visiting heroes.",
                "🔮3", TownBuildingCategory.Magic, TownBuildingType.MageGuild3,
                col: 2, row: 2, reqTownLvl: 6,
                cost: new BuildingCost(4000, 6, 6, 4),
                prereqs: new List<string> { "mage_guild_2" }
            ));

            RegisterHaven(new TownBuildingDefinition(
                "mage_guild_4", "Mage Guild Level 4", "Teaches 2 Level 4 powerful spells to visiting heroes.",
                "🔮4", TownBuildingCategory.Magic, TownBuildingType.MageGuild4,
                col: 2, row: 3, reqTownLvl: 10,
                cost: new BuildingCost(6000, 8, 8, 6),
                prereqs: new List<string> { "mage_guild_3" }
            ));

            RegisterHaven(new TownBuildingDefinition(
                "mage_guild_5", "Mage Guild Level 5", "Teaches 1 supreme Level 5 master spell to visiting heroes.",
                "🔮5", TownBuildingCategory.Magic, TownBuildingType.MageGuild5,
                col: 2, row: 4, reqTownLvl: 15,
                cost: new BuildingCost(8000, 10, 10, 10),
                prereqs: new List<string> { "mage_guild_4" }
            ));

            // --- COLUMN 3: UTILITY ---
            RegisterHaven(new TownBuildingDefinition(
                "tavern", "Tavern", "Increases town morale by +1 and allows hiring new heroes.",
                "🍺", TownBuildingCategory.Utility, TownBuildingType.Tavern,
                col: 3, row: 0, reqTownLvl: 0,
                cost: new BuildingCost(1000, 5),
                prereqs: null
            ));

            RegisterHaven(new TownBuildingDefinition(
                "blacksmith", "Blacksmith", "Provides heroes with an Ammo Cart and allows mechanical repairs.",
                "⚒️", TownBuildingCategory.Utility, TownBuildingType.Blacksmith,
                col: 3, row: 1, reqTownLvl: 2,
                cost: new BuildingCost(1000, 5),
                prereqs: new List<string> { "village_hall" }
            ));

            RegisterHaven(new TownBuildingDefinition(
                "marketplace", "Marketplace", "Enables resource trading. More marketplaces improve exchange rates.",
                "⚖️", TownBuildingCategory.Utility, TownBuildingType.Marketplace,
                col: 3, row: 2, reqTownLvl: 4,
                cost: new BuildingCost(1000, 5),
                prereqs: new List<string> { "village_hall" }
            ));

            RegisterHaven(new TownBuildingDefinition(
                "resource_silo", "Resource Silo", "Generates +1 Wood and +1 Ore daily.",
                "🌾", TownBuildingCategory.Utility, TownBuildingType.ResourceSilo,
                col: 3, row: 3, reqTownLvl: 6,
                cost: new BuildingCost(5000, 5, 5),
                prereqs: new List<string> { "marketplace" }
            ));

            // --- COLUMN 4: DWELLING TIER 1 ---
            var havenT1 = new TownBuildingDefinition(
                "dwelling_t1", "Peasant Hut", "Allows recruitment of Tier 1 Peasants (+22 weekly).",
                "👨‍🌾", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier1,
                col: 4, row: 0, reqTownLvl: 0,
                cost: new BuildingCost(500),
                prereqs: new List<string> { "fort" },
                creatureTier: 1, isUpgraded: false, weeklyGrowth: 22
            );
            RegisterHaven(havenT1);
            _allBuildings["dwelling_haven_t1"] = havenT1;

            var havenT1Up = new TownBuildingDefinition(
                "dwelling_t1_up", "Conscript Barracks", "Upgrades Peasants into Conscripts with combat training.",
                "👨‍🌾⭐", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier1_Upgraded,
                col: 4, row: 1, reqTownLvl: 2,
                cost: new BuildingCost(1000, 5),
                prereqs: new List<string> { "dwelling_t1" },
                creatureTier: 1, isUpgraded: true, weeklyGrowth: 22
            );
            RegisterHaven(havenT1Up);
            _allBuildings["dwelling_haven_t1_up"] = havenT1Up;

            // --- COLUMN 5: DWELLING TIER 2 ---
            var havenT2 = new TownBuildingDefinition(
                "dwelling_t2", "Archer Tower", "Allows recruitment of Tier 2 Archers (+12 weekly).",
                "🏹", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier2,
                col: 5, row: 0, reqTownLvl: 2,
                cost: new BuildingCost(1000, 5),
                prereqs: new List<string> { "dwelling_t1" },
                creatureTier: 2, isUpgraded: false, weeklyGrowth: 12
            );
            RegisterHaven(havenT2);
            _allBuildings["dwelling_haven_t2"] = havenT2;

            var havenT2Up = new TownBuildingDefinition(
                "dwelling_t2_up", "Marksman Tower", "Upgrades Archers into Marksmen with double shot abilities.",
                "🏹⭐", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier2_Upgraded,
                col: 5, row: 1, reqTownLvl: 4,
                cost: new BuildingCost(1500, 5, 5),
                prereqs: new List<string> { "dwelling_t2" },
                creatureTier: 2, isUpgraded: true, weeklyGrowth: 12
            );
            RegisterHaven(havenT2Up);
            _allBuildings["dwelling_haven_t2_up"] = havenT2Up;

            // --- COLUMN 6: DWELLING TIER 3 ---
            var havenT3 = new TownBuildingDefinition(
                "dwelling_t3", "Footman Barracks", "Allows recruitment of Tier 3 Footmen (+9 weekly).",
                "🛡️", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier3,
                col: 6, row: 0, reqTownLvl: 4,
                cost: new BuildingCost(1500, 5, 5),
                prereqs: new List<string> { "dwelling_t2", "blacksmith" },
                creatureTier: 3, isUpgraded: false, weeklyGrowth: 9
            );
            RegisterHaven(havenT3);
            _allBuildings["dwelling_haven_t3"] = havenT3;

            var havenT3Up = new TownBuildingDefinition(
                "dwelling_t3_up", "Swordsman Grounds", "Upgrades Footmen into armored Swordsmen.",
                "🛡️⭐", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier3_Upgraded,
                col: 6, row: 1, reqTownLvl: 6,
                cost: new BuildingCost(2500, 5, 5),
                prereqs: new List<string> { "dwelling_t3" },
                creatureTier: 3, isUpgraded: true, weeklyGrowth: 9
            );
            RegisterHaven(havenT3Up);
            _allBuildings["dwelling_haven_t3_up"] = havenT3Up;

            // --- COLUMN 7: DWELLING TIER 4 ---
            RegisterHaven(new TownBuildingDefinition(
                "dwelling_haven_t4", "Griffin Tower", "Allows recruitment of Tier 4 Griffins (+5 weekly).",
                "🦅", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier4,
                col: 7, row: 0, reqTownLvl: 6,
                cost: new BuildingCost(3000, 5, 5, 1),
                prereqs: new List<string> { "dwelling_t3", "mage_guild_1" },
                creatureTier: 4, isUpgraded: false, weeklyGrowth: 5
            ));

            RegisterHaven(new TownBuildingDefinition(
                "dwelling_haven_t4_up", "Imperial Aviary", "Upgrades Griffins into Imperial Griffins with Battle Dive.",
                "🦅⭐", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier4_Upgraded,
                col: 7, row: 1, reqTownLvl: 8,
                cost: new BuildingCost(4000, 5, 5, 2),
                prereqs: new List<string> { "dwelling_haven_t4" },
                creatureTier: 4, isUpgraded: true, weeklyGrowth: 5
            ));

            // --- COLUMN 8: DWELLING TIER 5 ---
            RegisterHaven(new TownBuildingDefinition(
                "dwelling_haven_t5", "Monastery", "Allows recruitment of Tier 5 Priests (+3 weekly).",
                "✝️", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier5,
                col: 8, row: 0, reqTownLvl: 8,
                cost: new BuildingCost(4500, 5, 5, 2),
                prereqs: new List<string> { "dwelling_haven_t4", "mage_guild_2" },
                creatureTier: 5, isUpgraded: false, weeklyGrowth: 3
            ));

            RegisterHaven(new TownBuildingDefinition(
                "dwelling_haven_t5_up", "Cathedral", "Upgrades Priests into Zealots with cleansing light.",
                "✝️⭐", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier5_Upgraded,
                col: 8, row: 1, reqTownLvl: 10,
                cost: new BuildingCost(6000, 5, 5, 4),
                prereqs: new List<string> { "dwelling_haven_t5" },
                creatureTier: 5, isUpgraded: true, weeklyGrowth: 3
            ));

            // --- COLUMN 9: DWELLING TIER 6 ---
            RegisterHaven(new TownBuildingDefinition(
                "dwelling_haven_t6", "Training Ground", "Allows recruitment of Tier 6 Cavaliers (+2 weekly).",
                "🐎", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier6,
                col: 9, row: 0, reqTownLvl: 12,
                cost: new BuildingCost(8000, 10, 10, 4),
                prereqs: new List<string> { "dwelling_haven_t5", "citadel" },
                creatureTier: 6, isUpgraded: false, weeklyGrowth: 2
            ));

            RegisterHaven(new TownBuildingDefinition(
                "dwelling_haven_t6_up", "Hall of Heroes", "Upgrades Cavaliers into Champions with devastating Jousting bonus.",
                "🐎⭐", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier6_Upgraded,
                col: 9, row: 1, reqTownLvl: 14,
                cost: new BuildingCost(10000, 10, 10, 6),
                prereqs: new List<string> { "dwelling_haven_t6" },
                creatureTier: 6, isUpgraded: true, weeklyGrowth: 2
            ));

            // --- COLUMN 10: DWELLING TIER 7 ---
            RegisterHaven(new TownBuildingDefinition(
                "dwelling_haven_t7", "Altar of Light", "Allows recruitment of Tier 7 Angels (+1 weekly).",
                "👼", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier7,
                col: 10, row: 0, reqTownLvl: 15,
                cost: new BuildingCost(15000, 15, 15, 10),
                prereqs: new List<string> { "dwelling_haven_t6", "castle" },
                creatureTier: 7, isUpgraded: false, weeklyGrowth: 1
            ));

            RegisterHaven(new TownBuildingDefinition(
                "dwelling_haven_t7_up", "Sanctuary of Angels", "Upgrades Angels into Archangels with Resurrection.",
                "👼⭐", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier7_Upgraded,
                col: 10, row: 1, reqTownLvl: 18,
                cost: new BuildingCost(20000, 20, 20, 15),
                prereqs: new List<string> { "dwelling_haven_t7" },
                creatureTier: 7, isUpgraded: true, weeklyGrowth: 1
            ));
        }

        private static void BuildNecropolisTree()
        {
            // --- COLUMN 0: ECONOMY ---
            RegisterNecro(new TownBuildingDefinition(
                "necro_village_hall", "Cursed Hall", "The foundation of your necro town. Generates 500 gold daily.",
                "🏛️", TownBuildingCategory.Economy, TownBuildingType.VillageHall,
                col: 0, row: 0, reqTownLvl: 0,
                cost: new BuildingCost(0),
                prereqs: null,
                dailyIncome: 500
            ));

            RegisterNecro(new TownBuildingDefinition(
                "necro_town_hall", "Necro Town Hall", "Increases town gold income to 1,000 gold daily.",
                "🏛️+", TownBuildingCategory.Economy, TownBuildingType.TownHall,
                col: 0, row: 1, reqTownLvl: 3,
                cost: new BuildingCost(2500, 5, 5),
                prereqs: new List<string> { "necro_village_hall", "necro_tavern" },
                dailyIncome: 1000
            ));

            RegisterNecro(new TownBuildingDefinition(
                "necro_city_hall", "Necro City Hall", "Increases town gold income to 2,000 gold daily.",
                "🏛️⭐", TownBuildingCategory.Economy, TownBuildingType.CityHall,
                col: 0, row: 2, reqTownLvl: 9,
                cost: new BuildingCost(5000, 10, 10, 2),
                prereqs: new List<string> { "necro_town_hall", "necro_mage_guild_1", "necro_marketplace", "necro_blacksmith" },
                dailyIncome: 2000
            ));

            RegisterNecro(new TownBuildingDefinition(
                "necro_capitol", "Necro Capitol", "The supreme dark domain. Generates 4,000 gold daily. Limit 1 per player.",
                "👑", TownBuildingCategory.Economy, TownBuildingType.Capitol,
                col: 0, row: 3, reqTownLvl: 15,
                cost: new BuildingCost(10000, 15, 15, 5),
                prereqs: new List<string> { "necro_city_hall", "necro_castle" },
                dailyIncome: 4000
            ));

            // --- COLUMN 1: FORTIFICATIONS ---
            RegisterNecro(new TownBuildingDefinition(
                "necro_fort", "Bone Fort", "Provides defensive walls, a dark moat, and enables creature dwelling construction.",
                "🏰", TownBuildingCategory.Fortification, TownBuildingType.Fort,
                col: 1, row: 0, reqTownLvl: 0,
                cost: new BuildingCost(5000, 10, 10),
                prereqs: null
            ));

            RegisterNecro(new TownBuildingDefinition(
                "necro_citadel", "Citadel of Death", "Increases weekly undead growth by +50% and adds a central dark tower.",
                "🏰+", TownBuildingCategory.Fortification, TownBuildingType.Citadel,
                col: 1, row: 1, reqTownLvl: 6,
                cost: new BuildingCost(5000, 5, 5),
                prereqs: new List<string> { "necro_fort" },
                growthBonus: 0.50f
            ));

            RegisterNecro(new TownBuildingDefinition(
                "necro_castle", "Necropolis Castle", "Doubles undead creature growth (+100% total) and adds two flanking bone towers.",
                "🏰⭐", TownBuildingCategory.Fortification, TownBuildingType.Castle,
                col: 1, row: 2, reqTownLvl: 12,
                cost: new BuildingCost(10000, 10, 10),
                prereqs: new List<string> { "necro_citadel" },
                growthBonus: 1.00f
            ));

            // --- COLUMN 2: MAGIC ---
            RegisterNecro(new TownBuildingDefinition(
                "necro_mage_guild_1", "Mage Guild Level 1", "Teaches 5 Level 1 dark & destructive spells to visiting necromancers.",
                "🔮1", TownBuildingCategory.Magic, TownBuildingType.MageGuild1,
                col: 2, row: 0, reqTownLvl: 0,
                cost: new BuildingCost(2000, 5, 5),
                prereqs: null
            ));

            RegisterNecro(new TownBuildingDefinition(
                "necro_mage_guild_2", "Mage Guild Level 2", "Teaches 4 Level 2 spells to visiting heroes.",
                "🔮2", TownBuildingCategory.Magic, TownBuildingType.MageGuild2,
                col: 2, row: 1, reqTownLvl: 3,
                cost: new BuildingCost(3000, 5, 5, 2),
                prereqs: new List<string> { "necro_mage_guild_1" }
            ));

            RegisterNecro(new TownBuildingDefinition(
                "necro_mage_guild_3", "Mage Guild Level 3", "Teaches 3 Level 3 spells to visiting heroes.",
                "🔮3", TownBuildingCategory.Magic, TownBuildingType.MageGuild3,
                col: 2, row: 2, reqTownLvl: 6,
                cost: new BuildingCost(4000, 6, 6, 4),
                prereqs: new List<string> { "necro_mage_guild_2" }
            ));

            RegisterNecro(new TownBuildingDefinition(
                "necro_mage_guild_4", "Mage Guild Level 4", "Teaches 2 Level 4 powerful dark spells to visiting heroes.",
                "🔮4", TownBuildingCategory.Magic, TownBuildingType.MageGuild4,
                col: 2, row: 3, reqTownLvl: 10,
                cost: new BuildingCost(6000, 8, 8, 6),
                prereqs: new List<string> { "necro_mage_guild_3" }
            ));

            RegisterNecro(new TownBuildingDefinition(
                "necro_mage_guild_5", "Mage Guild Level 5", "Teaches 1 supreme Level 5 master spell to visiting heroes.",
                "🔮5", TownBuildingCategory.Magic, TownBuildingType.MageGuild5,
                col: 2, row: 4, reqTownLvl: 15,
                cost: new BuildingCost(8000, 10, 10, 10),
                prereqs: new List<string> { "necro_mage_guild_4" }
            ));

            // --- COLUMN 3: UTILITY ---
            RegisterNecro(new TownBuildingDefinition(
                "necro_tavern", "Tomb Tavern", "Increases town morale by +1 and allows hiring new dark heroes.",
                "🍺", TownBuildingCategory.Utility, TownBuildingType.Tavern,
                col: 3, row: 0, reqTownLvl: 0,
                cost: new BuildingCost(1000, 5),
                prereqs: null
            ));

            RegisterNecro(new TownBuildingDefinition(
                "necro_blacksmith", "Dark Blacksmith", "Provides heroes with an Ammo Cart and dark ballista enhancements.",
                "⚒️", TownBuildingCategory.Utility, TownBuildingType.Blacksmith,
                col: 3, row: 1, reqTownLvl: 2,
                cost: new BuildingCost(1000, 5),
                prereqs: new List<string> { "necro_village_hall" }
            ));

            RegisterNecro(new TownBuildingDefinition(
                "necro_marketplace", "Black Market", "Enables trade of resources with shadowy merchants.",
                "⚖️", TownBuildingCategory.Utility, TownBuildingType.Marketplace,
                col: 3, row: 2, reqTownLvl: 4,
                cost: new BuildingCost(1000, 5),
                prereqs: new List<string> { "necro_village_hall" }
            ));

            RegisterNecro(new TownBuildingDefinition(
                "necro_silo", "Cursed Silo", "Generates +1 Wood and +1 Ore daily.",
                "🌾", TownBuildingCategory.Utility, TownBuildingType.ResourceSilo,
                col: 3, row: 3, reqTownLvl: 6,
                cost: new BuildingCost(5000, 5, 5),
                prereqs: new List<string> { "necro_marketplace" }
            ));

            RegisterNecro(new TownBuildingDefinition(
                "necro_amplifier", "Necromancy Amplifier", "Increases the Necromancy skill power of all allied necromancers.",
                "💀", TownBuildingCategory.Special, TownBuildingType.FactionSpecial1,
                col: 3, row: 4, reqTownLvl: 8,
                cost: new BuildingCost(3000, 5, 5, 2),
                prereqs: new List<string> { "necro_mage_guild_1" }
            ));

            // --- COLUMN 4: DWELLING TIER 1 (Skeletons) ---
            RegisterNecro(new TownBuildingDefinition(
                "dwelling_necro_t1", "Graveyard", "Allows recruitment of Tier 1 Skeletons (+25 weekly).",
                "💀", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier1,
                col: 4, row: 0, reqTownLvl: 0,
                cost: new BuildingCost(500),
                prereqs: new List<string> { "necro_fort" },
                creatureTier: 1, isUpgraded: false, weeklyGrowth: 25
            ));

            RegisterNecro(new TownBuildingDefinition(
                "dwelling_necro_t1_up", "Cursed Crypt", "Upgrades Skeletons into Skeleton Archers with ranged attacks.",
                "💀⭐", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier1_Upgraded,
                col: 4, row: 1, reqTownLvl: 2,
                cost: new BuildingCost(1000, 5),
                prereqs: new List<string> { "dwelling_necro_t1" },
                creatureTier: 1, isUpgraded: true, weeklyGrowth: 25
            ));

            // --- COLUMN 5: DWELLING TIER 2 (Zombies) ---
            RegisterNecro(new TownBuildingDefinition(
                "dwelling_necro_t2", "Rotting Tomb", "Allows recruitment of Tier 2 Zombies (+15 weekly).",
                "🧟", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier2,
                col: 5, row: 0, reqTownLvl: 2,
                cost: new BuildingCost(1000, 5),
                prereqs: new List<string> { "dwelling_necro_t1" },
                creatureTier: 2, isUpgraded: false, weeklyGrowth: 15
            ));

            RegisterNecro(new TownBuildingDefinition(
                "dwelling_necro_t2_up", "Plague Tomb", "Upgrades Zombies into Plague Zombies with Rotting Aura.",
                "🧟⭐", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier2_Upgraded,
                col: 5, row: 1, reqTownLvl: 4,
                cost: new BuildingCost(1500, 5, 5),
                prereqs: new List<string> { "dwelling_necro_t2" },
                creatureTier: 2, isUpgraded: true, weeklyGrowth: 15
            ));

            // --- COLUMN 6: DWELLING TIER 3 (Ghosts) ---
            RegisterNecro(new TownBuildingDefinition(
                "dwelling_necro_t3", "Haunted Spire", "Allows recruitment of Tier 3 Ghosts (+9 weekly).",
                "👻", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier3,
                col: 6, row: 0, reqTownLvl: 4,
                cost: new BuildingCost(1500, 5, 5),
                prereqs: new List<string> { "dwelling_necro_t2", "necro_blacksmith" },
                creatureTier: 3, isUpgraded: false, weeklyGrowth: 9
            ));

            RegisterNecro(new TownBuildingDefinition(
                "dwelling_necro_t3_up", "Specter Spire", "Upgrades Ghosts into Specters with Mana Drain.",
                "👻⭐", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier3_Upgraded,
                col: 6, row: 1, reqTownLvl: 6,
                cost: new BuildingCost(2500, 5, 5),
                prereqs: new List<string> { "dwelling_necro_t3" },
                creatureTier: 3, isUpgraded: true, weeklyGrowth: 9
            ));

            // --- COLUMN 7: DWELLING TIER 4 (Vampires) ---
            RegisterNecro(new TownBuildingDefinition(
                "dwelling_necro_t4", "Vampire Mansion", "Allows recruitment of Tier 4 Vampires (+5 weekly).",
                "🧛", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier4,
                col: 7, row: 0, reqTownLvl: 6,
                cost: new BuildingCost(3000, 5, 5, 1),
                prereqs: new List<string> { "dwelling_necro_t3", "necro_mage_guild_1" },
                creatureTier: 4, isUpgraded: false, weeklyGrowth: 5
            ));

            RegisterNecro(new TownBuildingDefinition(
                "dwelling_necro_t4_up", "Blood Palace", "Upgrades Vampires into Vampire Lords with Life Drain & No Retaliation.",
                "🧛⭐", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier4_Upgraded,
                col: 7, row: 1, reqTownLvl: 8,
                cost: new BuildingCost(4000, 5, 5, 2),
                prereqs: new List<string> { "dwelling_necro_t4" },
                creatureTier: 4, isUpgraded: true, weeklyGrowth: 5
            ));

            // --- COLUMN 8: DWELLING TIER 5 (Liches) ---
            RegisterNecro(new TownBuildingDefinition(
                "dwelling_necro_t5", "Unholy Sepulcher", "Allows recruitment of Tier 5 Liches (+3 weekly).",
                "🧙", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier5,
                col: 8, row: 0, reqTownLvl: 8,
                cost: new BuildingCost(4500, 5, 5, 2),
                prereqs: new List<string> { "dwelling_necro_t4", "necro_mage_guild_2" },
                creatureTier: 5, isUpgraded: false, weeklyGrowth: 3
            ));

            RegisterNecro(new TownBuildingDefinition(
                "dwelling_necro_t5_up", "Lich Vault", "Upgrades Liches into Archliches with Death Cloud area damage.",
                "🧙⭐", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier5_Upgraded,
                col: 8, row: 1, reqTownLvl: 10,
                cost: new BuildingCost(6000, 5, 5, 4),
                prereqs: new List<string> { "dwelling_necro_t5" },
                creatureTier: 5, isUpgraded: true, weeklyGrowth: 3
            ));

            // --- COLUMN 9: DWELLING TIER 6 (Wights) ---
            RegisterNecro(new TownBuildingDefinition(
                "dwelling_necro_t6", "Mausoleum", "Allows recruitment of Tier 6 Wights (+2 weekly).",
                "💀🗡️", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier6,
                col: 9, row: 0, reqTownLvl: 12,
                cost: new BuildingCost(8000, 10, 10, 4),
                prereqs: new List<string> { "dwelling_necro_t5", "necro_citadel" },
                creatureTier: 6, isUpgraded: false, weeklyGrowth: 2
            ));

            RegisterNecro(new TownBuildingDefinition(
                "dwelling_necro_t6_up", "Hall of Darkness", "Upgrades Wights into Wraiths with Harm Touch.",
                "💀🗡️⭐", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier6_Upgraded,
                col: 9, row: 1, reqTownLvl: 14,
                cost: new BuildingCost(10000, 10, 10, 6),
                prereqs: new List<string> { "dwelling_necro_t6" },
                creatureTier: 6, isUpgraded: true, weeklyGrowth: 2
            ));

            // --- COLUMN 10: DWELLING TIER 7 (Bone Dragons) ---
            RegisterNecro(new TownBuildingDefinition(
                "dwelling_necro_t7", "Dragon Vault", "Allows recruitment of Tier 7 Bone Dragons (+1 weekly).",
                "🐉", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier7,
                col: 10, row: 0, reqTownLvl: 15,
                cost: new BuildingCost(15000, 15, 15, 10),
                prereqs: new List<string> { "dwelling_necro_t6", "necro_castle" },
                creatureTier: 7, isUpgraded: false, weeklyGrowth: 1
            ));

            RegisterNecro(new TownBuildingDefinition(
                "dwelling_necro_t7_up", "Boneyard", "Upgrades Bone Dragons into Shadow Dragons with Sorrow Aura.",
                "🐉⭐", TownBuildingCategory.Dwelling, TownBuildingType.DwellingTier7_Upgraded,
                col: 10, row: 1, reqTownLvl: 18,
                cost: new BuildingCost(20000, 20, 20, 15),
                prereqs: new List<string> { "dwelling_necro_t7" },
                creatureTier: 7, isUpgraded: true, weeklyGrowth: 1
            ));
        }

        private static void RegisterHaven(TownBuildingDefinition building)
        {
            if (building == null || string.IsNullOrEmpty(building.buildingId)) return;
            _allBuildings[building.buildingId] = building;
            _havenTree.Add(building);
        }

        private static void RegisterNecro(TownBuildingDefinition building)
        {
            if (building == null || string.IsNullOrEmpty(building.buildingId)) return;
            _allBuildings[building.buildingId] = building;
            _necropolisTree.Add(building);
        }
    }
}
