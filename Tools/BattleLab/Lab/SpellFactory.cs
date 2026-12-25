using System;
using System.Linq;
using HommClone.AI;
using HommClone.Creatures;
using HommClone.Spells;

namespace BattleLab
{
    /// <summary>
    /// Builds spells for the AI's board from the numbers in CombatRules.
    /// </summary>
    public static class SpellFactory
    {
        // Every spell that the battle AI can cast
        public static readonly SpellId[] All = Enum.GetValues<SpellId>().Where(id => id != SpellId.None).ToArray();

        public static bool HasMassVersion(SpellId id) => CombatRules.GetEffectSpell(id)?.massPerk is { Length: > 0 };

        public static VirtualSpell Create(SpellId id, SpellMastery mastery, bool isWeakened = false, bool hasPerk = false, bool isMass = false)
        {
            int bonus = hasPerk && !string.IsNullOrEmpty(CombatRules.GetPowerPerk(id)) ? CombatRules.PerkPowerBonus : 0;
            var effect = CombatRules.GetEffectSpell(id);
            if (effect != null)
            {
                return new VirtualSpell
                {
                    name = isMass ? "Mass " + effect.name : effect.name,
                    id = id,
                    kind = effect.kind,
                    mastery = mastery,
                    shape = isMass ? effect.massShape : effect.shape,
                    isWeakened = isWeakened,
                    manaCost = isMass ? effect.manaCost * 2 : effect.manaCost,
                    level = effect.level,
                    powerBonus = bonus
                };
            }
            var damage = CombatRules.GetDamageSpell(id);
            return new VirtualSpell
            {
                name = damage.name,
                id = id,
                kind = SpellEffectKind.Damage,
                element = damage.element,
                mastery = mastery,
                shape = damage.shape,
                rider = hasPerk ? damage.rider : SpellRider.None,
                isWeakened = isWeakened,
                manaCost = damage.manaCost,
                level = damage.level,
                powerBonus = bonus
            };
        }

        public static VirtualSpell Copy(VirtualSpell spell)
        {
            return new VirtualSpell
            {
                name = spell.name, id = spell.id, kind = spell.kind, element = spell.element, mastery = spell.mastery, shape = spell.shape, rider = spell.rider,
                isWeakened = spell.isWeakened, manaCost = spell.manaCost, level = spell.level, powerBonus = spell.powerBonus, conjured = spell.conjured
            };
        }

        /// <summary>
        /// What a Summoning spell of this hero calls, as BattleAIManager.AddConjured prepares it. Null for other spells.
        /// </summary>
        public static VirtualStackState CreateConjured(VirtualStackState hero, VirtualSpell spell)
        {
            if (spell.kind != SpellEffectKind.Summoning) return null;
            int spellPower = hero.heroSpellPower + spell.powerBonus;
            VirtualStackState result;

            if (spell.id == SpellId.SummonElementals)
            {
                int count = CombatRules.GetSummoningAmount(spell.id, spell.mastery, spellPower);
                result = Creature.Find("Earth Elemental").CreateStack(0, hero.playerIndex, count, default, false);
            }
            else
            {
                ConjuredStats stats = CombatRules.GetConjuredStats(spell.id, spell.mastery, spellPower, hero.casterLevel);
                Creature kind = spell.id == SpellId.ConjurePhoenix ? Creature.Find("Phoenix") : null;
                int power = stats.power;
                if (kind != null)
                {
                    power = CombatRules.GetScaledPower(kind.Power,
                        CombatRules.GetStrength(kind.MinDamage, kind.MaxDamage, kind.Attack, kind.Health, kind.Defense),
                        CombatRules.GetStrength(stats.minDamage, stats.maxDamage, stats.attack, stats.health, stats.defense));
                }
                float initiative = spell.id == SpellId.SummonHive ? CombatRules.GetHiveInitiative(spell.mastery, spellPower) : stats.initiative;
                CreatureTrait traits = kind != null ? kind.Traits : stats.traits;
                result = new VirtualStackState
                {
                    name = spell.name,
                    creatureType = new CreatureData { AIValue = power },
                    playerIndex = hero.playerIndex,
                    homePlayer = hero.playerIndex,
                    count = 1,
                    initialCount = 1,
                    startingCount = 1,
                    currentHealth = stats.health,
                    maxHealth = stats.health,
                    originalHealth = stats.health,
                    tier = stats.tier,
                    casterLevel = stats.tier,
                    traits = traits,
                    ownTraits = traits,
                    abilities = kind != null ? kind.Abilities : 0,
                    attack = stats.attack,
                    defense = stats.defense,
                    speed = stats.speed,
                    initiative = initiative,
                    initiativeBeforeEffects = initiative,
                    atb = spell.id == SpellId.SummonHive ? CombatRules.ExpectedHiveAtb : 0f,
                    minDamage = stats.minDamage,
                    maxDamage = stats.maxDamage,
                    isFlying = kind != null,
                    isLarge = kind != null,
                    aiValuePerUnit = power,
                    blastDamage = spell.id == SpellId.ArcaneCrystal ? CombatRules.GetSummoningAmount(spell.id, spell.mastery, spellPower) : 0
                };
            }
            result.isSummoned = true;
            result.conjuredBy = spell.id;
            return result;
        }
    }
}
