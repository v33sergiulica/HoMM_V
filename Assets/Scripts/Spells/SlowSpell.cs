using UnityEngine;
using HommClone.Creatures;
using HommClone.Turns;

namespace HommClone.Spells
{
    [CreateAssetMenu(fileName = "SlowSpell", menuName = "HOMM/Spells/Slow")]
    public class SlowSpell : Spell
    {
        public override SpellEffectKind EffectKind => SpellEffectKind.Slow;

        public override float GetMagnitude(SpellMastery mastery)
        {
            switch (mastery)
            {
                case SpellMastery.Intermediate: return 0.30f;
                case SpellMastery.Advanced: return 0.45f;
                case SpellMastery.Expert: return 0.60f;
                default: return 0.20f;
            }
        }

        public override void ApplyEffect(ITimelineParticipant caster, CreatureStack target, SpellMastery mastery)
        {
            if (caster == null || !CanAffect(target) || target.ResistsSpell(this)) return;

            float initiativeReduction = SpellFormulas.GetInitiativeChange(target.Initiative, GetMagnitude(mastery));
            int duration = caster.SpellPower; // Duration is equal to SpellPower

            Debug.Log($"[Spell Cast] {caster.Name} casts Slow on {target.gameObject.name}. Initiative: {target.Initiative} -> {target.Initiative - initiativeReduction}. Duration: {duration} rounds.");

            // Apply initiative modifier
            target.AddInitiativeModifier(-initiativeReduction);

            // Add status effect to target to restore initiative when the spell expires
            target.AddStatusEffect(new ActiveStatusEffect
            {
                effectName = "Slow",
                duration = duration,
                initiativeChange = -initiativeReduction,
                onRemove = (s) =>
                {
                    s.AddInitiativeModifier(initiativeReduction);
                    Debug.Log($"[Spell Expired] Slow expired on {s.gameObject.name}. Restored initiative (+{initiativeReduction}).");
                }
            });

            // Spawn floating text in a nice purple/violet color
            var uiManager = FindFirstObjectByType<UI.BattleUIManager>();
            if (uiManager != null)
            {
                uiManager.SpawnDamageText(target.transform.position + Vector3.up * 1.8f, $"Slowed!\n<color=#c080ff><size=75%>-{initiativeReduction:F1} Initiative</size></color>", new Color(0.75f, 0.5f, 1f));
            }
            UI.BattleUIManager.LogCombatEvent(
                $"{UI.BattleUIManager.FormatParticipantTag(caster.Name, caster.PlayerIndex)} casts <color=#C080FF>Slow</color> on {UI.BattleUIManager.FormatParticipantTag(target.Name, target.PlayerIndex)} (-{initiativeReduction:F1} Init, {duration} rnds).");
        }
    }
}
