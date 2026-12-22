using System;
using System.Collections.Generic;
using UnityEngine;
using HommClone.Spells;

namespace HommClone.Creatures
{
    /// <summary>
    /// Passive creature abilities, resolved once per creature type by CreatureData.Traits.
    /// </summary>
    [Flags]
    public enum CreatureTrait : ulong
    {
        None = 0,

        // Creature types
        Large = 1UL << 0,
        Undead = 1UL << 1,
        Mechanical = 1UL << 2,
        Elemental = 1UL << 3,
        Demonic = 1UL << 4, // No effect yet: Chain Shot must skip it, Holy Word must hit it

        // Spells
        ImmuneToMagic = 1UL << 5,
        ImmuneToMind = 1UL << 6,
        ImmuneToFire = 1UL << 7,
        ImmuneToWater = 1UL << 8,
        ImmuneToAir = 1UL << 9,
        ImmuneToEarth = 1UL << 10,
        ImmuneToSlow = 1UL << 11,
        MagicProof25 = 1UL << 12,
        MagicProof50 = 1UL << 13,
        MagicProof75 = 1UL << 14,
        FireProof50 = 1UL << 15,
        EnergyChannel = 1UL << 16,
        ManaDestroyer = 1UL << 17,
        ManaStealer = 1UL << 18,

        // Attack and defense
        MagicAttack = 1UL << 19, // Its attacks count as magical: they ignore shields and never miss Incorporeal stacks
        NoMeleePenalty = 1UL << 20,
        NoRangePenalty = 1UL << 21,
        RangePenalty = 1UL << 22,
        PreciseShot = 1UL << 23,
        GiantSlayer = 1UL << 24,
        LargeShield = 1UL << 25,
        Armoured = 1UL << 26,
        DefensiveStance = 1UL << 27,
        HoldGround = 1UL << 28,
        Incorporeal = 1UL << 29,
        Bravery = 1UL << 30,

        // Auras, which affect adjacent stacks
        ShieldAllies = 1UL << 31,
        AuraOfBravery = 1UL << 32,
        AuraOfMagicResistance = 1UL << 33,
        AuraOfVulnerability = 1UL << 34, // Fire, Ice and Lightning
        FrightfulAura = 1UL << 35,
        FesteringAura = 1UL << 36,
        SearingAura = 1UL << 37,

        /// <summary>Not alive: immune to Mind magic now, and to Poison, Blind and First Aid once those exist.</summary>
        NotLiving = Undead | Mechanical | Elemental,

        AnyAura = ShieldAllies | AuraOfBravery | AuraOfMagicResistance | AuraOfVulnerability | FrightfulAura | FesteringAura | SearingAura
    }

    /// <summary>
    /// One side of an attack, with every aura around it already applied to its stats.
    /// </summary>
    public readonly struct Combatant
    {
        public readonly CreatureTrait traits;
        public readonly CreatureTrait allies; // Combined traits of the adjacent friendly stacks
        public readonly bool isShooter;
        public readonly int attack;
        public readonly int defense;

        public Combatant(CreatureTrait traits, CreatureTrait allies, CreatureTrait enemies, bool isShooter, int attack, int defense, bool hasMoved)
        {
            this.traits = traits;
            this.allies = allies;
            this.isShooter = isShooter;
            this.attack = CombatRules.GetAttack(attack, traits, allies | enemies);
            this.defense = CombatRules.GetDefense(defense, traits, allies | enemies, hasMoved);
        }
    }

    /// <summary>
    /// Combat arithmetic shared by the real battle and the AI's simulation, so that both always agree.
    /// Neighbours are passed as the combined traits of adjacent stacks: several identical auras never add up.
    /// </summary>
    public static class CombatRules
    {
        public const int FullDamageRange = 6;   // Shots beyond this many tiles deal half damage
        public const int PreciseShotRange = 2;
        public const int MinMorale = -3;
        public const float IncorporealMissChance = 0.5f;
        public const float SpellResistChance = 0.3f;
        private const int MaxIncorporealStreak = 2;

