using System.Collections.Generic;
using UnityEngine;

namespace HommClone.AI
{
    /// <summary>
    /// Represents a lightweight virtual stack snapshot for AI simulation.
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
        public int attack;
        public int defense;
        public int speed;
        public float initiative;
        public float atb;
        public int defendBonus;   // Part of `defense` that expires at this stack's next turn start
        public int minDamage;
        public int maxDamage;
        public float luckDamageMultiplier = 1f; // Expected value of the Good/Bad Luck roll
        public bool isRanged;
        public bool isFlying;
        public bool isLarge;
        public bool hasNoRangePenalty;
        public bool hasRetaliatedThisRound;
        public bool hasUnlimitedRetaliation;
        public bool hasNoEnemyRetaliation;
        public bool isImmuneToMagic;
        public bool isImmuneToMindMagic;
        public bool hasFearAttack;
        public float fearTriggerChance;
        public int aiValuePerUnit;

        public bool IsDead => count <= 0;

        public bool CanRetaliateAgainst(VirtualStackState attacker)
        {
            if (IsDead || attacker == null || attacker.IsDead) return false;
            if (attacker.hasNoEnemyRetaliation) return false;
            return hasUnlimitedRetaliation || !hasRetaliatedThisRound;
        }

        public bool CanBeAffectedBySpell()
        {
            return !IsDead && !isImmuneToMagic;
        }

        public List<Vector2Int> GetOccupiedTiles()
        {
            List<Vector2Int> tiles = new List<Vector2Int> { gridPosition };
            if (isLarge)
            {
                tiles.Add(new Vector2Int(gridPosition.x + 1, gridPosition.y));
                tiles.Add(new Vector2Int(gridPosition.x, gridPosition.y + 1));
                tiles.Add(new Vector2Int(gridPosition.x + 1, gridPosition.y + 1));
            }
            return tiles;
        }

        public bool OccupiesTile(Vector2Int pos)
        {
            if (gridPosition == pos) return true;
            if (isLarge)
            {
                if (pos.x == gridPosition.x + 1 && pos.y == gridPosition.y) return true;
                if (pos.x == gridPosition.x && pos.y == gridPosition.y + 1) return true;
                if (pos.x == gridPosition.x + 1 && pos.y == gridPosition.y + 1) return true;
            }
            return false;
        }

        /// <summary>
        /// Stack power including the wounded top creature as a fraction, so chip damage has value.
        /// </summary>
        public float Power => IsDead ? 0f : (count - 1 + (float)currentHealth / Mathf.Max(1, maxHealth)) * aiValuePerUnit;

        public int TotalHealth => IsDead ? 0 : (count - 1) * maxHealth + currentHealth;

        /// <summary>
        /// Mirrors CreatureStack.OnTurnStart: retaliation is restored and defend bonuses expire.
        /// </summary>
        public void BeginTurn()
        {
            hasRetaliatedThisRound = false;
            defense -= defendBonus;
            defendBonus = 0;
        }

        public void Defend(int bonus)
        {
            defendBonus += bonus;
            defense += bonus;
        }

        public VirtualStackState Clone()
        {
            return (VirtualStackState)MemberwiseClone(); // Value-type and string fields only
        }

        public int CalculateRawDamage()
        {
            float avgDmg = (minDamage + maxDamage) / 2f;
            return Mathf.Max(1, Mathf.RoundToInt(avgDmg * count * luckDamageMultiplier));
        }

