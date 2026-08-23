using System;
using System.Collections.Generic;
using UnityEngine;

namespace HommClone.Towns
{
    public enum TownBuildingCategory
    {
        Economy,        // Town Hall, City Hall, Capitol
        Fortification,  // Fort, Citadel, Castle
        Magic,          // Mage Guild Lv 1-5
        Utility,        // Tavern, Blacksmith, Marketplace, Resource Silo, Shipyard
        Dwelling,       // Tier 1 to Tier 7 creature dwellings
        Special         // Faction-specific buildings
    }

    public enum TownBuildingType
    {
        // Economy
        VillageHall,
        TownHall,
        CityHall,
        Capitol,

        // Fortification
        Fort,
        Citadel,
        Castle,

        // Magic
        MageGuild1,
        MageGuild2,
        MageGuild3,
        MageGuild4,
        MageGuild5,

        // Utility
        Tavern,
        Blacksmith,
        Marketplace,
        ResourceSilo,
        Shipyard,

        // Dwellings
        DwellingTier1,
        DwellingTier1_Upgraded,
        DwellingTier2,
        DwellingTier2_Upgraded,
        DwellingTier3,
        DwellingTier3_Upgraded,
        DwellingTier4,
        DwellingTier4_Upgraded,
        DwellingTier5,
        DwellingTier5_Upgraded,
        DwellingTier6,
        DwellingTier6_Upgraded,
        DwellingTier7,
        DwellingTier7_Upgraded,

        // Special
        FactionSpecial1,
        FactionSpecial2
    }

    [Serializable]
    public struct BuildingCost
    {
        public int gold;
        public int wood;
        public int ore;
        public int gems;

        public BuildingCost(int gold, int wood = 0, int ore = 0, int gems = 0)
        {
            this.gold = gold;
            this.wood = wood;
            this.ore = ore;
            this.gems = gems;
        }

        public bool IsAffordable(World.PlayerResources playerRes)
        {
            if (playerRes == null) return false;
            return playerRes.gold >= gold &&
                   playerRes.wood >= wood &&
                   playerRes.ore >= ore &&
                   playerRes.gems >= gems;
        }

        public void Deduct(World.PlayerResources playerRes)
        {
            if (playerRes == null) return;
            playerRes.gold -= gold;
            playerRes.wood -= wood;
            playerRes.ore -= ore;
            playerRes.gems -= gems;
        }

        public string GetFormattedCost()
        {
            List<string> parts = new List<string>();
            if (gold > 0) parts.Add($"<color=#FFD700><b>{gold} Gold</b></color>");
            if (wood > 0) parts.Add($"<color=#D2691E><b>{wood} Wood</b></color>");
            if (ore > 0) parts.Add($"<color=#A9A9A9><b>{ore} Ore</b></color>");
            if (gems > 0) parts.Add($"<color=#00FFFF><b>{gems} Gems</b></color>");
            if (parts.Count == 0) return "<color=#88FF88>Free</color>";
            return string.Join("  ", parts);
        }
    }

    [Serializable]
    public class TownBuildingDefinition
    {
        public string buildingId;
        public string buildingName;
        public string description;
        public string iconSymbol;
        public TownBuildingCategory category;
        public TownBuildingType buildingType;

        [Header("DAG Layout Position")]
        public int columnIndex; // 0 = Economy, 1 = Fortifications, 2 = Magic, 3 = Utility, 4-10 = Dwellings T1-T7
        public int rowIndex;    // 0 = Top, 1 = Tier 1 Upgrade, 2 = Tier 2, etc.

        [Header("Requirements & Prerequisites")]
        public int townLevelRequired = 0;
        public List<string> prerequisiteBuildingIds = new List<string>();

        [Header("Cost & Benefits")]
        public BuildingCost cost;
        public int dailyIncomeGold = 0;
        public float creatureGrowthBonusPercent = 0f; // e.g. 0.50f for Citadel, 1.00f for Castle
        public int associatedCreatureTier = 0;        // 1-7 for Dwellings
        public bool isUpgradedDwelling = false;
        public int baseWeeklyGrowth = 0;
        public int weeklyGrowth => baseWeeklyGrowth;

        public TownBuildingDefinition(
            string id, 
            string name, 
            string desc, 
            string icon, 
            TownBuildingCategory cat, 
            TownBuildingType type,
            int col, 
            int row, 
            int reqTownLvl, 
            BuildingCost cost, 
            List<string> prereqs = null,
            int dailyIncome = 0,
            float growthBonus = 0f,
            int creatureTier = 0,
            bool isUpgraded = false,
            int weeklyGrowth = 0)
        {
            this.buildingId = id;
            this.buildingName = name;
            this.description = desc;
            this.iconSymbol = icon;
            this.category = cat;
            this.buildingType = type;
            this.columnIndex = col;
            this.rowIndex = row;
            this.townLevelRequired = reqTownLvl;
            this.cost = cost;
            this.prerequisiteBuildingIds = prereqs ?? new List<string>();
            this.dailyIncomeGold = dailyIncome;
            this.creatureGrowthBonusPercent = growthBonus;
            this.associatedCreatureTier = creatureTier;
            this.isUpgradedDwelling = isUpgraded;
            this.baseWeeklyGrowth = weeklyGrowth;
        }
    }
}
