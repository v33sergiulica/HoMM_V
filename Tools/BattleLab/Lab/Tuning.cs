using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using HommClone.AI;

namespace BattleLab
{
    /// <summary>
    /// The numbers in MinimaxSettings that shape the AI's judgement. An array of values has the order of Names.
    /// </summary>
    public static class Weights
    {
        public static readonly string[] Names =
        {
            nameof(MinimaxSettings.weightKillShot), nameof(MinimaxSettings.weightShots), nameof(MinimaxSettings.weightTempo), nameof(MinimaxSettings.manaReserveValue),
            nameof(MinimaxSettings.attackTieBreaker), nameof(MinimaxSettings.defendPenalty), nameof(MinimaxSettings.waitPenalty), nameof(MinimaxSettings.waitBeforeAdvancePenalty),
            nameof(MinimaxSettings.repositionPenalty), nameof(MinimaxSettings.sacrificePenalty), nameof(MinimaxSettings.advancePerTile), nameof(MinimaxSettings.threatenedTilePenalty),
            nameof(MinimaxSettings.refuseToAdvancePenalty), nameof(MinimaxSettings.delayCost), nameof(MinimaxSettings.impatiencePerPassiveTurn)
        };

        private static readonly FieldInfo[] Fields = Names.Select(name => typeof(MinimaxSettings).GetField(name)).ToArray();
        private static string TunedFile => Path.Combine(Folders.Results, "tuned-weights.json");

        /// <summary>
        /// The values in the game's scripts.
        /// </summary>
        public static double[] GetCurrent()
        {
            var settings = new MinimaxSettings();
            return Fields.Select(f => (double)(float)f.GetValue(settings)).ToArray();
        }

        public static void Apply(double[] values, MinimaxSettings settings)
        {
            for (int i = 0; i < Fields.Length; i++) Fields[i].SetValue(settings, (float)values[i]);
        }

        public static double[] LoadTuned()
        {
            if (!File.Exists(TunedFile)) throw new LabException("Run \"lab tune\" first.");
            var saved = JsonSerializer.Deserialize<Dictionary<string, double>>(File.ReadAllText(TunedFile));
            double[] current = GetCurrent();
            return Names.Select((name, i) => saved.TryGetValue(name, out double value) ? value : current[i]).ToArray();
        }

        public static void SaveTuned(double[] values)
        {
            var rounded = Names.Select((name, i) => (name, value: Round(values[i]))).ToDictionary(v => v.name, v => v.value);
            File.WriteAllText(TunedFile, JsonSerializer.Serialize(rounded, new JsonSerializerOptions { WriteIndented = true }));
        }

