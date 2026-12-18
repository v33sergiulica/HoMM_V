using UnityEngine;

namespace HommClone.Creatures
{
    /// <summary>
    /// Triggered on melee attack against a surviving enemy stack (unless immune to Mind-related magic).
    /// Causes the target to panic: cancels retaliation, resets ATB to 0, and forces the target
    /// to flee to the farthest reachable tile from the attacker (preferring arena edge tiles).
    /// Guaranteed 100% trigger chance for Tier 8 attackers.
    /// </summary>
    [CreateAssetMenu(fileName = "FearAttackAbility", menuName = "HOMM/Abilities/Fear Attack")]
    public class FearAttackAbility : CreatureAbility
    {
        [Header("Fear Configuration")]
        [SerializeField] [Range(0f, 1f)] private float baseChance = 0.25f;
        [SerializeField] [Range(0f, 1f)] private float bonusChancePerTierAboveOne = 0.05f;
        [SerializeField] private bool guaranteedForTierEight = true;

        public float BaseChance => Mathf.Clamp01(baseChance);
        public float BonusChancePerTierAboveOne => Mathf.Clamp01(bonusChancePerTierAboveOne);
        public bool GuaranteedForTierEight => guaranteedForTierEight;

        public float GetTriggerChance(CreatureData attackerData)
        {
            if (attackerData != null && guaranteedForTierEight && attackerData.Tier >= 8)
            {
                return 1.0f;
            }

            int attackerTier = attackerData != null ? Mathf.Max(1, attackerData.Tier) : 1;
            return Mathf.Clamp01(baseChance + (attackerTier - 1) * bonusChancePerTierAboveOne);
        }

        private void Reset()
        {
            SetDefaultAbilityInfo(
                "Fear Attack",
                "There's a chance the enemy attacked by this creature panics and tries to run to the edge of the arena to get as far away from the creature as possible, losing all initiative accumulated by this time. (Doesn't affect creatures immune to Mind-related spells). The target's ATB value is reset to 0."
            );
        }

        public override float GetAIPowerMultiplier()
        {
            return 1.18f;
        }
    }
}
