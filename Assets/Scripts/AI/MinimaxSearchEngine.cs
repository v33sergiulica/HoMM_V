using System.Diagnostics;
using System.Text;
using UnityEngine;
using HommClone.Creatures;
using HommClone.Spells;

namespace HommClone.AI
{
    public enum MinimaxActionType
    {
        RangedAttack,
        MeleeAttack,
        MoveOnly,
        Defend,
        Wait,
        HeroStrike,
        CastSpell,
        UseAbility
    }

    public class MinimaxAction
    {
        public MinimaxActionType actionType;
        public int activeStackId;
        public int targetStackId;         // 0 for an area spell or ability, which has a target tile instead
        public Vector2Int destinationTile; // Where the acting stack walks to
        public int tilesWalked;           // Length of that walk
        public int spellIndex;            // Index in the caster's spell list
        public Vector2Int targetTile;     // Centre of an area spell, or the tile chosen for an ability
        public bool isTurned;             // Of a wall
        public bool dealsDamage;          // Of a spell or an activated ability
        public float score;
        public int searchDepthReached;
        public bool isHoldingBack; // Neither attacks nor closes in: Defend, Wait, or a move that passes up an attack

        public bool IsAttack => IsCreatureAttack || actionType == MinimaxActionType.HeroStrike || dealsDamage;
        internal bool IsCreatureAttack => actionType == MinimaxActionType.RangedAttack || actionType == MinimaxActionType.MeleeAttack;

        // Move ordering: higher class first, then higher value, then generation order
        internal int orderClass;
        internal float orderValue;
        internal int orderIndex;

        // Root move bookkeeping
        internal float rootBonus;
        internal float iterationScore;
    }

    /// <summary>
    /// Growable list of actions that keeps and reuses its entries, so refilling it allocates nothing.
    /// </summary>
    internal sealed class ActionBuffer
    {
        private MinimaxAction[] _items = new MinimaxAction[32];
        public int Count { get; private set; }

        public MinimaxAction this[int index] => _items[index];

        public void Clear() => Count = 0;

        public MinimaxAction Add(MinimaxActionType type, int activeStackId, int targetStackId, Vector2Int destination)
        {
            if (Count == _items.Length) System.Array.Resize(ref _items, Count * 2);
            MinimaxAction action = _items[Count] ??= new MinimaxAction();
            action.actionType = type;
            action.activeStackId = activeStackId;
            action.targetStackId = targetStackId;
            action.destinationTile = destination;
            action.tilesWalked = 0;
            action.spellIndex = -1;
            action.targetTile = destination;
            action.isTurned = false;
            action.dealsDamage = false;
            action.score = 0f;
            action.searchDepthReached = 0;
            action.isHoldingBack = type == MinimaxActionType.Defend || type == MinimaxActionType.Wait;
            action.orderClass = 0;
            action.orderValue = 0f;
            action.orderIndex = Count;
            Count++;
            return action;
        }

        public bool ContainsMoveTo(Vector2Int tile)
        {
            for (int i = 0; i < Count; i++)
            {
                if (_items[i].actionType == MinimaxActionType.MoveOnly && _items[i].destinationTile == tile) return true;
            }
            return false;
        }

        /// <summary>
        /// Sorts the entries from `start` onwards and drops all but the first `limit` of them.
        /// </summary>
        public void KeepBest(int start, int limit)
        {
            SortForPruning(start);
            Count = Mathf.Min(Count, start + limit);
        }

        /// <summary>
        /// Insertion sort: higher class, then higher value, then generation order. Short lists, no allocation.
        /// </summary>
        public void SortForPruning(int start = 0)
        {
            for (int i = start + 1; i < Count; i++)
            {
                MinimaxAction action = _items[i];
                int j = i - 1;
                while (j >= start && ComesBefore(action, _items[j]))
                {
                    _items[j + 1] = _items[j];
                    j--;
                }
                _items[j + 1] = action;
            }
        }

        private static bool ComesBefore(MinimaxAction a, MinimaxAction b)
        {
            if (a.orderClass != b.orderClass) return a.orderClass > b.orderClass;
            if (a.orderValue != b.orderValue) return a.orderValue > b.orderValue;
            return a.orderIndex < b.orderIndex;
        }

        /// <summary>
        /// Puts the best line first, then the rest by descending score.
        /// </summary>
        public void SortByScore(MinimaxAction best)
        {
            for (int i = 0; i < Count; i++)
            {
                _items[i].orderClass = _items[i] == best ? 1 : 0;
                _items[i].orderValue = _items[i].score;
            }
            SortForPruning();
        }
    }

    /// <summary>
    /// What the AI prefers and how long it may think. The weights were tuned by the Battle Lab ("lab tune" in Tools/BattleLab).
    /// </summary>
    public class MinimaxSettings
    {
        public float maxThinkingTimeSeconds = 2.0f;
        public int maxActions = 0; // If set, stops after simulating this many actions instead, so the choice is the same on every computer
        public int maxDepth = 6;
        public float weightKillShot = 7.6f;     // Bonus for killing a stack, in % of its power
        public float weightShots = 0.25f;       // Worth of a shooter that nobody blocks, as a share of the power its best shot takes per round

        // Root action nudges, as fractions of the acting stack's own power. Attack/defend values are deliberately
        // tiny tie-breakers: simulated casualties decide whether an attack is worth making.
        public float attackTieBreaker = 0.036f;
        public float defendPenalty = 0.02f;
        public float waitPenalty = 0.0063f;
        public float waitBeforeAdvancePenalty = 0.19f; // Waiting for the enemy to come closer, with no attack available
        public float repositionPenalty = 0.051f;
        public float sacrificePenalty = 0.22f; // Dying to a retaliation costs the enemy no turn, unlike being hunted down
        public float advancePerTile = 0.011f;
        public float threatenedTilePenalty = 0.25f; // Applied in full where the expected damage would wipe out the stack
        public float refuseToAdvancePenalty = 0.38f; // No attack available: keep closing in so battles always progress

        // Holding back while the enemy wins the exchange of shots gives it that much more fire. The search rarely looks
        // far enough ahead to see it: a large army's shots use up its depth before the stack's own next turn.
        public float delayCost = 4f; // Rounds of that fire charged for a turn without progress

        // Holding back gets less attractive the longer the AI goes without attacking, which breaks stand-offs
        public int passiveTurns = 0;
        public float impatiencePerPassiveTurn = 0.026f;
        public bool allowKitingWhenAttackAvailable = false;

