using System.Collections.Generic;
using UnityEngine;
using HommClone.Combat.Sync;
using HommClone.Spells;

namespace HommClone.Creatures
{
    /// <summary>
    /// Abilities that cast a spell: with a blow, or at random. The rules are in CombatRules.CastingAbilities.cs.
    /// </summary>
    public partial class CreatureStack
    {
        public bool IsChildOfTheLight => Traits.Has(CreatureTrait.ChildOfTheLight);

        // --- With a blow ---

        /// <summary>
        /// Casts the curses that come with a blow.
        /// </summary>
        /// <param name="onEveryHit">Those of every hit, or those that only come with the stack's own attack at its target.</param>
        /// <param name="isMelee">Whether those that only work in melee come along.</param>
        private void CastHitSpells(CreatureStack target, float chance, bool onEveryHit, bool isMelee)
        {
            if (!CombatAbilities.Has(CombatRules.AnyHitSpell)) return;
            foreach (HitSpell curse in CombatRules.HitSpells)
            {
                if (curse.isOnEveryHit != onEveryHit || (curse.isMeleeOnly && !isMelee) || target.IsDead || !RollsEffect(curse.ability, target, curse.isCertain ? 1f : chance)) continue;
                int choices = CombatRules.CountWorking(curse.spells, target.Traits, target.SpellImmunity);
                if (choices == 0) continue;
                SpellId id = CombatRules.GetWorking(curse.spells, choices == 1 ? 0 : BattleRng.Shared.NextInt(0, choices), target.Traits, target.SpellImmunity);
                if (target.ResistsMagic(CombatRules.GetEffectSpell(id).name)) continue;
                int spellPower = curse.spellPower > 0 ? curse.spellPower : SpellPower;
                target.Afflict(id, CombatRules.GetDarkAmount(id, curse.mastery, spellPower), CombatRules.GetDarkTurns(id, curse.mastery, spellPower), this);
            }
        }

        /// <summary>
        /// Curses of the stack's own attack at its target, and Purge. Returns true if the target was blinded just now, so
        /// that it cannot strike back.
        /// </summary>
        private bool CastAttackSpells(CreatureStack target, float chance, bool isMelee)
        {
            if (target.IsDead) return false;
            CastHitSpells(target, chance, onEveryHit: false, isMelee);
            if (target.HasMagicalEffect(isPositive: true) && RollsEffect(CombatAbility.Purge, target, chance)) target.LoseRandomBlessing();
            return target.IsBlind;
        }

        private void LoseRandomBlessing()
        {
            List<ActiveStatusEffect> blessings = activeEffects.FindAll(effect => effect.nature == EffectNature.Blessing);
            string lost = blessings[blessings.Count == 1 ? 0 : BattleRng.Shared.NextInt(0, blessings.Count)].effectName;
            RemoveEffect(lost);
            ShowEffect($"Purged!\n<size=75%>{lost}</size>", UI.MedievalUITheme.HexGold, "loses its", lost);
        }

        /// <summary>
        /// Tooltip lines about the magic that comes with an attack.
        /// </summary>
        private string DescribeHitSpells(CreatureStack target, float chance, bool isMelee)
        {
            string text = "";
            foreach (HitSpell curse in CombatRules.HitSpells)
            {
                if (!CombatAbilities.Has(curse.ability) || (curse.isMeleeOnly && !isMelee)) continue;
                if (CombatRules.IsImmuneToHitEffect(curse.ability, target.Traits)) continue;
                string names = ListWorking(curse.spells, target);
                if (names != "") text += $"\nCasts {names}{(curse.isCertain ? "" : $": {chance:P0}")}";
            }
            if (text != "") text += target.DescribeResistance();
            if (CombatAbilities.Has(CombatAbility.Purge) && target.HasMagicalEffect(isPositive: true)) text += $"\nPurges a blessing: {chance:P0}";
            return text;
        }

        private static string ListWorking(SpellId[] spells, CreatureStack target, bool canBeCleansed = false)
        {
            var names = new List<string>();
            foreach (SpellId id in spells)
            {
                if (CombatRules.WorksOn(id, target.Traits, target.SpellImmunity, canBeCleansed)) names.Add(CombatRules.GetEffectSpell(id).name);
            }
            if (names.Count < 2) return string.Concat(names);
            string last = names[names.Count - 1];
            names.RemoveAt(names.Count - 1);
            return $"{string.Join(", ", names)} or {last}";
        }

        private string DescribeResistance() => CanResistMagic() ? $"\nChance to resist: {CombatRules.SpellResistChance:P0}" : "";

        // --- At random ---

        /// <summary>
        /// Whether a stack is under any magic that this one would remove with Cleansing.
        /// </summary>
        private bool CouldCleanse(CreatureStack target) => target.HasMagicalEffect(isPositive: target.HomePlayer != playerIndex);

        private void CastRandomSpell(CreatureStack target)
        {
            SpellId[] spells = CombatRules.GetRandomSpells(Ability, target.playerIndex == playerIndex);
            bool canBeCleansed = CouldCleanse(target);
            int choices = CombatRules.CountWorking(spells, target.Traits, target.SpellImmunity, canBeCleansed);
            if (choices == 0) return;
            SpellId id = CombatRules.GetWorking(spells, BattleRng.Shared.NextInt(0, choices), target.Traits, target.SpellImmunity, canBeCleansed);
            SpellCatalog.Get(id).Apply(this, new SpellAim(target, target.gridPosition), CombatRules.DjinnMastery);
        }

        private string DescribeRandomSpells(CreatureStack target)
        {
            bool isFriendly = target.playerIndex == playerIndex;
            string names = ListWorking(CombatRules.GetRandomSpells(Ability, isFriendly), target, CouldCleanse(target));
            return $"\nCasts {names}\nUses left: {_abilityUsesLeft}{(isFriendly ? "" : target.DescribeResistance())}";
        }
    }
}
