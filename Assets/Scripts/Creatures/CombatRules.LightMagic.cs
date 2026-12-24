using UnityEngine;
using HommClone.Spells;

namespace HommClone.Creatures
{
    /// <summary>
    /// Whether a lasting effect is magic, which other magic can remove. Poison, wounds and rage are not.
    /// </summary>
    public enum EffectNature : byte { Mundane, Blessing, Curse }

    /// <summary>
    /// Numbers of one spell that does not deal damage. `amounts` holds one value for each SpellMastery.
    /// </summary>
    public sealed class EffectSpellData
    {
        public readonly SpellId id;
        public readonly string name;
        public readonly int level;
        public readonly int manaCost;
        public readonly SpellEffectKind kind;
        public readonly string massPerk; // Lets a hero cast it on many stacks for twice the mana; empty if nothing does
        public readonly SpellShape massShape;
        public readonly string description;
        public readonly SpellShape shape; // Of the version for one stack, or of a spell cast at tiles
        public readonly int[] amounts;
        public readonly int[] perPower; // Added to the amounts for each point of Spell Power; null if nothing is

        public EffectSpellData(SpellId id, string name, int level, int manaCost, SpellEffectKind kind, string description, SpellShape shape, int[] amounts, int[] perPower = null)
            : this(id, name, level, manaCost, kind, "", description, amounts)
        {
            this.shape = shape;
            this.perPower = perPower;
        }

        public EffectSpellData(SpellId id, string name, int level, int manaCost, SpellEffectKind kind, string massPerk, string description, int[] amounts,
            SpellShape massShape = SpellShape.Army)
        {
            this.id = id;
            this.name = name;
            this.level = level;
            this.manaCost = manaCost;
            this.kind = kind;
            this.massPerk = massPerk;
            this.massShape = massShape;
            this.description = description;
            this.amounts = amounts;
        }
    }

    /// <summary>
    /// Rules of Light Magic and of removing magic. The numbers of its damaging spells are with those of all others.
    /// </summary>
    public static partial class CombatRules
    {
        public const string MasterOfBlessings = "master_of_blessings";
        public const string MasterOfWrath = "master_of_wrath";
        public const string MasterOfAbjuration = "master_of_abjuration";
        public const int SureDispel = 1000;          // Base chance of a dispel that never fails
        private const int DispelChancePerLevel = 3;
        private const int VengeancePowerOffset = 7;

        /// <summary>
        /// In the order of their SpellIds, which follow those of the damaging spells.
        /// </summary>
        private static readonly EffectSpellData[] LightSpells =
        {
            new EffectSpellData(SpellId.DivineStrength, "Divine Strength", 1, 4, SpellEffectKind.Blessing, MasterOfBlessings,
                "Raises the minimum damage of a friendly stack.", new[] { 50, 65, 80, 100 }),
            new EffectSpellData(SpellId.Haste, "Haste", 1, 4, SpellEffectKind.Blessing, MasterOfWrath,
                "Raises the Initiative of a friendly stack.", new[] { 10, 20, 30, 40 }),
            new EffectSpellData(SpellId.Endurance, "Endurance", 2, 6, SpellEffectKind.Blessing, MasterOfAbjuration,
                "Raises the Defense of a friendly stack.", new[] { 3, 6, 9, 12 }),
            new EffectSpellData(SpellId.Cleansing, "Cleansing", 2, 10, SpellEffectKind.Cleansing, MasterOfBlessings,
                "Removes harmful magic from a friendly stack, or helpful magic from an enemy.", new[] { 40, 60, 80, 100 }, SpellShape.Square4),
            new EffectSpellData(SpellId.Regeneration, "Regeneration", 2, 8, SpellEffectKind.Regeneration, "",
                "Heals a living friendly stack at the start of its turns, and revives its fallen.", new[] { 1, 2, 3, 4 }),
            new EffectSpellData(SpellId.RighteousMight, "Righteous Might", 3, 6, SpellEffectKind.Blessing, MasterOfWrath,
                "Raises the Attack of a friendly stack.", new[] { 3, 6, 9, 12 }),
            new EffectSpellData(SpellId.DeflectMissile, "Deflect Missile", 3, 6, SpellEffectKind.Blessing, MasterOfAbjuration,
                "Shields a friendly stack from ranged attacks.", new[] { 25, 40, 55, 70 }),
            new EffectSpellData(SpellId.MagicalImmunity, "Magical Immunity", 4, 7, SpellEffectKind.Immunity, "",
                "Frees a friendly stack from all magic, good and bad, and makes it immune to spells.", new[] { 2, 3, 4, 5 }),
            new EffectSpellData(SpellId.Teleportation, "Teleportation", 4, 8, SpellEffectKind.Teleportation, "",
                "Takes a friendly stack to any free place on the battlefield.", new[] { 0, 0, 0, 0 }),
            new EffectSpellData(SpellId.Resurrection, "Resurrection", 5, 15, SpellEffectKind.Resurrection, "",
                "Heals a friendly stack and revives its fallen for good, but every cast weakens its health.", new[] { 20, 40, 60, 240 })
        };
        private static readonly int[] ResurrectionPower = { 5, 10, 15, 30 };

