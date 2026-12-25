using System;
using UnityEngine;
using HommClone.Creatures;

namespace HommClone.AI
{
    /// <summary>
    /// A small neural net that estimates who wins a battle. It learned from battles that the AI played against itself in the
    /// Battle Lab (Tools/BattleLab/Net). Every stack goes through the same first layer, the results of each army are added up,
    /// and a second layer compares both armies. Seen from the other side, the chance is exactly the opposite.
    /// </summary>
    public static partial class BattleNet
    {
        public const int StackInputs = 36;
        public const int HeroInputs = 9;
        private const int Hidden = 32;
        private const int ArmyInputs = Hidden + HeroInputs;

        // One after the other: stack layer (weights, then biases), army layer for the own and for the enemy army and its biases,
        // output, and what the logarithm of the power ratio counts
        private static readonly float[] Weights = LoadWeights();
        private const int WeightCount = (StackInputs + 1) * Hidden + (2 * ArmyInputs + 1) * Hidden + Hidden + 1;

        public static bool IsTrained => Weights != null;

        [ThreadStatic] private static float[] _inputs, _own, _enemy, _hidden;

        private static float[] LoadWeights()
        {
            string text = GetWeightText();
            if (string.IsNullOrEmpty(text)) return null;
            byte[] bytes = Convert.FromBase64String(text);
            var weights = new float[bytes.Length / 4];
            Buffer.BlockCopy(bytes, 0, weights, 0, weights.Length * 4);
            if (weights.Length != WeightCount) throw new InvalidOperationException($"The neural net has {weights.Length} weights instead of {WeightCount}.");
            return weights;
        }

        /// <summary>
        /// Chance, from 0 to 1, that a player wins. Meant for the moment when a stack is about to act.
        /// </summary>
        public static float GetWinChance(VirtualBattleState state, int player)
        {
            if (!state.HasLivingStacks(player)) return 0f;
            if (!state.HasLivingStacks(3 - player)) return 1f;

            _inputs ??= new float[StackInputs];
            _own ??= new float[ArmyInputs];
            _enemy ??= new float[ArmyInputs];
            _hidden ??= new float[Hidden];
            float ownPower = AddUp(state, player, _own);
            float enemyPower = AddUp(state, 3 - player, _enemy);
            float logit = Weights[WeightCount - 1] * Mathf.Log(Mathf.Max(1f, ownPower) / Mathf.Max(1f, enemyPower)) + Compare(_own, _enemy) - Compare(_enemy, _own);
            return 1f / (1f + Mathf.Exp(-logit));
        }

        // Fills `army` with the sum over its stacks, then its hero. Returns the army's power.
        private static float AddUp(VirtualBattleState state, int player, float[] army)
        {
            Array.Clear(army, 0, army.Length);
            float[] inputs = _inputs, weights = Weights;
            float power = 0f;
            foreach (var stack in state.stacks)
            {
                if (stack.IsDead || stack.homePlayer != player) continue;
                power += stack.Power;
                state.DescribeStack(stack, inputs, 0);
                int at = 0;
                for (int h = 0; h < Hidden; h++)
                {
                    float sum = weights[StackInputs * Hidden + h];
                    for (int i = 0; i < StackInputs; i++) sum += weights[at + i] * inputs[i];
                    at += StackInputs;
                    if (sum > 0f) army[h] += sum;
                }
            }
            state.DescribeHero(player, army, Hidden);
            return power;
        }

        private static float Compare(float[] own, float[] enemy)
        {
            float[] weights = Weights;
            const int start = (StackInputs + 1) * Hidden;
            const int biases = start + 2 * ArmyInputs * Hidden;
            const int outputs = biases + Hidden;
            float result = 0f;
            int at = start;
            for (int h = 0; h < Hidden; h++)
            {
                float sum = weights[biases + h];
                for (int i = 0; i < ArmyInputs; i++) sum += weights[at + i] * own[i];
                at += ArmyInputs;
                for (int i = 0; i < ArmyInputs; i++) sum += weights[at + i] * enemy[i];
                at += ArmyInputs;
                if (sum > 0f) result += weights[outputs + h] * sum;
            }
            return result;
        }
    }

