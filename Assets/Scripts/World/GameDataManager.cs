using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using HommClone.Creatures;
using HommClone.World.TurnLogic;

namespace HommClone.World
{
    [System.Serializable]
    public class ArmySlot
    {
        public CreatureData creatureData;
        public int count;

        public ArmySlot(CreatureData data, int count)
        {
            this.creatureData = data;
            this.count = count;
        }
    }

    [System.Serializable]
    public class PlayerResources
    {
        public int gold = 1000;
        public int wood = 20;
        public int ore = 20;
        public int gems = 5;
    }

    [System.Serializable]
    public struct LevelUpInfo
    {
        public int levelReached;
        public string statGained;

        public LevelUpInfo(int lvl, string stat)
        {
            levelReached = lvl;
            statGained = stat;
        }
    }

    [System.Serializable]
    public class HeroData
    {
        public string heroName = "Knight";
        public HommClone.Creatures.Faction faction = HommClone.Creatures.Faction.Haven;
        public string nativeTownId = "town_p1";
        public Sprite heroPortrait;
        public GameObject heroPrefab;
        public float maxMovementPoints = 24f;
        public float currentMovementPoints = 24f;
        public int level = 1;
        public int currentXP = 0;
        public int xpToNextLevel = 1000;
        public int attack = 2;
        public int defense = 2;
        public int spellPower = 1;
        public int knowledge = 1;
        public Vector2Int worldPosition = new Vector2Int(-1, -1);
        public bool isDead = false;
        public List<ArmySlot> army = new List<ArmySlot>();
        public List<HommClone.Heroes.SecondarySkillSlot> secondarySkills = new List<HommClone.Heroes.SecondarySkillSlot>();

        public int adventureSkillTokens = 1; // Starts with 1 token for initial customization!
        public List<string> unlockedAdventureSkills = new List<string>();
        public List<string> unlockedPerks = new List<string>();
        public List<HommClone.Spells.Spell> knownSpells = new List<HommClone.Spells.Spell>();

        public bool HasUnlockedPerk(string perkId)
        {
            return unlockedPerks != null && unlockedPerks.Contains(perkId);
        }

        public bool KnowsSpell(HommClone.Spells.Spell spell)
        {
            return HommClone.Spells.SpellCatalog.ContainsSameSpell(knownSpells, spell);
        }

        public bool TeachSpell(HommClone.Spells.Spell spell)
        {
            if (spell == null) return false;
            if (knownSpells == null) knownSpells = new List<HommClone.Spells.Spell>();
            HommClone.Spells.Spell canonical = HommClone.Spells.SpellCatalog.Canonicalize(spell);
            if (canonical == null) canonical = spell;
            if (!HommClone.Spells.SpellCatalog.ContainsSameSpell(knownSpells, canonical))
            {
                knownSpells.Add(canonical);
                return true;
            }
            return false;
        }

        public HommClone.Spells.SpellMastery GetSchoolMastery(HommClone.Spells.MagicSchool school)
        {
            if (secondarySkills == null) return HommClone.Spells.SpellMastery.None;
            HommClone.Heroes.SecondarySkillType targetSkill = HommClone.Heroes.SecondarySkillType.LightMagic;
            switch (school)
            {
                case HommClone.Spells.MagicSchool.Light: targetSkill = HommClone.Heroes.SecondarySkillType.LightMagic; break;
                case HommClone.Spells.MagicSchool.Dark: targetSkill = HommClone.Heroes.SecondarySkillType.DarkMagic; break;
                case HommClone.Spells.MagicSchool.Destructive: targetSkill = HommClone.Heroes.SecondarySkillType.DestructiveMagic; break;
                case HommClone.Spells.MagicSchool.Summoning: targetSkill = HommClone.Heroes.SecondarySkillType.SummoningMagic; break;
            }

            var slot = secondarySkills.Find(s => s != null && s.type == targetSkill);
            if (slot == null) return HommClone.Spells.SpellMastery.None;
            switch (slot.rank)
            {
                case HommClone.Heroes.SkillRank.Basic: return HommClone.Spells.SpellMastery.Basic;
                case HommClone.Heroes.SkillRank.Advanced: return HommClone.Spells.SpellMastery.Advanced;
                case HommClone.Heroes.SkillRank.Expert: return HommClone.Spells.SpellMastery.Expert;
                default: return HommClone.Spells.SpellMastery.None;
            }
        }

        // Artifact Inventory & Equipment State
        public List<HommClone.Artifacts.ArtifactData> equippedArtifacts = new List<HommClone.Artifacts.ArtifactData>();
        public List<HommClone.Artifacts.ArtifactData> backpack = new List<HommClone.Artifacts.ArtifactData>();

        public HommClone.Artifacts.ArtifactData GetEquippedInSlot(HommClone.Artifacts.ArtifactSlotType slotType)
        {
            return equippedArtifacts.Find(a => a != null && a.slotType == slotType);
        }

        public void EquipArtifact(HommClone.Artifacts.ArtifactData artifact)
        {
            if (artifact == null) return;
            var existing = GetEquippedInSlot(artifact.slotType);
            if (existing != null)
            {
                equippedArtifacts.Remove(existing);
                if (!backpack.Contains(existing)) backpack.Add(existing);
            }
            if (backpack.Contains(artifact)) backpack.Remove(artifact);
            equippedArtifacts.Add(artifact);
        }

        public void UnequipArtifact(HommClone.Artifacts.ArtifactData artifact)
        {
            if (artifact == null) return;
            if (equippedArtifacts.Contains(artifact))
            {
                equippedArtifacts.Remove(artifact);
                if (!backpack.Contains(artifact)) backpack.Add(artifact);
            }
        }

        public int GetTotalAttack()
        {
            int bonus = 0;
            foreach (var a in equippedArtifacts) if (a != null) bonus += a.attackBonus;
            foreach (var setBonus in GetActiveSetBonuses()) bonus += setBonus.attackBonus;
            return attack + bonus;
        }

        public int GetTotalDefense()
        {
            int bonus = 0;
            foreach (var a in equippedArtifacts) if (a != null) bonus += a.defenseBonus;
            foreach (var setBonus in GetActiveSetBonuses()) bonus += setBonus.defenseBonus;
            return defense + bonus;
        }

        public int GetTotalSpellPower()
        {
            int bonus = 0;
            foreach (var a in equippedArtifacts) if (a != null) bonus += a.spellPowerBonus;
            foreach (var setBonus in GetActiveSetBonuses()) bonus += setBonus.spellPowerBonus;
            return spellPower + bonus;
        }

