using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using HommClone.Artifacts;
using HommClone.Creatures;
using HommClone.Heroes;
using HommClone.Spells;
using HommClone.World;

namespace HommClone.Challenges
{
    /// <summary>
    /// Loads all *.json Challenge definitions from StreamingAssets/Challenges and resolves
    /// creatureId, spellId, artifactId, and perkId case-insensitively against project catalogs.
    /// Also encapsulates Challenge draft state including the Perk-to-Skill Rank rule.
    /// </summary>
    public static class ChallengeCatalogLoader
    {
        public const string ChallengesSubfolder = "Challenges";

        private static Dictionary<string, CreatureData> _creatureExactMap;
        private static Dictionary<string, CreatureData> _creatureCompactMap;

        public static string ChallengesDirectory => Path.Combine(Application.streamingAssetsPath, ChallengesSubfolder);

        public static void InvalidateCatalogCaches()
        {
            _creatureExactMap = null;
            _creatureCompactMap = null;
        }

        public static List<ChallengeDefinition> LoadAllChallenges(string overrideDirectory = null)
        {
            var results = new List<ChallengeDefinition>();
            string dir = string.IsNullOrEmpty(overrideDirectory) ? ChallengesDirectory : overrideDirectory;

            if (!Directory.Exists(dir))
            {
                Debug.LogWarning($"[ChallengeCatalogLoader] Challenges folder not found at '{dir}'.");
                return results;
            }

            string[] files;
            try
            {
                files = Directory.GetFiles(dir, "*.json", SearchOption.TopDirectoryOnly);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ChallengeCatalogLoader] Failed to scan Challenges directory '{dir}': {ex.Message}");
                return results;
            }

            for (int i = 0; i < files.Length; i++)
            {
                string filePath = files[i];
                try
                {
                    string json = File.ReadAllText(filePath);
                    if (string.IsNullOrWhiteSpace(json)) continue;

                    ChallengeDefinition def = JsonUtility.FromJson<ChallengeDefinition>(json);
                    if (def == null)
                    {
                        Debug.LogWarning($"[ChallengeCatalogLoader] Could not parse challenge JSON '{filePath}'.");
                        continue;
                    }

                    def.sourceFileName = Path.GetFileName(filePath);
                    if (string.IsNullOrWhiteSpace(def.id))
                    {
                        def.id = Path.GetFileNameWithoutExtension(filePath);
                    }
                    if (string.IsNullOrWhiteSpace(def.title))
                    {
                        def.title = def.id;
                    }
                    if (string.IsNullOrWhiteSpace(def.currencyName))
                    {
                        def.currencyName = "Gold";
                    }
                    if (string.IsNullOrWhiteSpace(def.playerHeroName))
                    {
                        def.playerHeroName = "Challenger";
                    }
                    if (def.budget < 0) def.budget = 0;
                    if (def.enemyArmy == null) def.enemyArmy = new List<ChallengeEnemyStackEntry>();
                    if (def.troopShop == null) def.troopShop = new List<ChallengeTroopShopEntry>();
                    if (def.spellShop == null) def.spellShop = new List<ChallengeSpellShopEntry>();
                    if (def.artifactShop == null) def.artifactShop = new List<ChallengeArtifactShopEntry>();
                    if (def.skillShop == null) def.skillShop = new List<ChallengeSkillShopEntry>();
                    if (def.perkShop == null) def.perkShop = new List<ChallengePerkShopEntry>();

                    results.Add(def);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[ChallengeCatalogLoader] Skipping invalid challenge file '{filePath}': {ex.Message}");
                }
            }

            return results;
        }

        public static string NormalizeCompactKey(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            char[] buf = new char[raw.Length];
            int len = 0;
            for (int i = 0; i < raw.Length; i++)
            {
                char ch = raw[i];
                if (char.IsLetterOrDigit(ch))
                {
                    buf[len++] = char.ToLowerInvariant(ch);
                }
            }
            return len > 0 ? new string(buf, 0, len) : "";
        }