        // The best few moves are also played out for some turns, which shows what lies beyond the depth of the search
        public int playoutMoves = 6;            // Fewer than 2 to go by the search alone
        public int playoutDepth = 3;            // Depth at which both sides choose in a playout, if there is time. At most maxDepth
        public float playoutRounds = 2f;        // Turns played out, per living stack
        public float playoutWeight = 1.5f;      // Weight of a playout next to the search
        public float skippedShotMargin = 0.05f; // Share of all power that a step away or a defend has to save before it replaces a shot or damaging spell. Keep it below playoutMargin; under 0 turns it off
        public float playoutMargin = 0.06f;     // Only moves that keep a share of all power this close to that of the best move
        public float netWeight = 0.5f;           // How much of a playout's value comes from the neural net instead of the score
        public float searchTimeShare = 0.4f;    // Share of the thinking time after which the playouts have to start

        public int maxMeleeTilesPerTarget = 3; // Best approach tiles searched per melee target
        public int maxSpellTargets = 3;        // Best targets (or area spell tiles) searched per spell
        public int maxDamageCasts = 6;         // Best uses searched over all damaging spells, so a full spellbook stays fast
        public int maxEffectCasts = 6;         // The same for all spells that deal no damage

        // Worth of a full mana pool, as a share of the caster's own power (for a hero, of the army's). Keeps casts
        // that gain nothing over a free action from being chosen.
        public float manaReserveValue = 0.16f;
        public float weightTempo = 0.21f;      // Power gained per share of extra turns from Haste (lost from Slow), and per share of strength from other lasting magic

        public bool UsesPlayouts => playoutMoves > 1;
    }

    /// <summary>
    /// Search engine implementing Iterative Deepening Minimax with Alpha-Beta pruning,
    /// time-budget controls, and tactical Danger Zone candidate tile selection.
    /// </summary>
    public static partial class MinimaxSearchEngine
    {
        /// <summary>
        /// Reusable board and action list for one level of the search tree.
        /// </summary>
        private sealed class SearchNode
        {
            public VirtualBattleState state;
            public readonly ActionBuffer actions = new ActionBuffer();
        }

        private sealed class SearchContext
        {
            public int aiPlayerIndex;
            public MinimaxSettings settings;
            public int playoutPly; // Its place in `nodes`, behind those of the search
            public SearchNode[] nodes; // nodes[0] is the real position, nodes[n] the board after n simulated actions
            public readonly MeleeTile[] meleeTiles = new MeleeTile[32];
            public Vector2Int[] blastCenters;
            public bool[] blastTurned;
            public float[] blastValues;
            public int[] teleportedIds;
            public Stopwatch stopwatch;
            public long timeBudgetMs;
            public float timeShare; // Of the thinking time, for the part that is going on

            public int simulatedActions;

            public bool IsOutOfTime => settings.maxActions > 0 ? simulatedActions >= settings.maxActions * timeShare : stopwatch.ElapsedMilliseconds >= timeBudgetMs * timeShare;
        }

        public static MinimaxAction FindBestAction(VirtualBattleState initialState, int activeStackId, MinimaxSettings settings)
        {
            if (settings == null) settings = new MinimaxSettings();

            VirtualStackState activeStack = initialState.GetStackById(activeStackId);
            if (activeStack == null || activeStack.IsDead) return null;

            SearchContext context = new SearchContext
            {
                aiPlayerIndex = activeStack.playerIndex,
                settings = settings,
                playoutPly = settings.maxDepth + 1,
                nodes = new SearchNode[settings.maxDepth + 1 + (settings.UsesPlayouts ? settings.playoutDepth + 1 : 0)],
                timeShare = settings.UsesPlayouts ? settings.searchTimeShare : 1f,
                stopwatch = Stopwatch.StartNew(),
                timeBudgetMs = (long)(settings.maxThinkingTimeSeconds * 1000f),
                blastCenters = new Vector2Int[Mathf.Max(1, settings.maxSpellTargets)],
                blastTurned = new bool[Mathf.Max(1, settings.maxSpellTargets)],
                blastValues = new float[Mathf.Max(1, settings.maxSpellTargets)],
                teleportedIds = new int[Mathf.Max(1, settings.maxSpellTargets)]
            };
            SetManaValues(initialState, settings);
            for (int i = 0; i < context.nodes.Length; i++)
            {
                context.nodes[i] = new SearchNode { state = i == 0 ? initialState : initialState.Clone() };
            }

            ActionBuffer candidates = context.nodes[0].actions;
            float[] threatMap = GenerateCandidateActions(context.nodes[0], activeStack, true, context);
            if (candidates.Count == 0) return null;

            // A hero stands off the board, so none of the positional preferences apply
            if (!activeStack.isHero)
            {
                threatMap = AddLeapTiles(initialState, activeStack, candidates, threatMap);
                CalculateRootBonuses(context, activeStack, candidates, threatMap);
            }

            MinimaxAction bestAction = candidates[0];
            int maxDepthReached = 0;

            // Iterative Deepening
            for (int depth = 1; depth <= settings.maxDepth && !context.IsOutOfTime; depth++)
            {
                MinimaxAction bestDepthAction = null;
                float maxDepthScore = float.NegativeInfinity;
                int evaluated = 0;

                for (; evaluated < candidates.Count; evaluated++)
                {
                    // The bonus is added after the child search, so the window is shifted by it to keep pruning exact
                    MinimaxAction cand = candidates[evaluated];
                    float score = EvaluateAction(0, cand, depth, GetPlayoutThreshold(maxDepthScore, settings) - cand.rootBonus, float.PositiveInfinity, context) + cand.rootBonus;
                    if (context.IsOutOfTime) break;

                    cand.iterationScore = score;
                    if (score > maxDepthScore)
                    {
                        maxDepthScore = score;
                        bestDepthAction = cand;
                    }
                }

                // An unfinished iteration is discarded: its scores are not comparable
                if (evaluated < candidates.Count || bestDepthAction == null) break;

                bestAction = bestDepthAction;
                maxDepthReached = depth;
                for (int i = 0; i < candidates.Count; i++) candidates[i].score = candidates[i].iterationScore;

                // Search the best line first in the next iteration
                candidates.SortByScore(bestAction);
            }

            bestAction = ChooseByPlayouts(candidates, bestAction, context);
            context.stopwatch.Stop();
            LogCandidates(initialState, activeStack, candidates, bestAction, maxDepthReached, context);

            bestAction.searchDepthReached = maxDepthReached;
            return bestAction;
        }

