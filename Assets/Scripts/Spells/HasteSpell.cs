using UnityEngine;
using HommClone.Creatures;
using HommClone.Turns;

namespace HommClone.Spells
{
    [CreateAssetMenu(fileName = "HasteSpell", menuName = "HOMM/Spells/Haste")]
    public class HasteSpell : Spell
    {
        public override SpellEffectKind EffectKind => SpellEffectKind.Haste;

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
            if (caster == null || !CanAffect(target)) return;

            float initiativeIncrease = SpellFormulas.GetInitiativeChange(target.Initiative, GetMagnitude(mastery));
            int duration = caster.SpellPower; // Duration is equal to SpellPower

            Debug.Log($"[Spell Cast] {caster.Name} casts Haste on {target.gameObject.name}. Initiative: {target.Initiative} -> {target.Initiative + initiativeIncrease}. Duration: {duration} rounds.");

            // Apply initiative modifier
            target.AddInitiativeModifier(initiativeIncrease);

            // Add status effect to target to restore initiative when the spell expires
            target.AddStatusEffect(new ActiveStatusEffect
            {
                effectName = "Haste",
                duration = duration,
                initiativeChange = initiativeIncrease,
                onRemove = (s) =>
                {
                    s.AddInitiativeModifier(-initiativeIncrease);
                    Debug.Log($"[Spell Expired] Haste expired on {s.gameObject.name}. Removed initiative boost (-{initiativeIncrease}).");
                }
            });

            // Spawn floating text in a nice bright gold/yellow color
            var uiManager = FindFirstObjectByType<UI.BattleUIManager>();
            if (uiManager != null)
            {
                uiManager.SpawnDamageText(target.transform.position + Vector3.up * 1.8f, $"Hasted!\n<color=#ffe044><size=75%>+{initiativeIncrease:F1} Initiative</size></color>", new Color(1f, 0.85f, 0.2f));
            }
            UI.BattleUIManager.LogCombatEvent(
                $"{UI.BattleUIManager.FormatParticipantTag(caster.Name, caster.PlayerIndex)} casts <color={UI.MedievalUITheme.HexGold}>Haste</color> on {UI.BattleUIManager.FormatParticipantTag(target.Name, target.PlayerIndex)} (+{initiativeIncrease:F1} Init, {duration} rnds).");
        }
    }
}
