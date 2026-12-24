using UnityEngine;
using HommClone.Creatures;
using HommClone.Turns;

namespace HommClone.Spells
{
    public enum SpellType { Damage, Buff, Debuff }
    public enum MagicSchool { Light, Dark, Destructive, Summoning }
    public enum SpellElement { None, Fire, Water, Air, Earth, Holy, Unholy, Physical, Insects }
    public enum SpellMastery { None = 0, Basic = 1, Advanced = 2, Expert = 3 }

    /// <summary>
    /// What a spell does to each stack it affects. The battle AI only casts kinds it can simulate.
    /// </summary>
    public enum SpellEffectKind
    {
        Unsupported, Damage,
        Blessing, Regeneration, Cleansing, Immunity, Teleportation, Resurrection, Duplication,
        Summoning, Trap, // Cast at tiles, not at stacks
        Vampirism,

        // Hostile effects. Curse is any that no kind of creature is immune to
        Curse, Slow, Weakness, Vulnerability, Decay, Confusion, Frenzy, Blindness, Control
    }

    /// <summary>
    /// Spells whose numbers are in CombatRules: for each school those of GetDamageSpell, then those of GetEffectSpell. The assets
    /// in Resources/Spells store these by number, so they have to be updated when the order changes.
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
        DeepFreeze,
        DivineVengeance,
        WordOfLight,
        CurseOfTheNetherworld,

        DivineStrength,
        Haste,
        Endurance,
        Cleansing,
        Regeneration,
        RighteousMight,
        DeflectMissile,
        MagicalImmunity,
        Teleportation,
        Resurrection,

        Weakness,
        Slow,
        Sorrow,
        Vulnerability,
        Decay,
        Suffering,
        Confusion,
        Frenzy,
        Blindness,
        PuppetMaster,
        Vampirism,

        FistOfWrath,
        WaspSwarm,

        RaiseDead,
        FireTrap,
        ArcaneCrystal,
        PhantomForces,
        BladeBarrier,
        SummonElementals,
        SummonHive,
        ArcaneArmor,
        ConjurePhoenix
    }

    public enum SpellShape : byte
    {
        Target,     // A single stack
        Chain,      // A stack, then the ones closest to it
        Cross,      // A tile and the 4 beside it
        Square3,
        Square4,    // From one tile below and left of the chosen one to two tiles above and right of it
        Ring,       // The 8 tiles around the chosen one
        Wall,       // 3 tiles in a row, which can be turned
        Square5,
        Army,       // Every stack of the side it is for, wherever it is cast
        Battlefield, // Everybody, wherever it is cast
        Tile,       // One free tile
        LargeTile   // 2x2 free tiles, of which the chosen one is the lower left
    }

    /// <summary>
    /// Extra effect that a hero's perk adds to damaging spells.
    /// </summary>
    public enum SpellRider : byte { None, Burn, Freeze, Stun }

    /// <summary>
    /// Whom and where a spell is cast at.
    /// </summary>
    public readonly struct SpellAim
    {
        public readonly CreatureStack target; // Null for a spell with an area
        public readonly Vector2Int tile;      // Centre of the area, or where Teleportation takes the target
        public readonly bool isTurned;        // Of a wall

        public SpellAim(CreatureStack target, Vector2Int tile, bool isTurned = false)
        {
            this.target = target;
            this.tile = tile;
            this.isTurned = isTurned;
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

        public virtual string SpellName => spellName;
        public virtual int ManaCost => manaCost;
        public virtual int SpellLevel => spellLevel > 1 ? Mathf.Clamp(spellLevel, 1, 5) : SpellCatalog.GetDefaultSpellLevel(this);
        public virtual SpellType Type => spellType;
        public virtual MagicSchool School => magicSchool;
        public Sprite Icon => icon;
        public virtual string Description => description;

        /// <summary>
        /// Which of the spells with rules in CombatRules this is, if any.
        /// </summary>
        public virtual SpellId Id => SpellId.None;

        public virtual SpellShape Shape => SpellShape.Target;

        /// <summary>
        /// Whether the spell is cast at a tile instead of a stack.
        /// </summary>
        public bool IsAreaOfEffect => Shape != SpellShape.Target && Shape != SpellShape.Chain;

        /// <summary>
        /// Whether this is the version for many stacks that a hero's perk adds to a spell.
        /// </summary>
        public virtual bool IsMass => false;

        /// <summary>
        /// Element that creature immunities, resistances and vulnerabilities to damaging spells refer to.
        /// </summary>
        public virtual SpellElement Element => SpellElement.None;

        public virtual SpellEffectKind EffectKind => SpellEffectKind.Unsupported;

        /// <summary>
        /// Whether this spell, hostile or friendly, has any effect on the stack.
        /// </summary>
        public bool CanAffect(ITimelineParticipant caster, CreatureStack target) => target != null && !target.IsDead && FindObjection(caster, target) == null;

        /// <summary>
        /// Why the spell has no effect on a living stack, or null if it has.
        /// </summary>
        public virtual string FindObjection(ITimelineParticipant caster, CreatureStack target)
        {
            if (Element != SpellElement.Physical)
            {
                if (target.IsImmuneToMagic) return "Immune to Magic";
                if (SpellLevel <= target.SpellImmunity) return $"Immune to spells up to level {target.SpellImmunity}";
            }
            return CombatRules.IsImmuneToSpell(target.Traits, EffectKind, Element) ? $"Immune to {SpellName}" : null;
        }

        /// <summary>
        /// Whether the spell may be cast at stacks of this side.
        /// </summary>
        public virtual bool CanTarget(ITimelineParticipant caster, CreatureStack target) => (target.PlayerIndex == caster.PlayerIndex) == (Type == SpellType.Buff);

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
        /// Whether a spell aimed like this can be cast. Areas may be empty.
        /// </summary>
        public bool CanCastAt(ITimelineParticipant caster, in SpellAim aim) => IsAreaOfEffect ? FindAreaObjection(caster, aim) == null : CanAffect(caster, aim.target);

        /// <summary>
        /// Why the spell cannot be cast at these tiles, as far as the caster can see, or null if it can.
        /// </summary>
        public virtual string FindAreaObjection(ITimelineParticipant caster, in SpellAim aim) => null;

        /// <summary>
        /// Extra Spell Power that the caster's perks give this spell.
        /// </summary>
        public int GetPowerBonus(ITimelineParticipant caster)
        {
            return caster is Heroes.Hero hero && hero.HasPerk(CombatRules.GetPowerPerk(Id)) ? CombatRules.PerkPowerBonus : 0;
        }

        /// <summary>
        /// Line about the perk that strengthens this spell; empty without one.
        /// </summary>
        protected string DescribePowerBonus(ITimelineParticipant caster)
        {
            int bonus = GetPowerBonus(caster);
            if (bonus == 0) return "";
            string perk = CombatRules.GetPowerPerk(Id); // Like master_of_life
            int start = perk.LastIndexOf('_') + 1;
            return $"\nMaster of {char.ToUpperInvariant(perk[start])}{perk.Substring(start + 1)}: <b>+{bonus}</b> Spell Power";
        }

        protected static bool IsNeutral(ITimelineParticipant caster) => caster is CreatureStack stack && stack.IsNeutral;

        /// <summary>
        /// Executes the spell.
        /// </summary>
        public abstract void Apply(ITimelineParticipant caster, in SpellAim aim, SpellMastery mastery);
    }
}
