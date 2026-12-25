using System.Collections.Generic;
using UnityEngine;
using HommClone.Creatures;
using HommClone.Spells;

namespace HommClone.AI
{
    /// <summary>
    /// A spell as one caster casts it, with its mastery already applied. Never changes during a search.
    /// </summary>
    public sealed class VirtualSpell
    {
        public string name;
        public SpellEffectKind kind;
        public SpellId id;
        public SpellMastery mastery;
        public SpellElement element;
        public SpellShape shape;
        public SpellRider rider; // Only if the caster has the perk for it
        public bool isWeakened;  // Cast by a neutral creature
        public int manaCost;     // Before a hero's Energy Channel discount
        public int level;
        public int powerBonus;   // Extra Spell Power from the caster's perks
        public VirtualStackState conjured; // What a Summoning spell calls, as it enters the battle

        /// <summary>
        /// Mirrors Spell.IsAreaOfEffect: cast at a tile instead of a stack.
        /// </summary>
        public bool IsArea => shape != SpellShape.Target && shape != SpellShape.Chain;

        /// <summary>
        /// Mirrors SummoningSpell.IsPlaced: puts something on free tiles.
        /// </summary>
        public bool IsPlaced => kind == SpellEffectKind.Summoning || kind == SpellEffectKind.Trap;

        /// <summary>
        /// Whether all it does happens at once, so that even the last turn of a search can judge it.
        /// </summary>
        public bool IsImmediate => kind == SpellEffectKind.Damage || kind == SpellEffectKind.Resurrection;
    }

    /// <summary>
    /// Represents a lightweight virtual stack snapshot for AI simulation. Also stands for a sideline hero
    /// (`isHero`), who takes turns but is never on the board and cannot be targeted.
    /// </summary>
    public partial class VirtualStackState
    {
        public int id;
        public string name;
        public int playerIndex;
        public Vector2Int gridPosition;
        public int count;
        public int initialCount;  // Count when the search started; used to value fully destroyed stacks
        public int startingCount; // Count when the battle started; healing never goes beyond it
        public int currentHealth;
        public int bonusHealth;   // Temporary health from Bear Roar, lost first
        public int currentAmmo;
        public int maxHealth;
        public CreatureTrait traits;
        public CombatAbility abilities;
        public int attack;        // Attack and Defense without adjacent auras and Defensive Stance
        public int defense;
        public int speed;
        public float initiative;
        public float atb;
        public int defendBonus;   // Part of `defense` that expires at this stack's next turn start
        public int minDamage;
        public int maxDamage;
        public float luckDamageMultiplier = 1f; // Expected value of the Good/Bad Luck roll
        public int moraleBeforeAura;  // Morale without any aura or ability
        public int deathStarePenalty; // Morale this stack's aura removes from every enemy stack
        public bool isGoodMoraleTurn; // Playing (or waiting to play) a Good Morale extra turn, which cannot roll again
        public bool hasJustWaited;    // Limits the search to one Wait between two real actions
        public bool isRanged;
        public bool isFlying;
        public bool isLarge;
        public bool hasMoved;           // Left its starting tile, which ends Defensive Stance and Hold Ground
        public bool hasPendingManaRaid; // Mana Destroyer or Mana Stealer whose first turn is still to come
        public bool hasRetaliatedThisRound;
        public int retaliationsSinceTurn;
        public int tilesWalked;         // Since its last turn started
        public bool isRooted;           // Take Roots: unlimited retaliation until the next turn
        public bool hasStandYourGround;
        public bool hasUnlimitedRetaliation;
        public bool hasNoEnemyRetaliation;
        public bool hasFearAttack;
        public float fearTriggerChance;
        public int aiValuePerUnit;
        public int luck;            // Outside balanced battles, only steers Prismatic Breath; `luckDamageMultiplier` covers damage
        public bool isBalanced;     // Attacks deal average damage, and Luck and Morale are part of the rules instead of chances
        public int steadyMorale;    // Already part of `initiative`, in balanced battles only
        public CreatureData creatureType; // The same object for all stacks of one creature

        // Casting. `spells` lists the caster's real spells in the same order.
        public bool isHero;
        public int heroSpellPower;
        public int weeklyGrowth = 1; // A stack's Spell Power depends on how many weeks of growth it holds
        public VirtualSpell[] spells;
        public int maxMana;
        public int currentMana;
        public float powerPerMana;   // Worth of unspent mana in the evaluation

        // Haste and Slow. Both can be active at once; recasting one replaces it.
        public float initiativeBeforeEffects;
        public float hasteBonus;
        public int hasteTurns;
        public float slowPenalty;
        public int slowTurns;

        // On-hit effects. Whatever only triggers by chance is stored at its expected strength.
        public float sleepChance;    // Chance that the stack is asleep
        public float sleepDelay;     // ATB it is expected to sleep away, already taken off `atb`
        public int poisonDamage;
        public int poisonTurns;
        public int woundSpeedLoss;   // Crippling Wound, already taken off `speed`
        public float woundPenalty;
        public int woundTurns;
        public float fireMark;       // Extra share of Fire damage taken
        public int fireMarkTurns;
        public int frostbite;        // Extra physical damage taken until the next turn, in percent
        public float armourBurn;     // Chance that fire has softened its armour
        public int armourBurnTurns;
        public int rageTurns;        // Battle Rage; its Attack is already part of `attack`
        public int roarMorale;       // Bear Roar, already part of `moraleBeforeAura`
        public int roarTurns;
        public ulong entanglers;     // Treants whose roots hold this stack, one bit per index in the state's stacks

        // Activated ability and its lasting effects
        public ActivatedAbility ability;
        public int abilityUses;
        public bool isUnseen;        // An enemy the AI cannot see: kept off the board, and only passes its turns
        public bool isDiving;        // Kept off the board too, until its next turn
        public Vector2Int diveOrigin;
        public Vector2Int diveTile;  // Negative if the AI does not know it
        public float dashBonus;
        public int dashTurns;
        public int invisibleTurns;
        public int berserkShift;     // Defense turned into Attack until the next turn
        public int fortuneLuck;      // Already part of `luck`
        public int fortuneTurns;
        public int channelBonus;     // Spell Power lent to its hero
        public bool isForestRaging;
        public int stolenAmmo;       // Lost to Steal Ammunition since the search started
        public int knowledge;        // Of a hero

        public bool IsDead => count <= 0;
        public bool IsOffBoard => isDiving || isUnseen;
        public bool HasHitEffects => abilities != CombatAbility.None || vampirism.turns > 0;

        /// <summary>
        /// Mirrors CreatureStack.IsHiddenFrom.
        /// </summary>
        public bool IsHiddenFrom(int player) => IsOffBoard || (invisibleTurns > 0 && player != playerIndex);

        /// <summary>
        /// Mirrors CreatureStack.SpellPower. For a hero, without any Channeling.
        /// </summary>
        public int SpellPower
        {
            get
            {
                if (isHero) return heroSpellPower;
                return count <= 0 ? 1 : CombatRules.GetCreatureSpellPower(count, weeklyGrowth);
            }
        }

        public bool CanRetaliateAgainst(VirtualStackState attacker)
        {
            if (IsDead || IsObject || attacker == null || attacker.IsDead) return false;
            if (IsControlled || confusion.amount >= 100 || (blindTurns > 0f && isBlindedByExpert)) return false;
            if (attacker.hasNoEnemyRetaliation || attacker.invisibleTurns > 0) return false;
            return hasUnlimitedRetaliation || isRooted || !hasRetaliatedThisRound;
        }

        /// <summary>
        /// Mirrors Spell.CanAffect.
        /// </summary>
        public bool CanBeAffectedBySpell(VirtualSpell spell)
        {
            if (IsDead || (spell.level <= immunity.amount && spell.element != SpellElement.Physical) || CombatRules.IsImmuneToSpell(traits, spell.kind, spell.element)) return false;
            if (spell.kind == SpellEffectKind.Resurrection && MissingHealth <= 0) return false;
            if (spell.kind == SpellEffectKind.Duplication && tier > CombatRules.GetSummoningAmount(spell.id, spell.mastery, 0)) return false;
            return spell.kind != SpellEffectKind.Control || CombatRules.CanControl(tier, spell.mastery);
        }

        /// <summary>
        /// Whether it suffers from magic that Lay Hands removes.
        /// </summary>
        public bool IsCursed => slowTurns > 0 || fortuneLuck < 0 || armourBurnTurns > 0 || frostbite > 0 || HasCurse;

        /// <summary>
        /// Stack power including the wounded top creature as a fraction, so chip damage has value.
        /// </summary>
        public float Power => IsDead ? 0f : (count - 1 + (float)currentHealth / Mathf.Max(1, maxHealth)) * aiValuePerUnit;

        public int TotalHealth => IsDead ? 0 : (count - 1) * maxHealth + currentHealth;

        /// <summary>
        /// Mirrors CreatureStack.OnTurnStart: retaliation is restored, defend bonuses expire and effects tick down.
        /// </summary>
        public void BeginTurn()
        {
            hasRetaliatedThisRound = false;
            retaliationsSinceTurn = 0;
            tilesWalked = 0;
            isRooted = false;
            sleepChance = 0f;
            sleepDelay = 0f;
            frostbite = 0;
            defense -= defendBonus;
            defendBonus = 0;
            if (berserkShift != 0)
            {
                attack -= berserkShift;
                defense += berserkShift;
                berserkShift = 0;
            }
            if (IsBlessed) TickBlessings();
            if (HasDarkMagic) TickDarkMagic();
            if ((hasteTurns | slowTurns | woundTurns | fireMarkTurns | armourBurnTurns | rageTurns | roarTurns | dashTurns | invisibleTurns | fortuneTurns) != 0) TickEffects();
        }

        private void TickEffects()
        {
            if (hasteTurns > 0 && --hasteTurns == 0) hasteBonus = 0f;
            if (slowTurns > 0 && --slowTurns == 0) slowPenalty = 0f;
            if (fireMarkTurns > 0 && --fireMarkTurns == 0) fireMark = 0f;
            if (armourBurnTurns > 0 && --armourBurnTurns == 0) armourBurn = 0f;
            if (dashTurns > 0 && --dashTurns == 0) dashBonus = 0f;
            if (invisibleTurns > 0) invisibleTurns--;
            if (fortuneTurns > 0 && --fortuneTurns == 0) SetFortune(0);
            if (rageTurns > 0 && --rageTurns == 0) attack -= CombatRules.BattleRageAttack;
            if (woundTurns > 0 && --woundTurns == 0)
            {
                speed += woundSpeedLoss;
                woundSpeedLoss = 0;
                woundPenalty = 0f;
            }
            if (roarTurns > 0 && --roarTurns == 0)
            {
                moraleBeforeAura -= roarMorale;
                roarMorale = 0;
                bonusHealth = 0;
            }
            RefreshInitiative();
        }

        /// <summary>
        /// Mirrors CreatureStack.SufferSpellRider for an effect that happens with the given chance.
        /// </summary>
        public void SufferSpellRider(SpellRider rider, float chance, int turns, int casterLevel)
        {
            if (IsDead) return;
            if (rider == SpellRider.Freeze || rider == SpellRider.Stun)
            {
                atb = Mathf.Lerp(atb, CombatRules.GetAtbAfterRider(atb, rider), chance);
            }
            else if (rider == SpellRider.Burn && !traits.Has(CreatureTrait.Armoured))
            {
                armourBurn = Mathf.Lerp(armourBurn, 1f, chance);
                RenewEffect(ref armourBurnTurns, chance, turns);
                armourBurnLevel = casterLevel;
            }
        }

        private float InitiativeBeforeControl => Mathf.Max(1f, initiativeBeforeEffects + hasteBonus + dashBonus - slowPenalty - woundPenalty +
                                                               (rageTurns > 0 ? CombatRules.BattleRageInitiative : 0f));

        private void RefreshInitiative()
        {
            if (initiativeBeforeEffects <= 0f) return; // Crystals and barriers never get a turn
            float own = steadyMorale == 0 ? InitiativeBeforeControl : CombatRules.AddSteadyMorale(InitiativeBeforeControl, steadyMorale);
            initiative = IsControlled ? CombatRules.GetControlledInitiative(own, controlPace) : own;
        }

        public void SetSteadyMorale(int morale)
        {
            if (steadyMorale == morale) return;
            steadyMorale = morale;
            RefreshInitiative();
        }

        public void StartDash()
        {
            dashBonus = InitiativeBeforeControl;
            dashTurns = CombatRules.DashTurns;
            RefreshInitiative();
        }

