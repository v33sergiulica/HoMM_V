using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using HommClone.World.SaveSerialization;

namespace HommClone.Tests.EditMode
{
    public class SaveSerializationTests
    {
        [Test]
        public void HeroState_JsonRoundTrip_PreservesAllM9Fields()
        {
            var original = new HeroStateDto
            {
                heroName = "Lord Christian",
                faction = 0,
                nativeTownId = "town_p1",
                maxMovementPoints = 18f,
                currentMovementPoints = 11.5f,
                level = 3,
                currentXP = 420,
                xpToNextLevel = 1562,
                attack = 5,
                defense = 4,
                spellPower = 2,
                knowledge = 3,
                worldPosX = 8,
                worldPosY = 12,
                isDead = true,
                adventureSkillTokens = 2,
                army = new List<ArmySlotDto>
                {
                    new ArmySlotDto("Peasant", 35),
                    new ArmySlotDto("Archer", 14)
                },
                secondarySkills = new List<SecondarySkillDto>
                {
                    new SecondarySkillDto("Leadership", 2)
                },
                unlockedAdventureSkills = new List<string> { "logistics_1", "scouting" },
                unlockedPerks = new List<string> { "perk_retribution" },
                knownSpells = new List<string> { "Haste", "Bless" },
                equippedArtifactIds = new List<string> { "sword_might", "lion_helm" },
                backpackArtifactIds = new List<string> { "boots_speed", "lion_blade", "lion_armor" }
            };

            string json = JsonUtility.ToJson(original);
            var restored = JsonUtility.FromJson<HeroStateDto>(json);
            SaveSerializationRules.NormalizeHeroState(restored);

            Assert.AreEqual(original.heroName, restored.heroName);
            Assert.AreEqual(original.level, restored.level);
            Assert.AreEqual(original.currentXP, restored.currentXP);
            Assert.AreEqual(1562, restored.xpToNextLevel);
            Assert.IsTrue(restored.isDead);
            Assert.AreEqual(2, restored.adventureSkillTokens);
            CollectionAssert.AreEqual(original.equippedArtifactIds, restored.equippedArtifactIds);
            CollectionAssert.AreEqual(original.backpackArtifactIds, restored.backpackArtifactIds);
            CollectionAssert.AreEqual(original.unlockedAdventureSkills, restored.unlockedAdventureSkills);
            CollectionAssert.AreEqual(original.unlockedPerks, restored.unlockedPerks);
            CollectionAssert.AreEqual(original.knownSpells, restored.knownSpells);
            Assert.AreEqual(2, restored.army.Count);
            Assert.AreEqual("Peasant", restored.army[0].creatureName);
            Assert.AreEqual(35, restored.army[0].count);
        }

        [Test]
        public void TownState_JsonRoundTrip_PreservesDwellingAvailableCountsAndIsolatesClones()
        {
            var original = new TownStateDto
            {
                townId = "town_p1",
                townName = "Haven Citadel",
                faction = 0,
                ownerPlayerIndex = 1,
                gridPosX = 3,
                gridPosY = 3,
                hasBuiltToday = true,
                builtBuildingIds = new List<string> { "village_hall", "fort", "peasant_hut" },
                dwellingReserves = SaveSerializationRules.CreateDefaultDwellingReserves(),
                garrisonArmy = new List<ArmySlotDto>
                {
                    new ArmySlotDto("Peasant", 22),
                    new ArmySlotDto("", 0)
                }
            };

            original.dwellingReserves.Find(d => d.tier == 1 && !d.isUpgraded).availableCount = 24;
            original.dwellingReserves.Find(d => d.tier == 2 && d.isUpgraded).availableCount = 11;
            original.dwellingReserves.Find(d => d.tier == 7 && d.isUpgraded).availableCount = 2;

            string json = JsonUtility.ToJson(original);
            var restored = JsonUtility.FromJson<TownStateDto>(json);
            SaveSerializationRules.NormalizeTownState(restored);

            // Mutate original to confirm deep-copy isolation
            original.dwellingReserves.Find(d => d.tier == 1 && !d.isUpgraded).availableCount = 0;

            Assert.AreEqual(14, restored.dwellingReserves.Count);
            Assert.AreEqual(24, restored.dwellingReserves.Find(d => d.tier == 1 && !d.isUpgraded).availableCount);
            Assert.AreEqual(11, restored.dwellingReserves.Find(d => d.tier == 2 && d.isUpgraded).availableCount);
            Assert.AreEqual(2, restored.dwellingReserves.Find(d => d.tier == 7 && d.isUpgraded).availableCount);
            Assert.AreEqual(0, restored.dwellingReserves.Find(d => d.tier == 3 && !d.isUpgraded).availableCount);
            Assert.IsTrue(restored.hasBuiltToday);
            CollectionAssert.AreEqual(original.builtBuildingIds, restored.builtBuildingIds);
            Assert.AreEqual(22, restored.garrisonArmy[0].count);
        }