        public int GetTotalKnowledge()
        {
            int bonus = 0;
            foreach (var a in equippedArtifacts) if (a != null) bonus += a.knowledgeBonus;
            foreach (var setBonus in GetActiveSetBonuses()) bonus += setBonus.knowledgeBonus;
            return knowledge + bonus;
        }

        public int GetTotalMorale()
        {
            int bonus = 0;
            foreach (var a in equippedArtifacts) if (a != null) bonus += a.moraleBonus;
            foreach (var setBonus in GetActiveSetBonuses()) bonus += setBonus.moraleBonus;
            if (secondarySkills != null)
            {
                foreach (var skill in secondarySkills)
                {
                    if (skill.type == HommClone.Heroes.SecondarySkillType.Leadership)
                    {
                        bonus += (int)skill.rank;
                    }
                }
            }
            return bonus;
        }

        public int GetTotalLuck()
        {
            int bonus = 0;
            foreach (var a in equippedArtifacts) if (a != null) bonus += a.luckBonus;
            foreach (var setBonus in GetActiveSetBonuses()) bonus += setBonus.luckBonus;
            if (secondarySkills != null)
            {
                foreach (var skill in secondarySkills)
                {
                    if (skill.type == HommClone.Heroes.SecondarySkillType.Luck)
                    {
                        bonus += (int)skill.rank;
                    }
                }
            }
            return bonus;
        }

        public int GetMaxMana()
        {
            return GetTotalKnowledge() * 10;
        }

        public List<HommClone.Artifacts.ArtifactSetRequirement> GetActiveSetBonuses()
        {
            List<HommClone.Artifacts.ArtifactSetRequirement> activeBonuses = new List<HommClone.Artifacts.ArtifactSetRequirement>();
            var allSets = HommClone.Artifacts.ArtifactCatalog.GetAllSets();

            foreach (var setData in allSets)
            {
                int equippedCount = 0;
                foreach (var a in equippedArtifacts)
                {
                    if (a != null && a.setId == setData.setId) equippedCount++;
                }

                // Pick ONLY the highest matching set bonus tier (e.g. 3/3 overrides 2/3)
                HommClone.Artifacts.ArtifactSetRequirement highestBonus = null;
                foreach (var req in setData.setBonuses)
                {
                    if (equippedCount >= req.requiredPieces)
                    {
                        if (highestBonus == null || req.requiredPieces > highestBonus.requiredPieces)
                        {
                            highestBonus = req;
                        }
                    }
                }
                if (highestBonus != null)
                {
                    activeBonuses.Add(highestBonus);
                }
            }
            return activeBonuses;
        }

        public float GetLogisticsBonus()
        {
            if (unlockedAdventureSkills.Contains("logistics_3")) return 0.30f;
            if (unlockedAdventureSkills.Contains("logistics_2")) return 0.20f;
            if (unlockedAdventureSkills.Contains("logistics_1")) return 0.10f;
            return 0f;
        }

        public float GetPathfindingDiscount()
        {
            if (unlockedAdventureSkills.Contains("pathfinding_2")) return 1.0f; // -100% terrain penalty
            if (unlockedAdventureSkills.Contains("pathfinding_1")) return 0.5f; // -50% terrain penalty
            return 0f;
        }

        public bool HasScouting()
        {
            return unlockedAdventureSkills.Contains("scouting");
        }

        public bool HasStealth()
        {
            return unlockedAdventureSkills.Contains("stealth");
        }

        public float GetArtifactMovementBonus()
        {
            float bonus = 0f;
            if (equippedArtifacts != null)
            {
                for (int i = 0; i < equippedArtifacts.Count; i++)
                {
                    var a = equippedArtifacts[i];
                    if (a != null) bonus += a.movementPointsBonus;
                }
            }
            return bonus;
        }

        public float GetEffectiveMaxMovementPoints()
        {
            return (maxMovementPoints + GetArtifactMovementBonus()) * (1f + GetLogisticsBonus());
        }

        public int GetXPForNextLevel(int lvl)
        {
            return Mathf.RoundToInt(1000f * Mathf.Pow(1.25f, lvl - 1));
        }

        public List<LevelUpInfo> pendingLevelUpInfos = new List<LevelUpInfo>();

        public bool GainXP(int amount, out LevelUpInfo info)
        {
            info = new LevelUpInfo(level, "");
            currentXP += amount;
            bool leveledUp = false;

            while (currentXP >= xpToNextLevel)
            {
                currentXP -= xpToNextLevel;
                level++;
                xpToNextLevel = GetXPForNextLevel(level);
                leveledUp = true;
                adventureSkillTokens++; // Grant 1 Adventure Skill Token per level up!

                string currentLevelStat = "";
                // Increase a primary stat randomly biased towards knight / warrior (Attack / Defense)
                int statRoll = UnityEngine.Random.Range(0, 100);
                if (statRoll < 35)
                {
                    attack++;
                    currentLevelStat = "+1 Attack";
                }
                else if (statRoll < 70)
                {
                    defense++;
                    currentLevelStat = "+1 Defense";
                }
                else if (statRoll < 85)
                {
                    spellPower++;
                    currentLevelStat = "+1 Spell Power";
                }
                else
                {
                    knowledge++;
                    currentLevelStat = "+1 Knowledge";
                }

                pendingLevelUpInfos.Add(new LevelUpInfo(level, currentLevelStat));
            }

            if (pendingLevelUpInfos.Count > 0)
            {
                info = pendingLevelUpInfos[0];
                pendingLevelUpInfos.RemoveAt(0);
            }

            return leveledUp;
        }
    }

    /// <summary>
    /// Persistent Singleton manager maintaining global game state (armies, resources, hero stats)
    /// across World Map exploration and Combat scenes.
    /// </summary>
    public class GameDataManager : MonoBehaviour
    {
        public static GameDataManager Instance { get; private set; }

        public enum GameMode
        {
            Hotseat,
            SinglePlayer,
            OnlineLan,
            QuickDuel,
            Challenge
        }

        public enum BattleLaunchMode
        {
            Adventure,
            QuickDuel,
            Challenge
        }

