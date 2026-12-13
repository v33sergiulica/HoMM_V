using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using HommClone.Grid;
using HommClone.Creatures;
using HommClone.Turns;
using HommClone.Interaction;

namespace HommClone.AI
{
    /// <summary>
    /// Evaluates and executes tactical combat decisions for Player 2's stacks
    /// using a customizable utility-based scoring model.
    /// </summary>
    public class BattleAIManager : MonoBehaviour
    {
        [Header("AI State")]
        [SerializeField] private bool aiEnabled = true;
        [SerializeField] private bool useMinimax = true;
        [SerializeField] private float maxThinkingTimeSeconds = 2.0f;
        [SerializeField] private float directAttackBonus = 15f;
        [SerializeField] private bool allowKitingWhenAttackAvailable = false;
        public bool AIEnabled => aiEnabled;

        [Header("Utility Score Balancing Weights (100-Scale)")]
        [SerializeField] private float baseAttackUtility = 100f;
        [SerializeField] private float weightDealtDamageMultiplier = 1.0f;
        [SerializeField] private float weightRetaliationPenalty = -5.0f;
        [SerializeField] private float weightKillShot = 25.0f;
        [SerializeField] private float weightBlockShooters = 15.0f;

        private TurnManager _turnManager;
        private BattleInteractionManager _interactionManager;
        private GridManager _gridManager;
        private Coroutine _aiTurnCoroutine;

        private enum AIActionType
        {
            RangedAttack,
            MeleeAttack,
            MoveOnly,
            Defend
        }

        private class AICandidateAction
        {
            public AIActionType actionType;
            public CreatureStack target;
            public Vector2Int moveTile;
            public float score;
        }

        private void Awake()
        {
            _turnManager = FindFirstObjectByType<TurnManager>();
            _interactionManager = FindFirstObjectByType<BattleInteractionManager>();
            _gridManager = FindFirstObjectByType<GridManager>();
        }

        private void OnEnable()
        {
            if (_turnManager != null)
            {
                _turnManager.OnTurnChanged += HandleTurnChanged;
            }
        }

        private void OnDisable()
        {
            if (_turnManager != null)
            {
                _turnManager.OnTurnChanged -= HandleTurnChanged;
            }
        }

        private void HandleTurnChanged()
        {
            if (!aiEnabled) return;
            if (_turnManager == null || _turnManager.ActiveUnit == null) return;

            // If it is Player 2's turn, trigger the AI decision loop after a delay
            if (_turnManager.ActiveUnit.PlayerIndex == 2 && !_turnManager.ActiveUnit.IsDead)
            {
                if (_aiTurnCoroutine != null) StopCoroutine(_aiTurnCoroutine);
                _aiTurnCoroutine = StartCoroutine(PlayAITurnCoroutine());
            }
        }

