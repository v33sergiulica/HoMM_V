using UnityEngine;
using System.Collections.Generic;
using HommClone.Spells;

namespace HommClone.Creatures
{
    public enum Faction
    {
        Haven,
        Inferno,
        Necropolis,
        Academy,
        Sylvan,
        Dungeon,
        Fortress,
        Stronghold,
        Neutrals
    }

    [System.Serializable]
    public struct CreatureSpellEntry
    {
        public Spell spell;
        public SpellMastery mastery;

        public CreatureSpellEntry(Spell spell, SpellMastery mastery)
        {
            this.spell = spell;
            this.mastery = mastery;
        }
    }

    /// <summary>
    /// Static data configuration template for a creature type.
    /// Created as a ScriptableObject asset inside the Unity Editor.
    /// </summary>
    [CreateAssetMenu(fileName = "NewCreatureData", menuName = "HOMM/Creature Data")]
    public class CreatureData : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string creatureName = "New Creature";
        [SerializeField] private GameObject prefab;
        [SerializeField] private Sprite icon;

        [Header("Faction & Tier")]
        [SerializeField] private Faction faction = Faction.Haven;
        [SerializeField] [Range(1, 8)] private int tier = 1;
        [SerializeField] private int weeklyGrowth = 1;

        [Header("Upgrade Hierarchy")]
        [SerializeField] [Range(0, 2)] private int upgradeRank = 0;
        [SerializeField] private CreatureData baseCreature;
        [SerializeField] private CreatureData upgradeVariantA;
        [SerializeField] private CreatureData upgradeVariantB;

        [Header("Economy & Progression")]
        [SerializeField] private int goldCost = 0;
        [SerializeField] private string secondaryResourceType = "";
        [SerializeField] private int secondaryResourceCost = 0;
        [SerializeField] private int manualPower = 0;
        [SerializeField] private int expValue = 0;

        [Header("Combat Attributes")]
        [SerializeField] private int maxHealth = 10;
        [SerializeField] private int attack = 5;
        [SerializeField] private int defense = 5;
        [SerializeField] private int initiative = 10;
        [SerializeField] private int speed = 5;

        [Header("Damage")]
        [SerializeField] private int minDamage = 1;
        [SerializeField] private int maxDamage = 2;

        [Header("Special Attributes")]
        [SerializeField] private int maxAmmo = 0;
        [SerializeField] private int maxMana = 0;
        [SerializeField] private List<CreatureSpellEntry> innateSpells = new List<CreatureSpellEntry>();
        [SerializeField] private bool isRanged = false;

        [Header("Abilities")]
        [SerializeField] private List<CreatureAbility> abilities = new List<CreatureAbility>();

        [Header("AI & Balancing Override")]
        [SerializeField] private float customPowerMultiplier = 1f;
        [SerializeField] private int customPowerOffset = 0;

        // Getters
        public string CreatureName => creatureName;

        /// <summary>
        /// Model made by hand, or null. One that cannot move makes way for the model that is built in code, which can.
        /// </summary>
        public GameObject Prefab
        {
            get
            {
                Animator animator = prefab != null ? prefab.GetComponentInChildren<Animator>(true) : null;
                return animator != null && animator.runtimeAnimatorController != null ? prefab : null;
            }
        }

        public Sprite Icon => icon;
        public Faction FactionType => faction;
        public int Tier => tier;
        public int WeeklyGrowth => weeklyGrowth;
        public int UpgradeRank => upgradeRank;
        public CreatureData BaseCreature => baseCreature;
        public CreatureData UpgradeVariantA => upgradeVariantA;
        public CreatureData UpgradeVariantB => upgradeVariantB;
        public int GoldCost => goldCost;
        public string SecondaryResourceType => secondaryResourceType;
        public int SecondaryResourceCost => secondaryResourceCost;
        public int ManualPower => manualPower;
        public int ExpValue => expValue;
        public int MaxHealth => maxHealth;
        public int Attack => attack;
        public int Defense => defense;
        public int Initiative => initiative;
        public int Speed => speed;
        public int MinDamage => minDamage;
        public int MaxDamage => maxDamage;
        public int MaxAmmo => maxAmmo;
        public int MaxMana => maxMana;
        public IReadOnlyList<CreatureSpellEntry> InnateSpells => innateSpells;
        public bool IsRanged => isRanged;
        public List<CreatureAbility> Abilities => abilities;