        [Header("Launcher & Map Configuration")]
        public GameMode gameMode = GameMode.Hotseat;
        public BattleLaunchMode battleLaunchMode = BattleLaunchMode.Adventure;
        public string activeChallengeId = "";
        public int activeChallengeCurrencySpent = 0;
        public string activeChallengeCurrencyName = "";
        public int activeChallengeBudget = 0;
        [System.NonSerialized] private int _challengeRngSeed = 0;
        [System.NonSerialized] private bool _isChallengeBalanced = false;
        [System.NonSerialized] public bool openChallengesOnMainMenuReturn = false;
        public WorldMapPreset selectedMapPreset = WorldMapPreset.Medium;
        public int selectedMapSize = 72;
        public WorldMapSizeTier selectedMapSizeTier = WorldMapSizeTier.Tiny;
        public WorldMapTemplateType selectedMapTemplate = WorldMapTemplateType.BorderedLands;
        public int customSeed = 12345;
        public bool isGameLoadedFromSave = false;
        public GameSaveData loadedSaveData = null;
        [System.NonSerialized] public WorldMapBlueprint cachedMapBlueprint = null;
        [System.NonSerialized] public WorldMapBlueprint pendingCustomBlueprint = null;
        public Faction player1Faction = Faction.Haven;
        public Faction player2Faction = Faction.Necropolis;

        [Header("Global Game State")]
        public HeroData player1Hero = new HeroData();
        public HeroData player2Hero = new HeroData();
        public PlayerResources player1Resources = new PlayerResources();
        public PlayerResources player2Resources = new PlayerResources();

        [Header("Pending Battle Encounter Data")]
        public List<ArmySlot> pendingBattleEnemyArmy = new List<ArmySlot>();
        public Vector2Int pendingBattleMonsterPosition = new Vector2Int(-1, -1);
        public bool isReturningFromBattle = false;
        public bool battleWon = false;
        public string pendingSiegeTownId = "";
        public Vector2Int pendingSiegeTownPosition = new Vector2Int(-1, -1);
        public int pendingSiegeAttackerPlayerIndex = 0;

        public bool HasPendingSiege => !string.IsNullOrEmpty(pendingSiegeTownId);

        public void ClearPendingSiege()
        {
            pendingSiegeTownId = "";
            pendingSiegeTownPosition = new Vector2Int(-1, -1);
            pendingSiegeAttackerPlayerIndex = 0;
        }

        /// <summary>
        /// Configures GameDataManager to launch a JSON Challenge directly into combat deployment
        /// (reusing the Quick Duel entry pipeline with Player 1 hero vs pure neutral enemy monster stacks).
        /// </summary>
        public void ConfigureChallengeLaunch(
            string challengeId,
            string currencyName,
            int budget,
            int currencySpent,
            HeroData playerHero,
            List<ArmySlot> enemyArmy,
            int rngSeed = 0,
            bool isBalanced = false)
        {
            gameMode = GameMode.Challenge;
            battleLaunchMode = BattleLaunchMode.Challenge;
            activeChallengeId = challengeId ?? "";
            activeChallengeCurrencyName = string.IsNullOrEmpty(currencyName) ? "Gold" : currencyName;
            activeChallengeBudget = Mathf.Max(0, budget);
            activeChallengeCurrencySpent = Mathf.Max(0, currencySpent);
            _challengeRngSeed = rngSeed;
            _isChallengeBalanced = isBalanced;
            openChallengesOnMainMenuReturn = false;

            isPvPBattle = false;
            isReturningFromBattle = false;
            battleWon = false;
            activePlayerIndex = 1;
            pendingBattleMonsterPosition = new Vector2Int(-1, -1);
            ClearPendingSiege();
            ClearPendingBattleRngSeed();

            player1Hero = playerHero ?? new HeroData();
            player1Faction = player1Hero.faction;
            player2Hero = null; // Strictly NO enemy hero in Challenge mode

            if (pendingBattleEnemyArmy == null) pendingBattleEnemyArmy = new List<ArmySlot>();
            pendingBattleEnemyArmy.Clear();
            if (enemyArmy != null)
            {
                for (int i = 0; i < enemyArmy.Count; i++)
                {
                    ArmySlot slot = enemyArmy[i];
                    if (slot != null && slot.creatureData != null && slot.count > 0)
                    {
                        pendingBattleEnemyArmy.Add(new ArmySlot(slot.creatureData, slot.count));
                    }
                }
            }

            _hasInitializedArmiesOnce = true;
        }

        private bool IsChallenge => battleLaunchMode == BattleLaunchMode.Challenge || gameMode == GameMode.Challenge;

        /// <summary>
        /// Fixed seed of the current challenge, 0 if its battles are random.
        /// </summary>
        public int ChallengeRngSeed => IsChallenge ? _challengeRngSeed : 0;

        /// <summary>
        /// Whether attacks deal average damage and Luck changes it steadily. Only challenges can ask for it.
        /// </summary>
        public bool IsBalancedBattle => IsChallenge && _isChallengeBalanced;

        /// <summary>
        /// Whether Good and Bad Morale may strike by chance. Never against other players, whose games would drift apart, nor
        /// in balanced battles, where Morale changes the Initiative instead.
        /// </summary>
        public bool RollsMorale => !isPvPBattle && !IsBalancedBattle;

        /// <summary>
        /// Resets transient Quick Duel / Challenge battle state cleanly when returning to Main Menu
        /// so stale duel armies, battleWon flags, or null heroes never leak into subsequent scenes.
        /// </summary>
        public void ClearBattleLaunchContext()
        {
            battleLaunchMode = BattleLaunchMode.Adventure;
            if (gameMode == GameMode.QuickDuel || gameMode == GameMode.Challenge)
            {
                gameMode = GameMode.Hotseat;
            }

            activeChallengeId = "";
            activeChallengeCurrencySpent = 0;
            activeChallengeCurrencyName = "";
            activeChallengeBudget = 0;

            isReturningFromBattle = false;
            battleWon = false;
            isPvPBattle = false;
            pendingBattleMonsterPosition = new Vector2Int(-1, -1);
            if (pendingBattleEnemyArmy != null) pendingBattleEnemyArmy.Clear();
            ClearPendingSiege();
            ClearPendingBattleRngSeed();

            if (player1Hero == null) player1Hero = new HeroData();
            if (player2Hero == null) player2Hero = new HeroData();
            player1Hero.isDead = false;
            player2Hero.isDead = false;
        }

        [System.NonSerialized] private int _pendingBattleRngSeed = 0;
        [System.NonSerialized] private bool _hasPendingBattleRngSeed = false;