        /// <summary>
        /// Rage of the Forest, for the rest of the battle. The state must release the stacks its roots held.
        /// </summary>
        public void StartForestRage()
        {
            int shift = Mathf.Max(0, defense) / 2;
            attack += shift;
            defense -= shift;
            abilities &= ~CombatAbility.EntanglingRoots;
            isForestRaging = true;
            initiativeBeforeEffects += CombatRules.ForestRageInitiative;
            RefreshInitiative();
        }

        public void GoBerserk()
        {
            berserkShift = Mathf.Max(0, defense);
            attack += berserkShift;
            defense -= berserkShift;
        }

        /// <summary>
        /// Wheel of Fortune: a new spin replaces the old one, but good and bad luck cancel each other.
        /// </summary>
        public void ChangeFortune(int change, int turns, int casterLevel)
        {
            bool cancels = fortuneLuck * change < 0;
            SetFortune(cancels ? 0 : change);
            fortuneTurns = cancels ? 0 : Mathf.Max(1, turns);
            fortuneLevel = casterLevel;
        }

        private void SetFortune(int change)
        {
            SetLuck(luck + change - fortuneLuck);
            fortuneLuck = change;
        }

        public void SetLuck(int value)
        {
            luck = value;
            luckDamageMultiplier = isBalanced ? 1f : CombatRules.GetExpectedLuckMultiplier(value);
        }

        /// <summary>
        /// Crippling Wound that triggers with the given chance. As in the real game, a new one replaces the old.
        /// </summary>
        public void SufferCripplingWound(float chance)
        {
            int oldLoss = woundSpeedLoss;
            float oldPenalty = woundPenalty;
            speed += oldLoss;
            woundPenalty = 0f;
            woundSpeedLoss = Mathf.RoundToInt(Mathf.Lerp(oldLoss, CombatRules.GetCripplingSpeedLoss(speed), chance));
            woundPenalty = Mathf.Lerp(oldPenalty, InitiativeBeforeControl * CombatRules.CripplingInitiativeLoss, chance);
            RenewEffect(ref woundTurns, chance);
            speed -= woundSpeedLoss;
            RefreshInitiative();
        }

        public void SufferFireMark(float chance)
        {
            fireMark = Mathf.Lerp(fireMark, 1f, chance);
            RenewEffect(ref fireMarkTurns, chance);
        }

        /// <summary>
        /// An effect that is already active only starts over if triggering it again is likely.
        /// </summary>
        private static void RenewEffect(ref int turns, float chance, int duration = CombatRules.EffectTurns)
        {
            if (turns == 0 || chance >= 0.5f) turns = duration;
        }

        private void StartBattleRage()
        {
            if (rageTurns == 0) attack += CombatRules.BattleRageAttack;
            rageTurns = CombatRules.EffectTurns;
            RefreshInitiative();
        }

        /// <summary>
        /// Bear Roar that frightened somebody with the given chance.
        /// </summary>
        public void Embolden(float chance)
        {
            if (chance >= 0.5f)
            {
                moraleBeforeAura += 1 - roarMorale;
                roarMorale = 1;
            }
            bonusHealth = Mathf.RoundToInt(Mathf.Lerp(bonusHealth, TotalHealth * CombatRules.RoarHealthBonus, chance));
            RenewEffect(ref roarTurns, chance);
        }

        /// <summary>
        /// Every turn slept through costs a full bar of ATB, so sleep is a delay of its expected length.
        /// </summary>
        public void FallAsleep(float chance, int turns)
        {
            sleepChance = chance;
            sleepDelay = 100f * turns * chance;
            atb -= sleepDelay;
        }

        /// <summary>
        /// Gives back the turns a sleeping stack has not yet missed.
        /// </summary>
        private void WakeUp()
        {
            while (atb < 0f && sleepDelay > 0f)
            {
                float turn = Mathf.Min(100f, sleepDelay);
                atb += turn;
                sleepDelay -= turn;
            }
            sleepChance = 0f;
            sleepDelay = 0f;
        }

        /// <summary>
        /// Resets the ATB with the given chance. The delay of a sleeping stack stays.
        /// </summary>
        public void LoseATB(float chance)
        {
            if (atb > 0f) atb *= 1f - chance;
        }

        public void Heal(int amount)
        {
            if (!IsDead) CombatRules.Heal(ref count, ref currentHealth, maxHealth, Mathf.Max(startingCount, count), amount);
        }

        public void Defend(int bonus)
        {
            bonus = CombatRules.GetDefendBonus(bonus, defense, abilities, hasStandYourGround);
            isRooted = abilities.Has(CombatAbility.TakeRoots);
            defendBonus += bonus;
            defense += bonus;
        }

        public VirtualStackState Clone()
        {
            return (VirtualStackState)MemberwiseClone(); // Value types, plus strings and spells that never change
        }

        /// <summary>
        /// Copies everything that can change during a simulated battle. Both stacks must be clones of the same
        /// original, so fields that are fixed for the whole search (base stats, own traits, ids) already match.
        /// A new field that the simulation modifies must be added here.
        /// </summary>
        public void CopyMutableFrom(VirtualStackState source)
        {
            gridPosition = source.gridPosition;
            count = source.count;
            currentHealth = source.currentHealth;
            currentAmmo = source.currentAmmo;
            bonusHealth = source.bonusHealth;
            attack = source.attack;
            speed = source.speed;
            moraleBeforeAura = source.moraleBeforeAura;
            defense = source.defense;
            defendBonus = source.defendBonus;
            atb = source.atb;
            hasRetaliatedThisRound = source.hasRetaliatedThisRound;
            retaliationsSinceTurn = source.retaliationsSinceTurn;
            tilesWalked = source.tilesWalked;
            isRooted = source.isRooted;
            isGoodMoraleTurn = source.isGoodMoraleTurn;
            hasJustWaited = source.hasJustWaited;
            hasMoved = source.hasMoved;
            hasPendingManaRaid = source.hasPendingManaRaid;
            currentMana = source.currentMana;
            initiative = source.initiative;
            hasteBonus = source.hasteBonus;
            hasteTurns = source.hasteTurns;
            slowPenalty = source.slowPenalty;
            slowTurns = source.slowTurns;
            sleepChance = source.sleepChance;
            sleepDelay = source.sleepDelay;
            poisonDamage = source.poisonDamage;
            poisonTurns = source.poisonTurns;
            woundSpeedLoss = source.woundSpeedLoss;
            woundPenalty = source.woundPenalty;
            woundTurns = source.woundTurns;
            fireMark = source.fireMark;
            fireMarkTurns = source.fireMarkTurns;
            frostbite = source.frostbite;
            armourBurn = source.armourBurn;
            armourBurnTurns = source.armourBurnTurns;
            rageTurns = source.rageTurns;
            roarMorale = source.roarMorale;
            roarTurns = source.roarTurns;
            entanglers = source.entanglers;
            abilities = source.abilities;
            initiativeBeforeEffects = source.initiativeBeforeEffects;
            luck = source.luck;
            isBalanced = source.isBalanced;
            steadyMorale = source.steadyMorale;
            luckDamageMultiplier = source.luckDamageMultiplier;
            abilityUses = source.abilityUses;
            isDiving = source.isDiving;
            diveOrigin = source.diveOrigin;
            diveTile = source.diveTile;
            dashBonus = source.dashBonus;
            dashTurns = source.dashTurns;
            invisibleTurns = source.invisibleTurns;
            berserkShift = source.berserkShift;
            fortuneLuck = source.fortuneLuck;
            fortuneTurns = source.fortuneTurns;
            channelBonus = source.channelBonus;
            isForestRaging = source.isForestRaging;
            stolenAmmo = source.stolenAmmo;
            CopyMagicFrom(source);
        }

        /// <param name="maximumChance">Chance of dealing maximum damage instead of a random amount.</param>
        public int CalculateRawDamage(float maximumChance = 0f)
        {
            if (isBalanced)
            {
                int highestRoll = CombatRules.GetMaximumRoll(minDamage, maxDamage, count, weakness.amount, frenzyBonus);
                int average = CombatRules.GetAverageRoll(CombatRules.GetMinimumRoll(minDamage, maxDamage, count, strength.amount, weakness.amount, frenzyBonus), highestRoll);
                return Mathf.Max(1, maximumChance > 0f ? Mathf.RoundToInt(Mathf.Lerp(average, highestRoll, maximumChance)) : average);
            }

            float lowest = minDamage;
            float highest = maxDamage;
            if ((strength.amount | weakness.amount | frenzyBonus) != 0)
            {
                lowest = (float)CombatRules.GetMinimumRoll(minDamage, maxDamage, count, strength.amount, weakness.amount, frenzyBonus) / Mathf.Max(1, count);
                highest = (float)CombatRules.GetMaximumRoll(minDamage, maxDamage, count, weakness.amount, frenzyBonus) / Mathf.Max(1, count);
            }
            float avgDmg = Mathf.Lerp((lowest + highest) / 2f, highest, maximumChance);
            return Mathf.Max(1, Mathf.RoundToInt(avgDmg * count * luckDamageMultiplier));
        }

        public void MoveTo(Vector2Int tile, int steps)
        {
            tilesWalked += steps;
            hasMoved |= tile != gridPosition;
            gridPosition = tile;
        }

        /// <summary>
        /// Damages this stack alone. During a simulation use VirtualBattleState.Damage, so its allies notice its death.
        /// </summary>
        /// <param name="isHit">An attack or a damaging spell, which ends sleep and Blindness.</param>
        public void TakeDamage(int damageDealt, bool isHit)
        {
            if (damageDealt <= 0 || count <= 0) return;
            if (isHit)
            {
                if (sleepDelay > 0f) WakeUp();
                blindTurns = 0f;
            }
            if (shield.turns > 0 && !IsPhantom) damageDealt -= DamageArcaneArmor(damageDealt);
            if (bonusHealth > 0)
            {
                int absorbed = Mathf.Min(bonusHealth, damageDealt);
                bonusHealth -= absorbed;
                damageDealt -= absorbed;
            }
            int totalHealthBefore = (count - 1) * maxHealth + currentHealth;

            if (damageDealt >= totalHealthBefore)
            {
                count = 0;
                currentHealth = 0;
                return;
            }

            int troopsTaken = damageDealt / maxHealth;
            int remainingHealthDamage = damageDealt % maxHealth;

            count -= troopsTaken;
            if (currentHealth > remainingHealthDamage)
            {
                currentHealth -= remainingHealthDamage;
            }
            else
            {
                count -= 1;
                currentHealth = currentHealth + maxHealth - remainingHealthDamage;
            }

            if (count <= 0)
            {
                count = 0;
                currentHealth = 0;
            }
            else if (abilities.Has(CombatAbility.BattleRage))
            {
                StartBattleRage();
            }
        }
    }

    /// <summary>
    /// Tiles a stack can end its move on, as cell indices (x + y * gridWidth).
    /// </summary>
    public class ReachMap
    {
        public readonly int[] steps;  // Move cost per cell; 0 on the stack's own tile, -1 where it cannot stop
        public readonly int[] from;   // Previous cell of the walk to a reached cell
        public readonly int[] tiles;  // Reached cells in discovery order, without the stack's own tile
        public int count;

        public ReachMap(int cells)
        {
            steps = new int[cells];
            from = new int[cells];
            tiles = new int[cells];
        }
    }

    /// <summary>
    /// Working memory shared by every state of one search, so visiting a node allocates nothing.
    /// Belongs to a single search and is therefore never touched by two threads.
    /// </summary>
    internal sealed class SearchScratch
    {
        public readonly bool[] obstacles;
        public readonly int[] occupants;       // 0 = free, -1 = obstacle, otherwise index in `stacks` + 1
        public readonly int[] queue;
        public readonly ReachMap activeReach;  // The acting stack
        public readonly ReachMap probeReach;   // Any other stack
        public readonly float[] threat;
        public readonly int[][] distanceMaps;  // Filled on demand; obstacles never change during a search
        public readonly float[] blastValue;    // Net value of an area spell centred on each cell, then of a turned one
        public readonly ulong[] blastVictims;  // Which stacks it would hit, one bit per index in `stacks`
        public readonly int[] blastDamage;     // Damage of the area spell or attack being resolved, per index in `stacks`
        public readonly int[] chain = new int[CombatRules.ChainLightningHops + 1]; // Stacks a Chain Lightning strikes
        public readonly AreaStack[] areaStacks; // The stacks, as the rules for attacks that hit several of them see them
        public readonly CreatureTrait traitsInBattle; // Every trait any stack has, to skip looking for absent auras
        public readonly CombatAbility abilitiesInBattle;

