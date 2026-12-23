using System.Collections.Generic;
using UnityEngine;
using HommClone.Creatures;
using HommClone.Turns;

namespace HommClone.Spells
{
    /// <summary>
    /// A Light Magic spell that deals no damage: blessings, Cleansing, Magical Immunity, Teleportation and Resurrection.
    /// All of them take their numbers from CombatRules; SpellCatalog creates those that have no asset.
    /// </summary>
    public class LightSpell : Spell
    {
        private const string HexColor = "#ffe044";
        private const int MaxListedTargets = 6;

        [SerializeField, HideInInspector] private SpellId spellId;
        private bool _isMass;

        /// <param name="isMass">Creates the version for many stacks, which costs a hero with the right perk twice the mana.</param>
        public static LightSpell Create(SpellId id, bool isMass = false)
        {
            LightSpell spell = CreateInstance<LightSpell>();
            spell.spellId = id;
            spell._isMass = isMass;
            spell.name = spell.SpellName;
            return spell;
        }

        private LightSpellData Rules => CombatRules.GetLightSpell(Id);

        public override SpellId Id => spellId;
        public override bool IsMass => _isMass;
        public override string SpellName => IsMass ? $"Mass {Rules.name}" : Rules.name;
        public override int ManaCost => IsMass ? 2 * Rules.manaCost : Rules.manaCost;
        public override int SpellLevel => Rules.level;
        public override SpellType Type => SpellType.Buff;
        public override MagicSchool School => MagicSchool.Light;
        public override string Description => Rules.description;
        public override SpellEffectKind EffectKind => Rules.kind;
        public override SpellShape Shape => !IsMass ? SpellShape.Target : Id == SpellId.Cleansing ? SpellShape.Square4 : SpellShape.Army;

        public override bool CanTarget(ITimelineParticipant caster, CreatureStack target) => Id == SpellId.Cleansing || base.CanTarget(caster, target);

        public override string FindObjection(CreatureStack target)
        {
            string objection = base.FindObjection(target);
            if (objection != null) return objection;
            if (Id == SpellId.Resurrection && !target.HasLosses) return "Nothing to heal";
            return Id == SpellId.Teleportation && target.IsAnchored ? "Holds its ground" : null;
        }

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
            string text = !IsMass ? Description
                : Id == SpellId.Cleansing ? "Removes harmful magic from every friendly stack in 4x4 tiles, and helpful magic from every enemy there."
                : Description.Replace("a friendly stack", "all friendly stacks");
            return $"{text}\n{DescribePower(caster, mastery)} ({Describe(mastery)})";
        }

        private string DescribePower(ITimelineParticipant caster, SpellMastery mastery)
        {
            int amount = Rules.amounts[(int)mastery];
            string duration = $" for {CombatRules.GetBlessingTurns(Id, mastery, caster.SpellPower)} turns";
            switch (Id)
            {
                case SpellId.DivineStrength: return amount >= 100 ? $"Always deals <b>maximum damage</b>{duration}" : $"Minimum damage: <b>+{amount}%</b> of the way to the maximum{duration}";
                case SpellId.Haste: return $"Initiative: <b>+{amount}%</b>{duration}";
                case SpellId.Endurance: return $"Defense: <b>+{amount}</b>{duration}";
                case SpellId.RighteousMight: return $"Attack: <b>+{amount}</b>{duration}";
                case SpellId.DeflectMissile: return $"Ranged damage taken: <b>-{amount}%</b>{duration}";
                case SpellId.Cleansing: return $"Chance to remove an effect: <b>{amount}%</b>, +3% per level above its caster, -3% per level below";
                case SpellId.Regeneration: return $"Heals <b>{CombatRules.GetBlessingAmount(Id, mastery, caster.SpellPower)}%</b> of one creature's health each turn{duration}";
                case SpellId.MagicalImmunity: return $"Immune to spells up to level <b>{amount}</b>{duration}";
                case SpellId.Resurrection: return $"Restores <b>{CombatRules.GetResurrectedHealth(mastery, caster.SpellPower)}</b> health. Each cast takes 10% of the creatures' original health until the battle ends";
                default: return "Heavy creatures need 2x2 free tiles";
            }
        }