        /// <summary>
        /// Returns true if the creature possesses the Flying ability in its list.
        /// </summary>
        public bool IsFlying
        {
            get
            {
                if (abilities == null) return false;
                foreach (var ability in abilities)
                {
                    if (ability is FlyingAbility) return true;
                }
                return false;
            }
        }

        /// <summary>
        /// Returns true if the creature possesses the Large Creature ability.
        /// </summary>
        public bool IsLarge
        {
            get
            {
                if (abilities == null) return false;
                foreach (var ability in abilities)
                {
                    if (ability is LargeCreatureAbility) return true;
                }
                return false;
            }
        }

        private static string NormalizeAbilityKey(string raw)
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

        public static bool AbilityMatchesKey(CreatureAbility ability, string normalizedKey)
        {
            if (ability == null || string.IsNullOrEmpty(normalizedKey)) return false;
            if (string.Equals(NormalizeAbilityKey(ability.AbilityName), normalizedKey, System.StringComparison.Ordinal))
            {
                return true;
            }
            if (string.Equals(NormalizeAbilityKey(ability.name), normalizedKey, System.StringComparison.Ordinal))
            {
                return true;
            }
            return false;
        }

        [System.NonSerialized] private CreatureTrait _conjuredTraits;
        [System.NonSerialized] private CreatureTrait? _traits;

        /// <summary>
        /// Passive abilities of this creature type, looked up once and then cached.
        /// </summary>
        public CreatureTrait Traits => _traits ??= ResolveTraits();

        [System.NonSerialized] private CombatAbility? _combatAbilities;

        /// <summary>
        /// Attack, retaliation and on-hit abilities of this creature type, looked up once and then cached.
        /// </summary>
        public CombatAbility CombatAbilities => _combatAbilities ??= ResolveCombatAbilities();

        [System.NonSerialized] private ActivatedAbility? _activatedAbility;

        /// <summary>
        /// The ability this creature type can use instead of attacking, looked up once and then cached.
        /// </summary>
        public ActivatedAbility ActivatedAbility => _activatedAbility ??= ResolveActivatedAbility();

        /// <summary>
        /// Data of something that a spell calls into the battle, and that has no asset of its own.
        /// </summary>
        /// <param name="model">Creature whose looks and abilities it has, or null for an object.</param>
        public static CreatureData Conjure(string conjuredName, in ConjuredStats stats, CreatureData model = null)
        {
            CreatureData data = model != null ? Instantiate(model) : CreateInstance<CreatureData>();
            data.name = conjuredName;
            data.creatureName = conjuredName;
            if (model == null) data.faction = Faction.Academy;
            data.tier = stats.tier;
            data.maxHealth = stats.health;
            data.attack = stats.attack;
            data.defense = stats.defense;
            data.minDamage = stats.minDamage;
            data.maxDamage = stats.maxDamage;
            data.speed = stats.speed;
            data.initiative = stats.initiative;
            data.manualPower = stats.power;
            data._conjuredTraits = stats.traits;
            data.OnValidate();
            return data;
        }

        private void OnValidate()
        {
            _traits = null;
            _combatAbilities = null;
            _activatedAbility = null;
        }

