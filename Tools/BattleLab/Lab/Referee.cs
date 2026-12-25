using System;
using System.Collections.Generic;
using System.Linq;
using HommClone.AI;
using HommClone.Creatures;
using HommClone.Spells;
using UnityEngine;

namespace BattleLab
{
    public struct BattleResult
    {
        public int winner;       // 1 or 2, 0 for a draw
        public bool isEndless;   // A draw because neither side could win, not because both died at once
        public int turns;
        public long ticks1, ticks2;        // Time each AI spent thinking
        public int choices1, choices2;     // Turns of each side in which its AI could decide
        public int heldBack1, heldBack2;   // Those spent waiting or defending although it could have closed in
        public float survivors;  // Share of the winner's starting power that is left
        public int illegalMoves1, illegalMoves2; // Of an old AI that does not know today's rules
    }

    /// <summary>
    /// Plays a battle to the end: the turn order of TurnManager, real rolls for chances, and the game's own rules for the rest.
    /// Damage and luck are averages, as in the AI's simulation.
    /// </summary>
    public sealed class Referee
    {
        public const int Width = 10, Height = 12;
        private const int MaxTurns = 500;

        private readonly VirtualBattleState _board;
        private readonly Random _random;
        private readonly IBattleAi[] _ais;
        private readonly int[] _passiveTurns = new int[3];
        private readonly long[] _ticks = new long[3];
        private int _nextId;
        private readonly int[] _illegalMoves = new int[3], _choices = new int[3], _heldBack = new int[3];

        private Referee(VirtualBattleState board, IBattleAi first, IBattleAi second, int seed)
        {
            _board = board;
            _random = new Random(seed);
            _ais = new[] { null, first, second };
            _nextId = board.stacks.Concat(board.heroes).Max(s => s.id) + 1;
        }

        /// <summary>
        /// The board is used up by the battle.
        /// </summary>
        public static BattleResult Play(VirtualBattleState board, IBattleAi first, IBattleAi second, int seed)
        {
            return new Referee(board, first, second, seed).Play();
        }

        private BattleResult Play()
        {
            var startingPower = new[] { 0f, GetPower(1), GetPower(2) };
            int turns = 0;
            while (!IsOver && turns < MaxTurns)
            {
                turns++;
                VirtualStackState active = StartNextTurn();
                if (active == null) break;
                TakeTurn(active);
            }
            int winner = turns >= MaxTurns ? 0 : _board.HasLivingStacks(1) ? 1 : _board.HasLivingStacks(2) ? 2 : 0;
            return new BattleResult
            {
                winner = winner,
                isEndless = turns >= MaxTurns,
                turns = turns,
                survivors = winner == 0 ? 0f : Math.Min(1f, GetPower(winner) / startingPower[winner]),
                ticks1 = _ticks[1],
                ticks2 = _ticks[2],
                choices1 = _choices[1],
                choices2 = _choices[2],
                heldBack1 = _heldBack[1],
                heldBack2 = _heldBack[2],
                illegalMoves1 = _illegalMoves[1],
                illegalMoves2 = _illegalMoves[2]
            };
        }

        private bool IsOver => !_board.HasLivingStacks(1) || !_board.HasLivingStacks(2);

        private float GetPower(int player) => _board.stacks.Where(s => !s.IsDead && s.playerIndex == player && !s.isSummoned && !s.IsPhantom).Sum(s => (float)s.TotalHealth / s.maxHealth * s.aiValuePerUnit);

        // --- Turn order ---

        /// <summary>
        /// Advances time until somebody can act. Null if the battle ends before that.
        /// </summary>
        private VirtualStackState StartNextTurn()
        {
            while (true)
            {
                VirtualStackState next = AdvanceTime();
                bool isBlind = next.blindTurns > 0;
                next.atb = 100f;

                int morale = _board.GetMorale(next);
                if (morale < 0 && _random.NextDouble() < -morale * 0.1)
                {
                    next.BeginTurn();
                    next.atb = 50f;
                    continue;
                }

                if (!next.isHero) _board.LabSufferTurnStart(next);
                next.atb = 100f;
                next.BeginTurn();
                if (next.isHero) return next;
                if (next.IsDead)
                {
                    if (IsOver) return null;
                    continue;
                }
                if (!PlayForcedTurn(next, isBlind)) return next;
                if (IsOver) return null;
            }
        }