        /// <summary>
        /// Prices each caster's mana so that its whole pool is worth a fixed share of the power behind it.
        /// </summary>
        private static void SetManaValues(VirtualBattleState state, MinimaxSettings settings)
        {
            foreach (var s in state.stacks)
            {
                s.powerPerMana = s.maxMana > 0 && s.spells != null && s.spells.Length > 0 ? settings.manaReserveValue * s.Power / s.maxMana : 0f;
            }
            foreach (var hero in state.heroes)
            {
                float armyPower = 0f;
                foreach (var s in state.stacks)
                {
                    if (s.homePlayer == hero.playerIndex) armyPower += s.Power;
                }
                hero.powerPerMana = hero.maxMana > 0 && hero.spells != null && hero.spells.Length > 0 ? settings.manaReserveValue * armyPower / hero.maxMana : 0f;
            }
        }

        private static void LogCandidates(VirtualBattleState state, VirtualStackState activeStack, ActionBuffer candidates, MinimaxAction bestAction, int depthReached, SearchContext context)
        {
            StringBuilder debugMsg = new StringBuilder(4096);
            debugMsg.Append($"<b>[Minimax AI Engine]</b> Unit: <b>{activeStack.name}</b> | Depth Reached: <b>{depthReached}</b> ({context.stopwatch.ElapsedMilliseconds} ms, {context.simulatedActions} actions)\n");
            debugMsg.Append("<b>Evaluated Candidate Actions</b> (pruned actions show an upper bound):\n");

            for (int i = 0; i < candidates.Count; i++)
            {
                MinimaxAction cand = candidates[i];
                string targetName = "None";
                if (cand.targetStackId != 0)
                {
                    var tStack = state.GetStackById(cand.targetStackId);
                    if (tStack != null) targetName = tStack.name;
                }

                string isChosen = (cand == bestAction) ? " <color=yellow>* SELECTED *</color>" : "";
                string actionName = cand.actionType == MinimaxActionType.CastSpell ? activeStack.spells[cand.spellIndex].name
                    : cand.actionType == MinimaxActionType.UseAbility ? activeStack.ability.ToString() : cand.actionType.ToString();
                debugMsg.Append($"- <b>{actionName}</b> | Target: {targetName} | Tile: {cand.targetTile} | Score: <b>{cand.score:F1}</b>{isChosen}\n");
            }

            UnityEngine.Debug.Log(debugMsg.ToString());
        }

        /// <summary>
        /// Value of taking an action. A Fear Attack that may or may not trigger is averaged over both outcomes.
        /// </summary>
        private static float EvaluateAction(int ply, MinimaxAction action, int depth, float alpha, float beta, SearchContext context)
        {
            VirtualBattleState state = context.nodes[ply].state;
            float fearChance = 0f;
            if (action.actionType == MinimaxActionType.MeleeAttack)
            {
                fearChance = state.GetFearChance(state.GetStackById(action.activeStackId), state.GetStackById(action.targetStackId), action.destinationTile, action.tilesWalked);
            }

            if (fearChance <= 0f || fearChance >= 1f)
            {
                return EvaluateOutcome(ply, action, fearChance >= 1f, depth, alpha, beta, context);
            }

            // An average cannot be cut off by a bound on one of its parts, so both outcomes use a full window
            float feared = EvaluateOutcome(ply, action, true, depth, float.NegativeInfinity, float.PositiveInfinity, context);
            float steady = EvaluateOutcome(ply, action, false, depth, float.NegativeInfinity, float.PositiveInfinity, context);
            return fearChance * feared + (1f - fearChance) * steady;
        }

        private static float EvaluateOutcome(int ply, MinimaxAction action, bool fearTriggers, int depth, float alpha, float beta, SearchContext context)
        {
            SimulateAction(ply, action, fearTriggers, context);
            return SearchDepth(ply + 1, depth - 1, alpha, beta, context);
        }

        /// <summary>
        /// Plays an action from the board at `ply` into the reusable board one level deeper.
        /// </summary>
        private static VirtualBattleState SimulateAction(int ply, MinimaxAction action, bool fearTriggers, SearchContext context)
        {
            context.simulatedActions++;
            VirtualBattleState nextState = context.nodes[ply + 1].state;
            nextState.CopyFrom(context.nodes[ply].state);
            ApplyActionToVirtualState(nextState, action, fearTriggers);
            return nextState;
        }

        /// <summary>
        /// Fail-soft alpha-beta. Whoever is next on the ATB timeline acts, so either side may move several times in a row.
        /// </summary>
        private static float SearchDepth(int ply, int depth, float alpha, float beta, SearchContext context)
        {
            SearchNode node = context.nodes[ply];
            VirtualBattleState state = node.state;
            if (depth <= 0 || context.IsOutOfTime || !state.HasLivingStacks(1) || !state.HasLivingStacks(2))
            {
                return state.Evaluate(context.aiPlayerIndex, context.settings);
            }

            VirtualStackState activeStack = state.AdvanceToNextTurn();
            if (activeStack == null) return state.Evaluate(context.aiPlayerIndex, context.settings);

            bool isMaximizing = activeStack.playerIndex == context.aiPlayerIndex;
            float best = isMaximizing ? float.NegativeInfinity : float.PositiveInfinity;

            // Waiting or retreating only pays off on a later turn, so replies on the last ply skip those options
            GenerateCandidateActions(node, activeStack, depth > 1, context);
            for (int i = 0; i < node.actions.Count; i++)
            {
                float eval = EvaluateAction(ply, node.actions[i], depth, alpha, beta, context);

                if (isMaximizing)
                {
                    best = Mathf.Max(best, eval);
                    alpha = Mathf.Max(alpha, eval);
                }
                else
                {
                    best = Mathf.Min(best, eval);
                    beta = Mathf.Min(beta, eval);
                }

                if (beta <= alpha || context.IsOutOfTime) break;
            }

            return best;
        }

        private static void FindNearestEnemyWithDistanceMap(
            VirtualBattleState state,
            VirtualStackState mover,
            int enemyPlayerIndex,
            out VirtualStackState nearestEnemy,
            out int[] bestDistMap)
        {
            nearestEnemy = null;
            bestDistMap = null;
            int bestPathDist = int.MaxValue;
            float bestEuclidDist = float.MaxValue;

            if (state == null || mover == null) return;

            foreach (var enemy in state.stacks)
            {
                if (enemy == null || enemy.IsDead || enemy.IsObject || enemy.playerIndex != enemyPlayerIndex || enemy.IsHiddenFrom(mover.playerIndex)) continue;

                int[] distMap = state.GetDistanceMap(mover, enemy);
                int pathDist = distMap[state.ToCell(mover.gridPosition)];
                float euclidDist = Vector2Int.Distance(mover.gridPosition, enemy.gridPosition);

                bool isBetter = (pathDist < bestPathDist) || (pathDist == bestPathDist && euclidDist < bestEuclidDist);
                if (isBetter)
                {
                    bestPathDist = pathDist;
                    bestEuclidDist = euclidDist;
                    nearestEnemy = enemy;
                    bestDistMap = distMap;
                }
            }
        }

