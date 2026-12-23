using UnityEngine;
using HommClone.Spells;

namespace HommClone.Creatures
{
    /// <summary>
    /// Rules of Dark Magic. The numbers of Curse of the Netherworld are with those of all other damaging spells.
    /// </summary>
    public static partial class CombatRules
    {
        public const string MasterOfCurses = "master_of_curses";
        public const string MasterOfMind = "master_of_mind";
        public const string MasterOfPain = "master_of_pain";
        public const int PainPowerBonus = 4; // Spell Power that Master of Pain adds to Curse of the Netherworld
        private const int StrongestTier = 7; // Creatures only an Expert can control

        /// <summary>
        /// What Vampirism turns a creature into for as long as it lasts.
        /// </summary>
        public const CreatureTrait VampireTraits = CreatureTrait.Undead | CreatureTrait.ImmuneToMind | CreatureTrait.ImmuneToBlind;

        /// <summary>
        /// In the order of their SpellIds, which follow those of Light Magic.
        /// </summary>
        private static readonly EffectSpellData[] DarkSpells =
        {
            new EffectSpellData(SpellId.Weakness, "Weakness", 1, 4, SpellEffectKind.Weakness, MasterOfCurses,
                "Lowers the maximum damage of an enemy stack.", new[] { 50, 65, 80, 100 }),
            new EffectSpellData(SpellId.Slow, "Slow", 1, 4, SpellEffectKind.Slow, MasterOfMind,
                "Lowers the Initiative of an enemy stack.", new[] { 25, 30, 35, 40 }),
            new EffectSpellData(SpellId.Sorrow, "Sorrow", 1, 5, SpellEffectKind.Curse, "",
                "Lowers the Morale and Luck of an enemy stack.", new[] { 1, 2, 3, 4 }),
            new EffectSpellData(SpellId.Vulnerability, "Vulnerability", 2, 5, SpellEffectKind.Vulnerability, MasterOfPain,
                "Lowers the Defense of an enemy stack, further with every cast.", new[] { 3, 4, 5, 6 }, SpellShape.Square4),
            new EffectSpellData(SpellId.Decay, "Decay", 2, 6, SpellEffectKind.Decay, MasterOfPain,
                "Hurts a living enemy stack with every action.", new[] { 2, 3, 4, 5 }, SpellShape.Square4),
            new EffectSpellData(SpellId.Suffering, "Suffering", 3, 5, SpellEffectKind.Curse, MasterOfCurses,
                "Lowers the Attack of an enemy stack.", new[] { 3, 6, 9, 12 }),
            new EffectSpellData(SpellId.Confusion, "Confusion", 3, 9, SpellEffectKind.Confusion, MasterOfMind,
                "Makes creatures of a living enemy stack forget to shoot and to strike back.", new[] { 50, 70, 90, 100 }),
            new EffectSpellData(SpellId.Frenzy, "Frenzy", 4, 15, SpellEffectKind.Frenzy, "",
                "Drives a living enemy stack to attack whoever is closest, friend or foe.", new[] { 1, 2, 3, 3 }),
            new EffectSpellData(SpellId.Blindness, "Blindness", 4, 10, SpellEffectKind.Blindness, "",
                "Keeps a living enemy stack from acting until somebody attacks it.", new[] { 15, 20, 25, 25 }),
            new EffectSpellData(SpellId.PuppetMaster, "Puppet Master", 5, 18, SpellEffectKind.Control, "",
                "Takes control of a living enemy stack.", new[] { 15, 20, 25, 25 }),
            new EffectSpellData(SpellId.Vampirism, "Vampirism", 5, 10, SpellEffectKind.Vampirism, "",
                "Makes a friendly stack undead. It drains life with every hit.", new[] { 10, 20, 30, 50 })
        };

