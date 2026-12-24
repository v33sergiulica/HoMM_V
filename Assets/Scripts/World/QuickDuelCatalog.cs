using System.Collections.Generic;
using HommClone.Creatures;
using HommClone.Heroes;
using HommClone.Spells;
using UnityEngine;

namespace HommClone.World
{
    /// <summary>One side of a Quick Duel.</summary>
    public class QuickDuelSide
    {
        public string title;
        public string heroName;
        public Faction faction;
        public int attack = 8;
        public int defense = 8;
        public int spellPower = 10;
        public int knowledge = 12;
        public int level = 15;
        public SecondarySkillType[] expertSkills = { };
        public string[] perks = { };
        public SpellId[] spells = { };
        public (string creature, int count)[] army;

        public HeroData CreateHero()
        {
            var hero = new HeroData
            {
                heroName = heroName, faction = faction, attack = attack, defense = defense,
                spellPower = spellPower, knowledge = knowledge, level = level
            };
            foreach (SecondarySkillType skill in expertSkills) hero.secondarySkills.Add(new SecondarySkillSlot(skill, SkillRank.Expert));
            hero.unlockedPerks.AddRange(perks);
            foreach (SpellId id in spells)
            {
                Spell spell = QuickDuelCatalog.FindSpell(id);
                if (!hero.TeachSpell(spell)) Debug.LogWarning($"[QuickDuelCatalog] {heroName} cannot learn {id}.");
            }
            return hero;
        }

        public List<ArmySlot> CreateArmy(List<CreatureData> allCreatures)
        {
            var slots = new List<ArmySlot>();
            foreach (var (creature, count) in army)
            {
                CreatureData data = allCreatures.Find(c => c != null && c.CreatureName == creature);
                if (data != null) slots.Add(new ArmySlot(data, count));
                else Debug.LogWarning($"[QuickDuelCatalog] No creature is called {creature}.");
            }
            return slots;
        }

        public string DescribeArmy()
        {
            var parts = new List<string>();
            foreach (var (creature, count) in army) parts.Add($"{count}x {creature}");
            return string.Join(", ", parts);
        }

        public string DescribeSpells()
        {
            var names = new List<string>();
            foreach (SpellId id in spells)
            {
                Spell spell = QuickDuelCatalog.FindSpell(id);
                if (spell != null) names.Add(spell.SpellName);
            }
            return string.Join(", ", names);
        }
    }

    public class QuickDuel
    {
        public string name;
        public string hint = "";
        public bool isLocked;
        public QuickDuelSide player;
        public QuickDuelSide enemy;
    }

    /// <summary>
    /// The matchups of the Quick Duel menu. The later ones pit unusual abilities and spells against each other.
    /// </summary>
    public static class QuickDuelCatalog
    {
        private static readonly string[] MasterPerks =
        {
            CombatRules.MasterOfBlessings, CombatRules.MasterOfAbjuration, CombatRules.MasterOfWrath,
            CombatRules.MasterOfCurses, CombatRules.MasterOfMind, CombatRules.MasterOfPain,
            CombatRules.GetRiderPerk(SpellRider.Burn), CombatRules.GetRiderPerk(SpellRider.Freeze), CombatRules.GetRiderPerk(SpellRider.Stun),
            CombatRules.MasterOfLife, CombatRules.MasterOfEarthblood, CombatRules.MasterOfConjuration
        };

