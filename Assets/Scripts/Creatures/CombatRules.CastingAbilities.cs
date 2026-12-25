using System.Collections.Generic;
using HommClone.Spells;

namespace HommClone.Creatures
{
    /// <summary>
    /// A spell that a creature knows, and how well.
    /// </summary>
    public readonly struct CreatureSpell
    {
        public readonly SpellId id;
        public readonly SpellMastery mastery;

        public CreatureSpell(SpellId id, SpellMastery mastery)
        {
            this.id = id;
            this.mastery = mastery;
        }
    }

    /// <summary>
    /// A curse that a creature casts with its blows, for free.
    /// </summary>
    public sealed class HitSpell
    {
        public readonly CombatAbility ability;
        public readonly SpellMastery mastery;
        public readonly int spellPower;    // 0 if it depends on the size of the stack
        public readonly bool isCertain;    // Otherwise it has the usual chance of on-hit abilities
        public readonly bool isOnEveryHit; // Also when the creature strikes back, not only in its own attacks
        public readonly bool isMeleeOnly;
        public readonly SpellId[] spells;  // Casts one of them, at random

        public HitSpell(CombatAbility ability, SpellMastery mastery, int spellPower, bool isCertain, bool isOnEveryHit, bool isMeleeOnly, params SpellId[] spells)
        {
            this.ability = ability;
            this.mastery = mastery;
            this.spellPower = spellPower;
            this.isCertain = isCertain;
            this.isOnEveryHit = isOnEveryHit;
            this.isMeleeOnly = isMeleeOnly;
            this.spells = spells;
        }
    }

    /// <summary>
    /// Magic of creatures: the spellbooks of casters, and abilities that cast a spell.
    /// </summary>
    public static partial class CombatRules
    {
        private const SpellMastery None = SpellMastery.None;
        private const SpellMastery Basic = SpellMastery.Basic;
        private const SpellMastery Advanced = SpellMastery.Advanced;
        private const SpellMastery Expert = SpellMastery.Expert;

        /// <summary>
        /// Mastery of the spells that a Djinn casts.
        /// </summary>
        public const SpellMastery DjinnMastery = Advanced;

        /// <summary>
        /// Mastery at which a Child of the Light receives every blessing.
        /// </summary>
        public const SpellMastery ChildOfTheLightMastery = Expert;

        // --- Spellbooks ---

        /// <summary>
        /// Spells of every caster, by its name in lowercase letters. Their mana and growth are in their CreatureData.
        /// </summary>
        private static readonly Dictionary<string, CreatureSpell[]> Spellbooks = new Dictionary<string, CreatureSpell[]>
        {
            // Haven
            { "inquisitor", new[] { Knows(SpellId.Haste, Advanced), Knows(SpellId.DivineStrength, Advanced), Knows(SpellId.Endurance, Advanced) } },
            { "zealot", new[] { Knows(SpellId.Cleansing, Advanced), Knows(SpellId.RighteousMight, Expert) } },
            { "seraph", new[] { Knows(SpellId.DivineVengeance, Basic), Knows(SpellId.RighteousMight, Advanced) } },

            // Inferno
            { "pitfiend", new[] { Knows(SpellId.Fireball, Basic), Knows(SpellId.Vulnerability, Advanced) } },
            { "pitlord", new[] { Knows(SpellId.Fireball, Basic), Knows(SpellId.MeteorShower, Basic), Knows(SpellId.Vulnerability, Advanced) } },

            // Necropolis
            { "archlich", new[] { Knows(SpellId.Decay, Advanced), Knows(SpellId.Suffering, Advanced), Knows(SpellId.Weakness, Expert) } },
            { "lichmaster", new[] { Knows(SpellId.RaiseDead, Basic), Knows(SpellId.Suffering, Advanced) } },

            // Academy
            { "mage", new[] { Knows(SpellId.FistOfWrath, Basic), Knows(SpellId.Cleansing, Advanced) } },
            { "battlemage", new[] { Knows(SpellId.FistOfWrath, Basic), Knows(SpellId.Cleansing, Advanced) } },
            { "archmage", new[] { Knows(SpellId.Fireball, Basic), Knows(SpellId.FistOfWrath, Advanced), Knows(SpellId.RighteousMight, Advanced), Knows(SpellId.Cleansing, Expert) } },

            // Sylvan
            { "sprite", new[] { Knows(SpellId.WaspSwarm, None), Knows(SpellId.Cleansing, Advanced) } },
            { "druid", new[] { Knows(SpellId.LightningBolt, Basic), Knows(SpellId.Endurance, Advanced) } },
            { "druidelder", new[] { Knows(SpellId.StoneSpikes, None), Knows(SpellId.LightningBolt, Advanced), Knows(SpellId.Endurance, Expert) } },
            { "highdruid", new[] { Knows(SpellId.Endurance, Advanced) } },

            // Dungeon
            { "shadowwitch", new[] { Knows(SpellId.Slow, Advanced), Knows(SpellId.Vulnerability, Advanced), Knows(SpellId.RighteousMight, Advanced) } },
            { "shadowmatriarch", new[] { Knows(SpellId.Confusion, None), Knows(SpellId.Slow, Advanced), Knows(SpellId.Vulnerability, Advanced), Knows(SpellId.RighteousMight, Advanced) } },
            { "shadowmistress", new[] { Knows(SpellId.Confusion, None), Knows(SpellId.Slow, Advanced), Knows(SpellId.Vulnerability, Advanced), Knows(SpellId.RighteousMight, Advanced) } },

            // Fortress
            { "runepriest", new[] { Knows(SpellId.DeflectMissile, Basic) } },
            { "runepatriarch", new[] { Knows(SpellId.DeflectMissile, Advanced), Knows(SpellId.Firewall, Advanced) } },
            { "runekeeper", new[] { Knows(SpellId.DeflectMissile, Advanced), Knows(SpellId.Fireball, Advanced) } },

            // Neutrals
            { "waterelemental", new[] { Knows(SpellId.IceBolt, Basic), Knows(SpellId.CircleOfWinter, Basic) } },
            { "mummy", new[] { Knows(SpellId.Confusion, Advanced), Knows(SpellId.RaiseDead, Advanced) } }
        };

