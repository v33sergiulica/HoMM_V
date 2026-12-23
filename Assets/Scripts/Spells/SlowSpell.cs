using UnityEngine;

namespace HommClone.Spells
{
    [CreateAssetMenu(fileName = "SlowSpell", menuName = "HOMM/Spells/Slow")]
    public class SlowSpell : DarkSpell
    {
        public override SpellId Id => SpellId.Slow;
    }
}