        private CombatAbility ResolveCombatAbilities()
        {
            CombatAbility result = CombatAbility.None;
            if (abilities == null) return result;
            foreach (CreatureAbility ability in abilities)
            {
                if (ability == null) continue;
                result |= CombatRules.GetCombatAbility(NormalizeAbilityKey(ability.AbilityName));
                result |= CombatRules.GetCombatAbility(NormalizeAbilityKey(ability.name));
            }

            // Some creatures have their own version of an ability they share with others
            switch (NormalizeAbilityKey(creatureName))
            {
                case "manticore" when result.Has(CombatAbility.Poison):
                    return (result & ~CombatAbility.Poison) | CombatAbility.StrongPoison;
                case "hydra" when result.Has(CombatAbility.SprayAttack): // Its three heads cover 6 tiles instead of 3
                    return (result & ~CombatAbility.SprayAttack) | CombatAbility.Whirlwind;
                case "firehound":
                    return result | CombatAbility.WeakSideHits;
                default:
                    return result;
            }
        }

        /// <summary>
        /// The data sheet entry behind ActivatedAbility, for its name and description.
        /// </summary>
        public CreatureAbility ActivatedAbilitySource => abilities?.Find(ability => ability != null && GetActivatedAbility(ability) != ActivatedAbility.None);

        private static ActivatedAbility GetActivatedAbility(CreatureAbility ability)
        {
            ActivatedAbility result = CombatRules.GetActivatedAbility(NormalizeAbilityKey(ability.AbilityName));
            return result != ActivatedAbility.None ? result : CombatRules.GetActivatedAbility(NormalizeAbilityKey(ability.name));
        }

        private ActivatedAbility ResolveActivatedAbility()
        {
            CreatureAbility source = ActivatedAbilitySource;
            return source != null ? GetActivatedAbility(source) : ActivatedAbility.None;
        }

        private CreatureTrait ResolveTraits()
        {
            CreatureTrait traits = _conjuredTraits;
            if (abilities == null) return traits;
            foreach (CreatureAbility ability in abilities)
            {
                if (ability == null) continue;
                if (ability is LargeCreatureAbility) traits |= CreatureTrait.Large;
                if (ability is UndeadAbility) traits |= CreatureTrait.Undead;
                if (ability is ImmuneToMagicAbility) traits |= CreatureTrait.ImmuneToMagic;
                if (ability is NoRangePenaltyAbility) traits |= CreatureTrait.NoRangePenalty;
                traits |= CombatRules.GetTraitForAbility(NormalizeAbilityKey(ability.AbilityName));
                traits |= CombatRules.GetTraitForAbility(NormalizeAbilityKey(ability.name));
            }
            if (traits.Has(CreatureTrait.NotLiving | CreatureTrait.ImmuneToMagic)) traits |= CreatureTrait.ImmuneToMind;
            return traits;
        }

        public bool IsUndead => Traits.Has(CreatureTrait.Undead);
        public bool IsImmuneToMagic => Traits.Has(CreatureTrait.ImmuneToMagic);
        public bool IsImmuneToMindMagic => Traits.Has(CreatureTrait.ImmuneToMind);

        public bool HasUnlimitedRetaliation
        {
            get
            {
                if (abilities == null) return false;
                for (int i = 0; i < abilities.Count; i++)
                {
                    CreatureAbility ab = abilities[i];
                    if (ab is UnlimitedRetaliationAbility || AbilityMatchesKey(ab, "unlimitedretaliation")) return true;
                }
                return false;
            }
        }

