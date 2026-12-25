using UnityEngine;
using HommClone.Creatures;
using HommClone.Spells;

namespace HommClone.AI
{
    /// <summary>
    /// A blessing or curse on a stack. All zero if there is none.
    /// </summary>
    public struct LastingMagic
    {
        public int amount; // From CombatRules.GetBlessingAmount or GetDarkAmount
        public int turns;
        public int level;  // Of its caster

        public void Tick()
        {
            if (turns > 0 && --turns == 0) this = default;
        }

        /// <summary>
        /// Leaves the expected strength of an effect that is removed with the given chance.
        /// </summary>
        public void Weaken(float chance)
        {
            amount = Mathf.RoundToInt(amount * (1f - chance));
            if (amount == 0) this = default;
        }

        public LastingMagic GetWeakened(float chance)
        {
            LastingMagic left = this;
            left.Weaken(chance);
            return left;
        }

        /// <summary>
        /// The expected effect after another cast that succeeds with the given chance.
        /// </summary>
        public LastingMagic Replace(LastingMagic magic, float chance)
        {
            if (chance < 0.5f && turns > 0) magic = new LastingMagic { amount = magic.amount, turns = turns, level = level };
            magic.amount = Mathf.RoundToInt(Mathf.Lerp(amount, magic.amount, chance));
            return magic.amount == 0 ? default : magic;
        }
    }

    /// <summary>
    /// Blessings and dispelling. Mirrors CreatureStack.Spells.cs.
    /// </summary>
    public partial class VirtualStackState
    {
        public LastingMagic strength;     // Divine Strength
        public LastingMagic endurance;    // Already part of `defense`
        public LastingMagic might;        // Already part of `attack`
        public LastingMagic deflection;
        public LastingMagic regeneration;
        public LastingMagic immunity;     // Its amount is the highest spell level it keeps off

        // Levels of who cast the other magical effects
        public int hasteLevel;
        public int slowLevel;
        public int armourBurnLevel;
        public int frostbiteLevel;
        public int fortuneLevel;

        public int casterLevel = 1;
        public bool isNeutral; // Deals little damage with magic
        public int tier;
        public bool isSummoned;
        public int frags;
        public int originalHealth; // Of one creature, before any Resurrection
        public int healthLoss; // Tenths of `originalHealth` that Resurrection and Raise Dead took from `maxHealth`

        public int MissingHealth => startingCount * maxHealth - TotalHealth;
        public bool IsBlessed => (strength.turns | endurance.turns | might.turns | deflection.turns | regeneration.turns | immunity.turns | vampirism.turns | shield.turns) != 0;

        private void CopyMagicFrom(VirtualStackState source)
        {
            strength = source.strength;
            endurance = source.endurance;
            might = source.might;
            deflection = source.deflection;
            regeneration = source.regeneration;
            immunity = source.immunity;
            hasteLevel = source.hasteLevel;
            slowLevel = source.slowLevel;
            armourBurnLevel = source.armourBurnLevel;
            frostbiteLevel = source.frostbiteLevel;
            fortuneLevel = source.fortuneLevel;
            frags = source.frags;
            healthLoss = source.healthLoss;
            shield = source.shield;
            shieldShare = source.shieldShare;
            maxHealth = source.maxHealth;
            CopyDarkMagicFrom(source);
        }

        private void TickBlessings()
        {
            strength.Tick();
            deflection.Tick();
            immunity.Tick();
            int defenseBonus = endurance.amount;
            endurance.Tick();
            defense += endurance.amount - defenseBonus;
            int attackBonus = might.amount;
            might.Tick();
            attack += might.amount - attackBonus;
            if (vampirism.turns == 1) SetVampirism(default);
            else vampirism.Tick();
        }

        /// <summary>
        /// Turns left of the effect that another cast of this spell would replace.
        /// </summary>
        public int GetTurnsLeft(SpellId id)
        {
            switch (id)
            {
                case SpellId.DivineStrength: return strength.turns;
                case SpellId.Haste: return hasteTurns;
                case SpellId.Endurance: return endurance.turns;
                case SpellId.RighteousMight: return might.turns;
                case SpellId.DeflectMissile: return deflection.turns;
                case SpellId.Regeneration: return regeneration.turns;
                case SpellId.MagicalImmunity: return immunity.turns;
                case SpellId.Weakness: return weakness.turns;
                case SpellId.Slow: return slowTurns;
                case SpellId.Sorrow: return sorrow.turns;
                case SpellId.Suffering: return suffering.turns;
                case SpellId.Confusion: return confusion.turns;
                default: return 0;
            }
        }

