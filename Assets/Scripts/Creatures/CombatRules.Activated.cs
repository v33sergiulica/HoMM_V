using System.Collections.Generic;
using UnityEngine;
using HommClone.Spells;

namespace HommClone.Creatures
{
    /// <summary>
    /// Abilities a creature uses instead of moving or attacking. Every creature has at most one, resolved once per
    /// creature type by CreatureData.ActivatedAbility.
    /// </summary>
    public enum ActivatedAbility : byte
    {
        None,
        CallLightning,
        DeathWail,
        Explosion,
        HarmTouch,
        LayHands,
        Dash,
        ScatterShot,
        Leap,
        BattleDive,
        RushDive,
        BerserkerRage,
        ManaFeed,
        SiphonMana,
        HarpoonStrike,
        TeleportOther,
        Repair,
        StormBolt,
        Stormcaller,
        Flamestrike,
        RageOfTheForest,
        Invisibility,
        Channeling,
        StealAmmunition,
        WheelOfFortune,
        ResurrectAllies,
        RandomCurse,
        RandomBlessing
    }

    /// <summary>
    /// What the player picks after choosing an ability.
    /// </summary>
    public enum AbilityTarget : byte
    {
        Nothing, // Takes effect at once
        Enemy,
        Friend,
        Anybody,
        Tile
    }

    /// <summary>
    /// Everything about the acting stack that decides whether it can use its ability at all.
    /// </summary>
    public struct AbilityUser
    {
        public ActivatedAbility ability;
        public int usesLeft;
        public int count;
        public bool canShoot;
        public bool isHeld;     // By Entangling Roots
        public bool touchesEnemy;
        public bool isInEffect; // Dash or Invisibility from an earlier use is still running
        public int amount;      // What Mana Feed, Siphon Mana, Channeling or Steal Ammunition would move, or whether Berserker Rage finds a victim
    }

    /// <summary>
    /// Everything about a possible target that decides whether an ability works on it.
    /// </summary>
    public struct AbilityVictim
    {
        public bool isSelf;
        public bool isFriendly;
        public bool isInvisible;
        public bool isWounded;  // Its top creature is not at full health
        public bool hasLosses;  // Has less health than at the start of the battle
        public bool isCursed;   // Has a harmful magical effect
        public bool isAnchored; // Cannot be moved by others
        public bool isAdjacent; // To the user
        public bool isInReach;  // The user could walk or fly next to it this turn, or for Leap, land there
        public bool hasRoom;    // There is a free place for it next to the user
        public int ammo;
        public int spellImmunity;  // Highest spell level that Magical Immunity keeps off
        public bool canBeCleansed; // Has magic that a Cleansing by the user could remove
        public CreatureTrait traits;
    }

    /// <summary>
    /// One use of an ability that deals damage, as the shared rules see it.
    /// </summary>
    public struct AbilityStrike
    {
        public ActivatedAbility ability;
        public Combatant user;
        public Vector2Int origin; // Where the user stands, or took off from
        public bool isUserLarge;
        public Vector2Int tile;   // The chosen tile
        public int rawDamage;
        public int spellPower;
    }

    /// <summary>
    /// A stack that an ability with an area may hit.
    /// </summary>
    public struct StrikeVictim
    {
        public Combatant stats;
        public Vector2Int position;
        public bool isLarge;
        public bool isSelf;
        public bool isFriendly;
        public float fireMark;
        public int morale;
    }

    /// <summary>
    /// The 3x3 thunderclouds of Stormcaller. They never overlap. Time is measured in ticks of the ATB timeline.
    /// </summary>
    public sealed class ThunderClouds
    {
        public struct Cloud
        {
            public Vector2Int centre;
            public int damage;        // Air damage, before resistances
            public float shotPenalty; // Share of damage that shooters inside lose
            public float ticksLeft;
        }

        private const int MaxClouds = 16; // More do not fit on the board without overlapping
        private readonly Cloud[] _clouds = new Cloud[MaxClouds];

        public int Count { get; private set; }
        public Cloud this[int index] => _clouds[index];

        public bool CanAdd(Vector2Int centre)
        {
            for (int i = 0; i < Count; i++)
            {
                if (Mathf.Abs(_clouds[i].centre.x - centre.x) <= 2 && Mathf.Abs(_clouds[i].centre.y - centre.y) <= 2) return false;
            }
            return Count < MaxClouds;
        }