        private static readonly Dictionary<string, CreatureTrait> TraitsByAbilityKey = new Dictionary<string, CreatureTrait>
        {
            { "undead", CreatureTrait.Undead },
            { "mechanical", CreatureTrait.Mechanical },
            { "elemental", CreatureTrait.Elemental },
            { "demonic", CreatureTrait.Demonic },
            { "immunetomagic", CreatureTrait.ImmuneToMagic },
            { "immunetomindcontrol", CreatureTrait.ImmuneToMind },
            { "immunetomind", CreatureTrait.ImmuneToMind },
            { "immunetomindmagic", CreatureTrait.ImmuneToMind },
            { "immunetofire", CreatureTrait.ImmuneToFire },
            { "immunetowater", CreatureTrait.ImmuneToWater },
            { "immunetoair", CreatureTrait.ImmuneToAir },
            { "immunetoearth", CreatureTrait.ImmuneToEarth },
            { "immunetoslow", CreatureTrait.ImmuneToSlow },
            { "magicproof25", CreatureTrait.MagicProof25 },
            { "magicproof50", CreatureTrait.MagicProof50 },
            { "magicproof75", CreatureTrait.MagicProof75 },
            { "fireproof50", CreatureTrait.FireProof50 },
            { "energychannel", CreatureTrait.EnergyChannel },
            { "manadestroyer", CreatureTrait.ManaDestroyer },
            { "manastealer", CreatureTrait.ManaStealer },
            { "magicattack", CreatureTrait.MagicAttack },
            { "nomeleepenalty", CreatureTrait.NoMeleePenalty },
            { "norangepenalty", CreatureTrait.NoRangePenalty },
            { "rangepenalty", CreatureTrait.RangePenalty },
            { "preciseshot", CreatureTrait.PreciseShot },
            { "giantslayer", CreatureTrait.GiantSlayer },
            { "largeshield", CreatureTrait.LargeShield },
            { "armoured", CreatureTrait.Armoured },
            { "defensivestance", CreatureTrait.DefensiveStance },
            { "holdground", CreatureTrait.HoldGround },
            { "incorporeal", CreatureTrait.Incorporeal },
            { "bravery", CreatureTrait.Bravery },
            { "shieldallies", CreatureTrait.ShieldAllies },
            { "auraofbravery", CreatureTrait.AuraOfBravery },
            { "auraofmagicresistance", CreatureTrait.AuraOfMagicResistance },
            { "auraoffireicelightningvulnerability", CreatureTrait.AuraOfVulnerability },
            { "frightfulaura", CreatureTrait.FrightfulAura },
            { "festeringaura", CreatureTrait.FesteringAura },
            { "searingaura", CreatureTrait.SearingAura }
        };

        /// <summary>
        /// Trait granted by an ability with this name, already reduced to lowercase letters and digits.
        /// </summary>
        public static CreatureTrait GetTraitForAbility(string normalizedName)
        {
            return TraitsByAbilityKey.TryGetValue(normalizedName, out CreatureTrait trait) ? trait : CreatureTrait.None;
        }

        public static bool Has(this CreatureTrait traits, CreatureTrait any) => (traits & any) != 0;

        // --- Board geometry ---

        /// <summary>
        /// Tiles between the closest parts of two footprints: 1 when they touch, diagonally included.
        /// </summary>
        public static int GetFootprintDistance(Vector2Int originA, bool isLargeA, Vector2Int originB, bool isLargeB)
        {
            int spanA = isLargeA ? 1 : 0;
            int spanB = isLargeB ? 1 : 0;
            int dx = Mathf.Max(0, Mathf.Max(originB.x - originA.x - spanA, originA.x - originB.x - spanB));
            int dy = Mathf.Max(0, Mathf.Max(originB.y - originA.y - spanA, originA.y - originB.y - spanB));
            return Mathf.Max(dx, dy);
        }

        // --- Stats ---

        public static int GetAttack(int attack, CreatureTrait own, CreatureTrait neighbours)
        {
            return neighbours.Has(CreatureTrait.FesteringAura) && !own.Has(CreatureTrait.Undead) ? attack - 3 : attack;
        }

        public static int GetDefense(int defense, CreatureTrait own, CreatureTrait neighbours, bool hasMoved)
        {
            if (own.Has(CreatureTrait.DefensiveStance) && !hasMoved) defense += 5;
            if (neighbours.Has(CreatureTrait.FesteringAura) && !own.Has(CreatureTrait.Undead | CreatureTrait.Armoured)) defense -= 2;
            return defense;
        }