        /// <summary>
        /// Mirrors CreatureStack.Bless for a blessing that is cast with the given chance.
        /// </summary>
        public void Bless(SpellId id, int amount, int turns, int level, float chance = 1f)
        {
            var magic = new LastingMagic { amount = amount, turns = turns, level = level };
            switch (id)
            {
                case SpellId.DivineStrength: strength = strength.Replace(magic, chance); break;
                case SpellId.DeflectMissile: deflection = deflection.Replace(magic, chance); break;
                case SpellId.Regeneration: regeneration = regeneration.Replace(magic, chance); break;
                case SpellId.MagicalImmunity: immunity = magic; break;
                case SpellId.Endurance:
                    magic = endurance.Replace(magic, chance);
                    defense += magic.amount - endurance.amount;
                    endurance = magic;
                    break;
                case SpellId.RighteousMight:
                    magic = might.Replace(magic, chance);
                    attack += magic.amount - might.amount;
                    might = magic;
                    break;
                case SpellId.Haste:
                    float oldBonus = hasteBonus;
                    hasteBonus = 0f;
                    hasteBonus = Mathf.Lerp(oldBonus, CombatRules.GetHasteBonus(InitiativeBeforeControl, amount), chance);
                    RenewEffect(ref hasteTurns, chance, turns);
                    if (chance >= 0.5f || oldBonus == 0f) hasteLevel = level;
                    RefreshInitiative();
                    break;
            }
        }

        /// <summary>
        /// Slow that works with the given chance. As in the real spell, the change is a share of the initiative without
        /// an earlier cast, which it replaces.
        /// </summary>
        private void SlowDown(int percent, int turns, int level, float chance)
        {
            if (chance >= 0.5f || slowTurns == 0) slowLevel = level;
            float oldPenalty = slowPenalty;
            slowPenalty = 0f;
            slowPenalty = Mathf.Lerp(oldPenalty, CombatRules.GetSlowPenalty(InitiativeBeforeControl, percent), chance);
            RenewEffect(ref slowTurns, chance, turns);
            RefreshInitiative();
        }

        /// <summary>
        /// Mirrors CreatureStack.Dispel: removes the magic that helps, or the magic that harms. What may survive
        /// stays at its expected strength.
        /// </summary>
        /// <param name="odds">Chance that the dispel, or its choice of a single effect, happens at all.</param>
        public void Dispel(bool isPositive, int baseChance = CombatRules.SureDispel, int level = 0, float odds = 1f)
        {
            float GetChance(int baseChance, int level, int casterLevel) => odds * VirtualStackState.GetChance(baseChance, level, casterLevel);

            if (isPositive)
            {
                WeakenEffect(ref hasteBonus, ref hasteTurns, GetChance(baseChance, level, hasteLevel));
                strength.Weaken(GetChance(baseChance, level, strength.level));
                deflection.Weaken(GetChance(baseChance, level, deflection.level));
                regeneration.Weaken(GetChance(baseChance, level, regeneration.level));
                if (GetChance(baseChance, level, immunity.level) >= 0.5f) immunity = default;

                int oldBonus = endurance.amount;
                endurance.Weaken(GetChance(baseChance, level, endurance.level));
                defense += endurance.amount - oldBonus;
                oldBonus = might.amount;
                might.Weaken(GetChance(baseChance, level, might.level));
                attack += might.amount - oldBonus;
                shield.Weaken(GetChance(baseChance, level, shield.level));
                if (vampirism.turns > 0) SetVampirism(vampirism.GetWeakened(GetChance(baseChance, level, vampirism.level)));
            }
            else
            {
                DispelCurses(baseChance, level, odds);
                WeakenEffect(ref slowPenalty, ref slowTurns, GetChance(baseChance, level, slowLevel));
                WeakenEffect(ref armourBurn, ref armourBurnTurns, GetChance(baseChance, level, armourBurnLevel));
                frostbite = Mathf.RoundToInt(frostbite * (1f - GetChance(baseChance, level, frostbiteLevel)));
            }
            RefreshInitiative();
            if ((isPositive ? fortuneLuck > 0 : fortuneLuck < 0) && GetChance(baseChance, level, fortuneLevel) >= 0.5f)
            {
                SetFortune(0);
                fortuneTurns = 0;
            }
        }