        public SearchScratch(VirtualBattleState state)
        {
            int cells = state.gridWidth * state.gridHeight;
            obstacles = new bool[cells];
            for (int cell = 0; cell < cells; cell++)
            {
                obstacles[cell] = state.IsObstacle(cell % state.gridWidth, cell / state.gridWidth);
            }
            occupants = new int[cells];
            queue = new int[cells];
            activeReach = new ReachMap(cells);
            probeReach = new ReachMap(cells);
            threat = new float[cells];
            distanceMaps = new int[cells * 8][];
            blastValue = new float[cells * 2];
            blastVictims = new ulong[cells * 2];
            blastDamage = new int[state.stacks.Count];
            areaStacks = new AreaStack[state.stacks.Count];
            foreach (var stack in state.stacks)
            {
                traitsInBattle |= stack.traits;
                abilitiesInBattle |= stack.abilities;
            }
            foreach (var hero in state.heroes)
            {
                if (hero.spells == null) continue;
                foreach (var spell in hero.spells)
                {
                    if (spell.conjured == null) continue;
                    traitsInBattle |= spell.conjured.traits;
                    abilitiesInBattle |= spell.conjured.abilities;
                }
            }
        }
    }

    /// <summary>
    /// Represents a dynamic virtual battlefield state used for Minimax simulation.
    /// </summary>
    public partial class VirtualBattleState
    {
        public const int DefendDefenseBonus = 5;

        public List<VirtualStackState> stacks = new List<VirtualStackState>();
        public List<VirtualStackState> heroes = new List<VirtualStackState>(); // Sideline heroes taking part in the turn order
        public int gridWidth = 10;
        public int gridHeight = 12;
        public bool[,] obstacles;
        public bool usesMorale;
        public FireGround fire; // Only set in battles with a Liquid Flame Breath or a Firewall
        public ThunderClouds clouds; // Only set in battles with a Stormcaller
        public MineField mines; // Only set in battles with a Fire Trap that the acting player knows of

        private SearchScratch _scratch;
        private SearchScratch Scratch => _scratch ??= new SearchScratch(this);

        public VirtualBattleState Clone()
        {
            VirtualBattleState clone = new VirtualBattleState
            {
                gridWidth = this.gridWidth,
                gridHeight = this.gridHeight,
                usesMorale = this.usesMorale,
                obstacles = this.obstacles, // Shared immutable reference
                _firstSlot = this._firstSlot,
                _scratch = this.Scratch
            };
            if (fire != null)
            {
                clone.fire = new FireGround(gridWidth, gridHeight);
                clone.fire.CopyFrom(fire);
            }
            if (clouds != null)
            {
                clone.clouds = new ThunderClouds();
                clone.clouds.CopyFrom(clouds);
            }
            if (mines != null)
            {
                clone.mines = new MineField(gridWidth, gridHeight);
                clone.mines.CopyFrom(mines);
            }
            foreach (var s in this.stacks)
            {
                clone.stacks.Add(s.Clone());
            }
            foreach (var hero in this.heroes)
            {
                clone.heroes.Add(hero.Clone());
            }
            return clone;
        }

        /// <summary>
        /// Overwrites this state with another clone of the same battle, without allocating.
        /// </summary>
        public void CopyFrom(VirtualBattleState source)
        {
            for (int i = 0; i < stacks.Count; i++)
            {
                if (i >= _firstSlot)
                {
                    if (stacks[i].IsEmptySlot && source.stacks[i].IsEmptySlot) continue;
                    stacks[i].CopyFixedFrom(source.stacks[i]);
                }
                stacks[i].CopyMutableFrom(source.stacks[i]);
            }
            for (int i = 0; i < heroes.Count; i++)
            {
                heroes[i].CopyMutableFrom(source.heroes[i]);
            }
            fire?.CopyFrom(source.fire);
            clouds?.CopyFrom(source.clouds);
            mines?.CopyFrom(source.mines);
        }

        public int ToCell(Vector2Int pos) => pos.x + pos.y * gridWidth;
        public Vector2Int ToPosition(int cell) => new Vector2Int(cell % gridWidth, cell / gridWidth);

        public bool IsObstacle(int x, int y)
        {
            if (obstacles == null) return false;
            if (x < 0 || y < 0 || x >= obstacles.GetLength(0) || y >= obstacles.GetLength(1))
                return true;
            return obstacles[x, y];
        }

