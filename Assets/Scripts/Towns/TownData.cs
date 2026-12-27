using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using HommClone.Creatures;
using HommClone.World;

namespace HommClone.Towns
{
    [Serializable]
    public class DwellingReserveEntry
    {
        public int tier;
        public bool isUpgraded;
        public int availableCount;

        public DwellingReserveEntry() { }

        public DwellingReserveEntry(int tier, bool isUpgraded, int count = 0)
        {
            this.tier = tier;
            this.isUpgraded = isUpgraded;
            this.availableCount = count;
        }
    }

    [Serializable]
    public class TownData
    {
        public string townId = "town_haven_1";
        public string townName = "Haven Citadel";
        public Faction faction = Faction.Haven;
        public int ownerPlayerIndex = 1; // 1 = Player 1, 2 = Player 2, 0 = Neutral
        public Vector2Int gridPosition = new Vector2Int(5, 5);

        public List<string> builtBuildingIds = new List<string>();
        public bool hasBuiltToday = false;

        public List<ArmySlot> garrisonArmy = new List<ArmySlot>();
        public List<DwellingReserveEntry> dwellingReserves = new List<DwellingReserveEntry>();

        public TownData(string id, string name, Faction faction, int owner, Vector2Int pos)
        {
            this.townId = id;
            this.townName = name;
            this.faction = faction;
            this.ownerPlayerIndex = owner;
            this.gridPosition = pos;

            // Default starter buildings resolved cleanly per faction from TownBuildingDatabase
            this.builtBuildingIds = TownBuildingDatabase.GetStarterBuildingIds(this.faction);
            this.hasBuiltToday = false;

            // 7 garrison slots
            this.garrisonArmy = new List<ArmySlot>();
            for (int i = 0; i < 7; i++) this.garrisonArmy.Add(new ArmySlot(null, 0));

            // Initialize reserves for Tiers 1-7 (Basic + Upgraded)
            this.dwellingReserves = new List<DwellingReserveEntry>();
            for (int t = 1; t <= 7; t++)
            {
                this.dwellingReserves.Add(new DwellingReserveEntry(t, false, 0));
                this.dwellingReserves.Add(new DwellingReserveEntry(t, true, 0));
            }
        }

        public int GetTownLevel()
        {
            // In HoMM V, Town Level corresponds to the total number of built buildings in the town!
            if (builtBuildingIds == null) return 1;
            return Mathf.Max(1, builtBuildingIds.Count);
        }

        public bool HasBuilding(string buildingId)
        {
            if (string.IsNullOrEmpty(buildingId) || builtBuildingIds == null) return false;
            return builtBuildingIds.Contains(buildingId);
        }

        public bool CanBuildBuilding(TownBuildingDefinition def, PlayerResources playerRes, out string failReason)
        {
            failReason = "";
            if (def == null)
            {
                failReason = "Invalid building.";
                return false;
            }

            if (HasBuilding(def.buildingId))
            {
                failReason = "Already built";
                return false;
            }

            if (hasBuiltToday)
            {
                failReason = "Already built a structure in this town today";
                return false;
            }

            int currentLvl = GetTownLevel();
            if (currentLvl < def.townLevelRequired)
            {
                failReason = $"Requires Town Level {def.townLevelRequired} (Current: {currentLvl})";
                return false;
            }

            if (def.prerequisiteBuildingIds != null)
            {
                foreach (var prereqId in def.prerequisiteBuildingIds)
                {
                    if (!HasBuilding(prereqId))
                    {
                        var prereqDef = TownBuildingDatabase.GetBuildingById(prereqId);
                        string prereqName = prereqDef != null ? prereqDef.buildingName : prereqId;
                        failReason = $"Requires {prereqName}";
                        return false;
                    }
                }
            }

            if (playerRes != null && !def.cost.IsAffordable(playerRes))
            {
                failReason = "Not enough resources";
                return false;
            }

            return true;
        }

        /// <summary>
        /// Whether something can still be built here today with these resources.
        /// </summary>
        public bool CanBuildAnything(PlayerResources playerRes)
        {
            if (hasBuiltToday) return false;
            foreach (TownBuildingDefinition def in TownBuildingDatabase.GetBuildingTreeForFaction(faction))
            {
                if (CanBuildBuilding(def, playerRes, out _)) return true;
            }
            return false;
        }