        /// <summary>
        /// Purge: takes away one blessing with the given chance, each as likely as the others.
        /// </summary>
        public void Purge(float chance)
        {
            int blessings = CountBlessings();
            if (blessings > 0) Dispel(true, odds: chance / blessings);
        }

        /// <summary>
        /// Magical effects that help it, Wheel of Fortune included.
        /// </summary>
        public int CountBlessings()
        {
            return Count(hasteTurns) + Count(strength.turns) + Count(deflection.turns) + Count(regeneration.turns) + Count(immunity.turns) + Count(endurance.turns) +
                   Count(might.turns) + Count(shield.turns) + Count(vampirism.turns) + (fortuneLuck > 0 ? 1 : 0);
        }

        private static int Count(int turns) => turns > 0 ? 1 : 0;

        public static float GetChance(int baseChance, int level, int casterLevel) => CombatRules.GetDispelChance(baseChance, level, casterLevel) / 100f;

        private static void WeakenEffect(ref float amount, ref int turns, float chance)
        {
            amount *= 1f - chance;
            if (chance >= 1f) turns = 0;
        }

        public void WeakenHealth(int loss)
        {
            healthLoss += loss;
            maxHealth = CombatRules.GetMaxHealth(originalHealth, healthLoss);
            currentHealth = Mathf.Min(currentHealth, maxHealth);
        }

        // --- Worth ---

        /// <summary>
        /// Share by which the blessings that change its fighting make a stack stronger, fading out over their last turns.
        /// </summary>
        /// <param name="facesShooters">Whether an enemy can still shoot at it.</param>
        /// <param name="dispelChance">Counts only what a dispel with this base chance is expected to take away.</param>
        public float GetBlessingGain(bool facesShooters, int dispelChance = CombatRules.SureDispel, int level = 0)
        {
            if (!IsBlessed) return 0f;
            return GetGain(SpellId.DivineStrength, strength.amount) * GetFade(strength.turns) * GetChance(dispelChance, level, strength.level) +
                   GetGain(SpellId.Endurance, endurance.amount) * GetFade(endurance.turns) * GetChance(dispelChance, level, endurance.level) +
                   GetGain(SpellId.RighteousMight, might.amount) * GetFade(might.turns) * GetChance(dispelChance, level, might.level) +
                   GetGain(SpellId.Vampirism, vampirism.amount) * GetFade(vampirism.turns) * GetChance(dispelChance, level, vampirism.level) +
                   (facesShooters ? GetGain(SpellId.DeflectMissile, deflection.amount) * GetFade(deflection.turns) * GetChance(dispelChance, level, deflection.level) : 0f);
        }

        /// <summary>
        /// Share by which a new blessing would change the damage the stack deals or takes.
        /// </summary>
        public float GetGain(SpellId id, int amount)
        {
            switch (id)
            {
                case SpellId.DivineStrength: return (maxDamage - minDamage) * amount * 0.01f / Mathf.Max(1, minDamage + maxDamage);
                case SpellId.Haste: return amount * 0.01f;
                case SpellId.Endurance: return 0.03f * amount;
                case SpellId.RighteousMight: return 0.04f * amount;
                case SpellId.DeflectMissile: return 0.005f * amount;
                case SpellId.Vampirism: return 0.006f * amount;
                default: return 0f;
            }
        }

        public static float GetFade(int turns) => Mathf.Min(1f, turns / 3f);

        /// <summary>
        /// Power that Regeneration is expected to give back. Health the stack has not lost yet counts for little.
        /// </summary>
        public float GetRegenerationValue(int percent, int turns)
        {
            if (turns == 0) return 0f;
            float total = (float)CombatRules.GetRegeneratedHealth(maxHealth, percent) * turns;
            float healed = Mathf.Min(total, Mathf.Max(0, MissingHealth));
            return Mathf.Min(Power, (0.7f * healed + 0.15f * (total - healed)) / maxHealth * aiValuePerUnit);
        }
    }

