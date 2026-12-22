using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace HommClone.AI
{
    public enum MinimaxActionType
    {
        RangedAttack,
        MeleeAttack,
        MoveOnly,
        Defend
    }

    public class MinimaxAction
    {
        public MinimaxActionType actionType;
        public int activeStackId;
        public int targetStackId;
        public Vector2Int destinationTile;
        public float score;
        public int searchDepthReached;

        // Move ordering: higher class first, then higher value, then generation order
        internal int orderClass;
        internal float orderValue;
        internal int orderIndex;
    }

    public class MinimaxSettings
    {
        public float maxThinkingTimeSeconds = 2.0f;
        public int maxDepth = 6;
        public float weightKillShot = 25f;    // 25% bonus of killed stack power
        public float weightBlockShooters = 15f; // 15% power boost for blocking shooters

        // Root action nudges, as fractions of the acting stack's own power. Attack/defend values are deliberately
        // tiny tie-breakers: simulated casualties decide whether an attack is worth making.
        public float attackTieBreaker = 0.02f;
        public float defendPenalty = 0.02f;
        public float sacrificePenalty = 0.25f; // Dying to a retaliation costs the enemy no turn, unlike being hunted down
        public float advancePerTile = 0.03f;
        public float threatenedTilePenalty = 0.02f;
        public float refuseToAdvancePenalty = 1.5f; // No attack available: keep closing in so battles always progress

        // Holding back gets less attractive the longer the AI goes without attacking, which breaks stand-offs
        public int passiveTurns = 0;
        public float impatiencePerPassiveTurn = 0.1f;
        public bool allowKitingWhenAttackAvailable = false;
    }

    /// <summary>
    /// Search engine implementing Iterative Deepening Minimax with Alpha-Beta pruning,
    /// time-budget controls, and tactical Danger Zone candidate tile selection.
    /// </summary>
    public static class MinimaxSearchEngine
    {
        private sealed class SearchContext
        {
            public int aiPlayerIndex;
            public MinimaxSettings settings;
            public Grid.GridManager gridManager;
            public Stopwatch stopwatch;
            public long timeBudgetMs;

            public bool IsOutOfTime => stopwatch.ElapsedMilliseconds >= timeBudgetMs;
        }

        public static MinimaxAction FindBestAction(VirtualBattleState initialState, int activeStackId, MinimaxSettings settings, Grid.GridManager gridManager)
        {
            if (settings == null) settings = new MinimaxSettings();

            VirtualStackState activeStack = initialState.GetStackById(activeStackId);
            if (activeStack == null || activeStack.IsDead) return null;

            SearchContext context = new SearchContext
            {
                aiPlayerIndex = activeStack.playerIndex,
                settings = settings,
                gridManager = gridManager,
                stopwatch = Stopwatch.StartNew(),
                timeBudgetMs = (long)(settings.maxThinkingTimeSeconds * 1000f)
            };

            List<MinimaxAction> candidates = GenerateCandidateActions(initialState, activeStack, gridManager, settings);
            if (candidates.Count == 0) return null;

            Dictionary<MinimaxAction, float> bonuses = CalculateRootBonuses(initialState, activeStack, candidates, settings);
            Dictionary<MinimaxAction, float> depthScores = new Dictionary<MinimaxAction, float>(candidates.Count);

            MinimaxAction bestAction = candidates[0];
            int maxDepthReached = 0;

            // Iterative Deepening
            for (int depth = 1; depth <= settings.maxDepth && !context.IsOutOfTime; depth++)
            {
                MinimaxAction bestDepthAction = null;
                float maxDepthScore = float.NegativeInfinity;
                depthScores.Clear();

                foreach (var cand in candidates)
                {
                    // The bonus is added after the child search, so the window is shifted by it to keep pruning exact
                    float bonus = bonuses[cand];
                    float score = EvaluateAction(initialState, cand, depth, maxDepthScore - bonus, float.PositiveInfinity, context) + bonus;
                    if (context.IsOutOfTime) break;

                    depthScores[cand] = score;
                    if (score > maxDepthScore)
                    {
                        maxDepthScore = score;
                        bestDepthAction = cand;
                    }
                }

                // An unfinished iteration is discarded: its scores are not comparable
                if (depthScores.Count < candidates.Count || bestDepthAction == null) break;

                bestAction = bestDepthAction;
                maxDepthReached = depth;
                foreach (var cand in candidates) cand.score = depthScores[cand];

                // Search the best line first in the next iteration, then the rest by descending score
                candidates.Sort((a, b) =>
                {
                    if (a == b) return 0;
                    if (a == bestDepthAction) return -1;
                    if (b == bestDepthAction) return 1;
                    int byScore = b.score.CompareTo(a.score);
                    return byScore != 0 ? byScore : a.orderIndex.CompareTo(b.orderIndex);
                });
            }

            context.stopwatch.Stop();
            LogCandidates(initialState, activeStack, candidates, bestAction, maxDepthReached, context.stopwatch.ElapsedMilliseconds);

            bestAction.searchDepthReached = maxDepthReached;
            return bestAction;
        }

        private static void LogCandidates(VirtualBattleState state, VirtualStackState activeStack, List<MinimaxAction> candidates, MinimaxAction bestAction, int depthReached, long elapsedMs)
        {
            string debugMsg = $"<b>[Minimax AI Engine]</b> Unit: <b>{activeStack.name}</b> | Depth Reached: <b>{depthReached}</b> ({elapsedMs} ms)\n";
            debugMsg += "<b>Evaluated Candidate Actions</b> (pruned actions show an upper bound):\n";

            foreach (var cand in candidates)
            {
                string targetName = "None";
                if (cand.targetStackId != 0)
                {
                    var tStack = state.GetStackById(cand.targetStackId);
                    if (tStack != null) targetName = tStack.name;
                }

                string isChosen = (cand == bestAction) ? " <color=yellow>* SELECTED *</color>" : "";
                debugMsg += $"- <b>{cand.actionType}</b> | Target: {targetName} | Tile: {cand.destinationTile} | Score: <b>{cand.score:F1}</b>{isChosen}\n";
            }

            UnityEngine.Debug.Log(debugMsg);
        }

        /// <summary>
        /// Value of taking an action. A Fear Attack that may or may not trigger is averaged over both outcomes.
        /// </summary>
        private static float EvaluateAction(VirtualBattleState state, MinimaxAction action, int depth, float alpha, float beta, SearchContext context)
        {
            float fearChance = 0f;
            if (action.actionType == MinimaxActionType.MeleeAttack)
            {
                fearChance = VirtualBattleState.GetFearChance(state.GetStackById(action.activeStackId), state.GetStackById(action.targetStackId));
            }

            if (fearChance <= 0f || fearChance >= 1f)
            {
                return EvaluateOutcome(state, action, fearChance >= 1f, depth, alpha, beta, context);
            }

            // An average cannot be cut off by a bound on one of its parts, so both outcomes use a full window
            float feared = EvaluateOutcome(state, action, true, depth, float.NegativeInfinity, float.PositiveInfinity, context);
            float steady = EvaluateOutcome(state, action, false, depth, float.NegativeInfinity, float.PositiveInfinity, context);
            return fearChance * feared + (1f - fearChance) * steady;
        }

        private static float EvaluateOutcome(VirtualBattleState state, MinimaxAction action, bool fearTriggers, int depth, float alpha, float beta, SearchContext context)
        {
            VirtualBattleState nextState = state.Clone();
            ApplyActionToVirtualState(nextState, action, fearTriggers);
            return SearchDepth(nextState, depth - 1, alpha, beta, context);
        }

        /// <summary>
        /// Fail-soft alpha-beta. Whoever is next on the ATB timeline acts, so either side may move several times in a row.
        /// </summary>
        private static float SearchDepth(VirtualBattleState state, int depth, float alpha, float beta, SearchContext context)
        {
            if (depth <= 0 || context.IsOutOfTime || !state.HasLivingStacks(1) || !state.HasLivingStacks(2))
            {
                return state.Evaluate(context.aiPlayerIndex, context.settings);
            }

            VirtualStackState activeStack = state.AdvanceToNextTurn();
            bool isMaximizing = activeStack.playerIndex == context.aiPlayerIndex;
            float best = isMaximizing ? float.NegativeInfinity : float.PositiveInfinity;

            foreach (var action in GenerateCandidateActions(state, activeStack, context.gridManager, context.settings))
            {
                float eval = EvaluateAction(state, action, depth, alpha, beta, context);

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
            out int[,] bestDistMap)
        {
            nearestEnemy = null;
            bestDistMap = null;
            int bestPathDist = int.MaxValue;
            float bestEuclidDist = float.MaxValue;

            if (state == null || mover == null) return;

            foreach (var enemy in state.stacks)
            {
                if (enemy == null || enemy.IsDead || enemy.playerIndex != enemyPlayerIndex) continue;

                int[,] distMap = state.BuildObstacleDistanceMapToEnemy(mover, enemy);
                int pathDist = VirtualBattleState.QueryDistance(distMap, mover.gridPosition);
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
        private static Dictionary<MinimaxAction, float> CalculateRootBonuses(VirtualBattleState state, VirtualStackState active, List<MinimaxAction> candidates, MinimaxSettings settings)
        {
            int enemyPlayerIndex = (active.playerIndex == 1) ? 2 : 1;
            float enemyPower = 0f;
            bool aiHasShooters = false;
            bool enemyHasShooters = false;
            foreach (var s in state.stacks)
            {
                if (s == null || s.IsDead) continue;
                bool canShoot = s.isRanged && s.currentAmmo > 0;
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

            bool hasAttack = candidates.Exists(c => c.actionType == MinimaxActionType.MeleeAttack || c.actionType == MinimaxActionType.RangedAttack);
            VirtualStackState moveTarget = null;
            int[,] moveDistMap = null;
            HashSet<Vector2Int> threatMap = null;
            if (candidates.Exists(c => c.actionType == MinimaxActionType.MoveOnly))
            {
                FindNearestEnemyWithDistanceMap(state, active, enemyPlayerIndex, out moveTarget, out moveDistMap);
                threatMap = state.CalculateEnemyThreatMap(active.playerIndex);
            }

            Dictionary<MinimaxAction, float> bonuses = new Dictionary<MinimaxAction, float>(candidates.Count);
            foreach (var action in candidates)
            {
                float fraction = 0f;
                switch (action.actionType)
                {
                    case MinimaxActionType.RangedAttack:
                    case MinimaxActionType.MeleeAttack:
                        // Between equal trades, prefer the higher-offense target
                        float offense = Mathf.Min(1f, state.GetStackById(action.targetStackId).attack * 0.05f);
                        fraction = settings.attackTieBreaker * (1f + offense) - settings.sacrificePenalty * GetRetaliationDeathChance(state, action);
                        break;

                    case MinimaxActionType.MoveOnly:
                        fraction = settings.advancePerTile * GetAdvanceDistance(active, action.destinationTile, moveTarget, moveDistMap);
                        if (threatMap.Contains(action.destinationTile)) fraction -= settings.threatenedTilePenalty;
                        break;

                    case MinimaxActionType.Defend:
                        fraction = -settings.defendPenalty - settings.impatiencePerPassiveTurn * settings.passiveTurns;
                        if (!hasAttack)
                        {
                            // Standing still is worst when only the enemy can shoot
                            fraction = -settings.refuseToAdvancePenalty * (!aiHasShooters && enemyHasShooters ? 2f : 1f);
                        }
                        break;
                }
                bonuses[action] = fraction * ownShare;
            }
            return bonuses;
        }

        /// <summary>
        /// Chance that a melee attacker is wiped out by the retaliation to its own attack.
        /// </summary>
        private static float GetRetaliationDeathChance(VirtualBattleState state, MinimaxAction action)
        {
            if (action.actionType != MinimaxActionType.MeleeAttack) return 0f;

            VirtualBattleState outcome = state.Clone();
            ApplyActionToVirtualState(outcome, action, false);
            if (!outcome.GetStackById(action.activeStackId).IsDead) return 0f;

            return 1f - VirtualBattleState.GetFearChance(state.GetStackById(action.activeStackId), state.GetStackById(action.targetStackId));
        }

        private static float GetAdvanceDistance(VirtualStackState mover, Vector2Int destination, VirtualStackState target, int[,] distMap)
        {
            if (target == null) return 0f;

            int pathDistBefore = VirtualBattleState.QueryDistance(distMap, mover.gridPosition);
            int pathDistAfter = VirtualBattleState.QueryDistance(distMap, destination);
            if (pathDistBefore < int.MaxValue && pathDistAfter < int.MaxValue)
            {
                return Mathf.Max(0, pathDistBefore - pathDistAfter); // Obstacle-aware path progress
            }

            return Mathf.Max(0f, Vector2Int.Distance(mover.gridPosition, target.gridPosition) - Vector2Int.Distance(destination, target.gridPosition));
        }

        private static bool IsAdjacentFootprint(VirtualStackState attacker, Vector2Int attackerOrigin, VirtualStackState target)
        {
            if (attacker == null || target == null) return false;
            List<Vector2Int> attackerTiles = new List<Vector2Int> { attackerOrigin };
            if (attacker.isLarge)
            {
                attackerTiles.Add(new Vector2Int(attackerOrigin.x + 1, attackerOrigin.y));
                attackerTiles.Add(new Vector2Int(attackerOrigin.x, attackerOrigin.y + 1));
                attackerTiles.Add(new Vector2Int(attackerOrigin.x + 1, attackerOrigin.y + 1));
            }

            foreach (var posA in attackerTiles)
            {
                foreach (var posB in target.GetOccupiedTiles())
                {
                    if (Mathf.Abs(posA.x - posB.x) <= 1 && Mathf.Abs(posA.y - posB.y) <= 1)
                    {
                        return true;
                    }
                }
            }
            return false;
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
                // Move first to destination tile if different
                active.gridPosition = action.destinationTile;
                if (target != null && !target.IsDead)
                {
                    state.SimulateMeleeAttack(active, target, fearTriggers);
                }
            }
            else if (action.actionType == MinimaxActionType.MoveOnly)
            {
                active.gridPosition = action.destinationTile;
            }
            else if (action.actionType == MinimaxActionType.Defend)
            {
                active.Defend(VirtualBattleState.DefendDefenseBonus);
            }

            // Every action ends the turn with an empty ATB bar
            active.atb = 0f;
        }

        private static bool IsBlocked(VirtualBattleState state, VirtualStackState shooter)
        {
            int enemyPlayerIndex = (shooter.playerIndex == 1) ? 2 : 1;
            foreach (var pos in shooter.GetOccupiedTiles())
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        Vector2Int neighbor = new Vector2Int(pos.x + dx, pos.y + dy);
                        VirtualStackState occ = state.GetStackAt(neighbor);
                        if (occ != null && !occ.IsDead && occ.playerIndex == enemyPlayerIndex)
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// Generates pruned candidate actions including Ranged, Melee, Defend, and Kiting / Safe Approach tiles.
        /// </summary>
        private static List<MinimaxAction> GenerateCandidateActions(VirtualBattleState state, VirtualStackState activeStack, Grid.GridManager gridManager, MinimaxSettings settings)
        {
            List<MinimaxAction> candidates = new List<MinimaxAction>();
            if (activeStack == null || activeStack.IsDead) return candidates;

            int enemyPlayerIndex = (activeStack.playerIndex == 1) ? 2 : 1;

            // Query actual grid reachability (handles obstacles, unit speed, and 2x2 large footprints)
            Dictionary<Vector2Int, List<Vector2Int>> reachableTiles = null;
            if (gridManager != null)
            {
                reachableTiles = gridManager.GetReachableTiles(activeStack.gridPosition, activeStack.speed, activeStack.isFlying, activeStack.isLarge);
            }
            else if (state != null)
            {
                // Pure C# Virtual Grid Reachability fallback when running on background async thread!
                var vReachable = state.GetReachableTiles(activeStack);
                reachableTiles = new Dictionary<Vector2Int, List<Vector2Int>>();
                foreach (var kvp in vReachable)
                {
                    reachableTiles[kvp.Key] = new List<Vector2Int>();
                }
            }

            // 1. Ranged Attack Options (if shooter, has ammo, and NOT blocked by adjacent enemies)
            if (activeStack.isRanged && activeStack.currentAmmo > 0 && !IsBlocked(state, activeStack))
            {
                foreach (var enemy in state.stacks)
                {
                    if (enemy != null && !enemy.IsDead && enemy.playerIndex == enemyPlayerIndex)
                    {
                        candidates.Add(new MinimaxAction
                        {
                            actionType = MinimaxActionType.RangedAttack,
                            activeStackId = activeStack.id,
                            targetStackId = enemy.id,
                            destinationTile = activeStack.gridPosition
                        });
                    }
                }
            }

            // 2. Melee Attack Options (ONLY from tiles that are actually REACHABLE this turn or current standing tile)
            int minOffset = activeStack.isLarge ? -2 : -1;
            int maxOffset = 1;

            foreach (var enemy in state.stacks)
            {
                if (enemy == null || enemy.IsDead || enemy.playerIndex != enemyPlayerIndex) continue;

                // Find adjacent attack-from positions for 1x1 or 2x2 footprints
                foreach (var tTile in enemy.GetOccupiedTiles())
                {
                    for (int dx = minOffset; dx <= maxOffset; dx++)
                    {
                        for (int dy = minOffset; dy <= maxOffset; dy++)
                        {
                            if (dx == 0 && dy == 0) continue;
                            Vector2Int attackFrom = new Vector2Int(tTile.x + dx, tTile.y + dy);

                            if (attackFrom.x >= 0 && attackFrom.x < state.gridWidth && attackFrom.y >= 0 && attackFrom.y < state.gridHeight)
                            {
                                // CRITICAL SAFETY CHECK: Tile MUST be reachable this turn OR be our current position
                                bool isReachable = (attackFrom == activeStack.gridPosition) || (reachableTiles != null && reachableTiles.ContainsKey(attackFrom));
                                if (!isReachable) continue;

                                bool canOccupy = state.CanOccupy(activeStack, attackFrom);
                                bool isAdjacent = IsAdjacentFootprint(activeStack, attackFrom, enemy);

                                if (canOccupy && isAdjacent)
                                {
                                    // Avoid adding duplicate actions for same target and origin
                                    if (!candidates.Exists(c => c.actionType == MinimaxActionType.MeleeAttack && c.targetStackId == enemy.id && c.destinationTile == attackFrom))
                                    {
                                        candidates.Add(new MinimaxAction
                                        {
                                            actionType = MinimaxActionType.MeleeAttack,
                                            activeStackId = activeStack.id,
                                            targetStackId = enemy.id,
                                            destinationTile = attackFrom
                                        });
                                    }
                                }
                            }
                        }
                    }
                }
            }

            // 3. Safe Approach / Kiting Tiles (ONLY if no direct attack available, OR allowKitingWhenAttackAvailable is true)
            bool hasAttackAvailable = candidates.Exists(c => c.actionType == MinimaxActionType.MeleeAttack || c.actionType == MinimaxActionType.RangedAttack);
            if (!hasAttackAvailable || (settings != null && settings.allowKitingWhenAttackAvailable))
            {
                FindNearestEnemyWithDistanceMap(state, activeStack, enemyPlayerIndex, out VirtualStackState targetEnemy, out int[,] distMap);

                if (targetEnemy != null && reachableTiles != null)
                {
                    int currentPathDist = VirtualBattleState.QueryDistance(distMap, activeStack.gridPosition);
                    float currentEuclidDist = Vector2Int.Distance(activeStack.gridPosition, targetEnemy.gridPosition);

                    int moveCandidatesAdded = 0;
                    bool hasFallbackTile = false;
                    Vector2Int bestFallbackTile = activeStack.gridPosition;
                    int bestFallbackPathDist = int.MaxValue;
                    float bestFallbackEuclidDist = float.MaxValue;

                    foreach (var candidateTile in reachableTiles.Keys)
                    {
                        if (candidateTile == activeStack.gridPosition) continue;

                        if (!state.CanOccupy(activeStack, candidateTile)) continue;

                        int candPathDist = VirtualBattleState.QueryDistance(distMap, candidateTile);
                        float candEuclidDist = Vector2Int.Distance(candidateTile, targetEnemy.gridPosition);

                        bool isBetterFallback = !hasFallbackTile ||
                            (candPathDist < bestFallbackPathDist) ||
                            (candPathDist == bestFallbackPathDist && candEuclidDist < bestFallbackEuclidDist);
                        if (isBetterFallback)
                        {
                            hasFallbackTile = true;
                            bestFallbackTile = candidateTile;
                            bestFallbackPathDist = candPathDist;
                            bestFallbackEuclidDist = candEuclidDist;
                        }

                        bool advancesAroundObstacles = (currentPathDist < int.MaxValue)
                            ? (candPathDist < currentPathDist)
                            : (candPathDist < int.MaxValue || candEuclidDist < currentEuclidDist);

                        if (advancesAroundObstacles)
                        {
                            candidates.Add(new MinimaxAction
                            {
                                actionType = MinimaxActionType.MoveOnly,
                                activeStackId = activeStack.id,
                                destinationTile = candidateTile,
                                orderValue = -Mathf.Min(candPathDist, 1000)
                            });
                            moveCandidatesAdded++;
                        }
                    }

                    // If temporarily congested by friendly/enemy units, keep the best repositioning tile
                    if (moveCandidatesAdded == 0 && hasFallbackTile)
                    {
                        candidates.Add(new MinimaxAction
                        {
                            actionType = MinimaxActionType.MoveOnly,
                            activeStackId = activeStack.id,
                            destinationTile = bestFallbackTile
                        });
                    }
                }
            }

            // 4. Defend Action Option
            candidates.Add(new MinimaxAction
            {
                actionType = MinimaxActionType.Defend,
                activeStackId = activeStack.id,
                destinationTile = activeStack.gridPosition
            });

            SortForPruning(state, activeStack, candidates);
            return candidates;
        }

        /// <summary>
        /// Orders candidates so strong replies are searched first and cut off the rest:
        /// kills, then shots, then melee (by power removed), then moves (closest first), then Defend.
        /// </summary>
        private static void SortForPruning(VirtualBattleState state, VirtualStackState activeStack, List<MinimaxAction> candidates)
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                MinimaxAction action = candidates[i];
                action.orderIndex = i;

                if (action.actionType == MinimaxActionType.MoveOnly)
                {
                    action.orderClass = 1;
                }
                else if (action.actionType != MinimaxActionType.Defend)
                {
                    bool isShot = action.actionType == MinimaxActionType.RangedAttack;
                    VirtualStackState target = state.GetStackById(action.targetStackId);
                    int damage = isShot
                        ? VirtualBattleState.CalculateRangedDamage(activeStack, target)
                        : VirtualBattleState.CalculateMeleeDamage(activeStack, target);
                    int targetHealth = target.TotalHealth;

                    action.orderClass = damage >= targetHealth ? 4 : (isShot ? 3 : 2);
                    action.orderValue = (float)Mathf.Min(damage, targetHealth) / Mathf.Max(1, target.maxHealth) * target.aiValuePerUnit;
                }
            }

            candidates.Sort((a, b) =>
            {
                int result = b.orderClass.CompareTo(a.orderClass);
                if (result == 0) result = b.orderValue.CompareTo(a.orderValue);
                return result != 0 ? result : a.orderIndex.CompareTo(b.orderIndex);
            });
        }
    }
}