        public int CalculateRealDamage(int rawDamage, int opponentDefense)
        {
            float y = (opponentDefense - attack) / 100f;
            float multiplier = 1f;

            int tempRange = (int)(y * 100);
            switch (tempRange)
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
    /// Represents a dynamic virtual battlefield state used for Minimax simulation.
    /// </summary>
    public class VirtualBattleState
    {
        public const int DefendDefenseBonus = 5;

        public List<VirtualStackState> stacks = new List<VirtualStackState>();
        public int gridWidth = 10;
        public int gridHeight = 12;
        public bool[,] obstacles;

        public VirtualBattleState Clone()
        {
            VirtualBattleState clone = new VirtualBattleState
            {
                gridWidth = this.gridWidth,
                gridHeight = this.gridHeight,
                obstacles = this.obstacles // Shared immutable reference (zero GC allocation per node)
            };
            foreach (var s in this.stacks)
            {
                clone.stacks.Add(s.Clone());
            }
            return clone;
        }

        public bool IsObstacle(Vector2Int pos)
        {
            return IsObstacle(pos.x, pos.y);
        }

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

        public VirtualStackState GetStackAt(Vector2Int pos)
        {
            foreach (var s in stacks)
            {
                if (s != null && !s.IsDead && s.OccupiesTile(pos))
                {
                    return s;
                }
            }
            return null;
        }

        public VirtualStackState GetStackById(int id)
        {
            foreach (var s in stacks)
            {
                if (s != null && s.id == id) return s;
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
        /// Advances the ATB timeline to the next acting stack and starts its turn, using the same
        /// selection and tie-break rules as TurnManager.AdvanceTimeToNextTurn. Heroes are not simulated,
        /// which does not affect the relative order of the stacks.
        /// </summary>
        public VirtualStackState AdvanceToNextTurn()
        {
            float minTicks = float.MaxValue;
            VirtualStackState next = null;

            foreach (var s in stacks)
            {
                if (s == null || s.IsDead) continue;
                float ticksNeeded = (100f - s.atb) / s.initiative;

                if (ticksNeeded < minTicks)
                {
                    minTicks = ticksNeeded;
                    next = s;
                }
                else if (next != null && Mathf.Approximately(ticksNeeded, minTicks))
                {
                    if (s.initiative > next.initiative ||
                        (s.initiative == next.initiative && s.playerIndex < next.playerIndex))
                    {
                        next = s;
                    }
                }
            }

            if (next == null) return null;

            foreach (var s in stacks)
            {
                if (s != null && !s.IsDead) s.atb += s.initiative * minTicks;
            }
            next.atb = 100f;
            next.BeginTurn();
            return next;
        }

        /// <summary>
        /// Validates whether a stack (1x1 or 2x2 footprint) can legally occupy an origin tile on the grid
        /// without going out of bounds, overlapping an obstacle, or colliding with another stack.
        /// </summary>
        public bool CanOccupy(VirtualStackState stack, Vector2Int origin)
        {
            if (stack == null) return false;

            int span = stack.isLarge ? 1 : 0;
            for (int dx = 0; dx <= span; dx++)
            {
                int cx = origin.x + dx;
                if (cx < 0 || cx >= gridWidth) return false;

                for (int dy = 0; dy <= span; dy++)
                {
                    int cy = origin.y + dy;
                    if (cy < 0 || cy >= gridHeight) return false;
                    if (IsObstacle(cx, cy)) return false;

                    var occupant = GetStackAt(new Vector2Int(cx, cy));
                    if (occupant != null && occupant.id != stack.id)
                        return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Thread-safe pure-C# reverse 4-way BFS distance map from all obstacle-free adjacent
        /// attack-from origins around targetEnemy across the static obstacle grid.
        /// Uses Manhattan distance for flying movers. Returns int.MaxValue for unreachable cells.
        /// </summary>
        public int[,] BuildObstacleDistanceMapToEnemy(VirtualStackState mover, VirtualStackState targetEnemy)
        {
            int w = gridWidth;
            int h = gridHeight;
            int[,] distMap = new int[w, h];
            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < h; y++)
                {
                    distMap[x, y] = int.MaxValue;
                }
            }

            if (mover == null || targetEnemy == null || w <= 0 || h <= 0) return distMap;

            // Collect valid adjacent attack-from origins around the enemy footprint
            int totalCells = w * h;
            int[] qx = new int[totalCells];
            int[] qy = new int[totalCells];
            int head = 0;
            int tail = 0;

            int enemySpan = targetEnemy.isLarge ? 1 : 0;
            int moverSpan = mover.isLarge ? 1 : 0;
            int minOffset = mover.isLarge ? -2 : -1;

            for (int edx = 0; edx <= enemySpan; edx++)
            {
                int ex = targetEnemy.gridPosition.x + edx;
                for (int edy = 0; edy <= enemySpan; edy++)
                {
                    int ey = targetEnemy.gridPosition.y + edy;
                    for (int ox = minOffset; ox <= 1; ox++)
                    {
                        int ax = ex + ox;
                        if (ax < 0 || ax >= w) continue;
                        for (int oy = minOffset; oy <= 1; oy++)
                        {
                            int ay = ey + oy;
                            if (ay < 0 || ay >= h) continue;
                            if (distMap[ax, ay] == 0) continue;
                            if (!IsFootprintClearOfObstacles(ax, ay, mover.isLarge)) continue;

                            // Ensure mover footprint at (ax, ay) does not overlap targetEnemy footprint
                            bool overlapsEnemy =
                                ax <= targetEnemy.gridPosition.x + enemySpan &&
                                ax + moverSpan >= targetEnemy.gridPosition.x &&
                                ay <= targetEnemy.gridPosition.y + enemySpan &&
                                ay + moverSpan >= targetEnemy.gridPosition.y;
                            if (overlapsEnemy) continue;

                            distMap[ax, ay] = 0;
                            qx[tail] = ax;
                            qy[tail] = ay;
                            tail++;
                        }
                    }
                }
            }

            if (tail == 0) return distMap;

            if (mover.isFlying)
            {
                // Flyers pass over obstacles freely; compute minimum Manhattan distance to any valid landing seed
                for (int x = 0; x < w; x++)
                {
                    for (int y = 0; y < h; y++)
                    {
                        if (distMap[x, y] == 0) continue;
                        if (!IsFootprintClearOfObstacles(x, y, mover.isLarge)) continue;

                        int best = int.MaxValue;
                        for (int s = 0; s < tail; s++)
                        {
                            int d = System.Math.Abs(x - qx[s]) + System.Math.Abs(y - qy[s]);
                            if (d < best) best = d;
                        }
                        distMap[x, y] = best;
                    }
                }
                return distMap;
            }

            // Ground mover: 4-way cardinal reverse BFS around static obstacles respecting 1x1/2x2 clearance
            int[] dxs = { 1, -1, 0, 0 };
            int[] dys = { 0, 0, 1, -1 };

            while (head < tail)
            {
                int cx = qx[head];
                int cy = qy[head];
                head++;
                int nextDist = distMap[cx, cy] + 1;

                for (int i = 0; i < 4; i++)
                {
                    int nx = cx + dxs[i];
                    int ny = cy + dys[i];
                    if (nx < 0 || nx >= w || ny < 0 || ny >= h) continue;
                    if (distMap[nx, ny] <= nextDist) continue;
                    if (!IsFootprintClearOfObstacles(nx, ny, mover.isLarge)) continue;

                    distMap[nx, ny] = nextDist;
                    qx[tail] = nx;
                    qy[tail] = ny;
                    tail++;
                }
            }

            return distMap;
        }

        public static int QueryDistance(int[,] distMap, Vector2Int pos)
        {
            if (distMap == null) return int.MaxValue;
            if (pos.x < 0 || pos.y < 0 || pos.x >= distMap.GetLength(0) || pos.y >= distMap.GetLength(1))
                return int.MaxValue;
            return distMap[pos.x, pos.y];
        }

        /// <summary>
        /// Pure C# BFS calculating all reachable grid positions for a virtual stack.
        /// Thread-safe for async Minimax background execution.
        /// </summary>
        public Dictionary<Vector2Int, int> GetReachableTiles(VirtualStackState stack)
        {
            Dictionary<Vector2Int, int> reachable = new Dictionary<Vector2Int, int>();
            if (stack == null || stack.IsDead) return reachable;

            int maxDist = stack.speed;

            if (stack.isFlying)
            {
                // Flying unit logic: Manhattan distance
                for (int x = 0; x < gridWidth; x++)
                {
                    for (int y = 0; y < gridHeight; y++)
                    {
                        Vector2Int pos = new Vector2Int(x, y);
                        if (pos == stack.gridPosition) continue;
                        int dist = Mathf.Abs(pos.x - stack.gridPosition.x) + Mathf.Abs(pos.y - stack.gridPosition.y);
                        if (dist <= maxDist && CanOccupy(stack, pos))
                        {
                            reachable[pos] = dist;
                        }
                    }
                }
            }
            else
            {
                // Ground unit logic: 4 cardinal directions only
                Queue<Vector2Int> queue = new Queue<Vector2Int>();
                queue.Enqueue(stack.gridPosition);
                reachable[stack.gridPosition] = 0;

                Vector2Int[] cardinalDirs = new Vector2Int[]
                {
                    // Same order as GridManager.GetNeighbours, so equally good tiles are picked identically
                    new Vector2Int(-1, 0),
                    new Vector2Int(0, -1),
                    new Vector2Int(0, 1),
                    new Vector2Int(1, 0)
                };

                while (queue.Count > 0)
                {
                    Vector2Int current = queue.Dequeue();
                    int currentCost = reachable[current];

                    if (currentCost >= maxDist) continue;

                    foreach (var dir in cardinalDirs)
                    {
                        Vector2Int nextPos = current + dir;

                        if (nextPos.x >= 0 && nextPos.x < gridWidth && nextPos.y >= 0 && nextPos.y < gridHeight)
                        {
                            if (CanOccupy(stack, nextPos))
                            {
                                int newCost = currentCost + 1;
                                if (!reachable.ContainsKey(nextPos) || newCost < reachable[nextPos])
                                {
                                    reachable[nextPos] = newCost;
                                    queue.Enqueue(nextPos);
                                }
                            }
                        }
                    }
                }
            }

            return reachable;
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
                if (s.playerIndex == aiPlayerIndex)
                {
                    aiPower += power;

                    // Positional heuristic bonus for blocking enemy shooters vs danger zone penalty
                    if (!s.isRanged)
                    {
                        foreach (var other in stacks)
                        {
                            if (other != null && !other.IsDead && other.playerIndex != aiPlayerIndex && other.isRanged)
                            {
                                bool isAdjacent = false;
                                foreach (var posA in s.GetOccupiedTiles())
                                {
                                    foreach (var posB in other.GetOccupiedTiles())
                                    {
                                        if (Mathf.Abs(posA.x - posB.x) <= 1 && Mathf.Abs(posA.y - posB.y) <= 1)
                                        {
                                            isAdjacent = true;
                                            break;
                                        }
                                    }
                                    if (isAdjacent) break;
                                }

                                if (isAdjacent)
                                {
                                    // Bonus scaled by neutralizing the ENEMY SHOOTER's power!
                                    float shooterPower = other.Power;
                                    aiPower += shooterPower * (blockShootersWeight * 0.01f);
                                }
                                else
                                {
                                    // Shooter Full-Damage Danger Zone Penalty (distance <= 5 tiles)
                                    int dist = Mathf.Max(Mathf.Abs(s.gridPosition.x - other.gridPosition.x), Mathf.Abs(s.gridPosition.y - other.gridPosition.y));
                                    if (dist <= 5)
                                    {
                                        aiPower -= power * 0.05f; // Penalty for standing in full-damage ranged line without blocking
                                    }
                                }
                            }
                        }
                    }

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

            // Own losses only matter while the battle is undecided; a win must stay the best outcome
            if (enemyPower > 0f) enemyPower += lostAiPower;

            // 100-based Power Ratio Normalization (100 = equal power, 150 = 50% AI advantage, 75 = 25% AI disadvantage)
            float ratioScore = (aiPower / Mathf.Max(1f, enemyPower)) * 100f;
            return ratioScore;
        }

        /// <summary>
        /// Calculates all tiles threatened by opponent melee units on their next turn.
        /// </summary>
        public HashSet<Vector2Int> CalculateEnemyThreatMap(int aiPlayerIndex)
        {
            HashSet<Vector2Int> threatMap = new HashSet<Vector2Int>();
            foreach (var enemy in stacks)
            {
                if (enemy == null || enemy.IsDead || enemy.playerIndex == aiPlayerIndex) continue;

                // Expand reach around enemy based on their speed
                int reach = enemy.speed + 1;
                for (int x = enemy.gridPosition.x - reach; x <= enemy.gridPosition.x + reach; x++)
                {
                    for (int y = enemy.gridPosition.y - reach; y <= enemy.gridPosition.y + reach; y++)
                    {
                        if (x >= 0 && x < gridWidth && y >= 0 && y < gridHeight && !IsObstacle(x, y))
                        {
                            threatMap.Add(new Vector2Int(x, y));
                        }
                    }
                }
            }
            return threatMap;
        }

        /// <summary>
        /// Expected damage of a melee strike, including the 50% melee penalty for shooters.
        /// </summary>
        public static int CalculateMeleeDamage(VirtualStackState attacker, VirtualStackState target)
        {
            int rawDamage = attacker.CalculateRawDamage();
            if (attacker.isRanged)
            {
                rawDamage = Mathf.Max(1, rawDamage / 2);
            }
            return attacker.CalculateRealDamage(rawDamage, target.defense);
        }

        /// <summary>
        /// Expected damage of a shot, including the 50% penalty beyond 6 tiles.
        /// </summary>
        public static int CalculateRangedDamage(VirtualStackState attacker, VirtualStackState target)
        {
            int rawDamage = attacker.CalculateRawDamage();
            int distance = Mathf.Max(Mathf.Abs(attacker.gridPosition.x - target.gridPosition.x), Mathf.Abs(attacker.gridPosition.y - target.gridPosition.y));
            if (distance > 6 && !attacker.hasNoRangePenalty)
            {
                rawDamage = Mathf.Max(1, rawDamage / 2);
            }
            return attacker.CalculateRealDamage(rawDamage, target.defense);
        }

        /// <summary>
        /// Chance that a melee strike triggers Fear Attack: 0 when it cannot (no ability, immune or killed target).
        /// </summary>
        public static float GetFearChance(VirtualStackState attacker, VirtualStackState target)
        {
            if (!attacker.hasFearAttack || target.isImmuneToMindMagic) return 0f;
            return CalculateMeleeDamage(attacker, target) >= target.TotalHealth ? 0f : attacker.fearTriggerChance;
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
                target.gridPosition = FindFearFleeTile(target, attacker);
                return;
            }

            // Retaliation check (respects Unlimited Retaliation and No Enemy Retaliation)
            if (target.CanRetaliateAgainst(attacker))
            {
                if (!target.hasUnlimitedRetaliation)
                {
                    target.hasRetaliatedThisRound = true;
                }
                int retalRaw = target.CalculateRawDamage();
                int retalReal = target.CalculateRealDamage(retalRaw, attacker.defense);
                attacker.TakeDamage(retalReal);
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

            foreach (var pos in GetReachableTiles(fleeing).Keys)
            {
                if (pos == fleeing.gridPosition) continue;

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
    }
}
