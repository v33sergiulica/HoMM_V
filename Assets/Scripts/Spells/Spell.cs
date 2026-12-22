using UnityEngine;
using HommClone.Creatures;
using HommClone.Turns;

namespace HommClone.Spells
{
    public enum SpellType { Damage, Buff, Debuff }
    public enum MagicSchool { Light, Dark, Destructive }
    public enum SpellElement { None, Fire, Water, Air, Earth }
    public enum SpellMastery { Basic, Intermediate, Advanced, Expert }

    /// <summary>
    /// What a spell does to each stack it affects. The battle AI only casts kinds it can simulate.
    /// </summary>
    public enum SpellEffectKind { Unsupported, Damage, Haste, Slow }

    /// <summary>
    /// Spell arithmetic shared by the real spells and the AI's battle simulation.
    /// </summary>
    public static class SpellFormulas
    {
        public static int GetDamage(int spellPower, float damagePerPower)
        {
            return Mathf.RoundToInt(spellPower * damagePerPower);
        }

        /// <summary>
        /// Initiative gained or lost: a share of the current value, rounded to 1 decimal place, at least 1.
        /// </summary>
        public static float GetInitiativeChange(float initiative, float share)
        {
            return Mathf.Max(1f, Mathf.Round(initiative * share * 10f) / 10f);
        }
    }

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
        public virtual bool IsMindMagic => false;

        /// <summary>
        /// Element that creature immunities, resistances and vulnerabilities to damaging spells refer to.
        /// </summary>
        public virtual SpellElement Element => SpellElement.None;

        public virtual SpellEffectKind EffectKind => SpellEffectKind.Unsupported;

        /// <summary>
        /// Strength at the given mastery: damage per point of Spell Power, or the share of initiative changed.
        /// </summary>
        public virtual float GetMagnitude(SpellMastery mastery) => 0f;

        /// <summary>
        /// Whether this spell, hostile or friendly, has any effect on the stack.
        /// </summary>
        public bool CanAffect(CreatureStack target)
        {
            if (target == null || target.IsDead || CombatRules.IsImmuneToSpell(target.Traits, EffectKind, Element)) return false;
            return !IsMindMagic || !target.IsImmuneToMindMagic;
        }

        /// <summary>
        /// Damage this spell deals to the stack, including its resistances and the auras around it.
        /// </summary>
        public int GetDamage(ITimelineParticipant caster, CreatureStack target, SpellMastery mastery)
        {
            int spellPower = IsAreaOfEffect ? Mathf.Max(1, caster.SpellPower) : caster.SpellPower;
            target.GetNeighbourTraits(out CreatureTrait allies, out CreatureTrait enemies);
            return CombatRules.GetSpellDamage(SpellFormulas.GetDamage(spellPower, GetMagnitude(mastery)), Element, target.Traits, allies, enemies, target.FireMark);
        }

        /// <summary>
        /// Mana the caster pays. Heroes get a discount from Energy Channel.
        /// </summary>
        public int GetManaCost(ITimelineParticipant caster)
        {
            return caster is Heroes.Hero
                ? CombatRules.GetHeroSpellCost(manaCost, CreatureStack.HasLivingStackWith(caster.PlayerIndex, CreatureTrait.EnergyChannel))
                : manaCost;
        }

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
