using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using HommClone.AI;

namespace BattleLab
{
    /// <summary>
    /// Time and memory that one search of an AI version takes.
    /// </summary>
    public sealed class SpeedResult
    {
        public string Name { get; set; }
        public double MsAtDepth3 { get; set; }
        public double MsAtDepth4 { get; set; }
        public double SlowestMs { get; set; }  // At depth 4
        public double Kilobytes { get; set; }  // Allocated by an average search at depth 4

        private const int Positions = 60;

        public static SpeedResult Measure(string name)
        {
            // Middles of battles, always the same ones
            var boards = new List<(VirtualBattleState board, int id)>();
            var recorder = new Recorder(Players.Load(Players.Current, 1));
            for (int seed = 0; boards.Count < Positions; seed++)
            {
                recorder.Positions.Clear();
                Referee.Play(BoardFactory.CreateMirrorMatch(1000 + seed, 5), recorder, recorder, seed);
                if (recorder.Positions.Count > 12) boards.Add(recorder.Positions[12]);
            }

            IBattleAi shallow = Players.Load(name, 3), deep = Players.Load(name, 4);
            foreach (var (board, id) in boards) shallow.Choose(board.Clone(), id, 0); // Warm-up, so that the code is compiled
            foreach (var (board, id) in boards.Take(20)) deep.Choose(board.Clone(), id, 0);

            var result = new SpeedResult { Name = name };
            var clock = new Stopwatch();
            foreach (var (board, id) in boards)
            {
                VirtualBattleState copy = board.Clone();
                clock.Restart();
                shallow.Choose(copy, id, 0);
                result.MsAtDepth3 += clock.Elapsed.TotalMilliseconds / Positions;

                copy = board.Clone();
                long before = GC.GetAllocatedBytesForCurrentThread();
                clock.Restart();
                deep.Choose(copy, id, 0);
                double ms = clock.Elapsed.TotalMilliseconds;
                result.Kilobytes += (GC.GetAllocatedBytesForCurrentThread() - before) / 1024.0 / Positions;
                result.MsAtDepth4 += ms / Positions;
                result.SlowestMs = Math.Max(result.SlowestMs, ms);
            }
            return result;
        }

        private sealed class Recorder : IBattleAi
        {
            private readonly IBattleAi _player;
            public readonly List<(VirtualBattleState, int)> Positions = new List<(VirtualBattleState, int)>();

            public Recorder(IBattleAi player) => _player = player;
            public string Name => _player.Name;

            public MinimaxAction Choose(VirtualBattleState board, int activeId, int passiveTurns)
            {
                Positions.Add((board.Clone(), activeId));
                return _player.Choose(board, activeId, passiveTurns);
            }
        }
    }

    /// <summary>
    /// Results of all frozen versions, in Results/history.json.
    /// </summary>
    public sealed class History
    {
        public List<MatchResult> Matches { get; set; } = new List<MatchResult>();
        public List<SpeedResult> Speeds { get; set; } = new List<SpeedResult>();

        private static string HistoryFile => Path.Combine(Folders.Results, "history.json");

        public static History Load() => File.Exists(HistoryFile) ? JsonSerializer.Deserialize<History>(File.ReadAllText(HistoryFile)) : new History();

        public void Save()
        {
            Directory.CreateDirectory(Folders.Results);
            File.WriteAllText(HistoryFile, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }

        /// <summary>
        /// Plays every pair of versions that has not met yet. Saved after each match, so that it can be stopped at any time.
        /// </summary>
        public void PlayMissing(List<AiVersion> versions, int depth, int boards, int threads)
        {
            for (int second = 1; second < versions.Count; second++)
            {
                for (int first = 0; first < second; first++)
                {
                    string a = versions[second].Name, b = versions[first].Name;
                    if (Matches.Any(m => m.Depth == depth && (m.First == a && m.Second == b || m.First == b && m.Second == a))) continue;
                    MatchResult result = MatchResult.Play(Players.Load(a, depth), Players.Load(b, depth), depth, boards, 4, 1, threads);
                    Matches.Add(result);
                    Save();
                    Console.WriteLine($"{a} won {result.Score:P1} (+-{result.Margin:P1}) against {b}, illegal moves {result.IllegalFirst} / {result.IllegalSecond}, {result.Seconds:F0} s");
                }
            }
        }

        public void MeasureSpeeds(List<AiVersion> versions)
        {
            Speeds = versions.Select(v => SpeedResult.Measure(v.Name)).ToList(); // All anew, as they only compare on the same computer
            Save();
        }

        /// <summary>
        /// Chess ratings: 400 points more mean winning 10 times as often as losing. The oldest version has 1000.
        /// </summary>
        public Dictionary<string, double> GetRatings(List<AiVersion> versions)
        {
            Dictionary<string, double> ratings = versions.ToDictionary(v => v.Name, v => 1000.0);
            List<MatchResult> known = Matches.Where(m => ratings.ContainsKey(m.First) && ratings.ContainsKey(m.Second)).ToList();
            for (int pass = 0; pass < 5000; pass++)
            {
                foreach (AiVersion version in versions)
                {
                    double error = 0, slope = 1e-9;
                    foreach (MatchResult match in known.Where(m => m.First == version.Name || m.Second == version.Name))
                    {
                        bool isFirst = match.First == version.Name;
                        double expected = 1 / (1 + Math.Pow(10, (ratings[isFirst ? match.Second : match.First] - ratings[version.Name]) / 400));
                        error += (isFirst ? match.Score : 1 - match.Score) - expected;
                        slope += expected * (1 - expected) * Math.Log(10) / 400;
                    }
                    ratings[version.Name] += Math.Clamp(error / slope, -50, 50);
                }
            }
            double shift = versions.Count > 0 ? 1000 - ratings[versions[0].Name] : 0;
            return ratings.ToDictionary(r => r.Key, r => r.Value + shift);
        }
    }
}