        // Two digits: battles cannot tell values apart that are closer than that
        private static double Round(double value) => double.Parse(value.ToString("G2", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Looks for better weights. Two AIs that each have every weight at random lower, the same or higher fight mirror matches, so
    /// that each battle says something about all weights at once. A curve through the results shows where each weight is best, and
    /// the next round starts from there.
    /// </summary>
    public static class Tuning
    {
        private static readonly double[] Ranges = { 2.5, 2.5, 1.6 }; // Lower is the value divided by this, higher multiplied. The last one repeats

        public static void Run(int rounds, int boards, int depth, int stacks, int seed, int threads, string kind)
        {
            double[] center = Weights.GetCurrent();
            var log = new List<string> { "round,weight,value,range,gain_lower,gain_higher,error_lower,error_higher,next_value" };
            for (int round = 0; round < rounds; round++)
            {
                double range = Ranges[Math.Min(round, Ranges.Length - 1)];
                var clock = Stopwatch.StartNew();
                Curve[] curves = Measure(center, range, boards, depth, stacks, unchecked(seed * 7919 + round), threads, kind);
                Console.WriteLine($"Round {round + 1}: {boards * 2} battles at depth {depth} in {clock.Elapsed.TotalSeconds:F0} s. Change in battles won if a weight is {range} times lower / higher:");
                for (int w = 0; w < center.Length; w++)
                {
                    double next = center[w] * Math.Pow(range, curves[w].FindBest());
                    Console.WriteLine($"  {Weights.Names[w],-26} {center[w],7:G3}   {curves[w].Gain(-1),6:+0.0%;-0.0%} / {curves[w].Gain(1),6:+0.0%;-0.0%}  (+-{1.96 * curves[w].Error(1):P1})   -> {next:G3}");
                    log.Add(string.Create(CultureInfo.InvariantCulture, $"{round + 1},{Weights.Names[w]},{center[w]:G4},{range},{curves[w].Gain(-1):F4},{curves[w].Gain(1):F4},{curves[w].Error(-1):F4},{curves[w].Error(1):F4},{next:G4}"));
                    center[w] = next;
                }
                Weights.SaveTuned(center);
                File.WriteAllLines(Path.Combine(Folders.Results, "tuning.csv"), log);
            }
        }

        /// <summary>
        /// How the share of won battles changes with one weight: slope * step + bend * step², where a step of 1 is one range up.
        /// </summary>
        private readonly struct Curve
        {
            private readonly double _slope, _bend, _slopeVariance, _bendVariance, _covariance;

            public Curve(double slope, double bend, double slopeVariance, double bendVariance, double covariance)
            {
                _slope = slope;
                _bend = bend;
                _slopeVariance = slopeVariance;
                _bendVariance = bendVariance;
                _covariance = covariance;
            }

            public double Gain(double step) => _slope * step + _bend * step * step;

            public double Error(double step) => Math.Abs(step) * Math.Sqrt(Math.Max(0, _slopeVariance + 2 * step * _covariance + step * step * _bendVariance));

            /// <summary>
            /// The step with the best gain that is still left if luck helped it a little. 0 if there is no such gain.
            /// </summary>
            public double FindBest()
            {
                double best = 0, bestGain = 0;
                for (int i = -20; i <= 20; i++)
                {
                    double gain = Gain(i / 20.0) - Error(i / 20.0);
                    if (gain > bestGain) (best, bestGain) = (i / 20.0, gain);
                }
                return best;
            }
        }

        private static Curve[] Measure(double[] center, double range, int boards, int depth, int stacks, int seed, int threads, string kind)
        {
            int count = center.Length;
            var rows = new double[boards][];
            var scores = new double[boards];
            Parallelism.Run(boards, threads, i =>
            {
                int boardSeed = unchecked(seed * 1000003 + i);
                var random = new Random(boardSeed ^ 0x5EED);
                int[] firstSteps = center.Select(_ => random.Next(-1, 2)).ToArray(), secondSteps = center.Select(_ => random.Next(-1, 2)).ToArray();
                IBattleAi first = CreateAi(center, range, firstSteps, depth), second = CreateAi(center, range, secondSteps, depth);
                for (int side = 1; side <= 2; side++)
                {
                    int winner = Referee.Play(Matchups.CreateBoard(kind, boardSeed, stacks), side == 1 ? first : second, side == 1 ? second : first, boardSeed + 1).winner;
                    scores[i] += (winner == 0 ? 0.25 : winner == side ? 0.5 : 0.0) - 0.25;
                }
                rows[i] = firstSteps.Select((s, w) => (double)(s - secondSteps[w])).Concat(firstSteps.Select((s, w) => (double)(s * s - secondSteps[w] * secondSteps[w]))).ToArray();
            });

            // Least squares
            int size = 2 * count;
            var matrix = new double[size, size];
            var right = new double[size];
            for (int i = 0; i < boards; i++)
            {
                for (int a = 0; a < size; a++)
                {
                    if (rows[i][a] == 0) continue;
                    right[a] += rows[i][a] * scores[i];
                    for (int b = 0; b < size; b++) matrix[a, b] += rows[i][a] * rows[i][b];
                }
            }
            double[,] inverse = Invert(matrix);
            double[] solution = Enumerable.Range(0, size).Select(a => Enumerable.Range(0, size).Sum(b => inverse[a, b] * right[b])).ToArray();
            double noise = Enumerable.Range(0, boards).Sum(i => Math.Pow(scores[i] - Enumerable.Range(0, size).Sum(a => rows[i][a] * solution[a]), 2)) / (boards - size);
            return Enumerable.Range(0, count).Select(w => new Curve(solution[w], solution[count + w], noise * inverse[w, w], noise * inverse[count + w, count + w], noise * inverse[w, count + w])).ToArray();
        }

        private static IBattleAi CreateAi(double[] center, double range, int[] steps, int depth)
        {
            return Players.LoadCurrent(depth, 1e5f, center.Select((value, w) => value * Math.Pow(range, steps[w])).ToArray());
        }

        private static double[,] Invert(double[,] source)
        {
            int size = source.GetLength(0);
            var left = (double[,])source.Clone();
            var inverse = new double[size, size];
            for (int i = 0; i < size; i++) inverse[i, i] = 1;
            for (int column = 0; column < size; column++)
            {
                int pivot = column;
                for (int row = column + 1; row < size; row++) if (Math.Abs(left[row, column]) > Math.Abs(left[pivot, column])) pivot = row;
                if (Math.Abs(left[pivot, column]) < 1e-9) throw new LabException("Too few battles to tell the weights apart. Use more boards.");
                for (int k = 0; k < size; k++)
                {
                    (left[column, k], left[pivot, k]) = (left[pivot, k], left[column, k]);
                    (inverse[column, k], inverse[pivot, k]) = (inverse[pivot, k], inverse[column, k]);
                }
                double scale = left[column, column];
                for (int k = 0; k < size; k++)
                {
                    left[column, k] /= scale;
                    inverse[column, k] /= scale;
                }
                for (int row = 0; row < size; row++)
                {
                    double factor = left[row, column];
                    if (row == column || factor == 0) continue;
                    for (int k = 0; k < size; k++)
                    {
                        left[row, k] -= factor * left[column, k];
                        inverse[row, k] -= factor * inverse[column, k];
                    }
                }
            }
            return inverse;
        }
    }
}
