using UnityEngine;
using HommClone.Creatures;
using HommClone.Turns;

namespace HommClone.Spells
{
    public enum SpellType { Damage, Buff, Debuff }
    public enum MagicSchool { Light, Dark, Destructive, Summoning }
    public enum SpellElement { None, Fire, Water, Air, Earth }
    public enum SpellMastery { None = 0, Basic = 1, Advanced = 2, Expert = 3 }

    /// <summary>
    /// What a spell does to each stack it affects. The battle AI only casts kinds it can simulate.
    /// </summary>
    public enum SpellEffectKind { Unsupported, Damage, Haste, Slow }

    /// <summary>
    /// The damaging spells. Their numbers are in CombatRules.GetDamageSpell.
    /// </summary>
    public enum SpellId : byte
    {
        None,
        EldritchArrow,
        StoneSpikes,
        LightningBolt,
        IceBolt,
        Fireball,
        CircleOfWinter,
        Firewall,
        ChainLightning,
        MeteorShower,
        Implosion,
        Armageddon,
        DeepFreeze
    }

    public enum SpellShape : byte
    {
        Target,     // A single stack
        Chain,      // A stack, then the ones closest to it
        Cross,      // A tile and the 4 beside it
        Square3,
        Ring,       // The 8 tiles around the chosen one
        Wall,       // 3 tiles in a row, which can be turned
        Square5,
        Battlefield // Everybody, wherever it is cast
    }

    /// <summary>
    /// Extra effect that a hero's perk adds to damaging spells.
    /// </summary>
    public enum SpellRider : byte { None, Burn, Freeze, Stun }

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

        public virtual string SpellName => spellName;
        public virtual int ManaCost => manaCost;
        public virtual int SpellLevel => spellLevel > 1 ? Mathf.Clamp(spellLevel, 1, 5) : SpellCatalog.GetDefaultSpellLevel(this);
        public virtual SpellType Type => spellType;
        public virtual MagicSchool School => magicSchool;
        public Sprite Icon => icon;
        public virtual string Description => description;

        /// <summary>
        /// Which damaging spell this is, if any.
        /// </summary>
        public virtual SpellId Id => SpellId.None;

        public virtual SpellShape Shape => SpellShape.Target;

        /// <summary>
        /// Whether the spell is cast at a tile instead of a stack.
        /// </summary>
        public bool IsAreaOfEffect => Shape != SpellShape.Target && Shape != SpellShape.Chain;
        public virtual bool IsMindMagic => false;

        /// <summary>
        /// Element that creature immunities, resistances and vulnerabilities to damaging spells refer to.
        /// </summary>
        public virtual SpellElement Element => SpellElement.None;

        public virtual SpellEffectKind EffectKind => SpellEffectKind.Unsupported;

        /// <summary>
        /// Whether this spell, hostile or friendly, has any effect on the stack.
        /// </summary>
        public bool CanAffect(CreatureStack target)
        {
            if (target == null || target.IsDead || CombatRules.IsImmuneToSpell(target.Traits, EffectKind, Element)) return false;
            return !IsMindMagic || !target.IsImmuneToMindMagic;
        }

        /// <summary>
        /// Mana the caster pays. Heroes get a discount from Energy Channel.
        /// </summary>
        public int GetManaCost(ITimelineParticipant caster)
        {
            return caster is Heroes.Hero
                ? CombatRules.GetHeroSpellCost(ManaCost, CreatureStack.HasLivingStackWith(caster.PlayerIndex, CreatureTrait.EnergyChannel))
                : ManaCost;
        }

        public static string Describe(SpellMastery mastery) => mastery == SpellMastery.None ? "no mastery" : $"{mastery} mastery";

        /// <summary>
        /// What the spell does when this caster casts it, for the spellbook.
        /// </summary>
        public virtual string Summarize(ITimelineParticipant caster, SpellMastery mastery)
        {
            string text = UI.MedievalUITheme.SanitizeAscii(Description);
            return string.IsNullOrWhiteSpace(text) ? $"{Type} spell ({Describe(mastery)})." : text;
        }

        /// <summary>
        /// What the spell would do to a stack, for the tooltip while choosing a target.
        /// </summary>
        public virtual string DescribeEffect(ITimelineParticipant caster, CreatureStack target, SpellMastery mastery)
        {
            return $"Cost: <color={UI.MedievalUITheme.HexAzure}><b>{GetManaCost(caster)} MP</b></color>";
        }

        /// <summary>
        /// Executes the spell effect on the target stack.
        /// </summary>
        public abstract void ApplyEffect(ITimelineParticipant caster, CreatureStack target, SpellMastery mastery);

        /// <summary>
        /// Executes an area-of-effect spell centered on any valid battle grid tile
        /// (occupied or empty). Non-AoE spells forward to ApplyEffect when a living stack occupies the tile.
        /// </summary>
        /// <param name="isTurned">Whether the player turned a wall.</param>
        public virtual void ApplyEffectAtTile(ITimelineParticipant caster, Vector2Int centerTile, bool isTurned, SpellMastery mastery)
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