        public void Add(Vector2Int centre, int stackSize, float initiative)
        {
            _clouds[Count++] = new Cloud
            {
                centre = centre,
                damage = CombatRules.CloudDamagePerCreature * stackSize,
                shotPenalty = Mathf.Min(0.9f, stackSize * 0.01f),
                ticksLeft = 100f * CombatRules.CloudTurns / Mathf.Max(1f, initiative)
            };
        }

        public void Advance(float ticks)
        {
            int kept = 0;
            for (int i = 0; i < Count; i++)
            {
                Cloud cloud = _clouds[i];
                cloud.ticksLeft -= ticks;
                if (cloud.ticksLeft > 0.001f) _clouds[kept++] = cloud;
            }
            Count = kept;
        }

        public bool Covers(Vector2Int tile) => GetDamage(tile, false) > 0;

        /// <summary>
        /// Damage waiting for a stack that ends its turn here. A large stack under two clouds takes the stronger one.
        /// </summary>
        public int GetDamage(Vector2Int origin, bool isLarge)
        {
            int damage = 0;
            for (int i = 0; i < Count; i++)
            {
                if (_clouds[i].damage > damage && CombatRules.IsInSquare(_clouds[i].centre, origin, isLarge)) damage = _clouds[i].damage;
            }
            return damage;
        }

        /// <summary>
        /// Share of their normal damage that shots fired from here still deal.
        /// </summary>
        public float GetShotShare(Vector2Int origin, bool isLarge)
        {
            float penalty = 0f;
            for (int i = 0; i < Count; i++)
            {
                if (_clouds[i].shotPenalty > penalty && CombatRules.IsInSquare(_clouds[i].centre, origin, isLarge)) penalty = _clouds[i].shotPenalty;
            }
            return 1f - penalty;
        }

        public void CopyFrom(ThunderClouds source)
        {
            Count = source.Count;
            for (int i = 0; i < Count; i++) _clouds[i] = source._clouds[i];
        }
    }

    /// <summary>
    /// Rules of the activated abilities, shared by the real battle, the previews and the AI's simulation.
    /// </summary>
    public static partial class CombatRules
    {
        public const int UnlimitedUses = int.MaxValue;
        public const int DashTurns = 3;
        public const int InvisibleTurns = 3;
        public const int CloudTurns = 3; // Turns of the stack that made the cloud
        public const int CloudDamagePerCreature = 10;
        public const int DeathWailRange = 3;
        public const float ScatterShotShare = 0.5f;
        public const int MinLeap = 2;
        public const float LeapRetaliation = 3f;
        public const float BattleDiveFactor = 2f;
        public const float RushDiveShare = 0.75f;
        public const int MinRushDiveCount = 5;
        public const float FlamestrikeFactor = 1.2f;
        public const float ForestRageInitiative = 5f;
        public const int MaxFortune = 3;
        public const int HealthPerArchangel = 100; // Restored by Resurrect Allies

        /// <summary>
        /// Where a diving stack is while it is in the air: far from everybody, so no aura, area or push reaches it.
        /// </summary>
        public static readonly Vector2Int OffBoard = new Vector2Int(-1000, -1000);

        private static readonly Dictionary<string, ActivatedAbility> ActivatedAbilitiesByKey = new Dictionary<string, ActivatedAbility>
        {
            { "calllightning", ActivatedAbility.CallLightning },
            { "deathwail", ActivatedAbility.DeathWail },
            { "explosion", ActivatedAbility.Explosion },
            { "harmtouch", ActivatedAbility.HarmTouch },
            { "layhands", ActivatedAbility.LayHands },
            { "dash", ActivatedAbility.Dash },
            { "scattershot", ActivatedAbility.ScatterShot },
            { "leap", ActivatedAbility.Leap },
            { "battledive", ActivatedAbility.BattleDive },
            { "rushdive", ActivatedAbility.RushDive },
            { "berserkerrage", ActivatedAbility.BerserkerRage },
            { "manafeed", ActivatedAbility.ManaFeed },
            { "siphonmana", ActivatedAbility.SiphonMana },
            { "harpoonstrike", ActivatedAbility.HarpoonStrike },
            { "teleportother", ActivatedAbility.TeleportOther },
            { "repair", ActivatedAbility.Repair },
            { "stormbolt", ActivatedAbility.StormBolt },
            { "stormcaller", ActivatedAbility.Stormcaller },
            { "flamestrike", ActivatedAbility.Flamestrike },
            { "rageoftheforest", ActivatedAbility.RageOfTheForest },
            { "invisibility", ActivatedAbility.Invisibility },
            { "channeling", ActivatedAbility.Channeling },
            { "stealammunition", ActivatedAbility.StealAmmunition },
            { "wheeloffortune", ActivatedAbility.WheelOfFortune },
            { "resurrectallies", ActivatedAbility.ResurrectAllies },
            { "randomcurse", ActivatedAbility.RandomCurse },
            { "randomblessing", ActivatedAbility.RandomBlessing }
        };