        [Test]
        public void HeroState_LegacyJsonMissingM9Fields_DeserializesWithSafeDefaults()
        {
            const string legacyHeroJson =
                "{\"heroName\":\"Sandro\",\"faction\":1,\"nativeTownId\":\"town_p2\"," +
                "\"maxMovementPoints\":15.0,\"currentMovementPoints\":9.5," +
                "\"level\":3,\"currentXP\":250,\"attack\":3,\"defense\":2,\"spellPower\":4,\"knowledge\":3," +
                "\"equippedArtifactIds\":[\"staff_magius\"]}";

            var restored = JsonUtility.FromJson<HeroStateDto>(legacyHeroJson);
            SaveSerializationRules.NormalizeHeroState(restored);

            Assert.AreEqual("Sandro", restored.heroName);
            Assert.AreEqual(3, restored.level);
            Assert.AreEqual(250, restored.currentXP);
            Assert.AreEqual(SaveSerializationRules.CalculateXpForNextLevel(3), restored.xpToNextLevel);
            Assert.Greater(restored.xpToNextLevel, 0);
            Assert.IsFalse(restored.isDead);
            Assert.AreEqual(0, restored.adventureSkillTokens);
            Assert.IsNotNull(restored.backpackArtifactIds);
            Assert.AreEqual(0, restored.backpackArtifactIds.Count);
            CollectionAssert.AreEqual(new[] { "staff_magius" }, restored.equippedArtifactIds);
        }

        [Test]
        public void HeroState_EmptyOrInvalidLegacyJson_ClampsValuesSafely()
        {
            const string minimalJson = "{\"level\":0,\"currentXP\":-50,\"xpToNextLevel\":0,\"adventureSkillTokens\":-3,\"maxMovementPoints\":0.0,\"currentMovementPoints\":-2.0}";

            var restored = JsonUtility.FromJson<HeroStateDto>(minimalJson);
            SaveSerializationRules.NormalizeHeroState(restored);

            Assert.AreEqual(1, restored.level);
            Assert.AreEqual(0, restored.currentXP);
            Assert.AreEqual(1000, restored.xpToNextLevel);
            Assert.AreEqual(0, restored.adventureSkillTokens);
            Assert.AreEqual(SaveSerializationRules.DefaultMaxMovementPoints, restored.maxMovementPoints);
            Assert.AreEqual(0f, restored.currentMovementPoints);
            Assert.IsNotNull(restored.army);
            Assert.IsNotNull(restored.secondarySkills);
            Assert.IsNotNull(restored.unlockedAdventureSkills);
            Assert.IsNotNull(restored.unlockedPerks);
            Assert.IsNotNull(restored.knownSpells);
            Assert.IsNotNull(restored.equippedArtifactIds);
            Assert.IsNotNull(restored.backpackArtifactIds);
        }

        [Test]
        public void TownState_LegacyJsonMissingDwellingReserves_InitializesDefault14TierEntries()
        {
            const string legacyTownJson =
                "{\"townId\":\"town_p2\",\"townName\":\"Necro Hold\",\"faction\":1,\"ownerPlayerIndex\":2," +
                "\"hasBuiltToday\":false,\"builtBuildingIds\":[\"necro_village_hall\",\"necro_fort\"]}";

            var restored = JsonUtility.FromJson<TownStateDto>(legacyTownJson);
            SaveSerializationRules.NormalizeTownState(restored);

            Assert.IsNotNull(restored.dwellingReserves);
            Assert.AreEqual(14, restored.dwellingReserves.Count);
            for (int tier = 1; tier <= 7; tier++)
            {
                var basic = restored.dwellingReserves.Find(d => d.tier == tier && !d.isUpgraded);
                var upgraded = restored.dwellingReserves.Find(d => d.tier == tier && d.isUpgraded);
                Assert.IsNotNull(basic);
                Assert.IsNotNull(upgraded);
                Assert.AreEqual(0, basic.availableCount);
                Assert.AreEqual(0, upgraded.availableCount);
            }
        }

        [Test]
        public void TownState_PartialDwellingReserves_PreservesValidCountsClampsNegativesAndFillsMissingTiers()
        {
            const string partialTownJson =
                "{\"townId\":\"town_p1\",\"dwellingReserves\":[" +
                "{\"tier\":1,\"isUpgraded\":false,\"availableCount\":18}," +
                "{\"tier\":2,\"isUpgraded\":true,\"availableCount\":-7}]}";

            var restored = JsonUtility.FromJson<TownStateDto>(partialTownJson);
            SaveSerializationRules.NormalizeTownState(restored);

            Assert.AreEqual(14, restored.dwellingReserves.Count);
            Assert.AreEqual(18, restored.dwellingReserves.Find(d => d.tier == 1 && !d.isUpgraded).availableCount);
            Assert.AreEqual(0, restored.dwellingReserves.Find(d => d.tier == 2 && d.isUpgraded).availableCount);
            Assert.AreEqual(0, restored.dwellingReserves.Find(d => d.tier == 5 && !d.isUpgraded).availableCount);
        }
    }
}
