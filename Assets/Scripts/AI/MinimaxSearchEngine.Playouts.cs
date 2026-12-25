using UnityEngine;

namespace HommClone.AI
{
    /// <summary>
    /// Playouts: the best few moves of the search are played on for a while, with both sides choosing quickly, and the board they
    /// lead to counts too.
    /// </summary>
    public static partial class MinimaxSearchEngine
    {
        /// <summary>
        /// Share of all power on the board that a score stands for, from 0 to 1.
        /// </summary>
        private static float ToShare(float score) => score <= 0f ? 0f : score / (score + 100f);

        /// <summary>
        /// The lowest score that still earns a move a playout. The search has to be exact down to it.
        /// </summary>
        private static float GetPlayoutThreshold(float bestScore, MinimaxSettings settings)
        {
            if (!settings.UsesPlayouts || bestScore <= 0f) return bestScore;
            float share = ToShare(bestScore) - settings.playoutMargin;
            return share <= 0f ? 0f : Mathf.Min(bestScore, 100f * share / (1f - share));
        }

        /// <summary>
        /// Plays out the moves that the search found to be about as good as the best. Each time around both sides think one step
        /// further, until time is up.
        /// </summary>
        private static MinimaxAction ChooseByPlayouts(ActionBuffer candidates, MinimaxAction bestAction, SearchContext context)
        {
            MinimaxSettings settings = context.settings;
            if (!settings.UsesPlayouts) return bestAction;

            // The candidates are in the order of their scores by now, best first
            float threshold = GetPlayoutThreshold(bestAction.score, settings);
            int moves = 1;
            while (moves < Mathf.Min(settings.playoutMoves, candidates.Count) && candidates[moves].score > threshold) moves++;

            MinimaxAction shot = FindBestShot(candidates, context.nodes[0].state);
            bool mustAct = shot != null && ToShare(bestAction.score) - ToShare(shot.score) <= settings.skippedShotMargin;
            if (mustAct && LosesTurn(bestAction)) bestAction = shot;
            if (moves < 2) return bestAction;

            context.timeShare = 1f;
            int maxDepth = Mathf.Min(settings.playoutDepth, settings.maxDepth);
            for (int depth = 1; depth <= maxDepth; depth++)
            {
                MinimaxAction choice = bestAction;
                float bestValue = float.NegativeInfinity;
                for (int i = 0; i < moves; i++)
                {
                    if (mustAct && LosesTurn(candidates[i])) continue;
                    float value = ToShare(candidates[i].score) + settings.playoutWeight * PlayOut(candidates[i], depth, context);
                    if (context.IsOutOfTime) return bestAction; // Not all moves were played out equally well
                    if (value <= bestValue) continue;
                    bestValue = value;
                    choice = candidates[i];
                }
                bestAction = choice;
            }
            return bestAction;
        }

        /// <summary>
        /// The best shot or damaging spell at an enemy, from the tile the stack is on. Null without one.
        /// </summary>
        private static MinimaxAction FindBestShot(ActionBuffer candidates, VirtualBattleState state)
        {
            MinimaxAction best = null;
            for (int i = 0; i < candidates.Count; i++)
            {
                MinimaxAction action = candidates[i];
                bool isShot = action.actionType == MinimaxActionType.RangedAttack && !state.GetStackById(action.targetStackId).IsObject;
                bool isDamagingSpell = action.actionType == MinimaxActionType.CastSpell && action.dealsDamage;
                if ((isShot || isDamagingSpell) && (best == null || action.score > best.score)) best = action;
            }
            return best;
        }

        /// <summary>
        /// Neither acts nor comes back this round, unlike a wait.
        /// </summary>
        private static bool LosesTurn(MinimaxAction action) => action.actionType == MinimaxActionType.MoveOnly || action.actionType == MinimaxActionType.Defend;

        /// <summary>
        /// Share of all power that the AI's side has some turns after an action, on average over these turns.
        /// </summary>
        private static float PlayOut(MinimaxAction action, int depth, SearchContext context)
        {
            int ply = context.playoutPly;
            SearchNode node = context.nodes[ply];
            VirtualBattleState state = node.state;
            state.CopyFrom(context.nodes[0].state);
            ApplyActionToVirtualState(state, action, false);
            context.simulatedActions++;

            int living = 0;
            foreach (var stack in state.stacks)
            {
                if (!stack.IsDead && stack.TakesTurns) living++;
            }
            int turns = Mathf.Max(1, Mathf.RoundToInt(living * context.settings.playoutRounds));
            float netWeight = BattleNet.IsTrained ? context.settings.netWeight : 0f;
            float sum = 0f, chances = 0f;
            int turn = 0;
            for (; turn < turns && state.HasLivingStacks(1) && state.HasLivingStacks(2) && !context.IsOutOfTime; turn++)
            {
                VirtualStackState active = state.AdvanceToNextTurn();
                if (active == null) break;
                if (netWeight > 0f) chances += BattleNet.GetWinChance(state, context.aiPlayerIndex);
                GenerateCandidateActions(node, active, false, context);
                MinimaxAction reply = ChooseQuickly(ply, depth, active.playerIndex == context.aiPlayerIndex, context);
                if (reply != null) ApplyActionToVirtualState(state, reply, false);
                sum += ToShare(state.Evaluate(context.aiPlayerIndex, context.settings));
            }
            float share = ToShare(state.Evaluate(context.aiPlayerIndex, context.settings));
            float value = (sum + share * (turns - turn)) / turns; // A battle that is over stays as it is
            if (netWeight <= 0f) return value;
            if (turn < turns) chances += BattleNet.GetWinChance(state, context.aiPlayerIndex) * (turns - turn);
            return Mathf.Lerp(value, chances / turns, netWeight);
        }

        private static MinimaxAction ChooseQuickly(int ply, int depth, bool isMaximizing, SearchContext context)
        {
            ActionBuffer actions = context.nodes[ply].actions;
            MinimaxAction best = null;
            float alpha = float.NegativeInfinity, beta = float.PositiveInfinity;
            for (int i = 0; i < actions.Count; i++)
            {
                float score = EvaluateAction(ply, actions[i], depth, alpha, beta, context);
                if (best != null && (isMaximizing ? score <= alpha : score >= beta)) continue;
                best = actions[i];
                if (isMaximizing) alpha = score;
                else beta = score;
            }
            return best;
        }
    }
}
