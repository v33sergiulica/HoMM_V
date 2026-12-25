using System;
using System.Collections.Generic;

namespace HommClone.AI
{
    /// <summary>
    /// What the battle AI thinks a creature is worth. The Battle Lab (Tools/BattleLab) measured it in 210,000 battles of random armies.
    /// Power itself stays as it is: it is also the price in the army builder, and sets the bonus of Enraged.
    /// </summary>
    public static class CreatureWorth
    {
        /// <summary>
        /// Whether the AI uses the measured values. Without them it judges by Power, as before.
        /// </summary>
        private const bool IsEnabled = true;

        // Power of each creature when it was measured, then its measured worth
        private static readonly Dictionary<string, (int power, int worth)> Measured = new Dictionary<string, (int power, int worth)>(StringComparer.OrdinalIgnoreCase)
        {
            // Academy
            { "Gremlin", (63, 58) },
            { "Master Gremlin", (105, 89) },
            { "Gremlin Saboteur", (105, 96) },
            { "Stone Gargoyle", (113, 97) },
            { "Obsidian Gargoyle", (172, 150) },
            { "Elemental Gargoyle", (180, 158) },
            { "Iron Golem", (243, 182) },
            { "Steel Golem", (357, 290) },
            { "Magnetic Golem", (355, 269) },
            { "Mage", (498, 531) },
            { "Archmage", (643, 992) },
            { "Battle Mage", (642, 727) },
            { "Djinn", (839, 901) },
            { "Djinn Sultan", (1126, 1235) },
            { "Djinn Vizier", (1096, 1163) },
            { "Rakshasa Rani", (2108, 2353) },
            { "Rakshasa Raja", (2535, 3044) },
            { "Rakshasa Kshatra", (2581, 3203) },
            { "Colossus", (4822, 5027) },
            { "Titan", (6095, 7299) },
            { "Storm Titan", (6095, 7272) },

            // Dungeon
            { "Scout", (180, 161) },
            { "Assassin", (295, 295) },
            { "Stalker", (290, 252) },
            { "Blood Maiden", (333, 283) },
            { "Blood Fury", (484, 477) },
            { "Blood Sister", (477, 480) },
            { "Minotaur", (342, 292) },
            { "Minotaur Guard", (474, 385) },
            { "Minotaur Taskmaster", (488, 419) },
            { "Dark Raider", (598, 629) },
            { "Grim Raider", (812, 951) },
            { "Brisk Raider", (833, 876) },
            { "Hydra", (968, 1017) },
            { "Deep Hydra", (1324, 1616) },
            { "Foul Hydra", (1333, 1623) },
            { "Shadow Witch", (2193, 1960) },
            { "Shadow Matriarch", (2537, 2369) },
            { "Shadow Mistress", (2622, 2652) },
            { "Shadow Dragon", (5234, 6411) },
            { "Black Dragon", (6443, 8872) },
            { "Red Dragon", (6389, 9093) },

            // Fortress
            { "Defender", (70, 63) },
            { "Shieldguard", (115, 105) },
            { "Mountain Guard", (113, 97) },
            { "Spearwielder", (115, 84) },
            { "Skirmisher", (171, 164) },
            { "Harpooner", (171, 157) },
            { "Bear Rider", (304, 290) },
            { "Blackbear Rider", (419, 442) },
            { "Whitebear Rider", (422, 514) },
            { "Brawler", (318, 248) },
            { "Berserker", (434, 379) },
            { "Battlerager", (434, 438) },
            { "Rune Priest", (932, 821) },
            { "Rune Patriarch", (1308, 1552) },
            { "Rune Keeper", (1329, 1963) },
            { "Thane", (2109, 1779) },
            { "Flame Lord", (2477, 3054) },
            { "Thunder Thane", (2437, 2340) },
            { "Fire Dragon", (4883, 5816) },
            { "Magma Dragon", (6100, 8246) },
            { "Lava Dragon", (6070, 7227) },

            // Haven
            { "Peasant", (41, 34) },
            { "Conscript", (72, 63) },
            { "Brute", (72, 63) },
            { "Archer", (140, 135) },
            { "Marksman", (199, 201) },
            { "Crossbowman", (203, 228) },
            { "Footman", (201, 179) },
            { "Squire", (287, 260) },
            { "Vindicator", (299, 317) },
            { "Griffin", (524, 471) },
            { "Imperial Griffin", (716, 885) },
            { "Battle Griffin", (697, 721) },
            { "Priest", (1086, 945) },
            { "Inquisitor", (1487, 1385) },
            { "Zealot", (1523, 1508) },
            { "Cavalier", (2185, 2255) },
            { "Paladin", (2520, 2833) },
            { "Champion", (2520, 2724) },
            { "Angel", (4866, 4925) },
            { "Archangel", (6153, 7418) },
            { "Seraph", (6003, 7577) },

            // Inferno
            { "Imp", (75, 59) },
            { "Familiar", (124, 95) },
            { "Vermin", (127, 102) },
            { "Horned Demon", (101, 89) },
            { "Horned Overseer", (150, 131) },
            { "Horned Grunt", (149, 136) },
            { "Hell Hound", (259, 220) },
            { "Cerberus", (370, 303) },
            { "Firehound", (338, 299) },
            { "Succubus", (511, 467) },
            { "Succubus Mistress", (694, 631) },
            { "Succubus Seducer", (680, 517) },
            { "Hell Charger", (1069, 1008) },
            { "Nightmare", (1415, 1401) },
            { "Hell Stallion", (1434, 1574) },
            { "Pit Fiend", (2102, 2144) },
            { "Pit Lord", (2360, 3229) },
            { "Pit Spawn", (2448, 2921) },
            { "Devil", (4868, 5081) },
            { "Arch Devil", (5850, 6278) },
            { "Arch Demon", (5860, 6425) },

            // Necropolis
            { "Skeleton", (54, 45) },
            { "Skeleton Archer", (84, 77) },
            { "Skeleton Warrior", (85, 86) },
            { "Zombie", (105, 87) },
            { "Plague Zombie", (150, 134) },
            { "Rot Zombie", (145, 128) },
            { "Ghost", (232, 248) },
            { "Spectre", (327, 358) },
            { "Poltergeist", (331, 368) },
            { "Vampire", (518, 601) },
            { "Vampire Lord", (739, 867) },
            { "Vampire Prince", (757, 861) },
            { "Lich", (1166, 1089) },
            { "Archlich", (1539, 1895) },
            { "Lich Master", (1541, 1820) },
            { "Wight", (2204, 2096) },
            { "Wraith", (2588, 2907) },
            { "Banshee", (2449, 2491) },
            { "Bone Dragon", (3174, 3240) },
            { "Spectral Dragon", (3905, 4844) },
            { "Ghost Dragon", (3872, 4937) },

            // Neutrals
            { "Wolf", (355, 282) },
            { "Fire Elemental", (829, 901) },
            { "Water Elemental", (795, 675) },
            { "Air Elemental", (813, 614) },
            { "Earth Elemental", (856, 713) },
            { "Mummy", (1542, 1861) },
            { "Death Knight", (2560, 2715) },
            { "Manticore", (2523, 2343) },
            { "Phoenix", (8576, 6733) },

            // Sylvan
            { "Pixie", (100, 94) },
            { "Sprite", (169, 136) },
            { "Dryad", (174, 138) },
            { "Blade Dancer", (191, 164) },
            { "War Dancer", (311, 215) },
            { "Wind Dancer", (308, 287) },
            { "Hunter", (309, 316) },
            { "Master Hunter", (433, 432) },
            { "Arcane Archer", (447, 557) },
            { "Druid", (635, 730) },
            { "Druid Elder", (846, 1126) },
            { "High Druid", (862, 758) },
            { "Unicorn", (1072, 996) },
            { "Silver Unicorn", (1441, 1548) },
            { "Pristine Unicorn", (1457, 1554) },
            { "Treant", (1717, 1876) },
            { "Ancient Treant", (1993, 2161) },
            { "Savage Treant", (2032, 2388) },
            { "Green Dragon", (4942, 6092) },
            { "Emerald Dragon", (6028, 7519) },
            { "Crystal Dragon", (5905, 6700) },
        };

        /// <summary>
        /// Worth of one creature with this name and Power. If its Power has changed since it was measured, its worth changes as much.
        /// Creatures that were not measured, like bosses and summoned objects, are worth their Power.
        /// </summary>
        public static int Get(string creatureName, int power)
        {
            if (!IsEnabled || creatureName == null || !Measured.TryGetValue(creatureName, out var measured)) return power;
            return Math.Max(1, (int)Math.Round((double)power * measured.worth / measured.power));
        }
    }
}