    /// <summary>
    /// Simulation of the spells that deal no damage. Mirrors LightSpell, with random effects at their expected value.
    /// </summary>
    public partial class VirtualBattleState
    {
        private const float ImmunityGain = 0.06f;      // Share of its power that a stack gains while enemies could cast at it
        private const float ArmourBurnLoss = 0.1f;
        private const float FrostbiteLoss = 0.05f;
        private const float HealthWeight = 0.5f;       // Share of a creature's worth that depends on its health
        private const float TeleportedStrikeShare = 0.5f; // Of the damage a stack could deal a turn earlier

        // --- Casting ---

        /// <summary>
        /// Whether a spell without an area that deals no damage can be cast at a stack.
        /// </summary>
        private bool CanAffect(VirtualSpell spell, VirtualStackState target)
        {
            return target.CanBeAffectedBySpell(spell) && (spell.kind != SpellEffectKind.Teleportation || !IsAnchored(target)) &&
                   (spell.kind != SpellEffectKind.Duplication || CanCallPhantom(target.playerIndex));
        }

        private static bool IsRightSide(VirtualStackState caster, VirtualSpell spell, VirtualStackState target)
        {
            return spell.kind == SpellEffectKind.Cleansing || (target.playerIndex == caster.playerIndex) == (spell.kind < SpellEffectKind.Curse);
        }

        private static bool IsDark(SpellEffectKind kind) => kind == SpellEffectKind.Vampirism || kind >= SpellEffectKind.Curse;

        /// <param name="chance">Chance that this spell is the one that is cast.</param>
        private void CastEffect(VirtualStackState caster, VirtualSpell spell, VirtualStackState target, Vector2Int tile, int spellPower, float chance = 1f)
        {
            if (IsDark(spell.kind) && !spell.IsArea)
            {
                ApplyDarkMagic(caster, spell, target, spellPower, chance);
                return;
            }
            bool helpsChildren = HelpsChildren(spell);
            foreach (var stack in stacks)
            {
                if (stack.IsOffBoard) continue;
                bool isReached = spell.IsArea ? IsRightSide(caster, spell, stack) && CombatRules.IsInSpellArea(spell.shape, false, tile, stack.gridPosition, stack.isLarge)
                    : stack == target;
                if (!isReached && !(helpsChildren && stack.traits.Has(CreatureTrait.ChildOfTheLight))) continue;
                if (!CanAffect(spell, stack)) continue;
                if (IsDark(spell.kind)) ApplyDarkMagic(caster, spell, stack, spellPower);
                else ApplyEffect(caster, spell, stack, tile, spellPower, GetMasteryOn(caster, spell, stack, isReached), !isReached || stack.homePlayer == caster.playerIndex, chance);
            }
        }

        private bool HelpsChildren(VirtualSpell spell) => Scratch.traitsInBattle.Has(CreatureTrait.ChildOfTheLight) && CombatRules.ReachesChildren(spell.id);

        /// <summary>
        /// Mirrors LightSpell.GetMasteryOn, also for a Child of the Light that the spell only reaches because it is one.
        /// </summary>
        private static SpellMastery GetMasteryOn(VirtualStackState caster, VirtualSpell spell, VirtualStackState target, bool isReached = true)
        {
            if (!target.traits.Has(CreatureTrait.ChildOfTheLight) || !CombatRules.IsLightSpell(spell.id)) return spell.mastery;
            return !isReached || target.playerIndex == caster.playerIndex ? CombatRules.ChildOfTheLightMastery : spell.mastery;
        }

