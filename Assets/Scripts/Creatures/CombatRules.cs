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
        Demonic = 1UL << 4, // Safe from Chain Shot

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
        MagicAttack = 1UL << 19, // Its attacks count as magical (they ignore shields and never miss Incorporeal stacks), and its shots hit everyone on their way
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
        DampenMagic = 1UL << 38,

        RagingBlood = 1UL << 39, // Orcs, who are hurt by holy magic

        ImmuneToWeakness = 1UL << 40,
        ImmuneToBlind = 1UL << 41,
        ImmuneToFrenzy = 1UL << 42,
        ImmuneToPuppetMaster = 1UL << 43,

        Object = 1UL << 44,       // Crystal, barrier or hive that a spell put on the battlefield
        BladeBarrier = 1UL << 45, // Hardly harmed by shots and magic, and strikes back at whoever hits it in melee

        ChildOfTheLight = 1UL << 46, // Shares in every blessing that anybody casts

        /// <summary>Not alive: immune to Mind magic and Regeneration.</summary>
        NotLiving = Undead | Mechanical | Elemental | Object,

        AnyAura = ShieldAllies | AuraOfBravery | AuraOfMagicResistance | AuraOfVulnerability | FrightfulAura | FesteringAura | SearingAura | DampenMagic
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

        // Melee attacks that hit more than their target
        FireBreath = 1UL << 34,       // Also Acid Breath
        ChampionCharge = 1UL << 35,
        SprayAttack = 1UL << 36,      // 3 adjacent tiles, also the Three-headed Attack of hell hounds
        Whirlwind = 1UL << 37,        // 6 front tiles, also the Three-headed Attack of the Hydra
        SixHeadedAttack = 1UL << 38,  // Every adjacent tile
        WarDance = 1UL << 39,
        WeakSideHits = 1UL << 40,     // Firehound: everyone but the target takes 75% damage
        StormStrike = 1UL << 41,
        Flamewave = 1UL << 42,
        PrismaticBreath = 1UL << 43,
        LiquidFlame = 1UL << 44,

        // Shots that hit more than their target
        DeathCloud = 1UL << 45,
        ChainShot = 1UL << 46,
        Crossfire = 1UL << 47,

        // Reactions and teamwork
        AcidBlood = 1UL << 48,
        EntanglingRoots = 1UL << 49,
        LizardBite = 1UL << 50,
        PackHunter = 1UL << 51,
        WheelingAttack = 1UL << 52,

        // Magic cast with a blow, see CombatRules.HitSpells
        CursingAttack = 1UL << 53,
        BlindingAttack = 1UL << 54,
        HexingAttack = 1UL << 55,
        SorrowStrike = 1UL << 56,
        WhipStrike = 1UL << 57,
        Purge = 1UL << 58, // Removes one blessing instead

        MeleeArea = FireBreath | ChampionCharge | SprayAttack | Whirlwind | SixHeadedAttack | WarDance | StormStrike | Flamewave | PrismaticBreath,
        ShotArea = DeathCloud | ChainShot | Crossfire,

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
        public readonly CreatureTrait enemies;
        public readonly bool isShooter;
        public readonly int attack;
        public readonly int defense;
        public readonly int count;
        public readonly int maxHealth;
        public readonly int frostbite; // Extra physical damage it takes, in percent
        public readonly int deflection; // Ranged damage that Deflect Missile keeps off, in percent
        public readonly int steadyLuck; // Luck in a balanced battle, 0 in others, where Luck is a chance

        /// <param name="tilesMoved">Tiles walked since its last turn started, which Agility turns into Defense.</param>
        /// <param name="armourBurn">1 while fire has softened its armour.</param>
        public Combatant(CreatureTrait traits, CombatAbility abilities, CreatureTrait allies, CreatureTrait enemies, bool isShooter,
            int attack, int defense, bool hasMoved, int tilesMoved, int count, int maxHealth, float armourBurn, int frostbite, int deflection, int steadyLuck)
        {
            this.traits = traits;
            this.abilities = abilities;
            this.allies = allies;
            this.enemies = enemies;
            this.isShooter = isShooter;
            this.attack = CombatRules.GetAttack(Mathf.Max(0, attack), traits, allies | enemies);
            this.defense = CombatRules.GetDefense(Mathf.Max(0, defense), traits, allies | enemies, hasMoved);
            if (abilities.Has(CombatAbility.Agility)) this.defense += 2 * tilesMoved;
            this.defense = CombatRules.GetBurntDefense(this.defense, armourBurn);
            this.count = count;
            this.maxHealth = maxHealth;
            this.frostbite = frostbite;
            this.deflection = deflection;
            this.steadyLuck = steadyLuck;
        }
    }

    /// <summary>
    /// One attack, as the rules for areas see it.
    /// </summary>
    public struct AttackArea
    {
        public const int AnySide = 2;

        public CreatureTrait traits;
        public CombatAbility abilities;
        public bool isMelee;
        public Vector2Int attacker;
        public bool isAttackerLarge;
        public Vector2Int target;
        public bool isTargetLarge;
        public int tilesWalked;
        public int luck;

        // Random parts. A battle rolls them first; previews and the AI keep the chance of every outcome.
        public float flamewaveChance;
        public int breathSide;  // Prismatic Breath: -1, 0 or 1 once rolled, otherwise AnySide
        public int breathTiles; // Prismatic Breath: 1 to 5 once rolled, target included
    }

    /// <summary>
    /// A stack that an attack on somebody else may also hit.
    /// </summary>
    public struct AreaStack
    {
        public Vector2Int position;
        public bool isLarge;
        public bool isAlive;
        public bool isFriendly; // To the attacker
        public CreatureTrait traits;

        // Results
        public float share;  // Part of the attack's damage it takes, 0 if it is not hit
        public float chance; // Chance of being hit at all
    }

    /// <summary>
    /// Burning ground left by Liquid Flame Breath and Firewalls. Time is measured in ticks of the ATB timeline. Every tile
    /// remembers only the newest fire, and whoever stands in several of them takes the strongest.
    /// </summary>
    public sealed class FireGround
    {
        /// <summary>
        /// The fire that burns a stack; without damage if none does.
        /// </summary>
        public struct Flame
        {
            public int damage;   // Before resistances
            public bool isWall;
            public int meltTurns; // How long it softens the armour, 0 if it does not
            public int casterLevel;
        }

        private readonly int _width;
        private readonly int _height;
        private readonly Flame[] _flames;
        private readonly float[] _ticksLeft;
        private int _burningTiles;
        private int _wallTiles;

        public FireGround(int width, int height)
        {
            _width = width;
            _height = height;
            _flames = new Flame[width * height];
            _ticksLeft = new float[width * height];
        }

        public bool IsEmpty => _burningTiles == 0;
        public bool HasWalls => _wallTiles > 0;
        public bool IsBurning(Vector2Int tile) => _burningTiles > 0 && _flames[tile.x + tile.y * _width].damage > 0;

        public void Ignite(Vector2Int origin, bool isLarge, int damage, float ticks)
        {
            int span = isLarge ? 1 : 0;
            for (int y = origin.y; y <= origin.y + span; y++)
            {
                for (int x = origin.x; x <= origin.x + span; x++) SetFlame(x + y * _width, new Flame { damage = damage }, ticks);
            }
        }

        /// <summary>
        /// Raises a Firewall. Whatever sticks out of the battlefield is lost.
        /// </summary>
        public void RaiseWall(Vector2Int centre, bool isTurned, int damage, int meltTurns, int casterLevel, float ticks)
        {
            for (int side = -1; side <= 1; side++)
            {
                int x = centre.x + (isTurned ? 0 : side);
                int y = centre.y + (isTurned ? side : 0);
                if (x < 0 || y < 0 || x >= _width || y >= _height) continue;
                SetFlame(x + y * _width, new Flame { damage = damage, isWall = true, meltTurns = meltTurns, casterLevel = casterLevel }, ticks);
            }
        }

        private void SetFlame(int cell, in Flame flame, float ticks)
        {
            if (_flames[cell].damage > 0) _burningTiles--;
            if (_flames[cell].isWall) _wallTiles--;
            if (flame.damage > 0) _burningTiles++;
            if (flame.isWall) _wallTiles++;
            _flames[cell] = flame;
            _ticksLeft[cell] = ticks;
        }

        public void Advance(float ticks)
        {
            if (_burningTiles == 0) return;
            for (int cell = 0; cell < _flames.Length; cell++)
            {
                if (_flames[cell].damage == 0) continue;
                _ticksLeft[cell] -= ticks;
                if (_ticksLeft[cell] <= 0.001f) SetFlame(cell, default, 0f);
            }
        }

        /// <summary>
        /// The fire waiting for a stack that stands here at the end of its turn.
        /// </summary>
        /// <param name="onlyWalls">Ignores everything but Firewalls, which also burn a stack that waits.</param>
        public Flame GetFlame(Vector2Int origin, bool isLarge, bool onlyWalls = false)
        {
            return FindFlame(origin, isLarge, onlyWalls, CombatRules.OffBoard, false);
        }

        /// <summary>
        /// The Firewall that burns a stack for stepping from one tile to another. Tiles it already stood on do not count.
        /// </summary>
        public Flame GetWallAhead(Vector2Int from, Vector2Int to, bool isLarge) => FindFlame(to, isLarge, true, from, isLarge);

        private Flame FindFlame(Vector2Int origin, bool isLarge, bool onlyWalls, Vector2Int ignored, bool isIgnoredLarge)
        {
            Flame hottest = default;
            if (_burningTiles == 0 || origin.x < 0 || (onlyWalls && _wallTiles == 0)) return hottest; // Nobody in the air gets burnt
            int span = isLarge ? 1 : 0;
            for (int y = origin.y; y <= origin.y + span; y++)
            {
                for (int x = origin.x; x <= origin.x + span; x++)
                {
                    Flame flame = _flames[x + y * _width];
                    if (flame.damage <= hottest.damage || (onlyWalls && !flame.isWall)) continue;
                    if (CombatRules.GetFootprintDistance(ignored, isIgnoredLarge, new Vector2Int(x, y), false) > 0) hottest = flame;
                }
            }
            return hottest;
        }

        public void CopyFrom(FireGround source)
        {
            if (_burningTiles == 0 && source._burningTiles == 0) return;
            Array.Copy(source._flames, _flames, _flames.Length);
            Array.Copy(source._ticksLeft, _ticksLeft, _ticksLeft.Length);
            _burningTiles = source._burningTiles;
            _wallTiles = source._wallTiles;
        }
    }

    /// <summary>
    /// Combat arithmetic shared by the real battle and the AI's simulation, so that both always agree.
    /// Neighbours are passed as the combined traits of adjacent stacks: several identical auras never add up.
    /// </summary>
    public static partial class CombatRules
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
        public const int FlamewaveRows = 5;
        public const int PrismaticTiles = 5;     // At most, target included
        public const int ChainShotHops = 3;
        public const float LizardBiteShare = 0.5f;
        public const float WheelingShare = 0.25f;
        public const float AcidBloodShare = 0.25f;

        private static readonly Dictionary<string, CreatureTrait> TraitsByAbilityKey = new Dictionary<string, CreatureTrait>
        {
            { "undead", CreatureTrait.Undead },
            { "mechanical", CreatureTrait.Mechanical },
            { "elemental", CreatureTrait.Elemental },
            { "demonic", CreatureTrait.Demonic },
            { "ragingblood", CreatureTrait.RagingBlood },
            { "orcishblood", CreatureTrait.RagingBlood },
            { "immunetomagic", CreatureTrait.ImmuneToMagic },
            { "immunetomindcontrol", CreatureTrait.ImmuneToMind },
            { "immunetomind", CreatureTrait.ImmuneToMind },
            { "immunetomindmagic", CreatureTrait.ImmuneToMind },
            { "immunetoweakness", CreatureTrait.ImmuneToWeakness },
            { "immunetoblind", CreatureTrait.ImmuneToBlind },
            { "immunetofrenzy", CreatureTrait.ImmuneToFrenzy },
            { "immunetopuppetmaster", CreatureTrait.ImmuneToPuppetMaster },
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
            { "searingaura", CreatureTrait.SearingAura },
            { "dampenmagic", CreatureTrait.DampenMagic },
            { "childofthelight", CreatureTrait.ChildOfTheLight }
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
            { "torpor", CombatAbility.Torpor },
            { "firebreath", CombatAbility.FireBreath },
            { "acidbreath", CombatAbility.FireBreath },
            { "championcharge", CombatAbility.ChampionCharge },
            { "sprayattack", CombatAbility.SprayAttack },
            { "threeheadedattack", CombatAbility.SprayAttack },
            { "whirlwind", CombatAbility.Whirlwind },
            { "sixheadedattack", CombatAbility.SixHeadedAttack },
            { "wardancecombo", CombatAbility.WarDance },
            { "stormstrike", CombatAbility.StormStrike },
            { "flamewave", CombatAbility.Flamewave },
            { "prismaticbreath", CombatAbility.PrismaticBreath },
            { "liquidflamebreath", CombatAbility.LiquidFlame },
            { "deathcloud", CombatAbility.DeathCloud },
            { "chainshot", CombatAbility.ChainShot },
            { "crossfire", CombatAbility.Crossfire },
            { "acidblood", CombatAbility.AcidBlood },
            { "entanglingroots", CombatAbility.EntanglingRoots },
            { "lizardbite", CombatAbility.LizardBite },
            { "packhunter", CombatAbility.PackHunter },
            { "cursingattack", CombatAbility.CursingAttack },
            { "blindingattack", CombatAbility.BlindingAttack },
            { "hexingattack", CombatAbility.HexingAttack },
            { "sorrowstrike", CombatAbility.SorrowStrike },
            { "whipstrike", CombatAbility.WhipStrike },
            { "purge", CombatAbility.Purge },
            { "wheelingattack", CombatAbility.WheelingAttack }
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
            return TouchesFacingSide(creature, isLarge, target, isTargetLarge, other, isOtherLarge, 0);
        }

        /// <summary>
        /// Whether Acid Blood splashes a stack: it stands on the row of 4 tiles on the attacker's side of the creature.
        /// </summary>
        public static bool IsInAcidSplash(Vector2Int creature, bool isLarge, Vector2Int attacker, bool isAttackerLarge, Vector2Int other, bool isOtherLarge)
        {
            return TouchesFacingSide(creature, isLarge, attacker, isAttackerLarge, other, isOtherLarge, 1);
        }

        /// <param name="rowsAhead">0 counts from the creature's own front row, 1 from the row ahead of it.</param>
        private static bool TouchesFacingSide(Vector2Int creature, bool isLarge, Vector2Int faced, bool isFacedLarge, Vector2Int other, bool isOtherLarge, int rowsAhead)
        {
            if (GetFootprintDistance(creature, isLarge, other, isOtherLarge) > 1) return false;
            Vector2Int facing = GetCentreOffset(creature, isLarge, faced, isFacedLarge);
            int span = isLarge ? 1 : 0;
            int otherSpan = isOtherLarge ? 1 : 0;
            if (Mathf.Abs(facing.x) > Mathf.Abs(facing.y))
            {
                return facing.x > 0 ? other.x + otherSpan >= creature.x + span + rowsAhead : other.x <= creature.x - rowsAhead;
            }
            return facing.y > 0 ? other.y + otherSpan >= creature.y + span + rowsAhead : other.y <= creature.y - rowsAhead;
        }

        /// <summary>
        /// Distance between two footprint centres, in half tiles.
        /// </summary>
        private static Vector2Int GetCentreOffset(Vector2Int from, bool isFromLarge, Vector2Int to, bool isToLarge)
        {
            int span = (isToLarge ? 1 : 0) - (isFromLarge ? 1 : 0);
            return new Vector2Int(2 * (to.x - from.x) + span, 2 * (to.y - from.y) + span);
        }

        // --- Attacks that hit several stacks ---

        public static bool HasArea(CombatAbility abilities, CreatureTrait traits, bool isMelee)
        {
            return isMelee ? abilities.Has(CombatAbility.MeleeArea) : abilities.Has(CombatAbility.ShotArea) || traits.Has(CreatureTrait.MagicAttack);
        }

        /// <summary>
        /// Works out who else an attack hits, and how hard, by filling in `share` and `chance` of the first `count` stacks.
        /// The attacker and the target always get 0: the target is hit separately, with full damage.
        /// </summary>
        public static void FindVictims(in AttackArea area, AreaStack[] stacks, int count, int attackerIndex, int targetIndex)
        {
            for (int i = 0; i < count; i++)
            {
                stacks[i].share = 0f;
                stacks[i].chance = 0f;
                if (i == attackerIndex || i == targetIndex || !stacks[i].isAlive) continue;
                if (!area.isMelee && area.abilities.Has(CombatAbility.DeathCloud) && stacks[i].traits.Has(CreatureTrait.Undead)) continue;
                FindShare(area, ref stacks[i]);
            }

            if (area.isMelee && area.abilities.Has(CombatAbility.StormStrike)) SpreadStormStrike(stacks, count, attackerIndex, targetIndex);
            if (!area.isMelee && area.abilities.Has(CombatAbility.ChainShot)) SpreadChainShot(stacks, count, attackerIndex, targetIndex);
        }

        private static void FindShare(in AttackArea area, ref AreaStack stack)
        {
            int span = stack.isLarge ? 1 : 0;
            for (int dx = 0; dx <= span; dx++)
            {
                for (int dy = 0; dy <= span; dy++)
                {
                    float share = GetTileShare(area, new Vector2Int(stack.position.x + dx, stack.position.y + dy), stack.isFriendly, out float chance);
                    if (share <= stack.share) continue;
                    stack.share = share;
                    stack.chance = chance;
                }
            }
            if (!area.isMelee || !area.abilities.Has(CombatAbility.PrismaticBreath)) return;
            stack.chance = GetPrismaticChance(area, stack.position, stack.isLarge);
            if (stack.chance > 0f) stack.share = 1f;
        }

        /// <summary>
        /// Whether an attack may hit a stack standing on this tile, not counting the target's own tiles, Storm Strike
        /// and Chain Shot, which jump from stack to stack.
        /// </summary>
        public static bool IsTileInArea(in AttackArea area, Vector2Int tile)
        {
            if (GetFootprintDistance(area.target, area.isTargetLarge, tile, false) == 0) return false;
            if (GetTileShare(area, tile, false, out _) > 0f) return true;
            return area.isMelee && area.abilities.Has(CombatAbility.PrismaticBreath) && GetPrismaticChance(area, tile, false) > 0f;
        }

        /// <summary>
        /// Part of the attack's damage that reaches a tile. Only breaths, charges, clouds and magical bolts hit friends.
        /// </summary>
        private static float GetTileShare(in AttackArea area, Vector2Int tile, bool isFriendly, out float chance)
        {
            chance = 1f;
            CombatAbility abilities = area.abilities;
            int distanceToTarget = GetFootprintDistance(area.target, area.isTargetLarge, tile, false);
            if (!area.isMelee)
            {
                if (area.traits.Has(CreatureTrait.MagicAttack) && IsOnLineOfFire(area, tile)) return 1f;
                if (distanceToTarget > 1) return 0f;
                if (abilities.Has(CombatAbility.DeathCloud)) return 0.5f;
                return abilities.Has(CombatAbility.Crossfire) && !isFriendly && IsBesideFootprint(area.target, area.isTargetLarge, tile) ? 1f : 0f;
            }

            float share = 0f;
            float sideShare = abilities.Has(CombatAbility.WeakSideHits) ? 0.75f : 1f;
            if (abilities.Has(CombatAbility.FireBreath | CombatAbility.ChampionCharge))
            {
                Vector2Int behind = area.target + GetPushStep(area.attacker, area.isAttackerLarge, area.target, area.isTargetLarge);
                if (GetFootprintDistance(behind, area.isTargetLarge, tile, false) == 0)
                {
                    if (abilities.Has(CombatAbility.FireBreath)) share = sideShare;
                    else if (area.tilesWalked > 2) share = 0.5f;
                }
            }
            if (isFriendly || share > 0f) return share;

            if (GetFootprintDistance(area.attacker, area.isAttackerLarge, tile, false) == 1)
            {
                if (abilities.Has(CombatAbility.SixHeadedAttack)) return sideShare;
                if (abilities.Has(CombatAbility.WarDance)) return 0.5f;
                if (abilities.Has(CombatAbility.Whirlwind) &&
                    IsInFront(area.attacker, area.isAttackerLarge, area.target, area.isTargetLarge, tile, false)) return sideShare;
                if (abilities.Has(CombatAbility.SprayAttack))
                {
                    Vector2Int middle = GetContactTile(area);
                    if (Mathf.Abs(tile.x - middle.x) + Mathf.Abs(tile.y - middle.y) == 1) return sideShare;
                }
            }
            if (!abilities.Has(CombatAbility.Flamewave)) return 0f;

            int row = GetFlamewaveRow(area, tile);
            chance = area.flamewaveChance;
            return row > 0 && chance > 0f ? 1f / row : 0f;
        }

        /// <summary>
        /// Tile of the target closest to the middle of the attacker, where a melee attack lands.
        /// </summary>
        private static Vector2Int GetContactTile(in AttackArea area)
        {
            Vector2Int best = area.target;
            int bestDistance = int.MaxValue;
            int span = area.isTargetLarge ? 1 : 0;
            for (int dy = 0; dy <= span; dy++)
            {
                for (int dx = 0; dx <= span; dx++)
                {
                    Vector2Int tile = new Vector2Int(area.target.x + dx, area.target.y + dy);
                    Vector2Int offset = GetCentreOffset(area.attacker, area.isAttackerLarge, tile, false);
                    int distance = offset.x * offset.x + offset.y * offset.y;
                    if (distance >= bestDistance) continue;
                    bestDistance = distance;
                    best = tile;
                }
            }
            return best;
        }

        private static bool IsBesideFootprint(Vector2Int origin, bool isLarge, Vector2Int tile)
        {
            int span = isLarge ? 1 : 0;
            return (tile.x >= origin.x && tile.x <= origin.x + span) || (tile.y >= origin.y && tile.y <= origin.y + span);
        }

        /// <summary>
        /// Whether the straight line from the centre of the shooter through the centre of the target, on to the edge of
        /// the arena, passes through the inside of a tile. Measured in half tiles, so it is exact.
        /// </summary>
        private static bool IsOnLineOfFire(in AttackArea area, Vector2Int tile)
        {
            Vector2Int line = GetCentreOffset(area.attacker, area.isAttackerLarge, area.target, area.isTargetLarge);
            Vector2Int offset = GetCentreOffset(area.attacker, area.isAttackerLarge, tile, false);
            if (IsBehind(offset.x, line.x) || IsBehind(offset.y, line.y)) return false;
            return Mathf.Abs(line.x * offset.y - line.y * offset.x) < Mathf.Abs(line.x) + Mathf.Abs(line.y);
        }

        /// <summary>
        /// Whether a tile lies entirely on the far side of the shooter's centre along one axis of the line of fire.
        /// </summary>
        private static bool IsBehind(int offset, int direction)
        {
            return (direction >= 0 && offset + 1 <= 0) || (direction <= 0 && offset - 1 >= 0);
        }

        /// <summary>
        /// Row (1 to 5) of the Flamewave cone a tile lies in, or 0. Each row is 2 tiles wider than the one before.
        /// </summary>
        private static int GetFlamewaveRow(in AttackArea area, Vector2Int tile)
        {
            Vector2Int away = GetPushStep(area.attacker, area.isAttackerLarge, area.target, area.isTargetLarge);
            int span = area.isTargetLarge ? 1 : 0;
            int right = tile.x - area.target.x - span;
            int left = area.target.x - tile.x;
            int up = tile.y - area.target.y - span;
            int down = area.target.y - tile.y;
            int beyondX = away.x > 0 ? right : left;
            int beyondY = away.y > 0 ? up : down;

            int row;
            if (away.x != 0 && away.y != 0)
            {
                row = beyondX >= 1 && beyondY >= 1 ? Mathf.Max(beyondX, beyondY) : 0;
            }
            else
            {
                row = away.x != 0 ? beyondX : beyondY;
                int sideways = Mathf.Max(0, away.x != 0 ? Mathf.Max(up, down) : Mathf.Max(right, left));
                if (sideways >= row) row = 0;
            }
            return row >= 1 && row <= FlamewaveRows ? row : 0;
        }

        /// <summary>
        /// Length of a Prismatic Breath in tiles, target included, from a roll of 1 to 10.
        /// </summary>
        public static int GetPrismaticTiles(int roll, int luck)
        {
            return Mathf.Clamp(1 + Mathf.FloorToInt((roll + luck) / 2f), 1, PrismaticTiles);
        }

        /// <summary>
        /// Chance that Prismatic Breath reaches a footprint. It runs from the target straight away from the attacker, or
        /// along one of the diagonals beside that, each as likely as the others.
        /// </summary>
        private static float GetPrismaticChance(in AttackArea area, Vector2Int origin, bool isLarge)
        {
            Vector2Int away = GetPushStep(area.attacker, area.isAttackerLarge, area.target, area.isTargetLarge);
            Vector2Int start = GetContactTile(area);
            float chance = 0f;
            for (int side = -1; side <= 1; side++)
            {
                if (area.breathSide != AttackArea.AnySide && area.breathSide != side) continue;
                Vector2Int step = side == 0 ? away : new Vector2Int(Math.Sign(away.x - side * away.y), Math.Sign(away.y + side * away.x));
                for (int i = 1; i < PrismaticTiles; i++)
                {
                    if (GetFootprintDistance(origin, isLarge, start + step * i, false) > 0) continue;
                    if (area.breathSide == AttackArea.AnySide) chance += GetPrismaticReachChance(i, area.luck) / 3f;
                    else if (i < area.breathTiles) chance = 1f;
                    break;
                }
            }
            return chance;
        }

        private static float GetPrismaticReachChance(int tilesBeyond, int luck)
        {
            int hits = 0;
            for (int roll = 1; roll <= 10; roll++)
            {
                if (GetPrismaticTiles(roll, luck) > tilesBeyond) hits++;
            }
            return hits / 10f;
        }

        /// <summary>
        /// Storm Strike jumps from every enemy it hits to all enemies next to it.
        /// </summary>
        private static void SpreadStormStrike(AreaStack[] stacks, int count, int attackerIndex, int targetIndex)
        {
            bool spreads = true;
            while (spreads)
            {
                spreads = false;
                for (int i = 0; i < count; i++)
                {
                    if (i == attackerIndex || i == targetIndex || !stacks[i].isAlive || stacks[i].isFriendly || stacks[i].share > 0f) continue;
                    for (int j = 0; j < count; j++)
                    {
                        if (j != targetIndex && stacks[j].share <= 0f) continue;
                        if (GetFootprintDistance(stacks[i].position, stacks[i].isLarge, stacks[j].position, stacks[j].isLarge) > 1) continue;
                        stacks[i].share = 1f;
                        stacks[i].chance = 1f;
                        spreads = true;
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// Chain Shot jumps to the nearest stack it has not hit yet, friend or foe, losing half its damage every time.
        /// Demons neither start a chain nor continue it.
        /// </summary>
        private static void SpreadChainShot(AreaStack[] stacks, int count, int attackerIndex, int targetIndex)
        {
            if (stacks[targetIndex].traits.Has(CreatureTrait.Demonic)) return;
            int last = targetIndex;
            float share = 1f;
            for (int hop = 0; hop < ChainShotHops; hop++)
            {
                int next = -1;
                for (int i = 0; i < count; i++)
                {
                    if (i == attackerIndex || i == targetIndex || !stacks[i].isAlive || stacks[i].share > 0f) continue;
                    if (stacks[i].traits.Has(CreatureTrait.Demonic)) continue;
                    if (next < 0 || IsCloser(stacks[last], stacks[i], stacks[next])) next = i;
                }
                if (next < 0) return;
                share *= 0.5f;
                stacks[next].share = share;
                stacks[next].chance = 1f;
                last = next;
            }
        }

        /// <summary>
        /// Compares gaps between footprints, then between centres, then board positions, so that ties never depend on
        /// the order of the list.
        /// </summary>
        private static bool IsCloser(in AreaStack from, in AreaStack a, in AreaStack b)
        {
            int gap = GetFootprintDistance(from.position, from.isLarge, a.position, a.isLarge) - GetFootprintDistance(from.position, from.isLarge, b.position, b.isLarge);
            if (gap != 0) return gap < 0;
            Vector2Int offsetA = GetCentreOffset(from.position, from.isLarge, a.position, a.isLarge);
            Vector2Int offsetB = GetCentreOffset(from.position, from.isLarge, b.position, b.isLarge);
            gap = offsetA.x * offsetA.x + offsetA.y * offsetA.y - offsetB.x * offsetB.x - offsetB.y * offsetB.y;
            if (gap != 0) return gap < 0;
            return a.position.y != b.position.y ? a.position.y < b.position.y : a.position.x < b.position.x;
        }

        /// <summary>
        /// Raw damage left for somebody who only takes part of an attack.
        /// </summary>
        public static int GetPartialDamage(int rawDamage, float share)
        {
            return share >= 1f ? rawDamage : Mathf.Max(1, Mathf.FloorToInt(rawDamage * share + 0.01f));
        }

        /// <summary>
        /// Part of its damage a stack deals when a friendly stack attacks an enemy beside it, 0 if it does not join in.
        /// </summary>
        public static float GetAssistShare(CombatAbility helper, bool isSameCreature)
        {
            if (isSameCreature && helper.Has(CombatAbility.PackHunter)) return 1f;
            return helper.Has(CombatAbility.LizardBite) ? LizardBiteShare : 0f;
        }

        /// <summary>
        /// Fire damage a Liquid Flame Breath leaves on the tiles of its target, before resistances.
        /// </summary>
        public static int GetGroundFireDamage(int attackerCount) => 10 * attackerCount;

        /// <summary>
        /// How long ground fire burns, on the ATB timeline: 2 turns of the dragon that lit it.
        /// </summary>
        public static float GetGroundFireTicks(float initiative) => 200f / Mathf.Max(1f, initiative);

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

        /// <summary>
        /// Initiative in a balanced battle, where Morale is never a chance: 10% more or less per point, of which only
        /// whole points count. A slow creature may not change at all.
        /// </summary>
        public static float AddSteadyMorale(float initiative, int morale)
        {
            if (morale == 0) return initiative;
            int change = Mathf.FloorToInt(initiative * Mathf.Min(10, Mathf.Abs(morale)) / 10f + 0.001f);
            return Mathf.Max(1f, morale > 0 ? initiative + change : initiative - change);
        }

        public static int GetMorale(int morale, CreatureTrait own, CreatureTrait allies, CreatureTrait enemies)
        {
            if (own.Has(CreatureTrait.Undead | CreatureTrait.Mechanical | CreatureTrait.Object)) return 0;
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
            return AddSteadyLuck(AddFrostbite(damage, target.frostbite), attacker.steadyLuck);
        }

        /// <summary>
        /// Damage of a shot. `distance` decides the range penalty, `footprintDistance` Precise Shot.
        /// It is 0 for a Magic Attack on a stack protected by Dampen Magic.
        /// </summary>
        public static int GetShotDamage(int rawDamage, in Combatant attacker, in Combatant target, int distance, int footprintDistance)
        {
            if (IsDampened(attacker.traits, target)) return 0;
            if (HasRangePenalty(attacker.traits, distance)) rawDamage = Halve(rawDamage);

            bool isShielded = target.traits.Has(CreatureTrait.LargeShield) || target.allies.Has(CreatureTrait.ShieldAllies);
            if (isShielded && !attacker.traits.Has(CreatureTrait.MagicAttack)) rawDamage = Halve(rawDamage);

            int defense = target.defense + GetGiantSlayerBonus(target, attacker);
            if (attacker.traits.Has(CreatureTrait.PreciseShot) && footprintDistance <= PreciseShotRange) defense = Mathf.Min(0, defense);
            if (attacker.abilities.Has(CombatAbility.ForceArrow) && defense > 0) defense -= defense / 2;
            int damage = ScaleDamage(rawDamage, attacker.attack + GetGiantSlayerBonus(attacker, target), defense);
            damage = DeflectShot(damage, target.deflection);
            if (!attacker.traits.Has(CreatureTrait.MagicAttack)) damage = AddFrostbite(damage, target.frostbite);
            return WeakenAgainstBlades(AddSteadyLuck(damage, attacker.steadyLuck), target.traits);
        }

        /// <summary>
        /// Whether a Battle Mage beside the target absorbs a magical shot.
        /// </summary>
        public static bool IsDampened(CreatureTrait shooter, in Combatant target)
        {
            return shooter.Has(CreatureTrait.MagicAttack) && target.allies.Has(CreatureTrait.DampenMagic);
        }

        /// <summary>
        /// Damage of a sideline hero's strike: 10 per point of Attack. It is neither a shot nor magical.
        /// </summary>
        public static int GetHeroStrikeDamage(int heroAttack, int targetDefense, int targetFrostbite)
        {
            return AddFrostbite(ScaleDamage(10 * heroAttack, heroAttack, targetDefense), targetFrostbite);
        }

        /// <summary>
        /// Raw damage of every attack in a balanced battle: halfway between the least and the most the stack could roll.
        /// </summary>
        public static int GetAverageRoll(int minimumRoll, int maximumRoll) => (int)(((long)minimumRoll + maximumRoll) / 2);

        /// <summary>
        /// Luck in a balanced battle: 10% of the final damage per point, more or less, and never a chance.
        /// </summary>
        private static int AddSteadyLuck(int damage, int luck)
        {
            return luck == 0 || damage <= 0 ? damage : Mathf.Max(1, (int)((long)damage * (10 + Mathf.Clamp(luck, -10, 10)) / 10));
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
            if (target.Has(CreatureTrait.Object)) return true;
            return ability.Has(CombatAbility.Poison | CombatAbility.StrongPoison | CombatAbility.Torpor | CombatAbility.WhipStrike) &&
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

        /// <summary>
        /// Whether a spell never works on a creature because of what it is.
        /// </summary>
        public static bool IsImmuneToSpell(CreatureTrait own, SpellEffectKind kind, SpellElement element)
        {
            if (element == SpellElement.Physical) return false; // Fist of Wrath is a blow, whoever threw it
            if (own.Has(CreatureTrait.ImmuneToMagic)) return true;
            if (own.Has(CreatureTrait.Object) && kind != SpellEffectKind.Damage) return true;
            switch (kind)
            {
                case SpellEffectKind.Damage: break;
                case SpellEffectKind.Slow: return own.Has(CreatureTrait.ImmuneToSlow);
                case SpellEffectKind.Regeneration: return own.Has(CreatureTrait.NotLiving);
                case SpellEffectKind.Resurrection:
                case SpellEffectKind.Vampirism: return own.Has(CreatureTrait.Mechanical | CreatureTrait.Elemental);
                case SpellEffectKind.Weakness: return own.Has(CreatureTrait.ImmuneToWeakness);
                case SpellEffectKind.Vulnerability: return own.Has(CreatureTrait.Armoured);
                case SpellEffectKind.Decay: return own.Has(CreatureTrait.NotLiving | CreatureTrait.ImmuneToEarth);
                case SpellEffectKind.Confusion: return own.Has(CreatureTrait.NotLiving);
                case SpellEffectKind.Frenzy: return own.Has(CreatureTrait.NotLiving | CreatureTrait.ImmuneToMind | CreatureTrait.ImmuneToFrenzy);
                case SpellEffectKind.Blindness: return own.Has(CreatureTrait.NotLiving | CreatureTrait.ImmuneToBlind);
                case SpellEffectKind.Control: return own.Has(CreatureTrait.NotLiving | CreatureTrait.ImmuneToMind | CreatureTrait.ImmuneToPuppetMaster);
                default: return false;
            }
            switch (element)
            {
                case SpellElement.Holy: return !IsHarmedByHoly(own);
                case SpellElement.Unholy: return own.Has(CreatureTrait.Undead | CreatureTrait.Demonic);
                case SpellElement.Fire: return own.Has(CreatureTrait.ImmuneToFire);
                case SpellElement.Water: return own.Has(CreatureTrait.ImmuneToWater);
                case SpellElement.Air: return own.Has(CreatureTrait.ImmuneToAir);
                case SpellElement.Earth: return own.Has(CreatureTrait.ImmuneToEarth);
                case SpellElement.Insects: return own.Has(CreatureTrait.NotLiving);
                default: return false;
            }
        }

        /// <summary>
        /// Whether an Aura of Magic Resistance gives the stack a chance to shrug off the whole spell.
        /// Friendly effects always work; damage and curses can be resisted no matter who casts them.
        /// </summary>
        public static bool CanResistSpell(SpellEffectKind kind, SpellElement element, CreatureTrait own, CreatureTrait allies)
        {
            return element != SpellElement.Physical && (kind == SpellEffectKind.Damage || kind >= SpellEffectKind.Curse) && CanResistMagic(own, allies);
        }

        public static bool CanResistMagic(CreatureTrait own, CreatureTrait allies) => (own | allies).Has(CreatureTrait.AuraOfMagicResistance);

        /// <summary>
        /// Spell damage left after resistances and vulnerabilities. Each one applies to what the others left over,
        /// so combined resistances never add up to immunity. `fireMark` is 1 under a Mark of Fire, which doubles Fire damage.
        /// Nothing but Frostbite changes Physical damage.
        /// </summary>
        public static int GetSpellDamage(int damage, SpellElement element, CreatureTrait own, CreatureTrait allies, CreatureTrait enemies, float fireMark)
        {
            if (IsImmuneToSpell(own, SpellEffectKind.Damage, element)) return 0;
            if (element == SpellElement.Physical) return damage;

            float share = 1f;
            if (own.Has(CreatureTrait.MagicProof25)) share *= 0.75f;
            if (own.Has(CreatureTrait.MagicProof50)) share *= 0.5f;
            if (own.Has(CreatureTrait.MagicProof75)) share *= 0.25f;
            if (own.Has(CreatureTrait.FireProof50) && element == SpellElement.Fire) share *= 0.5f;
            if ((own | allies | enemies).Has(CreatureTrait.AuraOfVulnerability) &&
                (element == SpellElement.Fire || element == SpellElement.Water || element == SpellElement.Air)) share *= 1.5f;
            if (element == SpellElement.Fire) share *= 1f + fireMark;
            return WeakenAgainstBlades(Mathf.RoundToInt(damage * share), own);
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