        private static void EnsureCreatureLookup()
        {
            if (_creatureExactMap != null && _creatureExactMap.Count > 0) return;

            _creatureExactMap = new Dictionary<string, CreatureData>(StringComparer.OrdinalIgnoreCase);
            _creatureCompactMap = new Dictionary<string, CreatureData>(StringComparer.OrdinalIgnoreCase);

            var all = SaveSystem.GetAllCreatures();
            if (all == null || all.Count == 0)
            {
                all = new List<CreatureData>(Resources.LoadAll<CreatureData>(""));
            }

            for (int i = 0; i < all.Count; i++)
            {
                CreatureData c = all[i];
                if (c == null) continue;

                RegisterCreatureKey(c.CreatureName, c);
                RegisterCreatureKey(c.name, c);
            }
        }

        private static void RegisterCreatureKey(string rawKey, CreatureData creature)
        {
            if (string.IsNullOrWhiteSpace(rawKey) || creature == null) return;
            string trimmed = rawKey.Trim();
            if (!_creatureExactMap.ContainsKey(trimmed))
            {
                _creatureExactMap[trimmed] = creature;
            }
            string compact = NormalizeCompactKey(trimmed);
            if (!string.IsNullOrEmpty(compact) && !_creatureCompactMap.ContainsKey(compact))
            {
                _creatureCompactMap[compact] = creature;
            }
        }

        public static CreatureData ResolveCreature(string creatureId, bool logWarningIfMissing = true)
        {
            if (string.IsNullOrWhiteSpace(creatureId)) return null;
            EnsureCreatureLookup();

            string trimmed = creatureId.Trim();
            if (_creatureExactMap.TryGetValue(trimmed, out CreatureData exact) && exact != null)
            {
                return exact;
            }

            string compact = NormalizeCompactKey(trimmed);
            if (!string.IsNullOrEmpty(compact) && _creatureCompactMap.TryGetValue(compact, out CreatureData byCompact) && byCompact != null)
            {
                return byCompact;
            }

            if (logWarningIfMissing)
            {
                Debug.LogWarning($"[ChallengeCatalogLoader] Creature ID '{creatureId}' was not found in Resources/Creatures.");
            }
            return null;
        }

        public static Spell ResolveSpell(string spellId, bool logWarningIfMissing = true)
        {
            if (string.IsNullOrWhiteSpace(spellId)) return null;
            Spell resolved = SpellCatalog.ResolveByName(spellId.Trim());
            if (resolved == null && logWarningIfMissing)
            {
                Debug.LogWarning($"[ChallengeCatalogLoader] Spell ID '{spellId}' was not found in SpellCatalog.");
            }
            return resolved;
        }

        public static ArtifactData ResolveArtifact(string artifactId, bool logWarningIfMissing = true)
        {
            if (string.IsNullOrWhiteSpace(artifactId)) return null;
            string trimmed = artifactId.Trim();
            string compact = NormalizeCompactKey(trimmed);

            List<ArtifactData> all = ArtifactCatalog.GetAllArtifacts();
            if (all != null)
            {
                for (int i = 0; i < all.Count; i++)
                {
                    ArtifactData a = all[i];
                    if (a == null) continue;
                    if (string.Equals(a.id, trimmed, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a.name, trimmed, StringComparison.OrdinalIgnoreCase) ||
                        (!string.IsNullOrEmpty(compact) &&
                         (string.Equals(NormalizeCompactKey(a.id), compact, StringComparison.OrdinalIgnoreCase) ||
                          string.Equals(NormalizeCompactKey(a.name), compact, StringComparison.OrdinalIgnoreCase))))
                    {
                        return a;
                    }
                }
            }

            if (logWarningIfMissing)
            {
                Debug.LogWarning($"[ChallengeCatalogLoader] Artifact ID '{artifactId}' was not found in ArtifactCatalog.");
            }
            return null;
        }

