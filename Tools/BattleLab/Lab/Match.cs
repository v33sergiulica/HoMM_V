using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;

namespace BattleLab
{
    /// <summary>
    /// One AI against another in mirror matches. Each board is played twice with sides swapped, so luck of the draw cancels out.
    /// </summary>
    public sealed class MatchResult
    {
        public string First { get; set; }
        public string Second { get; set; }
        public int Depth { get; set; }
        public int Battles { get; set; }
        public int Draws { get; set; }   // Endless ones included
        public int Endless { get; set; }
        public int IllegalFirst { get; set; }
        public int IllegalSecond { get; set; }
        public double Score { get; set; }  // Share of battles that the first one won, a draw counting half
        public double Margin { get; set; } // The true share is within this distance of Score 95% of the time
        public double HeldBackFirst { get; set; }  // Share of its stacks' turns spent waiting or defending
        public double HeldBackSecond { get; set; }
        public double MsFirst { get; set; }  // Thinking time per turn, with other battles running at the same time
        public double MsSecond { get; set; }
        public double Turns { get; set; }
        public double Seconds { get; set; }

        /// <summary>
        /// Adds a line to Results/matches.csv, the diary of all single matches.
        /// </summary>
        public void Log(int seed)
        {
            string path = Path.Combine(Folders.Results, "matches.csv");
            Directory.CreateDirectory(Folders.Results);
            if (!File.Exists(path)) File.WriteAllText(path, "date,first,second,depth,seed,battles,first_won,margin,draws\n");
            File.AppendAllText(path, string.Create(CultureInfo.InvariantCulture, $"{DateTime.Now:yyyy-MM-dd HH:mm},{First},{Second},{Depth},{seed},{Battles},{Score:F4},{Margin:F4},{Draws}\n"));
        }

        public static MatchResult Play(IBattleAi first, IBattleAi second, int depth, int boards, int stacks, int seed, int threads, string kind = "any")
        {
            var scores = new double[boards];
            int draws = 0, endless = 0, illegalFirst = 0, illegalSecond = 0;
            long turns = 0, choicesFirst = 0, choicesSecond = 0, heldFirst = 0, heldSecond = 0, ticksFirst = 0, ticksSecond = 0;
            var clock = Stopwatch.StartNew();
            Parallelism.Run(boards, threads, i =>
            {
                int boardSeed = unchecked(seed * 1000003 + i);
                for (int side = 1; side <= 2; side++)
                {
                    bool isFirst = side == 1;
                    BattleResult result = Referee.Play(Matchups.CreateBoard(kind, boardSeed, stacks), isFirst ? first : second, isFirst ? second : first, boardSeed + 1);
                    scores[i] += result.winner == 0 ? 0.25 : result.winner == side ? 0.5 : 0.0;
                    if (result.winner == 0) Interlocked.Increment(ref draws);
                    if (result.isEndless) Interlocked.Increment(ref endless);
                    Interlocked.Add(ref turns, result.turns);
                    Interlocked.Add(ref choicesFirst, isFirst ? result.choices1 : result.choices2);
                    Interlocked.Add(ref choicesSecond, isFirst ? result.choices2 : result.choices1);
                    Interlocked.Add(ref ticksFirst, isFirst ? result.ticks1 : result.ticks2);
                    Interlocked.Add(ref ticksSecond, isFirst ? result.ticks2 : result.ticks1);
                    Interlocked.Add(ref heldFirst, isFirst ? result.heldBack1 : result.heldBack2);
                    Interlocked.Add(ref heldSecond, isFirst ? result.heldBack2 : result.heldBack1);
                    Interlocked.Add(ref illegalFirst, isFirst ? result.illegalMoves1 : result.illegalMoves2);
                    Interlocked.Add(ref illegalSecond, isFirst ? result.illegalMoves2 : result.illegalMoves1);
                }
            });

            double score = scores.Average();
            double variance = boards > 1 ? scores.Sum(s => (s - score) * (s - score)) / (boards - 1) : 0.25;
            return new MatchResult
            {
                First = first.Name,
                Second = second.Name,
                Depth = depth,
                Battles = boards * 2,
                Draws = draws,
                Endless = endless,
                IllegalFirst = illegalFirst,
                IllegalSecond = illegalSecond,
                Score = score,
                Margin = 1.96 * Math.Sqrt(variance / boards),
                MsFirst = ticksFirst * 1000.0 / Stopwatch.Frequency / Math.Max(1, choicesFirst),
                MsSecond = ticksSecond * 1000.0 / Stopwatch.Frequency / Math.Max(1, choicesSecond),
                HeldBackFirst = (double)heldFirst / Math.Max(1, choicesFirst),
                HeldBackSecond = (double)heldSecond / Math.Max(1, choicesSecond),
                Turns = turns / (2.0 * boards),
                Seconds = clock.Elapsed.TotalSeconds
            };
        }
    }
}