        /// <summary>
        /// Small preferences for the move actually being chosen, scaled to the acting stack's share of the battle.
        /// They apply at the root only: the number of AI turns differs between lines, so adding them inside
        /// the tree would reward lines merely for containing more AI turns.
        /// </summary>
        private static void CalculateRootBonuses(SearchContext context, VirtualStackState active, ActionBuffer candidates, float[] threatMap)
        {
            VirtualBattleState state = context.nodes[0].state;
            MinimaxSettings settings = context.settings;
            int enemyPlayerIndex = (active.playerIndex == 1) ? 2 : 1;
            float enemyPower = 0f;
            bool aiHasShooters = false;
            bool enemyHasShooters = false;
            foreach (var s in state.stacks)
            {
                if (s == null || s.IsDead) continue;
                bool canShoot = s.CanShoot;
                if (s.playerIndex == enemyPlayerIndex)
                {
                    enemyPower += s.Power;
                    enemyHasShooters |= canShoot;
                }
                else
                {
                    aiHasShooters |= canShoot;
                }
            }

            // Score points represented by the acting stack itself
            float ownShare = active.Power / Mathf.Max(1f, enemyPower) * 100f;

            bool hasAttack = false;
            for (int i = 0; i < candidates.Count; i++) hasAttack |= candidates[i].IsCreatureAttack && !state.GetStackById(candidates[i].targetStackId).IsObject;

            FindNearestEnemyWithDistanceMap(state, active, enemyPlayerIndex, out VirtualStackState moveTarget, out int[] moveDistMap);
            float impatience = settings.impatiencePerPassiveTurn * settings.passiveTurns;
            // Holding back without an attack is worst when only the enemy can shoot
            float standoffFactor = !aiHasShooters && enemyHasShooters ? 2f : 1f;
            float delayLoss = settings.delayCost * GetDelayLoss(state, active, enemyPower);

            for (int i = 0; i < candidates.Count; i++)
            {
                MinimaxAction action = candidates[i];
                float fraction = 0f;
                float delay = 0f; // How much of a turn passes without progress
                switch (action.actionType)
                {
                    case MinimaxActionType.RangedAttack:
                    case MinimaxActionType.MeleeAttack:
                        // Between equal trades, prefer the higher-offense target
                        float offense = Mathf.Min(1f, state.GetStackById(action.targetStackId).attack * 0.05f);
                        fraction = settings.attackTieBreaker * (1f + offense) - settings.sacrificePenalty * GetRetaliationDeathChance(action, context);
                        break;

                    case MinimaxActionType.CastSpell:
                        if (action.dealsDamage) fraction = settings.attackTieBreaker;
                        break;

                    case MinimaxActionType.UseAbility:
                        fraction = action.dealsDamage ? settings.attackTieBreaker - settings.sacrificePenalty * GetRetaliationDeathChance(action, context) : -impatience;
                        break;

                    case MinimaxActionType.MoveOnly:
                        float advance = GetAdvanceDistance(state, active, action.destinationTile, moveTarget, moveDistMap);
                        fraction = settings.advancePerTile * advance;
                        if (action.isHoldingBack)
                        {
                            delay = 1f - Mathf.Min(1f, advance / Mathf.Max(1, active.speed));
                            fraction = -settings.repositionPenalty - impatience * delay;
                        }
                        break;

                    case MinimaxActionType.Defend:
                        fraction = hasAttack ? -settings.defendPenalty - impatience : -settings.refuseToAdvancePenalty * standoffFactor;
                        delay = 1f;
                        break;

                    case MinimaxActionType.Wait:
                        fraction = hasAttack ? -settings.waitPenalty - impatience : -(settings.waitBeforeAdvancePenalty + impatience) * standoffFactor;
                        delay = 0.5f; // Its turn comes back after half the time
                        break;
                }
                if (action.actionType == MinimaxActionType.UseAbility && (CombatRules.IsDive(active.ability) || active.ability == ActivatedAbility.Invisibility))
                {
                    action.rootBonus = fraction * ownShare; // Nobody can touch it for now
                    continue;
                }
                // Every action is charged for the tile it ends on, so staying put in danger is not free
                bool returns = action.actionType == MinimaxActionType.MeleeAttack && active.abilities.Has(CombatAbility.StrikeAndReturn);
                float expectedDamage = threatMap[state.ToCell(returns ? active.gridPosition : action.destinationTile)];
                fraction -= settings.threatenedTilePenalty * Mathf.Min(1f, expectedDamage / Mathf.Max(1, active.TotalHealth));
                action.rootBonus = fraction * ownShare - delay * delayLoss;
            }
        }

        /// <summary>
        /// Score points a side loses to the exchange of shots while this stack makes no progress for one turn.
        /// Zero if its own side shoots better, or if the stack itself is a shooter.
        /// </summary>
        private static float GetDelayLoss(VirtualBattleState state, VirtualStackState active, float enemyPower)
        {
            if (active.CanShoot) return 0f;

            float ownPower = 0f;
            foreach (var s in state.stacks)
            {
                if (s.playerIndex == active.playerIndex) ownPower += s.Power;
            }
            float taken = state.GetFirePower(3 - active.playerIndex) / Mathf.Max(1f, ownPower);
            float dealt = state.GetFirePower(active.playerIndex) / Mathf.Max(1f, enemyPower);
            float net = Mathf.Clamp01((taken - dealt) * 10f / Mathf.Max(1f, active.initiative)); // Fast stacks lose less time
            return net * active.Power / Mathf.Max(1f, enemyPower) * 100f;
        }

        /// <summary>
        /// Chance that a melee attacker is wiped out by the retaliation to its own attack.
        /// </summary>
        private static float GetRetaliationDeathChance(MinimaxAction action, SearchContext context)
        {
            bool isLeap = action.actionType == MinimaxActionType.UseAbility && context.nodes[0].state.GetStackById(action.activeStackId).ability == ActivatedAbility.Leap;
            if (action.actionType != MinimaxActionType.MeleeAttack && !isLeap) return 0f;

            VirtualBattleState state = context.nodes[0].state;
            VirtualBattleState outcome = SimulateAction(0, action, false, context);
            if (!outcome.GetStackById(action.activeStackId).IsDead) return 0f;
            if (isLeap) return 1f;

            return 1f - state.GetFearChance(state.GetStackById(action.activeStackId), state.GetStackById(action.targetStackId), action.destinationTile, action.tilesWalked);
        }