        public bool HasPendingBattleRngSeed => _hasPendingBattleRngSeed;

        public void SetPendingBattleRngSeed(int seed)
        {
            _pendingBattleRngSeed = seed;
            _hasPendingBattleRngSeed = true;
        }

        public bool TryPeekPendingBattleRngSeed(out int seed)
        {
            if (_hasPendingBattleRngSeed)
            {
                seed = _pendingBattleRngSeed;
                return true;
            }

            seed = 0;
            return false;
        }

        public bool TryConsumePendingBattleRngSeed(out int seed)
        {
            if (_hasPendingBattleRngSeed)
            {
                seed = _pendingBattleRngSeed;
                _pendingBattleRngSeed = 0;
                _hasPendingBattleRngSeed = false;
                return true;
            }

            seed = 0;
            return false;
        }

        public void ClearPendingBattleRngSeed()
        {
            _pendingBattleRngSeed = 0;
            _hasPendingBattleRngSeed = false;
        }

        [Header("Hotseat Multiplayer State")]
        public int activePlayerIndex = 1;
        public bool isPvPBattle = false;

        [Header("World Turn Counter")]
        public int currentDay = 1;
        public int currentWeek = 1;
        public int currentMonth = 1;

        public HeroData GetActiveHero()
        {
            return activePlayerIndex == 1 ? player1Hero : player2Hero;
        }

        public PlayerResources GetActiveResources()
        {
            return activePlayerIndex == 1 ? player1Resources : player2Resources;
        }

        public PlayerResources GetResourcesForPlayer(int playerIndex)
        {
            return playerIndex == 2 ? player2Resources : player1Resources;
        }

        public static string GetDefaultHeroName(Faction faction, int playerIndex)
        {
            switch (faction)
            {
                case Faction.Haven:      return playerIndex == 2 ? "Lady Isabel" : "Lord Christian";
                case Faction.Necropolis: return playerIndex == 2 ? "Lord Haart" : "Arch-Lich Sandro";
                case Faction.Inferno:    return playerIndex == 2 ? "Lady Biara" : "Overlord Agrael";
                case Faction.Sylvan:     return playerIndex == 2 ? "Elder Ossir" : "Ranger Findan";
                case Faction.Dungeon:    return playerIndex == 2 ? "Matriarch Shadya" : "Warlock Raelag";
                case Faction.Academy:    return playerIndex == 2 ? "Artificer Havez" : "Archmage Zehir";
                case Faction.Fortress:   return playerIndex == 2 ? "Thane Helmar" : "Runemage Wulfstan";
                default:                 return playerIndex == 2 ? $"{faction} Warlord" : $"{faction} Champion";
            }
        }

        public static string GetDefaultTownName(Faction faction, int playerIndex)
        {
            switch (faction)
            {
                case Faction.Haven:      return playerIndex == 2 ? "Haven Bastion" : "Haven Citadel";
                case Faction.Necropolis: return playerIndex == 2 ? "Necropolis Stronghold" : "Necropolis Citadel";
                case Faction.Inferno:    return playerIndex == 2 ? "Ur-Alag" : "Ur-Hekal";
                case Faction.Sylvan:     return playerIndex == 2 ? "Imral" : "Syris Thalla";
                case Faction.Dungeon:    return playerIndex == 2 ? "Ygg-Chall" : "Konos";
                case Faction.Academy:    return playerIndex == 2 ? "Al-Betyl" : "Al-Safir";
                case Faction.Fortress:   return playerIndex == 2 ? "Grimheim" : "Tor Hrall";
                default:                 return playerIndex == 2 ? $"{faction} Stronghold" : $"{faction} Citadel";
            }
        }

        public static void GetDefaultHeroPrimaryStats(Faction faction, out int atk, out int def, out int sp, out int kn)
        {
            switch (faction)
            {
                case Faction.Haven:      atk = 2; def = 3; sp = 1; kn = 1; break;
                case Faction.Necropolis: atk = 1; def = 2; sp = 3; kn = 2; break;
                case Faction.Inferno:    atk = 3; def = 1; sp = 2; kn = 1; break;
                case Faction.Sylvan:     atk = 2; def = 3; sp = 1; kn = 2; break;
                case Faction.Dungeon:    atk = 2; def = 1; sp = 3; kn = 1; break;
                case Faction.Academy:    atk = 1; def = 1; sp = 2; kn = 3; break;
                case Faction.Fortress:   atk = 1; def = 3; sp = 2; kn = 2; break;
                default:                 atk = 2; def = 2; sp = 1; kn = 1; break;
            }
        }

        public void ResetToNewGame(WorldMapPreset preset, int seed, Faction p1Faction, Faction p2Faction, GameMode mode = GameMode.Hotseat, bool isHard = false)
        {
            WorldMapSizeTier tier = MapPresetToSizeTier(preset);
            ResetToNewGame(tier, selectedMapTemplate, seed, p1Faction, p2Faction, mode, isHard, customBlueprint: null);
            selectedMapPreset = preset;
        }

        public void ResetToNewGame(
            WorldMapSizeTier sizeTier,
            WorldMapTemplateType template,
            int seed,
            Faction p1Faction,
            Faction p2Faction,
            GameMode mode = GameMode.Hotseat,
            bool isHard = false,
            WorldMapBlueprint customBlueprint = null)
        {
            gameMode = mode;
            battleLaunchMode = BattleLaunchMode.Adventure;
            activeChallengeId = "";
            activeChallengeCurrencySpent = 0;
            activeChallengeCurrencyName = "";
            activeChallengeBudget = 0;
            openChallengesOnMainMenuReturn = false;
            selectedMapSizeTier = sizeTier;
            selectedMapSize = (customBlueprint != null && customBlueprint.width > 0) ? customBlueprint.width : (int)sizeTier;
            selectedMapPreset = SizeTierToLegacyPreset(sizeTier);
            selectedMapTemplate = customBlueprint != null ? customBlueprint.templateType : template;
            customSeed = customBlueprint != null ? customBlueprint.seed : seed;
            isGameLoadedFromSave = false;
            loadedSaveData = null;
            p1ExploredFog = "";
            p2ExploredFog = "";
            player1Faction = p1Faction;
            player2Faction = p2Faction;

            currentDay = 1;
            currentWeek = 1;
            currentMonth = 1;
            activePlayerIndex = 1;
            isPvPBattle = false;
            isReturningFromBattle = false;
            battleWon = false;
            ClearPendingSiege();
            ClearPendingBattleRngSeed();

            int startingGold = isHard ? 1000 : 2500;
            int startingRes = isHard ? 10 : 20;

            player1Resources = new PlayerResources { gold = startingGold, wood = startingRes, ore = startingRes, gems = isHard ? 2 : 5 };
            player2Resources = new PlayerResources { gold = startingGold, wood = startingRes, ore = startingRes, gems = isHard ? 2 : 5 };

            // Rebuild heroes, starter armies, and clear stale towns/mines/fog for the newly chosen P1 & P2 factions
            ResetSavedState();
            pendingCustomBlueprint = customBlueprint;
            _hasInitializedArmiesOnce = true;
        }

