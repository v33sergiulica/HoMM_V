using System.Collections.Generic;
using System.Globalization;
using System.Text;
using HommClone.Combat.Sync;
using HommClone.Creatures;
using HommClone.Heroes;

namespace HommClone.Turns
{
    /// <summary>
    /// Sums up a battle, so that two players can tell whether they see the same one.
    /// </summary>
    public static class BattleChecksum
    {
        /// <summary>
        /// Everything that decides how the battle goes on, in the same order on every PC.
        /// </summary>
        public static string Describe(TurnManager battle)
        {
            var lines = new List<string>();
            foreach (ITimelineParticipant participant in battle.ActiveParticipants)
            {
                if (participant is CreatureStack stack && stack != null && !stack.IsDead)
                {
                    var effects = new List<string>();
                    foreach (ActiveStatusEffect effect in stack.ActiveEffects) effects.Add($"{effect.effectName} {effect.duration} {Format(effect.turnsLeft)} {effect.shield} {effect.amount}");
                    effects.Sort(string.CompareOrdinal);
                    lines.Add($"{stack.Data.CreatureName}/{stack.PlayerIndex}@{stack.GridPosition.x},{stack.GridPosition.y} x{stack.Count} h{stack.CurrentHealth} " +
                              $"a{stack.CurrentAmmo} m{stack.CurrentMana} t{Format(stack.ATB)} [{string.Join(",", effects)}]");
                }
                else if (participant is Hero hero && hero != null) lines.Add($"Hero/{hero.PlayerIndex} m{hero.CurrentMana} t{Format(hero.ATB)}");
            }
            lines.Sort(string.CompareOrdinal);

            var text = new StringBuilder();
            if (battle.ActiveUnit != null) text.Append(battle.ActiveUnit.Name).Append('/').Append(battle.ActiveUnit.PlayerIndex).Append(" acts | ");
            foreach (string line in lines) text.Append(line).Append(" | ");
            return text.Append("rolls ").Append(BattleRng.Shared.RollCount).ToString();
        }

        private static string Format(float value) => value.ToString("0.000", CultureInfo.InvariantCulture);
    }
}