        /// <param name="isHelp">Whether Cleansing removes harmful magic instead of helpful magic.</param>
        private void ApplyEffect(VirtualStackState caster, VirtualSpell spell, VirtualStackState target, Vector2Int tile, int spellPower, SpellMastery mastery, bool isHelp, float chance)
        {
            switch (spell.kind)
            {
                case SpellEffectKind.Cleansing:
                    Dispel(target, !isHelp, CombatRules.GetBlessingAmount(spell.id, mastery, spellPower), caster.casterLevel, chance);
                    return;
                case SpellEffectKind.Teleportation:
                    PutAt(target, tile);
                    target.entanglers = GetHolders(target);
                    return;
                case SpellEffectKind.Resurrection:
                    target.Heal(CombatRules.GetResurrectedHealth(spell.id, mastery, spellPower));
                    target.WeakenHealth(CombatRules.GetHealthLoss(spell.id));
                    return;
                case SpellEffectKind.Immunity:
                    Dispel(target, true);
                    Dispel(target, false);
                    break;
                case SpellEffectKind.Duplication:
                    CallPhantom(caster, target);
                    return;
            }
            if (spell.id == SpellId.ArcaneArmor)
            {
                target.Shield(CombatRules.GetSummoningAmount(spell.id, spell.mastery, spellPower), CombatRules.GetArmourShare(spell.mastery), caster.casterLevel);
                return;
            }
            target.Bless(spell.id, CombatRules.GetBlessingAmount(spell.id, mastery, spellPower),
                CombatRules.GetBlessingTurns(spell.id, mastery, spellPower), caster.casterLevel, chance);
        }

        // --- Worth ---

        private bool FacesShooters(VirtualStackState stack)
        {
            foreach (var enemy in stacks)
            {
                if (enemy.playerIndex != stack.playerIndex && !enemy.IsDead && enemy.CanShoot) return true;
            }
            return false;
        }

        private bool FacesCasters(VirtualStackState stack)
        {
            foreach (var hero in heroes)
            {
                if (hero.playerIndex != stack.playerIndex && hero.spells != null && hero.spells.Length > 0 && hero.currentMana > 0) return true;
            }
            foreach (var enemy in stacks)
            {
                if (enemy.playerIndex != stack.playerIndex && !enemy.IsDead && enemy.spells != null && enemy.spells.Length > 0 && enemy.currentMana > 0) return true;
            }
            return false;
        }

        /// <summary>
        /// Power of a stack with what its blessings, and the health it lost to resurrections, are worth.
        /// </summary>
        private float AdjustPowerForMagic(VirtualStackState stack, float power, float weight)
        {
            if (stack.healthLoss > 0) power *= 1f - HealthWeight * (1f - (float)stack.maxHealth / stack.originalHealth);
            float gain = weight * stack.GetBlessingGain(stack.deflection.turns > 0 && FacesShooters(stack));
            if (stack.immunity.turns > 0 && FacesCasters(stack)) gain += ImmunityGain * VirtualStackState.GetFade(stack.immunity.turns);
            float loss = stack.GetCurseLoss();
            if (stack.IsFrenzied) loss += stack.GetLoss(SpellId.Frenzy, stack.frenzyTurns);
            float worth = power * Mathf.Max(0.1f, 1f + gain - weight * loss) + stack.GetRegenerationValue(stack.regeneration.amount, stack.regeneration.turns) +
                          stack.GetShieldValue(stack.shield.amount, stack.shieldShare);
            return stack.decay.turns == 0 ? worth : Mathf.Max(0.1f * worth, worth - stack.GetDecayValue(stack.decay.amount, stack.decay.turns));
        }

