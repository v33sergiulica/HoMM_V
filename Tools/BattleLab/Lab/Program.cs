using System;
using System.Linq;

namespace BattleLab
{
    public static class Program
    {
        private static readonly string Help = @"Battle Lab: plays the game's battles outside Unity.

  lab match <ai> <ai>    One AI against another          boards=1000 depth=2 stacks=4 seed=1 threads=8
                                 battles=any (" + Matchups.Names + @")

  lab duels                      Every creature against every other, to find its true power
                                 names=""Angel,Hydra"" depth=2 power=40000 rounds=14 seed=1 threads=8
  lab ladder                     Every frozen version against every other, then their ratings
                                 boards=1000 depth=2 threads=8
  lab speed                      Time and memory of every frozen version. Close other programs first
  lab report                     All saved results as graphs, in Results/report.html
  lab armies                     Random armies against each other, to find each creature's power among others
                                 matchups=30000 (0 fits the saved ones again) rounds=3 depth=2 seed=1 threads=8
  lab check                      Whether these powers also hold for other battles
                                 matchups=5000 depth=2 balanced=0 heroes=0 seed=1 threads=8
  lab tune                       Looks for better values of the AI's weights, for ""current+tuned""
                                 rounds=3 boards=8000 depth=3 stacks=4 seed=1 threads=8 battles=all
  lab record                     Battles for the neural net to learn from, see Net/train.py
                                 name=train battles=20000 depth=2 stacks=5 share=40 (% of boards kept) seed=1 threads=8
  lab freeze <name> [commit]    Keeps a copy of the AI   note=""what is new in it""
  lab versions                  Lists the copies

An <ai> is ""current"" (the scripts in Assets) or the name of a frozen version.
After it, +armies or +duels makes it judge creatures by that measured power, +power by the game's.
An AI may have its own depth, like current@4. After ""current"", +tuned gives it the weights that ""lab tune"" found, and +delayCost:3 sets a single one.";

        public static int Main(string[] arguments)
        {
            try
            {
                Run(arguments);
                return 0;
            }
            catch (LabException exception)
            {
                Console.Error.WriteLine(exception.Message);
                return 1;
            }
        }

        private static void Run(string[] arguments)
        {
            var options = new Options(arguments.Skip(1));
            switch (arguments.FirstOrDefault())
            {
                case "match":
                    PlayMatch(options);
                    break;
                case "duels":
                    PlayDuels(options);
                    break;
                case "ladder":
                    PlayLadder(options);
                    break;
                case "speed":
                    MeasureSpeed(options);
                    break;
                case "report":
                    Console.WriteLine($"Open {Report.Write()}");
                    break;
                case "armies":
                case "check":
                    TestArmies(options, arguments[0] == "check");
                    break;
                case "record":
                    Record(options);
                    break;
                case "tune":
                    Tune(options);
                    break;
                case "freeze":
                    Freeze(options);
                    break;
                case "versions":
                    foreach (AiVersion version in AiVersion.LoadAll()) Console.WriteLine($"{version.Name,-22} {version.Date:yyyy-MM-dd HH:mm}  {version.Source,-13} {version.Note}");
                    break;
                default:
                    Console.WriteLine(Help);
                    break;
            }
        }

        private static void Freeze(Options options)
        {
            if (options.Words.Count < 1 || options.Words.Count > 2) throw new LabException("Name the version, like: lab freeze smarter-waits");
            string note = options.Get("note", "");
            options.RejectUnknown();
            AiVersion.Freeze(options.Words[0], options.Words.ElementAtOrDefault(1), note);
            Console.WriteLine($"Kept as {options.Words[0]}.");
        }

        private static void PlayDuels(Options options)
        {
            string names = options.Get("names", "");
            int depth = options.Get("depth", 2), power = options.Get("power", 40000), rounds = options.Get("rounds", 14), seed = options.Get("seed", 1), threads = options.Get("threads", Parallelism.UsualThreads);
            options.RejectUnknown();
            Creature[] creatures = names == "" ? Creature.All : names.Split(',').Select(name => Creature.Find(name.Trim())).ToArray();
            DuelTable table = DuelTable.Play(creatures, Players.Load(Players.Current, depth), power, rounds, seed, threads);
            table.Print();
            if (names == "") Console.WriteLine($"Saved to {table.Save()}");
        }