        public bool BuildBuilding(TownBuildingDefinition def, PlayerResources playerRes)
        {
            if (!CanBuildBuilding(def, playerRes, out string reason))
            {
                Debug.LogWarning($"[TownData] Cannot build '{def?.buildingName}' in '{townName}': {reason}");
                return false;
            }

            if (playerRes != null)
            {
                def.cost.Deduct(playerRes);
            }

            if (builtBuildingIds == null) builtBuildingIds = new List<string>();
            builtBuildingIds.Add(def.buildingId);
            hasBuiltToday = true;

            // If it's a base dwelling, immediately grant the initial week's growth (upgrading in-place shares the tier pool)
            if (def.category == TownBuildingCategory.Dwelling && def.associatedCreatureTier > 0 && !def.isUpgradedDwelling)
            {
                int growth = GetEffectiveDwellingGrowth(def);
                AddDwellingReserve(def.associatedCreatureTier, false, growth);
            }

            Debug.Log($"[TownData] Successfully built '{def.buildingName}' in '{townName}'! New Town Level: {GetTownLevel()}");
            return true;
        }

        public int GetDailyIncome()
        {
            int maxHallIncome = 0;
            int bonusIncome = 0;
            if (builtBuildingIds != null)
            {
                for (int i = 0; i < builtBuildingIds.Count; i++)
                {
                    var def = TownBuildingDatabase.GetBuildingById(builtBuildingIds[i]);
                    if (def == null || def.dailyIncomeGold <= 0) continue;

                    if (def.category == TownBuildingCategory.Economy)
                    {
                        if (def.dailyIncomeGold > maxHallIncome)
                        {
                            maxHallIncome = def.dailyIncomeGold;
                        }
                    }
                    else
                    {
                        bonusIncome += def.dailyIncomeGold;
                    }
                }
            }
            return maxHallIncome + bonusIncome;
        }

        public float GetTotalGrowthMultiplier()
        {
            float maxFortBonus = 0f;
            float otherBonus = 0f;

            if (builtBuildingIds != null)
            {
                for (int i = 0; i < builtBuildingIds.Count; i++)
                {
                    var def = TownBuildingDatabase.GetBuildingById(builtBuildingIds[i]);
                    if (def == null) continue;

                    float bonus = def.creatureGrowthBonusPercent;
                    if (bonus <= 0f)
                    {
                        if (def.buildingType == TownBuildingType.Castle) bonus = 1.00f;
                        else if (def.buildingType == TownBuildingType.Citadel) bonus = 0.50f;
                    }

                    if (bonus <= 0f) continue;

                    if (def.category == TownBuildingCategory.Fortification)
                    {
                        if (bonus > maxFortBonus) maxFortBonus = bonus;
                    }
                    else
                    {
                        otherBonus += bonus;
                    }
                }
            }

            return 1f + maxFortBonus + otherBonus;
        }

        public int GetEffectiveDwellingGrowth(TownBuildingDefinition dwellingDef)
        {
            if (dwellingDef == null || dwellingDef.baseWeeklyGrowth <= 0) return 0;
            float mult = GetTotalGrowthMultiplier();
            return Mathf.CeilToInt(dwellingDef.baseWeeklyGrowth * mult);
        }

        public int GetDwellingReserve(int tier, bool isUpgraded)
        {
            var entry = dwellingReserves?.FirstOrDefault(e => e.tier == tier && e.isUpgraded == isUpgraded);
            return entry != null ? entry.availableCount : 0;
        }

        public void AddDwellingReserve(int tier, bool isUpgraded, int count)
        {
            if (dwellingReserves == null) dwellingReserves = new List<DwellingReserveEntry>();
            var entry = dwellingReserves.FirstOrDefault(e => e.tier == tier && e.isUpgraded == isUpgraded);
            if (entry != null)
            {
                entry.availableCount += count;
            }
            else
            {
                dwellingReserves.Add(new DwellingReserveEntry(tier, isUpgraded, count));
            }
        }

        public bool DeductDwellingReserve(int tier, bool isUpgraded, int count)
        {
            var entry = dwellingReserves?.FirstOrDefault(e => e.tier == tier && e.isUpgraded == isUpgraded);
            if (entry != null && entry.availableCount >= count)
            {
                entry.availableCount -= count;
                return true;
            }
            return false;
        }