        public static HeroPerk ResolvePerk(string perkId, bool logWarningIfMissing = true)
        {
            if (string.IsNullOrWhiteSpace(perkId)) return null;
            string trimmed = perkId.Trim();
            string compact = NormalizeCompactKey(trimmed);

            List<HeroPerk> all = HeroPerkDatabase.GetAllPerks();
            if (all != null)
            {
                for (int i = 0; i < all.Count; i++)
                {
                    HeroPerk p = all[i];
                    if (p == null) continue;
                    if (string.Equals(p.PerkId, trimmed, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(p.PerkName, trimmed, StringComparison.OrdinalIgnoreCase) ||
                        (!string.IsNullOrEmpty(compact) &&
                         (string.Equals(NormalizeCompactKey(p.PerkId), compact, StringComparison.OrdinalIgnoreCase) ||
                          string.Equals(NormalizeCompactKey(p.PerkName), compact, StringComparison.OrdinalIgnoreCase))))
                    {
                        return p;
                    }
                }
            }

            if (logWarningIfMissing)
            {
                Debug.LogWarning($"[ChallengeCatalogLoader] Perk ID '{perkId}' was not found in HeroPerkDatabase.");
            }
            return null;
        }

        /// <summary>
        /// Reads a skill rank for sale. Fails, with a warning, on an unknown skill or rank.
        /// </summary>
        public static bool TryResolveSkill(ChallengeSkillShopEntry entry, out SecondarySkillType skill, out SkillRank rank, bool logWarningIfMissing = true)
        {
            skill = default;
            rank = default;
            if (entry == null) return false;
            if (Enum.TryParse(NormalizeCompactKey(entry.skill), true, out skill) && Enum.IsDefined(typeof(SecondarySkillType), skill)
                && SecondarySkillSlot.IsSelectableSkill(skill)
                && Enum.TryParse(NormalizeCompactKey(entry.rank), true, out rank) && Enum.IsDefined(typeof(SkillRank), rank))
            {
                return true;
            }

            if (logWarningIfMissing) Debug.LogWarning($"[ChallengeCatalogLoader] Unknown skill '{entry.skill}' or rank '{entry.rank}' in a skillShop.");
            return false;
        }

        public static Faction ResolveFaction(string factionName, Faction fallback = Faction.Haven)
        {
            if (string.IsNullOrWhiteSpace(factionName)) return fallback;
            if (Enum.TryParse<Faction>(factionName.Trim(), ignoreCase: true, out Faction parsed))
            {
                return parsed;
            }
            return fallback;
        }
    }

    /// <summary>
    /// Tracks a player's active selections in the Challenge Draft Screen and enforces budget limits
    /// plus the Perk-to-Skill Rank rule (buying a perk grants +1 parent primary skill rank capped at Expert;
    /// refunding decrements it cleanly). Skill ranks for sale add to those.
    /// </summary>
    public class ChallengeDraftState
    {
        public ChallengeDefinition Definition { get; }

        private readonly int[] _troopCounts;
        private readonly bool[] _boughtSpells;
        private readonly bool[] _boughtArtifacts;
        private readonly bool[] _boughtSkills;
        private readonly bool[] _boughtPerks;
        private readonly Dictionary<SecondarySkillType, int> _rawSkillRanks = new Dictionary<SecondarySkillType, int>();

        public int Budget => Definition != null ? Mathf.Max(0, Definition.budget) : 0;
        public int CurrencySpent { get; private set; }
        public int RemainingCurrency => Mathf.Max(0, Budget - CurrencySpent);

        public ChallengeDraftState(ChallengeDefinition definition)
        {
            Definition = definition ?? new ChallengeDefinition();
            _troopCounts = new int[Definition.troopShop != null ? Definition.troopShop.Count : 0];
            _boughtSpells = new bool[Definition.spellShop != null ? Definition.spellShop.Count : 0];
            _boughtArtifacts = new bool[Definition.artifactShop != null ? Definition.artifactShop.Count : 0];
            _boughtSkills = new bool[Definition.skillShop != null ? Definition.skillShop.Count : 0];
            _boughtPerks = new bool[Definition.perkShop != null ? Definition.perkShop.Count : 0];
            CurrencySpent = 0;
        }

