using System.Collections.Generic;
using System.Text;
using HommClone.Creatures;
using HommClone.Spells;
using HommClone.World;

namespace HommClone.Network
{
    /// <summary>
    /// Whether two copies of the game have the same rules. Two battles can only stay the same if they do.
    /// </summary>
    public static class GameRules
    {
        private static int? _fingerprint;

        /// <summary>
        /// A number that differs as soon as a creature, a spell or a duel does.
        /// </summary>
        public static int Fingerprint => _fingerprint ??= Hash(Describe());

        /// <summary>
        /// The same number for the same text on every PC, unlike the hash code of a string.
        /// </summary>
        public static int Hash(string text)
        {
            unchecked
            {
                uint hash = 2166136261;
                foreach (char letter in text) hash = (hash ^ letter) * 16777619;
                return (int)hash;
            }
        }

        private static string Describe()
        {
            var lines = new List<string>();
            foreach (CreatureData creature in SaveSystem.GetAllCreatures())
            {
                if (creature == null) continue;
                var line = new StringBuilder("C ").Append(creature.CreatureName);
                foreach (int value in new[]
                {
                    creature.MaxHealth, creature.Attack, creature.Defense, creature.Initiative, creature.Speed, creature.MinDamage, creature.MaxDamage,
                    creature.MaxAmmo, creature.MaxMana, creature.Tier, creature.IsLarge ? 1 : 0, creature.IsRanged ? 1 : 0, (int)creature.FactionType
                }) line.Append(' ').Append(value);
                foreach (CreatureAbility ability in creature.Abilities) line.Append(' ').Append(ability != null ? ability.AbilityName : "-");
                foreach (CreatureSpellEntry entry in creature.InnateSpells) line.Append(' ').Append(entry.spell != null ? entry.spell.SpellName : "-").Append((int)entry.mastery);
                lines.Add(line.ToString());
            }
            foreach (Spell spell in SpellCatalog.GetAllSpells())
            {
                if (spell != null) lines.Add($"S {spell.SpellName} {spell.ManaCost} {spell.SpellLevel} {(int)spell.School} {(int)spell.Id}");
            }
            foreach (QuickDuel duel in QuickDuelCatalog.Duels) lines.Add($"D {duel.name} {Describe(duel.player)} {Describe(duel.enemy)}");
            lines.Sort(string.CompareOrdinal);
            return string.Join("\n", lines);
        }

        private static string Describe(QuickDuelSide side) => side == null
            ? "-"
            : $"{side.heroName} {side.attack} {side.defense} {side.spellPower} {side.knowledge} {side.level} {string.Join(",", side.expertSkills)} {string.Join(",", side.perks)} {string.Join(",", side.spells)} {string.Join(",", side.army)}";
    }
}
