using System.Collections.Generic;
using UnityEngine;
using HommClone.Creatures;
using HommClone.Turns;

namespace HommClone.Spells
{
    /// <summary>
    /// A spell that deals no damage. All of them take their numbers from CombatRules; SpellCatalog creates those that have
    /// no asset.
    /// </summary>
    public abstract class EffectSpell : Spell
    {
        private const int MaxListedTargets = 6;

        [SerializeField, HideInInspector] private SpellId spellId;
        private bool _isMass;

        /// <param name="isMass">Creates the version for many stacks, which costs a hero with the right perk twice the mana.</param>
        public static EffectSpell Create(SpellId id, bool isMass = false)
        {
            EffectSpell spell = CombatRules.IsLightSpell(id) ? CreateInstance<LightSpell>() : CreateInstance<DarkSpell>();
            spell.spellId = id;
            spell._isMass = isMass;
            spell.name = spell.SpellName;
            return spell;
        }

        protected EffectSpellData Rules => CombatRules.GetEffectSpell(Id);

        public override SpellId Id => spellId;
        public override bool IsMass => _isMass;
        public override string SpellName => IsMass ? $"Mass {Rules.name}" : Rules.name;
        public override int ManaCost => IsMass ? 2 * Rules.manaCost : Rules.manaCost;
        public override int SpellLevel => Rules.level;
        public override string Description => Rules.description;
        public override SpellEffectKind EffectKind => Rules.kind;
        public override SpellShape Shape => IsMass ? Rules.massShape : SpellShape.Target;
        protected abstract string HexColor { get; }

        /// <summary>
        /// Everybody the spell would reach, whether it works on them or not.
        /// </summary>
        /// <param name="viewer">Player who may only see what is visible to them, or DamageSpell.Everybody.</param>
        public List<CreatureStack> FindTargets(ITimelineParticipant caster, in SpellAim aim, int viewer)
        {
            if (!IsAreaOfEffect) return new List<CreatureStack> { aim.target };
            Vector2Int centre = aim.tile;
            return CreatureStack.FindLiving(stack =>
                (viewer == DamageSpell.Everybody ? !stack.IsDiving : !stack.IsHiddenFrom(viewer)) &&
                CanTarget(caster, stack) && CombatRules.IsInSpellArea(Shape, false, centre, stack.GridPosition, stack.IsLarge));
        }

        // --- Texts ---

        public override string Summarize(ITimelineParticipant caster, SpellMastery mastery)
        {
            return $"{(IsMass ? DescribeMass() : Description)}\n{DescribePower(caster, mastery)} ({Describe(mastery)})";
        }

        protected abstract string DescribeMass();
        protected abstract string DescribePower(ITimelineParticipant caster, SpellMastery mastery);

        /// <summary>
        /// Effect on everybody a mass spell reaches, for the tooltip.
        /// </summary>
        public string DescribeTargets(ITimelineParticipant caster, List<CreatureStack> targets, SpellMastery mastery)
        {
            string area = Shape == SpellShape.Square4 ? "Area: <b>4x4</b>" : $"Affects <b>all {(Type == SpellType.Buff ? "friendly" : "enemy")} stacks</b>";
            if (targets.Count == 0) return $"{area}\n<color={UI.MedievalUITheme.HexMuted}>Nobody in the area</color>";
            int listed = 0;
            foreach (CreatureStack target in targets)
            {
                if (listed++ == MaxListedTargets) return $"{area}\nand {targets.Count - MaxListedTargets} more";
                string objection = FindObjection(caster, target);
                string effect = objection ?? DescribeEffect(caster, target, mastery).Split('\n')[0];
                string resistance = objection == null && target.CanResistSpell(this) ? $" ({CombatRules.SpellResistChance:P0} to resist)" : "";
                area += $"\n<color={UI.MedievalUITheme.HexGold}>{target.Name}</color>: {effect}{resistance}";
            }
            return area;
        }

        // --- Casting ---

        public override void Apply(ITimelineParticipant caster, in SpellAim aim, SpellMastery mastery)
        {
            if (caster == null || !CanCastAt(caster, aim)) return;

            List<CreatureStack> targets = FindTargets(caster, aim, DamageSpell.Everybody);
            Debug.Log($"[Spell Cast] {caster.Name} casts {SpellName}. SpellPower: {caster.SpellPower}, Mastery: {mastery}, Stacks: {targets.Count}");
            string whom = IsAreaOfEffect || targets.Count == 0 ? "" : $" on {UI.BattleUIManager.FormatParticipantTag(aim.target.Name, aim.target.PlayerIndex)}";
            UI.BattleUIManager.LogCombatEvent($"{UI.BattleUIManager.FormatParticipantTag(caster.Name, caster.PlayerIndex)} casts <color={HexColor}>{SpellName}</color>{whom}.");

            Color color = SpellBurstVfx.GetColor(School == MagicSchool.Light ? SpellElement.Holy : SpellElement.Unholy);
            foreach (CreatureStack target in targets)
            {
                if (!CanAffect(caster, target) || target.ResistsSpell(this)) continue;
                SpellBurstVfx.Play(target, color);
                ApplyTo(caster, target, aim.tile, mastery);
            }
        }

        protected abstract void ApplyTo(ITimelineParticipant caster, CreatureStack target, Vector2Int tile, SpellMastery mastery);
    }
}
