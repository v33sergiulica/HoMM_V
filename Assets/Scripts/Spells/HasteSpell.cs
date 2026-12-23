using UnityEngine;

namespace HommClone.Spells
{
    [CreateAssetMenu(fileName = "HasteSpell", menuName = "HOMM/Spells/Haste")]
    public class HasteSpell : LightSpell
    {
        public override SpellId Id => SpellId.Haste;
    }
}
