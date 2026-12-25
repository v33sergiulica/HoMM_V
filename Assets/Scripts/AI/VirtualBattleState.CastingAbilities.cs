using UnityEngine;
using HommClone.Creatures;
using HommClone.Spells;

namespace HommClone.AI
{
    /// <summary>
    /// Abilities that cast a spell. Mirrors CreatureStack.CastingAbilities.cs, with random effects at their expected value.
    /// </summary>
    public partial class VirtualBattleState
    {
        /// <summary>
        /// What Random Curse and Random Blessing may cast, by SpellId.
        /// </summary>
        private static readonly VirtualSpell[] DjinnSpells = CreateDjinnSpells(false);
        private static readonly VirtualSpell[] NeutralDjinnSpells = CreateDjinnSpells(true);

        private static VirtualSpell GetDjinnSpell(VirtualStackState user, SpellId id) => (user.isNeutral ? NeutralDjinnSpells : DjinnSpells)[(int)id];

        private static VirtualSpell[] CreateDjinnSpells(bool isNeutral)
        {
            var spells = new VirtualSpell[byte.MaxValue + 1];
            foreach (bool isFriendly in new[] { true, false })
            {
                foreach (SpellId id in CombatRules.GetRandomSpells(ActivatedAbility.RandomBlessing, isFriendly))
                {
                    EffectSpellData data = CombatRules.GetEffectSpell(id);
                    spells[(int)id] = new VirtualSpell { name = data.name, id = id, kind = data.kind, mastery = CombatRules.DjinnMastery, level = data.level, isWeakened = isNeutral };
                }
            }
            return spells;
        }

        // --- With a blow ---

        /// <summary>
        /// Casts the curses that come with a blow. Returns the chance that none of them blinds the target.
        /// </summary>
        /// <param name="hitChance">Chance that the blow landed.</param>
        /// <param name="trigger">Chance of on-hit abilities to trigger if it did.</param>
        /// <param name="onEveryHit">Those of every hit, or those that only come with the stack's own attack at its target.</param>
        /// <param name="isMelee">Whether those that only work in melee come along.</param>
        private float CastHitSpells(VirtualStackState attacker, VirtualStackState target, float hitChance, float trigger, bool onEveryHit, bool isMelee)
        {
            float sightChance = 1f;
            if (!attacker.abilities.Has(CombatRules.AnyHitSpell)) return sightChance;
            foreach (HitSpell curse in CombatRules.HitSpells)
            {
                if (curse.isOnEveryHit != onEveryHit || (curse.isMeleeOnly && !isMelee) || !attacker.abilities.Has(curse.ability) || CombatRules.IsImmuneToHitEffect(curse.ability, target.traits)) continue;
                int choices = CombatRules.CountWorking(curse.spells, target.traits, target.immunity.amount);
                if (choices == 0) continue;
                GetNeighbourTraits(target, out CreatureTrait allies, out _);
                float chance = curse.isCertain ? hitChance : hitChance * trigger;
                if (CombatRules.CanResistMagic(target.traits, allies)) chance *= 1f - CombatRules.SpellResistChance;
                int spellPower = curse.spellPower > 0 ? curse.spellPower : attacker.SpellPower;
                for (int i = 0; i < choices; i++)
                {
                    SpellId id = CombatRules.GetWorking(curse.spells, i, target.traits, target.immunity.amount);
                    target.SufferHitSpell(id, CombatRules.GetDarkAmount(id, curse.mastery, spellPower), CombatRules.GetDarkTurns(id, curse.mastery, spellPower), attacker, chance / choices);
                    if (id == SpellId.Blindness) sightChance *= 1f - chance / choices;
                }
            }
            return sightChance;
        }

        /// <summary>
        /// Curses of a stack's own attack at its target, and Purge. Returns the chance that the target can still strike back.
        /// </summary>
        private float CastAttackSpells(VirtualStackState attacker, VirtualStackState target, float hitChance, float trigger, bool isMelee)
        {
            if (target.IsDead || !attacker.abilities.Has(CombatRules.AnyHitSpell | CombatAbility.Purge)) return 1f;
            float sightChance = CastHitSpells(attacker, target, hitChance, trigger, onEveryHit: false, isMelee);
            if (attacker.abilities.Has(CombatAbility.Purge)) target.Purge(hitChance * trigger);
            return sightChance;
        }

        // --- At random ---

        /// <summary>
        /// Mirrors CreatureStack.CouldCleanse.
        /// </summary>
        private static bool CouldCleanse(VirtualStackState user, VirtualStackState target)
        {
            return target.homePlayer != user.playerIndex ? target.CountBlessings() > 0 : target.IsCursed;
        }

        private void CastRandomSpell(VirtualStackState user, VirtualStackState target)
        {
            SpellId[] spells = CombatRules.GetRandomSpells(user.ability, target.playerIndex == user.playerIndex);
            CreatureTrait traits = target.traits;
            int immunity = target.immunity.amount;
            bool canBeCleansed = CouldCleanse(user, target);
            int choices = CombatRules.CountWorking(spells, traits, immunity, canBeCleansed);
            for (int i = 0; i < choices; i++)
            {
                VirtualSpell spell = GetDjinnSpell(user, CombatRules.GetWorking(spells, i, traits, immunity, canBeCleansed));
                CastEffect(user, spell, target, target.gridPosition, user.SpellPower, 1f / choices);
            }
        }

        /// <summary>
        /// Rough gain in power from Random Curse or Random Blessing: the average of what it may cast.
        /// </summary>
        /// <param name="weight">Worth of an effect in the evaluation, from MinimaxSettings.weightTempo.</param>
        public float GetRandomSpellValue(VirtualStackState user, VirtualStackState target, float weight)
        {
            SpellId[] spells = CombatRules.GetRandomSpells(user.ability, target.playerIndex == user.playerIndex);
            bool canBeCleansed = CouldCleanse(user, target);
            int choices = CombatRules.CountWorking(spells, target.traits, target.immunity.amount, canBeCleansed);
            float total = 0f;
            for (int i = 0; i < choices; i++)
            {
                SpellId id = CombatRules.GetWorking(spells, i, target.traits, target.immunity.amount, canBeCleansed);
                total += GetEffectValue(user, GetDjinnSpell(user, id), target, weight);
            }
            return choices == 0 ? 0f : total / choices;
        }
    }

    public partial class VirtualStackState
    {
        /// <summary>
        /// A curse that a blow casts with the given chance. Unlikely Blindness and Frenzy only cost the time that the stack is
        /// expected to lose.
        /// </summary>
        public void SufferHitSpell(SpellId id, int amount, float turns, VirtualStackState caster, float chance)
        {
            if (chance <= 0f) return;
            if (chance >= 0.5f || (id != SpellId.Blindness && id != SpellId.Frenzy))
            {
                Afflict(id, amount, turns, caster, chance);
                return;
            }
            float delay = 100f * chance * (id == SpellId.Frenzy ? turns : CountTurnsWithin(turns));
            atb -= delay;
            if (id == SpellId.Frenzy) return;
            sleepDelay += delay; // A hit ends it, as it ends sleep
        }
    }
}