        private IEnumerator PlayAITurnCoroutine()
        {
            // Lock interaction manager so the player cannot click during AI thinking/moving
            if (_interactionManager != null)
            {
                _interactionManager.IsBusy = true;
            }

            // Wait 1.0 second to simulate natural decision-making and show the state
            yield return new WaitForSeconds(1.0f);

            ITimelineParticipant activeUnit = _turnManager.ActiveUnit;
            if (activeUnit == null || activeUnit.IsDead || activeUnit.PlayerIndex != 2)
            {
                if (_interactionManager != null) _interactionManager.IsBusy = false;
                yield break;
            }

            if (activeUnit is Heroes.Hero hero)
            {
                Debug.Log($"[AI Hero] Thinking for active Hero: {hero.Name} (Player 2)...");
                // Select a random enemy troop stack to strike directly
                var targets = _turnManager.ActiveStacks.Where(s => s.PlayerIndex == 1 && !s.IsDead).ToList();
                if (targets.Count > 0)
                {
                    CreatureStack target = targets[Random.Range(0, targets.Count)];
                    yield return StartCoroutine(hero.DirectAttackCoroutine(target, () =>
                    {
                        if (_interactionManager != null) _interactionManager.IsBusy = false;
                        _turnManager.ExecuteAction();
                    }));
                }
                else
                {
                    if (_interactionManager != null) _interactionManager.IsBusy = false;
                    _turnManager.ExecuteAction();
                }
                yield break;
            }

            CreatureStack activeStack = activeUnit as CreatureStack;
            if (activeStack == null || activeStack.IsDead || activeStack.PlayerIndex != 2)
            {
                if (_interactionManager != null) _interactionManager.IsBusy = false;
                yield break;
            }

            Debug.Log($"[AI] Thinking for active stack: {activeStack.gameObject.name} (Player 2)...");

            // 1. Gather all active enemies (Player 1)
            List<CreatureStack> enemies = new List<CreatureStack>();
            foreach (var stack in _turnManager.ActiveStacks)
            {
                if (stack != null && !stack.IsDead && stack.PlayerIndex == 1)
                {
                    enemies.Add(stack);
                }
            }

            if (enemies.Count == 0)
            {
                Debug.Log("[AI] No active enemies found.");
                if (_interactionManager != null) _interactionManager.IsBusy = false;
                _turnManager.ExecuteAction();
                yield break;
            }

            // --- MINIMAX SEARCH ENGINE INTEGRATION (ASYNC NON-BLOCKING THREAD) ---
            if (useMinimax)
            {
                VirtualBattleState initialState = BuildVirtualBattleState();
                MinimaxSettings settings = new MinimaxSettings
                {
                    maxThinkingTimeSeconds = this.maxThinkingTimeSeconds,
                    directAttackBonus = this.directAttackBonus,
                    weightKillShot = this.weightKillShot,
                    weightBlockShooters = this.weightBlockShooters,
                    weightRetaliationPenalty = this.weightRetaliationPenalty,
                    allowKitingWhenAttackAvailable = this.allowKitingWhenAttackAvailable
                };

                MinimaxAction bestMinimaxAction = null;
                bool isMinimaxCompleted = false;
                int activeStackId = activeStack.GetInstanceID();

                // Launch Minimax calculation asynchronously on background thread to keep UI & Camera 60 FPS responsive!
                System.Threading.Tasks.Task.Run(() =>
                {
                    try
                    {
                        bestMinimaxAction = MinimaxSearchEngine.FindBestAction(initialState, activeStackId, settings, null);
                    }
                    catch (System.Exception ex)
                    {
                        Debug.LogError($"[AI Minimax Async Exception] {ex.Message}");
                    }
                    finally
                    {
                        isMinimaxCompleted = true;
                    }
                });

                // Yield control to main Unity loop so player can pan camera, click UI & interact smoothly
                while (!isMinimaxCompleted)
                {
                    yield return null;
                }

                if (bestMinimaxAction != null)
                {
                    yield return StartCoroutine(ExecuteMinimaxActionCoroutine(activeStack, bestMinimaxAction));
                    yield break;
                }
            }

            // 2. Evaluate all candidate actions
            List<AICandidateAction> candidates = new List<AICandidateAction>();

            // Option A: Ranged Attack (if can shoot)
            if (activeStack.CanShoot())
            {
                foreach (var enemy in enemies)
                {
                    float score = EvaluateRangedScore(activeStack, enemy);
                    candidates.Add(new AICandidateAction
                    {
                        actionType = AIActionType.RangedAttack,
                        target = enemy,
                        score = score
                    });
                }
            }

            if (_gridManager == null)
            {
                _gridManager = FindFirstObjectByType<GridManager>();
            }

            // Option B: Melee Attack (from reachable adjacent tiles, supporting 1x1 and 2x2 footprints)
            var reachable = _gridManager.GetReachableTiles(
                activeStack.GridPosition,
                activeStack.Speed,
                activeStack.Data.IsFlying,
                activeStack.IsLarge
            );

            // Include current position in reachable tiles
            if (!reachable.ContainsKey(activeStack.GridPosition))
            {
                reachable[activeStack.GridPosition] = new List<Vector2Int>();
            }

            int minOffset = activeStack.IsLarge ? -2 : -1;
            foreach (var enemy in enemies)
            {
                HashSet<Vector2Int> seenAttackOrigins = new HashSet<Vector2Int>();
                foreach (var tTile in enemy.GetOccupiedTiles())
                {
                    for (int dx = minOffset; dx <= 1; dx++)
                    {
                        for (int dy = minOffset; dy <= 1; dy++)
                        {
                            if (dx == 0 && dy == 0) continue;
                            Vector2Int nPos = new Vector2Int(tTile.x + dx, tTile.y + dy);
                            if (!seenAttackOrigins.Add(nPos)) continue;
                            if (!reachable.ContainsKey(nPos)) continue;
                            if (!IsFootprintClearLive(activeStack, nPos)) continue;
                            if (!IsFootprintAdjacentToStack(nPos, activeStack.IsLarge, enemy)) continue;

                            float score = EvaluateMeleeScore(activeStack, enemy, nPos);
                            candidates.Add(new AICandidateAction
                            {
                                actionType = AIActionType.MeleeAttack,
                                target = enemy,
                                moveTile = nPos,
                                score = score
                            });
                        }
                    }
                }
            }

            // Option C: Pure Move (if we need to advance)
            foreach (var rPos in reachable.Keys)
            {
                if (!IsFootprintClearLive(activeStack, rPos))
                {
                    continue;
                }

                float score = EvaluateMoveOnlyScore(activeStack, rPos, enemies);
                candidates.Add(new AICandidateAction
                {
                    actionType = AIActionType.MoveOnly,
                    moveTile = rPos,
                    score = score
                });
            }

            // Option D: Defend (always a backup)
            candidates.Add(new AICandidateAction
            {
                actionType = AIActionType.Defend,
                score = 15f // Baseline utility
            });

            // 3. Select action with highest utility score
            AICandidateAction bestAction = null;
            float maxScore = float.MinValue;
            foreach (var cand in candidates)
            {
                if (cand.score > maxScore)
                {
                    maxScore = cand.score;
                    bestAction = cand;
                }
            }

            // 4. Execute Chosen Action
            if (bestAction != null)
            {
                Debug.Log($"[AI] Chosen action: {bestAction.actionType} (Utility Score: {bestAction.score:F1}) against {(bestAction.target != null ? bestAction.target.gameObject.name : "None")}");
                
                switch (bestAction.actionType)
                {
                    case AIActionType.RangedAttack:
                        yield return StartCoroutine(activeStack.RangedAttackCoroutine(bestAction.target, () =>
                        {
                            if (_interactionManager != null) _interactionManager.IsBusy = false;
                            _turnManager.ExecuteAction();
                        }));
                        break;

                    case AIActionType.MeleeAttack:
                        List<Vector2Int> path = reachable[bestAction.moveTile];
                        if (path.Count > 0)
                        {
                            yield return StartCoroutine(activeStack.MoveAlongPathCoroutine(path, () =>
                            {
                                StartCoroutine(activeStack.MeleeAttackCoroutine(bestAction.target, () =>
                                {
                                    if (_interactionManager != null) _interactionManager.IsBusy = false;
                                    _turnManager.ExecuteAction();
                                }));
                            }, bestAction.target));
                        }
                        else
                        {
                            yield return StartCoroutine(activeStack.MeleeAttackCoroutine(bestAction.target, () =>
                            {
                                if (_interactionManager != null) _interactionManager.IsBusy = false;
                                _turnManager.ExecuteAction();
                            }));
                        }
                        break;

                    case AIActionType.MoveOnly:
                        List<Vector2Int> movePath = reachable[bestAction.moveTile];
                        if (movePath.Count > 0)
                        {
                            yield return StartCoroutine(activeStack.MoveAlongPathCoroutine(movePath, () =>
                            {
                                if (_interactionManager != null) _interactionManager.IsBusy = false;
                                _turnManager.ExecuteAction();
                            }));
                        }
                        else
                        {
                            activeStack.ApplyDefendBonus(5);
                            if (_interactionManager != null) _interactionManager.IsBusy = false;
                            _turnManager.ExecuteAction();
                        }
                        break;

                    case AIActionType.Defend:
                    default:
                        activeStack.ApplyDefendBonus(5);
                        if (_interactionManager != null) _interactionManager.IsBusy = false;
                        _turnManager.ExecuteAction();
                        break;
                }
            }
            else
            {
                Debug.LogWarning("[AI] Failed to determine best action, defaulting to Defend.");
                activeStack.ApplyDefendBonus(5);
                if (_interactionManager != null) _interactionManager.IsBusy = false;
                _turnManager.ExecuteAction();
            }
        }

