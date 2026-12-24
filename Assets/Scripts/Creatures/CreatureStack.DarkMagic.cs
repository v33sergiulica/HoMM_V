using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using HommClone.Spells;

namespace HommClone.Creatures
{
    /// <summary>
    /// What Dark Magic does to a stack, and who commands it.
    /// </summary>
    public partial class CreatureStack
    {
        public const string WeaknessEffect = "Weakness";
        public const string SorrowEffect = "Sorrow";
        public const string VulnerabilityEffect = "Vulnerability";
        public const string DecayEffect = "Decay";
        public const string SufferingEffect = "Suffering";
        public const string ConfusionEffect = "Confusion";
        public const string FrenzyEffect = "Frenzy";
        public const string BlindnessEffect = "Blindness";
        public const string ControlEffect = "Puppet Master";
        public const string VampirismEffect = "Vampirism";

        /// <summary>
        /// What does not work on the undead and leaves a stack that Vampirism turns into one.
        /// </summary>
        private static readonly string[] EndedByVampirism = { ConfusionEffect, FrenzyEffect, BlindnessEffect, ControlEffect };

        /// <summary>
        /// Effects that last for a time instead of a number of turns.
        /// </summary>
        private static readonly string[] TimedEffects = { BlindnessEffect, ControlEffect };

        private const string DarkColor = "#c080ff";

        private int _homePlayer; // While an enemy commands the stack, 0 otherwise

        /// <summary>
        /// Whose army the stack belongs to, no matter who commands it now. The battle lasts as long as both armies do.
        /// </summary>
        public int HomePlayer => _homePlayer != 0 ? _homePlayer : playerIndex;

        public bool IsControlled => activeEffects.Count > 0 && FindEffect(ControlEffect) != null;
        public bool IsBlind => activeEffects.Count > 0 && FindEffect(BlindnessEffect) != null;
        public bool IsFrenzied => activeEffects.Count > 0 && FindEffect(FrenzyEffect) != null;

        /// <summary>
        /// Whether the next turn passes without an action.
        /// </summary>
        public bool MissesTurn => IsAsleep || IsBlind;

        /// <summary>
        /// Whether nobody decides what the stack does on its turn: it ends a dive, is in Frenzy or is a hive.
        /// </summary>
        public bool ActsOnItsOwn => _isDiving || IsFrenzied || IsHive;

        /// <summary>
        /// Whether this stack's own attack treats another as an enemy. In Frenzy it knows no friends.
        /// </summary>
        private bool IsHostileTo(CreatureStack other) => other != this && (other.playerIndex != playerIndex || IsFrenzied);

        /// <summary>
        /// Percent of the stack that forgets to shoot and to strike back.
        /// </summary>
        public int Confusion => GetEffectAmount(ConfusionEffect);

        /// <summary>
        /// Share of the damage it deals that the stack drains as life.
        /// </summary>
        public float LifeDrain => CombatRules.GetLifeDrain(CombatAbilities, GetEffectAmount(VampirismEffect));

        // --- Damage range ---

        /// <summary>
        /// Least and most damage the whole stack rolls, before Attack and Defense.
        /// </summary>
        public int GetMinimumRoll() => GetMinimumRoll(count, GetEffectAmount(StrengthEffect), GetEffectAmount(WeaknessEffect));
        public int GetMaximumRoll() => GetMaximumRoll(count, GetEffectAmount(WeaknessEffect));

        public int GetMinimumRoll(int creatures, int strength, int weakness)
        {
            return CombatRules.GetMinimumRoll(MinDamage, MaxDamage, creatures, strength, weakness, GetEffectAmount(FrenzyEffect));
        }

        public int GetMaximumRoll(int creatures, int weakness)
        {
            return CombatRules.GetMaximumRoll(MinDamage, MaxDamage, creatures, weakness, GetEffectAmount(FrenzyEffect));
        }

        /// <summary>
        /// Damage of a single creature, for the stack's data sheet.
        /// </summary>
        public int CurrentMinDamage => GetMinimumRoll(1, GetEffectAmount(StrengthEffect), GetEffectAmount(WeaknessEffect));
        public int CurrentMaxDamage => GetMaximumRoll(1, GetEffectAmount(WeaknessEffect));