        /// <summary>
        /// Power a stack is expected to lose if the magic that helps it is dispelled, or to regain if that which harms it is.
        /// </summary>
        private float GetMagicValue(VirtualStackState stack, bool isPositive, float weight, int dispelChance = CombatRules.SureDispel, int level = 0)
        {
            float initiativeWeight = weight / Mathf.Max(1f, stack.initiativeBeforeEffects);
            float share = 0f;
            float health = 0f; // Power that regeneration would still bring back, or Decay take
            if (isPositive ? stack.fortuneLuck > 0 : stack.fortuneLuck < 0)
            {
                share = 0.1f * weight * Mathf.Abs(stack.fortuneLuck) * VirtualStackState.GetFade(stack.fortuneTurns) * VirtualStackState.GetChance(dispelChance, level, stack.fortuneLevel);
            }
            if (isPositive)
            {
                share += weight * stack.GetBlessingGain(FacesShooters(stack), dispelChance, level);
                share += initiativeWeight * stack.hasteBonus * VirtualStackState.GetFade(stack.hasteTurns) * VirtualStackState.GetChance(dispelChance, level, stack.hasteLevel);
                if (stack.immunity.turns > 0) share += ImmunityGain * VirtualStackState.GetChance(dispelChance, level, stack.immunity.level);
                health = stack.GetRegenerationValue(stack.regeneration.amount, stack.regeneration.turns) * VirtualStackState.GetChance(dispelChance, level, stack.regeneration.level) +
                         stack.GetShieldValue(stack.shield.amount, stack.shieldShare) * VirtualStackState.GetChance(dispelChance, level, stack.shield.level);
            }
            else
            {
                share += initiativeWeight * stack.slowPenalty * VirtualStackState.GetFade(stack.slowTurns) * VirtualStackState.GetChance(dispelChance, level, stack.slowLevel);
                share += ArmourBurnLoss * stack.armourBurn * VirtualStackState.GetFade(stack.armourBurnTurns) * VirtualStackState.GetChance(dispelChance, level, stack.armourBurnLevel);
                share += weight * stack.GetCurseLoss(dispelChance, level);
                if (stack.decay.turns > 0) health = stack.GetDecayValue(stack.decay.amount, stack.decay.turns) * VirtualStackState.GetChance(dispelChance, level, stack.decay.level);
                if (stack.frostbite > 0) share += FrostbiteLoss * VirtualStackState.GetChance(dispelChance, level, stack.frostbiteLevel);
            }
            return stack.Power * share + health;
        }

        /// <summary>
        /// Rough gain in power from casting a spell that deals no damage at one stack; 0 or less if it is pointless.
        /// Teleportation has its own search.
        /// </summary>
        /// <param name="weight">Worth of an effect in the evaluation, from MinimaxSettings.weightTempo.</param>
        public float GetEffectValue(VirtualStackState caster, VirtualSpell spell, VirtualStackState target, float weight)
        {
            float value = GetOwnEffectValue(caster, spell, target, weight);
            return value > 0f && !spell.IsArea && HelpsChildren(spell) ? value + GetValueForChildren(caster, spell, target, weight) : value;
        }

        /// <summary>
        /// What a Light Magic spell is worth on every Child of the Light that it does not reach anyway. Those of the enemy
        /// make it worth less.
        /// </summary>
        /// <param name="target">Null for a spell that is cast at the whole army.</param>
        private float GetValueForChildren(VirtualStackState caster, VirtualSpell spell, VirtualStackState target, float weight)
        {
            float total = 0f;
            foreach (var child in stacks)
            {
                if (child == target || (spell.IsArea && child.playerIndex == caster.playerIndex) || child.IsHiddenFrom(caster.playerIndex) || !child.traits.Has(CreatureTrait.ChildOfTheLight) || !CanAffect(spell, child)) continue;
                float value = GetLightValue(caster, spell, child, GetSpellPower(caster) + spell.powerBonus, weight, CombatRules.ChildOfTheLightMastery, true);
                total += child.homePlayer == caster.playerIndex ? value : -value;
            }
            return total;
        }

        private float GetOwnEffectValue(VirtualStackState caster, VirtualSpell spell, VirtualStackState target, float weight)
        {
            if (target.IsHiddenFrom(caster.playerIndex) || !IsRightSide(caster, spell, target) || !CanAffect(spell, target)) return 0f;
            int spellPower = GetSpellPower(caster) + spell.powerBonus;
            if (IsDark(spell.kind)) return GetDarkValue(spell, target, spellPower, weight);
            bool isOwn = target.homePlayer == caster.playerIndex;
            if (!isOwn && spell.kind != SpellEffectKind.Cleansing && spell.kind != SpellEffectKind.Resurrection) return 0f; // A puppet soon turns against its master again
            return GetLightValue(caster, spell, target, spellPower, weight, GetMasteryOn(caster, spell, target), isOwn);
        }