        private static float GetAdvanceDistance(VirtualBattleState state, VirtualStackState mover, Vector2Int destination, VirtualStackState target, int[] distMap)
        {
            if (target == null) return 0f;

            int pathDistBefore = distMap[state.ToCell(mover.gridPosition)];
            int pathDistAfter = distMap[state.ToCell(destination)];
            if (pathDistBefore < int.MaxValue && pathDistAfter < int.MaxValue)
            {
                return Mathf.Max(0, pathDistBefore - pathDistAfter); // Obstacle-aware path progress
            }

            return Mathf.Max(0f, Vector2Int.Distance(mover.gridPosition, target.gridPosition) - Vector2Int.Distance(destination, target.gridPosition));
        }

        private static void ApplyActionToVirtualState(VirtualBattleState state, MinimaxAction action, bool fearTriggers)
        {
            VirtualStackState active = state.GetStackById(action.activeStackId);
            if (active == null || active.IsDead) return;

            if (action.actionType == MinimaxActionType.RangedAttack)
            {
                VirtualStackState target = state.GetStackById(action.targetStackId);
                if (target != null && !target.IsDead)
                {
                    state.SimulateRangedAttack(active, target);
                }
            }
            else if (action.actionType == MinimaxActionType.MeleeAttack)
            {
                VirtualStackState target = state.GetStackById(action.targetStackId);
                state.AttackInMelee(active, target, action.destinationTile, action.tilesWalked, fearTriggers);
            }
            else if (action.actionType == MinimaxActionType.MoveOnly)
            {
                state.Walk(active, action.destinationTile, action.tilesWalked);
            }
            else if (action.actionType == MinimaxActionType.Defend)
            {
                active.Defend(VirtualBattleState.DefendDefenseBonus);
            }
            else if (action.actionType == MinimaxActionType.HeroStrike)
            {
                VirtualStackState target = state.GetStackById(action.targetStackId);
                state.Damage(target, state.CalculateHeroStrikeDamage(active, target));
            }
            else if (action.actionType == MinimaxActionType.CastSpell)
            {
                state.SimulateSpell(active, active.spells[action.spellIndex], state.GetStackById(action.targetStackId), action.targetTile, action.isTurned);
            }
            else if (action.actionType == MinimaxActionType.UseAbility)
            {
                state.SimulateAbility(active, state.GetStackById(action.targetStackId), action.targetTile, action.destinationTile, action.tilesWalked);
            }

            if (action.actionType == MinimaxActionType.Wait) state.EndWait(active);
            else state.EndAction(active);
        }

        /// <summary>
        /// Fills the node's action list: Ranged, Melee, approach or retreat tiles, spells, Defend and Wait.
        /// Returns the threat map if it was needed (delaying actions included and an attack available), otherwise null.
        /// </summary>
        private static float[] GenerateCandidateActions(SearchNode node, VirtualStackState activeStack, bool includeDelayingActions, SearchContext context)
        {
            VirtualBattleState state = node.state;
            ActionBuffer candidates = node.actions;
            candidates.Clear();

            if (activeStack.isHero)
            {
                AddHeroStrikes(state, activeStack, candidates, context);
                AddSpellCandidates(state, activeStack, includeDelayingActions, candidates, context);
                candidates.SortForPruning();
                return null;
            }

            int enemyPlayerIndex = (activeStack.playerIndex == 1) ? 2 : 1;
            ReachMap reach = state.GetActiveReach(activeStack);
            float[] threatMap = null;
            float killBonus = context.settings.weightKillShot * 0.01f;

            // 1. Ranged Attack Options (if shooter, has ammo, and NOT blocked by adjacent enemies)
            if (activeStack.CanShoot && !state.IsShooterBlocked(activeStack))
            {
                bool spreads = VirtualBattleState.HasSideHits(activeStack, false);
                foreach (var enemy in state.stacks)
                {
                    if (enemy.IsDead || enemy.playerIndex != enemyPlayerIndex || enemy.IsHiddenFrom(activeStack.playerIndex)) continue;
                    MinimaxAction shot = candidates.Add(MinimaxActionType.RangedAttack, activeStack.id, enemy.id, activeStack.gridPosition);
                    SetAttackOrder(shot, state.CalculateRangedDamage(activeStack, enemy), enemy, 3);
                    if (spreads) shot.orderValue += state.CalculateSideValue(activeStack, enemy, activeStack.gridPosition, false, 0, reach, killBonus);
                }
            }

            // 2. Melee Attack Options, from tiles reachable this turn or the current one
            bool hitsOthers = VirtualBattleState.HasSideHits(activeStack, true);
            bool hasAttackAvailable = false; // An object may be in reach too, but it is not what the army came for
            for (int i = 0; i < candidates.Count; i++) hasAttackAvailable |= !state.GetStackById(candidates[i].targetStackId).IsObject;
            foreach (var enemy in state.stacks)
            {
                if (enemy.IsDead || enemy.playerIndex != enemyPlayerIndex || enemy.IsHiddenFrom(activeStack.playerIndex)) continue;

                int tileCount = CollectMeleeTiles(state, activeStack, enemy, reach, context.meleeTiles);
                if (tileCount == 0) continue;
                hasAttackAvailable |= !enemy.IsObject;

                if (includeDelayingActions && threatMap == null) threatMap = state.CalculateThreatMap(activeStack, reach);
                tileCount = KeepBestMeleeTiles(state, activeStack, enemy, reach, threatMap, context, tileCount);
                if (enemy.IsObject) tileCount = 1;

                bool isChangedByWalking = VirtualBattleState.IsChangedByWalking(activeStack, enemy);
                int damage = 0;
                for (int i = 0; i < tileCount; i++)
                {
                    int tilesWalked = reach.steps[state.ToCell(context.meleeTiles[i].tile)];
                    if (i == 0 || isChangedByWalking) damage = state.CalculateMeleeAttackDamage(activeStack, enemy, tilesWalked);
                    MinimaxAction strike = candidates.Add(MinimaxActionType.MeleeAttack, activeStack.id, enemy.id, context.meleeTiles[i].tile);
                    strike.tilesWalked = tilesWalked;
                    SetAttackOrder(strike, damage, enemy, 2);
                    if (hitsOthers) strike.orderValue += state.CalculateSideValue(activeStack, enemy, strike.destinationTile, true, tilesWalked, reach, killBonus);
                }
            }

            // 3. Approach Tiles (ONLY if no direct attack available, OR allowKitingWhenAttackAvailable is true)
            if (!hasAttackAvailable || context.settings.allowKitingWhenAttackAvailable)
            {
                AddApproachCandidates(state, activeStack, enemyPlayerIndex, reach, candidates);
            }

            // 4. Retreat / Reposition Tiles, so an available attack is never forced
            if (includeDelayingActions && hasAttackAvailable)
            {
                if (threatMap == null) threatMap = state.CalculateThreatMap(activeStack, reach);
                AddRepositionCandidates(state, activeStack, enemyPlayerIndex, reach, threatMap, candidates);
            }

            // 5. Spells
            if (activeStack.currentMana > 0) AddSpellCandidates(state, activeStack, includeDelayingActions, candidates, context);

            // 6. Activated ability
            AddAbilityCandidates(state, activeStack, reach, includeDelayingActions, candidates, context);

            // 7. Hold Position Options
            candidates.Add(MinimaxActionType.Defend, activeStack.id, 0, activeStack.gridPosition);
            if (includeDelayingActions && !activeStack.hasJustWaited)
            {
                candidates.Add(MinimaxActionType.Wait, activeStack.id, 0, activeStack.gridPosition);
            }

            candidates.SortForPruning();
            return threatMap;
        }