        /// <summary>
        /// Activated ability with this name, already reduced to lowercase letters and digits.
        /// </summary>
        public static ActivatedAbility GetActivatedAbility(string normalizedName)
        {
            return ActivatedAbilitiesByKey.TryGetValue(normalizedName, out ActivatedAbility ability) ? ability : ActivatedAbility.None;
        }

        /// <summary>
        /// How often a stack can use an ability in one battle.
        /// </summary>
        public static int GetAbilityUses(ActivatedAbility ability)
        {
            switch (ability)
            {
                case ActivatedAbility.None:
                    return 0;
                case ActivatedAbility.Explosion:
                case ActivatedAbility.RushDive:
                case ActivatedAbility.Repair:
                case ActivatedAbility.StormBolt:
                case ActivatedAbility.Flamestrike:
                case ActivatedAbility.RageOfTheForest: // Lasts for the rest of the battle
                case ActivatedAbility.Invisibility:
                case ActivatedAbility.StealAmmunition:
                case ActivatedAbility.ResurrectAllies:
                    return 1;
                case ActivatedAbility.WheelOfFortune:
                case ActivatedAbility.RandomCurse:
                case ActivatedAbility.RandomBlessing:
                    return 3;
                default:
                    return UnlimitedUses;
            }
        }

        public static AbilityTarget GetAbilityTarget(ActivatedAbility ability)
        {
            switch (ability)
            {
                case ActivatedAbility.CallLightning:
                case ActivatedAbility.HarmTouch:
                case ActivatedAbility.Leap:
                case ActivatedAbility.HarpoonStrike:
                case ActivatedAbility.StormBolt:
                case ActivatedAbility.Flamestrike:
                case ActivatedAbility.StealAmmunition:
                case ActivatedAbility.RandomCurse:
                    return AbilityTarget.Enemy;
                case ActivatedAbility.LayHands:
                case ActivatedAbility.Repair:
                case ActivatedAbility.ResurrectAllies:
                    return AbilityTarget.Friend;
                case ActivatedAbility.TeleportOther:
                case ActivatedAbility.WheelOfFortune:
                case ActivatedAbility.RandomBlessing:
                    return AbilityTarget.Anybody;
                case ActivatedAbility.ScatterShot:
                case ActivatedAbility.BattleDive:
                case ActivatedAbility.RushDive:
                case ActivatedAbility.Stormcaller:
                    return AbilityTarget.Tile;
                default:
                    return AbilityTarget.Nothing;
            }
        }

