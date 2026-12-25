using System;
using System.Collections.Generic;
using System.Linq;
using HommClone.AI;

namespace BattleLab
{
    /// <summary>
    /// Kinds of battles to compare two AIs in. Each board is played twice with the AIs swapped, so both armies need not be equal.
    /// </summary>
    public static class Matchups
    {
        private static readonly int[] Everyone = Enumerable.Range(0, Creature.All.Length).ToArray();
        private static readonly int[] Shooters = Pick(c => c.Shots > 0);
        private static readonly int[] Melee = Pick(c => c.Shots == 0);
        private static readonly int[] Fast = Pick(c => c.Shots == 0 && (c.Has("Flyer") || c.Speed >= 7));
        private static readonly int[] Slow = Pick(c => c.Shots == 0 && !c.Has("Flyer") && c.Speed <= 5);
        // Shooters from those that hit hardest for their health to those that hit least
        private static readonly int[] ByDamage = Shooters.OrderByDescending(i => (double)(Creature.All[i].MinDamage + Creature.All[i].MaxDamage) / Creature.All[i].Health).ToArray();
        private static readonly int[] Fragile = ByDamage.Take(ByDamage.Length / 3).ToArray();
        private static readonly int[] Sturdy = ByDamage.Skip(ByDamage.Length * 2 / 3).ToArray();

        private static readonly double[] Worth = Creature.All.Select(c => (double)CreatureWorth.Get(c.Name, c.Power)).ToArray();

        private static readonly Dictionary<string, Func<Random, int, (Army, Army)>> Kinds = new Dictionary<string, Func<Random, int, (Army, Army)>>
        {
            ["shooters"] = (random, stacks) => Mirror(Create(random, stacks, Shooters)),           // Only shooters on both sides
            ["guarded"] = (random, stacks) => Mirror(Create(random, stacks, Shooters, Melee)),      // Half shooters, half melee
            ["fragile"] = (random, stacks) => Mirror(Create(random, stacks, Fragile, Melee)),       // Shooters that hit hard and die fast
            ["sturdy"] = (random, stacks) => Mirror(Create(random, stacks, Sturdy, Melee)),         // Shooters with much health and weak shots
            ["rush"] = (random, stacks) => (Create(random, stacks, Shooters), Create(random, stacks, Fast)), // Fast and flying melee against shooters
            ["siege"] = (random, stacks) => (Create(random, stacks, Shooters), Create(random, stacks, Slow)), // Slow melee against shooters
            ["single"] = (random, stacks) => Mirror(Create(random, stacks, Shooters, Melee, Melee, Melee)), // One shooter in each army of four
            ["melee"] = (random, stacks) => Mirror(Create(random, stacks, Melee)),                  // No shooters at all
            ["factions"] = (random, stacks) => CreateFactions(random) // Armies as in the game
        };

        public static string Names => "any, all, " + string.Join(", ", Kinds.Keys);

        /// <param name="kind">"any" is a mirror match of random creatures, and "all" each of the other kinds in turn.</param>
        public static VirtualBattleState CreateBoard(string kind, int seed, int stacks)
        {
            if (kind == "any") return BoardFactory.CreateMirrorMatch(seed, stacks);
            if (kind == "all") kind = Kinds.Keys.ElementAt((int)((uint)seed % Kinds.Count));
            if (!Kinds.TryGetValue(kind, out var create)) throw new LabException($"There are no battles called \"{kind}\", only {Names}.");

            var random = new Random(seed);
            (Army first, Army second) = create(random, stacks);
            return BoardFactory.CreateArmyBattle(first, second, false, seed, false, random.Next(2) == 0);
        }

        private static (Army, Army) CreateFactions(Random random)
        {
            double worth = 10000 * Math.Pow(4, random.NextDouble());
            return (Army.Create(random, worth, Worth), Army.Create(random, worth, Worth));
        }

        private static int[] Pick(Func<Creature, bool> isWanted) => Everyone.Where(i => isWanted(Creature.All[i])).ToArray();

        private static (Army, Army) Mirror(Army army) => (army, new Army(army.Kinds, army.Counts));

        /// <summary>
        /// An army whose stacks come from each of the groups in turn and are worth about the same.
        /// </summary>
        private static Army Create(Random random, int stacks, params int[][] groups)
        {
            var kinds = new List<int>();
            while (kinds.Count < stacks)
            {
                int[] group = groups[kinds.Count % groups.Length];
                int kind = group[random.Next(group.Length)];
                if (!kinds.Contains(kind)) kinds.Add(kind);
            }
            return new Army(kinds.ToArray(), kinds.Select(kind => Math.Max(1, (int)(20000.0 / stacks * (0.6 + 0.8 * random.NextDouble()) / Worth[kind] + 0.5))).ToArray());
        }
    }
}