        public bool HasNoEnemyRetaliation
        {
            get
            {
                if (abilities == null) return false;
                for (int i = 0; i < abilities.Count; i++)
                {
                    CreatureAbility ab = abilities[i];
                    if (ab == null) continue;
                    if (ab is INoEnemyRetaliationAbility) return true;
                    if (AbilityMatchesKey(ab, "noenemyretaliation") || AbilityMatchesKey(ab, "noretaliation")) return true;
                    string typeName = ab.GetType().Name;
                    if (typeName.IndexOf("NoEnemyRetaliation", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        typeName.IndexOf("NoRetaliation", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        public bool HasDeathStare => GetDeathStareMoralePenalty() > 0;

        public int GetDeathStareMoralePenalty()
        {
            if (abilities == null) return 0;
            int maxPenalty = 0;
            for (int i = 0; i < abilities.Count; i++)
            {
                CreatureAbility ab = abilities[i];
                if (ab is DeathStareAbility typed)
                {
                    if (typed.EnemyMoralePenalty > maxPenalty) maxPenalty = typed.EnemyMoralePenalty;
                }
                else if (AbilityMatchesKey(ab, "deathstare"))
                {
                    if (1 > maxPenalty) maxPenalty = 1;
                }
            }
            return maxPenalty;
        }

        public bool HasFearAttack
        {
            get
            {
                if (abilities == null) return false;
                for (int i = 0; i < abilities.Count; i++)
                {
                    CreatureAbility ab = abilities[i];
                    if (ab is FearAttackAbility || AbilityMatchesKey(ab, "fearattack")) return true;
                }
                return false;
            }
        }

        public float GetFearAttackTriggerChance()
        {
            if (abilities == null) return 0f;
            float bestChance = 0f;
            for (int i = 0; i < abilities.Count; i++)
            {
                CreatureAbility ab = abilities[i];
                if (ab is FearAttackAbility typed)
                {
                    float c = typed.GetTriggerChance(this);
                    if (c > bestChance) bestChance = c;
                }
                else if (AbilityMatchesKey(ab, "fearattack"))
                {
                    float c = (tier >= 8) ? 1.0f : Mathf.Clamp01(0.25f + Mathf.Max(0, tier - 1) * 0.05f);
                    if (c > bestChance) bestChance = c;
                }
            }
            return bestChance;
        }

        /// <summary>
        /// Calculates the single creature's AI power value based on standard attributes.
        /// New balanced formula factoring in Attack/Defense ratios, speed scaling, and initiative modifiers.
        /// </summary>
        public int AIValue
        {
            get
            {
                if (manualPower > 0)
                {
                    return manualPower;
                }

                float avgDmg = (minDamage + maxDamage) / 2f;
                float A = avgDmg * (1f + 0.05f * attack);
                float rawA = A;
                float D = maxHealth * (1f + 0.05f * defense);

                // For shooters without NoRangePenalty: A is reduced by 25% (A = 0.75 * A)
                if (isRanged)
                {
                    bool hasNoRangePenalty = false;
                    if (abilities != null)
                    {
                        foreach (var ab in abilities)
                        {
                            if (ab != null && ab.GetType().Name == "NoRangePenaltyAbility")
                            {
                                hasNoRangePenalty = true;
                                break;
                            }
                        }
                    }

                    if (!hasNoRangePenalty)
                    {
                        A *= 0.75f;
                    }

                A *= 2.5f;
                }

                float S = speed;
                float I = initiative;

                // Let abilities modify attributes (e.g. CasterAbility adjusts A component)
                if (abilities != null)
                {
                    foreach (var ab in abilities)
                    {
                        if (ab != null)
                        {
                            ab.ModifyAIAttributes(this, ref A, ref D, ref S, ref I);
                        }
                    }
                }

                float x = 1f + 1.5f * Mathf.Min(Mathf.Max(0f, A / D - 0.25f), 3);
                float y = 1f + 1f * Mathf.Min(Mathf.Max(0f, D / rawA - 3.5f), 2);
                // Base physical power (using the user's balanced additive formula)
                float rawPower = (2f * x * A) + (y * D) + S + I - 2f;

                // Apply dynamic ability multipliers and offsets (e.g. FlyingAbility adding +15% power)
                float abMultiplier = 1.0f;
                int abOffset = 0;
                if (abilities != null)
                {
                    foreach (var ab in abilities)
                    {
                        if (ab != null)
                        {
                            abMultiplier *= ab.GetAIPowerMultiplier();
                            abOffset += ab.GetAIPowerOffset();
                        }
                    }
                }

                float finalPower = (rawPower * abMultiplier + abOffset) * customPowerMultiplier + customPowerOffset;
                return Mathf.Max(1, Mathf.RoundToInt(finalPower));
            }
        }
    }
}
