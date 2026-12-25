using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace BattleLab
{
    /// <summary>
    /// Troop vs troop. For each pair of creatures it searches the numbers at which either side wins half of the battles, then
    /// finds the power of each creature that explains all of these balances best.
    /// </summary>
    public sealed class DuelTable
    {
        private const double Limit = 6; // Doublings. Some pairs have no balance, like a slow walker against a fast shooter

        private readonly Creature[] _creatures;
        private readonly double[,] _advantage; // [a, b]: how often the worth of a's army has to be halved for a fair fight with b's

        private double _seconds;
        private long _battles;

        public double[] Change { get; private set; } // Doublings from today's power to the one measured

        private DuelTable(Creature[] creatures)
        {
            _creatures = creatures;
            _advantage = new double[creatures.Length, creatures.Length];
        }

        public static DuelTable Play(Creature[] creatures, IBattleAi ai, int power, int rounds, int seed, int threads)
        {
            var table = new DuelTable(creatures);
            var pairs = new List<(int a, int b)>();
            for (int a = 0; a < creatures.Length; a++)
            {
                for (int b = a + 1; b < creatures.Length; b++) pairs.Add((a, b));
            }

            var clock = Stopwatch.StartNew();
            Parallelism.Run(pairs.Count, threads, i =>
            {
                (int a, int b) = pairs[i];
                double advantage = FindAdvantage(creatures[a], creatures[b], ai, power, rounds, unchecked(seed * 1000003 + i));
                table._advantage[a, b] = advantage;
                table._advantage[b, a] = -advantage;
            });
            table._seconds = clock.Elapsed.TotalSeconds;
            table._battles = pairs.Count * 2L * rounds;
            table.Change = table.FitPower();
            return table;
        }

        /// <summary>
        /// Weakens whoever wins, in steps that shrink each time the winner changes. The average of the last steps is the balance.
        /// </summary>
        private static double FindAdvantage(Creature a, Creature b, IBattleAi ai, int power, int rounds, int seed)
        {
            var random = new Random(seed);
            double handicap = 0, step = 1.5, sum = 0;
            int last = 0, counted = 0;
            for (int round = 0; round < rounds; round++)
            {
                int countA = Hire(a, power * Math.Pow(2, -handicap / 2), random), countB = Hire(b, power * Math.Pow(2, handicap / 2), random);
                int boardSeed = random.Next(), score = 0;
                score += Sign(Referee.Play(BoardFactory.CreateDuel(a, countA, b, countB, boardSeed), ai, ai, boardSeed + 1).winner);
                score -= Sign(Referee.Play(BoardFactory.CreateDuel(b, countB, a, countA, boardSeed), ai, ai, boardSeed + 1).winner);

                int direction = Math.Sign(score);
                if (direction != 0 && last != 0 && direction != last) step = Math.Max(0.1, step * 0.5);
                if (direction != 0) last = direction;
                handicap = Math.Clamp(handicap + direction * step, -Limit, Limit);
                if (round < rounds / 2) continue;
                sum += handicap;
                counted++;
            }
            return sum / counted;
        }

        private static int Sign(int winner) => winner == 1 ? 1 : winner == 2 ? -1 : 0;

        // Rounds up or down at random, so that a few strong creatures are worth as much as asked for on average
        private static int Hire(Creature creature, double power, Random random) => Math.Max(1, (int)(power / creature.Power + random.NextDouble()));

        /// <summary>
        /// Least squares, but pairs far off the rest count less (Huber weights): being helpless against one enemy does not make a
        /// creature weak in general. The average over all creatures stays the same.
        /// </summary>
        private double[] FitPower()
        {
            int n = _creatures.Length;
            var change = new double[n];
            for (int pass = 0; pass < 200; pass++)
            {
                var next = new double[n];
                for (int a = 0; a < n; a++)
                {
                    double sum = 0, weights = 0;
                    for (int b = 0; b < n; b++)
                    {
                        if (a == b) continue;
                        double wanted = change[b] + _advantage[a, b];
                        double weight = Math.Min(1, 1 / Math.Max(1e-9, Math.Abs(wanted - change[a])));
                        sum += wanted * weight;
                        weights += weight;
                    }
                    next[a] = (change[a] + sum / weights) / 2;
                }
                double average = next.Average();
                for (int a = 0; a < n; a++) change[a] = next[a] - average;
            }
            return change;
        }

        private double GetMeasuredPower(int index) => _creatures[index].Power * Math.Pow(2, Change[index]);

        // How far a pair is from what the measured powers of both predict
        private double GetSurprise(int a, int b) => _advantage[a, b] - (Change[a] - Change[b]);

        public void Print()
        {
            int n = _creatures.Length;
            double error = 0;
            for (int a = 0; a < n; a++)
            {
                for (int b = 0; b < n; b++) error += a == b ? 0 : Math.Abs(GetSurprise(a, b));
            }
            Console.WriteLine($"{_battles} battles in {_seconds:F0} s. One power number per creature misses the balance of a pair by a factor of {Math.Pow(2, error / (n * Math.Max(1, n - 1))):F2} on average.");
            int[] order = Enumerable.Range(0, n).OrderByDescending(i => Change[i]).ToArray();
            foreach (int i in n <= 30 ? order : order.Take(15).Concat(order.TakeLast(15)))
            {
                Console.WriteLine($"  {_creatures[i].Name,-22} {_creatures[i].Power,6} -> {GetMeasuredPower(i),6:F0}  ({Math.Pow(2, Change[i]) - 1:+0%;-0%})");
            }
        }

        /// <summary>
        /// Rows of the last saved run, as in duels.csv.
        /// </summary>
        public static List<string[]> LoadSaved()
        {
            string path = Path.Combine(Folders.Results, "duels.csv");
            return File.Exists(path) ? File.ReadAllLines(path).Skip(1).Select(line => line.Split(',')).ToList() : new List<string[]>();
        }

        public string Save()
        {
            Directory.CreateDirectory(Folders.Results);
            int n = _creatures.Length;
            var text = new StringBuilder("creature,faction,tier,rank,is_ranged,is_caster,power,duel_power,change,best_against,worst_against\n");
            for (int i = 0; i < n; i++)
            {
                Creature c = _creatures[i];
                int[] foes = Enumerable.Range(0, n).Where(j => j != i).OrderByDescending(j => GetSurprise(i, j)).ToArray();
                text.Append(string.Create(CultureInfo.InvariantCulture, $"{c.Name},{c.Faction},{c.Tier},{c.Rank},{(c.Shots > 0 ? 1 : 0)},{(c.Spells != null ? 1 : 0)},{c.Power},{GetMeasuredPower(i):F0},{Math.Pow(2, Change[i]) - 1:F3},{_creatures[foes[0]].Name},{_creatures[foes[^1]].Name}\n"));
            }
            string path = Path.Combine(Folders.Results, "duels.csv");
            File.WriteAllText(path, text.ToString());

            // Every pair, for whoever wants to learn from it: what each row's army is worth against each column's
            var pairs = new StringBuilder("creature," + string.Join(",", _creatures.Select(c => c.Name)) + "\n");
            for (int a = 0; a < n; a++) pairs.Append(_creatures[a].Name + "," + string.Join(",", Enumerable.Range(0, n).Select(b => _advantage[a, b].ToString("0.##", CultureInfo.InvariantCulture))) + "\n");
            File.WriteAllText(Path.Combine(Folders.Results, "duel-pairs.csv"), pairs.ToString());
            return path;
        }
    }
}