        // --- Effects ---

        /// <summary>
        /// Puts an effect of Dark Magic on the stack, in place of an earlier one of the same spell. Only Vulnerability adds up.
        /// </summary>
        public void Afflict(SpellId id, int amount, float turns, Turns.ITimelineParticipant caster)
        {
            var effect = new ActiveStatusEffect
            {
                effectName = CombatRules.GetEffectSpell(id).name,
                duration = Mathf.CeilToInt(turns),
                amount = amount,
                nature = EffectNature.Curse,
                casterLevel = caster.CasterLevel
            };
            if (id == SpellId.Vulnerability) effect.amount = amount += GetEffectAmount(VulnerabilityEffect);
            RemoveEffect(effect.effectName);

            string change;
            switch (id)
            {
                case SpellId.Weakness:
                    change = amount >= 100 ? "Minimum damage" : $"-{amount}% maximum damage";
                    break;
                case SpellId.Slow:
                    float penalty = CombatRules.GetSlowPenalty(InitiativeBeforeControl, amount);
                    effect.initiativeChange = -penalty;
                    effect.onRemove = stack => stack.AddInitiativeModifier(penalty);
                    AddInitiativeModifier(-penalty);
                    change = $"-{penalty:0.0} Initiative";
                    break;
                case SpellId.Sorrow:
                    effect.onRemove = stack => stack.AddSorrow(-amount);
                    AddSorrow(amount);
                    change = $"-{amount} Morale and Luck";
                    break;
                case SpellId.Vulnerability:
                    effect.onRemove = stack => stack.AddDefenseBonus(amount);
                    AddDefenseBonus(-amount);
                    change = $"-{amount} Defense";
                    break;
                case SpellId.Suffering:
                    effect.onRemove = stack => stack.AddAttackBonus(amount);
                    AddAttackBonus(-amount);
                    change = $"-{amount} Attack";
                    break;
                case SpellId.Decay:
                    effect.hasOwnClock = true;
                    change = $"{amount} Earth damage per action";
                    break;
                case SpellId.Confusion:
                    change = $"-{amount}% shots and retaliation";
                    break;
                case SpellId.Frenzy:
                    effect.hasOwnClock = true;
                    effect.nature = EffectNature.Mundane; // Nothing dispels it
                    change = $"+{amount}% damage";
                    break;
                case SpellId.Blindness:
                    effect.hasOwnClock = true;
                    effect.turnsLeft = turns;
                    change = "Cannot act";
                    break;
                case SpellId.PuppetMaster:
                    effect.hasOwnClock = true;
                    effect.turnsLeft = turns;
                    effect.caster = caster;
                    effect.onRemove = stack => stack.PassTo(stack.HomePlayer);
                    change = $"Obeys {caster.Name}";
                    foreach (CreatureStack other in FindLiving(other => ReferenceEquals(other.FindEffect(ControlEffect)?.caster, caster))) other.RemoveEffect(ControlEffect);
                    PassTo(caster.PlayerIndex);
                    break;
                case SpellId.Vampirism:
                    effect.nature = EffectNature.Blessing;
                    foreach (string ended in EndedByVampirism) RemoveEffect(ended);
                    change = $"Drains {amount}% of its damage";
                    break;
                default:
                    return;
            }
            AddStatusEffect(effect);
            ShowEffect($"{effect.effectName}!\n<size=75%>{change}</size>", DarkColor, effect.nature == EffectNature.Blessing ? "receives" : "suffers from",
                $"{effect.effectName} ({change}, {effect.TimeLeft} turns)");
        }

        private void AddSorrow(int amount)
        {
            AddMoraleModifier(-amount);
            AddLuckModifier(-amount);
        }

        /// <summary>
        /// Takes the damage of Decay after the stack has acted, waiting included. Every dose uses up one of its turns.
        /// </summary>
        public void SufferDecay()
        {
            ActiveStatusEffect decay = FindEffect(DecayEffect);
            if (IsDead || decay == null) return;
            if (--decay.duration <= 0) activeEffects.Remove(decay);
            GetNeighbourTraits(out CreatureTrait allies, out CreatureTrait enemies);
            SufferEffectDamage(CombatRules.GetDecayDamage(decay.amount, Traits, allies, enemies), "suffers from <color=#C8A060>Decay</color>");
        }