        public void ProcessDailyTurn()
        {
            hasBuiltToday = false;
        }

        public void ProcessWeeklyGrowth()
        {
            foreach (TownBuildingDefinition def in GetGrowingDwellings())
            {
                int growth = GetEffectiveDwellingGrowth(def);
                AddDwellingReserve(def.associatedCreatureTier, def.isUpgradedDwelling, growth);
                Debug.Log($"[TownData] Weekly Growth: +{growth} Tier {def.associatedCreatureTier} (Upgraded: {def.isUpgradedDwelling}) added to '{townName}'");
            }
        }

        /// <summary>
        /// The dwellings that get new recruits every week, one for each creature tier, lowest tier first.
        /// </summary>
        public List<TownBuildingDefinition> GetGrowingDwellings()
        {
            if (builtBuildingIds == null) return new List<TownBuildingDefinition>();

            // Grant weekly growth ONCE per built creature tier (preferring upgraded dwelling when both exist)
            var highestByTier = new Dictionary<int, TownBuildingDefinition>();
            for (int i = 0; i < builtBuildingIds.Count; i++)
            {
                var def = TownBuildingDatabase.GetBuildingById(builtBuildingIds[i]);
                if (def == null || def.category != TownBuildingCategory.Dwelling || def.associatedCreatureTier <= 0)
                {
                    continue;
                }

                int tier = def.associatedCreatureTier;
                if (!highestByTier.TryGetValue(tier, out var existing) || (def.isUpgradedDwelling && !existing.isUpgradedDwelling))
                {
                    highestByTier[tier] = def;
                }
            }

            var dwellings = new List<TownBuildingDefinition>(highestByTier.Values);
            dwellings.Sort((a, b) => a.associatedCreatureTier.CompareTo(b.associatedCreatureTier));
            return dwellings;
        }

        public int GetMageGuildLevel()
        {
            if (builtBuildingIds == null || builtBuildingIds.Count == 0) return 0;

            int maxLevel = 0;
            for (int i = 0; i < builtBuildingIds.Count; i++)
            {
                var def = TownBuildingDatabase.GetBuildingById(builtBuildingIds[i]);
                if (def == null) continue;

                int lvl = 0;
                switch (def.buildingType)
                {
                    case TownBuildingType.MageGuild1: lvl = 1; break;
                    case TownBuildingType.MageGuild2: lvl = 2; break;
                    case TownBuildingType.MageGuild3: lvl = 3; break;
                    case TownBuildingType.MageGuild4: lvl = 4; break;
                    case TownBuildingType.MageGuild5: lvl = 5; break;
                }
                if (lvl > maxLevel) maxLevel = lvl;
            }
            return maxLevel;
        }

        public List<HommClone.Spells.Spell> GetAvailableMageGuildSpells()
        {
            int guildLevel = GetMageGuildLevel();
            if (guildLevel <= 0) return new List<HommClone.Spells.Spell>();
            return HommClone.Spells.SpellCatalog.GetMageGuildSpellsForTown(faction, guildLevel, ComputeMageGuildSeed());
        }

        public List<HommClone.Spells.Spell> TeachMageGuildSpellsToHero(HeroData hero)
        {
            var newlyLearned = new List<HommClone.Spells.Spell>();
            if (hero == null) return newlyLearned;

            List<HommClone.Spells.Spell> guildSpells = GetAvailableMageGuildSpells();
            for (int i = 0; i < guildSpells.Count; i++)
            {
                HommClone.Spells.Spell spell = guildSpells[i];
                if (spell != null && hero.TeachSpell(spell))
                {
                    newlyLearned.Add(spell);
                }
            }
            return newlyLearned;
        }

        private int ComputeMageGuildSeed()
        {
            int seed = 17;
            var gdm = GameDataManager.Instance;
            int worldSeed = gdm != null ? gdm.customSeed : 12345;
            unchecked
            {
                seed = seed * 31 + worldSeed;
                seed = seed * 31 + (int)faction;
                if (!string.IsNullOrEmpty(townId))
                {
                    for (int i = 0; i < townId.Length; i++)
                    {
                        seed = seed * 31 + townId[i];
                    }
                }
            }
            return seed;
        }
    }
}
