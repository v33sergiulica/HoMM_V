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
    /// What a creature does when it attacks, strikes back, moves or gets hurt. Resolved once per creature type
    /// by CreatureData.CombatAbilities.
    /// </summary>
    [Flags]
    public enum CombatAbility : ulong
    {
        None = 0,

        // Depend on the tiles walked before the attack
        Jousting = 1UL << 0,
        RiderCharge = 1UL << 1,
        Agility = 1UL << 2,
        ShieldWall = 1UL << 3,
        Incinerate = 1UL << 4,

        // Extra strikes and retaliation
        DoubleAttack = 1UL << 5,
        DoubleShot = 1UL << 6,
        Cleave = 1UL << 7,
        Assault = 1UL << 8,
        BattleFrenzy = 1UL << 9,
        RangedRetaliation = 1UL << 10,
        TakeRoots = 1UL << 11,
        StrikeAndReturn = 1UL << 12,

        // Damage and healing
        BladeOfSlaughter = 1UL << 13,
        VorpalSword = 1UL << 14,
        DeadlyStrike = 1UL << 15,
        LifeDrain = 1UL << 16, // Also marks the Vampires, who deal maximum damage to sleeping stacks
        ManaDrain = 1UL << 17,
        FireShield = 1UL << 18,
        MagmaShield = 1UL << 19,
        Regeneration = 1UL << 20,
        BattleRage = 1UL << 21,
        Enraged = 1UL << 22,

        // On hit
        Bash = 1UL << 23,
        WardingArrows = 1UL << 24,
        ForceArrow = 1UL << 25,
        PawStrike = 1UL << 26,
        CripplingWound = 1UL << 27,
        WeakeningStrike = 1UL << 28,
        Poison = 1UL << 29,
        StrongPoison = 1UL << 30,
        MarkOfFire = 1UL << 31,
        BearRoar = 1UL << 32,
        Torpor = 1UL << 33,

        /// <summary>The attacker's own damage depends on how far it walked.</summary>
        ChangedByWalking = Jousting | RiderCharge | Incinerate
    }

    /// <summary>
    /// One side of an attack, with every aura around it already applied to its stats.
    /// </summary>
    public readonly struct Combatant
    {
        public readonly CreatureTrait traits;
        public readonly CombatAbility abilities;
        public readonly CreatureTrait allies; // Combined traits of the adjacent friendly stacks
        public readonly bool isShooter;
        public readonly int attack;
        public readonly int defense;
        public readonly int count;
        public readonly int maxHealth;

        /// <param name="tilesMoved">Tiles walked since its last turn started, which Agility turns into Defense.</param>
        public Combatant(CreatureTrait traits, CombatAbility abilities, CreatureTrait allies, CreatureTrait enemies, bool isShooter,
            int attack, int defense, bool hasMoved, int tilesMoved, int count, int maxHealth)
        {
            this.traits = traits;
            this.abilities = abilities;
            this.allies = allies;
            this.isShooter = isShooter;
            this.attack = CombatRules.GetAttack(attack, traits, allies | enemies);
            this.defense = CombatRules.GetDefense(defense, traits, allies | enemies, hasMoved);
            if (abilities.Has(CombatAbility.Agility)) this.defense += 2 * tilesMoved;
            this.count = count;
            this.maxHealth = maxHealth;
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

        public const float MinTriggerChance = 0.05f;
        public const float MaxTriggerChance = 0.75f;
        public const float DeadlyStrikeChance = 0.25f;
        public const float LifeDrainShare = 0.5f;
        public const int HealthPerDrainedMana = 19;
        public const int MinRegeneration = 30;
        public const int MaxRegeneration = 50;
        public const int BattleRageAttack = 5;
        public const float BattleRageInitiative = 2f;
        public const int WeakeningAmount = 2;
        public const float WardingAtbLoss = 20f; // 0.2 of a full turn
        public const float CripplingSpeedLoss = 0.4f;
        public const float CripplingInitiativeLoss = 0.2f;
        public const float RoarHealthBonus = 0.1f;
        public const int EffectTurns = 2;        // Battle Rage, Crippling Wound, Mark of Fire, Bear Roar and Torpor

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

        private static readonly Dictionary<string, CombatAbility> CombatAbilitiesByKey = new Dictionary<string, CombatAbility>
        {
            { "jousting", CombatAbility.Jousting },
            { "ridercharge", CombatAbility.RiderCharge },
            { "agility", CombatAbility.Agility },
            { "shieldwall", CombatAbility.ShieldWall },
            { "incinerate", CombatAbility.Incinerate },
            { "doubleattack", CombatAbility.DoubleAttack },
            { "elvesdoubleshot", CombatAbility.DoubleShot },
            { "cleave", CombatAbility.Cleave },
            { "assault", CombatAbility.Assault },
            { "battlefrenzy", CombatAbility.BattleFrenzy },
            { "rangedretaliation", CombatAbility.RangedRetaliation },
            { "takeroots", CombatAbility.TakeRoots },
            { "strikeandreturn", CombatAbility.StrikeAndReturn },
            { "bladeofslaughter", CombatAbility.BladeOfSlaughter },
            { "vorpalsword", CombatAbility.VorpalSword },
            { "deadlystrike", CombatAbility.DeadlyStrike },
            { "lifedrain", CombatAbility.LifeDrain },
            { "manadrain", CombatAbility.ManaDrain },
            { "fireshield", CombatAbility.FireShield },
            { "magmashield", CombatAbility.MagmaShield },
            { "regeneration", CombatAbility.Regeneration },
            { "battlerage", CombatAbility.BattleRage },
            { "enraged", CombatAbility.Enraged },
            { "bash", CombatAbility.Bash },
            { "wardingarrows", CombatAbility.WardingArrows },
            { "forcearrow", CombatAbility.ForceArrow },
            { "pawstrike", CombatAbility.PawStrike },
            { "cripplingwound", CombatAbility.CripplingWound },
            { "weakeningstrike", CombatAbility.WeakeningStrike },
            { "poisonousattack", CombatAbility.Poison },
            { "markoffire", CombatAbility.MarkOfFire },
            { "bearroar", CombatAbility.BearRoar },
            { "torpor", CombatAbility.Torpor }
        };

        /// <summary>
        /// Trait granted by an ability with this name, already reduced to lowercase letters and digits.
        /// </summary>
        public static CreatureTrait GetTraitForAbility(string normalizedName)
        {
            return TraitsByAbilityKey.TryGetValue(normalizedName, out CreatureTrait trait) ? trait : CreatureTrait.None;
        }

        /// <summary>
        /// Combat ability with this name, already reduced to lowercase letters and digits.
        /// </summary>
        public static CombatAbility GetCombatAbility(string normalizedName)
        {
            return CombatAbilitiesByKey.TryGetValue(normalizedName, out CombatAbility ability) ? ability : CombatAbility.None;
        }

        public static bool Has(this CreatureTrait traits, CreatureTrait any) => (traits & any) != 0;
        public static bool Has(this CombatAbility abilities, CombatAbility any) => (abilities & any) != 0;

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

        /// <summary>
        /// Direction of a one-tile push straight away from the attacker, or diagonally when that is closer.
        /// </summary>
        public static Vector2Int GetPushStep(Vector2Int attacker, bool isAttackerLarge, Vector2Int target, bool isTargetLarge)
        {
            Vector2Int offset = GetCentreOffset(attacker, isAttackerLarge, target, isTargetLarge);
            int width = Mathf.Abs(offset.x);
            int height = Mathf.Abs(offset.y);
            return new Vector2Int(2 * width >= height ? Math.Sign(offset.x) : 0, 2 * height >= width ? Math.Sign(offset.y) : 0);
        }

        /// <summary>
        /// Whether a stack touches the front half of a creature facing its target. For a 2x2 creature that is
        /// 6 tiles: the row of 4 ahead of it and one on each side.
        /// </summary>
        public static bool IsInFront(Vector2Int creature, bool isLarge, Vector2Int target, bool isTargetLarge, Vector2Int other, bool isOtherLarge)
        {
            if (GetFootprintDistance(creature, isLarge, other, isOtherLarge) > 1) return false;
            Vector2Int facing = GetCentreOffset(creature, isLarge, target, isTargetLarge);
            int span = isLarge ? 1 : 0;
            int otherSpan = isOtherLarge ? 1 : 0;
            if (Mathf.Abs(facing.x) > Mathf.Abs(facing.y))
            {
                return facing.x > 0 ? other.x + otherSpan >= creature.x + span : other.x <= creature.x;
            }
            return facing.y > 0 ? other.y + otherSpan >= creature.y + span : other.y <= creature.y;
        }

        /// <summary>
        /// Distance between two footprint centres, in half tiles.
        /// </summary>
        private static Vector2Int GetCentreOffset(Vector2Int from, bool isFromLarge, Vector2Int to, bool isToLarge)
        {
            int span = (isToLarge ? 1 : 0) - (isFromLarge ? 1 : 0);
            return new Vector2Int(2 * (to.x - from.x) + span, 2 * (to.y - from.y) + span);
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
        /// Damage of a melee strike after walking `tilesWalked` tiles. Shooters deal half damage unless an ability
        /// lifts the penalty.
        /// </summary>
        public static int GetMeleeDamage(int rawDamage, in Combatant attacker, in Combatant target, int tilesWalked)
        {
            if (attacker.isShooter && !attacker.traits.Has(CreatureTrait.NoMeleePenalty | CreatureTrait.RangePenalty)) rawDamage = Halve(rawDamage);

            int defense = target.defense;
            if (tilesWalked == 0)
            {
                if (attacker.abilities.Has(CombatAbility.Incinerate)) rawDamage = rawDamage * 3 / 2;
            }
            else
            {
                if (attacker.abilities.Has(CombatAbility.Jousting)) rawDamage = rawDamage * (20 + tilesWalked) / 20;
                if (target.abilities.Has(CombatAbility.ShieldWall)) rawDamage = Mathf.Max(1, rawDamage * (10 - Mathf.Min(9, tilesWalked)) / 10);
                if (attacker.abilities.Has(CombatAbility.RiderCharge) && defense > 0 && !target.traits.Has(CreatureTrait.Armoured))
                {
                    defense = defense * Mathf.Max(0, 5 - tilesWalked) / 5;
                }
            }
            return GetHandToHandDamage(rawDamage, attacker, target, defense);
        }

        /// <summary>
        /// Damage of a melee strike back, which never suffers the melee penalty. Battle Frenzy makes each one
        /// 1.5 times stronger than the one before.
        /// </summary>
        public static int GetRetaliationDamage(int rawDamage, in Combatant attacker, in Combatant target, int earlierRetaliations)
        {
            if (attacker.abilities.Has(CombatAbility.BattleFrenzy))
            {
                for (int i = Mathf.Min(earlierRetaliations, 10); i > 0; i--) rawDamage = rawDamage * 3 / 2;
            }
            return GetHandToHandDamage(rawDamage, attacker, target, target.defense);
        }

        private static int GetHandToHandDamage(int rawDamage, in Combatant attacker, in Combatant target, int defense)
        {
            int damage = ScaleDamage(rawDamage, attacker.attack + GetGiantSlayerBonus(attacker, target), defense + GetGiantSlayerBonus(target, attacker));
            if (attacker.abilities.Has(CombatAbility.BladeOfSlaughter)) damage += 2 * target.count;
            if (attacker.abilities.Has(CombatAbility.VorpalSword)) damage += target.maxHealth;
            return damage;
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
            if (attacker.abilities.Has(CombatAbility.ForceArrow) && defense > 0) defense -= defense / 2;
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

        /// <summary>
        /// Attackers nobody can strike back at, besides those with No Enemy Retaliation: Incinerate from a standing start.
        /// </summary>
        public static bool PreventsRetaliation(CombatAbility attacker, int tilesWalked)
        {
            return attacker.Has(CombatAbility.Incinerate) && tilesWalked == 0;
        }

        /// <summary>
        /// Defense gained by Defend until the next turn. Take Roots raises it to half the stack's Defense, or all of
        /// it under a hero with Stand Your Ground.
        /// </summary>
        public static int GetDefendBonus(int bonus, int defense, CombatAbility own, bool hasStandYourGround)
        {
            if (!own.Has(CombatAbility.TakeRoots)) return bonus;
            return Mathf.Max(bonus, hasStandYourGround ? defense : defense / 2);
        }

        // --- Effects of a hit ---

        /// <summary>
        /// Chance of an on-hit ability to trigger, from the total health of both stacks: 25% between equals, 3% more or
        /// less for every time one of them outweighs the other, and always between 5% and 75%.
        /// </summary>
        public static float GetTriggerChance(int attackerHealth, int targetHealth)
        {
            if (attackerHealth <= 0 || targetHealth <= 0) return 0f;
            float ratio = (float)attackerHealth / targetHealth;
            float chance = ratio >= 1f ? 0.25f + 0.03f * (ratio - 1f) : 0.25f - 0.03f * (1f / ratio - 1f);
            return Mathf.Clamp(chance, MinTriggerChance, MaxTriggerChance);
        }

        /// <summary>
        /// Whether a creature's nature protects it from an on-hit ability.
        /// </summary>
        public static bool IsImmuneToHitEffect(CombatAbility ability, CreatureTrait target)
        {
            if (ability.Has(CombatAbility.Bash) && target.Has(CreatureTrait.Mechanical)) return true;
            return ability.Has(CombatAbility.Poison | CombatAbility.StrongPoison | CombatAbility.Torpor) &&
                   target.Has(CreatureTrait.Undead | CreatureTrait.Mechanical | CreatureTrait.Elemental);
        }

        /// <summary>
        /// Paw Strike triggers 5% more often for every tile walked.
        /// </summary>
        public static float GetPawStrikeChance(float triggerChance, int tilesWalked)
        {
            return Mathf.Min(MaxTriggerChance, triggerChance + 0.05f * tilesWalked);
        }

        /// <summary>
        /// Small creatures are only half as likely to resist Bear Roar.
        /// </summary>
        public static float GetRoarChance(float triggerChance, bool isTargetLarge)
        {
            return isTargetLarge ? triggerChance : 1f - (1f - triggerChance) * 0.5f;
        }

        /// <summary>
        /// Damage of a triggered Deadly Strike, which kills at least half of the stack (rounded down).
        /// </summary>
        public static int GetDeadlyStrikeDamage(int damage, int targetCount, int targetMaxHealth)
        {
            return Mathf.Max(damage, targetCount / 2 * targetMaxHealth);
        }

        /// <summary>
        /// How much a Weakening Strike takes from a stat, which never drops below 0.
        /// </summary>
        public static int GetWeakening(int stat)
        {
            return Mathf.Clamp(stat, 0, WeakeningAmount);
        }

        /// <summary>
        /// Tiles of Speed a Crippling Wound takes away.
        /// </summary>
        public static int GetCripplingSpeedLoss(int speed)
        {
            return Mathf.RoundToInt(speed * CripplingSpeedLoss);
        }

        /// <summary>
        /// Damage a poisonous hit deals on each of the target's next turns, and for how many of them.
        /// </summary>
        public static int GetPoisonDamage(CombatAbility attacker, int attackerCount, out int turns)
        {
            bool isStrong = attacker.Has(CombatAbility.StrongPoison);
            turns = isStrong ? 10 : 3;
            return isStrong ? 4 * attackerCount : attackerCount;
        }

        /// <summary>
        /// A new dose of poison only takes over if it is worth at least as much as what is left of the old one.
        /// </summary>
        public static bool ReplacesPoison(int damage, int turns, int oldDamage, int oldTurns)
        {
            return damage * turns >= oldDamage * oldTurns;
        }

        /// <summary>
        /// Fire damage a burning shield throws back at a melee attacker, out of the damage it dealt.
        /// </summary>
        public static int GetFireShieldDamage(int damageDealt, CombatAbility shield, CreatureTrait own, CreatureTrait allies, CreatureTrait enemies, float fireMark)
        {
            if (damageDealt <= 0) return 0;
            float share = shield.Has(CombatAbility.MagmaShield) ? 0.4f : 0.2f;
            return GetSpellDamage(Mathf.RoundToInt(damageDealt * share), SpellElement.Fire, own, allies, enemies, fireMark);
        }

        /// <summary>
        /// Heals the wounded top creature first, then raises fallen ones, but never beyond the starting stack size.
        /// </summary>
        public static void Heal(ref int count, ref int currentHealth, int maxHealth, int startingCount, int amount)
        {
            int health = (count - 1) * maxHealth + currentHealth;
            int healed = Mathf.Min(health + amount, startingCount * maxHealth);
            if (amount <= 0 || healed <= health) return;
            count = (healed + maxHealth - 1) / maxHealth;
            currentHealth = healed - (count - 1) * maxHealth;
        }

        /// <summary>
        /// Attack an Enraged stack gains for the rest of the battle when a friendly stack dies: 3 if both were equally
        /// strong at the start, more or less in proportion, between 1 and 10.
        /// </summary>
        public static int GetEnragedBonus(float fallenStackPower, float ownPower)
        {
            return Mathf.Clamp(Mathf.RoundToInt(3f * fallenStackPower / Mathf.Max(1f, ownPower)), 1, 10);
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
        /// so combined resistances never add up to immunity. `fireMark` is 1 under a Mark of Fire, which doubles Fire damage.
        /// </summary>
        public static int GetSpellDamage(int damage, SpellElement element, CreatureTrait own, CreatureTrait allies, CreatureTrait enemies, float fireMark)
        {
            if (IsImmuneToSpell(own, SpellEffectKind.Damage, element)) return 0;

            float share = 1f;
            if (own.Has(CreatureTrait.MagicProof25)) share *= 0.75f;
            if (own.Has(CreatureTrait.MagicProof50)) share *= 0.5f;
            if (own.Has(CreatureTrait.MagicProof75)) share *= 0.25f;
            if (own.Has(CreatureTrait.FireProof50) && element == SpellElement.Fire) share *= 0.5f;
            if ((own | allies | enemies).Has(CreatureTrait.AuraOfVulnerability) &&
                (element == SpellElement.Fire || element == SpellElement.Water || element == SpellElement.Air)) share *= 1.5f;
            if (element == SpellElement.Fire) share *= 1f + fireMark;
            return Mathf.RoundToInt(damage * share);
        }

        /// <summary>
        /// Fire damage a Searing Aura deals to an adjacent enemy when that enemy's turn starts.
        /// </summary>
        public static int GetSearingDamage(int auraStackSize, CreatureTrait own, CreatureTrait allies, CreatureTrait enemies, float fireMark)
        {
            return GetSpellDamage(10 * auraStackSize, SpellElement.Fire, own, allies, enemies, fireMark);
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