        public int GetTroopCount(int index)
        {
            return (index >= 0 && index < _troopCounts.Length) ? _troopCounts[index] : 0;
        }

        public int GetTotalTroopUnits()
        {
            int total = 0;
            for (int i = 0; i < _troopCounts.Length; i++) total += _troopCounts[i];
            return total;
        }

        public int GetDistinctTroopStackCount()
        {
            int count = 0;
            for (int i = 0; i < _troopCounts.Length; i++)
            {
                if (_troopCounts[i] > 0) count++;
            }
            return count;
        }

        public bool IsSpellBought(int index) => index >= 0 && index < _boughtSpells.Length && _boughtSpells[index];
        public bool IsArtifactBought(int index) => index >= 0 && index < _boughtArtifacts.Length && _boughtArtifacts[index];
        public bool IsSkillBought(int index) => index >= 0 && index < _boughtSkills.Length && _boughtSkills[index];
        public bool IsPerkBought(int index) => index >= 0 && index < _boughtPerks.Length && _boughtPerks[index];

        /// <summary>
        /// Returns effective primary skill rank granted by currently bought perks and skill ranks:
        /// 0 = None, 1 = Basic, 2 = Advanced, 3 = Expert (capped at Expert).
        /// </summary>
        public int GetParentSkillRankValue(SecondarySkillType skillType)
        {
            if (!_rawSkillRanks.TryGetValue(skillType, out int rawCount) || rawCount <= 0)
            {
                return 0;
            }
            return Mathf.Clamp(rawCount, 1, 3);
        }

        public Dictionary<SecondarySkillType, SkillRank> GetGrantedPrimarySkills()
        {
            var result = new Dictionary<SecondarySkillType, SkillRank>();
            foreach (var kvp in _rawSkillRanks)
            {
                if (kvp.Value > 0)
                {
                    result[kvp.Key] = (SkillRank)Mathf.Clamp(kvp.Value, 1, 3);
                }
            }
            return result;
        }

        public bool TryAdjustTroop(int index, int delta)
        {
            if (index < 0 || index >= _troopCounts.Length || delta == 0) return false;
            ChallengeTroopShopEntry entry = Definition.troopShop[index];
            if (entry == null) return false;

            int unitCost = Mathf.Max(0, entry.costPerUnit);
            int maxAllowed = Mathf.Max(0, entry.maxCount);
            int cur = _troopCounts[index];

            // Enforce 7-stack army cap when adding a brand-new stack
            if (delta > 0 && cur == 0 && GetDistinctTroopStackCount() >= 7)
            {
                return false;
            }

            int desired = Mathf.Clamp(cur + delta, 0, maxAllowed);
            if (desired > cur && unitCost > 0)
            {
                int maxAffordableAdd = RemainingCurrency / unitCost;
                desired = Mathf.Min(desired, cur + maxAffordableAdd);
            }

            int appliedDelta = desired - cur;
            if (appliedDelta == 0) return false;

            _troopCounts[index] = desired;
            CurrencySpent += appliedDelta * unitCost;
            return true;
        }

        public bool TryToggleSpell(int index)
        {
            if (index < 0 || index >= _boughtSpells.Length) return false;
            ChallengeSpellShopEntry entry = Definition.spellShop[index];
            if (entry == null) return false;
            int cost = Mathf.Max(0, entry.cost);

            if (_boughtSpells[index])
            {
                _boughtSpells[index] = false;
                CurrencySpent = Mathf.Max(0, CurrencySpent - cost);
                return true;
            }

            if (RemainingCurrency < cost) return false;
            _boughtSpells[index] = true;
            CurrencySpent += cost;
            return true;
        }

        public bool TryToggleArtifact(int index)
        {
            if (index < 0 || index >= _boughtArtifacts.Length) return false;
            ChallengeArtifactShopEntry entry = Definition.artifactShop[index];
            if (entry == null) return false;
            int cost = Mathf.Max(0, entry.cost);

            if (_boughtArtifacts[index])
            {
                _boughtArtifacts[index] = false;
                CurrencySpent = Mathf.Max(0, CurrencySpent - cost);
                return true;
            }

            if (RemainingCurrency < cost) return false;
            _boughtArtifacts[index] = true;
            CurrencySpent += cost;
            return true;
        }

