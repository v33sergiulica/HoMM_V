using System.Collections.Generic;
using UnityEngine;
using HommClone.Spells;

namespace HommClone.Creatures
{
    /// <summary>
    /// Data sheets of the creatures and objects that Summoning spells call into the battle.
    /// </summary>
    public static class ConjuredCreatures
    {
        private const string ElementalPath = "Creatures/Neutrals/Tier_4/{0}_Elemental";
        private const string PhoenixPath = "Creatures/Neutrals/Tier_7/Phoenix";

        private static readonly Dictionary<(SpellId, SpellMastery, int, int), CreatureData> _conjured = new Dictionary<(SpellId, SpellMastery, int, int), CreatureData>();

        /// <summary>
        /// Data of what a spell calls, or null if the spell calls nobody new or the asset is missing.
        /// </summary>
        /// <param name="spellPower">With the bonus of the perk that helps the spell.</param>
        public static CreatureData Get(SpellId id, SpellMastery mastery, int spellPower, int casterLevel)
        {
            switch (id)
            {
                case SpellId.SummonElementals:
                    return Load(string.Format(ElementalPath, GetName(CombatRules.ArenaElement)));
                case SpellId.ArcaneCrystal:
                case SpellId.BladeBarrier:
                case SpellId.SummonHive:
                case SpellId.ConjurePhoenix:
                    break;
                default:
                    return null;
            }

            var key = (id, mastery, spellPower, casterLevel);
            if (_conjured.TryGetValue(key, out CreatureData data) && data != null) return data;

            ConjuredStats stats = CombatRules.GetConjuredStats(id, mastery, spellPower, casterLevel);
            CreatureData model = id == SpellId.ConjurePhoenix ? Load(PhoenixPath) : null;
            if (id == SpellId.ConjurePhoenix)
            {
                if (model == null) return null;
                stats.power = CombatRules.GetScaledPower(model.AIValue,
                    CombatRules.GetStrength(model.MinDamage, model.MaxDamage, model.Attack, model.MaxHealth, model.Defense),
                    CombatRules.GetStrength(stats.minDamage, stats.maxDamage, stats.attack, stats.health, stats.defense));
            }
            return _conjured[key] = CreatureData.Conjure(GetName(id), stats, model);
        }

        /// <summary>
        /// How many creatures a spell calls. Objects and the Phoenix come alone.
        /// </summary>
        public static int GetCount(SpellId id, SpellMastery mastery, int spellPower)
        {
            return id == SpellId.SummonElementals ? CombatRules.GetSummoningAmount(id, mastery, spellPower) : 1;
        }

        private static CreatureData Load(string path)
        {
            CreatureData data = Resources.Load<CreatureData>(path);
            if (data == null) Debug.LogError($"[Summoning] There is no creature at Resources/{path}.");
            return data;
        }

        private static string GetName(SpellElement element) => element == SpellElement.Fire || element == SpellElement.Water || element == SpellElement.Air ? element.ToString() : "Earth";

        private static string GetName(SpellId id)
        {
            switch (id)
            {
                case SpellId.ArcaneCrystal: return "Arcane Crystal";
                case SpellId.BladeBarrier: return "Blade Barrier";
                case SpellId.SummonHive: return "Wasp Hive";
                default: return "Phoenix";
            }
        }
    }
}
