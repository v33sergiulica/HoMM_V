using System;
using System.Collections.Generic;

namespace HommClone.World.SaveSerialization
{
    [Serializable]
    public class DwellingReserveDto
    {
        public int tier;
        public bool isUpgraded;
        public int availableCount;

        public DwellingReserveDto() { }

        public DwellingReserveDto(int tier, bool isUpgraded, int availableCount = 0)
        {
            this.tier = tier;
            this.isUpgraded = isUpgraded;
            this.availableCount = availableCount;
        }
    }

    [Serializable]
    public class ArmySlotDto
    {
        public string creatureName = "";
        public int count;

        public ArmySlotDto() { }

        public ArmySlotDto(string creatureName, int count)
        {
            this.creatureName = creatureName;
            this.count = count;
        }
    }

    [Serializable]
    public class SecondarySkillDto
    {
        public string skillType = "";
        public int rank;

        public SecondarySkillDto() { }

        public SecondarySkillDto(string skillType, int rank)
        {
            this.skillType = skillType;
            this.rank = rank;
        }
    }

    [Serializable]
    public class HeroStateDto
    {
        public string heroName = "";
        public int faction;
        public string nativeTownId = "";
        public float maxMovementPoints = SaveSerializationRules.DefaultMaxMovementPoints;
        public float currentMovementPoints = SaveSerializationRules.DefaultMaxMovementPoints;
        public int level = 1;
        public int currentXP;
        public int xpToNextLevel;
        public int attack;
        public int defense;
        public int spellPower;
        public int knowledge;
        public int worldPosX = -1;
        public int worldPosY = -1;
        public bool isDead;
        public int adventureSkillTokens;
        public List<ArmySlotDto> army = new List<ArmySlotDto>();
        public List<SecondarySkillDto> secondarySkills = new List<SecondarySkillDto>();
        public List<string> unlockedAdventureSkills = new List<string>();
        public List<string> unlockedPerks = new List<string>();
        public List<string> knownSpells = new List<string>();
        public List<string> equippedArtifactIds = new List<string>();
        public List<string> backpackArtifactIds = new List<string>();
    }

    [Serializable]
    public class TownStateDto
    {
        public string townId = "";
        public string townName = "";
        public int faction;
        public int ownerPlayerIndex;
        public int gridPosX;
        public int gridPosY;
        public bool hasBuiltToday;
        public List<string> builtBuildingIds = new List<string>();
        public List<DwellingReserveDto> dwellingReserves = new List<DwellingReserveDto>();
        public List<ArmySlotDto> garrisonArmy = new List<ArmySlotDto>();
    }

    public static class SaveSerializationRules
    {
        public const float DefaultMaxMovementPoints = 15f;
        public const int MinTownDwellingTier = 1;
        public const int MaxTownDwellingTier = 7;

        public static int ClampLevel(int level)
        {
            return level < 1 ? 1 : level;
        }

        public static int ClampNonNegative(int value)
        {
            return value < 0 ? 0 : value;
        }

        public static int CalculateXpForNextLevel(int level)
        {
            int safeLevel = ClampLevel(level);
            return (int)Math.Round(1000.0 * Math.Pow(1.25, safeLevel - 1), MidpointRounding.ToEven);
        }

        public static int ResolveXpToNextLevel(int savedXpToNextLevel, int level)
        {
            return savedXpToNextLevel > 0 ? savedXpToNextLevel : CalculateXpForNextLevel(level);
        }

        public static float ResolveMaxMovementPoints(float savedMaxMovementPoints)
        {
            return savedMaxMovementPoints > 0f ? savedMaxMovementPoints : DefaultMaxMovementPoints;
        }

        public static List<DwellingReserveDto> CreateDefaultDwellingReserves()
        {
            var result = new List<DwellingReserveDto>(14);
            for (int tier = MinTownDwellingTier; tier <= MaxTownDwellingTier; tier++)
            {
                result.Add(new DwellingReserveDto(tier, false, 0));
                result.Add(new DwellingReserveDto(tier, true, 0));
            }
            return result;
        }

        public static List<DwellingReserveDto> CloneDwellingReserves(IEnumerable<DwellingReserveDto> source)
        {
            var result = new List<DwellingReserveDto>();
            if (source == null) return result;

            foreach (var entry in source)
            {
                if (entry == null) continue;
                result.Add(new DwellingReserveDto(entry.tier, entry.isUpgraded, ClampNonNegative(entry.availableCount)));
            }
            return result;
        }

        public static List<DwellingReserveDto> NormalizeDwellingReserves(IEnumerable<DwellingReserveDto> savedReserves)
        {
            var result = CreateDefaultDwellingReserves();
            if (savedReserves == null) return result;

            foreach (var entry in savedReserves)
            {
                if (entry == null) continue;
                int safeCount = ClampNonNegative(entry.availableCount);
                DwellingReserveDto existing = result.Find(e => e.tier == entry.tier && e.isUpgraded == entry.isUpgraded);
                if (existing != null)
                {
                    existing.availableCount = safeCount;
                }
                else if (entry.tier > 0)
                {
                    result.Add(new DwellingReserveDto(entry.tier, entry.isUpgraded, safeCount));
                }
            }
            return result;
        }

        public static void NormalizeHeroState(HeroStateDto dto)
        {
            if (dto == null) return;

            dto.level = ClampLevel(dto.level);
            dto.currentXP = ClampNonNegative(dto.currentXP);
            dto.xpToNextLevel = ResolveXpToNextLevel(dto.xpToNextLevel, dto.level);
            dto.adventureSkillTokens = ClampNonNegative(dto.adventureSkillTokens);
            dto.maxMovementPoints = ResolveMaxMovementPoints(dto.maxMovementPoints);
            if (dto.currentMovementPoints < 0f) dto.currentMovementPoints = 0f;

            if (dto.army == null) dto.army = new List<ArmySlotDto>();
            if (dto.secondarySkills == null) dto.secondarySkills = new List<SecondarySkillDto>();
            if (dto.unlockedAdventureSkills == null) dto.unlockedAdventureSkills = new List<string>();
            if (dto.unlockedPerks == null) dto.unlockedPerks = new List<string>();
            if (dto.knownSpells == null) dto.knownSpells = new List<string>();
            if (dto.equippedArtifactIds == null) dto.equippedArtifactIds = new List<string>();
            if (dto.backpackArtifactIds == null) dto.backpackArtifactIds = new List<string>();
        }

        public static void NormalizeTownState(TownStateDto dto)
        {
            if (dto == null) return;

            if (dto.builtBuildingIds == null) dto.builtBuildingIds = new List<string>();
            if (dto.garrisonArmy == null) dto.garrisonArmy = new List<ArmySlotDto>();
            dto.dwellingReserves = NormalizeDwellingReserves(dto.dwellingReserves);
        }
    }
}