        public static WorldMapSizeTier MapPresetToSizeTier(WorldMapPreset preset)
        {
            switch (preset)
            {
                case WorldMapPreset.Small: return WorldMapSizeTier.Tiny;
                case WorldMapPreset.Large: return WorldMapSizeTier.Medium;
                default: return WorldMapSizeTier.Small;
            }
        }

        public static WorldMapPreset SizeTierToLegacyPreset(WorldMapSizeTier tier)
        {
            switch (tier)
            {
                case WorldMapSizeTier.Tiny: return WorldMapPreset.Small;
                case WorldMapSizeTier.Small: return WorldMapPreset.Medium;
                default: return WorldMapPreset.Large;
            }
        }

        public int GetPlayerGold(int playerIndex)
        {
            var res = (playerIndex == 1) ? player1Resources : player2Resources;
            return res != null ? res.gold : 0;
        }

        public void ResetSavedState()
        {
            savedMines.Clear();
            savedDwellings.Clear();
            worldTowns.Clear();
            collectedChests.Clear();
            collectedPickables.Clear();
            collectedArtifacts.Clear();
            visitedLandmarks.Clear();
            defeatedMonsters.Clear();
            cachedMapBlueprint = null;
            pendingCustomBlueprint = null;
            InvalidateDeltaCaches();
            p1ExploredFog = "";
            p2ExploredFog = "";
            pendingBattleEnemyArmy.Clear();
            ClearPendingSiege();
            ClearPendingBattleRngSeed();

            Faction p1Faction = player1Faction;
            Faction p2Faction = player2Faction;

            // Setup faction-accurate, uniquely named Heroes with HoMM V class stat biases
            GetDefaultHeroPrimaryStats(p1Faction, out int p1Atk, out int p1Def, out int p1Sp, out int p1Kn);
            GetDefaultHeroPrimaryStats(p2Faction, out int p2Atk, out int p2Def, out int p2Sp, out int p2Kn);

            player1Hero = new HeroData
            {
                heroName = GetDefaultHeroName(p1Faction, 1),
                faction = p1Faction,
                nativeTownId = "town_p1",
                level = 1,
                currentXP = 0,
                attack = p1Atk,
                defense = p1Def,
                spellPower = p1Sp,
                knowledge = p1Kn,
                currentMovementPoints = 24f,
                maxMovementPoints = 24f,
                worldPosition = new Vector2Int(-1, -1)
            };

            player2Hero = new HeroData
            {
                heroName = GetDefaultHeroName(p2Faction, 2),
                faction = p2Faction,
                nativeTownId = "town_p2",
                level = 1,
                currentXP = 0,
                attack = p2Atk,
                defense = p2Def,
                spellPower = p2Sp,
                knowledge = p2Kn,
                currentMovementPoints = 24f,
                maxMovementPoints = 24f,
                worldPosition = new Vector2Int(-1, -1)
            };

            EquipDefaultStarterArtifacts();
            PopulateStarterArmy(player1Hero, p1Faction);
            PopulateStarterArmy(player2Hero, p2Faction);
            GrantDefaultStarterSpells(player1Hero);
            GrantDefaultStarterSpells(player2Hero);
        }

        private static void GrantDefaultStarterSpells(HeroData hero)
        {
            if (hero == null) return;
            HommClone.Spells.Spell starter = HommClone.Spells.SpellCatalog.ResolveByName("Ice Bolt");
            if (starter != null)
            {
                hero.TeachSpell(starter);
            }
        }

        private void EquipDefaultStarterArtifacts()
        {
            if (player1Hero != null && player1Hero.backpack.Count == 0 && player1Hero.equippedArtifacts.Count == 0)
            {
                player1Hero.EquipArtifact(HommClone.Artifacts.ArtifactCatalog.GetArtifactById("sword_might"));
                player1Hero.EquipArtifact(HommClone.Artifacts.ArtifactCatalog.GetArtifactById("shield_dead"));
                player1Hero.EquipArtifact(HommClone.Artifacts.ArtifactCatalog.GetArtifactById("lion_helm"));
                player1Hero.backpack.Add(HommClone.Artifacts.ArtifactCatalog.GetArtifactById("boots_speed"));
                player1Hero.backpack.Add(HommClone.Artifacts.ArtifactCatalog.GetArtifactById("lion_blade"));
                player1Hero.backpack.Add(HommClone.Artifacts.ArtifactCatalog.GetArtifactById("lion_armor"));
            }

            if (player2Hero != null && player2Hero.backpack.Count == 0 && player2Hero.equippedArtifacts.Count == 0)
            {
                player2Hero.EquipArtifact(HommClone.Artifacts.ArtifactCatalog.GetArtifactById("staff_magius"));
                player2Hero.EquipArtifact(HommClone.Artifacts.ArtifactCatalog.GetArtifactById("crown_knowledge"));
                player2Hero.EquipArtifact(HommClone.Artifacts.ArtifactCatalog.GetArtifactById("amulet_life"));
            }
        }