        /// <summary>
        /// Runs down the TimedEffects.
        /// </summary>
        public void PassTime(float ticks)
        {
            if (activeEffects.Count == 0) return;
            float turns = Initiative * ticks / 100f;
            foreach (string effectName in TimedEffects) // By name, because the end of an effect can end others too
            {
                ActiveStatusEffect effect = FindEffect(effectName);
                if (effect == null) continue;
                effect.turnsLeft -= turns;
                if (effect.turnsLeft > ActiveStatusEffect.TimeTolerance) continue;
                RemoveEffect(effectName);
                ShowEffect($"{effectName} ends", "#c0c0c0", "is free from", effectName);
            }
        }

        // --- Control ---

        /// <summary>
        /// Puts the stack under the command of a player. Its hero's bonuses stay with it.
        /// </summary>
        private void PassTo(int player)
        {
            int home = HomePlayer;
            playerIndex = player;
            _homePlayer = player == home ? 0 : home;

            Transform ring = transform.Find("PlayerBase");
            if (ring != null) ring.GetComponent<MeshRenderer>().sharedMaterial = GetSharedTeamRingMaterial(player);
            if (_stackBadgeBgTransform != null) _stackBadgeBgTransform.GetComponent<MeshRenderer>().sharedMaterial = GetSharedBadgeBgMaterial(player);
            if (IsDead) return;
            FaceDefaultDirection();
            RevealBesideEnemy();
            RefreshVisibility();
        }

        // --- Frenzy ---

        /// <summary>
        /// Whom Frenzy attacks: whoever takes the shortest walk to reach.
        /// </summary>
        private CreatureStack FindNearestStack(out List<Vector2Int> path)
        {
            path = null;
            CreatureStack best = null;
            var reachable = GetReachableWithOwnTile();
            foreach (CreatureStack stack in _allBattleStacks)
            {
                if (stack == null || stack == this || stack.IsDead || stack.IsHiddenFrom(playerIndex)) continue;
                List<Vector2Int> walk = FindPathBeside(stack, reachable);
                if (walk == null) continue;
                if (best != null && !CombatRules.IsBetterTile(GetWalkLength(walk), stack.gridPosition, GetWalkLength(path), best.gridPosition)) continue;
                best = stack;
                path = walk;
            }
            return best;
        }

        /// <summary>
        /// Plays the whole turn of a stack that acts on its own.
        /// </summary>
        public IEnumerator ActOnItsOwnCoroutine(Action onComplete)
        {
            if (IsHive) return SendSwarmCoroutine(onComplete);
            return _isDiving ? ResolveDiveCoroutine(onComplete) : AttackInFrenzyCoroutine(onComplete);
        }

        private IEnumerator AttackInFrenzyCoroutine(Action onComplete)
        {
            BeginAnimation();
            bool animEnded = false;
            try
            {
                yield return new WaitForSeconds(0.6f);
                CreatureStack victim = FindNearestStack(out List<Vector2Int> path);
                if (victim == null)
                {
                    ShowEffect("Frenzy!\n<size=75%>Nobody in reach</size>", DarkColor, "rages, but finds", "nobody in reach");
                    yield return new WaitForSeconds(0.9f);
                }
                else
                {
                    ShowEffect("Frenzy!", DarkColor, "attacks in", "Frenzy");
                    _lastAction = StackLastActionType.Attack;
                    if (path.Count > 0) yield return MoveAlongPathCoroutine(path, null, victim);
                    yield return MeleeAttackCoroutine(victim, null);
                }

                EndAnimation();
                animEnded = true;
                onComplete?.Invoke();
            }
            finally
            {
                if (!animEnded) EndAnimation();
            }
        }

        /// <summary>
        /// An action in Frenzy uses up one of its turns.
        /// </summary>
        public void CalmDown()
        {
            ActiveStatusEffect frenzy = FindEffect(FrenzyEffect);
            if (frenzy != null && --frenzy.duration <= 0) RemoveEffect(FrenzyEffect);
        }
    }
}