        /// <param name="isHelp">Whether Cleansing removes harmful magic instead of helpful magic.</param>
        private float GetLightValue(VirtualStackState caster, VirtualSpell spell, VirtualStackState target, int spellPower, float weight, SpellMastery mastery, bool isHelp)
        {
            switch (spell.kind)
            {
                case SpellEffectKind.Cleansing:
                    return GetMagicValue(target, !isHelp, weight, CombatRules.GetBlessingAmount(spell.id, mastery, spellPower), caster.casterLevel);
                case SpellEffectKind.Resurrection:
                    float restored = (float)Mathf.Min(target.MissingHealth, CombatRules.GetResurrectedHealth(spell.id, mastery, spellPower)) / target.maxHealth * target.aiValuePerUnit;
                    return restored - 0.1f * CombatRules.GetHealthLoss(spell.id) * HealthWeight * (target.Power + restored);
            }

            if (spell.kind == SpellEffectKind.Duplication) return GetPhantomWorth(target.aiValuePerUnit) * target.count;
            if (spell.id == SpellId.ArcaneArmor)
            {
                return target.GetShieldValue(CombatRules.GetSummoningAmount(spell.id, spell.mastery, spellPower), CombatRules.GetArmourShare(spell.mastery)) -
                       target.GetShieldValue(target.shield.amount, target.shieldShare);
            }

            // Renewing a blessing that still has turns left, or would last no longer, wastes the cast
            int amount = CombatRules.GetBlessingAmount(spell.id, mastery, spellPower);
            int turns = CombatRules.GetBlessingTurns(spell.id, mastery, spellPower);
            if (target.GetTurnsLeft(spell.id) >= Mathf.Min(2, turns)) return 0f;
            float fade = VirtualStackState.GetFade(turns);
            switch (spell.kind)
            {
                case SpellEffectKind.Regeneration: return target.GetRegenerationValue(amount, turns);
                case SpellEffectKind.Immunity:
                    float gain = GetMagicValue(target, false, weight) - GetMagicValue(target, true, weight);
                    return FacesCasters(target) ? gain + target.Power * ImmunityGain * fade : gain;
                default:
                    if (spell.id == SpellId.DeflectMissile && !FacesShooters(target)) return 0f;
                    return target.Power * weight * target.GetGain(spell.id, amount) * fade;
            }
        }

        /// <summary>
        /// Finds the best places for a spell with an area that deals no damage. An army needs no place, only a reason.
        /// Returns how many of `centres` were filled, best first.
        /// </summary>
        public int FindBestEffectAreas(VirtualStackState caster, VirtualSpell spell, float weight, Vector2Int[] centres, bool[] turned, float[] values, int limit)
        {
            bool isEverywhere = spell.shape == SpellShape.Army;
            float total = 0f;
            if (!isEverywhere) ClearBlasts();
            for (int i = 0; i < stacks.Count; i++)
            {
                float value = GetEffectValue(caster, spell, stacks[i], weight);
                if (value <= 0f) continue;
                total += value;
                if (!isEverywhere) AddToBlasts(i, spell.shape, value);
            }
            if (total <= 0f) return 0;
            if (isEverywhere && HelpsChildren(spell)) total += GetValueForChildren(caster, spell, null, weight);
            if (total <= 0f) return 0;
            if (!isEverywhere) return PickBlasts(centres, turned, values, limit);

            centres[0] = new Vector2Int(gridWidth / 2, gridHeight / 2);
            turned[0] = false;
            values[0] = total;
            return 1;
        }

        // --- Teleportation ---

        /// <summary>
        /// Finds the few teleportations worth a look: melee stacks to enemies they cannot reach or shooters they can pin,
        /// and pinned shooters to safety. Returns how many entries were filled, best first.
        /// </summary>
        public int FindBestTeleports(VirtualStackState caster, VirtualSpell spell, float shotWeight, int[] targetIds, Vector2Int[] tiles, float[] values, int limit)
        {
            int count = 0;
            RefreshOccupants();
            foreach (var stack in stacks)
            {
                if (stack.IsOffBoard || stack.playerIndex != caster.playerIndex || !CanAffect(spell, stack)) continue;
                if (stack.CanShoot)
                {
                    if (!IsShooterBlocked(stack) || !FindSafeTile(stack, out Vector2Int refuge)) continue;
                    AddTeleport(stack.id, refuge, 2f * GetShotValue(stack) * shotWeight, targetIds, tiles, values, limit, ref count);
                    continue;
                }
                foreach (var enemy in stacks)
                {
                    if (enemy.IsDead || enemy.IsObject || enemy.playerIndex == stack.playerIndex || enemy.IsHiddenFrom(stack.playerIndex)) continue;
                    if (GetDistanceMap(stack, enemy)[ToCell(stack.gridPosition)] <= stack.speed && !IsHeldByRoots(stack)) continue;
                    if (!FindTileAt(stack, enemy, shotWeight, out Vector2Int tile, out float value)) continue;
                    AddTeleport(stack.id, tile, value + TeleportedStrikeShare * GetDamageValue(enemy, CalculateMeleeAttackDamage(stack, enemy, 0)),
                        targetIds, tiles, values, limit, ref count);
                }
            }
            return count;
        }

