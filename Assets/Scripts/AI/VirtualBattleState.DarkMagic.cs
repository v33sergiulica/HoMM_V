using UnityEngine;
using HommClone.Creatures;
using HommClone.Spells;

namespace HommClone.AI
{
    /// <summary>
    /// Curses, mind control and Vampirism. Mirrors CreatureStack.DarkMagic.cs.
    /// </summary>
    public partial class VirtualStackState
    {
        private const float FullLoss = 2f; // Turns without control over a stack that cost the whole weight of its tempo

        public int homePlayer;           // Whose army it belongs to; `playerIndex` is who commands it
        public CreatureTrait ownTraits;  // `traits` without those of Vampirism

        public LastingMagic weakness;
        public LastingMagic sorrow;        // Already part of `moraleBeforeAura` and `luck`
        public LastingMagic vulnerability; // Already part of `defense`
        public LastingMagic suffering;     // Already part of `attack`
        public LastingMagic confusion;
        public LastingMagic decay;         // Its turns are the doses still to come
        public LastingMagic vampirism;     // Already part of `traits`
        public int frenzyBonus;            // Percent of extra damage
        public int frenzyTurns;
        public float blindTurns;           // Of its own time, like those of control
        public bool isBlindedByExpert;     // Cannot answer the attack that wakes it
        public int blindLevel;
        public float controlTurns;
        public int controlPace;            // Percent of its Initiative that it keeps
        public int controlLevel;
        public int controllerId;

        public bool IsFrenzied => frenzyTurns > 0;
        public bool IsControlled => controlTurns > 0f;
        public bool CanShoot => isRanged && currentAmmo > 0 && confusion.amount < 100;
        private bool HasDarkMagic => HasCurse || IsFrenzied;

        /// <summary>
        /// Whether it suffers from Dark Magic that can be dispelled, which Frenzy cannot.
        /// </summary>
        private bool HasCurse => (weakness.turns | sorrow.turns | vulnerability.turns | suffering.turns | confusion.turns | decay.turns) != 0 || blindTurns > 0f || IsControlled;

        /// <summary>
        /// Whether any lasting spell makes it stronger or weaker.
        /// </summary>
        public bool IsEnchanted => IsBlessed || HasDarkMagic;

        /// <summary>
        /// Whether its own attack treats another stack as an enemy. In Frenzy it knows no friends.
        /// </summary>
        public bool IsHostileTo(VirtualStackState other) => other != this && (other.playerIndex != playerIndex || IsFrenzied);

        private void CopyDarkMagicFrom(VirtualStackState source)
        {
            playerIndex = source.playerIndex;
            traits = source.traits;
            weakness = source.weakness;
            sorrow = source.sorrow;
            vulnerability = source.vulnerability;
            suffering = source.suffering;
            confusion = source.confusion;
            decay = source.decay;
            vampirism = source.vampirism;
            frenzyBonus = source.frenzyBonus;
            frenzyTurns = source.frenzyTurns;
            blindTurns = source.blindTurns;
            isBlindedByExpert = source.isBlindedByExpert;
            blindLevel = source.blindLevel;
            controlTurns = source.controlTurns;
            controlPace = source.controlPace;
            controlLevel = source.controlLevel;
            controllerId = source.controllerId;
        }

        private void TickDarkMagic()
        {
            weakness.Tick();
            confusion.Tick();
            LastingMagic left = sorrow;
            left.Tick();
            SetSorrow(left);
            left = vulnerability;
            left.Tick();
            SetVulnerability(left);
            left = suffering;
            left.Tick();
            SetSuffering(left);
        }

        private void SetSorrow(LastingMagic magic)
        {
            int change = sorrow.amount - magic.amount;
            sorrow = magic;
            if (change == 0) return;
            moraleBeforeAura += change;
            SetLuck(luck + change);
        }

        private void SetVulnerability(LastingMagic magic)
        {
            defense += vulnerability.amount - magic.amount;
            vulnerability = magic;
        }

        private void SetSuffering(LastingMagic magic)
        {
            attack += suffering.amount - magic.amount;
            suffering = magic;
        }

        private void SetVampirism(LastingMagic magic)
        {
            vampirism = magic;
            traits = magic.turns > 0 ? ownTraits | CombatRules.VampireTraits : ownTraits;
        }