        public bool IsFootprintClearOfObstacles(int originX, int originY, bool isLarge)
        {
            int span = isLarge ? 1 : 0;
            for (int dx = 0; dx <= span; dx++)
            {
                int cx = originX + dx;
                if (cx < 0 || cx >= gridWidth) return false;
                for (int dy = 0; dy <= span; dy++)
                {
                    int cy = originY + dy;
                    if (cy < 0 || cy >= gridHeight) return false;
                    if (IsObstacle(cx, cy)) return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Finds a stack, or a hero, by id.
        /// </summary>
        public VirtualStackState GetStackById(int id)
        {
            foreach (var s in stacks)
            {
                if (s != null && s.id == id) return s;
            }
            foreach (var hero in heroes)
            {
                if (hero.id == id) return hero;
            }
            return null;
        }

        /// <summary>
        /// Whether an army still fights, no matter who commands its stacks. Objects win no battle.
        /// </summary>
        public bool HasLivingStacks(int playerIndex)
        {
            foreach (var s in stacks)
            {
                if (s != null && !s.IsDead && s.homePlayer == playerIndex && !s.IsObject) return true;
            }
            return false;
        }

        /// <summary>
        /// Mirrors CreatureStack.Morale, where only the strongest living enemy Death Stare counts.
        /// Always 0 when the battle does not roll morale.
        /// </summary>
        public int GetMorale(VirtualStackState stack) => !usesMorale || stack.isHero ? 0 : GetMoraleValue(stack);

        /// <summary>
        /// Initiative with the Morale that the stack has where it stands now, which matters in balanced battles only.
        /// </summary>
        private float GetInitiative(VirtualStackState stack)
        {
            if (stack.isBalanced && !stack.isHero) stack.SetSteadyMorale(GetMoraleValue(stack));
            return stack.initiative;
        }

        private int GetMoraleValue(VirtualStackState stack)
        {
            int auraPenalty = 0;
            foreach (var other in stacks)
            {
                if (other != null && !other.IsDead && other.playerIndex != stack.playerIndex)
                {
                    auraPenalty = Mathf.Max(auraPenalty, other.deathStarePenalty);
                }
            }
            GetNeighbourTraits(stack, out CreatureTrait allies, out CreatureTrait enemies);
            return CombatRules.GetMorale(stack.moraleBeforeAura - auraPenalty, stack.traits, allies, enemies);
        }

        /// <summary>
        /// Mirrors CreatureStack.GetNeighbourTraits, but only reports stacks that carry an aura.
        /// </summary>
        private void GetNeighbourTraits(VirtualStackState stack, out CreatureTrait allies, out CreatureTrait enemies)
        {
            allies = CreatureTrait.None;
            enemies = CreatureTrait.None;
            if (!Scratch.traitsInBattle.Has(CreatureTrait.AnyAura)) return;

            foreach (var other in stacks)
            {
                if (!other.traits.Has(CreatureTrait.AnyAura) || other == stack || other.IsDead) continue;
                if (!AreAdjacent(stack.gridPosition, stack.isLarge, other.gridPosition, other.isLarge)) continue;
                if (other.playerIndex == stack.playerIndex) allies |= other.traits;
                else enemies |= other.traits;
            }
        }

        private Combatant GetCombatant(VirtualStackState stack)
        {
            GetNeighbourTraits(stack, out CreatureTrait allies, out CreatureTrait enemies);
            return new Combatant(stack.traits, stack.abilities, allies, enemies, stack.isRanged, stack.attack, stack.defense,
                stack.hasMoved, stack.tilesWalked, stack.count, stack.maxHealth, stack.armourBurn, stack.frostbite, stack.deflection.amount, stack.isBalanced ? stack.luck : 0);
        }

        /// <summary>
        /// Attacks on Incorporeal stacks miss half the time, so on average they deal half damage.
        /// </summary>
        private static int GetExpectedDamage(int damage, CreatureTrait attacker, VirtualStackState target)
        {
            damage = GetHarm(target, damage);
            return CombatRules.CanMiss(attacker, target.traits) ? Mathf.Max(1, damage / 2) : damage;
        }

        /// <summary>
        /// Expected extra ATB a stack must gain before it really acts. Each Bad Morale roll (10% per point)
        /// throws it back by 50 ATB, and it can fail repeatedly.
        /// </summary>
        private float GetExpectedBadMoraleDelay(VirtualStackState stack)
        {
            int morale = stack.isDiving ? 0 : GetMorale(stack);
            if (morale >= 0) return 0f;
            float skipChance = -morale * 0.1f;
            return 50f * skipChance / (1f - skipChance);
        }

        /// <summary>
        /// Ends a normal action: burning ground, thunderclouds and Decay hurt the stack, and ATB returns to 0, or to its
        /// expected value when Good Morale (50 ATB) may roll.
        /// </summary>
        public void EndAction(VirtualStackState stack)
        {
            stack.TickFrenzy();
            if (fire != null && !stack.isHero) Burn(stack, fire.GetFlame(stack.gridPosition, stack.isLarge));
            if (clouds != null && !stack.isHero && !stack.IsDead) Damage(stack, GetCloudDamage(stack, stack.gridPosition), isHit: false);
            SufferDecay(stack);
            float goodMoraleChance = stack.isGoodMoraleTurn ? 0f : Mathf.Clamp01(GetMorale(stack) * 0.1f);
            stack.atb = 50f * goodMoraleChance;
            stack.isGoodMoraleTurn = false;
            stack.hasJustWaited = false;
        }

        /// <summary>
        /// Mirrors TurnManager's Wait: ATB 50, no morale roll. Only a Firewall and Decay hurt a stack that waits.
        /// </summary>
        public void EndWait(VirtualStackState stack)
        {
            if (fire != null && !stack.isHero) Burn(stack, fire.GetFlame(stack.gridPosition, stack.isLarge, onlyWalls: true));
            SufferDecay(stack);
            stack.atb = 50f;
            stack.hasJustWaited = true;
        }

        /// <summary>
        /// Advances the ATB timeline to the next acting stack or hero and starts its turn, using the same
        /// selection and tie-break rules as TurnManager.AdvanceTimeToNextTurn. Blind stacks and those killed by a
        /// Searing Aura lose their turn, while hives, diving stacks and those in Frenzy act on their own. Returns null if that
        /// ends the battle.
        /// </summary>
        public VirtualStackState AdvanceToNextTurn()
        {
            while (true)
            {
                if (Scratch.abilitiesInBattle.Has(CombatAbility.EntanglingRoots))
                {
                    foreach (var s in stacks)
                    {
                        if (s.entanglers != 0UL) s.entanglers = GetHolders(s);
                    }
                }
                float minTicks = float.MaxValue;
                VirtualStackState next = null;

                // Heroes are registered before the stacks in a real battle, so they win complete ties
                foreach (var hero in heroes) ConsiderNextTurn(hero, ref next, ref minTicks);
                foreach (var s in stacks) ConsiderNextTurn(s, ref next, ref minTicks);
                if (next == null) return null;

                fire?.Advance(minTicks);
                clouds?.Advance(minTicks);
                foreach (var hero in heroes) hero.atb += hero.initiative * minTicks;
                foreach (var s in stacks)
                {
                    if (s != null && !s.IsDead) s.atb += s.initiative * minTicks;
                }
                PassTime(minTicks);
                bool isBlind = next.blindTurns > 0f;
                if (!next.isHero) SufferTurnStart(next);
                if (next.IsDead)
                {
                    if (!HasLivingStacks(next.homePlayer)) return null;
                    continue;
                }
                next.atb = 100f;
                next.BeginTurn();
                if (isBlind)
                {
                    next.isGoodMoraleTurn = false;
                    next.atb = 0f;
                    continue;
                }
                if (next.hasPendingManaRaid) RaidEnemyMana(next);
                if (!next.IsOffBoard && !next.IsFrenzied && !next.IsHive) return next;

                if (next.IsHive) SendSwarm(next);
                else if (next.isDiving) ResolveDive(next);
                else if (!next.IsOffBoard) AttackInFrenzy(next); // Nobody knows where an unseen stack would strike
                EndAction(next);
                if (!HasLivingStacks(1) || !HasLivingStacks(2)) return null;
            }
        }

        /// <summary>
        /// Regeneration (the ability, then the spell), poison and Searing Auras, in the order TurnManager applies them.
        /// </summary>
        private void SufferTurnStart(VirtualStackState stack)
        {
            if (stack.abilities.Has(CombatAbility.Regeneration))
            {
                const int expectedHealing = (CombatRules.MinRegeneration + CombatRules.MaxRegeneration) / 2;
                stack.currentHealth = Mathf.Min(stack.maxHealth, stack.currentHealth + expectedHealing);
            }
            if (stack.regeneration.turns > 0)
            {
                stack.Heal(CombatRules.GetRegeneratedHealth(stack.maxHealth, stack.regeneration.amount));
                stack.regeneration.Tick();
            }
            if (stack.poisonTurns > 0)
            {
                stack.poisonTurns--;
                Damage(stack, stack.poisonDamage, isHit: false);
            }
            if (Scratch.traitsInBattle.Has(CreatureTrait.SearingAura)) SufferSearingAuras(stack);
        }

        /// <summary>
        /// Damages a stack and returns the health it really lost. Its death makes Enraged allies stronger.
        /// </summary>
        /// <param name="killer">Stack that answers for the kills, if any. Mirrors CreatureStack.CountFrags.</param>
        /// <param name="isHit">An attack or a damaging spell, which ends sleep and Blindness.</param>
        public int Damage(VirtualStackState stack, int damage, VirtualStackState killer = null, bool isHit = true)
        {
            if (stack.IsDead) return 0;
            if (!isHit) damage = GetHarm(stack, damage);
            int healthBefore = stack.TotalHealth + stack.bonusHealth;
            int countBefore = stack.count;
            stack.TakeDamage(damage, isHit);
            if (killer != null && killer.playerIndex != stack.playerIndex && !stack.isSummoned) killer.frags += (countBefore - stack.count) * stack.tier;
            if (!stack.IsDead) return healthBefore - stack.TotalHealth - stack.bonusHealth;

            if (stack.blastDamage > 0) ExplodeCrystal(stack);
            if (!stack.isSummoned && Scratch.abilitiesInBattle.Has(CombatAbility.Enraged))
            {
                foreach (var ally in stacks)
                {
                    if (ally.IsDead || ally.playerIndex != stack.playerIndex || !ally.abilities.Has(CombatAbility.Enraged)) continue;
                    // By real Power, not by what the AI thinks they are worth
                    ally.attack += CombatRules.GetEnragedBonus((float)stack.startingCount * stack.creatureType.AIValue, (float)ally.startingCount * ally.creatureType.AIValue);
                }
            }
            return healthBefore;
        }

        /// <summary>
        /// Fire damage from every living enemy Searing Aura that touches the stack. Each aura answers for its own kills.
        /// </summary>
        private void SufferSearingAuras(VirtualStackState stack)
        {
            GetNeighbourTraits(stack, out CreatureTrait allies, out CreatureTrait enemies);
            if (!enemies.Has(CreatureTrait.SearingAura)) return;
            foreach (var other in stacks)
            {
                if (!other.traits.Has(CreatureTrait.SearingAura) || other.IsDead || other.playerIndex == stack.playerIndex) continue;
                if (!AreAdjacent(stack.gridPosition, stack.isLarge, other.gridPosition, other.isLarge)) continue;
                Damage(stack, CombatRules.GetSearingDamage(other.count, stack.traits, allies, enemies, stack.fireMark), other, isHit: false);
            }
        }

        /// <summary>
        /// Which living enemy treants still touch a stack their roots hold, one bit per index in `stacks`.
        /// </summary>
        private ulong GetHolders(VirtualStackState stack, VirtualStackState ignored = null)
        {
            ulong holders = 0UL;
            for (int i = 0; i < stacks.Count; i++)
            {
                VirtualStackState treant = stacks[i];
                if ((stack.entanglers & (1UL << i)) == 0UL || treant.IsDead || treant == ignored || treant.playerIndex == stack.playerIndex) continue;
                if (AreAdjacent(stack.gridPosition, stack.isLarge, treant.gridPosition, treant.isLarge)) holders |= 1UL << i;
            }
            return holders;
        }

        /// <summary>
        /// Whether a treant's roots hold an enemy, which anchors the treant itself too.
        /// </summary>
        private bool IsHoldingSomebody(VirtualStackState treant)
        {
            if (!treant.abilities.Has(CombatAbility.EntanglingRoots)) return false;
            ulong self = 1UL << stacks.IndexOf(treant);
            foreach (var stack in stacks)
            {
                if ((stack.entanglers & self) != 0UL && !stack.IsDead && stack.playerIndex != treant.playerIndex && AreAdjacent(stack.gridPosition, stack.isLarge, treant.gridPosition, treant.isLarge)) return true;
            }
            return false;
        }

        /// <summary>
        /// Mirrors TurnManager.RaidEnemyMana.
        /// </summary>
        private void RaidEnemyMana(VirtualStackState stack)
        {
            stack.hasPendingManaRaid = false;
            VirtualStackState victim = null;
            VirtualStackState ownHero = null;
            foreach (var hero in heroes)
            {
                if (hero.playerIndex == stack.playerIndex) ownHero = hero;
                else victim = hero;
            }
            if (victim == null) return;

            int amount = Mathf.Min(CombatRules.GetManaRaid(stack.count), victim.currentMana);
            victim.currentMana -= amount;
            if (ownHero != null && stack.traits.Has(CreatureTrait.ManaStealer))
            {
                ownHero.currentMana = Mathf.Max(ownHero.currentMana, Mathf.Min(ownHero.maxMana, ownHero.currentMana + amount));
            }
        }

        /// <summary>
        /// Mirrors Spell.GetManaCost: a hero pays less while its army has a living Energy Channel stack.
        /// </summary>
        public int GetManaCost(VirtualStackState caster, VirtualSpell spell)
        {
            if (!caster.isHero || !Scratch.traitsInBattle.Has(CreatureTrait.EnergyChannel)) return spell.manaCost;
            foreach (var s in stacks)
            {
                if (!s.IsDead && s.playerIndex == caster.playerIndex && s.traits.Has(CreatureTrait.EnergyChannel))
                {
                    return CombatRules.GetHeroSpellCost(spell.manaCost, true);
                }
            }
            return spell.manaCost;
        }

        private void ConsiderNextTurn(VirtualStackState candidate, ref VirtualStackState next, ref float minTicks)
        {
            if (candidate == null || candidate.IsDead || !candidate.TakesTurns) return;
            float ticksNeeded = Mathf.Max(0f, 100f + GetExpectedBadMoraleDelay(candidate) - candidate.atb) / GetInitiative(candidate);

            if (ticksNeeded < minTicks)
            {
                minTicks = ticksNeeded;
                next = candidate;
            }
            else if (next != null && Mathf.Approximately(ticksNeeded, minTicks))
            {
                if (candidate.initiative > next.initiative ||
                    (candidate.initiative == next.initiative && candidate.playerIndex < next.playerIndex))
                {
                    next = candidate;
                }
            }
        }

        /// <summary>
        /// Walking distance from every cell to the nearest tile the mover could strike the target from, ignoring
        /// other stacks (int.MaxValue = unreachable). It depends only on obstacles, the target's tile and both
        /// footprints, so each map is built once per search and then reused.
        /// </summary>
        public int[] GetDistanceMap(VirtualStackState mover, VirtualStackState target)
        {
            int key = ToCell(target.gridPosition) * 8 + (target.isLarge ? 4 : 0) + (mover.isLarge ? 2 : 0) + (mover.isFlying ? 1 : 0);
            return Scratch.distanceMaps[key] ??= BuildDistanceMap(mover.isLarge, mover.isFlying, target.gridPosition, target.isLarge);
        }

        private int[] BuildDistanceMap(bool isMoverLarge, bool isMoverFlying, Vector2Int targetOrigin, bool isTargetLarge)
        {
            int cells = gridWidth * gridHeight;
            int[] map = new int[cells];
            int[] queue = Scratch.queue;
            int moverSpan = isMoverLarge ? 1 : 0;
            int targetSpan = isTargetLarge ? 1 : 0;
            int tail = 0;

            for (int cell = 0; cell < cells; cell++)
            {
                Vector2Int origin = ToPosition(cell);
                bool overlapsTarget =
                    origin.x <= targetOrigin.x + targetSpan && origin.x + moverSpan >= targetOrigin.x &&
                    origin.y <= targetOrigin.y + targetSpan && origin.y + moverSpan >= targetOrigin.y;

                if (!overlapsTarget && AreAdjacent(origin, isMoverLarge, targetOrigin, isTargetLarge) &&
                    IsFootprintClearOfObstacles(origin.x, origin.y, isMoverLarge))
                {
                    map[cell] = 0;
                    queue[tail++] = cell;
                }
                else
                {
                    map[cell] = int.MaxValue;
                }
            }

            if (isMoverFlying)
            {
                // Flyers pass over obstacles: Manhattan distance to the closest landing tile
                int landingTiles = tail;
                for (int cell = 0; cell < cells; cell++)
                {
                    Vector2Int origin = ToPosition(cell);
                    if (map[cell] == 0 || !IsFootprintClearOfObstacles(origin.x, origin.y, isMoverLarge)) continue;
                    for (int i = 0; i < landingTiles; i++)
                    {
                        Vector2Int landing = ToPosition(queue[i]);
                        map[cell] = Mathf.Min(map[cell], Mathf.Abs(origin.x - landing.x) + Mathf.Abs(origin.y - landing.y));
                    }
                }
                return map;
            }

            // Ground movers: reverse 4-way flood fill around obstacles
            for (int head = 0; head < tail; head++)
            {
                int cell = queue[head];
                for (int side = 0; side < 4; side++)
                {
                    int x = cell % gridWidth + (side == 0 ? -1 : side == 3 ? 1 : 0);
                    int y = cell / gridWidth + (side == 1 ? -1 : side == 2 ? 1 : 0);
                    if (!IsFootprintClearOfObstacles(x, y, isMoverLarge)) continue;
                    int next = x + y * gridWidth;
                    if (map[next] != int.MaxValue) continue;
                    map[next] = map[cell] + 1;
                    queue[tail++] = next;
                }
            }
            return map;
        }

        /// <summary>
        /// Heuristic evaluation function for the state:
        /// Normalized around 100 (AIPower / EnemyPower * 100) + Proportional KillShot & Shooter Block Bonuses.
        /// </summary>
        public float Evaluate(int aiPlayerIndex, MinimaxSettings settings = null)
        {
            float aiPower = 0f;
            float enemyPower = 0f;
            float lostAiPower = 0f;

            float killShotWeight = settings != null ? settings.weightKillShot : 25f; // % bonus of killed stack power
            float shotWeight = settings != null ? settings.weightShots : 0f;
            float tempoWeight = settings != null ? settings.weightTempo : 0f;
            float aiMana = 0f;
            float enemyMana = 0f;
            float aiHealth = 0f;
            float enemyHealth = 0f;

            foreach (var s in stacks)
            {
                if (s == null) continue;

                if (s.IsDead)
                {
                    // Proportional KillShot bonus: percentage of the destroyed stack's power, for either side
                    float destroyedPower = (float)s.initialCount * s.aiValuePerUnit * (killShotWeight * 0.01f);
                    if (s.homePlayer != aiPlayerIndex)
                    {
                        aiPower += destroyedPower;
                    }
                    else
                    {
                        lostAiPower += destroyedPower;
                    }
                    continue;
                }

                float power = s.Power;
                if ((s.hasteTurns | s.slowTurns | s.woundTurns | s.dashTurns) != 0) power *= 1f + tempoWeight * GetTempoGain(s);
                power = AdjustPower(s, power, tempoWeight);
                if (s.isDiving) aiPower += s.playerIndex == aiPlayerIndex ? GetPendingDiveValue(s) : -GetPendingDiveValue(s);
                if (s.sleepDelay > 0f) power *= 1f - tempoWeight * Mathf.Min(1f, s.sleepDelay / 200f);
                if (s.poisonTurns > 0)
                {
                    // Health the poison will still take
                    float poisonLoss = (float)s.poisonDamage * s.poisonTurns / Mathf.Max(1, s.maxHealth) * s.aiValuePerUnit;
                    power = Mathf.Max(0.1f * power, power - poisonLoss);
                }
                if (s.homePlayer == aiPlayerIndex) aiMana += s.currentMana * s.powerPerMana;
                else enemyMana += s.currentMana * s.powerPerMana;

                if (s.CanShoot && !IsShooterBlocked(s))
                {
                    float shots = shotWeight * GetShotValue(s);
                    if (s.playerIndex == aiPlayerIndex) aiPower += shots;
                    else enemyPower += shots;
                }

                if (s.IsObject)
                {
                    if (s.homePlayer == aiPlayerIndex) aiPower += power;
                    else enemyPower += power;
                    continue;
                }
                if (s.homePlayer == aiPlayerIndex)
                {
                    aiPower += power;
                    aiHealth += s.TotalHealth;

                    // Forward Progress Tie-Breaker Bonus: Small reward for advancing closer to enemy army
                    float minDistToEnemy = float.MaxValue;
                    foreach (var enemy in stacks)
                    {
                        if (enemy != null && !enemy.IsDead && enemy.homePlayer != aiPlayerIndex && !enemy.IsObject)
                        {
                            float d = Vector2Int.Distance(s.gridPosition, enemy.gridPosition);
                            if (d < minDistToEnemy) minDistToEnemy = d;
                        }
                    }
                    if (minDistToEnemy < float.MaxValue)
                    {
                        aiPower += Mathf.Max(0f, 15f - minDistToEnemy) * 2f;
                    }
                }
                else
                {
                    enemyPower += power;
                    enemyHealth += s.TotalHealth;
                }
            }
            if (mines != null && mines.Count > 0)
            {
                float enemyTraps = GetTrapValue(3 - aiPlayerIndex, aiPower, aiHealth);
                aiPower += GetTrapValue(aiPlayerIndex, enemyPower, enemyHealth);
                enemyPower += enemyTraps;
            }
            if (enemyHealth <= 0f) enemyPower = 0f; // Whatever objects are left, the battle is won

            // Own losses and unspent mana only matter while the battle is undecided; a win must stay the best outcome
            if (enemyPower > 0f)
            {
                foreach (var hero in heroes)
                {
                    // Mana is worth more to a hero whose spells an ally makes stronger
                    int channel = GetStrongestChannel(hero.playerIndex);
                    float mana = hero.currentMana * hero.powerPerMana * (1f + Mathf.Min(1f, (float)channel / Mathf.Max(1, hero.heroSpellPower)));
                    if (hero.playerIndex == aiPlayerIndex) aiMana += mana;
                    else enemyMana += mana;
                }
                aiPower += aiMana;
                enemyPower += lostAiPower + enemyMana;
            }

            // 100-based Power Ratio Normalization (100 = equal power, 150 = 50% AI advantage, 75 = 25% AI disadvantage)
            float ratioScore = (aiPower / Mathf.Max(1f, enemyPower)) * 100f;
            return ratioScore;
        }

        /// <summary>
        /// Share of extra (or lost) turns a stack gets from Haste, Dash, Slow and wounds, fading out over their last turns.
        /// </summary>
        private static float GetTempoGain(VirtualStackState stack)
        {
            const float fullValueTurns = 3f;
            float change = stack.hasteBonus * Mathf.Min(1f, stack.hasteTurns / fullValueTurns) +
                           0.5f * stack.dashBonus * stack.dashTurns / CombatRules.DashTurns - // Its turns take half the time
                           stack.slowPenalty * Mathf.Min(1f, stack.slowTurns / fullValueTurns) -
                           stack.woundPenalty * Mathf.Min(1f, stack.woundTurns / fullValueTurns);
            return change / Mathf.Max(1f, stack.initiativeBeforeEffects);
        }

        /// <summary>
        /// Power that a shooter's best shot takes from the enemy per round of 10 initiative, as if nobody blocked it. This is what
        /// blocking it saves. The last few shots of a quiver count for less.
        /// </summary>
        public float GetShotValue(VirtualStackState shooter)
        {
            const float fullValueShots = 3f;
            if (!shooter.CanShoot || shooter.IsOffBoard) return 0f;
            return GetBestShot(shooter) * shooter.initiative * 0.1f * Mathf.Min(1f, shooter.currentAmmo / fullValueShots);
        }

        private float GetBestShot(VirtualStackState shooter)
        {
            float best = 0f;
            foreach (var target in stacks)
            {
                if (target.IsDead || target.IsObject || target.playerIndex == shooter.playerIndex || target.IsHiddenFrom(shooter.playerIndex)) continue;
                best = Mathf.Max(best, GetDamageValue(target, CalculateRangedDamage(shooter, target)));
            }
            return best;
        }

        /// <summary>
        /// Power the shooters and the hero of a side can remove per round of 10 initiative, without anybody moving.
        /// </summary>
        public float GetFirePower(int playerIndex)
        {
            float total = 0f;
            foreach (var shooter in stacks)
            {
                if (shooter.IsDead || shooter.IsOffBoard || shooter.playerIndex != playerIndex) continue;
                if (!shooter.CanShoot || IsShooterBlocked(shooter)) continue;
                total += GetBestShot(shooter) * shooter.initiative * 0.1f;
            }
            foreach (var hero in heroes)
            {
                if (hero.playerIndex != playerIndex) continue;
                float best = 0f;
                foreach (var target in stacks)
                {
                    if (target.IsDead || target.IsObject || target.playerIndex == playerIndex || target.IsHiddenFrom(playerIndex)) continue;
                    best = Mathf.Max(best, GetDamageValue(target, CalculateHeroStrikeDamage(hero, target)));
                }
                total += best * hero.initiative * 0.1f;
            }
            return total;
        }

        private static float GetDamageValue(VirtualStackState target, int damage)
        {
            return (float)Mathf.Min(target.GetUnabsorbed(damage), target.TotalHealth) / Mathf.Max(1, target.maxHealth) * target.aiValuePerUnit;
        }

        /// <summary>
        /// 8-way adjacency between two footprints, each identified by its origin tile and size.
        /// </summary>
        public static bool AreAdjacent(Vector2Int originA, bool isLargeA, Vector2Int originB, bool isLargeB)
        {
            return CombatRules.GetFootprintDistance(originA, isLargeA, originB, isLargeB) <= 1;
        }

        public bool IsShooterBlocked(VirtualStackState shooter, VirtualStackState ignored = null)
        {
            foreach (var other in stacks)
            {
                if (other == null || other == ignored || other.IsDead || other.IsObject || other.invisibleTurns > 0 || other.playerIndex == shooter.playerIndex) continue;
                if (AreAdjacent(shooter.gridPosition, shooter.isLarge, other.gridPosition, other.isLarge)) return true;
            }
            return false;
        }

        /// <summary>
        /// Records which stack stands on each cell. Must be refreshed after any stack moved, before scanning reach.
        /// </summary>
        private void RefreshOccupants()
        {
            int[] occupants = Scratch.occupants;
            bool[] obstacleCells = Scratch.obstacles;
            for (int cell = 0; cell < occupants.Length; cell++)
            {
                occupants[cell] = obstacleCells[cell] ? -1 : 0;
            }

            for (int i = 0; i < stacks.Count; i++)
            {
                VirtualStackState stack = stacks[i];
                if (stack.IsDead || stack.IsOffBoard) continue;
                int span = stack.isLarge ? 1 : 0;
                for (int dx = 0; dx <= span; dx++)
                {
                    for (int dy = 0; dy <= span; dy++)
                    {
                        int x = stack.gridPosition.x + dx;
                        int y = stack.gridPosition.y + dy;
                        if (x < gridWidth && y < gridHeight) occupants[x + y * gridWidth] = i + 1;
                    }
                }
            }
        }

        /// <summary>
        /// Finds every tile the stack can end on this turn. `ignored` is treated as not on the board.
        /// </summary>
        private void ScanReach(VirtualStackState stack, VirtualStackState ignored, ReachMap reach)
        {
            int speed = stack.entanglers != 0UL && GetHolders(stack, ignored) != 0UL ? 0 : stack.speed;
            int[] steps = reach.steps;
            int[] from = reach.from;
            for (int cell = 0; cell < steps.Length; cell++) steps[cell] = -1;

            int self = stacks.IndexOf(stack) + 1;
            int other = ignored != null ? stacks.IndexOf(ignored) + 1 : self;
            int startX = stack.gridPosition.x;
            int startY = stack.gridPosition.y;
            int start = startX + startY * gridWidth;
            int[] tiles = reach.tiles;
            int count = 0;
            steps[start] = 0;
            from[start] = -1;

            if (stack.isFlying)
            {
                for (int x = Mathf.Max(0, startX - speed); x <= Mathf.Min(gridWidth - 1, startX + speed); x++)
                {
                    int range = speed - Mathf.Abs(x - startX);
                    for (int y = Mathf.Max(0, startY - range); y <= Mathf.Min(gridHeight - 1, startY + range); y++)
                    {
                        int cell = x + y * gridWidth;
                        if (cell == start || !IsFree(x, y, stack.isLarge, self, other)) continue;
                        steps[cell] = Mathf.Abs(x - startX) + Mathf.Abs(y - startY);
                        from[cell] = start;
                        tiles[count++] = cell;
                    }
                }
                reach.count = count;
                return;
            }

            // Breadth-first over the 4 cardinal directions, in the same order as GridManager.GetNeighbours.
            // `head` starts at -1 to expand the stack's own tile, which is not part of the list.
            for (int head = -1; head < count; head++)
            {
                int cell = head < 0 ? start : tiles[head];
                int nextCost = steps[cell] + 1;
                if (nextCost > speed) break;

                for (int side = 0; side < 4; side++)
                {
                    int x = cell % gridWidth + (side == 0 ? -1 : side == 3 ? 1 : 0);
                    int y = cell / gridWidth + (side == 1 ? -1 : side == 2 ? 1 : 0);
                    if (!IsFree(x, y, stack.isLarge, self, other)) continue;
                    int next = x + y * gridWidth;
                    if (steps[next] >= 0) continue;
                    steps[next] = nextCost;
                    from[next] = cell;
                    tiles[count++] = next;
                }
            }
            reach.count = count;
        }

        private bool IsFree(int x, int y, bool isLarge, int self, int ignored)
        {
            int span = isLarge ? 1 : 0;
            if (x < 0 || y < 0 || x + span >= gridWidth || y + span >= gridHeight) return false;

            int cell = x + y * gridWidth;
            if (!IsCellFree(cell, self, ignored)) return false;
            return !isLarge || (IsCellFree(cell + 1, self, ignored) &&
                                IsCellFree(cell + gridWidth, self, ignored) &&
                                IsCellFree(cell + gridWidth + 1, self, ignored));
        }

        private bool IsCellFree(int cell, int self, int ignored)
        {
            int occupant = _scratch.occupants[cell];
            return occupant == 0 || occupant == self || occupant == ignored;
        }

        /// <summary>
        /// Tiles the acting stack can end on this turn. The result is reused by the next call.
        /// </summary>
        public ReachMap GetActiveReach(VirtualStackState active)
        {
            RefreshOccupants();
            ScanReach(active, null, Scratch.activeReach);
            return Scratch.activeReach;
        }

        /// <summary>
        /// Expected damage the mover would face from every enemy's next turn, per cell it can end on (`moverReach`
        /// from GetActiveReach, plus its own tile; other cells are meaningless). Uses real movement (speed,
        /// obstacles, flying, 2x2 footprints) for melee, and range, ammo and blocking for shooters.
        /// The result is reused by the next call.
        /// </summary>
        public float[] CalculateThreatMap(VirtualStackState mover, ReachMap moverReach)
        {
            float[] threat = Scratch.threat;
            int ownCell = ToCell(mover.gridPosition);
            threat[ownCell] = 0f;
            for (int i = 0; i < moverReach.count; i++) threat[moverReach.tiles[i]] = 0f;

            ReachMap enemyReach = Scratch.probeReach;
            int reachRight = (mover.isLarge ? 1 : 0) + 1;
            GetNeighbourTraits(mover, out CreatureTrait moverAllies, out CreatureTrait moverEnemies);

            foreach (var enemy in stacks)
            {
                if (enemy.IsDead || enemy.IsObject || enemy.IsOffBoard || enemy.playerIndex == mover.playerIndex || enemy.CountTurnsWithin(enemy.blindTurns) > 0) continue;

                float meleeDamage = CalculateMeleeAttackDamage(enemy, mover, enemy.speed / 2); // A typical charge
                bool canShoot = enemy.CanShoot && !IsShooterBlocked(enemy, mover);
                int shots = GetShotsPerAttack(enemy);
                float pointBlankShot = canShoot ? shots * CalculateShotDamage(enemy, mover, enemy.gridPosition, 0, 0) : 0f;
                float nearShot = canShoot ? shots * CalculateShotDamage(enemy, mover, enemy.gridPosition, 0, CombatRules.FullDamageRange) : 0f;
                float farShot = canShoot ? shots * CalculateShotDamage(enemy, mover, enemy.gridPosition, CombatRules.FullDamageRange + 1, CombatRules.FullDamageRange) : 0f;
                bool isSearing = enemy.traits.Has(CreatureTrait.SearingAura);
                int searingDamage = isSearing ? CombatRules.GetSearingDamage(enemy.count, mover.traits, moverAllies, moverEnemies, mover.fireMark) : 0;
                int reachLeft = (enemy.isLarge ? 1 : 0) + 1;

                ScanReach(enemy, mover, enemyReach);

                for (int i = -1; i < moverReach.count; i++)
                {
                    int cell = i < 0 ? ownCell : moverReach.tiles[i];
                    Vector2Int origin = ToPosition(cell);
                    int footprintDistance = CombatRules.GetFootprintDistance(origin, mover.isLarge, enemy.gridPosition, enemy.isLarge);
                    if (canShoot && footprintDistance > 1)
                    {
                        threat[cell] += footprintDistance <= CombatRules.PreciseShotRange ? pointBlankShot
                            : GetRangedDistance(enemy.gridPosition, origin) <= CombatRules.FullDamageRange ? nearShot : farShot;
                    }
                    else if (IsAnyCellReached(enemyReach.steps, origin.x - reachLeft, origin.x + reachRight, origin.y - reachLeft, origin.y + reachRight))
                    {
                        threat[cell] += meleeDamage;
                    }
                    if (isSearing && footprintDistance <= 1) threat[cell] += searingDamage;
                }
            }

            if (fire != null && !fire.IsEmpty)
            {
                for (int i = -1; i < moverReach.count; i++)
                {
                    int cell = i < 0 ? ownCell : moverReach.tiles[i];
                    threat[cell] += GetFlameDamage(mover, fire.GetFlame(ToPosition(cell), mover.isLarge));
                }
            }
            if (clouds != null && clouds.Count > 0)
            {
                for (int i = -1; i < moverReach.count; i++)
                {
                    int cell = i < 0 ? ownCell : moverReach.tiles[i];
                    threat[cell] += GetCloudDamage(mover, ToPosition(cell));
                }
            }

            if (mover.abilities.Has(CombatAbility.Agility))
            {
                // The Defense gained by walking takes off roughly a tenth of the damage per tile
                for (int i = 0; i < moverReach.count; i++)
                {
                    int cell = moverReach.tiles[i];
                    threat[cell] /= 1f + 0.1f * moverReach.steps[cell];
                }
            }
            return threat;
        }

        private bool IsAnyCellReached(int[] steps, int minX, int maxX, int minY, int maxY)
        {
            minX = Mathf.Max(0, minX);
            minY = Mathf.Max(0, minY);
            maxX = Mathf.Min(gridWidth - 1, maxX);
            maxY = Mathf.Min(gridHeight - 1, maxY);
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    if (steps[x + y * gridWidth] >= 0) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Expected damage of one melee strike with both stacks where they stand now.
        /// </summary>
        public int CalculateMeleeDamage(VirtualStackState attacker, VirtualStackState target, int tilesWalked)
        {
            int raw = attacker.CalculateRawDamage(attacker.abilities.Has(CombatAbility.LifeDrain) ? target.sleepChance : 0f);
            int damage = CombatRules.GetMeleeDamage(raw, GetCombatant(attacker), GetCombatant(target), tilesWalked);
            if (attacker.abilities.Has(CombatAbility.DeadlyStrike))
            {
                int deadly = CombatRules.GetDeadlyStrikeDamage(damage, target.count, target.maxHealth);
                damage = Mathf.RoundToInt(Mathf.Lerp(damage, deadly, CombatRules.DeadlyStrikeChance));
            }
            return GetExpectedDamage(damage, attacker.traits, target);
        }

        /// <summary>
        /// Expected damage of a whole melee attack, with the second strike of Double Attack or Assault.
        /// </summary>
        public int CalculateMeleeAttackDamage(VirtualStackState attacker, VirtualStackState target, int tilesWalked)
        {
            int damage = CalculateMeleeDamage(attacker, target, tilesWalked);
            if (attacker.abilities.Has(CombatAbility.DoubleAttack)) return 2 * damage;
            if (attacker.abilities.Has(CombatAbility.Assault)) return Mathf.RoundToInt(damage * (1f + GetTriggerChance(attacker, target)));
            return damage;
        }

        /// <summary>
        /// Whether the damage of a strike depends on how far the attacker walks first.
        /// </summary>
        public static bool IsChangedByWalking(VirtualStackState attacker, VirtualStackState target)
        {
            return attacker.abilities.Has(CombatAbility.ChangedByWalking) || target.abilities.Has(CombatAbility.ShieldWall);
        }

        private static float GetTriggerChance(VirtualStackState attacker, VirtualStackState target)
        {
            return CombatRules.GetTriggerChance(attacker.TotalHealth, target.TotalHealth);
        }

        /// <summary>
        /// Chance of an effect on whoever is hit, which objects never suffer.
        /// </summary>
        private static float GetHitEffectChance(VirtualStackState attacker, VirtualStackState target)
        {
            return target.IsObject ? 0f : GetTriggerChance(attacker, target);
        }

        private static int GetShotsPerAttack(VirtualStackState shooter)
        {
            return shooter.abilities.Has(CombatAbility.DoubleShot) ? 2 : 1;
        }

        /// <summary>
        /// Expected damage of a ranged attack, with every shot it fires, from the attacker's current tile.
        /// </summary>
        public int CalculateRangedDamage(VirtualStackState attacker, VirtualStackState target)
        {
            return CalculateRangedDamage(attacker, target, attacker.gridPosition);
        }

        /// <summary>
        /// Expected damage of a ranged attack from another tile, with the auras both stacks have now.
        /// </summary>
        public int CalculateRangedDamage(VirtualStackState attacker, VirtualStackState target, Vector2Int tile)
        {
            return GetShotsPerAttack(attacker) * CalculateShotDamage(attacker, target, tile, GetRangedDistance(tile, target.gridPosition),
                CombatRules.GetFootprintDistance(tile, attacker.isLarge, target.gridPosition, target.isLarge));
        }

        public static int GetRangedDistance(Vector2Int a, Vector2Int b)
        {
            return Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y));
        }

        private int CalculateShotDamage(VirtualStackState attacker, VirtualStackState target, Vector2Int tile, int distance, int footprintDistance)
        {
            int rawDamage = CombatRules.ScaleRawDamage(attacker.CalculateRawDamage(), GetShotShare(attacker, tile));
            int damage = CombatRules.GetShotDamage(rawDamage, GetCombatant(attacker), GetCombatant(target), distance, footprintDistance);
            return GetExpectedDamage(damage, attacker.traits, target);
        }

        /// <summary>
        /// Chance that a melee strike from `tile` triggers Fear Attack: 0 when it cannot (no ability, immune or killed target).
        /// </summary>
        public float GetFearChance(VirtualStackState attacker, VirtualStackState target, Vector2Int tile, int tilesWalked)
        {
            if (!attacker.hasFearAttack || target.traits.Has(CreatureTrait.ImmuneToMind | CreatureTrait.Object)) return 0f;

            // Auras count from the tile the strike is made from
            Vector2Int realPosition = attacker.gridPosition;
            attacker.gridPosition = tile;
            bool isKilled = CalculateMeleeDamage(attacker, target, tilesWalked) >= target.TotalHealth + target.bonusHealth;
            attacker.gridPosition = realPosition;
            return isKilled ? 0f : attacker.fearTriggerChance;
        }

        /// <summary>
        /// Resolves a melee attack in the order of CreatureStack.FightInMeleeCoroutine, with every random effect at its
        /// expected value. Only Fear is decided by the caller: a panicking target loses its ATB, flees and does not retaliate.
        /// </summary>
        /// <param name="passed">Stacks hit on the way by a Wheeling Attack, from FindStacksAlongRoute.</param>
        /// <param name="retaliationFactor">Strength of the retaliation, 0 if there cannot be any.</param>
        public void SimulateMeleeAttack(VirtualStackState attacker, VirtualStackState target, bool fearTriggers, int tilesWalked, ulong passed = 0UL, float retaliationFactor = 1f)
        {
            if (attacker == null || target == null || attacker.IsDead || target.IsDead) return;

            bool canRetaliate = retaliationFactor > 0f && target.CanRetaliateAgainst(attacker) && !CombatRules.PreventsRetaliation(attacker.abilities, tilesWalked);
            attacker.invisibleTurns = 0;
            if (passed != 0UL)
            {
                MarkPassedStacks(passed);
                MeasureSideHits(attacker, true, tilesWalked, 0, attacker.CalculateRawDamage());
                LandSideHits(attacker, true, 1f);
                if (attacker.IsDead) return;
            }
            float retaliationChance = canRetaliate ? 1f - target.sleepChance : 0f;
            if (attacker.abilities.Has(CombatAbility.BearRoar)) retaliationChance *= RoarAtEnemies(attacker, target);

            int countBefore = target.count;
            retaliationChance *= Strike(attacker, target, tilesWalked, 1f);
            if (attacker.abilities.Has(CombatAbility.Cleave) && target.count < countBefore && !attacker.IsDead && !target.IsDead)
            {
                Strike(attacker, target, tilesWalked, 1f);
            }
            if (target.IsDead) return;
            CallHelpers(attacker, target);
            SplashAcid(target, attacker);
            if (target.IsDead) return;

            if (fearTriggers)
            {
                target.LoseATB(1f);
                if (CanBeMoved(target))
                {
                    Vector2Int refuge = FindFearFleeTile(target, attacker);
                    Walk(target, refuge, Scratch.probeReach.steps[ToCell(refuge)]);
                }
            }
            else if (retaliationChance > 0f && !attacker.IsDead)
            {
                Retaliate(target, attacker, retaliationChance, retaliationFactor);
            }

            if (attacker.IsDead || !attacker.abilities.Has(CombatAbility.DoubleAttack | CombatAbility.Assault)) return;
            if (!AreAdjacent(attacker.gridPosition, attacker.isLarge, target.gridPosition, target.isLarge)) return;
            Strike(attacker, target, tilesWalked, attacker.abilities.Has(CombatAbility.DoubleAttack) ? 1f : GetTriggerChance(attacker, target));
        }

        /// <summary>
        /// Lands one strike that happens with the given likelihood. Returns the chance that the target can still strike back.
        /// </summary>
        private float Strike(VirtualStackState attacker, VirtualStackState target, int tilesWalked, float likelihood)
        {
            float hitChance = likelihood * GetHitChance(attacker, target);
            float trigger = GetHitEffectChance(attacker, target);
            int damage = CalculateMeleeDamage(attacker, target, tilesWalked);
            if (likelihood < 1f) damage = Mathf.RoundToInt(damage * likelihood);

            bool hasArea = CombatRules.HasArea(attacker.abilities, attacker.traits, true);
            if (hasArea)
            {
                FindSideHits(attacker, target, true, tilesWalked);
                MeasureSideHits(attacker, true, tilesWalked, 0, attacker.CalculateRawDamage());
            }
            if (fire != null && attacker.abilities.Has(CombatAbility.LiquidFlame))
            {
                fire.Ignite(target.gridPosition, target.isLarge, CombatRules.GetGroundFireDamage(attacker.count), CombatRules.GetGroundFireTicks(GetInitiative(attacker)));
            }

            float calmChance = 1f;
            int dealt = Damage(target, damage, attacker);
            if (dealt > 0)
            {
                if (attacker.HasHitEffects)
                {
                    ApplyLastingEffects(attacker, target, dealt, hitChance, trigger);
                    if (attacker.abilities.Has(CombatAbility.ManaDrain)) DrainMana(attacker, target, hitChance);
                    if (attacker.abilities.Has(CombatAbility.EntanglingRoots)) Entangle(attacker, target, hitChance);
                    if (!target.IsDead && !target.IsObject) calmChance = ApplyMeleeControl(attacker, target, hitChance, trigger, tilesWalked) * CastAttackSpells(attacker, target, hitChance, trigger, isMelee: true);
                }
                SufferFireShield(attacker, target, dealt);
                SufferBlades(attacker, target, dealt);
            }
            if (hasArea) LandSideHits(attacker, true, likelihood);
            return calmChance;
        }

        private void SufferFireShield(VirtualStackState attacker, VirtualStackState target, int dealt)
        {
            if (!target.abilities.Has(CombatAbility.FireShield | CombatAbility.MagmaShield)) return;
            GetNeighbourTraits(attacker, out CreatureTrait allies, out CreatureTrait enemies);
            dealt = GetRealDamage(attacker, target, dealt);
            Damage(attacker, CombatRules.GetFireShieldDamage(dealt, target.abilities, attacker.traits, allies, enemies, attacker.fireMark), target, isHit: false);
        }

        /// <summary>
        /// Lets the shared rules mark, in the scratch list, everyone an attack hits besides its target.
        /// </summary>
        private void FindSideHits(VirtualStackState attacker, VirtualStackState target, bool isMelee, int tilesWalked)
        {
            AreaStack[] areaStacks = Scratch.areaStacks;
            int attackerIndex = -1;
            int targetIndex = -1;
            for (int i = 0; i < stacks.Count; i++)
            {
                VirtualStackState stack = stacks[i];
                if (stack == attacker) attackerIndex = i;
                if (stack == target) targetIndex = i;
                areaStacks[i].position = stack.gridPosition;
                areaStacks[i].isLarge = stack.isLarge;
                areaStacks[i].isAlive = !stack.IsDead && !stack.IsOffBoard;
                areaStacks[i].isFriendly = !attacker.IsHostileTo(stack);
                areaStacks[i].traits = stack.traits;
            }

            AttackArea area = new AttackArea
            {
                traits = attacker.traits,
                abilities = attacker.abilities,
                isMelee = isMelee,
                attacker = attacker.gridPosition,
                isAttackerLarge = attacker.isLarge,
                target = target.gridPosition,
                isTargetLarge = target.isLarge,
                tilesWalked = tilesWalked,
                luck = attacker.luck,
                flamewaveChance = attacker.abilities.Has(CombatAbility.Flamewave) ? GetTriggerChance(attacker, target) : 0f,
                breathSide = AttackArea.AnySide
            };
            CombatRules.FindVictims(area, areaStacks, stacks.Count, attackerIndex, targetIndex);
        }

        private void MarkPassedStacks(ulong passed)
        {
            AreaStack[] areaStacks = Scratch.areaStacks;
            for (int i = 0; i < stacks.Count; i++)
            {
                areaStacks[i].share = (passed & (1UL << i)) != 0UL ? CombatRules.WheelingShare : 0f;
                areaStacks[i].chance = 1f;
            }
        }

        /// <summary>
        /// Expected damage for everyone marked in the scratch list, provided the attack takes place at all.
        /// </summary>
        private void MeasureSideHits(VirtualStackState attacker, bool isMelee, int tilesWalked, int distance, int rawDamage)
        {
            AreaStack[] areaStacks = Scratch.areaStacks;
            Combatant striker = GetCombatant(attacker);
            float shotShare = GetShotShare(attacker, attacker.gridPosition);
            for (int i = 0; i < stacks.Count; i++)
            {
                VirtualStackState victim = stacks[i];
                Scratch.blastDamage[i] = 0;
                if (areaStacks[i].share <= 0f) continue;
                int raw = CombatRules.GetPartialDamage(rawDamage, areaStacks[i].share);
                int damage = isMelee
                    ? CombatRules.GetMeleeDamage(raw, striker, GetCombatant(victim), tilesWalked)
                    : CombatRules.GetShotDamage(CombatRules.ScaleRawDamage(raw, shotShare), striker, GetCombatant(victim), distance,
                        CombatRules.GetFootprintDistance(attacker.gridPosition, attacker.isLarge, victim.gridPosition, victim.isLarge));
                damage = GetExpectedDamage(damage, attacker.traits, victim);
                Scratch.blastDamage[i] = areaStacks[i].chance < 1f ? Mathf.RoundToInt(damage * areaStacks[i].chance) : damage;
            }
        }

        private void LandSideHits(VirtualStackState attacker, bool isMelee, float likelihood)
        {
            for (int i = 0; i < stacks.Count; i++)
            {
                int damage = Scratch.blastDamage[i];
                if (damage == 0) continue;
                VirtualStackState victim = stacks[i];
                float hitChance = likelihood * Scratch.areaStacks[i].chance * GetHitChance(attacker, victim);
                float trigger = GetHitEffectChance(attacker, victim);
                int dealt = Damage(victim, likelihood < 1f ? Mathf.RoundToInt(damage * likelihood) : damage, attacker);
                if (dealt == 0) continue;
                ApplyLastingEffects(attacker, victim, dealt, hitChance, trigger);
                if (!isMelee) continue;
                SufferFireShield(attacker, victim, dealt);
                SufferBlades(attacker, victim, dealt);
            }
        }

        /// <summary>
        /// Enemies a Wheeling Attack passes on its way to `destination`, one bit per index in `stacks`. `reach` must have
        /// been scanned for the attacker, who still stands where it starts.
        /// </summary>
        private ulong FindStacksAlongRoute(VirtualStackState attacker, VirtualStackState target, Vector2Int destination, ReachMap reach)
        {
            ulong passed = 0UL;
            if (destination == attacker.gridPosition) return passed;
            for (int cell = ToCell(destination); cell >= 0; cell = reach.from[cell])
            {
                Vector2Int tile = ToPosition(cell);
                for (int i = 0; i < stacks.Count; i++)
                {
                    VirtualStackState other = stacks[i];
                    if (other == target || other.IsDead || !attacker.IsHostileTo(other)) continue;
                    if (AreAdjacent(tile, attacker.isLarge, other.gridPosition, other.isLarge)) passed |= 1UL << i;
                }
            }
            return passed;
        }

        /// <summary>
        /// Walks the attacker to `destination`, which may take it through a Firewall. Returns the enemies its Wheeling
        /// Attack passes, if it has one.
        /// </summary>
        /// <param name="homeward">The Firewall waiting on the way back.</param>
        public ulong MoveToAttack(VirtualStackState attacker, VirtualStackState target, Vector2Int destination, int tilesWalked, out WallCrossing homeward)
        {
            ulong passed = 0UL;
            WallCrossing outward = default;
            homeward = default;
            bool isWheeling = attacker.abilities.Has(CombatAbility.WheelingAttack);
            bool hasWalls = fire != null && fire.HasWalls;
            bool hasMines = destination != attacker.gridPosition && MeetsMines(attacker);
            if (hasMines || ((isWheeling || hasWalls) && destination != attacker.gridPosition))
            {
                RefreshOccupants();
                ScanReach(attacker, null, Scratch.probeReach);
                if (isWheeling) passed = FindStacksAlongRoute(attacker, target, destination, Scratch.probeReach);
                if (hasWalls) FindWallsOnRoute(attacker, destination, Scratch.probeReach, out outward, out homeward);
            }
            Burn(attacker, outward);
            if (hasMines) TriggerMines(attacker, destination, Scratch.probeReach);
            attacker.MoveTo(destination, tilesWalked);
            return passed;
        }

        /// <summary>
        /// Whether an attack may hurt anyone besides its target.
        /// </summary>
        public static bool HasSideHits(VirtualStackState attacker, bool isMelee)
        {
            return CombatRules.HasArea(attacker.abilities, attacker.traits, isMelee) || (isMelee && attacker.abilities.Has(CombatAbility.WheelingAttack));
        }

        /// <summary>
        /// Enemy power minus own power that an attack from `tile` removes besides its target. `reach` is only needed
        /// for melee attacks.
        /// </summary>
        public float CalculateSideValue(VirtualStackState attacker, VirtualStackState target, Vector2Int tile, bool isMelee, int tilesWalked, ReachMap reach, float killBonus)
        {
            ulong passed = isMelee && attacker.abilities.Has(CombatAbility.WheelingAttack) ? FindStacksAlongRoute(attacker, target, tile, reach) : 0UL;
            Vector2Int realPosition = attacker.gridPosition;
            attacker.gridPosition = tile;

            float value = 0f;
            int rawDamage = attacker.CalculateRawDamage();
            if (passed != 0UL)
            {
                MarkPassedStacks(passed);
                MeasureSideHits(attacker, true, tilesWalked, 0, rawDamage);
                value += SumSideHits(attacker, killBonus);
            }
            if (CombatRules.HasArea(attacker.abilities, attacker.traits, isMelee))
            {
                FindSideHits(attacker, target, isMelee, tilesWalked);
                MeasureSideHits(attacker, isMelee, tilesWalked, GetRangedDistance(tile, target.gridPosition), rawDamage);
                value += SumSideHits(attacker, killBonus);
            }
            attacker.gridPosition = realPosition;
            return value;
        }

        private float SumSideHits(VirtualStackState attacker, float killBonus)
        {
            float value = 0f;
            for (int i = 0; i < stacks.Count; i++)
            {
                if (Scratch.blastDamage[i] == 0) continue;
                float loss = GetDamageValue(stacks[i], Scratch.blastDamage[i], killBonus);
                value += stacks[i].playerIndex == attacker.playerIndex ? -loss : loss;
            }
            return value;
        }

        /// <summary>
        /// Pack Hunter and Lizard Bite: friendly stacks beside the target join the attack.
        /// </summary>
        private void CallHelpers(VirtualStackState attacker, VirtualStackState target)
        {
            if (!Scratch.abilitiesInBattle.Has(CombatAbility.PackHunter | CombatAbility.LizardBite)) return;
            if (target.playerIndex == attacker.playerIndex) return;
            foreach (var helper in stacks)
            {
                if (helper == attacker || helper.IsDead || helper.blindTurns > 0f || helper.playerIndex != attacker.playerIndex || target.IsDead) continue;
                float share = CombatRules.GetAssistShare(helper.abilities, helper.creatureType == attacker.creatureType);
                float likelihood = 1f - helper.sleepChance;
                if (share <= 0f || likelihood <= 0f) continue;
                if (!AreAdjacent(helper.gridPosition, helper.isLarge, target.gridPosition, target.isLarge)) continue;

                float trigger = GetHitEffectChance(helper, target);
                int raw = CombatRules.GetPartialDamage(helper.CalculateRawDamage(), share);
                int damage = GetExpectedDamage(CombatRules.GetMeleeDamage(raw, GetCombatant(helper), GetCombatant(target), 0), helper.traits, target);
                if (likelihood < 1f) damage = Mathf.RoundToInt(damage * likelihood);
                int dealt = Damage(target, damage, helper);
                if (dealt > 0) ApplyLastingEffects(helper, target, dealt, likelihood * GetHitChance(helper, target), trigger);
            }
        }

        /// <summary>
        /// Mirrors CreatureStack.SplashAcid.
        /// </summary>
        private void SplashAcid(VirtualStackState bleeding, VirtualStackState attacker)
        {
            if (bleeding.IsDead || !bleeding.abilities.Has(CombatAbility.AcidBlood)) return;
            int raw = CombatRules.GetPartialDamage(bleeding.CalculateRawDamage(), CombatRules.AcidBloodShare);
            Combatant striker = GetCombatant(bleeding);
            int[] damage = Scratch.blastDamage;
            for (int i = 0; i < stacks.Count; i++)
            {
                VirtualStackState victim = stacks[i];
                damage[i] = 0;
                if (victim.IsDead || victim.playerIndex == bleeding.playerIndex) continue;
                if (!CombatRules.IsInAcidSplash(bleeding.gridPosition, bleeding.isLarge, attacker.gridPosition, attacker.isLarge, victim.gridPosition, victim.isLarge)) continue;
                damage[i] = GetExpectedDamage(CombatRules.GetRetaliationDamage(raw, striker, GetCombatant(victim), 0), bleeding.traits, victim);
            }
            for (int i = 0; i < stacks.Count; i++) Damage(stacks[i], damage[i], bleeding);
        }

        /// <summary>
        /// Entangling Roots after a melee hit; roots that probably missed do not hold.
        /// </summary>
        private void Entangle(VirtualStackState treant, VirtualStackState target, float hitChance)
        {
            if (target.IsDead || target.IsObject || target.playerIndex == treant.playerIndex || hitChance < 0.5f) return;
            target.entanglers |= 1UL << stacks.IndexOf(treant);
        }

        private void Retaliate(VirtualStackState defender, VirtualStackState attacker, float likelihood, float factor)
        {
            float trigger = GetTriggerChance(defender, attacker);
            int raw = CombatRules.ScaleRawDamage(defender.CalculateRawDamage(), CombatRules.GetClearShare(defender.confusion.amount));
            int damage = CombatRules.GetRetaliationDamage(raw, GetCombatant(defender), GetCombatant(attacker), defender.retaliationsSinceTurn);
            damage = GetExpectedDamage(damage, defender.traits, attacker);
            if (factor != 1f) damage = Mathf.RoundToInt(damage * factor);
            if (likelihood < 1f) damage = Mathf.RoundToInt(damage * likelihood);
            SpendRetaliation(defender, likelihood);
            int dealt = Damage(attacker, damage, defender);
            if (dealt > 0 && defender.HasHitEffects)
            {
                float hitChance = likelihood * GetHitChance(defender, attacker);
                ApplyLastingEffects(defender, attacker, dealt, hitChance, trigger);
                if (defender.abilities.Has(CombatAbility.EntanglingRoots)) Entangle(defender, attacker, hitChance);
            }
        }

        private static void SpendRetaliation(VirtualStackState stack, float likelihood)
        {
            if (likelihood < 0.5f) return;
            if (!stack.hasUnlimitedRetaliation && !stack.isRooted) stack.hasRetaliatedThisRound = true;
            stack.retaliationsSinceTurn++;
        }

        private static float GetHitChance(VirtualStackState attacker, VirtualStackState target)
        {
            return CombatRules.CanMiss(attacker.traits, target.traits) ? 1f - CombatRules.IncorporealMissChance : 1f;
        }

        /// <summary>
        /// Mirrors CreatureStack.ApplyLastingEffects. `dealt` is already an expected value.
        /// </summary>
        private void ApplyLastingEffects(VirtualStackState attacker, VirtualStackState target, int dealt, float hitChance, float trigger)
        {
            CombatAbility abilities = attacker.abilities;
            float lifeDrain = CombatRules.GetLifeDrain(abilities, attacker.vampirism.amount);
            if (lifeDrain > 0f) attacker.Heal(Mathf.RoundToInt(GetRealDamage(attacker, target, dealt) * lifeDrain));
            if (target.IsDead || target.IsObject) return;

            if (abilities.Has(CombatAbility.WeakeningStrike))
            {
                target.attack -= Mathf.RoundToInt(hitChance * CombatRules.GetWeakening(target.attack));
                if (!target.traits.Has(CreatureTrait.Armoured))
                {
                    target.defense -= Mathf.RoundToInt(hitChance * CombatRules.GetWeakening(target.defense - target.defendBonus));
                }
            }
            if (abilities.Has(CombatAbility.Poison | CombatAbility.StrongPoison) && !CombatRules.IsImmuneToHitEffect(CombatAbility.Poison, target.traits))
            {
                int damage = Mathf.RoundToInt(hitChance * CombatRules.GetPoisonDamage(abilities, attacker.count, out int turns));
                if (damage > 0 && CombatRules.ReplacesPoison(damage, turns, target.poisonDamage, target.poisonTurns))
                {
                    target.poisonDamage = damage;
                    target.poisonTurns = turns;
                }
            }
            if (abilities.Has(CombatAbility.CripplingWound)) target.SufferCripplingWound(hitChance * trigger);
            if (abilities.Has(CombatAbility.MarkOfFire))
            {
                target.SufferFireMark(hitChance * trigger);
            }
            CastHitSpells(attacker, target, hitChance, trigger, onEveryHit: true, isMelee: false);
        }

        private static void DrainMana(VirtualStackState attacker, VirtualStackState target, float hitChance)
        {
            int drained = Mathf.RoundToInt(hitChance * Mathf.Min(attacker.count, target.currentMana));
            if (drained <= 0) return;
            target.currentMana -= drained;
            attacker.Heal(drained * CombatRules.HealthPerDrainedMana);
        }

        /// <summary>
        /// Bash, Paw Strike and Torpor. Returns the chance that the target can still strike back. A push that may or may
        /// not happen leaves the target where it is, but out of reach for its retaliation.
        /// </summary>
        private float ApplyMeleeControl(VirtualStackState attacker, VirtualStackState target, float hitChance, float trigger, int tilesWalked)
        {
            float calmChance = 1f;
            if (attacker.abilities.Has(CombatAbility.Bash) && !CombatRules.IsImmuneToHitEffect(CombatAbility.Bash, target.traits))
            {
                target.LoseATB(hitChance * trigger);
                calmChance *= 1f - hitChance * trigger;
            }
            if (attacker.abilities.Has(CombatAbility.PawStrike))
            {
                float chance = hitChance * CombatRules.GetPawStrikeChance(trigger, tilesWalked);
                target.LoseATB(chance);
                if (IsPushedOutOfReach(attacker, target)) calmChance *= 1f - chance;
            }
            if (attacker.abilities.Has(CombatAbility.Torpor) && !CombatRules.IsImmuneToHitEffect(CombatAbility.Torpor, target.traits))
            {
                target.FallAsleep(hitChance * trigger, CombatRules.EffectTurns);
                calmChance *= 1f - hitChance * trigger;
            }
            return calmChance;
        }

        /// <summary>
        /// Frightens every enemy in front of the bear with its own chance. Returns the chance that nobody was.
        /// </summary>
        private float RoarAtEnemies(VirtualStackState bear, VirtualStackState target)
        {
            float calmChance = 1f;
            foreach (var other in stacks)
            {
                if (other.IsDead || other.IsObject || other.IsOffBoard || !bear.IsHostileTo(other)) continue;
                if (!CombatRules.IsInFront(bear.gridPosition, bear.isLarge, target.gridPosition, target.isLarge, other.gridPosition, other.isLarge)) continue;
                float chance = CombatRules.GetRoarChance(GetTriggerChance(bear, other), other.isLarge);
                other.LoseATB(chance);
                calmChance *= 1f - chance;
            }
            bear.Embolden(1f - calmChance);
            return calmChance;
        }

        private static bool CanBeMoved(VirtualStackState stack)
        {
            return !stack.IsObject && (stack.hasMoved || !stack.traits.Has(CreatureTrait.HoldGround));
        }

        /// <summary>
        /// Whether a push would really move the target, onto a tile it cannot reach the attacker from.
        /// </summary>
        private bool IsPushedOutOfReach(VirtualStackState attacker, VirtualStackState target)
        {
            if (!CanBeMoved(target) || IsHoldingSomebody(target)) return false;
            Vector2Int tile = target.gridPosition + CombatRules.GetPushStep(attacker.gridPosition, attacker.isLarge, target.gridPosition, target.isLarge);
            if (AreAdjacent(attacker.gridPosition, attacker.isLarge, tile, target.isLarge)) return false;
            if (!IsFootprintClearOfObstacles(tile.x, tile.y, target.isLarge)) return false;
            foreach (var other in stacks)
            {
                if (other != target && !other.IsDead && CombatRules.GetFootprintDistance(tile, target.isLarge, other.gridPosition, other.isLarge) == 0) return false;
            }
            return true;
        }

        /// <summary>
        /// Mirrors CreatureStack.FindFearFleePath: farthest reachable tile from the attacker, preferring arena edges.
        /// </summary>
        private Vector2Int FindFearFleeTile(VirtualStackState fleeing, VirtualStackState attacker)
        {
            Vector2Int best = fleeing.gridPosition;
            float bestScore = float.NegativeInfinity;

            // Half-tile centre offset of each 2x2 footprint
            float offset = (fleeing.isLarge ? 0.5f : 0f) - (attacker.isLarge ? 0.5f : 0f);
            int maxValidX = gridWidth - (fleeing.isLarge ? 2 : 1);
            int maxValidY = gridHeight - (fleeing.isLarge ? 2 : 1);

            RefreshOccupants();
            ReachMap reach = Scratch.probeReach;
            ScanReach(fleeing, null, reach);
            for (int i = 0; i < reach.count; i++)
            {
                Vector2Int pos = ToPosition(reach.tiles[i]);
                float dx = pos.x - attacker.gridPosition.x + offset;
                float dy = pos.y - attacker.gridPosition.y + offset;
                bool isArenaEdge = pos.x == 0 || pos.x >= maxValidX || pos.y == 0 || pos.y >= maxValidY;
                int distToNearestEdge = Mathf.Min(
                    Mathf.Min(pos.x, Mathf.Max(0, maxValidX - pos.x)),
                    Mathf.Min(pos.y, Mathf.Max(0, maxValidY - pos.y)));

                float score = Mathf.Sqrt(dx * dx + dy * dy) + (isArenaEdge ? 0.75f : 0f) - distToNearestEdge * 0.05f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = pos;
                }
            }
            return best;
        }

        public void SimulateRangedAttack(VirtualStackState attacker, VirtualStackState target)
        {
            if (attacker == null || target == null || attacker.IsDead || target.IsDead || attacker.currentAmmo <= 0) return;

            attacker.currentAmmo--;
            float answerChance = CanShootBackAt(target, attacker) ? 1f - target.sleepChance : 0f;
            attacker.invisibleTurns = 0;
            for (int shots = GetShotsPerAttack(attacker); shots > 0 && !target.IsDead; shots--)
            {
                answerChance *= Shoot(attacker, target, 1f, true);
            }
            if (target.IsDead) return;
            CallHelpers(attacker, target);
            SplashAcid(target, attacker);

            if (answerChance <= 0f || !CanShootBackAt(target, attacker)) return;
            SpendRetaliation(target, answerChance);
            if (answerChance >= 0.5f) target.currentAmmo--;
            Shoot(target, attacker, answerChance, false);
        }

        private bool CanShootBackAt(VirtualStackState stack, VirtualStackState attacker)
        {
            return stack.abilities.Has(CombatAbility.RangedRetaliation) && stack.CanShoot &&
                   stack.CanRetaliateAgainst(attacker) && !IsShooterBlocked(stack);
        }

        /// <summary>
        /// Lands one shot that happens with the given likelihood. Returns the chance that the target can still shoot back.
        /// A target that may be pushed by a Force Arrow stays where it is.
        /// </summary>
        /// <param name="isOwnAttack">Whether it may hit others too, and carry magic; answers to a shot never do.</param>
        private float Shoot(VirtualStackState shooter, VirtualStackState target, float likelihood, bool isOwnAttack)
        {
            float hitChance = likelihood * GetHitChance(shooter, target);
            float trigger = GetHitEffectChance(shooter, target);
            int distance = GetRangedDistance(shooter.gridPosition, target.gridPosition);
            int damage = CalculateShotDamage(shooter, target, shooter.gridPosition, distance,
                CombatRules.GetFootprintDistance(shooter.gridPosition, shooter.isLarge, target.gridPosition, target.isLarge));
            if (likelihood < 1f) damage = Mathf.RoundToInt(damage * likelihood);

            bool canSpread = isOwnAttack && CombatRules.HasArea(shooter.abilities, shooter.traits, false);
            if (canSpread)
            {
                FindSideHits(shooter, target, false, 0);
                MeasureSideHits(shooter, false, 0, distance, shooter.CalculateRawDamage());
            }

            float calmChance = 1f;
            int dealt = Damage(target, damage, shooter);
            if (dealt > 0 && shooter.HasHitEffects)
            {
                ApplyLastingEffects(shooter, target, dealt, hitChance, trigger);
                if (!target.IsDead) calmChance = ApplyShotControl(shooter, target, hitChance * trigger);
                if (isOwnAttack && !target.IsObject) calmChance *= CastAttackSpells(shooter, target, hitChance, trigger, isMelee: false);
            }
            if (canSpread) LandSideHits(shooter, false, likelihood);
            return calmChance;
        }

        /// <summary>
        /// Warding Arrows and Force Arrow. Returns the chance that the target can still shoot back.
        /// </summary>
        private static float ApplyShotControl(VirtualStackState shooter, VirtualStackState target, float chance)
        {
            if (shooter.abilities.Has(CombatAbility.WardingArrows) && target.atb > 0f)
            {
                target.atb = Mathf.Lerp(target.atb, Mathf.Max(0f, target.atb - CombatRules.WardingAtbLoss), chance);
            }
            if (!shooter.abilities.Has(CombatAbility.ForceArrow)) return 1f;
            target.LoseATB(chance);
            return 1f - chance;
        }

        /// <summary>
        /// Mirrors Hero.DirectAttackCoroutine: any range, no retaliation.
        /// </summary>
        public int CalculateHeroStrikeDamage(VirtualStackState hero, VirtualStackState target)
        {
            return GetExpectedDamage(CombatRules.GetHeroStrikeDamage(hero.attack, GetCombatant(target).defense, target.frostbite), CreatureTrait.None, target);
        }

        /// <summary>
        /// Power a stack loses to the given damage, plus a bonus share of its starting power if it is wiped out.
        /// </summary>
        public static float GetDamageValue(VirtualStackState target, int damage, float killBonus)
        {
            int health = target.TotalHealth;
            damage = target.GetUnabsorbed(damage);
            float value = (float)Mathf.Min(damage, health) / Mathf.Max(1, target.maxHealth) * target.aiValuePerUnit;
            return damage >= health ? value + killBonus * target.initialCount * target.aiValuePerUnit : value;
        }
    }
}
