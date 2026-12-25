using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace BattleLab
{
    /// <summary>
    /// Finds the power of each creature that explains the results of army battles best. An army is worth the sum of its creatures,
    /// and its chance to win follows from the ratio to the enemy's worth (logistic regression).
    /// </summary>
    public sealed class PowerFit
    {
        private const double Caution = 2e-6; // Pull towards the starting value, so that creatures with few battles stay sensible

        public double[] Power;
        public double Steepness; // How surely a somewhat stronger army wins

        /// <param name="start">First guess, which also sets the scale: the average change from it is none.</param>
        public static PowerFit Fit(ArmyBattle[] battles, double[] start)
        {
            int n = start.Length;
            double[] logs = start.Select(p => Math.Log(p)).ToArray(), origin = (double[])logs.Clone();
            var power = new double[n];
            double steepness = Math.Log(3);

            // Adam: gradient descent with a step size of its own for each value
            var gradient = new double[n + 1];
            var mean = new double[n + 1];
            var square = new double[n + 1];
            const int steps = 600;
            for (int step = 1; step <= steps; step++)
            {
                for (int i = 0; i < n; i++)
                {
                    power[i] = Math.Exp(logs[i]);
                    gradient[i] = 2 * Caution * (logs[i] - origin[i]);
                }
                gradient[n] = 0;
                double k = Math.Exp(steepness);
                foreach (ArmyBattle battle in battles)
                {
                    double a = battle.First.GetPower(power), b = battle.Second.GetPower(power), ratio = Math.Log(a / b);
                    double error = (GetChance(k * ratio) - battle.Score) / battles.Length;
                    gradient[n] += error * k * ratio;
                    AddGradient(battle.First, power, error * k / a, gradient);
                    AddGradient(battle.Second, power, -error * k / b, gradient);
                }
                double rate = 0.03 * Math.Min(1, 2.0 * (steps - step + 1) / steps);
                for (int i = 0; i <= n; i++)
                {
                    mean[i] = 0.9 * mean[i] + 0.1 * gradient[i];
                    square[i] = 0.99 * square[i] + 0.01 * gradient[i] * gradient[i];
                    double move = rate * mean[i] / (1 - Math.Pow(0.9, step)) / (Math.Sqrt(square[i] / (1 - Math.Pow(0.99, step))) + 1e-12);
                    if (i < n) logs[i] -= move;
                    else steepness -= move;
                }
            }
            double shift = Enumerable.Range(0, n).Average(i => logs[i] - origin[i]);
            return new PowerFit { Power = logs.Select(l => Math.Exp(l - shift)).ToArray(), Steepness = Math.Exp(steepness) };
        }

        private static void AddGradient(Army army, double[] power, double factor, double[] gradient)
        {
            for (int i = 0; i < army.Kinds.Length; i++) gradient[army.Kinds[i]] += factor * army.Counts[i] * power[army.Kinds[i]];
        }

        private static double GetChance(double x) => 1 / (1 + Math.Exp(-x));

        /// <summary>
        /// Best steepness for given powers, so that each set of powers is judged at its best.
        /// </summary>
        public static PowerFit ForPower(double[] power, ArmyBattle[] battles)
        {
            double low = 0.01, high = 40;
            for (int i = 0; i < 40; i++) // The slope of the error grows with the steepness, so halving finds where it is 0
            {
                double middle = (low + high) / 2, slope = 0;
                foreach (ArmyBattle battle in battles)
                {
                    double ratio = Math.Log(battle.First.GetPower(power) / battle.Second.GetPower(power));
                    slope += (GetChance(middle * ratio) - battle.Score) * ratio;
                }
                if (slope > 0) high = middle;
                else low = middle;
            }
            return new PowerFit { Power = power, Steepness = low };
        }

        /// <summary>
        /// Share of battles of which it names the winner.
        /// </summary>
        public double GetAccuracy(ArmyBattle[] battles) => battles.Average(b => b.First.GetPower(Power) > b.Second.GetPower(Power) ? b.Score : 1 - b.Score);

        /// <summary>
        /// Average surprise at the results in bits: 1 is guessing, 0 would be knowing them all.
        /// </summary>
        public double GetSurprise(ArmyBattle[] battles)
        {
            return battles.Average(b =>
            {
                double chance = Math.Clamp(GetChance(Steepness * Math.Log(b.First.GetPower(Power) / b.Second.GetPower(Power))), 1e-9, 1 - 1e-9);
                return -(b.Score * Math.Log2(chance) + (1 - b.Score) * Math.Log2(1 - chance));
            });
        }
    }

    /// <summary>
    /// The army test: battles, fits, better matched battles, and an exam on battles that no fit has seen.
    /// </summary>
    public static class ArmyTest
    {
        private const double Unevenness = 0.15; // Close battles teach the most

        private static string ResultFile => Path.Combine(Folders.Results, "armies.csv");
        private static string ExamFile => Path.Combine(Folders.Results, "army-exam.csv");
        private static string GetBattleFile(string part) => Path.Combine(Folders.Results, $"army-battles-{part}.csv");

        public static double[] CurrentPower => Creature.All.Select(c => (double)c.Power).ToArray();

        public static double[] LoadDuelPower()
        {
            List<string[]> rows = DuelTable.LoadSaved();
            return rows.Count == Creature.All.Length ? rows.Select(r => double.Parse(r[7], CultureInfo.InvariantCulture)).ToArray() : throw new LabException("Run \"lab duels\" first: the army test starts from its result.");
        }

        public static double[] LoadArmyPower()
        {
            List<string[]> rows = LoadRows(false);
            return rows.Count > 0 ? rows.Select(r => double.Parse(r[5], CultureInfo.InvariantCulture)).ToArray() : null;
        }

        /// <summary>
        /// Rows of a saved table, without its header. Empty if there is none yet.
        /// </summary>
        public static List<string[]> LoadRows(bool isExam)
        {
            string path = isExam ? ExamFile : ResultFile;
            return File.Exists(path) ? File.ReadAllLines(path).Skip(1).Select(l => l.Split(',')).ToList() : new List<string[]>();
        }

        /// <param name="matchups">In each round. 0 fits the saved battles again.</param>
        public static void Run(int matchups, int rounds, int depth, int seed, int threads)
        {
            Directory.CreateDirectory(Folders.Results);
            IBattleAi ai = Players.Load(Players.Current, depth);
            double[] current = CurrentPower, duels = LoadDuelPower();
            ArmyBattle[] battles, exam;
            if (matchups > 0)
            {
                battles = Array.Empty<ArmyBattle>();
                double[] guess = duels;
                for (int round = 0; round < rounds; round++)
                {
                    battles = battles.Concat(ArmyBattle.Play(matchups, new[] { guess }, Unevenness, ai, seed * 100 + round, threads)).ToArray();
                    guess = PowerFit.Fit(battles, current).Power;
                }
                // Fair to all three: each is the one that matches the armies equally often
                exam = ArmyBattle.Play(Math.Max(300, matchups / 2), new[] { current, duels, guess }, Unevenness, ai, seed * 100 + 99, threads);
                ArmyBattle.Save(GetBattleFile("fit"), battles);
                ArmyBattle.Save(GetBattleFile("exam"), exam);
            }
            else
            {
                battles = ArmyBattle.Load(GetBattleFile("fit"));
                exam = ArmyBattle.Load(GetBattleFile("exam"));
            }

            PowerFit armies = PowerFit.Fit(battles, current);
            Console.WriteLine($"Exam on {exam.Length} new matchups:");
            File.WriteAllLines(ExamFile, new[]
            {
                "power,winners_named,surprise_bits",
                Judge("Power now", current, battles, exam),
                Judge("duels", duels, battles, exam),
                Judge("armies", armies.Power, battles, exam)
            });

            // Two halves of the battles do not know of each other: how far they disagree shows how much is chance
            double[] odd = PowerFit.Fit(battles.Where((_, i) => i % 2 == 1).ToArray(), current).Power, even = PowerFit.Fit(battles.Where((_, i) => i % 2 == 0).ToArray(), current).Power;
            double error = Math.Sqrt(odd.Select((p, i) => Math.Pow(Math.Log(p / even[i]), 2)).Average()) / 2;
            Console.WriteLine($"Usual error of a creature's new power: {error:P1}");
            Save(armies.Power, duels, odd, even, battles);
            Print(armies.Power, duels);
        }

        /// <summary>
        /// Whether the saved powers also hold for other battles.
        /// </summary>
        public static void Check(int matchups, int depth, bool isBalanced, bool hasHeroes, int seed, int threads)
        {
            double[] current = CurrentPower, duels = LoadDuelPower(), armies = LoadArmyPower() ?? throw new LabException("Run \"lab armies\" first.");
            ArmyBattle[] exam = ArmyBattle.Play(matchups, new[] { current, duels, armies }, Unevenness, Players.Load(Players.Current, depth), seed * 100 + 98, threads, isBalanced, hasHeroes);
            Judge("Power now", current, exam, exam);
            Judge("duels", duels, exam, exam);
            Judge("armies", armies, exam, exam);
        }

        private static string Judge(string name, double[] power, ArmyBattle[] battles, ArmyBattle[] exam)
        {
            PowerFit fit = PowerFit.ForPower(power, battles);
            Console.WriteLine($"  {name,-10} names the winner {fit.GetAccuracy(exam):P1}, surprise {fit.GetSurprise(exam):F3} bits, steepness {fit.Steepness:F1}");
            return string.Create(CultureInfo.InvariantCulture, $"{name},{fit.GetAccuracy(exam):F4},{fit.GetSurprise(exam):F4}");
        }

        private static void Print(double[] armies, double[] duels)
        {
            int[] order = Enumerable.Range(0, armies.Length).OrderByDescending(i => armies[i] / Creature.All[i].Power).ToArray();
            foreach (int i in order.Take(15).Concat(order.TakeLast(15)))
            {
                Creature c = Creature.All[i];
                Console.WriteLine($"  {c.Name,-22} {c.Power,6} -> {armies[i],6:F0}  ({armies[i] / c.Power - 1:+0%;-0%}, duels {duels[i] / c.Power - 1:+0%;-0%})");
            }
        }

        private static void Save(double[] armies, double[] duels, double[] odd, double[] even, ArmyBattle[] battles)
        {
            int[] seen = new int[armies.Length];
            foreach (int kind in battles.SelectMany(b => b.First.Kinds.Concat(b.Second.Kinds))) seen[kind]++;
            var lines = new List<string> { "creature,faction,tier,power,duel_power,army_power,change,half_difference,matchups" };
            for (int i = 0; i < armies.Length; i++)
            {
                Creature c = Creature.All[i];
                lines.Add(string.Create(CultureInfo.InvariantCulture, $"{c.Name},{c.Faction},{c.Tier},{c.Power},{duels[i]:F0},{armies[i]:F0},{armies[i] / c.Power - 1:F3},{odd[i] / even[i] - 1:F3},{seen[i]}"));
            }
            File.WriteAllLines(ResultFile, lines);
        }
    }
}
