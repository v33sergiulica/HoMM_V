using UnityEngine;

namespace HommClone.Turns
{
    /// <summary>
    /// Represents any participant in the combat timeline queue (e.g. CreatureStack or Hero).
    /// </summary>
    public interface ITimelineParticipant
    {
        string Name { get; }
        int PlayerIndex { get; }
        float ATB { get; set; }
        float Initiative { get; }
        Sprite Icon { get; }
        bool IsDead { get; }
        int SpellPower { get; }

        /// <summary>Decides how hard its magic is to remove, and how well it removes that of others.</summary>
        int CasterLevel { get; }
        Spells.SpellMastery GetMasteryForSpell(Spells.Spell spell);
        void OnTurnStart();
    }
}