        private VirtualStackState AdvanceTime()
        {
            List<VirtualStackState> participants = _board.heroes.Concat(_board.stacks.Where(s => !s.IsDead && s.TakesTurns)).ToList();
            VirtualStackState next = null;
            float ticks = float.MaxValue;
            foreach (VirtualStackState candidate in participants)
            {
                float needed = (100f - candidate.atb) / candidate.initiative;
                if (needed < ticks)
                {
                    ticks = needed;
                    next = candidate;
                }
                else if (next != null && Mathf.Approximately(needed, ticks))
                {
                    if (candidate.initiative > next.initiative || candidate.initiative == next.initiative && candidate.playerIndex < next.playerIndex) next = candidate;
                }
            }

            _board.fire?.Advance(ticks);
            _board.clouds?.Advance(ticks);
            foreach (VirtualStackState stack in _board.stacks)
            {
                if (stack.entanglers != 0) stack.entanglers = _board.LabGetHolders(stack);
            }
            foreach (VirtualStackState participant in participants) participant.atb += participant.initiative * ticks;
            _board.LabPassTime(ticks);
            return next;
        }

        /// <summary>
        /// Plays a turn in which the stack has no choice. False if it can act freely.
        /// </summary>
        private bool PlayForcedTurn(VirtualStackState stack, bool isBlind)
        {
            if (isBlind)
            {
                stack.isGoodMoraleTurn = false;
                stack.atb = 0f;
                return true;
            }
            if (stack.IsHive)
            {
                _board.LabSendSwarm(stack);
                EndTurn(stack, false);
                return true;
            }
            if (stack.hasPendingManaRaid) _board.LabRaidEnemyMana(stack);
            if (stack.isDiving)
            {
                _board.LabResolveDive(stack);
                stack.TickFrenzy();
                if (stack.ability == ActivatedAbility.BattleDive) LandAnywhere(stack);
                SufferGround(stack);
                _board.LabSufferDecay(stack);
                stack.atb = 0f;
                return true;
            }
            if (stack.IsFrenzied)
            {
                _board.LabAttackInFrenzy(stack);
                EndTurn(stack, false);
                return true;
            }
            return false;
        }

        private void LandAnywhere(VirtualStackState stack)
        {
            var tiles = new List<Vector2Int>();
            for (int x = 0; x < Width; x++)
            {
                for (int y = 0; y < Height; y++)
                {
                    stack.gridPosition = new Vector2Int(x, y);
                    if (BoardFactory.IsFree(_board, stack)) tiles.Add(stack.gridPosition);
                }
            }
            stack.gridPosition = tiles[_random.Next(tiles.Count)];
        }

        private void EndTurn(VirtualStackState stack, bool isWaiting)
        {
            if (isWaiting)
            {
                if (_board.fire != null && !stack.isHero) _board.Burn(stack, _board.fire.GetFlame(stack.gridPosition, stack.isLarge, true));
                _board.LabSufferDecay(stack);
                stack.atb = 50f;
                stack.hasJustWaited = true;
                return;
            }

            stack.TickFrenzy();
            if (!stack.isHero)
            {
                SufferGround(stack);
                _board.LabSufferDecay(stack);
            }
            stack.hasJustWaited = false;
            stack.atb = 0f;
            if (stack.isDiving) return;

            int morale = _board.GetMorale(stack);
            stack.isGoodMoraleTurn = morale > 0 && !stack.isGoodMoraleTurn && _random.NextDouble() < morale * 0.1;
            if (stack.isGoodMoraleTurn) stack.atb = 50f;
        }

        private void SufferGround(VirtualStackState stack)
        {
            if (_board.fire != null) _board.Burn(stack, _board.fire.GetFlame(stack.gridPosition, stack.isLarge));
            if (_board.clouds != null && !stack.IsDead) _board.Damage(stack, _board.LabGetCloudDamage(stack, stack.gridPosition));
        }

        // --- Actions ---

