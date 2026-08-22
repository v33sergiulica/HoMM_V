using System.Collections.Generic;
using UnityEngine;

namespace HommClone.Heroes
{
    public enum PrerequisiteMode
    {
        AllOf, // Must have ALL prerequisite perk IDs (AND)
        AnyOf  // Must have AT LEAST ONE prerequisite perk ID (OR)
    }

    /// <summary>
    /// Represents a Secondary Ability / Perk in the Hero Skill DAG Tree.
    /// Linked to a parent Primary Skill (e.g. Offence, Leadership) and unlocked at Basic/Advanced/Expert ranks.
    /// </summary>
    [CreateAssetMenu(fileName = "NewHeroPerk", menuName = "HOMM/Hero Perk")]
    public class HeroPerk : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string perkId;
        [SerializeField] private string perkName;
        [TextArea(2, 5)] [SerializeField] private string description;
        [SerializeField] private Sprite icon;

        [Header("Primary Skill & Rank Requirement")]
        [SerializeField] private SecondarySkillType parentSkill;
        [SerializeField] private SkillRank requiredRank = SkillRank.Basic;

        [Header("DAG Prerequisites")]
        [SerializeField] private PrerequisiteMode prerequisiteMode = PrerequisiteMode.AllOf;
        [SerializeField] private List<string> prerequisitePerkIds = new List<string>();

        public string PerkId => perkId;
        public string PerkName => perkName;
        public string Description => description;
        public Sprite Icon => icon;
        public SecondarySkillType ParentSkill => parentSkill;
        public SkillRank RequiredRank => requiredRank;
        public PrerequisiteMode PrereqMode => prerequisiteMode;
        public List<string> PrerequisitePerkIds => prerequisitePerkIds;

        public static HeroPerk Create(string id, string name, string desc, SecondarySkillType skill, SkillRank rank, List<string> prereqs = null, PrerequisiteMode mode = PrerequisiteMode.AllOf)
        {
            var perk = ScriptableObject.CreateInstance<HeroPerk>();
            perk.perkId = id;
            perk.perkName = name;
            perk.description = desc;
            perk.parentSkill = skill;
            perk.requiredRank = rank;
            perk.prerequisitePerkIds = prereqs != null ? prereqs : new List<string>();
            perk.prerequisiteMode = mode;
            return perk;
        }
    }
}