        /// <summary>
        /// Abilities that deal damage, as opposed to those that only change stats, mana or positions.
        /// </summary>
        public static bool IsDamaging(ActivatedAbility ability)
        {
            switch (ability)
            {
                case ActivatedAbility.CallLightning:
                case ActivatedAbility.DeathWail:
                case ActivatedAbility.Explosion:
                case ActivatedAbility.HarmTouch:
                case ActivatedAbility.ScatterShot:
                case ActivatedAbility.Leap:
                case ActivatedAbility.BattleDive:
                case ActivatedAbility.RushDive:
                case ActivatedAbility.BerserkerRage:
                case ActivatedAbility.HarpoonStrike:
                case ActivatedAbility.StormBolt:
                case ActivatedAbility.Stormcaller:
                case ActivatedAbility.Flamestrike:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Abilities that work by touch: the stack walks up to its target first, on the shortest way.
        /// </summary>
        public static bool IsTouch(ActivatedAbility ability) => ability == ActivatedAbility.HarmTouch || ability == ActivatedAbility.LayHands;

        /// <summary>
        /// Abilities that spend one unit of ammo and need a free shot.
        /// </summary>
        public static bool IsAimedShot(ActivatedAbility ability) => ability == ActivatedAbility.ScatterShot || ability == ActivatedAbility.HarpoonStrike;

        public static bool IsDive(ActivatedAbility ability) => ability == ActivatedAbility.BattleDive || ability == ActivatedAbility.RushDive;

        public static bool CanUse(in AbilityUser user)
        {
            if (user.ability == ActivatedAbility.None || user.usesLeft <= 0) return false;
            if (IsAimedShot(user.ability)) return user.canShoot;
            switch (user.ability)
            {
                case ActivatedAbility.Dash:
                    return !user.isInEffect;
                case ActivatedAbility.Invisibility:
                    return !user.isInEffect && !user.touchesEnemy;
                case ActivatedAbility.Leap:
                case ActivatedAbility.BattleDive:
                    return !user.isHeld;
                case ActivatedAbility.RushDive:
                    return !user.isHeld && user.count >= MinRushDiveCount;
                case ActivatedAbility.BerserkerRage:
                case ActivatedAbility.ManaFeed:
                case ActivatedAbility.SiphonMana:
                case ActivatedAbility.Channeling:
                case ActivatedAbility.StealAmmunition:
                    return user.amount > 0;
                default:
                    return true;
            }
        }

        public static bool CanTarget(ActivatedAbility ability, in AbilityVictim victim)
        {
            if (victim.isSelf || (victim.isInvisible && !victim.isFriendly)) return false;
            if (victim.traits.Has(CreatureTrait.Object) && (!IsDamaging(ability) || ability == ActivatedAbility.HarmTouch)) return false;
            switch (GetAbilityTarget(ability))
            {
                case AbilityTarget.Enemy when victim.isFriendly:
                case AbilityTarget.Friend when !victim.isFriendly:
                case AbilityTarget.Nothing:
                case AbilityTarget.Tile:
                    return false;
            }
            switch (ability)
            {
                case ActivatedAbility.Leap: return victim.isInReach;
                case ActivatedAbility.CallLightning: return !IsImmuneToSpell(victim.traits, SpellEffectKind.Damage, SpellElement.Air);
                case ActivatedAbility.HarmTouch: return victim.isInReach;
                case ActivatedAbility.LayHands: return victim.isInReach && (victim.isWounded || victim.isCursed);
                case ActivatedAbility.TeleportOther: return victim.isInReach && !victim.isAdjacent && !victim.isAnchored && victim.hasRoom;
                case ActivatedAbility.Repair: return victim.isWounded && victim.traits.Has(CreatureTrait.Mechanical);
                case ActivatedAbility.ResurrectAllies: return victim.hasLosses && !IsImmuneToSpell(victim.traits, SpellEffectKind.Resurrection, SpellElement.None);
                case ActivatedAbility.StealAmmunition: return victim.isInReach && victim.ammo > 0;
                case ActivatedAbility.WheelOfFortune: return !victim.traits.Has(CreatureTrait.ImmuneToMagic);
                case ActivatedAbility.RandomCurse:
                case ActivatedAbility.RandomBlessing:
                    return CountWorking(GetRandomSpells(ability, victim.isFriendly), victim.traits, victim.spellImmunity, victim.canBeCleansed) > 0;
                default: return true;
            }
        }

        /// <summary>
        /// Magical damage passes through Incorporeal bodies, but an Aura of Magic Resistance may shrug it off.
        /// </summary>
        public static bool IsMagicalDamage(ActivatedAbility ability)
        {
            return ability == ActivatedAbility.CallLightning || ability == ActivatedAbility.Explosion || ability == ActivatedAbility.Stormcaller;
        }

        /// <summary>
        /// Damage dealt by hand, which can miss Incorporeal bodies and carries the user's on-hit effects.
        /// </summary>
        public static bool IsPhysicalDamage(ActivatedAbility ability)
        {
            return IsDamaging(ability) && !IsMagicalDamage(ability) && ability != ActivatedAbility.DeathWail && ability != ActivatedAbility.HarmTouch;
        }

        /// <summary>
        /// Whether an ability with an area hits a stack, given the strike's origin and chosen tile.
        /// </summary>
        public static bool IsInStrikeArea(in AbilityStrike strike, in StrikeVictim victim)
        {
            switch (strike.ability)
            {
                case ActivatedAbility.DeathWail:
                    return !victim.isFriendly && GetFootprintDistance(strike.origin, strike.isUserLarge, victim.position, victim.isLarge) <= DeathWailRange;
                case ActivatedAbility.Explosion:
                    return !victim.isSelf && GetFootprintDistance(strike.origin, strike.isUserLarge, victim.position, victim.isLarge) <= 1;
                case ActivatedAbility.ScatterShot:
                case ActivatedAbility.Stormcaller:
                    return IsInSquare(strike.tile, victim.position, victim.isLarge);
                case ActivatedAbility.BattleDive:
                    return GetFootprintDistance(strike.tile, false, victim.position, victim.isLarge) == 0;
                case ActivatedAbility.RushDive:
                    return !victim.isFriendly && IsOnDiveLine(strike.origin, strike.isUserLarge, strike.tile, victim.position, victim.isLarge);
                default:
                    return false;
            }
        }

        /// <summary>
        /// Whether a tile belongs to the area of an ability, for the highlights.
        /// </summary>
        public static bool IsTileInStrikeArea(in AbilityStrike strike, Vector2Int tile)
        {
            return IsInStrikeArea(strike, new StrikeVictim { position = tile });
        }

        /// <summary>
        /// Damage an ability deals to one stack if it neither misses nor is resisted. Harm Touch, Leap and Berserker
        /// Rage are not covered: the first kills outright, the others are ordinary melee attacks.
        /// </summary>
        public static int GetStrikeDamage(in AbilityStrike strike, in StrikeVictim victim)
        {
            Combatant target = victim.stats;
            switch (strike.ability)
            {
                case ActivatedAbility.CallLightning:
                    return GetCallLightningDamage(strike.user.count, target.traits, target.allies, target.enemies);
                case ActivatedAbility.DeathWail:
                    return GetDeathWailDamage(strike.user.count, victim.morale,
                        GetFootprintDistance(strike.origin, strike.isUserLarge, victim.position, victim.isLarge), target.traits);
                case ActivatedAbility.Explosion:
                    return GetSpellDamage(GetExplosionDamage(strike.spellPower), SpellElement.Fire, target.traits, target.allies, target.enemies, victim.fireMark);
                case ActivatedAbility.Stormcaller:
                    return GetSpellDamage(CloudDamagePerCreature * strike.user.count, SpellElement.Air, target.traits, target.allies, target.enemies, 0f);
                case ActivatedAbility.ScatterShot:
                    return GetShotDamage(GetPartialDamage(strike.rawDamage, ScatterShotShare), strike.user, target, GetTileDistance(strike.origin, strike.tile),
                        GetFootprintDistance(strike.origin, strike.isUserLarge, victim.position, victim.isLarge));
                case ActivatedAbility.HarpoonStrike:
                    return GetShotDamage(strike.rawDamage, strike.user, target, GetTileDistance(strike.origin, victim.position),
                        GetFootprintDistance(strike.origin, strike.isUserLarge, victim.position, victim.isLarge));
                case ActivatedAbility.BattleDive:
                    return GetMeleeDamage(ScaleRawDamage(strike.rawDamage, BattleDiveFactor), strike.user, target, 0);
                case ActivatedAbility.RushDive:
                    return GetMeleeDamage(ScaleRawDamage(strike.rawDamage, RushDiveShare), strike.user, target, 0);
                case ActivatedAbility.Flamestrike:
                    return GetMeleeDamage(ScaleRawDamage(strike.rawDamage, FlamestrikeFactor), strike.user, target, 0);
                case ActivatedAbility.StormBolt:
                    return GetMeleeDamage(strike.rawDamage, strike.user, target, 0);
                default:
                    return 0;
            }
        }

        private static int GetTileDistance(Vector2Int a, Vector2Int b) => Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y));

