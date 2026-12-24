using UnityEngine;
using HommClone.Creatures;
using HommClone.Turns;

namespace HommClone.Spells
{
    /// <summary>
    /// A Dark Magic spell that deals no damage itself: curses, mind control and Vampirism.
    /// </summary>
    public class DarkSpell : EffectSpell
    {
        public override SpellType Type => Id == SpellId.Vampirism ? SpellType.Buff : SpellType.Debuff;
        public override MagicSchool School => MagicSchool.Dark;
        protected override string HexColor => "#c080ff";

        public override string FindObjection(ITimelineParticipant caster, CreatureStack target)
        {
            string objection = base.FindObjection(caster, target);
            if (objection != null || Id != SpellId.PuppetMaster) return objection;
            return CombatRules.CanControl(target.Data.Tier, caster.GetMasteryForSpell(this)) ? null : "Only an Expert can control creatures of tier 7";
        }

        private int GetAmount(ITimelineParticipant caster, SpellMastery mastery)
        {
            int amount = CombatRules.GetDarkAmount(Id, mastery, caster.SpellPower);
            return Id == SpellId.Decay ? CombatRules.WeakenNeutral(amount, IsNeutral(caster)) : amount;
        }

        // --- Texts ---

        protected override string DescribeMass()
        {
            bool isEveryone = Shape == SpellShape.Army;
            return Description.Replace("an enemy stack", isEveryone ? "all enemy stacks" : "enemy stacks in 4x4 tiles")
                .Replace("a living enemy stack", isEveryone ? "all living enemy stacks" : "living enemy stacks in 4x4 tiles");
        }

        protected override string DescribePower(ITimelineParticipant caster, SpellMastery mastery)
        {
            int amount = GetAmount(caster, mastery);
            float turns = CombatRules.GetDarkTurns(Id, mastery, caster.SpellPower);
            string duration = $" for {turns:0.##} {(turns == 1f ? "turn" : "turns")}";
            switch (Id)
            {
                case SpellId.Weakness: return amount >= 100 ? $"Always deals <b>minimum damage</b>{duration}" : $"Maximum damage: <b>-{amount}%</b> of the way to the minimum{duration}";
                case SpellId.Slow: return $"Initiative: <b>-{amount}%</b>{duration}";
                case SpellId.Sorrow: return $"Morale and Luck: <b>-{amount}</b>{duration}";
                case SpellId.Vulnerability: return $"Defense: <b>-{amount}</b>{duration}. Several casts add up";
                case SpellId.Decay: return $"Earth damage: <b>{amount}</b> after each of its next {turns:0} actions";
                case SpellId.Suffering: return $"Attack: <b>-{amount}</b>{duration}";
                case SpellId.Confusion: return amount >= 100 ? $"<b>Cannot shoot or strike back</b>{duration}" : $"Damage of shots and retaliation: <b>-{amount}%</b>{duration}";
                case SpellId.Frenzy: return $"Damage: <b>+{amount}%</b> for its next {(turns == 1f ? "action" : $"{turns:0} actions")}. Cannot be dispelled";
                case SpellId.Blindness: return $"Cannot act{duration}{(amount > 0 ? ". <b>Does not strike back</b> at the attack that wakes it" : "")}";
                case SpellId.PuppetMaster: return $"Obeys the caster{duration}, with <b>{amount}%</b> of its Initiative. Only one stack at a time{(mastery == SpellMastery.Expert ? "" : ", and none of tier 7")}";
                default: return $"Drains <b>{amount}%</b> of its damage as life{duration}";
            }
        }