        /// <summary>
        /// Mirrors CreatureStack.Afflict for a spell that gets past Magic Resistance with the given chance. Effects without
        /// a strength last for their expected time instead.
        /// </summary>
        public void Afflict(SpellId id, int amount, float turns, VirtualStackState caster, float chance)
        {
            var magic = new LastingMagic { amount = amount, turns = Mathf.CeilToInt(turns), level = caster.casterLevel };
            switch (id)
            {
                case SpellId.Weakness: weakness = weakness.Replace(magic, chance); break;
                case SpellId.Sorrow: SetSorrow(sorrow.Replace(magic, chance)); break;
                case SpellId.Suffering: SetSuffering(suffering.Replace(magic, chance)); break;
                case SpellId.Confusion: confusion = confusion.Replace(magic, chance); break;
                case SpellId.Decay: decay = decay.Replace(magic, chance); break;
                case SpellId.Vulnerability:
                    magic.amount += vulnerability.amount;
                    SetVulnerability(vulnerability.Replace(magic, chance));
                    break;
                case SpellId.Slow:
                    SlowDown(amount, magic.turns, magic.level, chance);
                    break;
                case SpellId.Frenzy:
                    frenzyBonus = amount;
                    frenzyTurns = magic.turns;
                    break;
                case SpellId.Blindness:
                    blindTurns = turns * chance;
                    isBlindedByExpert = amount > 0;
                    blindLevel = magic.level;
                    break;
                case SpellId.PuppetMaster:
                    controlTurns = turns * chance;
                    controlPace = amount;
                    controlLevel = magic.level;
                    controllerId = caster.id;
                    playerIndex = caster.playerIndex;
                    RefreshInitiative();
                    break;
                case SpellId.Vampirism:
                    SetVampirism(magic);
                    confusion = default;
                    CalmDown();
                    blindTurns = 0f;
                    Release();
                    break;
            }
        }

        private void CalmDown()
        {
            frenzyBonus = 0;
            frenzyTurns = 0;
        }

        /// <summary>
        /// An action in Frenzy uses up one of its turns.
        /// </summary>
        public void TickFrenzy()
        {
            if (frenzyTurns > 0 && --frenzyTurns == 0) CalmDown();
        }

        /// <summary>
        /// Gives the stack back to its own army.
        /// </summary>
        public void Release()
        {
            if (!IsControlled) return;
            controlTurns = 0f;
            playerIndex = homePlayer;
            RefreshInitiative();
        }

        /// <summary>
        /// Runs down Blindness and control. Returns whether an enemy just lost control of the stack.
        /// </summary>
        public bool PassTime(float ticks)
        {
            if (blindTurns <= 0f && !IsControlled) return false;
            float turns = initiative * ticks / 100f;
            if (blindTurns > 0f && (blindTurns -= turns) <= ActiveStatusEffect.TimeTolerance) blindTurns = 0f;
            if (!IsControlled || controlTurns - turns > ActiveStatusEffect.TimeTolerance)
            {
                controlTurns = Mathf.Max(0f, controlTurns - turns);
                return false;
            }
            Release();
            return true;
        }

        private void DispelCurses(int baseChance, int level, float odds)
        {
            float GetChance(int baseChance, int level, int casterLevel) => odds * VirtualStackState.GetChance(baseChance, level, casterLevel);

            if (!HasCurse) return;
            weakness.Weaken(GetChance(baseChance, level, weakness.level));
            confusion.Weaken(GetChance(baseChance, level, confusion.level));
            decay.Weaken(GetChance(baseChance, level, decay.level));
            SetSorrow(sorrow.GetWeakened(GetChance(baseChance, level, sorrow.level)));
            SetVulnerability(vulnerability.GetWeakened(GetChance(baseChance, level, vulnerability.level)));
            SetSuffering(suffering.GetWeakened(GetChance(baseChance, level, suffering.level)));
            blindTurns *= 1f - GetChance(baseChance, level, blindLevel);
            if (!IsControlled) return;
            float left = controlTurns * (1f - GetChance(baseChance, level, controlLevel));
            if (left <= ActiveStatusEffect.TimeTolerance) Release();
            else controlTurns = left;
        }

        // --- Worth ---

        /// <summary>
        /// How many of its turns begin before an effect that lasts for a time is over.
        /// </summary>
        public int CountTurnsWithin(float turns)
        {
            return turns <= 0f ? 0 : Mathf.Max(0, Mathf.CeilToInt(turns + atb / 100f - ActiveStatusEffect.TimeTolerance) - 1);
        }