        /// <summary>
        /// Raw damage of a strike that an ability makes stronger or weaker.
        /// </summary>
        public static int ScaleRawDamage(int rawDamage, float factor)
        {
            return factor == 1f ? rawDamage : Mathf.Max(1, Mathf.FloorToInt(rawDamage * factor + 0.01f));
        }

        /// <summary>
        /// Air damage of Call Lightning: no Magic-proof skin helps, immunity does.
        /// </summary>
        public static int GetCallLightningDamage(int stackSize, CreatureTrait own, CreatureTrait allies, CreatureTrait enemies)
        {
            const CreatureTrait magicProof = CreatureTrait.MagicProof25 | CreatureTrait.MagicProof50 | CreatureTrait.MagicProof75;
            return GetSpellDamage(30 * stackSize, SpellElement.Air, own & ~magicProof, allies, enemies, 0f);
        }

        /// <summary>
        /// Damage of Death Wail: the lower the enemy's morale, the worse. Half as much on every tile further away.
        /// </summary>
        public static int GetDeathWailDamage(int stackSize, int morale, int distance, CreatureTrait target)
        {
            if (distance > DeathWailRange || target.Has(CreatureTrait.Undead | CreatureTrait.Mechanical | CreatureTrait.Object)) return 0;
            int damage = Mathf.Max(0, 10 - morale) * 2 * stackSize;
            return damage >> (Mathf.Max(1, distance) - 1);
        }

