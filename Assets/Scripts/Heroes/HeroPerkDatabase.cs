using System.Collections.Generic;
using UnityEngine;
using HommClone.World;

namespace HommClone.Heroes
{
    /// <summary>
    /// Centralized registry for all Hero Secondary Abilities / Perks in the DAG Skill Tree.
    /// Evaluates eligibility based on primary skill ranks and perk prerequisites.
    /// </summary>
    public static class HeroPerkDatabase
    {
        private static Dictionary<string, HeroPerk> _perkRegistry = new Dictionary<string, HeroPerk>();
        private static bool _initialized = false;

        public static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            _perkRegistry.Clear();

            // ==========================================
            // 1. OFFENCE PERKS
            // ==========================================
            Register(HeroPerk.Create(
                "archery",
                "Archery",
                "All shooters under hero's control gain an additional +4 attack.",
                SecondarySkillType.Offense,
                SkillRank.Basic
            ));

            Register(HeroPerk.Create(
                "sharpshooter",
                "Sharpshooter",
                "All shooters under hero's control ignore 15% of the defense of the enemy target.",
                SecondarySkillType.Offense,
                SkillRank.Advanced,
                new List<string> { "archery" },
                PrerequisiteMode.AllOf
            ));

            Register(HeroPerk.Create(
                "frenzy",
                "Frenzy",
                "Minimum and maximum damage of all creatures under hero's control gets increased by 1.",
                SecondarySkillType.Offense,
                SkillRank.Basic
            ));

            Register(HeroPerk.Create(
                "retribution",
                "Retribution",
                "Gives the hero's army a +1 bonus to attack for every point of positive morale he has.",
                SecondarySkillType.Offense,
                SkillRank.Expert,
                new List<string> { "frenzy", "fervent_strike" }, // Cross-tree requirement (Frenzy + Fervent Strike)
                PrerequisiteMode.AllOf
            ));

            Register(HeroPerk.Create(
                "tactics",
                "Tactics",
                "Increases the area in which the hero can rearrange creatures before combat. A third row is available for deployment.",
                SecondarySkillType.Offense,
                SkillRank.Basic
            ));

            // ==========================================
            // 2. LEADERSHIP PERKS
            // ==========================================
            Register(HeroPerk.Create(
                "rallying_defense",
                "Rallying Defense",
                "After a successful morale pop-up after defending, the troop gains a +6 defense bonus until his next turn.",
                SecondarySkillType.Leadership,
                SkillRank.Basic
            ));

            Register(HeroPerk.Create(
                "fervent_strike",
                "Fervent Strike",
                "After a successful morale pop-up after attacking, the troop gains a +3 attack bonus until and on his next turn.",
                SecondarySkillType.Leadership,
                SkillRank.Basic
            ));

            Register(HeroPerk.Create(
                "fear",
                "Fear",
                "Decreases the opposing hero's army (or monster stack) morale by 20% ceiled, with a minimum of 1.",
                SecondarySkillType.Leadership,
                SkillRank.Basic
            ));

            Register(HeroPerk.Create(
                "momentum_of_victory",
                "Momentum of Victory",
                "After a successful morale pop-up after moving, the troop gains a +2 speed bonus until and on his next turn.",
                SecondarySkillType.Leadership,
                SkillRank.Advanced,
                new List<string> { "rallying_defense", "fervent_strike" },
                PrerequisiteMode.AnyOf // Either Rallying Defense OR Fervent Strike!
            ));

            Register(HeroPerk.Create(
                "vanguard_valor",
                "Vanguard Valor",
                "The troops under hero's control can now get the positive morale bonus on their retaliation, increasing their ATB by 33.",
                SecondarySkillType.Leadership,
                SkillRank.Expert,
                new List<string> { "momentum_of_victory" },
                PrerequisiteMode.AllOf
            ));
        }

        private static void Register(HeroPerk perk)
        {
            if (perk != null && !_perkRegistry.ContainsKey(perk.PerkId))
            {
                _perkRegistry.Add(perk.PerkId, perk);
            }
        }

        public static HeroPerk GetPerk(string perkId)
        {
            EnsureInitialized();
            if (_perkRegistry.TryGetValue(perkId, out var perk)) return perk;
            return null;
        }

        public static List<HeroPerk> GetAllPerks()
        {
            EnsureInitialized();
            return new List<HeroPerk>(_perkRegistry.Values);
        }

        /// <summary>
        /// Evaluates if a hero can unlock a specific perk based on primary skill rank,
        /// max perk count (max 1 perk per primary skill rank level), and DAG prerequisites.
        /// </summary>
        public static bool CanHeroUnlockPerk(HeroData hero, HeroPerk perk)
        {
            if (hero == null || perk == null) return false;
            EnsureInitialized();

            // 1. Check if hero already unlocked this perk
            if (hero.unlockedPerks != null && hero.unlockedPerks.Contains(perk.PerkId))
            {
                return false;
            }

            // 2. Check Primary Skill Rank requirement
            SecondarySkillSlot slot = hero.secondarySkills.Find(s => s != null && s.type == perk.ParentSkill);
            if (slot == null || slot.rank < perk.RequiredRank)
            {
                return false;
            }

            // 3. Max perks per primary skill (Max 3 perks total, 1 per primary skill rank)
            int unlockedCountForSkill = 0;
            if (hero.unlockedPerks != null)
            {
                foreach (string pId in hero.unlockedPerks)
                {
                    HeroPerk p = GetPerk(pId);
                    if (p != null && p.ParentSkill == perk.ParentSkill)
                    {
                        unlockedCountForSkill++;
                    }
                }
            }

            int allowedMaxPerks = (int)slot.rank; // Basic = 1, Advanced = 2, Expert = 3
            if (unlockedCountForSkill >= allowedMaxPerks)
            {
                return false;
            }

            // 4. Check DAG Prerequisites (AllOf vs AnyOf)
            if (perk.PrerequisitePerkIds != null && perk.PrerequisitePerkIds.Count > 0)
            {
                if (hero.unlockedPerks == null) return false;

                if (perk.PrereqMode == PrerequisiteMode.AllOf)
                {
                    foreach (string reqId in perk.PrerequisitePerkIds)
                    {
                        if (!hero.unlockedPerks.Contains(reqId)) return false;
                    }
                }
                else if (perk.PrereqMode == PrerequisiteMode.AnyOf)
                {
                    bool hasAny = false;
                    foreach (string reqId in perk.PrerequisitePerkIds)
                    {
                        if (hero.unlockedPerks.Contains(reqId))
                        {
                            hasAny = true;
                            break;
                        }
                    }
                    if (!hasAny) return false;
                }
            }

            return true;
        }
    }
}