        private static readonly CreatureSpell[] EmptySpellbook = new CreatureSpell[0];

        private static CreatureSpell Knows(SpellId id, SpellMastery mastery) => new CreatureSpell(id, mastery);

        /// <summary>
        /// Spells of the creature with this name, already reduced to lowercase letters.
        /// </summary>
        public static CreatureSpell[] GetSpellbook(string normalizedName)
        {
            return Spellbooks.TryGetValue(normalizedName, out CreatureSpell[] spellbook) ? spellbook : EmptySpellbook;
        }

        // --- Abilities that cast ---

        /// <summary>
        /// Every ability of a HitSpell.
        /// </summary>
        public const CombatAbility AnyHitSpell = CombatAbility.CursingAttack | CombatAbility.BlindingAttack | CombatAbility.HexingAttack |
                                                 CombatAbility.SorrowStrike | CombatAbility.WhipStrike;

        public static readonly HitSpell[] HitSpells =
        {
            new HitSpell(CombatAbility.CursingAttack, Basic, 0, true, true, false, SpellId.Weakness),
            new HitSpell(CombatAbility.BlindingAttack, Basic, 8, false, false, false, SpellId.Blindness),
            new HitSpell(CombatAbility.HexingAttack, Expert, 0, true, false, false, SpellId.Weakness, SpellId.Slow, SpellId.Suffering, SpellId.Vulnerability),
            new HitSpell(CombatAbility.SorrowStrike, Expert, 0, true, false, false, SpellId.Sorrow),
            new HitSpell(CombatAbility.WhipStrike, Advanced, 3, false, false, true, SpellId.Slow, SpellId.Weakness, SpellId.Frenzy)
        };

        private static readonly SpellId[] RandomCurses =
        {
            SpellId.Weakness, SpellId.Slow, SpellId.Sorrow, SpellId.Vulnerability, SpellId.Decay, SpellId.Suffering, SpellId.Confusion
        };

        private static readonly SpellId[] RandomHexes = // Of a Djinn Sultan
        {
            SpellId.Weakness, SpellId.Slow, SpellId.Sorrow, SpellId.Vulnerability, SpellId.Decay, SpellId.Suffering, SpellId.Confusion, SpellId.Cleansing
        };

        private static readonly SpellId[] RandomBlessings =
        {
            SpellId.DivineStrength, SpellId.Haste, SpellId.Endurance, SpellId.Regeneration, SpellId.RighteousMight, SpellId.DeflectMissile
        };

        /// <summary>
        /// Spells of which Random Curse or Random Blessing casts one.
        /// </summary>
        public static SpellId[] GetRandomSpells(ActivatedAbility ability, bool isTargetFriendly)
        {
            if (ability == ActivatedAbility.RandomCurse) return RandomCurses;
            return isTargetFriendly ? RandomBlessings : RandomHexes;
        }

        /// <summary>
        /// Whether a spell from such a list would do something to a creature. Only those that would are cast.
        /// </summary>
        /// <param name="immunity">Highest spell level that Magical Immunity keeps off, 0 without it.</param>
        /// <param name="canBeCleansed">Whether Cleansing has any magic to remove.</param>
        public static bool WorksOn(SpellId id, CreatureTrait target, int immunity, bool canBeCleansed)
        {
            EffectSpellData spell = GetEffectSpell(id);
            return spell.level > immunity && !IsImmuneToSpell(target, spell.kind, SpellElement.None) && (id != SpellId.Cleansing || canBeCleansed);
        }

        public static int CountWorking(SpellId[] spells, CreatureTrait target, int immunity, bool canBeCleansed = false)
        {
            int count = 0;
            foreach (SpellId id in spells)
            {
                if (WorksOn(id, target, immunity, canBeCleansed)) count++;
            }
            return count;
        }

        /// <summary>
        /// The working spell with this index, which must be lower than their number.
        /// </summary>
        public static SpellId GetWorking(SpellId[] spells, int index, CreatureTrait target, int immunity, bool canBeCleansed = false)
        {
            foreach (SpellId id in spells)
            {
                if (WorksOn(id, target, immunity, canBeCleansed) && index-- == 0) return id;
            }
            return SpellId.None;
        }

        /// <summary>
        /// Whether a Light Magic spell also reaches every Child of the Light, whoever casts it. Teleportation would need a
        /// place to go.
        /// </summary>
        public static bool ReachesChildren(SpellId id) => IsLightSpell(id) && id != SpellId.Teleportation;
    }
}
