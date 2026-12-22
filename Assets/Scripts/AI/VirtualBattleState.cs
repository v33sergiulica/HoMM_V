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
        public SpellElement element;
        public float magnitude; // Damage per point of Spell Power, or the share of initiative changed
        public int manaCost;    // Before a hero's Energy Channel discount
        public bool isArea;
        public int radius;
        public bool isMindMagic;
    }

    /// <summary>
    /// Represents a lightweight virtual stack snapshot for AI simulation. Also stands for a sideline hero
    /// (`isHero`), who takes turns but is never on the board and cannot be targeted.
    /// </summary>
    public class VirtualStackState
    {
        public int id;
        public string name;
        public int playerIndex;
        public Vector2Int gridPosition;
        public int count;
        public int initialCount;  // Count when the search started; used to value fully destroyed stacks
        public int currentHealth;
        public int currentAmmo;
        public int maxHealth;
        public CreatureTrait traits;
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
        public bool hasUnlimitedRetaliation;
        public bool hasNoEnemyRetaliation;
        public bool hasFearAttack;
        public float fearTriggerChance;
        public int aiValuePerUnit;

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

        public bool IsDead => count <= 0;

        /// <summary>
        /// Mirrors CreatureStack.SpellPower and Hero.SpellPower.
        /// </summary>
        public int SpellPower
        {
            get
            {
                if (isHero) return heroSpellPower;
                if (count <= 0) return 1;
                float weeks = (float)count / Mathf.Max(1, weeklyGrowth);
                return Mathf.Max(1, Mathf.RoundToInt(4f * Mathf.Sqrt(weeks) + weeks - 0.75f));
            }
        }

        public bool CanRetaliateAgainst(VirtualStackState attacker)
        {
            if (IsDead || attacker == null || attacker.IsDead) return false;
            if (attacker.hasNoEnemyRetaliation) return false;
            return hasUnlimitedRetaliation || !hasRetaliatedThisRound;
        }

        /// <summary>
        /// Mirrors Spell.CanAffect.
        /// </summary>
        public bool CanBeAffectedBySpell(VirtualSpell spell)
        {
            if (IsDead || CombatRules.IsImmuneToSpell(traits, spell.kind, spell.element)) return false;
            return !spell.isMindMagic || !traits.Has(CreatureTrait.ImmuneToMind);
        }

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
            defense -= defendBonus;
            defendBonus = 0;
            if (hasteTurns > 0 || slowTurns > 0) TickEffects();
        }

        private void TickEffects()
        {
            if (hasteTurns > 0 && --hasteTurns == 0) hasteBonus = 0f;
            if (slowTurns > 0 && --slowTurns == 0) slowPenalty = 0f;
            RefreshInitiative();
        }

        /// <summary>
        /// Applies Haste or Slow. As in the real spells, the change is a share of the current initiative,
        /// measured before an earlier cast of the same spell wears off. `chance` scales it to its expected value.
        /// </summary>
        public void ApplyInitiativeSpell(VirtualSpell spell, int duration, float chance = 1f)
        {
            float change = SpellFormulas.GetInitiativeChange(initiative, spell.magnitude) * chance;
            if (spell.kind == SpellEffectKind.Haste)
            {
                hasteBonus = change;
                hasteTurns = Mathf.Max(1, duration);
            }
            else
            {
                slowPenalty = change;
                slowTurns = Mathf.Max(1, duration);
            }
            RefreshInitiative();
        }

        private void RefreshInitiative()
        {
            initiative = Mathf.Max(1f, initiativeBeforeEffects + hasteBonus - slowPenalty);
        }

        public void Defend(int bonus)
        {
            defendBonus += bonus;
            defense += bonus;
        }

        public VirtualStackState Clone()
        {
            return (VirtualStackState)MemberwiseClone(); // Value types, plus strings and spells that never change
        }

        /// <summary>
        /// Copies everything that can change during a simulated battle. Both stacks must be clones of the same
        /// original, so fields that are fixed for the whole search (stats, abilities, ids) already match.
        /// A new field that the simulation modifies must be added here.
        /// </summary>
        public void CopyMutableFrom(VirtualStackState source)
        {
            gridPosition = source.gridPosition;
            count = source.count;
            currentHealth = source.currentHealth;
            currentAmmo = source.currentAmmo;
            defense = source.defense;
            defendBonus = source.defendBonus;
            atb = source.atb;
            hasRetaliatedThisRound = source.hasRetaliatedThisRound;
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
        }

        public int CalculateRawDamage()
        {
            float avgDmg = (minDamage + maxDamage) / 2f;
            return Mathf.Max(1, Mathf.RoundToInt(avgDmg * count * luckDamageMultiplier));
        }

        public void MoveTo(Vector2Int tile)
        {
            hasMoved |= tile != gridPosition;
            gridPosition = tile;
        }

        public void TakeDamage(int damageDealt)
        {
            if (damageDealt <= 0 || count <= 0) return;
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
        }
    }

    /// <summary>
    /// Tiles a stack can end its move on, as cell indices (x + y * gridWidth).
    /// </summary>
    public class ReachMap
    {
        public readonly int[] steps;  // Move cost per cell; 0 on the stack's own tile, -1 where it cannot stop
        public readonly int[] tiles;  // Reached cells in discovery order, without the stack's own tile
        public int count;

        public ReachMap(int cells)
        {
            steps = new int[cells];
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
        public readonly float[] blastValue;    // Net value of an area spell centred on each cell
        public readonly ulong[] blastVictims;  // Which stacks it would hit, one bit per index in `stacks`
        public readonly int[] blastDamage;     // Damage of the area spell being cast, per index in `stacks`
        public readonly CreatureTrait traitsInBattle; // Every trait any stack has, to skip looking for absent auras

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
            blastValue = new float[cells];
            blastVictims = new ulong[cells];
            blastDamage = new int[state.stacks.Count];
            foreach (var stack in state.stacks) traitsInBattle |= stack.traits;
        }
    }

    /// <summary>
    /// Represents a dynamic virtual battlefield state used for Minimax simulation.
    /// </summary>
    public class VirtualBattleState
    {
        public const int DefendDefenseBonus = 5;

        public List<VirtualStackState> stacks = new List<VirtualStackState>();
        public List<VirtualStackState> heroes = new List<VirtualStackState>(); // Sideline heroes taking part in the turn order
        public int gridWidth = 10;
        public int gridHeight = 12;
        public bool[,] obstacles;
        public bool usesMorale;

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
                _scratch = this.Scratch
            };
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
                stacks[i].CopyMutableFrom(source.stacks[i]);
            }
            for (int i = 0; i < heroes.Count; i++)
            {
                heroes[i].CopyMutableFrom(source.heroes[i]);
            }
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

        public bool HasLivingStacks(int playerIndex)
        {
            foreach (var s in stacks)
            {
                if (s != null && !s.IsDead && s.playerIndex == playerIndex) return true;
            }
            return false;
        }

        /// <summary>
        /// Mirrors CreatureStack.Morale, where only the strongest living enemy Death Stare counts.
        /// Always 0 when the battle does not roll morale.
        /// </summary>
        public int GetMorale(VirtualStackState stack)
        {
            if (!usesMorale || stack.isHero) return 0;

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
            return new Combatant(stack.traits, allies, enemies, stack.isRanged, stack.attack, stack.defense, stack.hasMoved);
        }

        /// <summary>
        /// Attacks on Incorporeal stacks miss half the time, so on average they deal half damage.
        /// </summary>
        private static int GetExpectedDamage(int damage, CreatureTrait attacker, VirtualStackState target)
        {
            return CombatRules.CanMiss(attacker, target.traits) ? Mathf.Max(1, damage / 2) : damage;
        }

        /// <summary>
        /// Expected extra ATB a stack must gain before it really acts. Each Bad Morale roll (10% per point)
        /// throws it back by 50 ATB, and it can fail repeatedly.
        /// </summary>
        private float GetExpectedBadMoraleDelay(VirtualStackState stack)
        {
            int morale = GetMorale(stack);
            if (morale >= 0) return 0f;
            float skipChance = -morale * 0.1f;
            return 50f * skipChance / (1f - skipChance);
        }

        /// <summary>
        /// Ends a normal action: ATB returns to 0, or to its expected value when Good Morale (50 ATB) may roll.
        /// </summary>
        public void EndAction(VirtualStackState stack)
        {
            float goodMoraleChance = stack.isGoodMoraleTurn ? 0f : Mathf.Clamp01(GetMorale(stack) * 0.1f);
            stack.atb = 50f * goodMoraleChance;
            stack.isGoodMoraleTurn = false;
            stack.hasJustWaited = false;
        }

        /// <summary>
        /// Mirrors TurnManager's Wait: ATB 50, no morale roll.
        /// </summary>
        public void EndWait(VirtualStackState stack)
        {
            stack.atb = 50f;
            stack.hasJustWaited = true;
        }

        /// <summary>
        /// Advances the ATB timeline to the next acting stack or hero and starts its turn, using the same
        /// selection and tie-break rules as TurnManager.AdvanceTimeToNextTurn. Stacks killed by a Searing Aura
        /// lose their turn. Returns null if that ends the battle.
        /// </summary>
        public VirtualStackState AdvanceToNextTurn()
        {
            while (true)
            {
                float minTicks = float.MaxValue;
                VirtualStackState next = null;

                // Heroes are registered before the stacks in a real battle, so they win complete ties
                foreach (var hero in heroes) ConsiderNextTurn(hero, ref next, ref minTicks);
                foreach (var s in stacks) ConsiderNextTurn(s, ref next, ref minTicks);
                if (next == null) return null;

                foreach (var hero in heroes) hero.atb += hero.initiative * minTicks;
                foreach (var s in stacks)
                {
                    if (s != null && !s.IsDead) s.atb += s.initiative * minTicks;
                }
                next.atb = 100f;
                next.BeginTurn();
                if (next.isHero) return next;

                if (Scratch.traitsInBattle.Has(CreatureTrait.SearingAura)) next.TakeDamage(GetSearingDamage(next, next.gridPosition));
                if (next.IsDead)
                {
                    if (!HasLivingStacks(next.playerIndex)) return null;
                    continue;
                }
                if (next.hasPendingManaRaid) RaidEnemyMana(next);
                return next;
            }
        }

        /// <summary>
        /// Fire damage from every living enemy Searing Aura that touches the stack when it stands on `tile`.
        /// </summary>
        private int GetSearingDamage(VirtualStackState stack, Vector2Int tile)
        {
            int total = 0;
            CreatureTrait allies = CreatureTrait.None;
            CreatureTrait enemies = CreatureTrait.None;
            foreach (var other in stacks)
            {
                if (!other.traits.Has(CreatureTrait.SearingAura) || other.IsDead || other.playerIndex == stack.playerIndex) continue;
                if (!AreAdjacent(tile, stack.isLarge, other.gridPosition, other.isLarge)) continue;
                if (total == 0) GetNeighbourTraits(stack, out allies, out enemies);
                total += CombatRules.GetSearingDamage(other.count, stack.traits, allies, enemies);
            }
            return total;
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
            if (candidate == null || candidate.IsDead) return;
            float ticksNeeded = Mathf.Max(0f, 100f + GetExpectedBadMoraleDelay(candidate) - candidate.atb) / candidate.initiative;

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
            float blockShootersWeight = settings != null ? settings.weightBlockShooters : 15f;
            float tempoWeight = settings != null ? settings.weightTempo : 0f;
            float aiMana = 0f;
            float enemyMana = 0f;

            foreach (var s in stacks)
            {
                if (s == null) continue;

                if (s.IsDead)
                {
                    // Proportional KillShot bonus: percentage of the destroyed stack's power, for either side
                    float destroyedPower = (float)s.initialCount * s.aiValuePerUnit * (killShotWeight * 0.01f);
                    if (s.playerIndex != aiPlayerIndex)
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
                if (s.hasteTurns > 0 || s.slowTurns > 0) power *= 1f + tempoWeight * GetTempoGain(s);
                if (s.playerIndex == aiPlayerIndex) aiMana += s.currentMana * s.powerPerMana;
                else enemyMana += s.currentMana * s.powerPerMana;

                if (s.isRanged && s.currentAmmo > 0)
                {
                    float pressure = EvaluateShooterPressure(s, blockShootersWeight * 0.01f);
                    if (s.playerIndex == aiPlayerIndex) aiPower += pressure;
                    else aiPower -= pressure;
                }

                if (s.playerIndex == aiPlayerIndex)
                {
                    aiPower += power;

                    // Forward Progress Tie-Breaker Bonus: Small reward for advancing closer to enemy army
                    float minDistToEnemy = float.MaxValue;
                    foreach (var enemy in stacks)
                    {
                        if (enemy != null && !enemy.IsDead && enemy.playerIndex != aiPlayerIndex)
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
                }
            }

            // Own losses and unspent mana only matter while the battle is undecided; a win must stay the best outcome
            if (enemyPower > 0f)
            {
                foreach (var hero in heroes)
                {
                    if (hero.playerIndex == aiPlayerIndex) aiMana += hero.currentMana * hero.powerPerMana;
                    else enemyMana += hero.currentMana * hero.powerPerMana;
                }
                aiPower += aiMana;
                enemyPower += lostAiPower + enemyMana;
            }

            // 100-based Power Ratio Normalization (100 = equal power, 150 = 50% AI advantage, 75 = 25% AI disadvantage)
            float ratioScore = (aiPower / Mathf.Max(1f, enemyPower)) * 100f;
            return ratioScore;
        }

        /// <summary>
        /// Share of extra (or lost) turns a stack gets from Haste and Slow, fading out over their last turns.
        /// </summary>
        private static float GetTempoGain(VirtualStackState stack)
        {
            const float fullValueTurns = 3f;
            float change = stack.hasteBonus * Mathf.Min(1f, stack.hasteTurns / fullValueTurns) -
                           stack.slowPenalty * Mathf.Min(1f, stack.slowTurns / fullValueTurns);
            return change / Mathf.Max(1f, stack.initiativeBeforeEffects);
        }

        /// <summary>
        /// Value of a shooter's position to its own side: negative while pinned in melee, otherwise a small gain
        /// for every enemy melee stack standing inside its full-damage range.
        /// </summary>
        private float EvaluateShooterPressure(VirtualStackState shooter, float blockedWeight)
        {
            if (IsShooterBlocked(shooter)) return -shooter.Power * blockedWeight;

            float pressure = 0f;
            foreach (var other in stacks)
            {
                if (other == null || other.IsDead || other.isRanged || other.playerIndex == shooter.playerIndex) continue;
                if (!CombatRules.HasRangePenalty(shooter.traits, GetRangedDistance(shooter.gridPosition, other.gridPosition)))
                {
                    pressure += other.Power * 0.05f;
                }
            }
            return pressure;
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
                if (other == null || other == ignored || other.IsDead || other.playerIndex == shooter.playerIndex) continue;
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
                if (stack.IsDead) continue;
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
            int[] steps = reach.steps;
            for (int cell = 0; cell < steps.Length; cell++) steps[cell] = -1;

            int self = stacks.IndexOf(stack) + 1;
            int other = ignored != null ? stacks.IndexOf(ignored) + 1 : self;
            int startX = stack.gridPosition.x;
            int startY = stack.gridPosition.y;
            int start = startX + startY * gridWidth;
            int[] tiles = reach.tiles;
            int count = 0;
            steps[start] = 0;

            if (stack.isFlying)
            {
                for (int x = Mathf.Max(0, startX - stack.speed); x <= Mathf.Min(gridWidth - 1, startX + stack.speed); x++)
                {
                    int range = stack.speed - Mathf.Abs(x - startX);
                    for (int y = Mathf.Max(0, startY - range); y <= Mathf.Min(gridHeight - 1, startY + range); y++)
                    {
                        int cell = x + y * gridWidth;
                        if (cell == start || !IsFree(x, y, stack.isLarge, self, other)) continue;
                        steps[cell] = Mathf.Abs(x - startX) + Mathf.Abs(y - startY);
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
                if (nextCost > stack.speed) break;

                for (int side = 0; side < 4; side++)
                {
                    int x = cell % gridWidth + (side == 0 ? -1 : side == 3 ? 1 : 0);
                    int y = cell / gridWidth + (side == 1 ? -1 : side == 2 ? 1 : 0);
                    if (!IsFree(x, y, stack.isLarge, self, other)) continue;
                    int next = x + y * gridWidth;
                    if (steps[next] >= 0) continue;
                    steps[next] = nextCost;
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
                if (enemy.IsDead || enemy.playerIndex == mover.playerIndex) continue;

                float meleeDamage = CalculateMeleeDamage(enemy, mover);
                bool canShoot = enemy.isRanged && enemy.currentAmmo > 0 && !IsShooterBlocked(enemy, mover);
                float pointBlankShot = canShoot ? CalculateShotDamage(enemy, mover, 0, 0) : 0f;
                float nearShot = canShoot ? CalculateShotDamage(enemy, mover, 0, CombatRules.FullDamageRange) : 0f;
                float farShot = canShoot ? CalculateShotDamage(enemy, mover, CombatRules.FullDamageRange + 1, CombatRules.FullDamageRange) : 0f;
                bool isSearing = enemy.traits.Has(CreatureTrait.SearingAura);
                int searingDamage = isSearing ? CombatRules.GetSearingDamage(enemy.count, mover.traits, moverAllies, moverEnemies) : 0;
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
        /// Expected damage of a melee strike with both stacks where they stand now.
        /// </summary>
        public int CalculateMeleeDamage(VirtualStackState attacker, VirtualStackState target)
        {
            int damage = CombatRules.GetMeleeDamage(attacker.CalculateRawDamage(), GetCombatant(attacker), GetCombatant(target));
            return GetExpectedDamage(damage, attacker.traits, target);
        }

        /// <summary>
        /// Expected damage of a shot from the attacker's current tile.
        /// </summary>
        public int CalculateRangedDamage(VirtualStackState attacker, VirtualStackState target)
        {
            return CalculateRangedDamage(attacker, target, attacker.gridPosition);
        }

        /// <summary>
        /// Expected damage of a shot from another tile, with the auras both stacks have now.
        /// </summary>
        public int CalculateRangedDamage(VirtualStackState attacker, VirtualStackState target, Vector2Int tile)
        {
            return CalculateShotDamage(attacker, target, GetRangedDistance(tile, target.gridPosition),
                CombatRules.GetFootprintDistance(tile, attacker.isLarge, target.gridPosition, target.isLarge));
        }

        public static int GetRangedDistance(Vector2Int a, Vector2Int b)
        {
            return Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y));
        }

        private int CalculateShotDamage(VirtualStackState attacker, VirtualStackState target, int distance, int footprintDistance)
        {
            int damage = CombatRules.GetShotDamage(attacker.CalculateRawDamage(), GetCombatant(attacker), GetCombatant(target), distance, footprintDistance);
            return GetExpectedDamage(damage, attacker.traits, target);
        }

        /// <summary>
        /// Chance that a melee strike from `tile` triggers Fear Attack: 0 when it cannot (no ability, immune or killed target).
        /// </summary>
        public float GetFearChance(VirtualStackState attacker, VirtualStackState target, Vector2Int tile)
        {
            if (!attacker.hasFearAttack || target.traits.Has(CreatureTrait.ImmuneToMind)) return 0f;

            // Auras count from the tile the strike is made from
            Vector2Int realPosition = attacker.gridPosition;
            attacker.gridPosition = tile;
            bool isKilled = CalculateMeleeDamage(attacker, target) >= target.TotalHealth;
            attacker.gridPosition = realPosition;
            return isKilled ? 0f : attacker.fearTriggerChance;
        }

        /// <summary>
        /// Resolves a melee strike. When Fear triggers, a surviving target loses its ATB, flees and does not retaliate.
        /// </summary>
        public void SimulateMeleeAttack(VirtualStackState attacker, VirtualStackState target, bool fearTriggers)
        {
            if (attacker == null || target == null || attacker.IsDead || target.IsDead) return;

            target.TakeDamage(CalculateMeleeDamage(attacker, target));
            if (target.IsDead) return;

            if (fearTriggers)
            {
                target.atb = 0f;
                if (target.hasMoved || !target.traits.Has(CreatureTrait.HoldGround)) target.MoveTo(FindFearFleeTile(target, attacker));
                return;
            }

            // Retaliation check (respects Unlimited Retaliation and No Enemy Retaliation)
            if (target.CanRetaliateAgainst(attacker))
            {
                if (!target.hasUnlimitedRetaliation)
                {
                    target.hasRetaliatedThisRound = true;
                }
                int damage = CombatRules.GetRetaliationDamage(target.CalculateRawDamage(), GetCombatant(target), GetCombatant(attacker));
                attacker.TakeDamage(GetExpectedDamage(damage, target.traits, attacker));
            }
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
            target.TakeDamage(CalculateRangedDamage(attacker, target));
        }

        /// <summary>
        /// Mirrors Hero.DirectAttackCoroutine: any range, no retaliation.
        /// </summary>
        public int CalculateHeroStrikeDamage(VirtualStackState hero, VirtualStackState target)
        {
            return GetExpectedDamage(CombatRules.GetHeroStrikeDamage(hero.attack, GetCombatant(target).defense), CreatureTrait.None, target);
        }

        /// <summary>
        /// Expected damage of a spell: mirrors Spell.GetDamage, averaged over Magic Resistance.
        /// </summary>
        public int CalculateSpellDamage(VirtualStackState caster, VirtualSpell spell, VirtualStackState target)
        {
            // As in the real spells, only area damage treats a Spell Power of 0 as 1
            int spellPower = spell.isArea ? Mathf.Max(1, caster.SpellPower) : caster.SpellPower;
            GetNeighbourTraits(target, out CreatureTrait allies, out CreatureTrait enemies);
            int damage = CombatRules.GetSpellDamage(SpellFormulas.GetDamage(spellPower, spell.magnitude), spell.element, target.traits, allies, enemies);
            return CombatRules.CanResistSpell(spell.kind, target.traits, allies) ? Mathf.RoundToInt(damage * (1f - CombatRules.SpellResistChance)) : damage;
        }

        /// <summary>
        /// Chance that a spell gets past the target's Magic Resistance.
        /// </summary>
        private float GetSpellHitChance(VirtualSpell spell, VirtualStackState target)
        {
            GetNeighbourTraits(target, out CreatureTrait allies, out _);
            return CombatRules.CanResistSpell(spell.kind, target.traits, allies) ? 1f - CombatRules.SpellResistChance : 1f;
        }

        private static bool IsInBlast(VirtualStackState stack, Vector2Int center, int radius)
        {
            int span = stack.isLarge ? 1 : 0;
            return stack.gridPosition.x <= center.x + radius && stack.gridPosition.x + span >= center.x - radius &&
                   stack.gridPosition.y <= center.y + radius && stack.gridPosition.y + span >= center.y - radius;
        }

        /// <summary>
        /// Spends the mana and applies the spell. Area spells hit every stack around `center`, friend or foe;
        /// other spells affect only `target`.
        /// </summary>
        public void SimulateSpell(VirtualStackState caster, VirtualSpell spell, VirtualStackState target, Vector2Int center)
        {
            int manaCost = GetManaCost(caster, spell);
            if (caster.IsDead || caster.currentMana < manaCost) return;

            if (spell.isArea)
            {
                caster.currentMana -= manaCost;
                // All damage is measured before anyone dies, since the caster or an aura may be caught in the blast
                int[] blastDamage = Scratch.blastDamage;
                for (int i = 0; i < stacks.Count; i++)
                {
                    bool isHit = stacks[i].CanBeAffectedBySpell(spell) && IsInBlast(stacks[i], center, spell.radius);
                    blastDamage[i] = isHit ? CalculateSpellDamage(caster, spell, stacks[i]) : 0;
                }
                for (int i = 0; i < stacks.Count; i++) stacks[i].TakeDamage(blastDamage[i]);
                return;
            }

            if (target == null || !target.CanBeAffectedBySpell(spell)) return;
            caster.currentMana -= manaCost;
            if (spell.kind == SpellEffectKind.Damage) target.TakeDamage(CalculateSpellDamage(caster, spell, target));
            else target.ApplyInitiativeSpell(spell, caster.SpellPower, GetSpellHitChance(spell, target));
        }

        /// <summary>
        /// Finds the best tiles to centre a damaging area spell on, by enemy power removed minus own power removed.
        /// Only tiles with a positive net value count, and each one hits a different set of stacks.
        /// Returns how many of `centers` were filled, best first.
        /// </summary>
        public int FindBestBlasts(VirtualStackState caster, VirtualSpell spell, float killBonus, Vector2Int[] centers, float[] values, int limit)
        {
            float[] blastValue = Scratch.blastValue;
            ulong[] blastVictims = Scratch.blastVictims;
            System.Array.Clear(blastValue, 0, blastValue.Length);
            System.Array.Clear(blastVictims, 0, blastVictims.Length);

            for (int i = 0; i < stacks.Count; i++)
            {
                VirtualStackState stack = stacks[i];
                if (!stack.CanBeAffectedBySpell(spell)) continue;

                float value = GetDamageValue(stack, CalculateSpellDamage(caster, spell, stack), killBonus);
                if (stack.playerIndex == caster.playerIndex) value = -value;
                int reach = spell.radius + (stack.isLarge ? 1 : 0);
                for (int y = Mathf.Max(0, stack.gridPosition.y - spell.radius); y <= Mathf.Min(gridHeight - 1, stack.gridPosition.y + reach); y++)
                {
                    for (int x = Mathf.Max(0, stack.gridPosition.x - spell.radius); x <= Mathf.Min(gridWidth - 1, stack.gridPosition.x + reach); x++)
                    {
                        blastValue[x + y * gridWidth] += value;
                        blastVictims[x + y * gridWidth] |= 1UL << i;
                    }
                }
            }

            int count = 0;
            while (count < limit)
            {
                int best = -1;
                for (int cell = 0; cell < blastValue.Length; cell++)
                {
                    if (blastValue[cell] > 0f && (best < 0 || blastValue[cell] > blastValue[best])) best = cell;
                }
                if (best < 0) break;

                centers[count] = ToPosition(best);
                values[count++] = blastValue[best];
                ulong victims = blastVictims[best];
                for (int cell = 0; cell < blastValue.Length; cell++)
                {
                    if (blastVictims[cell] == victims) blastValue[cell] = 0f;
                }
            }
            return count;
        }

        /// <summary>
        /// Power a stack loses to the given damage, plus a bonus share of its starting power if it is wiped out.
        /// </summary>
        public static float GetDamageValue(VirtualStackState target, int damage, float killBonus)
        {
            int health = target.TotalHealth;
            float value = (float)Mathf.Min(damage, health) / Mathf.Max(1, target.maxHealth) * target.aiValuePerUnit;
            return damage >= health ? value + killBonus * target.initialCount * target.aiValuePerUnit : value;
        }
    }
}
