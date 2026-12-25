using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using HommClone.AI;
using HommClone.Creatures;
using HommClone.Spells;
using UnityEngine;

namespace BattleLab
{
    /// <summary>
    /// A kind of creature, read from the game's own JSON files.
    /// </summary>
    public sealed class Creature : CreatureData
    {
        public string Name, Faction;
        public int Tier, Rank, Attack, Defense, MinDamage, MaxDamage, Health, Speed, Initiative, Shots, Mana, Growth;
        public string[] AbilityNames;
        public CreatureTrait Traits;
        public CombatAbility Abilities;
        public ActivatedAbility Activated;
        public VirtualSpell[] Spells; // Null unless it is a caster

        public int Power => AIValue;
        public bool Has(string ability) => AbilityNames.Contains(ability);

        public static readonly Creature[] All = LoadAll();
        public static readonly Creature[] Casters = All.Where(c => c.Spells != null).ToArray();
        public static readonly Creature[] Immune = All.Where(c => c.Has("Immune to Magic")).ToArray();
        public static readonly Creature[] Others = All.Except(Casters).Except(Immune).ToArray();

        public static Creature Find(string name)
        {
            return All.FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? throw new LabException($"There is no creature called \"{name}\".");
        }

        private static Creature[] LoadAll()
        {
            var result = new List<Creature>();
            foreach (string file in Directory.GetFiles(Path.Combine(Folders.Assets, "GameData", "Creatures"), "*.json").OrderBy(f => f, StringComparer.Ordinal))
            {
                using JsonDocument json = JsonDocument.Parse(File.ReadAllText(file));
                string faction = json.RootElement.GetProperty("faction").GetString();
                foreach (JsonElement entry in json.RootElement.GetProperty("creatures").EnumerateArray()) result.Add(Read(entry, faction));
            }
            return result.ToArray();
        }

        private static Creature Read(JsonElement json, string faction)
        {
            int Number(string key) => json.GetProperty(key).GetInt32();
            var creature = new Creature
            {
                Name = json.GetProperty("name").GetString(),
                Faction = faction,
                Tier = Number("tier"),
                Rank = Number("upgradeRank"),
                Attack = Number("attack"),
                Defense = Number("defense"),
                MinDamage = Number("minDamage"),
                MaxDamage = Number("maxDamage"),
                Health = Number("hitPoints"),
                Speed = Number("speed"),
                Initiative = Number("initiative"),
                Shots = Number("shots"),
                Mana = Number("mana"),
                Growth = Number("weeklyGrowth"),
                AIValue = Number("power"),
                AbilityNames = json.GetProperty("abilities").EnumerateArray().Select(a => a.GetString()).ToArray()
            };

            foreach (string key in creature.AbilityNames.Select(ToKey))
            {
                creature.Traits |= CombatRules.GetTraitForAbility(key);
                creature.Abilities |= CombatRules.GetCombatAbility(key);
                if (creature.Activated == ActivatedAbility.None) creature.Activated = CombatRules.GetActivatedAbility(key);
            }
            if (creature.Has("Large Creature")) creature.Traits |= CreatureTrait.Large;
            if ((creature.Traits & (CreatureTrait.Undead | CreatureTrait.ImmuneToMagic | CreatureTrait.NotLiving)) != 0) creature.Traits |= CreatureTrait.ImmuneToMind;

            // Stronger or weaker versions of an ability, as in the game's CreatureData
            if (creature.Name == "Manticore") creature.Abilities = creature.Abilities & ~CombatAbility.Poison | CombatAbility.StrongPoison;
            if (creature.Name == "Hydra") creature.Abilities = creature.Abilities & ~CombatAbility.SprayAttack | CombatAbility.Whirlwind;
            if (creature.Name == "Firehound") creature.Abilities |= CombatAbility.WeakSideHits;

            CreatureSpell[] book = CombatRules.GetSpellbook(ToKey(creature.Name));
            if (creature.Mana > 0 && book.Length > 0) creature.Spells = book.Select(s => SpellFactory.Create(s.id, s.mastery, faction == "Neutrals")).ToArray();
            return creature;
        }

        private static string ToKey(string name) => string.Concat(name.Where(char.IsLetterOrDigit)).ToLowerInvariant();

        /// <summary>
        /// A stack as BattleAIManager describes one at the start of a battle.
        /// </summary>
        public VirtualStackState CreateStack(int id, int player, int count, Vector2Int tile, bool isBalanced)
        {
            bool causesFear = Has("Fear Attack");
            return new VirtualStackState
            {
                id = id,
                name = Name,
                creatureType = this,
                playerIndex = player,
                homePlayer = player,
                gridPosition = tile,
                count = count,
                initialCount = count,
                startingCount = count,
                currentHealth = Health,
                maxHealth = Health,
                originalHealth = Health,
                tier = Tier,
                casterLevel = CombatRules.GetCreatureLevel(Tier, Rank > 0),
                isNeutral = Faction == "Neutrals",
                traits = Traits,
                ownTraits = Traits,
                abilities = Abilities,
                ability = Activated,
                abilityUses = CombatRules.GetAbilityUses(Activated),
                attack = Attack,
                defense = Defense,
                minDamage = MinDamage,
                maxDamage = MaxDamage,
                speed = Speed,
                initiative = Initiative,
                initiativeBeforeEffects = Initiative,
                isRanged = Shots > 0,
                currentAmmo = Shots,
                isFlying = Has("Flyer"),
                isLarge = Has("Large Creature"),
                hasUnlimitedRetaliation = Has("Unlimited Retaliation"),
                hasNoEnemyRetaliation = Has("No Enemy Retaliation"),
                hasFearAttack = causesFear,
                fearTriggerChance = causesFear ? 0.25f + 0.05f * Math.Max(0, Tier - 1) : 0f,
                deathStarePenalty = Has("Death Stare") ? 1 : 0,
                hasPendingManaRaid = (Traits & (CreatureTrait.ManaDestroyer | CreatureTrait.ManaStealer)) != 0,
                isBalanced = isBalanced,
                aiValuePerUnit = Power,
                weeklyGrowth = Growth,
                spells = Spells,
                maxMana = Spells != null ? Mana : 0,
                currentMana = Spells != null ? Mana : 0
            };
        }
    }
}