        /// <summary>
        /// Rules of a spell that deals no damage, or null if it does.
        /// </summary>
        public static EffectSpellData GetEffectSpell(SpellId id)
        {
            int index = (int)id - DamageSpells.Length;
            if (index < 0) return null;
            if (index < LightSpells.Length) return LightSpells[index];
            if (id < SpellId.FistOfWrath) return DarkSpells[index - LightSpells.Length];
            index = (int)id - (int)SpellId.RaiseDead;
            return index < 0 ? null : SummoningSpells[index];
        }

        public static bool IsLightSpell(SpellId id) => (int)id >= DamageSpells.Length && (int)id < DamageSpells.Length + LightSpells.Length;

        // --- Blessings ---

        /// <summary>
        /// Strength of a blessing: percent for Divine Strength, Haste and Deflect Missile, points for Endurance and
        /// Righteous Might, percent of one creature's health for Regeneration, spell level for Magical Immunity.
        /// </summary>
        public static int GetBlessingAmount(SpellId id, SpellMastery mastery, int spellPower)
        {
            return id == SpellId.Regeneration ? 75 + 5 * Mathf.Max(0, spellPower) : GetEffectSpell(id).amounts[(int)mastery];
        }

        /// <summary>
        /// Turns a blessing lasts.
        /// </summary>
        public static int GetBlessingTurns(SpellId id, SpellMastery mastery, int spellPower)
        {
            return id == SpellId.Regeneration ? GetEffectSpell(id).amounts[(int)mastery] : GetSpellDuration(spellPower);
        }

        /// <summary>
        /// Initiative gained from Haste, rounded to 1 decimal place.
        /// </summary>
        public static float GetHasteBonus(float initiative, int percent) => RoundToTenth(initiative * percent / 100f);

        /// <summary>
        /// Damage of a shot that Deflect Missile weakens by `percent`.
        /// </summary>
        public static int DeflectShot(int damage, int percent)
        {
            return percent == 0 ? damage : Mathf.Max(1, (int)((long)damage * (100 - percent) / 100));
        }

        /// <summary>
        /// Health that one turn of Regeneration restores.
        /// </summary>
        public static int GetRegeneratedHealth(int maxHealth, int percent) => Mathf.Max(1, maxHealth * percent / 100);

        // --- Removing magic ---

        /// <summary>
        /// Level of a creature as a caster, or against one: its tier, plus one once it is upgraded.
        /// </summary>
        public static int GetCreatureLevel(int tier, bool isUpgraded) => isUpgraded ? tier + 1 : tier;

        /// <summary>
        /// Chance in percent to remove one effect. It grows with the level of who dispels, and falls with that of who cast the effect.
        /// </summary>
        public static int GetDispelChance(int baseChance, int dispellerLevel, int casterLevel)
        {
            return Mathf.Clamp(baseChance + (dispellerLevel - casterLevel) * DispelChancePerLevel, 0, 100);
        }

        // --- Damage ---

        /// <summary>
        /// Divine Vengeance: the damage grows with the square root of the target's kills, each worth the tier of its victim.
        /// </summary>
        /// <param name="fullDamage">From GetFullSpellDamage.</param>
        public static int GetVengeanceDamage(int fullDamage, int frags) => Mathf.FloorToInt(fullDamage * Mathf.Sqrt(Mathf.Max(0, frags)));

        /// <summary>
        /// Whether holy damage hurts a creature: only the undead, demons and orcs.
        /// </summary>
        public static bool IsHarmedByHoly(CreatureTrait own) => own.Has(CreatureTrait.Undead | CreatureTrait.Demonic | CreatureTrait.RagingBlood);

        // --- Resurrection ---

        /// <summary>
        /// Health that Resurrection or Raise Dead restores.
        /// </summary>
        public static int GetResurrectedHealth(SpellId id, SpellMastery mastery, int spellPower)
        {
            if (id == SpellId.RaiseDead) return GetSummoningAmount(id, mastery, spellPower);
            return GetEffectSpell(SpellId.Resurrection).amounts[(int)mastery] + ResurrectionPower[(int)mastery] * Mathf.Max(0, spellPower);
        }

        /// <summary>
        /// Tenths of its creatures' original health that a stack loses to one cast of Resurrection or Raise Dead.
        /// </summary>
        public static int GetHealthLoss(SpellId id) => id == SpellId.RaiseDead ? RaiseDeadHealthLoss : ResurrectionHealthLoss;

        /// <summary>
        /// Health of one creature that lost some tenths of the original value to resurrections.
        /// </summary>
        public static int GetMaxHealth(int originalHealth, int healthLoss)
        {
            return healthLoss == 0 ? originalHealth : Mathf.Max(1, (originalHealth * Mathf.Max(0, 10 - healthLoss) + 5) / 10);
        }
    }
}
