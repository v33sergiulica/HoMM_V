using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using HommClone.AI;

namespace BattleLab
{
    /// <summary>
    /// Saves what the neural net would see in battles of the AI against itself, together with who won, for Net/train.py.
    /// </summary>
    public static class Recording
    {
        private const double CarelessShare = 0.1; // Now and then a quick choice, so that the net also sees boards a careful AI avoids

        /// <summary>
        /// Notes the board of every decision before the player makes it.
        /// </summary>
        private sealed class Recorder : IBattleAi
        {
            private readonly CurrentAi _careful, _careless;
            private readonly Random _random;
            private readonly double _share;
            public readonly List<float> Positions = new List<float>();
            public readonly List<float> Stacks = new List<float>();
            public int Count;

            public Recorder(int depth, double share, Random random)
            {
                _careful = new CurrentAi(depth, 1e5f, null, new[] { (typeof(MinimaxSettings).GetField(nameof(MinimaxSettings.playoutDepth)), 1f) }); // Quick playouts: many battles teach more than perfect ones
                _careless = new CurrentAi(1, 1e5f, null, null);
                _random = random;
                _share = share;
            }

            public string Name => "recorder";

            public MinimaxAction Choose(VirtualBattleState board, int activeId, int passiveTurns)
            {
                if (_random.NextDouble() < _share) Note(board);
                return (_random.NextDouble() < CarelessShare ? _careless : _careful).Choose(board, activeId, passiveTurns);
            }

            private void Note(VirtualBattleState board)
            {
                Count++;
                var inputs = new float[BattleNet.StackInputs];
                var counts = new float[3];
                var power = new float[3];
                for (int player = 1; player <= 2; player++)
                {
                    foreach (VirtualStackState stack in board.stacks.Where(s => !s.IsDead && s.homePlayer == player))
                    {
                        counts[player]++;
                        power[player] += stack.Power;
                        board.DescribeStack(stack, inputs, 0);
                        Stacks.AddRange(inputs);
                    }
                }
                var heroes = new float[2 * BattleNet.HeroInputs];
                board.DescribeHero(1, heroes, 0);
                board.DescribeHero(2, heroes, BattleNet.HeroInputs);
                Positions.Add(counts[1]);
                Positions.Add(counts[2]);
                Positions.Add((float)Math.Log(Math.Max(1f, power[1]) / Math.Max(1f, power[2])));
                Positions.AddRange(heroes);
            }
        }

        /// <param name="share">Share of the boards that are kept. Those of one battle are much alike.</param>
        public static void Run(string name, int battles, int depth, int stacks, double share, int seed, int threads)
        {
            string folder = Path.Combine(Folders.Lab, "Net", "Data");
            Directory.CreateDirectory(folder);
            var clock = Stopwatch.StartNew();
            long positions = 0;
            using var positionFile = new BinaryWriter(File.Create(Path.Combine(folder, name + "-positions.bin")));
            using var stackFile = new BinaryWriter(File.Create(Path.Combine(folder, name + "-stacks.bin")));
            var gate = new object();
            Parallelism.Run(battles, threads, i =>
            {
                int boardSeed = unchecked(seed * 1000003 + i);
                var recorder = new Recorder(depth, share, new Random(boardSeed ^ 0x3EC0));
                IBattleAi player = Players.Revalue(recorder);
                VirtualBattleState board = Matchups.CreateBoard(i % 5 < 2 ? "factions" : i % 5 == 2 ? "any" : "all", boardSeed, stacks + i / 5 % 3 - 1);
                BattleResult result = Referee.Play(board, player, player, boardSeed + 1);
                if (result.isEndless) return;

                float score = result.winner == 1 ? 1f : result.winner == 2 ? 0f : 0.5f;
                int width = recorder.Count == 0 ? 0 : recorder.Positions.Count / recorder.Count;
                lock (gate)
                {
                    positions += recorder.Count;
                    for (int p = 0; p < recorder.Count; p++)
                    {
                        positionFile.Write((float)i);
                        positionFile.Write(score);
                        for (int k = 0; k < width; k++) positionFile.Write(recorder.Positions[p * width + k]);
                    }
                    foreach (float value in recorder.Stacks) stackFile.Write(BitConverter.HalfToUInt16Bits((Half)value));
                }
            });
            Console.WriteLine($"{positions} boards of {battles} battles in {clock.Elapsed.TotalSeconds:F0} s, saved to {folder}");
        }
    }
}