        public void PopulateStarterArmy(HeroData hero, Faction faction)
        {
            if (hero == null) return;
            if (hero.army == null) hero.army = new List<ArmySlot>();

            var creatures = SaveSystem.GetAllCreatures();
            if (creatures == null || creatures.Count == 0)
            {
                creatures = new List<CreatureData>(Resources.LoadAll<CreatureData>(""));
                if (creatures.Count == 0)
                {
                    creatures.AddRange(Resources.FindObjectsOfTypeAll<CreatureData>());
                }
            }

            // Prefer Base (UpgradeRank == 0) faction creatures sorted by tier using canonical rank lookup
            var factionCreatures = creatures.FindAll(c => c != null && c.FactionType == faction);
            factionCreatures.Sort((a, b) =>
            {
                int tierCmp = a.Tier.CompareTo(b.Tier);
                if (tierCmp != 0) return tierCmp;
                int rankCmp = ProceduralCreatureVisualBuilder.GetEffectiveUpgradeRank(a)
                    .CompareTo(ProceduralCreatureVisualBuilder.GetEffectiveUpgradeRank(b));
                if (rankCmp != 0) return rankCmp;
                return string.Compare(a.CreatureName, b.CreatureName, System.StringComparison.OrdinalIgnoreCase);
            });

            hero.army.Clear();

            CreatureData t1 = factionCreatures.FirstOrDefault(c => c.Tier == 1 && ProceduralCreatureVisualBuilder.GetEffectiveUpgradeRank(c) == 0);
            if (t1 == null) t1 = factionCreatures.FirstOrDefault(c => c.Tier == 1);
            if (t1 == null && factionCreatures.Count > 0) t1 = factionCreatures[0];

            CreatureData t2 = factionCreatures.FirstOrDefault(c => c.Tier == 2 && c != t1 && ProceduralCreatureVisualBuilder.GetEffectiveUpgradeRank(c) == 0);
            if (t2 == null) t2 = factionCreatures.FirstOrDefault(c => c.Tier == 2 && c != t1);
            if (t2 == null) t2 = factionCreatures.FirstOrDefault(c => c != t1);

            if (t1 == null && creatures.Count > 0)
            {
                string keyword = faction == Faction.Necropolis ? "skeleton" : "peasant";
                t1 = creatures.FirstOrDefault(c => c != null && c.CreatureName.ToLowerInvariant().Contains(keyword));
                if (t1 == null) t1 = creatures[0];
            }

            if (t1 != null) hero.army.Add(new ArmySlot(t1, 20));
            if (t2 != null) hero.army.Add(new ArmySlot(t2, 10));
        }

        [System.Serializable]
        public class SavedMineData
        {
            public Vector2Int gridPosition;
            public int ownerPlayerIndex;
        }

        [System.Serializable]
        public class SavedDwellingData
        {
            public Vector2Int gridPosition;
            public int availableCount;
        }

        public List<SavedMineData> savedMines = new List<SavedMineData>();
        public List<SavedDwellingData> savedDwellings = new List<SavedDwellingData>();
        public string p1ExploredFog = "";
        public string p2ExploredFog = "";
        public List<HommClone.Towns.TownData> worldTowns = new List<HommClone.Towns.TownData>();
        public List<Vector2Int> collectedChests = new List<Vector2Int>();
        public List<Vector2Int> collectedPickables = new List<Vector2Int>();
        public List<Vector2Int> collectedArtifacts = new List<Vector2Int>();
        public List<string> visitedLandmarks = new List<string>();
        public List<Vector2Int> defeatedMonsters = new List<Vector2Int>();

        // O(1) runtime lookup caches synchronized with the serialized Lists above
        [System.NonSerialized] private HashSet<Vector2Int> _collectedChestsSet;
        [System.NonSerialized] private HashSet<Vector2Int> _collectedPickablesSet;
        [System.NonSerialized] private HashSet<Vector2Int> _collectedArtifactsSet;
        [System.NonSerialized] private HashSet<string> _visitedLandmarksSet;
        [System.NonSerialized] private HashSet<Vector2Int> _defeatedMonstersSet;
        [System.NonSerialized] private Dictionary<Vector2Int, int> _savedMineOwnersMap;
        [System.NonSerialized] private Dictionary<Vector2Int, int> _savedDwellingCountsMap;

        public void InvalidateDeltaCaches()
        {
            _collectedChestsSet = null;
            _collectedPickablesSet = null;
            _collectedArtifactsSet = null;
            _visitedLandmarksSet = null;
            _defeatedMonstersSet = null;
            _savedMineOwnersMap = null;
            _savedDwellingCountsMap = null;
        }

        private HashSet<string> EnsureLandmarksSet()
        {
            if (visitedLandmarks == null) visitedLandmarks = new List<string>();
            if (_visitedLandmarksSet == null || _visitedLandmarksSet.Count != visitedLandmarks.Count)
            {
                _visitedLandmarksSet = new HashSet<string>(visitedLandmarks);
            }
            return _visitedLandmarksSet;
        }

        public void MarkLandmarkVisited(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (EnsureLandmarksSet().Add(key))
            {
                visitedLandmarks.Add(key);
            }
        }

        public bool IsLandmarkVisited(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            return EnsureLandmarksSet().Contains(key);
        }

        private HashSet<Vector2Int> EnsureArtifactsSet()
        {
            if (collectedArtifacts == null) collectedArtifacts = new List<Vector2Int>();
            if (_collectedArtifactsSet == null || _collectedArtifactsSet.Count != collectedArtifacts.Count)
            {
                _collectedArtifactsSet = new HashSet<Vector2Int>(collectedArtifacts);
            }
            return _collectedArtifactsSet;
        }

        public void MarkArtifactCollected(Vector2Int pos)
        {
            if (EnsureArtifactsSet().Add(pos))
            {
                collectedArtifacts.Add(pos);
            }
        }

        public bool IsArtifactCollected(Vector2Int pos)
        {
            return EnsureArtifactsSet().Contains(pos);
        }

        private HashSet<Vector2Int> EnsureChestsSet()
        {
            if (collectedChests == null) collectedChests = new List<Vector2Int>();
            if (_collectedChestsSet == null || _collectedChestsSet.Count != collectedChests.Count)
            {
                _collectedChestsSet = new HashSet<Vector2Int>(collectedChests);
            }
            return _collectedChestsSet;
        }

        private HashSet<Vector2Int> EnsurePickablesSet()
        {
            if (collectedPickables == null) collectedPickables = new List<Vector2Int>();
            if (_collectedPickablesSet == null || _collectedPickablesSet.Count != collectedPickables.Count)
            {
                _collectedPickablesSet = new HashSet<Vector2Int>(collectedPickables);
            }
            return _collectedPickablesSet;
        }

        private HashSet<Vector2Int> EnsureMonstersSet()
        {
            if (defeatedMonsters == null) defeatedMonsters = new List<Vector2Int>();
            if (_defeatedMonstersSet == null || _defeatedMonstersSet.Count != defeatedMonsters.Count)
            {
                _defeatedMonstersSet = new HashSet<Vector2Int>(defeatedMonsters);
            }
            return _defeatedMonstersSet;
        }