        public static int GetMorale(int morale, CreatureTrait own, CreatureTrait allies, CreatureTrait enemies)
        {
            if (own.Has(CreatureTrait.Undead | CreatureTrait.Mechanical)) return 0;
            if (enemies.Has(CreatureTrait.FrightfulAura)) morale -= 3;
            if ((allies | enemies).Has(CreatureTrait.FesteringAura)) morale -= 1;
            if (own.Has(CreatureTrait.Bravery) || (own | allies).Has(CreatureTrait.AuraOfBravery)) return Mathf.Max(1, morale);
            return Mathf.Max(MinMorale, morale);
        }

        // --- Attacks ---

        public static bool HasRangePenalty(CreatureTrait shooter, int distance)
        {
            return shooter.Has(CreatureTrait.RangePenalty) || (distance > FullDamageRange && !shooter.Has(CreatureTrait.NoRangePenalty));
        }

        /// <summary>
        /// Damage of a melee strike. Shooters deal half damage unless an ability lifts the penalty.
        /// </summary>
        public static int GetMeleeDamage(int rawDamage, in Combatant attacker, in Combatant target)
        {
            if (attacker.isShooter && !attacker.traits.Has(CreatureTrait.NoMeleePenalty | CreatureTrait.RangePenalty)) rawDamage = Halve(rawDamage);
            return GetRetaliationDamage(rawDamage, attacker, target);
        }

        /// <summary>
        /// Damage of a strike back, which never suffers the melee penalty.
        /// </summary>
        public static int GetRetaliationDamage(int rawDamage, in Combatant attacker, in Combatant target)
        {
            return ScaleDamage(rawDamage, attacker.attack + GetGiantSlayerBonus(attacker, target), target.defense + GetGiantSlayerBonus(target, attacker));
        }

        /// <summary>
        /// Damage of a shot. `distance` decides the range penalty, `footprintDistance` Precise Shot.
        /// </summary>
        public static int GetShotDamage(int rawDamage, in Combatant attacker, in Combatant target, int distance, int footprintDistance)
        {
            if (HasRangePenalty(attacker.traits, distance)) rawDamage = Halve(rawDamage);

            bool isShielded = target.traits.Has(CreatureTrait.LargeShield) || target.allies.Has(CreatureTrait.ShieldAllies);
            if (isShielded && !attacker.traits.Has(CreatureTrait.MagicAttack)) rawDamage = Halve(rawDamage);

            int defense = target.defense + GetGiantSlayerBonus(target, attacker);
            if (attacker.traits.Has(CreatureTrait.PreciseShot) && footprintDistance <= PreciseShotRange) defense = Mathf.Min(0, defense);
            return ScaleDamage(rawDamage, attacker.attack + GetGiantSlayerBonus(attacker, target), defense);
        }

        /// <summary>
        /// Damage of a sideline hero's strike: 10 per point of Attack. It is neither a shot nor magical.
        /// </summary>
        public static int GetHeroStrikeDamage(int heroAttack, int targetDefense)
        {
            return ScaleDamage(10 * heroAttack, heroAttack, targetDefense);
        }

        private static int GetGiantSlayerBonus(in Combatant fighter, in Combatant opponent)
        {
            return fighter.traits.Has(CreatureTrait.GiantSlayer) && opponent.traits.Has(CreatureTrait.Large) ? 4 : 0;
        }

        private static int Halve(int damage) => Mathf.Max(1, damage / 2);

        /// <summary>
        /// Scales damage with a piecewise Attack/Defense formula, which prevents scaling issues at extreme stat differences.
        /// </summary>
        private static int ScaleDamage(int rawDamage, int attack, int defense)
        {
            float y = (defense - attack) / 100f;
            float multiplier;
            switch ((int)(y * 100))
            {
                case < -120: multiplier = 4.4f - y / 2f; break;
                case < -100: multiplier = 3.8f - y; break;
                case < -60: multiplier = 1.8f - 3f * y; break;
                case < -20: multiplier = 1.2f - 4f * y; break;
                case < 0: multiplier = 1f - 5f * y; break;
                case < 20: multiplier = 1f - 2f * y; break;
                case < 40: multiplier = 0.9f - 1.5f * y; break;
                case < 60: multiplier = 0.4f - y / 4f; break;
                case < 85: multiplier = 0.37f - y / 5f; break;
                default: multiplier = 0.17f / y; break;
            }
            return Mathf.Max(1, (int)(rawDamage * multiplier));
        }

