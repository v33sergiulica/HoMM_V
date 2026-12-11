using UnityEngine;

namespace HommClone.Creatures
{
    /// <summary>
    /// Concrete stub CreatureAbility used for data-driven ability tags auto-created
    /// during batch import before specialized combat hooks are implemented.
    /// </summary>
    [CreateAssetMenu(fileName = "NewGenericAbility", menuName = "HOMM/Abilities/Generic Stub")]
    public class GenericCreatureAbility : CreatureAbility
    {
    }
}