        public override string DescribeEffect(ITimelineParticipant caster, CreatureStack target, SpellMastery mastery)
        {
            int amount = CombatRules.GetBlessingAmount(Id, mastery, caster.SpellPower);
            string duration = $"\nDuration: <b>{CombatRules.GetBlessingTurns(Id, mastery, caster.SpellPower)}</b> turns";
            switch (Id)
            {
                case SpellId.DivineStrength:
                    int highest = target.MaxDamage * target.Count;
                    return $"Damage before Attack and Defense: {target.GetMinimumRoll()}-{highest} -> <b>{target.GetMinimumRoll(amount)}-{highest}</b>{duration}";
                case SpellId.Haste:
                    float initiative = target.GetInitiativeWithout(CreatureStack.HasteEffect);
                    return $"Initiative: {target.Initiative:0.0} -> <b>{initiative + CombatRules.GetHasteBonus(initiative, amount):0.0}</b>{duration}";
                case SpellId.Endurance:
                    return $"Defense: {target.Defense} -> <b>{target.Defense - target.GetEffectAmount(CreatureStack.EnduranceEffect) + amount}</b>{duration}";
                case SpellId.RighteousMight:
                    return $"Attack: {target.Attack} -> <b>{target.Attack - target.GetEffectAmount(CreatureStack.MightEffect) + amount}</b>{duration}";
                case SpellId.DeflectMissile:
                    return $"Ranged damage taken: <b>-{amount}%</b>{duration}";
                case SpellId.Cleansing:
                    return DescribeDispel(target, target.PlayerIndex != caster.PlayerIndex, Rules.amounts[(int)mastery], caster.CasterLevel);
                case SpellId.Regeneration:
                    return $"Heals up to <b>{CombatRules.GetRegeneratedHealth(target.MaxHealth, amount)}</b> health each turn ({target.MissingHealth} missing now){duration}";
                case SpellId.MagicalImmunity:
                    string removed = $"{target.DescribeMagic(EffectNature.Curse)}{target.DescribeMagic(EffectNature.Blessing)}";
                    return $"Immune to spells up to level <b>{amount}</b>{duration}{(removed == "" ? "" : $"\nRemoves:{removed}")}";
                case SpellId.Resurrection:
                    target.PreviewResurrection(CombatRules.GetResurrectedHealth(mastery, caster.SpellPower), out int healed, out int revived, out int maxHealth);
                    return $"Restores <b>{healed}</b> health, revives <color={UI.MedievalUITheme.HexEmerald}><b>{revived}</b></color>\n" +
                           $"Health of each creature: {target.MaxHealth} -> <b>{maxHealth}</b> until the battle ends";
                default:
                    return "Choose the stack, then where to take it";
            }
        }

        private static string DescribeDispel(CreatureStack target, bool isPositive, int baseChance, int level)
        {
            string text = target.DescribeMagic(isPositive ? EffectNature.Blessing : EffectNature.Curse, baseChance, level);
            return text == "" ? $"No {(isPositive ? "helpful" : "harmful")} magic to remove" : $"Chance to remove:{text}";
        }

        /// <summary>
        /// Effect on everybody a mass spell reaches, for the tooltip.
        /// </summary>
        public string DescribeTargets(ITimelineParticipant caster, List<CreatureStack> targets, SpellMastery mastery)
        {
            string area = Shape == SpellShape.Square4 ? "Area: <b>4x4</b>" : "Affects <b>all friendly stacks</b>";
            if (targets.Count == 0) return $"{area}\n<color={UI.MedievalUITheme.HexMuted}>Nobody in the area</color>";
            int listed = 0;
            foreach (CreatureStack target in targets)
            {
                if (listed++ == MaxListedTargets) return $"{area}\nand {targets.Count - MaxListedTargets} more";
                string effect = FindObjection(target) ?? DescribeEffect(caster, target, mastery).Split('\n')[0];
                area += $"\n<color={UI.MedievalUITheme.HexGold}>{target.Name}</color>: {effect}";
            }
            return area;
        }

        // --- Casting ---

        public override void Apply(ITimelineParticipant caster, in SpellAim aim, SpellMastery mastery)
        {
            if (caster == null || !CanCastAt(aim)) return;

            List<CreatureStack> targets = FindTargets(caster, aim, DamageSpell.Everybody);
            Debug.Log($"[Spell Cast] {caster.Name} casts {SpellName}. SpellPower: {caster.SpellPower}, Mastery: {mastery}, Stacks: {targets.Count}");
            string whom = IsAreaOfEffect || targets.Count == 0 ? "" : $" on {UI.BattleUIManager.FormatParticipantTag(aim.target.Name, aim.target.PlayerIndex)}";
            UI.BattleUIManager.LogCombatEvent($"{UI.BattleUIManager.FormatParticipantTag(caster.Name, caster.PlayerIndex)} casts <color={HexColor}>{SpellName}</color>{whom}.");

            foreach (CreatureStack target in targets)
            {
                if (!CanAffect(target)) continue;
                SpellBurstVfx.Play(target, SpellBurstVfx.GetColor(SpellElement.Holy));
                ApplyTo(caster, target, aim.tile, mastery);
            }
        }

        private void ApplyTo(ITimelineParticipant caster, CreatureStack target, Vector2Int tile, SpellMastery mastery)
        {
            int amount = CombatRules.GetBlessingAmount(Id, mastery, caster.SpellPower);
            switch (EffectKind)
            {
                case SpellEffectKind.Cleansing:
                    target.Cleanse(target.PlayerIndex != caster.PlayerIndex, amount, caster.CasterLevel);
                    break;
                case SpellEffectKind.Immunity:
                    target.DispelAll();
                    target.Bless(Id, amount, CombatRules.GetBlessingTurns(Id, mastery, caster.SpellPower), caster.CasterLevel);
                    break;
                case SpellEffectKind.Teleportation:
                    target.TeleportTo(tile);
                    break;
                case SpellEffectKind.Resurrection:
                    target.Resurrect(CombatRules.GetResurrectedHealth(mastery, caster.SpellPower));
                    target.WeakenHealth();
                    break;
                default:
                    target.Bless(Id, amount, CombatRules.GetBlessingTurns(Id, mastery, caster.SpellPower), caster.CasterLevel);
                    break;
            }
        }
    }
}
