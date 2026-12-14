using UnityEngine;
using HommClone.Creatures;
using HommClone.Turns;

namespace HommClone.Spells
{
    public enum SpellType { Damage, Buff, Debuff }
    public enum MagicSchool { Light, Dark, Destructive }
    public enum SpellMastery { Basic, Intermediate, Advanced, Expert }

    /// <summary>
    /// Base class for castable spells. Blueprints are created as ScriptableObjects.
    /// </summary>
    public abstract class Spell : ScriptableObject
    {
        [SerializeField] private string spellName = "New Spell";
        [SerializeField] private int manaCost = 5;
        [SerializeField] [Range(1, 5)] private int spellLevel = 1;
        [SerializeField] private SpellType spellType = SpellType.Damage;
        [SerializeField] private MagicSchool magicSchool = MagicSchool.Destructive;
        [SerializeField] private Sprite icon;
        [SerializeField] [TextArea(2, 4)] private string description = "";

        public string SpellName => spellName;
        public int ManaCost => manaCost;
        public int SpellLevel => spellLevel > 1 ? Mathf.Clamp(spellLevel, 1, 5) : SpellCatalog.GetDefaultSpellLevel(this);
        public SpellType Type => spellType;
        public MagicSchool School => magicSchool;
        public Sprite Icon => icon;
        public string Description => description;

        public virtual bool IsAreaOfEffect => false;
        public virtual int AreaRadius => 0;

        /// <summary>
        /// Executes the spell effect on the target stack.
        /// </summary>
        public abstract void ApplyEffect(ITimelineParticipant caster, CreatureStack target, SpellMastery mastery);

        /// <summary>
        /// Executes an area-of-effect spell centered on any valid battle grid tile
        /// (occupied or empty). Non-AoE spells forward to ApplyEffect when a living stack occupies the tile.
        /// </summary>
        public virtual void ApplyEffectAtTile(ITimelineParticipant caster, Vector2Int centerTile, SpellMastery mastery)
        {
            var gridManager = FindFirstObjectByType<Grid.GridManager>();
            CreatureStack occupant = gridManager != null ? gridManager.GetCreatureAt(centerTile) : null;
            if (occupant != null && !occupant.IsDead)
            {
                ApplyEffect(caster, occupant, mastery);
            }
        }
    }
}
