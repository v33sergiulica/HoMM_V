using UnityEngine;

namespace HommClone.Spells
{
    [CreateAssetMenu(fileName = "IceBoltSpell", menuName = "HOMM/Spells/Ice Bolt")]
    public class IceBoltSpell : DestructiveSpell
    {
        public override SpellId Id => SpellId.IceBolt;
    }
}
