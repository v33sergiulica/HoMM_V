using UnityEngine;

namespace HommClone.Spells
{
    [CreateAssetMenu(fileName = "IceBoltSpell", menuName = "HOMM/Spells/Ice Bolt")]
    public class IceBoltSpell : DamageSpell
    {
        public override SpellId Id => SpellId.IceBolt;
    }
}
