using UnityEngine;

namespace HommClone.Creatures
{
    /// <summary>
    /// Grants complete immunity to all magical spells (both hostile and friendly, single-target and AoE).
    /// Also counts as immune to Mind-related magic (preventing Fear Attack).
    /// </summary>
    [CreateAssetMenu(fileName = "ImmuneToMagicAbility", menuName = "HOMM/Abilities/Immune to Magic")]
    public class ImmuneToMagicAbility : CreatureAbility
    {
        public bool IsImmuneToMagic => true;
        public bool IsImmuneToMindMagic => true;

        private void Reset()
        {
            SetDefaultAbilityInfo(
                "Immune to Magic",
                "Creature is immune to all magical impact (including friendly spells)."
            );
        }

        public override float GetAIPowerMultiplier()
        {
            return 1.20f;
        }
    }
}