        private float EvaluateRangedScore(CreatureStack active, CreatureStack enemy)
        {
            active.GetDamageEstimation(enemy, isMelee: false, out int minDmg, out int maxDmg, out int minKills, out int maxKills);
            float avgDmg = (minDmg + maxDmg) / 2f;

            // Large base boost for attacking, and damage scaled by target's design power value
            float score = baseAttackUtility + avgDmg * weightDealtDamageMultiplier * (enemy.Data.AIValue / 100f);

            // Add killshot bonus
            if (minKills >= enemy.Count)
            {
                score += weightKillShot;
            }

            return score;
        }

        private float EvaluateMeleeScore(CreatureStack active, CreatureStack enemy, Vector2Int standPosition)
        {
            active.GetDamageEstimation(enemy, isMelee: true, out int minDmg, out int maxDmg, out int minKills, out int maxKills);
            float avgDmg = (minDmg + maxDmg) / 2f;

            // Ranged units suffer melee penalty
            if (active.Data.IsRanged)
            {
                avgDmg /= 2f;
            }

            // Large base boost for attacking, and damage scaled by target's design power value
            float score = baseAttackUtility + avgDmg * weightDealtDamageMultiplier * (enemy.Data.AIValue / 100f);

            if (minKills >= enemy.Count)
            {
                score += weightKillShot;
            }

            // Retaliation penalty
            if (!enemy.HasRetaliatedThisRound)
            {
                enemy.GetDamageEstimation(active, isMelee: true, out int retMin, out int retMax, out int retKills, out int retMaxKills);
                float avgRetDmg = (retMin + retMax) / 2f;
                
                score += avgRetDmg * weightRetaliationPenalty * (active.Data.AIValue / 100f);

                if (retKills >= active.Count)
                {
                    score -= 200f; // Extremely high penalty if retaliation wipes us
                }
            }

            // Blocking shooters bonus
            if (enemy.Data.IsRanged)
            {
                score += weightBlockShooters;
            }

            return score;
        }

