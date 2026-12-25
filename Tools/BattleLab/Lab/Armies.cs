using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using HommClone.AI;

namespace BattleLab
{
    /// <summary>
    /// A few stacks that fight together. Creatures are places in Creature.All.
    /// </summary>
    public sealed class Army
    {
        private const double MixedShare = 0.3; // The other armies come from one faction, as they mostly do in the game
        private const int Fewest = 3, Most = 6;

        private static readonly int[][] Factions = Creature.All.Select((c, i) => (c.Faction, i)).GroupBy(c => c.Faction).Where(g => g.Key != "Neutrals").Select(g => g.Select(c => c.i).ToArray()).ToArray();
        private static readonly int[] Neutrals = Enumerable.Range(0, Creature.All.Length).Where(i => Creature.All[i].Faction == "Neutrals").ToArray();

        public readonly int[] Kinds, Counts;

        public Army(int[] kinds, int[] counts)
        {
            Kinds = kinds;
            Counts = counts;
        }

        public double GetPower(double[] power)
        {
            double sum = 0;
            for (int i = 0; i < Kinds.Length; i++) sum += Counts[i] * power[Kinds[i]];
            return sum;
        }

        /// <summary>
        /// A random army worth about `worth` by the given power of each creature. The stacks are worth about the same, so that weak
        /// creatures matter as much for the result as dragons do.
        /// </summary>
        public static Army Create(Random random, double worth, double[] power)
        {
            int size = random.Next(Fewest, Most + 1);
            bool isMixed = random.NextDouble() < MixedShare;
            int[] faction = Factions[random.Next(Factions.Length)];
            var kinds = new List<int>();
            while (kinds.Count < size)
            {
                // Neutral creatures only join mixed armies, so there they come up more often
                int kind = !isMixed ? faction[random.Next(faction.Length)] : random.Next(5) == 0 ? Neutrals[random.Next(Neutrals.Length)] : random.Next(Creature.All.Length);
                bool isTaken = kinds.Any(k => k == kind || !isMixed && Creature.All[k].Tier == Creature.All[kind].Tier); // One upgrade of each tier
                if (!isTaken) kinds.Add(kind);
            }
            double[] shares = kinds.Select(_ => 0.4 + 1.2 * random.NextDouble()).ToArray();
            double total = shares.Sum();
            int[] counts = kinds.Select((kind, i) => Math.Max(1, (int)(worth * shares[i] / total / power[kind] + random.NextDouble()))).ToArray();
            return new Army(kinds.ToArray(), counts);
        }

        public override string ToString() => string.Join(" ", Kinds.Select((kind, i) => $"{kind}x{Counts[i]}"));

        public static Army Parse(string text)
        {
            int[][] stacks = text.Split(' ').Select(s => s.Split('x').Select(int.Parse).ToArray()).ToArray();
            return new Army(stacks.Select(s => s[0]).ToArray(), stacks.Select(s => s[1]).ToArray());
        }
    }

    /// <summary>
    /// Two armies that met twice, with sides swapped.
    /// </summary>
    public sealed class ArmyBattle
    {
        public Army First, Second;
        public double Score; // Of the first one: 1 if it won both battles, 0.5 for one each

        /// <param name="powers">The armies are about even by one of these, by turns.</param>
        /// <param name="unevenness">Spread of how much more one army is worth, as a share.</param>
        public static ArmyBattle[] Play(int count, double[][] powers, double unevenness, IBattleAi ai, int seed, int threads, bool isBalanced = false, bool hasHeroes = false)
        {
            var result = new ArmyBattle[count];
            int turns = 0, endless = 0;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Parallelism.Run(count, threads, i =>
            {
                int battleSeed = unchecked(seed * 1000003 + i);
                var random = new Random(battleSeed);
                double[] power = powers[i % powers.Length];
                double worth = 20000 * Math.Pow(10, random.NextDouble()); // Early armies to late ones
                double edge = Math.Exp(unevenness * (random.NextDouble() * 2 - 1));
                var battle = new ArmyBattle { First = Army.Create(random, worth * edge, power), Second = Army.Create(random, worth / edge, power) };
                for (int side = 1; side <= 2; side++)
                {
                    VirtualBattleState board = BoardFactory.CreateArmyBattle(battle.First, battle.Second, side == 2, battleSeed, isBalanced, hasHeroes);
                    BattleResult played = Referee.Play(board, ai, ai, battleSeed + side);
                    battle.Score += played.winner == 0 ? 0.25 : played.winner == side ? 0.5 : 0;
                    Interlocked.Add(ref turns, played.turns);
                    if (played.isEndless) Interlocked.Increment(ref endless);
                }
                result[i] = battle;
            });
            Console.WriteLine($"{count * 2} battles in {clock.Elapsed.TotalSeconds:F0} s, {turns / (2.0 * count):F0} turns each, {endless} without an end, same army won both: {result.Count(b => b.Score == 0 || b.Score == 1) / (double)count:P0}");
            return result;
        }

        public static void Save(string path, IEnumerable<ArmyBattle> battles)
        {
            File.WriteAllLines(path, battles.Select(b => string.Create(CultureInfo.InvariantCulture, $"{b.First},{b.Second},{b.Score}")));
        }

        public static ArmyBattle[] Load(string path)
        {
            return File.ReadLines(path).Select(line => line.Split(',')).Select(p => new ArmyBattle { First = Army.Parse(p[0]), Second = Army.Parse(p[1]), Score = double.Parse(p[2], CultureInfo.InvariantCulture) }).ToArray();
        }
    }
}