        private static void AddHeroStrikes(VirtualBattleState state, VirtualStackState hero, ActionBuffer candidates, SearchContext context)
        {
            foreach (var enemy in state.stacks)
            {
                if (enemy.IsDead || !CombatRules.CanHeroStrike(enemy.traits) || enemy.playerIndex == hero.playerIndex || enemy.IsHiddenFrom(hero.playerIndex)) continue;
                MinimaxAction strike = candidates.Add(MinimaxActionType.HeroStrike, hero.id, enemy.id, hero.gridPosition);
                SetAttackOrder(strike, state.CalculateHeroStrikeDamage(hero, enemy), enemy, 3);
            }
            candidates.KeepBest(0, Mathf.Max(1, context.settings.maxSpellTargets));
        }

        /// <summary>
        /// Adds the best uses of the affordable spells: those that remove, or bring back, the most power for their mana, and
        /// a few of the others, which only pay off on later turns.
        /// </summary>
        private static void AddSpellCandidates(VirtualBattleState state, VirtualStackState caster, bool includeEffects, ActionBuffer candidates, SearchContext context)
        {
            if (caster.spells == null) return;

            int start = candidates.Count;
            for (int index = 0; index < caster.spells.Length; index++)
            {
                VirtualSpell spell = caster.spells[index];
                if (!spell.IsImmediate || caster.currentMana < state.GetManaCost(caster, spell)) continue;
                if (spell.kind == SpellEffectKind.Resurrection) AddEffectCandidates(state, caster, index, candidates, context);
                else if (spell.IsArea) AddBlastCandidates(state, caster, index, candidates, context);
                else AddBoltCandidates(state, caster, index, candidates, context);
            }
            candidates.KeepBest(start, context.settings.maxDamageCasts);

            if (!includeEffects) return;
            start = candidates.Count;
            for (int index = 0; index < caster.spells.Length; index++)
            {
                VirtualSpell spell = caster.spells[index];
                if (spell.IsImmediate || spell.kind == SpellEffectKind.Unsupported || caster.currentMana < state.GetManaCost(caster, spell)) continue;
                AddEffectCandidates(state, caster, index, candidates, context);
            }
            candidates.KeepBest(start, context.settings.maxEffectCasts);
        }

        /// <summary>
        /// Targets of a damaging spell without an area. Damage that a free attack would deal anyway is never bought with mana.
        /// </summary>
        private static void AddBoltCandidates(VirtualBattleState state, VirtualStackState caster, int spellIndex, ActionBuffer candidates, SearchContext context)
        {
            VirtualSpell spell = caster.spells[spellIndex];
            float killBonus = context.settings.weightKillShot * 0.01f;
            bool canShoot = caster.CanShoot && !state.IsShooterBlocked(caster);
            int start = candidates.Count;
            foreach (var target in state.stacks)
            {
                if (target.playerIndex == caster.playerIndex || !target.CanBeAffectedBySpell(spell) || target.IsHiddenFrom(caster.playerIndex)) continue;

                int freeDamage = caster.isHero ? (CombatRules.CanHeroStrike(target.traits) ? state.CalculateHeroStrikeDamage(caster, target) : 0)
                    : canShoot ? state.CalculateRangedDamage(caster, target) : 0;
                float value;
                if (spell.shape == SpellShape.Chain)
                {
                    value = state.CalculateChainValue(caster, spell, target, killBonus);
                    if (value <= VirtualBattleState.GetDamageValue(target, freeDamage, killBonus)) continue;
                }
                else
                {
                    int damage = state.CalculateSpellDamage(caster, spell, target);
                    value = VirtualBattleState.GetDamageValue(target, damage, killBonus);
                    if (spell.id == SpellId.WaspSwarm)
                    {
                        // The time it costs its victim may be worth more than the damage
                        float lost = target.atb - CombatRules.LoseAtb(target.atb, CombatRules.GetSwarmAtbLoss(spell.mastery));
                        value += context.settings.weightTempo * target.Power * lost * 0.01f;
                        if (value <= VirtualBattleState.GetDamageValue(target, freeDamage, killBonus)) continue;
                    }
                    else if (freeDamage >= Mathf.Min(damage, target.TotalHealth)) continue;
                }
                SetSpellOrder(state, caster, AddSpell(candidates, caster, spellIndex, target.id, true), value);
            }
            candidates.KeepBest(start, context.blastCenters.Length);
        }

        private static void AddBlastCandidates(VirtualBattleState state, VirtualStackState caster, int spellIndex, ActionBuffer candidates, SearchContext context)
        {
            int count = state.FindBestBlasts(caster, caster.spells[spellIndex], context.settings.weightKillShot * 0.01f,
                context.blastCenters, context.blastTurned, context.blastValues, context.blastCenters.Length);
            for (int i = 0; i < count; i++)
            {
                MinimaxAction cast = AddSpell(candidates, caster, spellIndex, 0, true);
                cast.targetTile = context.blastCenters[i];
                cast.isTurned = context.blastTurned[i];
                SetSpellOrder(state, caster, cast, context.blastValues[i]);
            }
        }

        /// <summary>
        /// Spells compete by the power they are worth, minus what their mana is worth.
        /// </summary>
        private static void SetSpellOrder(VirtualBattleState state, VirtualStackState caster, MinimaxAction cast, float value)
        {
            cast.orderClass = 3;
            cast.orderValue = value - state.GetManaCost(caster, caster.spells[cast.spellIndex]) * caster.powerPerMana;
        }