        private static void PlayLadder(Options options)
        {
            int depth = options.Get("depth", 2), boards = options.Get("boards", 1000), threads = options.Get("threads", Parallelism.UsualThreads);
            options.RejectUnknown();
            var versions = AiVersion.LoadAll();
            History history = History.Load();
            history.PlayMissing(versions, depth, boards, threads);
            foreach (var rating in history.GetRatings(versions)) Console.WriteLine($"  {rating.Key,-22} {rating.Value:F0}");
        }

        private static void MeasureSpeed(Options options)
        {
            options.RejectUnknown();
            History history = History.Load();
            history.MeasureSpeeds(AiVersion.LoadAll());
            foreach (SpeedResult s in history.Speeds) Console.WriteLine($"  {s.Name,-22} depth 3 {s.MsAtDepth3,6:F1} ms   depth 4 {s.MsAtDepth4,6:F1} ms   slowest {s.SlowestMs,6:F0} ms   {s.Kilobytes,6:F0} KB");
        }

        private static void TestArmies(Options options, bool isCheck)
        {
            int matchups = options.Get("matchups", isCheck ? 5000 : 30000), depth = options.Get("depth", 2), seed = options.Get("seed", 1), threads = options.Get("threads", Parallelism.UsualThreads);
            int rounds = isCheck ? 0 : options.Get("rounds", 3);
            bool isBalanced = isCheck && options.Get("balanced", 0) != 0, hasHeroes = isCheck && options.Get("heroes", 0) != 0;
            options.RejectUnknown();
            if (isCheck) ArmyTest.Check(matchups, depth, isBalanced, hasHeroes, seed, threads);
            else ArmyTest.Run(matchups, rounds, depth, seed, threads);
        }

        private static void Record(Options options)
        {
            string name = options.Get("name", "train");
            int battles = options.Get("battles", 20000), depth = options.Get("depth", 2), stacks = options.Get("stacks", 5), share = options.Get("share", 40), seed = options.Get("seed", 1), threads = options.Get("threads", Parallelism.UsualThreads);
            options.RejectUnknown();
            Recording.Run(name, battles, depth, stacks, share / 100.0, seed, threads);
        }

        private static void Tune(Options options)
        {
            int rounds = options.Get("rounds", 3), boards = options.Get("boards", 8000), depth = options.Get("depth", 3), stacks = options.Get("stacks", 4), seed = options.Get("seed", 1), threads = options.Get("threads", Parallelism.UsualThreads);
            string kind = options.Get("battles", "all");
            options.RejectUnknown();
            Tuning.Run(rounds, boards, depth, stacks, seed, threads, kind);
        }

        private static void PlayMatch(Options options)
        {
            if (options.Words.Count != 2) throw new LabException("Name two AIs, like: lab match current dark-magic");
            int depth = options.Get("depth", 2), boards = options.Get("boards", 1000), stacks = options.Get("stacks", 4), seed = options.Get("seed", 1), threads = options.Get("threads", Parallelism.UsualThreads);
            string kind = options.Get("battles", "any");
            options.RejectUnknown();
            MatchResult result = MatchResult.Play(Players.Load(options.Words[0], depth), Players.Load(options.Words[1], depth), depth, boards, stacks, seed, threads, kind);
            result.Log(seed);
            Console.WriteLine($"{result.First} won {result.Score:P1} (+-{result.Margin:P1}) of {result.Battles} battles against {result.Second} in \"{kind}\" at depth {depth}, in {result.Seconds:F0} s");
            Console.WriteLine($"  {result.Turns:F0} turns per battle, {result.Draws} draws of which {result.Endless} without an end, held back in {result.HeldBackFirst:P1} / {result.HeldBackSecond:P1} of turns, {result.MsFirst:F1} / {result.MsSecond:F1} ms per turn, illegal moves {result.IllegalFirst} / {result.IllegalSecond}");
        }
    }
}
