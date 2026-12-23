using UnityEngine;
using HommClone.Creatures;
using HommClone.Turns;

namespace HommClone.Spells
{
    /// <summary>
    /// Haste and Slow: change a stack's Initiative for a number of turns. A new cast replaces the old one.
    /// </summary>
    public abstract class TempoSpell : Spell
    {
        private bool IsHaste => EffectKind == SpellEffectKind.Haste;
        private string Effect => IsHaste ? CreatureStack.HasteEffect : CreatureStack.SlowEffect;
        private string HexColor => IsHaste ? "#ffe044" : "#c080ff";

        /// <summary>
        /// Initiative the target gains or loses, measured without an earlier cast of the same spell.
        /// </summary>
        private float GetChange(CreatureStack target, SpellMastery mastery)
        {
            float change = CombatRules.GetInitiativeChange(target.GetInitiativeWithout(Effect), CombatRules.GetTempoShare(mastery));
            return IsHaste ? change : -change;
        }

        private static string Format(float change) => $"{(change < 0f ? "-" : "+")}{Mathf.Abs(change):F1} Initiative";

        public override string Summarize(ITimelineParticipant caster, SpellMastery mastery)
        {
            string text = IsHaste ? "Raises the Initiative of a friendly stack by" : "Lowers the Initiative of an enemy stack by";
            return $"{text} <b>{CombatRules.GetTempoShare(mastery):P0}</b> for {CombatRules.GetSpellDuration(caster.SpellPower)} turns ({Describe(mastery)}).";
        }

        public override string DescribeEffect(ITimelineParticipant caster, CreatureStack target, SpellMastery mastery)
        {
            return $"Effect: <color={HexColor}><b>{Format(GetChange(target, mastery))}</b></color>\n" +
                   $"Duration: <b>{CombatRules.GetSpellDuration(caster.SpellPower)}</b> turns";
        }

        public override void ApplyEffect(ITimelineParticipant caster, CreatureStack target, SpellMastery mastery)
        {
            if (caster == null || !CanAffect(target) || target.ResistsSpell(this)) return;

            float change = GetChange(target, mastery);
            int duration = CombatRules.GetSpellDuration(caster.SpellPower);
            Debug.Log($"[Spell Cast] {caster.Name} casts {SpellName} on {target.gameObject.name}. {Format(change)} for {duration} turns.");

            target.AddStatusEffect(new ActiveStatusEffect
            {
                effectName = Effect,
                duration = duration,
                initiativeChange = change,
                onRemove = stack => stack.AddInitiativeModifier(-change)
            });
            target.AddInitiativeModifier(change);

            var uiManager = FindFirstObjectByType<UI.BattleUIManager>();
            if (uiManager != null)
            {
                uiManager.SpawnDamageText(target.transform.position + Vector3.up * 1.8f, $"<color={HexColor}>{(IsHaste ? "Hasted!" : "Slowed!")}\n<size=75%>{Format(change)}</size></color>", Color.white);
            }
            UI.BattleUIManager.LogCombatEvent(
                $"{UI.BattleUIManager.FormatParticipantTag(caster.Name, caster.PlayerIndex)} casts <color={HexColor}>{SpellName}</color> on {UI.BattleUIManager.FormatParticipantTag(target.Name, target.PlayerIndex)} ({Format(change)}, {duration} turns).");
        }
    }
}