        private void TakeTurn(VirtualStackState active)
        {
            int player = active.playerIndex; // Of whoever controls it now
            VirtualBattleState seen = GetVisibleBoard(active);
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            MinimaxAction action = _ais[player].Choose(seen, active.id, _passiveTurns[player]);
            _ticks[player] += System.Diagnostics.Stopwatch.GetTimestamp() - start;
            if (!active.isHero) _choices[player]++;
            if (action == null) // A hero who sees nobody to strike
            {
                EndTurn(active, false);
                return;
            }

            if (!active.isHero)
            {
                if (action.IsAttack) _passiveTurns[player] = 0;
                else if (action.isHoldingBack)
                {
                    _passiveTurns[player]++;
                    if (!active.isHero) _heldBack[player]++;
                }
            }

            bool isWalking = action.actionType == MinimaxActionType.MeleeAttack || action.actionType == MinimaxActionType.MoveOnly;
            if (!isWalking || !IsAmbushed(active, action.destinationTile, seen))
            {
                VirtualStackState target = _board.GetStackById(action.targetStackId);
                if (IsLegal(active, target, action)) Execute(active, target, action);
                else
                {
                    _illegalMoves[player]++;
                    active.Defend(VirtualBattleState.DefendDefenseBonus);
                }
            }
            EndTurn(active, action.actionType == MinimaxActionType.Wait);
        }

        private bool IsLegal(VirtualStackState active, VirtualStackState target, MinimaxAction action)
        {
            switch (action.actionType)
            {
                case MinimaxActionType.RangedAttack:
                case MinimaxActionType.HeroStrike:
                    return target != null && !target.IsDead;
                case MinimaxActionType.MeleeAttack:
                    return target != null && !target.IsDead && GetSteps(active, action.destinationTile) >= 0;
                case MinimaxActionType.MoveOnly:
                    return GetSteps(active, action.destinationTile) >= 0;
                case MinimaxActionType.CastSpell:
                    return active.spells != null && action.spellIndex >= 0 && action.spellIndex < active.spells.Length;
                case MinimaxActionType.UseAbility:
                    return _board.CanUseAbility(active);
                default:
                    return true;
            }
        }

        private void Execute(VirtualStackState active, VirtualStackState target, MinimaxAction action)
        {
            switch (action.actionType)
            {
                case MinimaxActionType.RangedAttack:
                    _board.SimulateRangedAttack(active, target);
                    break;
                case MinimaxActionType.MeleeAttack:
                    AttackInMelee(active, target, action.destinationTile);
                    break;
                case MinimaxActionType.MoveOnly:
                    _board.Walk(active, action.destinationTile, GetSteps(active, action.destinationTile));
                    break;
                case MinimaxActionType.Defend:
                    active.Defend(VirtualBattleState.DefendDefenseBonus);
                    break;
                case MinimaxActionType.HeroStrike:
                    _board.Damage(target, _board.CalculateHeroStrikeDamage(active, target));
                    break;
                case MinimaxActionType.CastSpell:
                    Cast(active, target, action);
                    break;
                case MinimaxActionType.UseAbility:
                    _board.SimulateAbility(active, target, action.targetTile, action.destinationTile, action.tilesWalked);
                    break;
            }
        }

        private int GetSteps(VirtualStackState stack, Vector2Int tile) => _board.GetActiveReach(stack).steps[_board.ToCell(tile)];

        private void AttackInMelee(VirtualStackState attacker, VirtualStackState target, Vector2Int tile)
        {
            int steps = GetSteps(attacker, tile);
            Vector2Int start = attacker.gridPosition;
            ulong passed = _board.MoveToAttack(attacker, target, tile, steps, out var homeward);
            bool causesFear = _random.NextDouble() < _board.GetFearChance(attacker, target, tile, steps);
            _board.SimulateMeleeAttack(attacker, target, causesFear, steps, passed);
            if (attacker.abilities.Has(CombatAbility.StrikeAndReturn) && !attacker.IsDead)
            {
                attacker.MoveTo(start, steps);
                _board.Burn(attacker, homeward);
            }
        }