        public override string DescribeEffect(ITimelineParticipant caster, CreatureStack target, SpellMastery mastery)
        {
            int amount = GetAmount(caster, mastery);
            float turns = CombatRules.GetDarkTurns(Id, mastery, caster.SpellPower);
            string duration = $"\nDuration: <b>{turns:0.##}</b> {(turns == 1f ? "turn" : "turns")}";
            switch (Id)
            {
                case SpellId.Weakness:
                    int strength = target.GetEffectAmount(CreatureStack.StrengthEffect);
                    return $"Damage before Attack and Defense: {target.GetMinimumRoll()}-{target.GetMaximumRoll()} -> " +
                           $"<b>{target.GetMinimumRoll(target.Count, strength, amount)}-{target.GetMaximumRoll(target.Count, amount)}</b>{duration}";
                case SpellId.Slow:
                    float initiative = target.GetInitiativeWithout(CreatureStack.SlowEffect);
                    return $"Initiative: {target.Initiative:0.0} -> <b>{target.GetInitiativeFrom(Mathf.Max(1f, initiative - CombatRules.GetSlowPenalty(initiative, amount))):0.0}</b>{duration}";
                case SpellId.Sorrow:
                    return $"Morale and Luck: <b>-{amount}</b>{(target.IsUndead || target.Traits.Has(CreatureTrait.Mechanical) ? " (its Morale never changes)" : "")}{duration}";
                case SpellId.Vulnerability:
                    int total = target.GetEffectAmount(CreatureStack.VulnerabilityEffect) + amount;
                    return $"Defense: {target.Defense} -> <b>{Mathf.Max(Mathf.Min(0, target.Defense), target.Defense - amount)}</b>{(total > amount ? $" ({total} in all)" : "")}{duration}";
                case SpellId.Decay:
                    target.GetNeighbourTraits(out CreatureTrait allies, out CreatureTrait enemies);
                    int damage = CombatRules.GetDecayDamage(amount, target.Traits, allies, enemies);
                    return $"<b>{damage}</b> damage (kills {target.CalculateCasualties(target, damage)}) after each of its next <b>{turns:0}</b> actions";
                case SpellId.Suffering:
                    int attack = target.Attack + target.GetEffectAmount(CreatureStack.SufferingEffect);
                    return $"Attack: {target.Attack} -> <b>{Mathf.Max(Mathf.Min(0, attack), attack - amount)}</b>{duration}";
                case SpellId.Confusion:
                    return (amount >= 100 ? "<b>Cannot shoot or strike back</b>" : $"Damage of shots and retaliation: <b>-{amount}%</b>") + duration;
                case SpellId.Frenzy:
                    return $"Attacks whoever is closest, with <b>+{amount}%</b> damage\nDuration: <b>{turns:0}</b> {(turns == 1f ? "action" : "actions")}";
                case SpellId.Blindness:
                    return $"Cannot act for <b>{turns:0.##}</b> turns, or until it is attacked{(amount > 0 ? "\nDoes not strike back at that attack" : "")}";
                case SpellId.PuppetMaster:
                    return $"Obeys you for <b>{turns:0.##}</b> turns\nInitiative: {target.Initiative:0.0} -> " +
                           $"<b>{CombatRules.GetControlledInitiative(target.AddSteadyMorale(target.InitiativeBeforeControl), amount):0.0}</b>. Never strikes back{(HasPuppet(caster) ? "\nReleases the stack you control now" : "")}";
                default:
                    float drain = target.LifeDrain - target.GetEffectAmount(CreatureStack.VampirismEffect) / 100f + amount / 100f;
                    return $"Drains <b>{drain:P0}</b> of its damage as life, and counts as undead{(target.IsControlled ? "\nFrees it from your control!" : "")}{duration}";
            }
        }

        private static bool HasPuppet(ITimelineParticipant caster)
        {
            return CreatureStack.FindLiving(stack => ReferenceEquals(stack.FindEffect(CreatureStack.ControlEffect)?.caster, caster)).Count > 0;
        }

        // --- Casting ---

        protected override void ApplyTo(ITimelineParticipant caster, CreatureStack target, Vector2Int tile, SpellMastery mastery)
        {
            target.Afflict(Id, GetAmount(caster, mastery), CombatRules.GetDarkTurns(Id, mastery, caster.SpellPower), caster);
        }
    }
}