        public static readonly QuickDuel[] Duels =
        {
            new QuickDuel
            {
                name = "Haven Crusaders vs Necropolis Undead (Mid Tier)",
                player = Christian("Haven Crusaders", Faction.Haven, ("Peasant", 25), ("Archer", 15), ("Footman", 8), ("Griffin", 4)),
                enemy = Sandro("Necropolis Undead", Faction.Necropolis, ("Skeleton", 30), ("Zombie", 18), ("Vampire", 6), ("Lich", 3))
            },
            new QuickDuel
            {
                name = "Academy Spellweavers vs Inferno Legion",
                isLocked = true,
                player = Christian("Academy Spellweavers", Faction.Academy, ("Gremlin", 20), ("Stone Gargoyle", 12), ("Iron Golem", 6), ("Mage", 4)),
                enemy = Sandro("Inferno Legion", Faction.Inferno, ("Imp", 25), ("Horned Demon", 14), ("Hell Hound", 8), ("Succubus", 3))
            },
            new QuickDuel
            {
                name = "Epic Showdown (Archangels & Champions vs Bone Dragons)",
                player = Christian("Haven Heavy Vanguard", Faction.Haven, ("Archangel", 3), ("Cavalier", 6), ("Priest", 15)),
                enemy = Sandro("Necropolis Dread Host", Faction.Necropolis, ("Bone Dragon", 4), ("Wraith", 8), ("Archlich", 12))
            },
            new QuickDuel
            {
                name = "Second Chances (Resurrection vs Curses)",
                hint = "Lose some Squires, then revive them with the Archangels or the hero. Lay Hands and Cleansing remove curses.",
                player = new QuickDuelSide
                {
                    title = "Haven Lightbringers", heroName = "Ellaine", faction = Faction.Haven,
                    expertSkills = new[] { SecondarySkillType.LightMagic },
                    spells = new[] { SpellId.Resurrection, SpellId.Regeneration, SpellId.Cleansing, SpellId.DivineStrength, SpellId.RighteousMight, SpellId.DivineVengeance },
                    army = new[] { ("Archangel", 3), ("Paladin", 3), ("Inquisitor", 4), ("Imperial Griffin", 8), ("Squire", 25) }
                },
                enemy = new QuickDuelSide
                {
                    title = "Inferno Tormentors", heroName = "Grawl", faction = Faction.Inferno, spellPower = 4,
                    expertSkills = new[] { SecondarySkillType.DarkMagic, SecondarySkillType.DestructiveMagic },
                    spells = new[] { SpellId.Weakness, SpellId.Vulnerability, SpellId.Suffering, SpellId.Sorrow, SpellId.CurseOfTheNetherworld, SpellId.Fireball },
                    army = new[] { ("Arch Demon", 2), ("Pit Spawn", 4), ("Nightmare", 6), ("Succubus Mistress", 10), ("Cerberus", 22) }
                }
            },
            new QuickDuel
            {
                name = "Mind Games (Puppet Master & Invisibility)",
                hint = "Control or Frenzy the Rakshasas. Colossi and Golems have no mind to break. Hide the Stalkers and Mistresses first.",
                player = new QuickDuelSide
                {
                    title = "Dungeon Manipulators", heroName = "Vayshan", faction = Faction.Dungeon,
                    expertSkills = new[] { SecondarySkillType.DarkMagic },
                    spells = new[] { SpellId.PuppetMaster, SpellId.Frenzy, SpellId.Blindness, SpellId.Confusion, SpellId.Vampirism, SpellId.Decay },
                    army = new[] { ("Shadow Mistress", 4), ("Shadow Matriarch", 3), ("Minotaur Taskmaster", 16), ("Blood Sister", 20), ("Stalker", 40) }
                },
                enemy = new QuickDuelSide
                {
                    title = "Academy Guardians", heroName = "Zehir", faction = Faction.Academy,
                    expertSkills = new[] { SecondarySkillType.DestructiveMagic, SecondarySkillType.LightMagic },
                    spells = new[] { SpellId.ChainLightning, SpellId.StoneSpikes, SpellId.EldritchArrow, SpellId.MagicalImmunity, SpellId.Cleansing },
                    army = new[] { ("Colossus", 2), ("Rakshasa Kshatra", 4), ("Djinn Vizier", 8), ("Archmage", 12), ("Steel Golem", 20) }
                }
            },
            new QuickDuel
            {
                name = "Holy Light vs Dark Minds (enemy Puppet Master)",
                hint = "The enemy can take over your troops. Word of Light burns all undead at once. Spectres drain the mana of casters.",
                player = new QuickDuelSide
                {
                    title = "Haven Purifiers", heroName = "Godric", faction = Faction.Haven, spellPower = 4,
                    expertSkills = new[] { SecondarySkillType.LightMagic },
                    spells = new[] { SpellId.WordOfLight, SpellId.DivineVengeance, SpellId.Cleansing, SpellId.MagicalImmunity, SpellId.Endurance, SpellId.Haste },
                    army = new[] { ("Champion", 4), ("Inquisitor", 5), ("Battle Griffin", 12), ("Vindicator", 28), ("Marksman", 40) }
                },
                enemy = new QuickDuelSide
                {
                    title = "Necropolis Mindbreakers", heroName = "Raven", faction = Faction.Necropolis, spellPower = 6,
                    expertSkills = new[] { SecondarySkillType.DarkMagic },
                    spells = new[] { SpellId.PuppetMaster, SpellId.Frenzy, SpellId.Blindness, SpellId.Vampirism, SpellId.CurseOfTheNetherworld, SpellId.Slow },
                    army = new[] { ("Wraith", 4), ("Vampire Prince", 12), ("Spectre", 28), ("Poltergeist", 20), ("Skeleton Warrior", 90) }
                }
            },
            new QuickDuel
            {
                name = "Walking Forest (Teleportation & Roots)",
                hint = "Teleport a Treant beside the shooters and let it hold them. Deflect Missile counters the Harpooners.",
                player = new QuickDuelSide
                {
                    title = "Sylvan Grove", heroName = "Findan", faction = Faction.Sylvan,
                    expertSkills = new[] { SecondarySkillType.LightMagic, SecondarySkillType.DestructiveMagic },
                    spells = new[] { SpellId.Teleportation, SpellId.DeflectMissile, SpellId.Regeneration, SpellId.Endurance, SpellId.Haste, SpellId.StoneSpikes },
                    army = new[] { ("Emerald Dragon", 1), ("Ancient Treant", 4), ("Savage Treant", 4), ("Druid Elder", 8), ("Master Hunter", 18), ("War Dancer", 25) }
                },
                enemy = new QuickDuelSide
                {
                    title = "Fortress Frostguard", heroName = "Wulfstan", faction = Faction.Fortress,
                    expertSkills = new[] { SecondarySkillType.DestructiveMagic },
                    spells = new[] { SpellId.CircleOfWinter, SpellId.IceBolt, SpellId.DeepFreeze, SpellId.Firewall },
                    army = new[] { ("Magma Dragon", 1), ("Thunder Thane", 4), ("Rune Patriarch", 6), ("Whitebear Rider", 16), ("Berserker", 14), ("Harpooner", 45) }
                }
            },
            new QuickDuel
            {
                name = "Storm of Magic (Armageddon vs Immunity)",
                hint = "Black Dragons ignore all magic, the Golems most of it. Gremlins repair Golems. Your spells can also burn, freeze and stun.",
                player = new QuickDuelSide
                {
                    title = "Academy Stormcallers", heroName = "Nathir", faction = Faction.Academy, spellPower = 12, knowledge = 15,
                    expertSkills = new[] { SecondarySkillType.DestructiveMagic },
                    perks = MasterPerks,
                    spells = new[] { SpellId.Armageddon, SpellId.MeteorShower, SpellId.Implosion, SpellId.ChainLightning, SpellId.LightningBolt, SpellId.Fireball, SpellId.IceBolt },
                    army = new[] { ("Storm Titan", 2), ("Djinn Vizier", 7), ("Battle Mage", 12), ("Steel Golem", 20), ("Master Gremlin", 70) }
                },
                enemy = new QuickDuelSide
                {
                    title = "Dungeon Spellbreakers", heroName = "Sorgal", faction = Faction.Dungeon,
                    expertSkills = new[] { SecondarySkillType.LightMagic, SecondarySkillType.DestructiveMagic },
                    spells = new[] { SpellId.MagicalImmunity, SpellId.Implosion, SpellId.EldritchArrow, SpellId.MeteorShower },
                    army = new[] { ("Black Dragon", 2), ("Foul Hydra", 5), ("Grim Raider", 9), ("Blood Fury", 15), ("Assassin", 26) }
                }
            },
            new QuickDuel
            {
                name = "Dives and Leaps (Mass Spells)",
                hint = "Both heroes know the mass versions of their spells, at double cost. The enemy dives with Griffins and revives with Archangels.",
                player = new QuickDuelSide
                {
                    title = "Inferno Raiders", heroName = "Alastor", faction = Faction.Inferno, knowledge = 15,
                    expertSkills = new[] { SecondarySkillType.DarkMagic },
                    perks = MasterPerks,
                    spells = new[] { SpellId.Slow, SpellId.Weakness, SpellId.Vulnerability, SpellId.Suffering, SpellId.Confusion, SpellId.Decay },
                    army = new[] { ("Arch Demon", 1), ("Hell Stallion", 6), ("Firehound", 22), ("Horned Overseer", 50), ("Horned Grunt", 55) }
                },
                enemy = new QuickDuelSide
                {
                    title = "Haven Skyguard", heroName = "Klaus", faction = Faction.Haven, knowledge = 15,
                    expertSkills = new[] { SecondarySkillType.LightMagic },
                    perks = MasterPerks,
                    spells = new[] { SpellId.Haste, SpellId.DivineStrength, SpellId.Endurance, SpellId.Cleansing, SpellId.RighteousMight },
                    army = new[] { ("Archangel", 2), ("Champion", 3), ("Imperial Griffin", 9), ("Battle Griffin", 9), ("Squire", 20) }
                }
            },
            new QuickDuel
            {
                name = "Conjurers' War (Summoning Magic)",
                hint = "You know every Summoning spell. Keep the enemy behind walls and mines while your hive and Phoenix wear them down.",
                player = new QuickDuelSide
                {
                    title = "Academy Conjurers", heroName = "Jhora", faction = Faction.Academy, knowledge = 20,
                    expertSkills = new[] { SecondarySkillType.SummoningMagic },
                    perks = MasterPerks,
                    spells = new[]
                    {
                        SpellId.FistOfWrath, SpellId.FireTrap, SpellId.WaspSwarm, SpellId.RaiseDead, SpellId.ArcaneCrystal, SpellId.PhantomForces,
                        SpellId.BladeBarrier, SpellId.SummonElementals, SpellId.SummonHive, SpellId.ArcaneArmor, SpellId.ConjurePhoenix
                    },
                    army = new[] { ("Titan", 1), ("Rakshasa Rani", 3), ("Djinn", 6), ("Mage", 12), ("Iron Golem", 20) }
                },
                enemy = new QuickDuelSide
                {
                    title = "Sylvan Wardens", heroName = "Elleshar", faction = Faction.Sylvan, knowledge = 15,
                    expertSkills = new[] { SecondarySkillType.SummoningMagic },
                    spells = new[] { SpellId.FistOfWrath, SpellId.WaspSwarm, SpellId.FireTrap, SpellId.ArcaneArmor, SpellId.SummonElementals, SpellId.PhantomForces },
                    army = new[] { ("Emerald Dragon", 2), ("Savage Treant", 4), ("Silver Unicorn", 8), ("Druid Elder", 12), ("Blade Dancer", 35) }
                }
            }
        };

        public static Spell FindSpell(SpellId id)
        {
            foreach (Spell spell in SpellCatalog.GetAllSpells())
            {
                if (spell != null && spell.Id == id) return spell;
            }
            return null;
        }

        private static QuickDuelSide Christian(string title, Faction faction, params (string, int)[] army) => new QuickDuelSide
        {
            title = title, heroName = "Commander Christian", faction = faction, attack = 4, defense = 4, spellPower = 3, knowledge = 3, level = 5, army = army
        };

        private static QuickDuelSide Sandro(string title, Faction faction, params (string, int)[] army) => new QuickDuelSide
        {
            title = title, heroName = "Arch-Lich Sandro", faction = faction, attack = 3, defense = 3, spellPower = 5, knowledge = 5, level = 5, army = army
        };
    }
}