        /// <summary>
        /// Strength of a Dark Magic effect: percent for Weakness, Slow, Confusion, Frenzy and Vampirism, points for Sorrow,
        /// Vulnerability and Suffering, damage for Decay, percent of its Initiative that a puppet keeps. For Blindness, 1 if
        /// the stack cannot answer the attack that wakes it.
        /// </summary>
        public static int GetDarkAmount(SpellId id, SpellMastery mastery, int spellPower)
        {
            int amount = GetEffectSpell(id).amounts[(int)mastery];
            spellPower = Mathf.Max(0, spellPower);
            switch (id)
            {
                case SpellId.Decay: return 32 + 8 * spellPower;
                case SpellId.Frenzy: return amount * spellPower;
                case SpellId.Blindness: return mastery == SpellMastery.Expert ? 1 : 0;
                case SpellId.PuppetMaster: return Mathf.Min(100, (mastery == SpellMastery.None ? 1 : 3) * spellPower);
                case SpellId.Vampirism: return amount + 2 * spellPower;
                default: return amount;
            }
        }

        /// <summary>
        /// How long a Dark Magic effect lasts: turns of its target for most, doses of Decay, attacks in Frenzy. Blindness and
        /// control last parts of turns, which run down while the target's time passes.
        /// </summary>
        public static float GetDarkTurns(SpellId id, SpellMastery mastery, int spellPower)
        {
            switch (id)
            {
                case SpellId.Decay: return GetEffectSpell(id).amounts[(int)mastery];
                case SpellId.Frenzy: return mastery == SpellMastery.Expert ? 2 : 1;
                case SpellId.Blindness:
                case SpellId.PuppetMaster: return GetEffectSpell(id).amounts[(int)mastery] * GetSpellDuration(spellPower) / 100f;
                default: return GetSpellDuration(spellPower);
            }
        }

        // --- Damage range ---

        /// <summary>
        /// Most damage a stack rolls. Weakness takes `weakness` percent of the way down to the minimum off it, and Frenzy
        /// adds `fury` percent to whatever is left.
        /// </summary>
        public static int GetMaximumRoll(int minDamage, int maxDamage, int count, int weakness, int fury)
        {
            return AddFury(minDamage * count + (int)((long)(maxDamage - minDamage) * count * (100 - weakness) / 100), fury);
        }

        /// <summary>
        /// Least damage a stack rolls. Divine Strength lifts it `strength` percent of the way up to the maximum, but never
        /// above what Weakness leaves of that.
        /// </summary>
        public static int GetMinimumRoll(int minDamage, int maxDamage, int count, int strength, int weakness, int fury)
        {
            return AddFury(minDamage * count + (int)((long)(maxDamage - minDamage) * count * Mathf.Min(strength, 100 - weakness) / 100), fury);
        }

        private static int AddFury(int damage, int fury) => fury == 0 ? damage : (int)((long)damage * (100 + fury) / 100);

        /// <summary>
        /// Share of its shots and retaliation damage that a stack keeps under Confusion.
        /// </summary>
        public static float GetClearShare(float confusion) => 1f - confusion / 100f;

        // --- Initiative ---

        /// <summary>
        /// Initiative lost to Slow: `percent` of the current value, rounded to 1 decimal place, at least 1.
        /// </summary>
        public static float GetSlowPenalty(float initiative, int percent) => Mathf.Max(1f, RoundToTenth(initiative * percent / 100f));

        /// <summary>
        /// Initiative of a stack that obeys an enemy, which keeps `pace` percent of its own.
        /// </summary>
        public static float GetControlledInitiative(float initiative, int pace) => Mathf.Max(1f, initiative * pace / 100f);

        // --- Effects ---

        /// <summary>
        /// Damage of Decay to one stack, each time it acts.
        /// </summary>
        /// <param name="damage">From GetDarkAmount.</param>
        public static int GetDecayDamage(int damage, CreatureTrait own, CreatureTrait allies, CreatureTrait enemies)
        {
            return GetSpellDamage(damage, SpellElement.Earth, own, allies, enemies, 0f);
        }

        /// <summary>
        /// Whether a caster is skilled enough to control creatures of this tier.
        /// </summary>
        public static bool CanControl(int tier, SpellMastery mastery) => tier < StrongestTier || mastery == SpellMastery.Expert;

        /// <summary>
        /// Share of the damage it deals that a stack drains as life, from its own ability and from Vampirism together.
        /// </summary>
        public static float GetLifeDrain(CombatAbility abilities, int vampirism)
        {
            return (abilities.Has(CombatAbility.LifeDrain) ? LifeDrainShare : 0f) + vampirism / 100f;
        }
    }
}
