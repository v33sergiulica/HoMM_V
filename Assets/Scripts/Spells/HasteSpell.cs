using UnityEngine;

namespace HommClone.Spells
{
    [CreateAssetMenu(fileName = "HasteSpell", menuName = "HOMM/Spells/Haste")]
    public class HasteSpell : TempoSpell
    {
        public override SpellEffectKind EffectKind => SpellEffectKind.Haste;
    }
}
