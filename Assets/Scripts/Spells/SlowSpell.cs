using UnityEngine;

namespace HommClone.Spells
{
    [CreateAssetMenu(fileName = "SlowSpell", menuName = "HOMM/Spells/Slow")]
    public class SlowSpell : TempoSpell
    {
        public override SpellEffectKind EffectKind => SpellEffectKind.Slow;
    }
}