        /// <summary>
        /// Whether the lower ranks of a skill for sale have been bought.
        /// </summary>
        public bool IsSkillUnlocked(int index)
        {
            if (!TryGetSkill(index, out SecondarySkillType skill, out SkillRank rank)) return false;
            for (int i = 0; i < _boughtSkills.Length; i++)
            {
                if (!_boughtSkills[i] && TryGetSkill(i, out SecondarySkillType other, out SkillRank otherRank) && other == skill && otherRank < rank) return false;
            }
            return true;
        }

        /// <summary>
        /// Buys or refunds a rank of a primary skill. Refunding one also refunds the ranks above it.
        /// </summary>
        public bool TryToggleSkill(int index)
        {
            if (!TryGetSkill(index, out SecondarySkillType skill, out SkillRank rank)) return false;
            if (!_boughtSkills[index])
            {
                if (!IsSkillUnlocked(index) || RemainingCurrency < Mathf.Max(0, Definition.skillShop[index].cost)) return false;
                SetSkillBought(index, skill, true);
                return true;
            }

            for (int i = 0; i < _boughtSkills.Length; i++)
            {
                if (_boughtSkills[i] && TryGetSkill(i, out SecondarySkillType other, out SkillRank otherRank) && other == skill && otherRank >= rank) SetSkillBought(i, skill, false);
            }
            return true;
        }

        private bool TryGetSkill(int index, out SecondarySkillType skill, out SkillRank rank)
        {
            skill = default;
            rank = default;
            return index >= 0 && index < _boughtSkills.Length && ChallengeCatalogLoader.TryResolveSkill(Definition.skillShop[index], out skill, out rank, logWarningIfMissing: false);
        }

        private void SetSkillBought(int index, SecondarySkillType skill, bool isBought)
        {
            int cost = Mathf.Max(0, Definition.skillShop[index].cost);
            _boughtSkills[index] = isBought;
            CurrencySpent = Mathf.Max(0, CurrencySpent + (isBought ? cost : -cost));
            ChangeSkillRank(skill, isBought ? 1 : -1);
        }

        private void ChangeSkillRank(SecondarySkillType skill, int change)
        {
            _rawSkillRanks.TryGetValue(skill, out int rank);
            rank = Mathf.Max(0, rank + change);
            if (rank == 0) _rawSkillRanks.Remove(skill);
            else _rawSkillRanks[skill] = rank;
        }

        /// <summary>
        /// Buys or refunds a Hero Perk. Buying automatically grants +1 rank to that perk's parent primary skill
        /// (None -> Basic -> Advanced -> Expert, capped at Expert). Refunding decrements it cleanly.
        /// </summary>
        public bool TryTogglePerk(int index)
        {
            if (index < 0 || index >= _boughtPerks.Length) return false;
            ChallengePerkShopEntry entry = Definition.perkShop[index];
            if (entry == null) return false;

            HeroPerk resolvedPerk = ChallengeCatalogLoader.ResolvePerk(entry.perkId, logWarningIfMissing: false);
            int cost = Mathf.Max(0, entry.cost);

            if (_boughtPerks[index])
            {
                _boughtPerks[index] = false;
                CurrencySpent = Mathf.Max(0, CurrencySpent - cost);
                if (resolvedPerk != null) ChangeSkillRank(resolvedPerk.ParentSkill, -1);
                return true;
            }

            if (RemainingCurrency < cost) return false;
            _boughtPerks[index] = true;
            CurrencySpent += cost;
            if (resolvedPerk != null) ChangeSkillRank(resolvedPerk.ParentSkill, 1);
            return true;
        }

