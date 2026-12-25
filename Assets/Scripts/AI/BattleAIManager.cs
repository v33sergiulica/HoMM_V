using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using HommClone.Grid;
using HommClone.Creatures;
using HommClone.Turns;
using HommClone.Interaction;
using HommClone.Spells;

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
        [SerializeField] private bool allowKitingWhenAttackAvailable = false;
        [Tooltip("Actions simulated per turn in a battle with a fixed seed. A time limit would make the AI depend on how fast the computer is.")]
        [SerializeField] private int seededSearchActions = 200000;
        public bool AIEnabled => aiEnabled;

        [Header("Utility Score Balancing Weights (100-Scale), only used without minimax")]
        [SerializeField] private float baseAttackUtility = 100f;
        [SerializeField] private float weightDealtDamageMultiplier = 1.0f;
        [SerializeField] private float weightRetaliationPenalty = -5.0f;
        [SerializeField] private float weightKillShot = 25.0f;
        [SerializeField] private float weightBlockShooters = 15.0f;

        private TurnManager _turnManager;
        private BattleInteractionManager _interactionManager;
        private GridManager _gridManager;
        private Coroutine _aiTurnCoroutine;
        private bool _autoCombatForPlayer1 = false;
        private bool _aiActionCommitted = false;
        private int _aiTurnToken = 0;
        private readonly int[] _passiveTurns = new int[3]; // Per player index: turns spent holding back since that side last attacked
        private readonly HashSet<CreatureStack> _waitedStacks = new HashSet<CreatureStack>(); // Waited on their last AI turn, so they must act now

        public bool IsAutoCombatEnabled => _autoCombatForPlayer1;

        public bool IsAutoCombatAllowed()
        {
            if (!aiEnabled) return false;

            var net = Network.GameNetManager.Instance;
            if (net != null && net.IsConnected) return false;

            var setup = BattleSetupManager.Instance ?? FindFirstObjectByType<BattleSetupManager>();
            if (setup != null)
            {
                if (setup.CurrentState != BattleSetupManager.SetupState.Combat) return false;
                if (setup.IsPVP) return false;
            }
            else
            {
                var gdm = World.GameDataManager.Instance;
                if (gdm != null && gdm.isPvPBattle && gdm.gameMode != World.GameDataManager.GameMode.QuickDuel)
                {
                    return false;
                }
            }

            return true;
        }

        public bool IsPlayerControlledByAI(int playerIndex)
        {
            if (!IsAutoCombatAllowed()) return false;
            return (playerIndex == 2) || (playerIndex == 1 && _autoCombatForPlayer1);
        }

        public void SetAutoCombatForPlayer1(bool enabled)
        {
            if (!IsAutoCombatAllowed())
            {
                _autoCombatForPlayer1 = false;
                return;
            }

            bool wasEnabled = _autoCombatForPlayer1;
            _autoCombatForPlayer1 = enabled;

            if (_turnManager == null) _turnManager = FindFirstObjectByType<TurnManager>();
            if (_interactionManager == null) _interactionManager = FindFirstObjectByType<BattleInteractionManager>();
            var uiManager = FindFirstObjectByType<UI.BattleUIManager>();

            if (_autoCombatForPlayer1)
            {
                if (_interactionManager != null)
                {
                    _interactionManager.CancelSpellTargeting();
                    _interactionManager.CancelAbilityTargeting();
                }
                if (uiManager != null)
                {
                    uiManager.HideSpellBook();
                }

                if (!wasEnabled)
                {
                    UI.BattleUIManager.LogCombatEvent($"<color={UI.MedievalUITheme.HexGold}>Auto-Combat enabled</color> for Player 1.");
                }

                if (_turnManager != null &&
                    _turnManager.ActiveUnit != null &&
                    !_turnManager.ActiveUnit.IsDead &&
                    IsPlayerControlledByAI(_turnManager.ActiveUnit.PlayerIndex) &&
                    _aiTurnCoroutine == null &&
                    !_aiActionCommitted &&
                    (_interactionManager == null || !_interactionManager.IsBusy))
                {
                    _aiTurnCoroutine = StartCoroutine(PlayAITurnCoroutine());
                }
            }
            else if (wasEnabled)
            {
                UI.BattleUIManager.LogCombatEvent($"<color={UI.MedievalUITheme.HexMuted}>Auto-Combat disabled</color> -- manual control will resume.");
            }

            if (uiManager != null)
            {
                uiManager.RefreshUI();
            }
        }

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
            if (_turnManager == null) _turnManager = FindFirstObjectByType<TurnManager>();
            if (_interactionManager == null) _interactionManager = FindFirstObjectByType<BattleInteractionManager>();

            if (_turnManager == null || _turnManager.ActiveUnit == null)
            {
                _autoCombatForPlayer1 = false;
                return;
            }

            if (!IsAutoCombatAllowed())
            {
                _autoCombatForPlayer1 = false;
                return;
            }

            if (_turnManager.ActiveUnit is CreatureStack { ActsOnItsOwn: true }) return;

            // Trigger AI for Player 2 (always in PvE) or Player 1 (when Auto-Combat is enabled)
            if (IsPlayerControlledByAI(_turnManager.ActiveUnit.PlayerIndex) && !_turnManager.ActiveUnit.IsDead)
            {
                if (_aiActionCommitted || _aiTurnCoroutine != null) return;
                _aiTurnCoroutine = StartCoroutine(PlayAITurnCoroutine());
            }
        }

        private void ClearTurnExecutionState(int turnToken)
        {
            if (_aiTurnToken == turnToken)
            {
                _aiActionCommitted = false;
                _aiTurnCoroutine = null;
                if (_interactionManager != null)
                {
                    _interactionManager.IsBusy = false;
                }
            }
        }

        private void FinishAITurn(int turnToken, bool waited = false)
        {
            ClearTurnExecutionState(turnToken);
            if (_turnManager != null)
            {
                if (waited) _turnManager.ExecuteAIWait();
                else _turnManager.ExecuteAction();
            }
        }

        private void AbortBeforeCommit(int turnToken)
        {
            ClearTurnExecutionState(turnToken);
            var uiManager = FindFirstObjectByType<UI.BattleUIManager>();
            if (uiManager != null)
            {
                uiManager.RefreshUI();
            }
        }

        private IEnumerator PlayAITurnCoroutine()
        {
            int turnToken = ++_aiTurnToken;
            _aiActionCommitted = false;

            // Lock interaction manager so the player cannot click during AI thinking/moving
            if (_interactionManager != null)
            {
                _interactionManager.IsBusy = true;
            }

            try
            {
                // Brief natural delay (snappier when P1 Auto-Combat is active); abort immediately if toggled OFF
                float thinkDelay = _autoCombatForPlayer1 ? 0.45f : 1.0f;
                float elapsed = 0f;
                while (elapsed < thinkDelay)
                {
                    ITimelineParticipant pendingUnit = _turnManager != null ? _turnManager.ActiveUnit : null;
                    if (pendingUnit == null || pendingUnit.IsDead || !IsPlayerControlledByAI(pendingUnit.PlayerIndex))
                    {
                        AbortBeforeCommit(turnToken);
                        yield break;
                    }
                    elapsed += Time.deltaTime;
                    yield return null;
                }

                ITimelineParticipant activeUnit = _turnManager != null ? _turnManager.ActiveUnit : null;
                if (activeUnit == null || activeUnit.IsDead || !IsPlayerControlledByAI(activeUnit.PlayerIndex))
                {
                    AbortBeforeCommit(turnToken);
                    yield break;
                }

                int actingPlayerIndex = activeUnit.PlayerIndex;

                if (activeUnit is Heroes.Hero hero)
                {
                    Debug.Log($"[AI Hero] Thinking for active Hero: {hero.Name} (Player {actingPlayerIndex})...");
                    MinimaxAction heroAction = null;
                    if (useMinimax)
                    {
                        yield return StartCoroutine(SearchBestActionCoroutine(BuildVirtualBattleState(), hero.GetInstanceID(), actingPlayerIndex, result => heroAction = result));

                        // Auto-Combat may have been switched off while the search was running
                        if (hero == null || !ReferenceEquals(_turnManager.ActiveUnit, hero) || !IsPlayerControlledByAI(hero.PlayerIndex))
                        {
                            AbortBeforeCommit(turnToken);
                            yield break;
                        }
                    }

                    _aiActionCommitted = true;
                    yield return StartCoroutine(ExecuteHeroActionCoroutine(hero, heroAction));
                    FinishAITurn(turnToken);
                    yield break;
                }

                CreatureStack activeStack = activeUnit as CreatureStack;
                if (activeStack == null || activeStack.IsDead || !IsPlayerControlledByAI(activeStack.PlayerIndex))
                {
                    AbortBeforeCommit(turnToken);
                    yield break;
                }

                Debug.Log($"[AI] Thinking for active stack: {activeStack.gameObject.name} (Player {actingPlayerIndex})...");

                // 1. Gather all active opposing stacks
                List<CreatureStack> enemies = _turnManager.ActiveStacks.FindAll(stack => stack != null && !stack.IsDead && stack.PlayerIndex != actingPlayerIndex);

                if (enemies.Count == 0)
                {
                    Debug.Log("[AI] No active enemies found.");
                    _aiActionCommitted = true;
                    FinishAITurn(turnToken);
                    yield break;
                }

                // --- MINIMAX SEARCH ENGINE INTEGRATION (ASYNC NON-BLOCKING THREAD) ---
                if (useMinimax)
                {
                    MinimaxAction bestMinimaxAction = null;
                    yield return StartCoroutine(SearchBestActionCoroutine(BuildVirtualBattleState(), activeStack.GetInstanceID(), actingPlayerIndex, result => bestMinimaxAction = result));

                    // If player toggled Auto-Combat OFF while Minimax was thinking on P1's turn, hand back manual control cleanly
                    if (activeStack == null || activeStack.IsDead || !ReferenceEquals(_turnManager.ActiveUnit, activeStack) || !IsPlayerControlledByAI(activeStack.PlayerIndex))
                    {
                        AbortBeforeCommit(turnToken);
                        yield break;
                    }

                    if (bestMinimaxAction != null)
                    {
                        _aiActionCommitted = true;
                        if (bestMinimaxAction.IsAttack) _passiveTurns[actingPlayerIndex] = 0;
                        else if (bestMinimaxAction.isHoldingBack) _passiveTurns[actingPlayerIndex]++;

                        bool isWaiting = bestMinimaxAction.actionType == MinimaxActionType.Wait;
                        if (isWaiting)
                        {
                            _waitedStacks.Add(activeStack);
                        }
                        else
                        {
                            _waitedStacks.Remove(activeStack);
                            yield return StartCoroutine(ExecuteMinimaxActionCoroutine(activeStack, bestMinimaxAction));
                        }
                        FinishAITurn(turnToken, isWaiting);
                        yield break;
                    }
                }

                // Re-check before committing utility fallback action
                if (activeStack == null || activeStack.IsDead || !ReferenceEquals(_turnManager.ActiveUnit, activeStack) || !IsPlayerControlledByAI(activeStack.PlayerIndex))
                {
                    AbortBeforeCommit(turnToken);
                    yield break;
                }

                enemies.RemoveAll(enemy => enemy.IsHiddenFrom(actingPlayerIndex));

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

                // 4. Execute Chosen Action (sequentially so animations finish cleanly before releasing IsBusy)
                _aiActionCommitted = true;
                if (bestAction != null)
                {
                    Debug.Log($"[AI] Chosen action: {bestAction.actionType} (Utility Score: {bestAction.score:F1}) against {(bestAction.target != null ? bestAction.target.gameObject.name : "None")}");

                    switch (bestAction.actionType)
                    {
                        case AIActionType.RangedAttack:
                            activeStack.LastAction = CreatureStack.StackLastActionType.Attack;
                            yield return StartCoroutine(activeStack.RangedAttackCoroutine(bestAction.target, null));
                            break;

                        case AIActionType.MeleeAttack:
                            activeStack.LastAction = CreatureStack.StackLastActionType.Attack;
                            List<Vector2Int> path = reachable[bestAction.moveTile];
                            if (path != null && path.Count > 0)
                            {
                                yield return StartCoroutine(activeStack.MoveAlongPathCoroutine(path, null, bestAction.target));
                            }
                            if (activeStack != null && !activeStack.IsDead && bestAction.target != null && !bestAction.target.IsDead)
                            {
                                yield return StartCoroutine(activeStack.MeleeAttackCoroutine(bestAction.target, null));
                            }
                            break;

                        case AIActionType.MoveOnly:
                            List<Vector2Int> movePath = reachable[bestAction.moveTile];
                            if (movePath != null && movePath.Count > 0)
                            {
                                activeStack.LastAction = CreatureStack.StackLastActionType.Move;
                                yield return StartCoroutine(activeStack.MoveAlongPathCoroutine(movePath, null));
                            }
                            else
                            {
                                activeStack.LastAction = CreatureStack.StackLastActionType.Defend;
                                activeStack.ApplyDefendBonus(VirtualBattleState.DefendDefenseBonus);
                            }
                            break;

                        case AIActionType.Defend:
                        default:
                            activeStack.LastAction = CreatureStack.StackLastActionType.Defend;
                            activeStack.ApplyDefendBonus(VirtualBattleState.DefendDefenseBonus);
                            break;
                    }
                }
                else
                {
                    Debug.LogWarning("[AI] Failed to determine best action, defaulting to Defend.");
                    activeStack.LastAction = CreatureStack.StackLastActionType.Defend;
                    activeStack.ApplyDefendBonus(VirtualBattleState.DefendDefenseBonus);
                }

                FinishAITurn(turnToken);
            }
            finally
            {
                ClearTurnExecutionState(turnToken);
            }
        }

        private float EvaluateRangedScore(CreatureStack active, CreatureStack enemy)
        {
            active.GetDamageEstimation(enemy, isMelee: false, out int minDmg, out int maxDmg, out int minKills, out int maxKills);
            float avgDmg = (minDmg + maxDmg) / 2f;

            // Large base boost for attacking, and damage scaled by target's design power value
            float score = baseAttackUtility + avgDmg * weightDealtDamageMultiplier * (GetWorth(enemy.Data) / 100f);

            // Add killshot bonus
            if (minKills >= enemy.Count)
            {
                score += weightKillShot;
            }

            return score;
        }

        private float EvaluateMeleeScore(CreatureStack active, CreatureStack enemy, Vector2Int standPosition)
        {
            active.GetDamageEstimation(enemy, isMelee: true, out int minDmg, out int maxDmg, out int minKills, out int maxKills, standPosition);
            float avgDmg = (minDmg + maxDmg) / 2f;

            // Large base boost for attacking, and damage scaled by target's design power value
            float score = baseAttackUtility + avgDmg * weightDealtDamageMultiplier * (GetWorth(enemy.Data) / 100f);

            if (minKills >= enemy.Count)
            {
                score += weightKillShot;
            }

            // Retaliation penalty (respects Unlimited Retaliation, No Enemy Retaliation, and guaranteed Fear Attack)
            bool guaranteedFearCancel = active.Data != null &&
                                        active.Data.HasFearAttack &&
                                        !enemy.IsImmuneToMindMagic &&
                                        active.Data.GetFearAttackTriggerChance() >= 0.99f;
            int tilesWalked = Mathf.Abs(standPosition.x - active.GridPosition.x) + Mathf.Abs(standPosition.y - active.GridPosition.y);
            if (!guaranteedFearCancel && enemy.CanRetaliateAgainst(active, tilesWalked))
            {
                enemy.GetDamageEstimation(active, isMelee: true, out int retMin, out int retMax, out int retKills, out int retMaxKills);
                float avgRetDmg = (retMin + retMax) / 2f;
                
                score += avgRetDmg * weightRetaliationPenalty * (GetWorth(active.Data) / 100f);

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
            score += (GetWorth(targetEnemy.Data) / 500f);

            // Penalty for choosing to stand still if not already in range, encouraging progress
            if (tilePos == active.GridPosition)
            {
                score -= 15f;
            }

            return score;
        }

        /// <summary>
        /// Runs the search on a background thread, so the UI and camera stay responsive.
        /// Reports null if the search found nothing or failed. The caller builds the snapshot, because an error
        /// inside a nested coroutine would leave the turn waiting forever with input locked.
        /// </summary>
        private IEnumerator SearchBestActionCoroutine(VirtualBattleState initialState, int activeId, int playerIndex, System.Action<MinimaxAction> onResult)
        {
            var gameData = World.GameDataManager.Instance;
            bool isSeeded = gameData != null && gameData.ChallengeRngSeed != 0;
            // The weights are not set here: their defaults are what the Battle Lab tests, and values saved in a scene would hide them
            MinimaxSettings settings = new MinimaxSettings
            {
                maxThinkingTimeSeconds = this.maxThinkingTimeSeconds,
                maxActions = isSeeded ? Mathf.Max(1, seededSearchActions) : 0,
                passiveTurns = _passiveTurns[playerIndex],
                allowKitingWhenAttackAvailable = this.allowKitingWhenAttackAvailable
            };

            var search = System.Threading.Tasks.Task.Run(() => MinimaxSearchEngine.FindBestAction(initialState, activeId, settings));
            while (!search.IsCompleted)
            {
                yield return null;
            }

            if (search.IsFaulted) Debug.LogError($"[AI Minimax Async Exception] {search.Exception.GetBaseException()}");
            onResult(search.IsFaulted ? null : search.Result);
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

            var gameData = World.GameDataManager.Instance;
            VirtualBattleState vState = new VirtualBattleState
            {
                usesMorale = gameData == null || gameData.RollsMorale
            };
            bool isBalanced = gameData != null && gameData.IsBalancedBattle;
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
                    bool hasFear = stack.Data != null && stack.Data.HasFearAttack;
                    float fearChance = hasFear ? stack.Data.GetFearAttackTriggerChance() : 0f;
                    vState.stacks.Add(new VirtualStackState
                    {
                        id = stack.GetInstanceID(),
                        name = stack.Name,
                        playerIndex = stack.PlayerIndex,
                        homePlayer = stack.HomePlayer,
                        gridPosition = stack.GridPosition,
                        count = stack.Count,
                        initialCount = stack.Count,
                        startingCount = stack.StartingCount,
                        currentHealth = stack.CurrentHealth,
                        bonusHealth = stack.BonusHealth,
                        currentAmmo = stack.CurrentAmmo,
                        maxHealth = stack.MaxHealth,
                        originalHealth = stack.Data.MaxHealth,
                        healthLoss = stack.HealthLoss,
                        conjuredBy = stack.ConjuredBy,
                        blastDamage = stack.BlastDamage,
                        frags = stack.Frags,
                        tier = stack.Data.Tier,
                        isSummoned = stack.IsSummoned,
                        casterLevel = stack.CasterLevel,
                        isNeutral = stack.IsNeutral,
                        traits = stack.Traits,
                        ownTraits = stack.IsPhantom ? stack.Data.Traits | CreatureTrait.Incorporeal : stack.Data.Traits,
                        abilities = stack.CombatAbilities,
                        attack = stack.AttackBeforeAuras,
                        defense = stack.DefenseBeforeAuras,
                        speed = stack.SpeedBeforeRoots,
                        initiative = stack.TakesTurns ? stack.Initiative : 0f,
                        atb = stack.ATB,
                        defendBonus = stack.ExpiringDefenseBonus,
                        minDamage = stack.MinDamage,
                        maxDamage = stack.MaxDamage,
                        luck = stack.Luck,
                        isBalanced = isBalanced,
                        steadyMorale = isBalanced ? stack.Morale : 0,
                        luckDamageMultiplier = isBalanced ? 1f : CombatRules.GetExpectedLuckMultiplier(stack.Luck),
                        moraleBeforeAura = stack.MoraleBeforeAura,
                        deathStarePenalty = stack.Data.GetDeathStareMoralePenalty(),
                        isGoodMoraleTurn = stack.HasHadGoodMoraleExtraTurn,
                        hasJustWaited = _waitedStacks.Contains(stack),
                        isRanged = stack.Data.IsRanged,
                        isFlying = stack.Data.IsFlying,
                        isLarge = stack.IsLarge,
                        hasMoved = stack.HasMoved,
                        hasPendingManaRaid = stack.HasPendingManaRaid,
                        hasRetaliatedThisRound = stack.HasRetaliatedThisRound,
                        retaliationsSinceTurn = stack.RetaliationsSinceTurn,
                        hasUnlimitedRetaliation = stack.Data.HasUnlimitedRetaliation,
                        isRooted = stack.IsRooted,
                        hasStandYourGround = stack.HasHeroSpecialPerk("stand_your_ground"),
                        tilesWalked = stack.TilesWalked,
                        hasNoEnemyRetaliation = stack.HasNoEnemyRetaliation,
                        hasFearAttack = hasFear,
                        fearTriggerChance = fearChance,
                        aiValuePerUnit = stack.IsPhantom ? VirtualBattleState.GetPhantomWorth(GetWorth(stack.Data)) : GetWorth(stack.Data),
                        creatureType = stack.Data,
                        weeklyGrowth = stack.Data.WeeklyGrowth,
                        spells = stack.IsSpellCaster ? BuildVirtualSpells(stack, stack.Spells, stack.GetMasteryForSpell) : null,
                        maxMana = stack.IsSpellCaster ? stack.MaxMana : 0,
                        currentMana = stack.IsSpellCaster ? stack.CurrentMana : 0,
                        initiativeBeforeEffects = stack.UnlimitedInitiative,
                        ability = stack.Ability,
                        abilityUses = stack.AbilityUsesLeft,
                        isForestRaging = stack.IsForestRaging,
                        channelBonus = stack.ChannelBonus
                    });
                    AddActiveEffects(vState.stacks[vState.stacks.Count - 1], stack);
                    HideStack(vState, stack);
                }
            }
            AddRoots(vState);
            AddClouds(vState);

            foreach (var participant in _turnManager.ActiveParticipants)
            {
                if (participant is Heroes.Hero hero && hero != null)
                {
                    vState.heroes.Add(new VirtualStackState
                    {
                        id = hero.GetInstanceID(),
                        name = hero.Name,
                        isHero = true,
                        playerIndex = hero.PlayerIndex,
                        count = 1,
                        initialCount = 1,
                        currentHealth = 1,
                        maxHealth = 1,
                        attack = hero.Attack,
                        heroSpellPower = hero.SpellPower - CreatureStack.GetStrongestChannel(hero.PlayerIndex),
                        casterLevel = hero.CasterLevel,
                        knowledge = hero.Knowledge,
                        hasStandYourGround = hero.Data != null && hero.Data.HasUnlockedPerk("stand_your_ground"),
                        initiative = hero.Initiative,
                        initiativeBeforeEffects = hero.Initiative,
                        atb = hero.ATB,
                        spells = BuildVirtualSpells(hero, hero.Spells, hero.GetMasteryForSpell),
                        maxMana = hero.MaxMana,
                        currentMana = hero.CurrentMana
                    });
                }
            }
            foreach (var participant in _turnManager.ActiveParticipants)
            {
                if (participant is Heroes.Hero hero && hero != null) AddConjured(vState, hero, isBalanced);
            }
            vState.ReserveSlots();
            AddGroundFire(vState);
            AddMines(vState);
            return vState;
        }

        /// <summary>
        /// Converts a spell list, keeping its order so that MinimaxAction.spellIndex also points into the real list.
        /// </summary>
        private static VirtualSpell[] BuildVirtualSpells(ITimelineParticipant caster, List<Spell> spells, System.Func<Spell, SpellMastery> getMastery)
        {
            VirtualSpell[] result = new VirtualSpell[spells.Count];
            for (int i = 0; i < result.Length; i++)
            {
                Spell spell = spells[i];
                if (spell == null)
                {
                    result[i] = new VirtualSpell(); // An empty slot of the list keeps its place, but is never cast
                    continue;
                }
                result[i] = new VirtualSpell
                {
                    name = spell.SpellName,
                    kind = spell.EffectKind,
                    id = spell.Id,
                    mastery = getMastery(spell),
                    element = spell.Element,
                    shape = spell.Shape,
                    rider = spell is DamageSpell damaging ? damaging.GetRider(caster) : SpellRider.None,
                    isWeakened = caster is CreatureStack stack && stack.IsNeutral,
                    manaCost = spell.ManaCost,
                    level = spell.SpellLevel,
                    powerBonus = spell.GetPowerBonus(caster)
                };
            }
            return result;
        }

        /// <summary>
        /// Prepares what the hero's Summoning spells would call, with what the hero adds to it.
        /// </summary>
        private static void AddConjured(VirtualBattleState vState, Heroes.Hero hero, bool isBalanced)
        {
            VirtualStackState caster = vState.GetStackById(hero.GetInstanceID());
            var bonuses = new Heroes.HeroBattleModifiers();
            if (hero.Data != null) bonuses = Heroes.HeroBattleModifiers.FromHero(hero.Data);
            foreach (VirtualSpell spell in caster.spells)
            {
                if (spell.kind != SpellEffectKind.Summoning) continue;
                int spellPower = hero.SpellPower + spell.powerBonus;
                CreatureData data = ConjuredCreatures.Get(spell.id, spell.mastery, spellPower, hero.CasterLevel);
                if (data == null) continue;

                bool isObject = data.Traits.IsObject();
                bool isHive = spell.id == SpellId.SummonHive;
                int count = ConjuredCreatures.GetCount(spell.id, spell.mastery, spellPower);
                int luck = isObject ? 0 : bonuses.luckBonus;
                float initiative = isHive ? CombatRules.GetHiveInitiative(spell.mastery, spellPower) : data.Initiative;
                spell.conjured = new VirtualStackState
                {
                    name = data.CreatureName,
                    playerIndex = hero.PlayerIndex,
                    homePlayer = hero.PlayerIndex,
                    count = count,
                    initialCount = count,
                    startingCount = count,
                    currentHealth = data.MaxHealth,
                    maxHealth = data.MaxHealth,
                    originalHealth = data.MaxHealth,
                    currentAmmo = data.MaxAmmo,
                    tier = data.Tier,
                    isSummoned = true,
                    conjuredBy = spell.id,
                    blastDamage = spell.id == SpellId.ArcaneCrystal ? CombatRules.GetSummoningAmount(spell.id, spell.mastery, spellPower) : 0,
                    casterLevel = CombatRules.GetCreatureLevel(data.Tier, data.UpgradeRank > 0),
                    isNeutral = data.FactionType == Faction.Neutrals,
                    traits = data.Traits,
                    ownTraits = data.Traits,
                    abilities = data.CombatAbilities,
                    attack = data.Attack + (isObject ? 0 : bonuses.attackBonus),
                    defense = data.Defense + (isObject ? 0 : bonuses.defenseBonus),
                    speed = isObject ? 0 : data.Speed,
                    initiative = initiative,
                    initiativeBeforeEffects = initiative,
                    atb = isHive ? CombatRules.ExpectedHiveAtb : 0f,
                    minDamage = data.MinDamage,
                    maxDamage = data.MaxDamage,
                    luck = luck,
                    luckDamageMultiplier = isBalanced ? 1f : CombatRules.GetExpectedLuckMultiplier(luck),
                    moraleBeforeAura = isObject ? 0 : bonuses.moraleBonus,
                    isBalanced = isBalanced,
                    deathStarePenalty = data.GetDeathStareMoralePenalty(),
                    isRanged = data.IsRanged,
                    isFlying = data.IsFlying,
                    isLarge = data.Abilities != null && data.Abilities.Exists(ability => ability is LargeCreatureAbility),
                    hasStandYourGround = hero.Data != null && hero.Data.HasUnlockedPerk("stand_your_ground"),
                    hasUnlimitedRetaliation = data.HasUnlimitedRetaliation,
                    hasFearAttack = data.HasFearAttack,
                    fearTriggerChance = data.HasFearAttack ? data.GetFearAttackTriggerChance() : 0f,
                    aiValuePerUnit = GetWorth(data),
                    creatureType = data,
                    weeklyGrowth = data.WeeklyGrowth
                };
            }
        }

        /// <summary>
        /// The AI knows where its own mines are. That the enemy has some too must come as a surprise.
        /// </summary>
        private void AddMines(VirtualBattleState vState)
        {
            int player = _turnManager.ActiveUnit.PlayerIndex;
            MineField mines = _turnManager.Mines;
            bool hasOwn = mines != null && mines.GetTotalDamage(player) > 0;
            if (!hasOwn && !vState.heroes.Exists(hero => Knows(hero, SpellId.FireTrap))) return;
            vState.mines = new MineField(vState.gridWidth, vState.gridHeight);
            if (hasOwn) vState.mines.CopyFrom(mines, 3 - player);
        }

        private void AddRoots(VirtualBattleState vState)
        {
            foreach (CreatureStack held in _turnManager.ActiveStacks)
            {
                if (held == null || !held.IsEntangled) continue;
                VirtualStackState vStack = vState.GetStackById(held.GetInstanceID());
                foreach (CreatureStack treant in _turnManager.ActiveStacks)
                {
                    if (vStack != null && held.IsHeldBy(treant)) vStack.entanglers |= 1UL << vState.stacks.FindIndex(s => s.id == treant.GetInstanceID());
                }
            }
        }

        private void AddGroundFire(VirtualBattleState vState)
        {
            FireGround fire = _turnManager.FireGround;
            if (fire == null && !vState.stacks.Exists(s => s.abilities.Has(CombatAbility.LiquidFlame) || KnowsFirewall(s)) && !vState.heroes.Exists(KnowsFirewall)) return;
            vState.fire = new FireGround(vState.gridWidth, vState.gridHeight);
            if (fire != null) vState.fire.CopyFrom(fire);
        }

        private static bool KnowsFirewall(VirtualStackState caster) => Knows(caster, SpellId.Firewall);

        private static bool Knows(VirtualStackState caster, SpellId id)
        {
            return caster.spells != null && System.Array.Exists(caster.spells, spell => spell.id == id);
        }

        private void AddClouds(VirtualBattleState vState)
        {
            ThunderClouds clouds = _turnManager.Clouds;
            if (clouds == null && !vState.stacks.Exists(s => s.ability == ActivatedAbility.Stormcaller)) return;
            vState.clouds = new ThunderClouds();
            if (clouds != null) vState.clouds.CopyFrom(clouds);
        }

        /// <summary>
        /// Takes stacks that dive, or that the acting player cannot see, off the simulated board. The AI must not know
        /// more than a player would: where an invisible enemy stands, or where a diving one will strike.
        /// </summary>
        private void HideStack(VirtualBattleState vState, CreatureStack stack)
        {
            int player = _turnManager.ActiveUnit.PlayerIndex;
            if (!stack.IsHiddenFrom(player)) return;
            int index = vState.stacks.Count - 1;
            VirtualStackState vStack = vState.stacks[index];
            vStack.gridPosition = VirtualBattleState.GetPlaceOffBoard(index);
            vStack.isDiving = stack.IsDiving;
            vStack.isUnseen = !stack.IsDiving;
            vStack.diveOrigin = stack.DiveOrigin;
            vStack.diveTile = stack.PlayerIndex == player ? stack.DiveTile : CombatRules.OffBoard;
        }

        private static void AddActiveEffects(VirtualStackState vStack, CreatureStack stack)
        {
            foreach (var effect in stack.ActiveEffects)
            {
                int turns = Mathf.Max(1, effect.duration);
                var magic = new LastingMagic { amount = effect.amount, turns = turns, level = effect.casterLevel };
                vStack.initiativeBeforeEffects -= effect.initiativeChange;
                switch (effect.effectName)
                {
                    case CreatureStack.AsleepEffect:
                        vStack.FallAsleep(1f, turns);
                        break;
                    case CreatureStack.PoisonEffect:
                        vStack.poisonDamage = effect.damagePerTurn;
                        vStack.poisonTurns = turns;
                        break;
                    case CreatureStack.CrippledEffect:
                        vStack.woundSpeedLoss = stack.CrippledSpeedLoss;
                        vStack.woundPenalty = -effect.initiativeChange;
                        vStack.woundTurns = turns;
                        break;
                    case CreatureStack.FireMarkEffect:
                        vStack.fireMark = 1f;
                        vStack.fireMarkTurns = turns;
                        break;
                    case CreatureStack.ArmourBurnEffect:
                        vStack.armourBurn = 1f;
                        vStack.armourBurnTurns = turns;
                        vStack.armourBurnLevel = effect.casterLevel;
                        break;
                    case CreatureStack.FrostbiteEffect:
                        vStack.frostbite = effect.amount;
                        vStack.frostbiteLevel = effect.casterLevel;
                        break;
                    case CreatureStack.RageEffect:
                        vStack.rageTurns = turns;
                        break;
                    case CreatureStack.RoarEffect:
                        vStack.roarMorale = 1;
                        vStack.roarTurns = turns;
                        break;
                    case CreatureStack.DashEffect:
                        vStack.dashBonus = effect.initiativeChange;
                        vStack.dashTurns = turns;
                        break;
                    case CreatureStack.InvisibleEffect:
                        vStack.invisibleTurns = turns;
                        break;
                    case CreatureStack.FortuneEffect:
                        vStack.fortuneLuck = stack.FortuneLuck;
                        vStack.fortuneTurns = turns;
                        vStack.fortuneLevel = effect.casterLevel;
                        break;
                    case CreatureStack.BerserkEffect:
                        vStack.berserkShift = stack.BerserkShift;
                        break;
                    case CreatureStack.HasteEffect:
                        vStack.hasteBonus = effect.initiativeChange;
                        vStack.hasteTurns = turns;
                        vStack.hasteLevel = effect.casterLevel;
                        break;
                    case CreatureStack.SlowEffect:
                        vStack.slowPenalty = -effect.initiativeChange;
                        vStack.slowTurns = turns;
                        vStack.slowLevel = effect.casterLevel;
                        break;
                    case CreatureStack.ArcaneArmorEffect:
                        vStack.Shield(effect.shield, effect.amount, effect.casterLevel);
                        break;
                    case CreatureStack.StrengthEffect:
                        vStack.strength = magic;
                        break;
                    case CreatureStack.EnduranceEffect:
                        vStack.endurance = magic;
                        break;
                    case CreatureStack.MightEffect:
                        vStack.might = magic;
                        break;
                    case CreatureStack.DeflectionEffect:
                        vStack.deflection = magic;
                        break;
                    case CreatureStack.RegenerationEffect:
                        vStack.regeneration = magic;
                        break;
                    case CreatureStack.ImmunityEffect:
                        vStack.immunity = magic;
                        break;
                    case CreatureStack.WeaknessEffect:
                        vStack.weakness = magic;
                        break;
                    case CreatureStack.SorrowEffect:
                        vStack.sorrow = magic;
                        break;
                    case CreatureStack.VulnerabilityEffect:
                        vStack.vulnerability = magic;
                        break;
                    case CreatureStack.SufferingEffect:
                        vStack.suffering = magic;
                        break;
                    case CreatureStack.ConfusionEffect:
                        vStack.confusion = magic;
                        break;
                    case CreatureStack.DecayEffect:
                        vStack.decay = magic;
                        break;
                    case CreatureStack.VampirismEffect:
                        vStack.vampirism = magic;
                        break;
                    case CreatureStack.FrenzyEffect:
                        vStack.frenzyBonus = effect.amount;
                        vStack.frenzyTurns = turns;
                        break;
                    case CreatureStack.BlindnessEffect:
                        vStack.blindTurns = effect.turnsLeft;
                        vStack.isBlindedByExpert = effect.amount > 0;
                        vStack.blindLevel = effect.casterLevel;
                        break;
                    case CreatureStack.ControlEffect:
                        vStack.controlTurns = effect.turnsLeft;
                        vStack.controlPace = effect.amount;
                        vStack.controlLevel = effect.casterLevel;
                        vStack.controllerId = effect.caster is Object caster && caster != null ? caster.GetInstanceID() : 0;
                        break;
                }
            }
        }

        /// <summary>
        /// Plays the hero action picked by the search. Without a usable one, the hero strikes the stack
        /// that loses the most value to it, so the turn always ends.
        /// </summary>
        private IEnumerator ExecuteHeroActionCoroutine(Heroes.Hero hero, MinimaxAction action)
        {
            if (action != null && action.actionType == MinimaxActionType.CastSpell &&
                TryResolveCast(hero, hero.Spells, hero.CurrentMana, action, out Spell spell, out SpellAim aim))
            {
                yield return StartCoroutine(hero.CastSpellCoroutine(spell, aim, null));
                yield break;
            }

            CreatureStack target = action != null && action.actionType == MinimaxActionType.HeroStrike ? FindLiveStack(action.targetStackId) : null;
            if (target == null) target = ChooseHeroStrikeTarget(hero);
            if (target != null)
            {
                yield return StartCoroutine(hero.DirectAttackCoroutine(target, null));
            }
        }

        private static int GetWorth(CreatureData data) => CreatureWorth.Get(data.CreatureName, data.AIValue);

        private CreatureStack ChooseHeroStrikeTarget(Heroes.Hero hero)
        {
            CreatureStack best = null;
            float bestValue = float.NegativeInfinity;
            foreach (var stack in _turnManager.ActiveStacks)
            {
                if (stack == null || stack.IsDead || stack.PlayerIndex == hero.PlayerIndex || stack.IsHiddenFrom(hero.PlayerIndex) || !CombatRules.CanHeroStrike(stack.Traits)) continue;
                int maxHealth = stack.MaxHealth;
                int health = (stack.Count - 1) * maxHealth + stack.CurrentHealth;
                int damage = CombatRules.GetHeroStrikeDamage(hero.Attack, stack.Defense, stack.Frostbite);
                float value = (float)Mathf.Min(damage, health) / maxHealth * GetWorth(stack.Data);
                if (value > bestValue)
                {
                    bestValue = value;
                    best = stack;
                }
            }
            return best;
        }

        /// <summary>
        /// Looks up the real spell and aim of a cast, and checks that it can still be paid for and take effect.
        /// </summary>
        private bool TryResolveCast(ITimelineParticipant caster, List<Spell> spells, int currentMana, MinimaxAction action, out Spell spell, out SpellAim aim)
        {
            spell = action.spellIndex >= 0 && action.spellIndex < spells.Count ? spells[action.spellIndex] : null;
            aim = new SpellAim(FindLiveStack(action.targetStackId), action.targetTile, action.isTurned);
            return spell != null && currentMana >= spell.GetManaCost(caster) && spell.CanCastAt(caster, aim);
        }

        private CreatureStack FindLiveStack(int instanceId)
        {
            if (instanceId == 0) return null;
            foreach (var stack in _turnManager.ActiveStacks)
            {
                if (stack != null && !stack.IsDead && stack.GetInstanceID() == instanceId) return stack;
            }
            return null;
        }

        private IEnumerator ExecuteMinimaxActionCoroutine(CreatureStack activeStack, MinimaxAction action)
        {
            if (_gridManager == null)
            {
                _gridManager = FindFirstObjectByType<GridManager>();
            }

            CreatureStack targetStack = FindLiveStack(action.targetStackId);

            if (action.actionType == MinimaxActionType.CastSpell &&
                TryResolveCast(activeStack, activeStack.Spells, activeStack.CurrentMana, action, out Spell spell, out SpellAim aim))
            {
                activeStack.LastAction = CreatureStack.StackLastActionType.None;
                yield return StartCoroutine(activeStack.CastSpellCoroutine(spell, aim, null));
                yield break;
            }

            if (action.actionType == MinimaxActionType.UseAbility && activeStack.CanUseAbilityOn(targetStack, action.targetTile))
            {
                yield return StartCoroutine(activeStack.UseAbilityCoroutine(targetStack, action.targetTile, null));
                yield break;
            }

            if (action.actionType == MinimaxActionType.RangedAttack && targetStack != null && !targetStack.IsDead)
            {
                activeStack.LastAction = CreatureStack.StackLastActionType.Attack;
                yield return StartCoroutine(activeStack.RangedAttackCoroutine(targetStack, null));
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
                    activeStack.LastAction = CreatureStack.StackLastActionType.Attack;
                    yield return StartCoroutine(activeStack.MoveAlongPathCoroutine(path, null, targetStack));
                    if (activeStack != null && !activeStack.IsDead && targetStack != null && !targetStack.IsDead)
                    {
                        yield return StartCoroutine(activeStack.MeleeAttackCoroutine(targetStack, null));
                    }
                }
                else if (IsAdjacent(activeStack, targetStack))
                {
                    activeStack.LastAction = CreatureStack.StackLastActionType.Attack;
                    yield return StartCoroutine(activeStack.MeleeAttackCoroutine(targetStack, null));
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
                    activeStack.LastAction = CreatureStack.StackLastActionType.Move;
                    yield return StartCoroutine(activeStack.MoveAlongPathCoroutine(path, null));
                }
                else
                {
                    Debug.LogWarning($"[AI Safety] Move destination {action.destinationTile} failed live reachability for {activeStack.Name}; executing live approach/defend fallback.");
                    yield return StartCoroutine(ExecuteLiveApproachOrDefendFallbackCoroutine(activeStack, reachable, null));
                }
            }
            else // Defend
            {
                activeStack.LastAction = CreatureStack.StackLastActionType.Defend;
                activeStack.ApplyDefendBonus(VirtualBattleState.DefendDefenseBonus);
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
                    if (s != null && !s.IsDead && !s.IsObject && s.PlayerIndex != activeStack.PlayerIndex && !s.IsHiddenFrom(activeStack.PlayerIndex))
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
                activeStack.LastAction = CreatureStack.StackLastActionType.Move;
                yield return StartCoroutine(activeStack.MoveAlongPathCoroutine(bestPath, null));
            }
            else
            {
                activeStack.LastAction = CreatureStack.StackLastActionType.Defend;
                activeStack.ApplyDefendBonus(VirtualBattleState.DefendDefenseBonus);
            }
        }

        private bool IsFootprintClearLive(CreatureStack stack, Vector2Int origin)
        {
            return _gridManager != null && stack != null && _gridManager.LooksFree(origin, stack);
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