        /// <summary>
        /// Share of a stack's fighting that a curse takes away.
        /// </summary>
        public float GetLoss(SpellId id, float amount)
        {
            switch (id)
            {
                case SpellId.Weakness: return (maxDamage - minDamage) * amount * 0.01f / Mathf.Max(1, minDamage + maxDamage);
                case SpellId.Slow: return amount * 0.01f;
                case SpellId.Sorrow: return amount * (traits.Has(CreatureTrait.Undead | CreatureTrait.Mechanical) ? 0.1f : 0.2f);
                case SpellId.Vulnerability: return 0.03f * amount;
                case SpellId.Suffering: return 0.04f * amount;
                case SpellId.Confusion: return (isRanged && currentAmmo > 0 ? 0.008f : 0.003f) * amount;
                case SpellId.Blindness: return Mathf.Min(1f, CountTurnsWithin(amount) / FullLoss);
                case SpellId.PuppetMaster: return 0.1f + 2f * Mathf.Min(1f, CountTurnsWithin(amount) / FullLoss); // Its turns help the other side
                case SpellId.Frenzy: return 1.5f * Mathf.Min(1f, amount / FullLoss);
                default: return 0f;
            }
        }

        /// <summary>
        /// Share of its fighting that a stack loses to its curses, fading out over their last turns.
        /// </summary>
        /// <param name="dispelChance">Counts only what a dispel with this base chance is expected to give back.</param>
        public float GetCurseLoss(int dispelChance = CombatRules.SureDispel, int level = 0)
        {
            if (!HasCurse) return 0f;
            float loss = GetLoss(SpellId.Weakness, weakness, dispelChance, level) + GetLoss(SpellId.Sorrow, sorrow, dispelChance, level) +
                         GetLoss(SpellId.Vulnerability, vulnerability, dispelChance, level) + GetLoss(SpellId.Suffering, suffering, dispelChance, level) +
                         GetLoss(SpellId.Confusion, confusion, dispelChance, level);
            if (blindTurns > 0f) loss += GetLoss(SpellId.Blindness, blindTurns) * GetChance(dispelChance, level, blindLevel);
            if (IsControlled) loss += GetLoss(SpellId.PuppetMaster, controlTurns) * GetChance(dispelChance, level, controlLevel);
            return loss;
        }

        private float GetLoss(SpellId id, in LastingMagic curse, int dispelChance, int level)
        {
            return curse.turns == 0 ? 0f : GetLoss(id, curse.amount) * GetFade(curse.turns) * GetChance(dispelChance, level, curse.level);
        }

        /// <summary>
        /// Power that Decay is expected to take. Later doses count less, since the battle or a dispel may end them.
        /// </summary>
        public float GetDecayValue(int damage, int doses)
        {
            if (doses == 0) return 0f;
            float total = CombatRules.GetDecayDamage(damage, traits, CreatureTrait.None, CreatureTrait.None) * (0.5f + 0.5f * doses);
            return Mathf.Min(0.9f * Power, total / Mathf.Max(1, maxHealth) * aiValuePerUnit);
        }
    }

    /// <summary>
    /// Simulation of Dark Magic, with random effects at their expected value.
    /// </summary>
    public partial class VirtualBattleState
    {
        /// <param name="chance">Chance that this spell is the one that is cast.</param>
        private void ApplyDarkMagic(VirtualStackState caster, VirtualSpell spell, VirtualStackState target, int spellPower, float chance = 1f)
        {
            chance *= GetSpellHitChance(spell, target);
            if (spell.kind == SpellEffectKind.Control)
            {
                foreach (var stack in stacks)
                {
                    if (stack.controllerId == caster.id) Release(stack); // One puppet at a time
                }
            }
            int side = target.playerIndex;
            target.Afflict(spell.id, GetDarkAmount(spell, spellPower), CombatRules.GetDarkTurns(spell.id, spell.mastery, spellPower), caster, chance);
            if (target.playerIndex != side) RevealBesideEnemy(target);
        }

        /// <summary>
        /// Takes magic off a stack. One that is no longer controlled may find itself invisible beside an enemy.
        /// </summary>
        private void Dispel(VirtualStackState stack, bool isPositive, int baseChance = CombatRules.SureDispel, int level = 0, float odds = 1f)
        {
            int side = stack.playerIndex;
            stack.Dispel(isPositive, baseChance, level, odds);
            if (stack.playerIndex != side) RevealBesideEnemy(stack);
        }

        private static int GetDarkAmount(VirtualSpell spell, int spellPower)
        {
            int amount = CombatRules.GetDarkAmount(spell.id, spell.mastery, spellPower);
            return spell.kind == SpellEffectKind.Decay ? CombatRules.WeakenNeutral(amount, spell.isWeakened) : amount;
        }

        private void Release(VirtualStackState stack)
        {
            if (!stack.IsControlled) return;
            stack.Release();
            RevealBesideEnemy(stack);
        }

        private void PassTime(float ticks)
        {
            foreach (var stack in stacks)
            {
                if (!stack.IsDead && stack.PassTime(ticks)) RevealBesideEnemy(stack);
            }
        }

