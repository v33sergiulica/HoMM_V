using UnityEngine;
using HommClone.Spells;

namespace HommClone.Creatures
{
    /// <summary>
    /// Mines of Fire Traps, at most one on each tile. The AI also uses it for traps it is only thinking about, with the
    /// expected share of a mine on every tile that may get one.
    /// </summary>
    public sealed class MineField
    {
        private readonly int _width;
        private readonly int[] _damage; // Fire damage before resistances, 0 without a mine
        private readonly byte[] _owners;
        private readonly int[] _totals = new int[3]; // Damage of all mines of each player

        public MineField(int width, int height)
        {
            _width = width;
            _damage = new int[width * height];
            _owners = new byte[width * height];
        }

        public int Count { get; private set; }

        public bool HasMine(Vector2Int tile) => Count > 0 && _damage[tile.x + tile.y * _width] > 0;

        /// <summary>
        /// Player whose enemies set off the mine on a tile, 0 without one.
        /// </summary>
        public int GetOwner(Vector2Int tile) => HasMine(tile) ? _owners[tile.x + tile.y * _width] : 0;

        public int GetTotalDamage(int owner) => _totals[owner];

        /// <summary>
        /// Whether any mine could go off under a stack of this player.
        /// </summary>
        public bool Threatens(int player) => _totals[3 - player] > 0;

        public void Place(Vector2Int tile, int owner, int damage)
        {
            if (damage <= 0 || HasMine(tile)) return;
            int cell = tile.x + tile.y * _width;
            _damage[cell] = damage;
            _owners[cell] = (byte)owner;
            _totals[owner] += damage;
            Count++;
        }

        /// <summary>
        /// Sets off the mine under a stack of the given player. Returns its damage, 0 if there is none or it is their own.
        /// </summary>
        public int Detonate(Vector2Int tile, int player)
        {
            int owner = GetOwner(tile);
            if (owner == 0 || owner == player) return 0;
            int cell = tile.x + tile.y * _width;
            int damage = _damage[cell];
            _damage[cell] = 0;
            _totals[owner] -= damage;
            Count--;
            return damage;
        }

        /// <summary>
        /// Copies another field of the same size, without the mines of a player if `hiddenOwner` is given.
        /// </summary>
        public void CopyFrom(MineField source, int hiddenOwner = 0)
        {
            if (Count == 0 && source.Count == 0) return;
            Count = 0;
            System.Array.Clear(_totals, 0, _totals.Length);
            for (int cell = 0; cell < _damage.Length; cell++)
            {
                _owners[cell] = source._owners[cell];
                _damage[cell] = source._owners[cell] == hiddenOwner ? 0 : source._damage[cell];
                if (_damage[cell] == 0) continue;
                Count++;
                _totals[_owners[cell]] += _damage[cell];
            }
        }
    }

    /// <summary>
    /// Rules of Summoning Magic.
    /// </summary>
    public static partial class CombatRules
    {
        public const string MasterOfLife = "master_of_life";
        public const string MasterOfEarthblood = "master_of_earthblood";
        public const string MasterOfConjuration = "master_of_conjuration";
        public const int PerkPowerBonus = 4; // Spell Power that a perk adds to the spells it is for

        public const int RaiseDeadHealthLoss = 2;      // Tenths of the original health that each cast costs
        public const int ResurrectionHealthLoss = 1;
        public const int HiveManaCost = 5;             // Paid by its summoner for every swarm
        public const float ExpectedHiveAtb = 75f;
        private const float MinHiveAtb = 50f;
        private const int MineDamage = 50;
        private const int MineDamagePerPower = 10;
        private const int ArmourShare = 25;            // Percent of the damage that Arcane Armor absorbs
        private const int ExpertArmourShare = 50;
        private const int PhoenixSpeed = 7;
        private const int PhoenixInitiative = 15;

        /// <summary>
        /// Element of the elementals that come to an arena whose terrain says nothing else. No arena has a terrain yet.
        /// </summary>
        public const SpellElement ArenaElement = SpellElement.Earth;

        private static readonly DamageSpellData[] SummoningDamageSpells =
        {
            new DamageSpellData(SpellId.FistOfWrath, "Fist of Wrath", 1, 5, SpellElement.Physical, SpellShape.Target, SpellRider.None,
                "Strikes an enemy with a blow that no magical protection stops.", new[] { 20, 30, 40, 50 }, new[] { 4, 6, 8, 10 }, MagicSchool.Summoning),
            new DamageSpellData(SpellId.WaspSwarm, "Wasp Swarm", 2, 5, SpellElement.Insects, SpellShape.Target, SpellRider.None,
                "Wasps sting a living enemy stack and hold it up.", new[] { 10, 20, 30, 40 }, new[] { 2, 4, 6, 8 }, MagicSchool.Summoning)
        };