    /// <summary>
    /// What the neural net sees of a battle, as numbers of about -1 to 1.
    /// </summary>
    public partial class VirtualBattleState
    {
        public void DescribeStack(VirtualStackState stack, float[] into, int at)
        {
            float allPower = 0f, allHealth = 0f, enemyAttack = 0f, enemyDefense = 0f, bestStrike = 0f, nearest = 24f;
            int enemies = 0, touching = 0, reaching = 0;
            foreach (var other in stacks)
            {
                if (other.IsDead) continue;
                allPower += other.Power;
                allHealth += other.TotalHealth;
                if (other.playerIndex == stack.playerIndex || other.IsObject) continue;
                enemies++;
                enemyAttack += other.attack;
                enemyDefense += other.defense;
                if (other.IsOffBoard || stack.IsOffBoard) continue;
                float distance = CombatRules.GetFootprintDistance(stack.gridPosition, stack.isLarge, other.gridPosition, other.isLarge);
                nearest = Mathf.Min(nearest, distance);
                if (distance <= 1f) touching++;
                if (distance <= other.speed + 1) reaching++;
                if (!stack.IsObject) bestStrike = Mathf.Max(bestStrike, GetDamageValue(other, CalculateMeleeAttackDamage(stack, other, 0)));
            }
            allPower = Mathf.Max(1f, allPower);
            float power = stack.Power;
            float share = power / allPower;
            bool canShoot = stack.CanShoot;
            bool isBlocked = canShoot && !stack.IsOffBoard && IsShooterBlocked(stack);
            float mana = stack.spells != null && stack.maxMana > 0 ? (float)stack.currentMana / stack.maxMana : 0f;

            into[at++] = share * 4f;
            into[at++] = Mathf.Sqrt(share) * 2f;
            into[at++] = stack.TotalHealth / Mathf.Max(1f, allHealth) * 4f;
            into[at++] = bestStrike / allPower * 10f;
            into[at++] = GetShotValue(stack) / allPower * 10f;
            into[at++] = isBlocked ? GetShotValue(stack) / allPower * 10f : 0f;
            into[at++] = stack.speed * 0.1f;
            into[at++] = stack.initiative * 0.07f;
            into[at++] = stack.initiative > 0f ? Mathf.Clamp((100f - stack.atb) / stack.initiative * 0.1f, 0f, 3f) : 3f; // Time until it acts
            into[at++] = canShoot ? 1f : 0f;
            into[at++] = canShoot ? Mathf.Min(1f, stack.currentAmmo * 0.1f) : 0f;
            into[at++] = isBlocked ? 1f : 0f;
            into[at++] = stack.isFlying ? 1f : 0f;
            into[at++] = stack.isLarge ? 1f : 0f;
            into[at++] = stack.hasRetaliatedThisRound && !stack.hasUnlimitedRetaliation ? 1f : 0f;
            into[at++] = stack.hasNoEnemyRetaliation ? 1f : 0f;
            into[at++] = stack.hasUnlimitedRetaliation ? 1f : 0f;
            into[at++] = Mathf.Clamp(stack.initiative / Mathf.Max(1f, stack.initiativeBeforeEffects) - 1f, -1f, 1f);
            into[at++] = Mathf.Min(1f, stack.GetBlessingGain(true));
            into[at++] = Mathf.Min(2f, stack.GetCurseLoss());
            into[at++] = Mathf.Min(1f, (stack.blindTurns + stack.controlTurns) * 0.33f);
            into[at++] = nearest * 0.08f;
            into[at++] = Mathf.Min(1f, touching * 0.33f);
            into[at++] = Mathf.Min(1.5f, reaching * 0.25f);
            into[at++] = mana;
            into[at++] = mana * share * 4f;
            into[at++] = stack.abilityUses > 0 ? 1f : 0f;
            into[at++] = stack.IsObject ? 1f : 0f;
            into[at++] = stack.isSummoned ? 1f : 0f;
            into[at++] = Mathf.Clamp(GetMorale(stack) * 0.2f, -1f, 1f);
            into[at++] = stack.hasFearAttack ? 1f : 0f;
            into[at++] = enemies > 0 ? Mathf.Clamp((stack.attack - enemyDefense / enemies) * 0.05f, -2f, 2f) : 0f;
            into[at++] = enemies > 0 ? Mathf.Clamp((stack.defense - enemyAttack / enemies) * 0.05f, -2f, 2f) : 0f;
            into[at++] = Mathf.Log(stack.count) * 0.2f;
            into[at++] = Mathf.Log(Mathf.Max(1, stack.maxHealth)) * 0.2f;
            into[at] = Mathf.Clamp01((float)stack.count / Mathf.Max(1, stack.startingCount));
        }

        public void DescribeHero(int player, float[] into, int at)
        {
            foreach (var hero in heroes)
            {
                if (hero.playerIndex != player) continue;
                bool isCaster = hero.spells != null && hero.spells.Length > 0;
                into[at] = 1f;
                into[at + 1] = isCaster ? (float)hero.currentMana / Mathf.Max(1, hero.maxMana) : 0f;
                into[at + 2] = isCaster ? hero.currentMana * 0.01f : 0f;
                into[at + 3] = hero.heroSpellPower * 0.07f;
                into[at + 4] = isCaster ? hero.heroSpellPower * hero.currentMana * 0.001f : 0f;
                into[at + 5] = hero.attack * 0.07f;
                into[at + 6] = hero.initiative > 0f ? Mathf.Clamp((100f - hero.atb) / hero.initiative * 0.1f, 0f, 3f) : 3f;
                into[at + 7] = isCaster ? Mathf.Min(2f, hero.spells.Length * 0.05f) : 0f;
                into[at + 8] = hero.casterLevel * 0.05f;
                return;
            }
        }
    }
}