        private void Cast(VirtualStackState caster, VirtualStackState target, MinimaxAction action)
        {
            BoardFactory.PrepareSummons(_board);
            _board.ReserveSlots();
            _board.SimulateSpell(caster, caster.spells[action.spellIndex], target, action.targetTile, action.isTurned);
            _board.LabReleaseSlots();
            foreach (VirtualStackState stack in _board.stacks)
            {
                if (stack.id < 0) stack.id = _nextId++;
            }
        }

        // --- Hidden stacks ---

        /// <summary>
        /// The board as this stack's side sees it: without the place of hidden enemies, and without enemy traps.
        /// </summary>
        private VirtualBattleState GetVisibleBoard(VirtualStackState viewer)
        {
            int player = viewer.playerIndex;
            VirtualBattleState seen = _board.Clone();
            for (int i = 0; i < seen.stacks.Count; i++)
            {
                VirtualStackState stack = seen.stacks[i];
                if (stack.IsDead || stack.playerIndex == player) continue;
                if (stack.isDiving) stack.diveTile = CombatRules.OffBoard;
                else if (stack.invisibleTurns > 0)
                {
                    stack.gridPosition = VirtualBattleState.GetPlaceOffBoard(i);
                    stack.isUnseen = true;
                }
            }
            if (seen.mines != null)
            {
                seen.mines = new MineField(Width, Height);
                if (_board.mines.GetTotalDamage(player) > 0) seen.mines.CopyFrom(_board.mines, 3 - player);
                bool hasTraps = seen.heroes.Any(h => h.spells != null && h.spells.Any(s => s.kind == SpellEffectKind.Trap));
                if (seen.mines.Count == 0 && !hasTraps) seen.mines = null;
            }
            RemoveDead(seen);
            BoardFactory.PrepareSummons(seen);
            return seen;
        }

        /// <summary>
        /// Drops dead stacks. `entanglers` has a bit for each place in the list, so it is counted anew.
        /// </summary>
        private static void RemoveDead(VirtualBattleState board)
        {
            var kept = new List<int>();
            for (int i = 0; i < board.stacks.Count; i++)
            {
                if (!board.stacks[i].IsDead) kept.Add(i);
            }
            foreach (VirtualStackState stack in board.stacks)
            {
                ulong holders = board.LabGetHolders(stack), renumbered = 0;
                for (int i = 0; i < kept.Count; i++)
                {
                    if ((holders >> kept[i] & 1UL) != 0) renumbered |= 1UL << i;
                }
                stack.entanglers = renumbered;
            }
            board.stacks.RemoveAll(s => s.IsDead);
            foreach (VirtualStackState stack in board.stacks) stack.initialCount = stack.count;
        }

        /// <summary>
        /// A stack that walks into an invisible enemy attacks it instead of finishing its action.
        /// </summary>
        private bool IsAmbushed(VirtualStackState walker, Vector2Int destination, VirtualBattleState seen)
        {
            if (destination == walker.gridPosition) return false;
            List<VirtualStackState> hidden = _board.stacks.Where(s => !s.IsDead && s.playerIndex != walker.playerIndex && s.invisibleTurns > 0 && !s.isDiving).ToList();
            if (hidden.Count == 0) return false;

            int cell = _board.ToCell(destination);
            int expected = seen.GetActiveReach(seen.GetStackById(walker.id)).steps[cell];
            int[] steps = _board.GetActiveReach(walker).steps;
            if (steps[cell] == expected) return false;

            VirtualStackState found = hidden.OrderBy(s => Math.Abs(s.gridPosition.x - destination.x) + Math.Abs(s.gridPosition.y - destination.y)).First();
            found.invisibleTurns = 0;
            Vector2Int best = default;
            int fewest = int.MaxValue;
            for (int x = 0; x < Width; x++)
            {
                for (int y = 0; y < Height; y++)
                {
                    var tile = new Vector2Int(x, y);
                    int needed = steps[_board.ToCell(tile)];
                    if (needed < 0 || needed >= fewest || !VirtualBattleState.AreAdjacent(tile, walker.isLarge, found.gridPosition, found.isLarge)) continue;
                    fewest = needed;
                    best = tile;
                }
            }
            if (fewest < int.MaxValue) AttackInMelee(walker, found, best);
            return true;
        }
    }
}