        /// <summary>
        /// In the order of their SpellIds, which follow those of the damaging Summoning spells.
        /// </summary>
        private static readonly EffectSpellData[] SummoningSpells =
        {
            new EffectSpellData(SpellId.RaiseDead, "Raise Dead", 2, 9, SpellEffectKind.Resurrection,
                "Heals a friendly stack and raises its fallen: the undead for good, the living only until the battle ends.",
                SpellShape.Target, new[] { 120, 160, 200, 240 }, new[] { 15, 20, 25, 30 }),
            new EffectSpellData(SpellId.FireTrap, "Fire Trap", 1, 6, SpellEffectKind.Trap,
                "Hides mines on random free tiles of 5x5. Each one explodes under the first enemy that steps on it.",
                SpellShape.Square5, new[] { 2, 4, 6, 8 }),
            new EffectSpellData(SpellId.ArcaneCrystal, "Arcane Crystal", 2, 8, SpellEffectKind.Summoning,
                "Puts a crystal in the way. Whoever breaks it sets off an explosion on all adjacent tiles, under friend and foe.",
                SpellShape.Tile, new[] { 40, 60, 80, 100 }, new[] { 8, 12, 16, 20 }),
            new EffectSpellData(SpellId.PhantomForces, "Phantom Forces", 3, 18, SpellEffectKind.Duplication,
                "Creates a phantom of a friendly stack that fights like it, but vanishes as soon as anything hurts it.",
                SpellShape.Target, new[] { 4, 5, 6, 7 }),
            new EffectSpellData(SpellId.BladeBarrier, "Blade Barrier", 3, 12, SpellEffectKind.Summoning,
                "Raises 3 walls of blades in a row, which hurt whoever strikes them in melee.",
                SpellShape.Wall, new[] { 20, 40, 60, 96 }, new[] { 5, 8, 10, 12 }),
            new EffectSpellData(SpellId.SummonElementals, "Summon Elementals", 4, 17, SpellEffectKind.Summoning,
                "Calls elementals to a free tile, to fight until the battle ends.",
                SpellShape.Tile, new[] { 50, 75, 100, 200 }),
            new EffectSpellData(SpellId.SummonHive, "Summon Hive", 4, 15, SpellEffectKind.Summoning,
                "Builds a hive that sends a Wasp Swarm at the nearest living enemy on each of its turns.",
                SpellShape.Tile, new[] { 10, 25, 50, 100 }),
            new EffectSpellData(SpellId.ArcaneArmor, "Arcane Armor", 5, 20, SpellEffectKind.Blessing,
                "Shields a friendly stack from part of all damage until the shield is used up.",
                SpellShape.Target, new[] { 250, 500, 500, 600 }, new[] { 50, 50, 60, 60 }),
            new EffectSpellData(SpellId.ConjurePhoenix, "Conjure Phoenix", 5, 35, SpellEffectKind.Summoning,
                "Calls a Phoenix to 2x2 free tiles, to fight until the battle ends.",
                SpellShape.LargeTile, new[] { 25, 33, 50, 100 })
        };

        public static bool IsSummoningSpell(SpellId id) => id >= SpellId.FistOfWrath;

        /// <summary>
        /// Perk that strengthens the magnitude of a spell by PerkPowerBonus, empty if none does.
        /// </summary>
        public static string GetPowerPerk(SpellId id)
        {
            switch (id)
            {
                case SpellId.WordOfLight: return MasterOfWrath;
                case SpellId.CurseOfTheNetherworld: return MasterOfPain;
                case SpellId.FistOfWrath:
                case SpellId.RaiseDead: return MasterOfLife;
                case SpellId.FireTrap:
                case SpellId.ArcaneCrystal:
                case SpellId.BladeBarrier: return MasterOfEarthblood;
                case SpellId.SummonElementals:
                case SpellId.ConjurePhoenix: return MasterOfConjuration;
                default: return "";
            }
        }

        /// <summary>
        /// Main number of a spell that deals no damage itself: health of Raise Dead, a barrier or a hive, damage of a crystal,
        /// strength of Arcane Armor, number of mines or elementals, strength of a Phoenix, or tier that Phantom Forces can copy.
        /// </summary>
        public static int GetSummoningAmount(SpellId id, SpellMastery mastery, int spellPower)
        {
            EffectSpellData spell = GetEffectSpell(id);
            int amount = spell.amounts[(int)mastery];
            spellPower = Mathf.Max(0, spellPower);
            switch (id)
            {
                case SpellId.SummonElementals: return Mathf.Max(1, amount * spellPower / 100);
                case SpellId.ConjurePhoenix: return Mathf.Max(1, (amount * spellPower + 99) / 100);
                default: return spell.perPower == null ? amount : amount + spell.perPower[(int)mastery] * spellPower;
            }
        }

        // --- Damage ---

        public static int GetMineDamage(int spellPower) => MineDamage + MineDamagePerPower * Mathf.Max(0, spellPower);