        private Dictionary<Vector2Int, int> EnsureMineOwnersMap()
        {
            if (savedMines == null) savedMines = new List<SavedMineData>();
            if (_savedMineOwnersMap == null || _savedMineOwnersMap.Count != savedMines.Count)
            {
                _savedMineOwnersMap = new Dictionary<Vector2Int, int>(savedMines.Count);
                for (int i = 0; i < savedMines.Count; i++)
                {
                    if (savedMines[i] != null) _savedMineOwnersMap[savedMines[i].gridPosition] = savedMines[i].ownerPlayerIndex;
                }
            }
            return _savedMineOwnersMap;
        }

        private Dictionary<Vector2Int, int> EnsureDwellingCountsMap()
        {
            if (savedDwellings == null) savedDwellings = new List<SavedDwellingData>();
            if (_savedDwellingCountsMap == null || _savedDwellingCountsMap.Count != savedDwellings.Count)
            {
                _savedDwellingCountsMap = new Dictionary<Vector2Int, int>(savedDwellings.Count);
                for (int i = 0; i < savedDwellings.Count; i++)
                {
                    if (savedDwellings[i] != null) _savedDwellingCountsMap[savedDwellings[i].gridPosition] = savedDwellings[i].availableCount;
                }
            }
            return _savedDwellingCountsMap;
        }

        public void MarkChestCollected(Vector2Int pos)
        {
            if (EnsureChestsSet().Add(pos))
            {
                collectedChests.Add(pos);
            }
        }

        public bool IsChestCollected(Vector2Int pos)
        {
            return EnsureChestsSet().Contains(pos);
        }

        public void MarkPickableCollected(Vector2Int pos)
        {
            if (EnsurePickablesSet().Add(pos))
            {
                collectedPickables.Add(pos);
            }
        }

        public bool IsPickableCollected(Vector2Int pos)
        {
            return EnsurePickablesSet().Contains(pos);
        }

        public void MarkMonsterDefeated(Vector2Int pos)
        {
            if (EnsureMonstersSet().Add(pos))
            {
                defeatedMonsters.Add(pos);
            }
        }

        public bool IsMonsterDefeated(Vector2Int pos)
        {
            return EnsureMonstersSet().Contains(pos);
        }

        public HommClone.Towns.TownData GetTownById(string id)
        {
            if (string.IsNullOrEmpty(id) || worldTowns == null) return null;
            return worldTowns.Find(t => t.townId == id);
        }

        public HommClone.Towns.TownData GetTownAtPosition(Vector2Int pos)
        {
            if (worldTowns == null) return null;
            return worldTowns.Find(t => t.gridPosition == pos);
        }

        public void InitializeDefaultTowns()
        {
            if (worldTowns == null) worldTowns = new List<HommClone.Towns.TownData>();
            if (worldTowns.Count == 0)
            {
                var town1 = new HommClone.Towns.TownData("town_p1", GetDefaultTownName(player1Faction, 1), player1Faction, 1, new Vector2Int(5, 5));
                var town2 = new HommClone.Towns.TownData("town_p2", GetDefaultTownName(player2Faction, 2), player2Faction, 2, new Vector2Int(15, 15));
                worldTowns.Add(town1);
                worldTowns.Add(town2);
                Debug.Log($"[GameDataManager] Initialized default towns: {town1.townName} (P1) & {town2.townName} (P2)");
            }
        }

        public void SaveMineOwner(Vector2Int pos, int ownerIndex)
        {
            var map = EnsureMineOwnersMap();
            map[pos] = ownerIndex;

            var existing = savedMines.Find(m => m != null && m.gridPosition == pos);
            if (existing != null)
            {
                existing.ownerPlayerIndex = ownerIndex;
            }
            else
            {
                savedMines.Add(new SavedMineData { gridPosition = pos, ownerPlayerIndex = ownerIndex });
            }
        }

        public int GetSavedMineOwner(Vector2Int pos, int defaultOwner = 0)
        {
            var map = EnsureMineOwnersMap();
            return map.TryGetValue(pos, out int owner) ? owner : defaultOwner;
        }

        public void SaveDwellingCount(Vector2Int pos, int count)
        {
            int safeCount = Mathf.Max(0, count);
            var map = EnsureDwellingCountsMap();
            map[pos] = safeCount;

            var existing = savedDwellings.Find(d => d != null && d.gridPosition == pos);
            if (existing != null)
            {
                existing.availableCount = safeCount;
            }
            else
            {
                savedDwellings.Add(new SavedDwellingData { gridPosition = pos, availableCount = safeCount });
            }
        }

        public bool TryGetSavedDwellingCount(Vector2Int pos, out int count)
        {
            return EnsureDwellingCountsMap().TryGetValue(pos, out count);
        }

        public void ProcessDailyIncome()
        {
            var mineSources = new List<MineIncomeSource>();
            var reg = WorldEntityRegistry.Instance;
            if (reg != null)
            {
                reg.EnsureSceneSyncedOnce();
                var mines = reg.Mines;
                for (int i = 0; i < mines.Count; i++)
                {
                    var mine = mines[i];
                    if (mine == null) continue;
                    int owner = GetSavedMineOwner(mine.GridPosition, mine.OwnerPlayerIndex);
                    if (owner <= 0) continue;

                    TurnResourceKind kind;
                    switch (mine.Type)
                    {
                        case ResourceType.Gold: kind = TurnResourceKind.Gold; break;
                        case ResourceType.Wood: kind = TurnResourceKind.Wood; break;
                        case ResourceType.Ore: kind = TurnResourceKind.Ore; break;
                        case ResourceType.Gems: kind = TurnResourceKind.Gems; break;
                        default: continue;
                    }

                    mineSources.Add(new MineIncomeSource(owner, kind, mine.Income));
                }
            }
            else
            {
                WorldMine[] mines = FindObjectsByType<WorldMine>(FindObjectsSortMode.None);
                foreach (var mine in mines)
                {
                    if (mine == null) continue;
                    int owner = GetSavedMineOwner(mine.GridPosition, mine.OwnerPlayerIndex);
                    if (owner <= 0) continue;

                    TurnResourceKind kind;
                    switch (mine.Type)
                    {
                        case ResourceType.Gold: kind = TurnResourceKind.Gold; break;
                        case ResourceType.Wood: kind = TurnResourceKind.Wood; break;
                        case ResourceType.Ore: kind = TurnResourceKind.Ore; break;
                        case ResourceType.Gems: kind = TurnResourceKind.Gems; break;
                        default: continue;
                    }

                    mineSources.Add(new MineIncomeSource(owner, kind, mine.Income));
                }
            }

            var townSources = new List<TownIncomeSource>();
            if (worldTowns != null)
            {
                foreach (var town in worldTowns)
                {
                    if (town == null || town.ownerPlayerIndex <= 0) continue;
                    townSources.Add(new TownIncomeSource(town.ownerPlayerIndex, town.GetDailyIncome()));
                }
            }

            TurnEconomyRules.CalculateDailyIncome(mineSources, townSources, out ResourceAmounts p1Income, out ResourceAmounts p2Income);

            ApplyIncomeDelta(player1Resources, p1Income, 1);
            ApplyIncomeDelta(player2Resources, p2Income, 2);
        }