        private float EvaluateMoveOnlyScore(CreatureStack active, Vector2Int tilePos, List<CreatureStack> enemies)
        {
            int minDistance = int.MaxValue;
            CreatureStack targetEnemy = null;

            foreach (var enemy in enemies)
            {
                int dist = GetGridDistance(tilePos, enemy.GridPosition);
                if (dist < minDistance)
                {
                    minDistance = dist;
                    targetEnemy = enemy;
                }
            }

            if (targetEnemy == null) return 0f;

            // Base score for moving starts high (e.g. 80) and decreases slightly with distance,
            // ensuring that moving closer is ALWAYS preferred over Defend (15) even at maximum distance (12).
            float score = 80f - minDistance * 3f;

            // Tiny weight for targeting higher value units
            score += (targetEnemy.Data.AIValue / 500f);

            // Penalty for choosing to stand still if not already in range, encouraging progress
            if (tilePos == active.GridPosition)
            {
                score -= 15f;
            }

            return score;
        }

        private int GetGridDistance(Vector2Int a, Vector2Int b)
        {
            return Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y));
        }

        private VirtualBattleState BuildVirtualBattleState()
        {
            if (_gridManager == null)
            {
                _gridManager = FindFirstObjectByType<GridManager>();
            }

            VirtualBattleState vState = new VirtualBattleState();
            if (_gridManager != null)
            {
                vState.gridWidth = _gridManager.Width;
                vState.gridHeight = _gridManager.Height;
                vState.obstacles = new bool[vState.gridWidth, vState.gridHeight];
                for (int x = 0; x < vState.gridWidth; x++)
                {
                    for (int y = 0; y < vState.gridHeight; y++)
                    {
                        Tile tile = _gridManager.GetTileAt(new Vector2Int(x, y));
                        vState.obstacles[x, y] = (tile != null && tile.IsObstacle);
                    }
                }
            }

            foreach (var stack in _turnManager.ActiveStacks)
            {
                if (stack != null && !stack.IsDead)
                {
                    bool noRangePen = stack.HasAbility<NoRangePenaltyAbility>();
                    vState.stacks.Add(new VirtualStackState
                    {
                        id = stack.GetInstanceID(),
                        name = stack.Name,
                        playerIndex = stack.PlayerIndex,
                        gridPosition = stack.GridPosition,
                        count = stack.Count,
                        currentHealth = stack.CurrentHealth,
                        currentAmmo = stack.CurrentAmmo,
                        maxHealth = stack.Data.MaxHealth,
                        attack = stack.Attack,
                        defense = stack.Defense,
                        speed = stack.Speed,
                        initiative = stack.Initiative,
                        minDamage = stack.Data.MinDamage,
                        maxDamage = stack.Data.MaxDamage,
                        isRanged = stack.Data.IsRanged,
                        isFlying = stack.Data.IsFlying,
                        isLarge = stack.IsLarge,
                        hasNoRangePenalty = noRangePen,
                        aiValuePerUnit = stack.Data.AIValue
                    });
                }
            }
            return vState;
        }

        private IEnumerator ExecuteMinimaxActionCoroutine(CreatureStack activeStack, MinimaxAction action)
        {
            if (_gridManager == null)
            {
                _gridManager = FindFirstObjectByType<GridManager>();
            }

            CreatureStack targetStack = null;
            if (action.targetStackId != 0)
            {
                foreach (var s in _turnManager.ActiveStacks)
                {
                    if (s != null && s.GetInstanceID() == action.targetStackId)
                    {
                        targetStack = s;
                        break;
                    }
                }
            }

            if (action.actionType == MinimaxActionType.RangedAttack && targetStack != null && !targetStack.IsDead)
            {
                yield return StartCoroutine(activeStack.RangedAttackCoroutine(targetStack, () =>
                {
                    if (_interactionManager != null) _interactionManager.IsBusy = false;
                    _turnManager.ExecuteAction();
                }));
            }
            else if (action.actionType == MinimaxActionType.MeleeAttack && targetStack != null && !targetStack.IsDead)
            {
                List<Vector2Int> path = null;
                var reachable = _gridManager.GetReachableTiles(activeStack.GridPosition, activeStack.Speed, activeStack.Data.IsFlying, activeStack.IsLarge);
                bool hasValidDestination = reachable != null &&
                    reachable.ContainsKey(action.destinationTile) &&
                    IsFootprintClearLive(activeStack, action.destinationTile);

                if (hasValidDestination)
                {
                    path = reachable[action.destinationTile];
                }

                if (path != null && path.Count > 0)
                {
                    yield return StartCoroutine(activeStack.MoveAlongPathCoroutine(path, () =>
                    {
                        StartCoroutine(activeStack.MeleeAttackCoroutine(targetStack, () =>
                        {
                            if (_interactionManager != null) _interactionManager.IsBusy = false;
                            _turnManager.ExecuteAction();
                        }));
                    }, targetStack));
                }
                else if (IsAdjacent(activeStack, targetStack))
                {
                    yield return StartCoroutine(activeStack.MeleeAttackCoroutine(targetStack, () =>
                    {
                        if (_interactionManager != null) _interactionManager.IsBusy = false;
                        _turnManager.ExecuteAction();
                    }));
                }
                else
                {
                    Debug.LogWarning($"[AI Safety] Target {targetStack.Name} destination {action.destinationTile} failed live reachability for {activeStack.Name}; executing live approach/defend fallback.");
                    yield return StartCoroutine(ExecuteLiveApproachOrDefendFallbackCoroutine(activeStack, reachable, targetStack));
                }
            }
            else if (action.actionType == MinimaxActionType.MoveOnly)
            {
                List<Vector2Int> path = null;
                var reachable = _gridManager.GetReachableTiles(activeStack.GridPosition, activeStack.Speed, activeStack.Data.IsFlying, activeStack.IsLarge);
                bool hasValidDestination = reachable != null &&
                    reachable.ContainsKey(action.destinationTile) &&
                    IsFootprintClearLive(activeStack, action.destinationTile);

                if (hasValidDestination)
                {
                    path = reachable[action.destinationTile];
                }

                if (path != null && path.Count > 0)
                {
                    yield return StartCoroutine(activeStack.MoveAlongPathCoroutine(path, () =>
                    {
                        if (_interactionManager != null) _interactionManager.IsBusy = false;
                        _turnManager.ExecuteAction();
                    }));
                }
                else
                {
                    Debug.LogWarning($"[AI Safety] Move destination {action.destinationTile} failed live reachability for {activeStack.Name}; executing live approach/defend fallback.");
                    yield return StartCoroutine(ExecuteLiveApproachOrDefendFallbackCoroutine(activeStack, reachable, null));
                }
            }
            else // Defend
            {
                activeStack.ApplyDefendBonus(5);
                if (_interactionManager != null) _interactionManager.IsBusy = false;
                _turnManager.ExecuteAction();
            }
        }

        private IEnumerator ExecuteLiveApproachOrDefendFallbackCoroutine(
            CreatureStack activeStack,
            Dictionary<Vector2Int, List<Vector2Int>> reachable,
            CreatureStack preferredTarget)
        {
            List<CreatureStack> scoreTargets = new List<CreatureStack>();
            if (preferredTarget != null && !preferredTarget.IsDead)
            {
                scoreTargets.Add(preferredTarget);
            }
            else if (_turnManager != null && _turnManager.ActiveStacks != null)
            {
                foreach (var s in _turnManager.ActiveStacks)
                {
                    if (s != null && !s.IsDead && s.PlayerIndex != activeStack.PlayerIndex)
                    {
                        scoreTargets.Add(s);
                    }
                }
            }

            List<Vector2Int> bestPath = null;
            float bestScore = float.NegativeInfinity;

            if (reachable != null && scoreTargets.Count > 0)
            {
                foreach (var kvp in reachable)
                {
                    if (kvp.Key == activeStack.GridPosition) continue;
                    if (kvp.Value == null || kvp.Value.Count == 0) continue;
                    if (!IsFootprintClearLive(activeStack, kvp.Key)) continue;

                    float score = EvaluateMoveOnlyScore(activeStack, kvp.Key, scoreTargets);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestPath = kvp.Value;
                    }
                }
            }

            if (bestPath != null && bestPath.Count > 0)
            {
                yield return StartCoroutine(activeStack.MoveAlongPathCoroutine(bestPath, () =>
                {
                    if (_interactionManager != null) _interactionManager.IsBusy = false;
                    _turnManager.ExecuteAction();
                }));
            }
            else
            {
                activeStack.ApplyDefendBonus(5);
                if (_interactionManager != null) _interactionManager.IsBusy = false;
                _turnManager.ExecuteAction();
            }
        }

        private bool IsFootprintClearLive(CreatureStack stack, Vector2Int origin)
        {
            if (_gridManager == null || stack == null) return false;
            if (stack.IsLarge)
            {
                return _gridManager.IsAreaClearForLarge(origin, stack);
            }

            Tile tile = _gridManager.GetTileAt(origin);
            if (tile == null || tile.IsObstacle) return false;

            CreatureStack occ = _gridManager.GetCreatureAt(origin);
            return occ == null || occ == stack;
        }

        private bool IsFootprintAdjacentToStack(Vector2Int origin, bool isLarge, CreatureStack target)
        {
            if (target == null) return false;
            int span = isLarge ? 1 : 0;
            List<Vector2Int> targetTiles = target.GetOccupiedTiles();
            for (int dx = 0; dx <= span; dx++)
            {
                for (int dy = 0; dy <= span; dy++)
                {
                    Vector2Int posA = new Vector2Int(origin.x + dx, origin.y + dy);
                    foreach (var posB in targetTiles)
                    {
                        if (Mathf.Abs(posA.x - posB.x) <= 1 && Mathf.Abs(posA.y - posB.y) <= 1)
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        private bool IsAdjacent(CreatureStack a, CreatureStack b)
        {
            if (a == null || b == null) return false;
            foreach (var posA in a.GetOccupiedTiles())
            {
                foreach (var posB in b.GetOccupiedTiles())
                {
                    if (Mathf.Abs(posA.x - posB.x) <= 1 && Mathf.Abs(posA.y - posB.y) <= 1)
                    {
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
