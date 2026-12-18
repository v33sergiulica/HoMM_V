using UnityEngine;

namespace HommClone.Creatures
{
    /// <summary>
    /// Allows a creature to retaliate against every enemy melee attack without being limited
    /// to once per round, unless the attacker has a No Enemy Retaliation ability.
    /// </summary>
    [CreateAssetMenu(fileName = "UnlimitedRetaliationAbility", menuName = "HOMM/Abilities/Unlimited Retaliation")]
    public class UnlimitedRetaliationAbility : CreatureAbility
    {
        private void Reset()
        {
            SetDefaultAbilityInfo(
                "Unlimited Retaliation",
                "Creature always retaliates after melee attacks by enemies except when attacked by creatures with No Enemy Retaliation ability."
            );
        }

        public override float GetAIPowerMultiplier()
        {
            return 1.15f;
        }
    }
}