        private static void ApplyIncomeDelta(PlayerResources targetRes, ResourceAmounts delta, int playerIndex)
        {
            if (targetRes == null) return;
            if (delta.Gold == 0 && delta.Wood == 0 && delta.Ore == 0 && delta.Gems == 0) return;

            targetRes.gold += delta.Gold;
            targetRes.wood += delta.Wood;
            targetRes.ore += delta.Ore;
            targetRes.gems += delta.Gems;
            Debug.Log($"[GameDataManager] Daily Income: Player {playerIndex} received +{delta.Gold} Gold, +{delta.Wood} Wood, +{delta.Ore} Ore, +{delta.Gems} Gems.");
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            InitializeStarterArmies();
            InitializeDefaultTowns();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public static GameDataManager GetOrCreateInstance()
        {
            if (Instance == null)
            {
                var existing = FindFirstObjectByType<GameDataManager>();
                if (existing != null)
                {
                    Instance = existing;
                }
                else
                {
                    GameObject obj = new GameObject("GameDataManager");
                    Instance = obj.AddComponent<GameDataManager>();
                }
            }
            if (Instance != null)
            {
                Instance.InitializeStarterArmies();
                Instance.InitializeDefaultTowns();
            }
            return Instance;
        }

        [SerializeField] private bool _hasInitializedArmiesOnce = false;

        [ContextMenu("Reset Starter Army (300 Peasants & 100 Archers)")]
        public void ForceResetStarterArmy()
        {
            _hasInitializedArmiesOnce = false;
            if (player1Hero.army == null) player1Hero.army = new List<ArmySlot>();
            player1Hero.army.Clear();
            InitializeStarterArmies();
            Debug.Log("[GameDataManager] Player 1 Army forced reset to 300 Peasants & 100 Archers!");
        }

        public void InitializeStarterArmies(List<CreatureData> availableCreatures = null)
        {
            if (IsChallenge)
            {
                if (player1Hero == null) player1Hero = new HeroData();
                if (player1Hero.army == null) player1Hero.army = new List<ArmySlot>();
                return;
            }

            if (player1Hero == null) player1Hero = new HeroData();
            if (player2Hero == null) player2Hero = new HeroData();

            if (player1Hero.army == null) player1Hero.army = new List<ArmySlot>();
            if (player2Hero.army == null) player2Hero.army = new List<ArmySlot>();

            if (_hasInitializedArmiesOnce) return;
            _hasInitializedArmiesOnce = true;

            player1Hero.heroName = GetDefaultHeroName(player1Faction, 1);
            player1Hero.faction = player1Faction;
            player1Hero.nativeTownId = "town_p1";

            player2Hero.heroName = GetDefaultHeroName(player2Faction, 2);
            player2Hero.faction = player2Faction;
            player2Hero.nativeTownId = "town_p2";

            if (player1Hero.unlockedAdventureSkills == null) player1Hero.unlockedAdventureSkills = new List<string>();
            if (player2Hero.unlockedAdventureSkills == null) player2Hero.unlockedAdventureSkills = new List<string>();

            if (player1Hero.equippedArtifacts == null) player1Hero.equippedArtifacts = new List<HommClone.Artifacts.ArtifactData>();
            if (player1Hero.backpack == null) player1Hero.backpack = new List<HommClone.Artifacts.ArtifactData>();
            if (player2Hero.equippedArtifacts == null) player2Hero.equippedArtifacts = new List<HommClone.Artifacts.ArtifactData>();
            if (player2Hero.backpack == null) player2Hero.backpack = new List<HommClone.Artifacts.ArtifactData>();

            // Give starter artifacts for testing equipment and set bonuses
            EquipDefaultStarterArtifacts();

            if (player1Hero.army.Count == 0)
            {
                PopulateStarterArmy(player1Hero, player1Faction);
            }

            if (player2Hero.army.Count == 0)
            {
                PopulateStarterArmy(player2Hero, player2Faction);
            }

            if (player1Hero.knownSpells == null) player1Hero.knownSpells = new List<HommClone.Spells.Spell>();
            if (player2Hero.knownSpells == null) player2Hero.knownSpells = new List<HommClone.Spells.Spell>();
            if (player1Hero.knownSpells.Count == 0) GrantDefaultStarterSpells(player1Hero);
            if (player2Hero.knownSpells.Count == 0) GrantDefaultStarterSpells(player2Hero);
        }

        public void ProcessDaySkip()
        {
            CalendarState nextCalendar = TurnEconomyRules.AdvanceCalendar(currentDay);
            currentDay = nextCalendar.Day;
            currentWeek = nextCalendar.Week;
            currentMonth = nextCalendar.Month;

            // Award daily production from all owned mines and towns for all players
            ProcessDailyIncome();

            // Reset town daily construction limit and process weekly growth
            if (worldTowns != null)
            {
                foreach (var town in worldTowns)
                {
                    if (town == null) continue;
                    town.ProcessDailyTurn();
                    // Day 1 of new week (e.g. Day 8, Day 15, Day 22)
                    if (nextCalendar.IsNewWeek)
                    {
                        town.ProcessWeeklyGrowth();
                    }
                }
            }

            // Reset Hero Movement Points for all heroes on Day Skip!
            ResetHeroMovement(player1Hero);
            ResetHeroMovement(player2Hero);

            // Update Resource Bar UI
            var resUI = FindFirstObjectByType<UI.ResourceBarUI>();
            if (resUI != null) resUI.UpdateUI();
        }

        public void ResetHeroMovement(HeroData hero)
        {
            if (hero != null)
            {
                hero.currentMovementPoints = hero.GetEffectiveMaxMovementPoints();
            }
        }
    }
}