        // --- Incorporeal ---

        public static bool CanMiss(CreatureTrait attacker, CreatureTrait target)
        {
            return target.Has(CreatureTrait.Incorporeal) && !attacker.Has(CreatureTrait.MagicAttack);
        }

        /// <summary>
        /// Decides one attack on an Incorporeal stack from a 0..1 roll. `streak` counts the hits (positive) or misses
        /// (negative) in a row across the whole battle; after two of a kind the next one is always the opposite.
        /// </summary>
        public static bool RollMiss(float roll, ref int streak)
        {
            bool isMiss = streak >= MaxIncorporealStreak || (streak > -MaxIncorporealStreak && roll < IncorporealMissChance);
            streak = isMiss ? Mathf.Min(0, streak) - 1 : Mathf.Max(0, streak) + 1;
            return isMiss;
        }

        // --- Magic ---

        public static bool IsImmuneToSpell(CreatureTrait own, SpellEffectKind kind, SpellElement element)
        {
            if (own.Has(CreatureTrait.ImmuneToMagic)) return true;
            if (kind == SpellEffectKind.Slow) return own.Has(CreatureTrait.ImmuneToSlow);
            if (kind != SpellEffectKind.Damage) return false;
            switch (element)
            {
                case SpellElement.Fire: return own.Has(CreatureTrait.ImmuneToFire);
                case SpellElement.Water: return own.Has(CreatureTrait.ImmuneToWater);
                case SpellElement.Air: return own.Has(CreatureTrait.ImmuneToAir);
                case SpellElement.Earth: return own.Has(CreatureTrait.ImmuneToEarth);
                default: return false;
            }
        }

        /// <summary>
        /// Whether an Aura of Magic Resistance gives the stack a chance to shrug off the whole spell.
        /// Friendly effects always work; damage can be resisted no matter who casts it.
        /// </summary>
        public static bool CanResistSpell(SpellEffectKind kind, CreatureTrait own, CreatureTrait allies)
        {
            return (kind == SpellEffectKind.Damage || kind == SpellEffectKind.Slow) && (own | allies).Has(CreatureTrait.AuraOfMagicResistance);
        }

        /// <summary>
        /// Spell damage left after resistances and vulnerabilities. Each one applies to what the others left over,
        /// so combined resistances never add up to immunity.
        /// </summary>
        public static int GetSpellDamage(int damage, SpellElement element, CreatureTrait own, CreatureTrait allies, CreatureTrait enemies)
        {
            if (IsImmuneToSpell(own, SpellEffectKind.Damage, element)) return 0;

            float share = 1f;
            if (own.Has(CreatureTrait.MagicProof25)) share *= 0.75f;
            if (own.Has(CreatureTrait.MagicProof50)) share *= 0.5f;
            if (own.Has(CreatureTrait.MagicProof75)) share *= 0.25f;
            if (own.Has(CreatureTrait.FireProof50) && element == SpellElement.Fire) share *= 0.5f;
            if ((own | allies | enemies).Has(CreatureTrait.AuraOfVulnerability) &&
                (element == SpellElement.Fire || element == SpellElement.Water || element == SpellElement.Air)) share *= 1.5f;
            return Mathf.RoundToInt(damage * share);
        }

        /// <summary>
        /// Fire damage a Searing Aura deals to an adjacent enemy when that enemy's turn starts.
        /// </summary>
        public static int GetSearingDamage(int auraStackSize, CreatureTrait own, CreatureTrait allies, CreatureTrait enemies)
        {
            return GetSpellDamage(10 * auraStackSize, SpellElement.Fire, own, allies, enemies);
        }

        /// <summary>
        /// Mana a hero pays for a spell: 25% less, rounded down, while a living stack channels energy.
        /// </summary>
        public static int GetHeroSpellCost(int manaCost, bool hasEnergyChannel)
        {
            return hasEnergyChannel ? manaCost * 3 / 4 : manaCost;
        }

        /// <summary>
        /// Enemy hero mana removed by Mana Destroyer and Mana Stealer: a quarter of the stack size, rounded half up.
        /// </summary>
        public static int GetManaRaid(int stackSize) => (stackSize + 2) / 4;
    }
}