        /// <summary>
        /// Uses of a spell that deals no damage, by the power it is roughly worth.
        /// </summary>
        private static void AddEffectCandidates(VirtualBattleState state, VirtualStackState caster, int spellIndex, ActionBuffer candidates, SearchContext context)
        {
            VirtualSpell spell = caster.spells[spellIndex];
            int limit = context.blastCenters.Length;
            if (spell.kind == SpellEffectKind.Teleportation)
            {
                int count = state.FindBestTeleports(caster, spell, context.settings.weightShots, context.teleportedIds, context.blastCenters, context.blastValues, limit);
                for (int i = 0; i < count; i++) AddEffect(state, candidates, caster, spellIndex, context.teleportedIds[i], context.blastCenters[i], context.blastValues[i]);
                return;
            }
            if (spell.IsPlaced)
            {
                int count = state.FindBestPlaces(caster, spell, context.settings.weightShots, context.blastCenters, context.blastTurned, context.blastValues, limit);
                for (int i = 0; i < count; i++) AddEffect(state, candidates, caster, spellIndex, 0, context.blastCenters[i], context.blastValues[i], context.blastTurned[i]);
                return;
            }
            if (spell.IsArea)
            {
                int count = state.FindBestEffectAreas(caster, spell, context.settings.weightTempo, context.blastCenters, context.blastTurned, context.blastValues, limit);
                for (int i = 0; i < count; i++) AddEffect(state, candidates, caster, spellIndex, 0, context.blastCenters[i], context.blastValues[i]);
                return;
            }
            int start = candidates.Count;
            foreach (var target in state.stacks)
            {
                float value = state.GetEffectValue(caster, spell, target, context.settings.weightTempo);
                if (value > 0f) AddEffect(state, candidates, caster, spellIndex, target.id, target.gridPosition, value);
            }
            candidates.KeepBest(start, limit);
        }

        private static void AddEffect(VirtualBattleState state, ActionBuffer candidates, VirtualStackState caster, int spellIndex, int targetId, Vector2Int tile, float value, bool isTurned = false)
        {
            MinimaxAction cast = AddSpell(candidates, caster, spellIndex, targetId, false);
            cast.targetTile = tile;
            cast.isTurned = isTurned;
            SetSpellOrder(state, caster, cast, value);
            if (caster.spells[spellIndex].kind != SpellEffectKind.Resurrection) cast.orderClass = 2; // Pays off later
        }

        private static MinimaxAction AddSpell(ActionBuffer candidates, VirtualStackState caster, int spellIndex, int targetId, bool dealsDamage)
        {
            MinimaxAction cast = candidates.Add(MinimaxActionType.CastSpell, caster.id, targetId, caster.gridPosition);
            cast.spellIndex = spellIndex;
            cast.dealsDamage = dealsDamage;
            return cast;
        }

        /// <summary>
        /// Search order: kills, then shots, then melee (by power removed), then moves, then Defend and Wait.
        /// </summary>
        private static void SetAttackOrder(MinimaxAction action, int damage, VirtualStackState target, int orderClass)
        {
            int targetHealth = target.TotalHealth;
            damage = target.GetUnabsorbed(damage);
            action.orderClass = damage >= targetHealth ? 4 : orderClass;
            action.orderValue = (float)Mathf.Min(damage, targetHealth) / Mathf.Max(1, target.maxHealth) * target.aiValuePerUnit;
        }

        private static MinimaxAction AddMove(ActionBuffer candidates, VirtualStackState active, Vector2Int tile, int tilesWalked, float orderValue)
        {
            MinimaxAction move = candidates.Add(MinimaxActionType.MoveOnly, active.id, 0, tile);
            move.tilesWalked = tilesWalked;
            move.orderClass = 1;
            move.orderValue = orderValue;
            return move;
        }

        private struct MeleeTile
        {
            public Vector2Int tile;
            public float value;
        }

        /// <summary>
        /// Collects every tile the attacker can strike the target from and returns how many there are.
        /// </summary>
        private static int CollectMeleeTiles(VirtualBattleState state, VirtualStackState attacker, VirtualStackState target, ReachMap reach, MeleeTile[] tiles)
        {
            int count = 0;
            int margin = attacker.isLarge ? 2 : 1;
            int targetSpan = target.isLarge ? 1 : 0;

            for (int x = Mathf.Max(0, target.gridPosition.x - margin); x <= Mathf.Min(state.gridWidth - 1, target.gridPosition.x + targetSpan + 1); x++)
            {
                for (int y = Mathf.Max(0, target.gridPosition.y - margin); y <= Mathf.Min(state.gridHeight - 1, target.gridPosition.y + targetSpan + 1); y++)
                {
                    Vector2Int tile = new Vector2Int(x, y);
                    if (reach.steps[state.ToCell(tile)] < 0) continue;
                    tiles[count++].tile = tile;
                }
            }
            return count;
        }

        /// <summary>
        /// Keeps only the best positions to strike from, best first.
        /// </summary>
        private static int KeepBestMeleeTiles(VirtualBattleState state, VirtualStackState attacker, VirtualStackState target, ReachMap reach, float[] threatMap, SearchContext context, int count)
        {
            MeleeTile[] tiles = context.meleeTiles;
            int limit = Mathf.Max(1, context.settings.maxMeleeTilesPerTarget);
            if (count <= limit) return count;

            for (int i = 0; i < count; i++)
            {
                tiles[i].value = GetMeleeTileValue(state, attacker, target, tiles[i].tile, reach, threatMap, context.settings);
            }

            // Move the best tiles to the front; earlier tiles win ties
            for (int i = 0; i < limit; i++)
            {
                int best = i;
                for (int k = i + 1; k < count; k++)
                {
                    if (tiles[k].value > tiles[best].value) best = k;
                }
                MeleeTile chosen = tiles[best];
                for (int k = best; k > i; k--) tiles[k] = tiles[k - 1];
                tiles[i] = chosen;
            }
            return limit;
        }