        /// <summary>
        /// Builds the battle-ready Player HeroData (with bought troops, spells, artifacts, perks, and
        /// automatically granted parent primary skill ranks) and the pure neutral enemy monster stack list.
        /// </summary>
        public bool BuildBattleLoadout(out HeroData playerHero, out List<ArmySlot> enemyArmy)
        {
            Faction heroFaction = ChallengeCatalogLoader.ResolveFaction(Definition.playerHeroFaction, Faction.Haven);
            playerHero = new HeroData
            {
                heroName = string.IsNullOrWhiteSpace(Definition.playerHeroName) ? "Challenger" : Definition.playerHeroName.Trim(),
                faction = heroFaction,
                nativeTownId = "",
                level = 5,
                attack = Mathf.Max(0, Definition.playerHeroAttack),
                defense = Mathf.Max(0, Definition.playerHeroDefense),
                spellPower = Mathf.Max(0, Definition.playerHeroSpellPower),
                knowledge = Mathf.Max(1, Definition.playerHeroKnowledge),
                isDead = false
            };

            playerHero.army.Clear();
            playerHero.knownSpells.Clear();
            playerHero.equippedArtifacts.Clear();
            playerHero.backpack.Clear();
            playerHero.unlockedPerks.Clear();
            playerHero.secondarySkills.Clear();

            // 1. Bought Troops
            for (int i = 0; i < _troopCounts.Length; i++)
            {
                int qty = _troopCounts[i];
                if (qty <= 0) continue;
                CreatureData creature = ChallengeCatalogLoader.ResolveCreature(Definition.troopShop[i].creatureId);
                if (creature == null) continue;

                ArmySlot existing = playerHero.army.Find(s => s != null && s.creatureData == creature);
                if (existing != null) existing.count += qty;
                else playerHero.army.Add(new ArmySlot(creature, qty));
            }

            // 2. Bought Spells
            for (int i = 0; i < _boughtSpells.Length; i++)
            {
                if (!_boughtSpells[i]) continue;
                Spell spell = ChallengeCatalogLoader.ResolveSpell(Definition.spellShop[i].spellId);
                if (spell != null)
                {
                    playerHero.TeachSpell(spell);
                }
            }

            // 3. Bought Artifacts
            for (int i = 0; i < _boughtArtifacts.Length; i++)
            {
                if (!_boughtArtifacts[i]) continue;
                ArtifactData artifact = ChallengeCatalogLoader.ResolveArtifact(Definition.artifactShop[i].artifactId);
                if (artifact != null)
                {
                    playerHero.EquipArtifact(artifact);
                }
            }

            // 4. Bought Perks + Primary Skill Ranks they grant or that were bought (None -> Basic -> Advanced -> Expert)
            for (int i = 0; i < _boughtPerks.Length; i++)
            {
                if (!_boughtPerks[i]) continue;
                HeroPerk perk = ChallengeCatalogLoader.ResolvePerk(Definition.perkShop[i].perkId);
                if (perk != null && !playerHero.unlockedPerks.Contains(perk.PerkId))
                {
                    playerHero.unlockedPerks.Add(perk.PerkId);
                }
            }

            foreach (var kvp in GetGrantedPrimarySkills())
            {
                playerHero.secondarySkills.Add(new SecondarySkillSlot(kvp.Key, kvp.Value));
            }

            // 5. Pure Neutral Enemy Monster Stacks (no enemy hero, no multipliers)
            enemyArmy = new List<ArmySlot>();
            if (Definition.enemyArmy != null)
            {
                for (int i = 0; i < Definition.enemyArmy.Count; i++)
                {
                    ChallengeEnemyStackEntry enemyEntry = Definition.enemyArmy[i];
                    if (enemyEntry == null || enemyEntry.count <= 0) continue;
                    CreatureData enemyCreature = ChallengeCatalogLoader.ResolveCreature(enemyEntry.creatureId);
                    if (enemyCreature != null)
                    {
                        enemyArmy.Add(new ArmySlot(enemyCreature, enemyEntry.count));
                    }
                }
            }

            return playerHero.army.Count > 0 && enemyArmy.Count > 0;
        }
    }
}