        /// <summary>
        /// Mirrors CreatureStack.SufferDecay.
        /// </summary>
        private void SufferDecay(VirtualStackState stack)
        {
            if (stack.IsDead || stack.decay.turns == 0) return;
            int damage = stack.decay.amount;
            stack.decay.Tick();
            GetNeighbourTraits(stack, out CreatureTrait allies, out CreatureTrait enemies);
            Damage(stack, CombatRules.GetDecayDamage(damage, stack.traits, allies, enemies), isHit: false);
        }

        /// <summary>
        /// Plays the turn of a stack in Frenzy: it attacks whoever takes the shortest walk to reach. Mirrors
        /// CreatureStack.AttackInFrenzyCoroutine; a Fear Attack counts if it is likely to trigger.
        /// </summary>
        private void AttackInFrenzy(VirtualStackState stack)
        {
            RefreshOccupants();
            ReachMap reach = Scratch.probeReach;
            ScanReach(stack, null, reach);
            VirtualStackState victim = null;
            Vector2Int tile = stack.gridPosition;
            int steps = 0;
            foreach (var other in stacks)
            {
                if (other == stack || other.IsDead || other.IsHiddenFrom(stack.playerIndex)) continue;
                int walk = FindTileBeside(stack, other, reach, out Vector2Int walkTile);
                if (walk < 0 || (victim != null && !CombatRules.IsBetterTile(walk, other.gridPosition, steps, victim.gridPosition))) continue;
                victim = other;
                tile = walkTile;
                steps = walk;
            }
            if (victim != null) AttackInMelee(stack, victim, tile, steps, GetFearChance(stack, victim, tile, steps) >= 0.5f);
        }

        /// <summary>
        /// Plays a whole melee attack: the walk there, the fight, and the way back of whoever strikes and returns.
        /// </summary>
        public void AttackInMelee(VirtualStackState attacker, VirtualStackState target, Vector2Int destination, int tilesWalked, bool fearTriggers)
        {
            Vector2Int origin = attacker.gridPosition;
            ulong passed = MoveToAttack(attacker, target, destination, tilesWalked, out WallCrossing homeward);
            SimulateMeleeAttack(attacker, target, fearTriggers, tilesWalked, passed);
            if (attacker.IsDead || !attacker.abilities.Has(CombatAbility.StrikeAndReturn)) return;
            attacker.MoveTo(origin, tilesWalked);
            Burn(attacker, homeward);
        }

        /// <summary>
        /// Rough gain in power from casting a Dark Magic spell at one stack; 0 if it is pointless.
        /// </summary>
        private float GetDarkValue(VirtualSpell spell, VirtualStackState target, int spellPower, float weight)
        {
            int amount = GetDarkAmount(spell, spellPower);
            float turns = CombatRules.GetDarkTurns(spell.id, spell.mastery, spellPower);
            float strength = amount;
            float fade = VirtualStackState.GetFade(Mathf.CeilToInt(turns));
            switch (spell.kind)
            {
                case SpellEffectKind.Vampirism:
                    if (target.IsControlled || target.vampirism.turns >= Mathf.Min(2f, turns)) return 0f;
                    float freed = VirtualStackState.GetFade(target.confusion.turns) * target.GetLoss(SpellId.Confusion, target.confusion.amount) +
                                  target.GetLoss(SpellId.Blindness, target.blindTurns) + target.GetLoss(SpellId.Frenzy, target.frenzyTurns);
                    return target.Power * weight * (target.GetGain(spell.id, amount) * fade + freed);
                case SpellEffectKind.Decay:
                    return target.decay.turns >= 2 ? 0f : target.GetDecayValue(amount, (int)turns) - target.GetDecayValue(target.decay.amount, target.decay.turns);
                case SpellEffectKind.Vulnerability:
                    strength = Mathf.Min(amount, target.defense);
                    break;
                case SpellEffectKind.Blindness:
                case SpellEffectKind.Control:
                    if (target.blindTurns > 0f || target.IsControlled || target.CountTurnsWithin(turns) == 0) return 0f;
                    strength = turns;
                    fade = 1f;
                    break;
                case SpellEffectKind.Frenzy:
                    if (target.IsFrenzied || target.blindTurns > 0f) return 0f;
                    strength = turns;
                    fade = 1f;
                    break;
                default:
                    if (spell.id == SpellId.Suffering) strength = Mathf.Min(amount, target.attack);
                    if (target.GetTurnsLeft(spell.id) >= Mathf.Min(2f, turns)) return 0f;
                    break;
            }
            return target.Power * weight * target.GetLoss(spell.id, strength) * fade * GetSpellHitChance(spell, target);
        }
    }
}
