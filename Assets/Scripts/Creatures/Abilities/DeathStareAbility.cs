using UnityEngine;

namespace HommClone.Creatures
{
    /// <summary>
    /// Passive battlefield aura while this stack is alive:
    /// reduces all enemy stacks' effective Morale by enemyMoralePenalty (default -1).
    /// Automatically stops applying when this stack dies.
    /// </summary>
    [CreateAssetMenu(fileName = "DeathStareAbility", menuName = "HOMM/Abilities/Death Stare")]
    public class DeathStareAbility : CreatureAbility
    {
        [Header("Aura Configuration")]
        [SerializeField] [Min(1)] private int enemyMoralePenalty = 1;

        public int EnemyMoralePenalty => Mathf.Max(0, enemyMoralePenalty);

        private void Reset()
        {
            SetDefaultAbilityInfo(
                "Death Stare",
                "This creature decreases all enemy stacks' Morale by -1."
            );
        }

        public override float GetAIPowerMultiplier()
        {
            return 1.08f;
        }
    }
}