        /// <summary>
        /// Positional worth of a melee tile in power units: enemy shooters pinned, minus the danger of standing there.
        /// </summary>
        private static float GetMeleeTileValue(VirtualBattleState state, VirtualStackState attacker, VirtualStackState target, Vector2Int tile, ReachMap reach, float[] threatMap, MinimaxSettings settings)
        {
            int cell = state.ToCell(tile);
            float power = attacker.Power;
            float value = -0.001f * power * reach.steps[cell]; // Otherwise equal: walk less
            if (VirtualBattleState.IsChangedByWalking(attacker, target))
            {
                value += VirtualBattleState.GetDamageValue(target, state.CalculateMeleeAttackDamage(attacker, target, reach.steps[cell]), 0f);
            }
            if (VirtualBattleState.HasSideHits(attacker, true))
            {
                value += state.CalculateSideValue(attacker, target, tile, true, reach.steps[cell], reach, settings.weightKillShot * 0.01f);
            }
            if (attacker.abilities.Has(CombatAbility.StrikeAndReturn)) return value; // It does not stay there

            foreach (var enemy in state.stacks)
            {
                if (enemy == target || enemy.IsDead || enemy.IsObject || enemy.playerIndex == attacker.playerIndex) continue;
                if (!VirtualBattleState.AreAdjacent(tile, attacker.isLarge, enemy.gridPosition, enemy.isLarge)) continue;

                if (enemy.CanShoot) value += state.GetShotValue(enemy) * settings.weightShots;
                else if (threatMap == null) value -= 0.05f * power;
            }

            if (threatMap != null)
            {
                value -= settings.threatenedTilePenalty * power * Mathf.Min(1f, threatMap[cell] / Mathf.Max(1, attacker.TotalHealth));
            }
            return value;
        }

        /// <summary>
        /// Adds every tile that gets closer to the nearest enemy, or the closest one available if none does.
        /// </summary>
        private static void AddApproachCandidates(VirtualBattleState state, VirtualStackState active, int enemyPlayerIndex, ReachMap reach, ActionBuffer candidates)
        {
            FindNearestEnemyWithDistanceMap(state, active, enemyPlayerIndex, out VirtualStackState targetEnemy, out int[] distMap);
            if (targetEnemy == null) return;

            int currentPathDist = distMap[state.ToCell(active.gridPosition)];
            float currentEuclidDist = Vector2Int.Distance(active.gridPosition, targetEnemy.gridPosition);
            bool hasAdvancingTile = false;
            int bestFallbackCell = -1;
            int bestFallbackPathDist = int.MaxValue;
            float bestFallbackEuclidDist = float.MaxValue;

            for (int i = 0; i < reach.count; i++)
            {
                int cell = reach.tiles[i];
                Vector2Int tile = state.ToPosition(cell);
                int pathDist = distMap[cell];
                float euclidDist = Vector2Int.Distance(tile, targetEnemy.gridPosition);

                if (bestFallbackCell < 0 || pathDist < bestFallbackPathDist ||
                    (pathDist == bestFallbackPathDist && euclidDist < bestFallbackEuclidDist))
                {
                    bestFallbackCell = cell;
                    bestFallbackPathDist = pathDist;
                    bestFallbackEuclidDist = euclidDist;
                }

                bool advancesAroundObstacles = (currentPathDist < int.MaxValue)
                    ? (pathDist < currentPathDist)
                    : (pathDist < int.MaxValue || euclidDist < currentEuclidDist);
                if (advancesAroundObstacles)
                {
                    AddMove(candidates, active, tile, reach.steps[cell], -Mathf.Min(pathDist, 1000));
                    hasAdvancingTile = true;
                }
            }

            // If temporarily congested by friendly/enemy units, keep the best repositioning tile
            if (!hasAdvancingTile && bestFallbackCell >= 0)
            {
                AddMove(candidates, active, state.ToPosition(bestFallbackCell), reach.steps[bestFallbackCell], 0f);
            }
        }

        /// <summary>
        /// Adds up to three distinct moves that pass up an attack: the safest tile, the best trade-off between
        /// safety and staying close, and for shooters the tile with the best next shot for the danger taken.
        /// </summary>
        private static void AddRepositionCandidates(VirtualBattleState state, VirtualStackState active, int enemyPlayerIndex, ReachMap reach, float[] threatMap, ActionBuffer candidates)
        {
            float ownHealth = Mathf.Max(1, active.TotalHealth);
            float ownPower = active.Power;
            bool canShoot = active.CanShoot;

            Vector2Int safest = active.gridPosition, staging = active.gridPosition, firing = active.gridPosition;
            float bestSafety = float.NegativeInfinity, bestStaging = float.NegativeInfinity, bestFiring = float.NegativeInfinity;

            for (int i = 0; i < reach.count; i++)
            {
                Vector2Int tile = state.ToPosition(reach.tiles[i]);
                float danger = Mathf.Min(1f, threatMap[reach.tiles[i]] / ownHealth);
                float nearest = float.MaxValue;
                float bestShot = 0f;
                bool isBlocked = false;
                foreach (var enemy in state.stacks)
                {
                    if (enemy.IsDead || enemy.IsObject || enemy.playerIndex != enemyPlayerIndex || enemy.IsHiddenFrom(active.playerIndex)) continue;
                    nearest = Mathf.Min(nearest, Vector2Int.Distance(tile, enemy.gridPosition));
                    if (canShoot)
                    {
                        isBlocked |= VirtualBattleState.AreAdjacent(tile, active.isLarge, enemy.gridPosition, enemy.isLarge);
                        int damage = Mathf.Min(enemy.TotalHealth, state.CalculateRangedDamage(active, enemy, tile));
                        bestShot = Mathf.Max(bestShot, (float)damage / Mathf.Max(1, enemy.maxHealth) * enemy.aiValuePerUnit);
                    }
                }

                Consider(tile, -danger + nearest * 0.001f, ref safest, ref bestSafety);
                Consider(tile, -danger - nearest * 0.05f, ref staging, ref bestStaging);
                if (canShoot && !isBlocked) Consider(tile, bestShot - danger * ownPower, ref firing, ref bestFiring);
            }

            if (safest != active.gridPosition) AddReposition(active, safest, reach.steps[state.ToCell(safest)], 2, candidates);
            if (staging != active.gridPosition && staging != safest) AddReposition(active, staging, reach.steps[state.ToCell(staging)], 0, candidates);
            if (firing != active.gridPosition && firing != safest && firing != staging) AddReposition(active, firing, reach.steps[state.ToCell(firing)], 1, candidates);
        }

        private static void Consider(Vector2Int tile, float value, ref Vector2Int bestTile, ref float bestValue)
        {
            if (value <= bestValue) return;
            bestValue = value;
            bestTile = tile;
        }

        private static void AddReposition(VirtualStackState active, Vector2Int tile, int tilesWalked, float orderValue, ActionBuffer candidates)
        {
            // allowKitingWhenAttackAvailable may already have added this tile
            if (candidates.ContainsMoveTo(tile)) return;
            AddMove(candidates, active, tile, tilesWalked, orderValue).isHoldingBack = true;
        }
    }
}
