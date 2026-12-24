using System;
using System.Collections.Generic;

namespace HommClone.Challenges
{
    [Serializable]
    public class ChallengeEnemyStackEntry
    {
        public string creatureId = "";
        public int count = 1;
    }

    [Serializable]
    public class ChallengeTroopShopEntry
    {
        public string creatureId = "";
        public int costPerUnit = 10;
        public int maxCount = 10;
    }

    [Serializable]
    public class ChallengeSpellShopEntry
    {
        public string spellId = "";
        public int cost = 100;
    }

    [Serializable]
    public class ChallengeArtifactShopEntry
    {
        public string artifactId = "";
        public int cost = 200;
    }

    [Serializable]
    public class ChallengePerkShopEntry
    {
        public string perkId = "";
        public int cost = 150;
    }

    /// <summary>
    /// One rank of a primary skill, such as LightMagic. The ranks of a skill are bought in order.
    /// </summary>
    [Serializable]
    public class ChallengeSkillShopEntry
    {
        public string skill = "";
        public string rank = "Basic";
        public int cost = 150;
    }

    /// <summary>
    /// JSON-serializable Challenge definition loaded from StreamingAssets/Challenges/*.json.
    /// Edit JSON files directly without modifying C# code.
    /// </summary>
    [Serializable]
    public class ChallengeDefinition
    {
        public string id = "";
        public string title = "Untitled Challenge";
        public string description = "";
        public string currencyName = "Gold";
        public int budget = 2000;

        // The same seed gives the same arena, enemy placement, dice and AI, so equal play has an equal result. 0 = new every time
        public int rngSeed = 0;
        // Attacks deal their average damage. Each point of Luck changes the final damage, and each point of Morale the Initiative, by 10% instead of being a chance
        public bool balanced = false;

        public string playerHeroName = "Challenger";
        public string playerHeroFaction = "Haven";
        public int playerHeroAttack = 2;
        public int playerHeroDefense = 2;
        public int playerHeroSpellPower = 1;
        public int playerHeroKnowledge = 2;

        public List<ChallengeEnemyStackEntry> enemyArmy = new List<ChallengeEnemyStackEntry>();
        public List<ChallengeTroopShopEntry> troopShop = new List<ChallengeTroopShopEntry>();
        public List<ChallengeSpellShopEntry> spellShop = new List<ChallengeSpellShopEntry>();
        public List<ChallengeArtifactShopEntry> artifactShop = new List<ChallengeArtifactShopEntry>();
        public List<ChallengeSkillShopEntry> skillShop = new List<ChallengeSkillShopEntry>();
        public List<ChallengePerkShopEntry> perkShop = new List<ChallengePerkShopEntry>();

        [NonSerialized] public string sourceFileName = "";
    }
}
