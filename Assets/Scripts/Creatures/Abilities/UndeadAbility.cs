using UnityEngine;

namespace HommClone.Creatures
{
    /// <summary>
    /// Marks a creature as Undead:
    /// - Effective Morale is locked strictly to 0 (neutral) after all modifiers (Leadership, Death Stare, perks).
    /// - Immune to Mind-related magic (including Fear Attack).
    /// </summary>
    [CreateAssetMenu(fileName = "UndeadAbility", menuName = "HOMM/Abilities/Undead")]
    public class UndeadAbility : CreatureAbility
    {
        public bool IsUndead => true;
        public bool IsImmuneToMindMagic => true;

        // TODO: Enforce Poison spell and status immunity here once Poison magic/effects are implemented.
        // TODO: Enforce Blind spell and status immunity here once Blind magic/effects are implemented.

        private void Reset()
        {
            SetDefaultAbilityInfo(
                "Undead",
                "This creature is not alive (like all other Necropolis creatures) and its morale is always neutral. It cannot be affected by Poison-, Blind- or Mind-related magic."
            );
        }

        public override float GetAIPowerMultiplier()
        {
            return 1.05f;
        }
    }
}