        private bool IsHeldByRoots(VirtualStackState stack) => stack.entanglers != 0UL && GetHolders(stack) != 0UL;

        private static void AddTeleport(int targetId, Vector2Int tile, float value, int[] targetIds, Vector2Int[] tiles, float[] values, int limit, ref int count)
        {
            if (value <= 0f || (count == limit && value <= values[count - 1])) return;
            int place = count < limit ? count++ : count - 1;
            for (; place > 0 && values[place - 1] < value; place--)
            {
                targetIds[place] = targetIds[place - 1];
                tiles[place] = tiles[place - 1];
                values[place] = values[place - 1];
            }
            targetIds[place] = targetId;
            tiles[place] = tile;
            values[place] = value;
        }

        /// <summary>
        /// Best tile to strike an enemy from: beside other shooters too, but away from other melee stacks and from fire.
        /// </summary>
        private bool FindTileAt(VirtualStackState stack, VirtualStackState enemy, float shotWeight, out Vector2Int best, out float bestValue)
        {
            best = default;
            bestValue = float.NegativeInfinity;
            int self = stacks.IndexOf(stack) + 1;
            int left = stack.isLarge ? 2 : 1;
            int right = enemy.isLarge ? 2 : 1;
            for (int y = enemy.gridPosition.y - left; y <= enemy.gridPosition.y + right; y++)
            {
                for (int x = enemy.gridPosition.x - left; x <= enemy.gridPosition.x + right; x++)
                {
                    if (!IsFree(x, y, stack.isLarge, self, self)) continue;
                    Vector2Int tile = new Vector2Int(x, y);
                    float value = -GetDamageValue(stack, GetHazardDamage(stack, tile));
                    foreach (var other in stacks)
                    {
                        if (other.IsDead || other.IsObject || other.playerIndex == stack.playerIndex || other.IsHiddenFrom(stack.playerIndex)) continue;
                        if (!AreAdjacent(tile, stack.isLarge, other.gridPosition, other.isLarge)) continue;
                        if (other.CanShoot) value += GetShotValue(other) * shotWeight;
                        else if (other != enemy) value -= 0.05f * stack.Power;
                    }
                    if (value <= bestValue) continue;
                    bestValue = value;
                    best = tile;
                }
            }
            return bestValue > float.NegativeInfinity;
        }

        /// <summary>
        /// Free tile as far as possible from every enemy, and never beside one.
        /// </summary>
        private bool FindSafeTile(VirtualStackState shooter, out Vector2Int best)
        {
            best = default;
            int bestDistance = 1;
            int self = stacks.IndexOf(shooter) + 1;
            for (int cell = 0; cell < gridWidth * gridHeight; cell++)
            {
                Vector2Int tile = ToPosition(cell);
                if (!IsFree(tile.x, tile.y, shooter.isLarge, self, self) || GetHazardDamage(shooter, tile) > 0) continue;
                int distance = int.MaxValue;
                foreach (var enemy in stacks)
                {
                    if (enemy.IsDead || enemy.IsObject || enemy.playerIndex == shooter.playerIndex || enemy.IsHiddenFrom(shooter.playerIndex)) continue;
                    distance = Mathf.Min(distance, CombatRules.GetFootprintDistance(tile, shooter.isLarge, enemy.gridPosition, enemy.isLarge));
                }
                if (distance <= bestDistance) continue;
                bestDistance = distance;
                best = tile;
            }
            return bestDistance > 1;
        }

        private int GetHazardDamage(VirtualStackState stack, Vector2Int tile)
        {
            int damage = fire != null && !fire.IsEmpty ? GetFlameDamage(stack, fire.GetFlame(tile, stack.isLarge)) : 0;
            return clouds != null && clouds.Count > 0 ? damage + GetCloudDamage(stack, tile) : damage;
        }
    }
}
