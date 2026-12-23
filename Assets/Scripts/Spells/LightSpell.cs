using UnityEngine;
using HommClone.Creatures;
using HommClone.Turns;

namespace HommClone.Spells
{
    /// <summary>
    /// A Light Magic spell that deals no damage: blessings, Cleansing, Magical Immunity, Teleportation and Resurrection.
    /// </summary>
    public class LightSpell : EffectSpell
    {
        public override SpellType Type => SpellType.Buff;
        public override MagicSchool School => MagicSchool.Light;
        protected override string HexColor => "#ffe044";

        public override bool CanTarget(ITimelineParticipant caster, CreatureStack target) => Id == SpellId.Cleansing || base.CanTarget(caster, target);

        public override string FindObjection(ITimelineParticipant caster, CreatureStack target)
        {
            string objection = base.FindObjection(caster, target);
            if (objection != null) return objection;
            if (Id == SpellId.Resurrection && !target.HasLosses) return "Nothing to heal";
            return Id == SpellId.Teleportation && target.IsAnchored ? "Holds its ground" : null;
        }

        // --- Texts ---

        protected override string DescribeMass() => Id == SpellId.Cleansing
            ? "Removes harmful magic from every friendly stack in 4x4 tiles, and helpful magic from every enemy there."
            : Description.Replace("a friendly stack", "all friendly stacks");

        protected override string DescribePower(ITimelineParticipant caster, SpellMastery mastery)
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
                    int lowest = target.GetMinimumRoll(target.Count, amount, target.GetEffectAmount(CreatureStack.WeaknessEffect));
                    return $"Damage before Attack and Defense: {target.GetMinimumRoll()}-{target.GetMaximumRoll()} -> <b>{lowest}-{target.GetMaximumRoll()}</b>{duration}";
                case SpellId.Haste:
                    float initiative = target.GetInitiativeWithout(CreatureStack.HasteEffect);
                    return $"Initiative: {target.InitiativeBeforeControl:0.0} -> <b>{initiative + CombatRules.GetHasteBonus(initiative, amount):0.0}</b>{duration}";
                case SpellId.Endurance:
                    return $"Defense: {target.Defense} -> <b>{target.Defense - target.GetEffectAmount(CreatureStack.EnduranceEffect) + amount}</b>{duration}";
                case SpellId.RighteousMight:
                    return $"Attack: {target.Attack} -> <b>{target.Attack - target.GetEffectAmount(CreatureStack.MightEffect) + amount}</b>{duration}";
                case SpellId.DeflectMissile:
                    return $"Ranged damage taken: <b>-{amount}%</b>{duration}";
                case SpellId.Cleansing:
                    return DescribeDispel(target, target.HomePlayer != caster.PlayerIndex, Rules.amounts[(int)mastery], caster.CasterLevel);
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

        // --- Casting ---

        protected override void ApplyTo(ITimelineParticipant caster, CreatureStack target, Vector2Int tile, SpellMastery mastery)
        {
            int amount = CombatRules.GetBlessingAmount(Id, mastery, caster.SpellPower);
            int turns = CombatRules.GetBlessingTurns(Id, mastery, caster.SpellPower); // Before a dispel frees a puppet that channels its power
            switch (EffectKind)
            {
                case SpellEffectKind.Cleansing:
                    target.Cleanse(target.HomePlayer != caster.PlayerIndex, amount, caster.CasterLevel);
                    break;
                case SpellEffectKind.Immunity:
                    target.DispelAll();
                    target.Bless(Id, amount, turns, caster.CasterLevel);
                    break;
                case SpellEffectKind.Teleportation:
                    target.TeleportTo(tile);
                    break;
                case SpellEffectKind.Resurrection:
                    target.Resurrect(CombatRules.GetResurrectedHealth(mastery, caster.SpellPower));
                    target.WeakenHealth();
                    break;
                default:
                    target.Bless(Id, amount, turns, caster.CasterLevel);
                    break;
            }
        }
    }
}