        /// <summary>
        /// ATB that Wasp Swarm takes from its victim.
        /// </summary>
        public static float GetSwarmAtbLoss(SpellMastery mastery) => 20f * (int)mastery;

        /// <summary>
        /// ATB left after a spell that sets a stack back.
        /// </summary>
        public static float LoseAtb(float atb, float loss) => atb <= 0f ? atb : Mathf.Max(0f, atb - loss);

        // --- Arcane Armor ---

        public static int GetArmourShare(SpellMastery mastery) => mastery == SpellMastery.Expert ? ExpertArmourShare : ArmourShare;

        /// <summary>
        /// Damage that a shield with this much strength left takes instead of its stack.
        /// </summary>
        public static int GetAbsorbedDamage(int damage, int strength, int percent) => Mathf.Min(strength, (int)((long)damage * percent / 100));

        // --- Conjured creatures and objects ---

        /// <summary>
        /// Crystals, barriers and hives: they stay where they are, never strike back, block no shooter and win no battle.
        /// </summary>
        public static bool IsObject(this CreatureTrait traits) => traits.Has(CreatureTrait.Object);

        public static bool CanHeroStrike(CreatureTrait target) => !target.Has(CreatureTrait.BladeBarrier);

        /// <summary>
        /// Damage that a melee attacker takes for the health a Blade Barrier lost to it.
        /// </summary>
        public static int GetReflectedDamage(int dealt, CreatureTrait target) => target.Has(CreatureTrait.BladeBarrier) ? dealt : 0;

        /// <summary>
        /// Shots and magic hardly harm a Blade Barrier.
        /// </summary>
        private static int WeakenAgainstBlades(int damage, CreatureTrait target) => target.Has(CreatureTrait.BladeBarrier) && damage > 0 ? Mathf.Max(1, damage / 4) : damage;

        /// <summary>
        /// Where a new hive starts on the ATB timeline, from a roll of 0 to 1.
        /// </summary>
        public static float GetHiveAtb(float roll) => Mathf.Lerp(MinHiveAtb, 100f, roll);

        public static float GetHiveInitiative(SpellMastery mastery, int spellPower) => (mastery == SpellMastery.Expert ? 10f : 5f) + 0.25f * Mathf.Max(0, spellPower);

        /// <summary>
        /// Stats of what a spell calls into the battle.
        /// </summary>
        public static ConjuredStats GetConjuredStats(SpellId id, SpellMastery mastery, int spellPower, int casterLevel)
        {
            int amount = GetSummoningAmount(id, mastery, spellPower);
            switch (id)
            {
                case SpellId.ArcaneCrystal:
                    return new ConjuredStats { tier = 1, health = 1, traits = CreatureTrait.Object, power = 20 };
                case SpellId.BladeBarrier:
                    return new ConjuredStats { tier = 1, health = amount, traits = CreatureTrait.Object | CreatureTrait.BladeBarrier, power = amount };
                case SpellId.SummonHive:
                    return new ConjuredStats
                    {
                        tier = 8, health = amount, defense = casterLevel, traits = CreatureTrait.Object | CreatureTrait.ImmuneToMagic,
                        initiative = Mathf.FloorToInt(GetHiveInitiative(mastery, 0)), power = 15 * GetFullSpellDamage(SpellId.WaspSwarm, SpellMastery.Expert, spellPower, false)
                    };
                default: // Phoenix
                    return new ConjuredStats
                    {
                        tier = 7, health = 300 + 30 * amount, attack = 10 + 2 * casterLevel, defense = 10 + 2 * casterLevel,
                        minDamage = 10 * amount, maxDamage = 15 * amount, speed = PhoenixSpeed, initiative = PhoenixInitiative
                    };
            }
        }

        /// <summary>
        /// Rough worth of a creature whose stats differ from those of the model its worth is known of.
        /// </summary>
        public static int GetScaledPower(int modelPower, float modelStrength, float strength)
        {
            return Mathf.Max(1, Mathf.RoundToInt(modelPower * Mathf.Sqrt(strength / Mathf.Max(1f, modelStrength))));
        }

        /// <summary>
        /// Damage times health of a creature, both with what its Attack and Defense add.
        /// </summary>
        public static float GetStrength(int minDamage, int maxDamage, int attack, int health, int defense)
        {
            return 0.5f * (minDamage + maxDamage) * (1f + 0.05f * attack) * health * (1f + 0.05f * defense);
        }
    }

    /// <summary>
    /// What a creature or object that a spell calls into the battle has instead of a data sheet.
    /// </summary>
    public struct ConjuredStats
    {
        public int tier;
        public int health;
        public int attack;
        public int defense;
        public int minDamage;
        public int maxDamage;
        public int speed;
        public int initiative;
        public int power; // For the AI; 0 to derive it from the model
        public CreatureTrait traits;
    }
}
