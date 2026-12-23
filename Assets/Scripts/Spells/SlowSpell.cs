using UnityEngine;
using HommClone.Creatures;
using HommClone.Turns;

namespace HommClone.Spells
{
    /// <summary>
    /// Lowers a stack's Initiative for a number of turns. A new cast replaces the old one.
    /// </summary>
    [CreateAssetMenu(fileName = "SlowSpell", menuName = "HOMM/Spells/Slow")]
    public class SlowSpell : Spell
    {
        private const string HexColor = "#c080ff";

        public override SpellEffectKind EffectKind => SpellEffectKind.Slow;

        /// <summary>
        /// Initiative the target loses, measured without an earlier cast.
        /// </summary>
        private static float GetPenalty(CreatureStack target, SpellMastery mastery)
        {
            return CombatRules.GetSlowPenalty(target.GetInitiativeWithout(CreatureStack.SlowEffect), mastery);
        }

        public override string Summarize(ITimelineParticipant caster, SpellMastery mastery)
        {
            return $"Lowers the Initiative of an enemy stack by <b>{CombatRules.GetSlowShare(mastery):P0}</b> for {CombatRules.GetSpellDuration(caster.SpellPower)} turns ({Describe(mastery)}).";
        }

        public override string DescribeEffect(ITimelineParticipant caster, CreatureStack target, SpellMastery mastery)
        {
            return $"Effect: <color={HexColor}><b>-{GetPenalty(target, mastery):F1} Initiative</b></color>\n" +
                   $"Duration: <b>{CombatRules.GetSpellDuration(caster.SpellPower)}</b> turns";
        }

        public override void Apply(ITimelineParticipant caster, in SpellAim aim, SpellMastery mastery)
        {
            CreatureStack target = aim.target;
            if (caster == null || !CanAffect(target) || target.ResistsSpell(this)) return;

            float penalty = GetPenalty(target, mastery);
            int duration = CombatRules.GetSpellDuration(caster.SpellPower);
            Debug.Log($"[Spell Cast] {caster.Name} casts {SpellName} on {target.gameObject.name}. -{penalty:F1} Initiative for {duration} turns.");

            target.AddStatusEffect(new ActiveStatusEffect
            {
                effectName = CreatureStack.SlowEffect,
                duration = duration,
                initiativeChange = -penalty,
                nature = EffectNature.Curse,
                casterLevel = caster.CasterLevel,
                onRemove = stack => stack.AddInitiativeModifier(penalty)
            });
            target.AddInitiativeModifier(-penalty);

            var uiManager = FindFirstObjectByType<UI.BattleUIManager>();
            if (uiManager != null)
            {
                uiManager.SpawnDamageText(target.transform.position + Vector3.up * 1.8f, $"<color={HexColor}>Slowed!\n<size=75%>-{penalty:F1} Initiative</size></color>", Color.white);
            }
            UI.BattleUIManager.LogCombatEvent(
                $"{UI.BattleUIManager.FormatParticipantTag(caster.Name, caster.PlayerIndex)} casts <color={HexColor}>{SpellName}</color> on {UI.BattleUIManager.FormatParticipantTag(target.Name, target.PlayerIndex)} (-{penalty:F1} Initiative, {duration} turns).");
        }
    }
}