        /// <summary>
        /// Fire damage of Explosion, before resistances.
        /// </summary>
        public static int GetExplosionDamage(int spellPower) => 9 + 9 * spellPower;

        /// <summary>
        /// Leap: tiles are counted like a flight, in straight steps.
        /// </summary>
        public static int GetLeapDistance(Vector2Int from, Vector2Int to) => Mathf.Abs(from.x - to.x) + Mathf.Abs(from.y - to.y);

        public static bool IsInLeapRange(int distance, int speed) => distance >= MinLeap && distance <= 2 * speed;

        /// <summary>
        /// Attack gained for the strike at the end of a leap: 10% per tile.
        /// </summary>
        public static int GetLeapAttackBonus(int attack, int distance) => Mathf.RoundToInt(Mathf.Max(0, attack) * 0.1f * distance);

        /// <summary>
        /// Mana Siphon Mana drains: an eighth of the stack size, rounded half up.
        /// </summary>
        public static int GetSiphonedMana(int stackSize, int heroMana) => Mathf.Min(heroMana, (stackSize + 4) / 8);

        /// <summary>
        /// Share of the siphoned mana for the caster at `index`. What does not divide evenly goes to the first ones.
        /// </summary>
        public static int GetSiphonShare(int siphoned, int casters, int index) => siphoned / casters + (index < siphoned % casters ? 1 : 0);

        public static int GetRepairAmount(int stackSize, int currentHealth, int maxHealth) => Mathf.Min(5 * stackSize, maxHealth - currentHealth);

        public static int GetAllyResurrection(int stackSize) => HealthPerArchangel * stackSize;

        public static int GetStolenAmmo(int stackSize, int weeklyGrowth) => stackSize / Mathf.Max(1, weeklyGrowth);

        /// <summary>
        /// Spell Power a channeling stack lends its hero.
        /// </summary>
        public static int GetChannelBonus(int spellPower, int heroKnowledge) => Mathf.Min(spellPower, heroKnowledge);

        /// <summary>
        /// Whether a footprint touches the 3x3 square around a tile.
        /// </summary>
        public static bool IsInSquare(Vector2Int centre, Vector2Int origin, bool isLarge)
        {
            return GetFootprintDistance(centre, false, origin, isLarge) <= 1;
        }

        /// <summary>
        /// Whether a Rush Dive hits a footprint: it follows the line from the stack's old place through the chosen tile,
        /// up to the edge of the arena.
        /// </summary>
        public static bool IsOnDiveLine(Vector2Int from, bool isDiverLarge, Vector2Int through, Vector2Int origin, bool isLarge)
        {
            AttackArea line = new AttackArea { attacker = from, isAttackerLarge = isDiverLarge, target = through };
            int span = isLarge ? 1 : 0;
            for (int dx = 0; dx <= span; dx++)
            {
                for (int dy = 0; dy <= span; dy++)
                {
                    if (IsOnLineOfFire(line, new Vector2Int(origin.x + dx, origin.y + dy))) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Expected damage multiplier of Good and Bad Luck: 10% per point to deal double, or half, damage.
        /// </summary>
        public static float GetExpectedLuckMultiplier(int luck)
        {
            return luck >= 0 ? 1f + Mathf.Min(1f, luck * 0.1f) : 1f - 0.5f * Mathf.Min(1f, -luck * 0.1f);
        }

        /// <summary>
        /// Order in which abilities pick between equally good tiles, so that no list order ever matters.
        /// </summary>
        public static bool IsBetterTile(int cost, Vector2Int tile, int bestCost, Vector2Int bestTile)
        {
            if (cost != bestCost) return cost < bestCost;
            return tile.y != bestTile.y ? tile.y < bestTile.y : tile.x < bestTile.x;
        }

        /// <summary>
        /// Squared distance between two footprint centres, in half tiles.
        /// </summary>
        public static int GetCentreDistance(Vector2Int from, bool isFromLarge, Vector2Int to, bool isToLarge)
        {
            Vector2Int offset = GetCentreOffset(from, isFromLarge, to, isToLarge);
            return offset.x * offset.x + offset.y * offset.y;
        }
    }
}
