using UnityEngine;

namespace HommClone.Spells
{
    [CreateAssetMenu(fileName = "FireballSpell", menuName = "HOMM/Spells/Fireball")]
    public class FireballSpell : DamageSpell
    {
        public override SpellId Id => SpellId.Fireball;
    }
}
