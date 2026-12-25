using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;

namespace BattleLab
{
    /// <summary>
    /// A mistake in what the user asked for, shown without a stack trace.
    /// </summary>
    public sealed class LabException : Exception
    {
        public LabException(string message) : base(message) { }
    }

    public static class Folders
    {
        public static readonly string Lab = FindLab();
        public static readonly string Project = Path.GetFullPath(Path.Combine(Lab, "..", ".."));
        public static readonly string Assets = Path.Combine(Project, "Assets");
        public static readonly string Versions = Path.Combine(Lab, "Versions");
        public static readonly string Results = Path.Combine(Lab, "Results");

        private static string FindLab()
        {
            for (DirectoryInfo folder = new DirectoryInfo(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
            {
                if (File.Exists(Path.Combine(folder.FullName, "Rules", "BattleLab.Rules.csproj"))) return folder.FullName;
            }
            throw new LabException("Run the Battle Lab from inside the project's Tools/BattleLab folder.");
        }
    }

    /// <summary>
    /// Options of the command line, like depth=3.
    /// </summary>
    public sealed class Options
    {
        private readonly Dictionary<string, string> _values = new Dictionary<string, string>();
        private readonly HashSet<string> _used = new HashSet<string>();
        public readonly List<string> Words = new List<string>();

        public Options(IEnumerable<string> arguments)
        {
            foreach (string argument in arguments)
            {
                int split = argument.IndexOf('=');
                if (split < 0) Words.Add(argument);
                else _values[argument.Substring(0, split)] = argument.Substring(split + 1);
            }
        }

        public string Get(string key, string usual)
        {
            _used.Add(key);
            return _values.TryGetValue(key, out string value) ? value : usual;
        }

        public int Get(string key, int usual)
        {
            string text = Get(key, usual.ToString(CultureInfo.InvariantCulture));
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : throw new LabException($"{key} has to be a whole number.");
        }

        public void RejectUnknown()
        {
            string unknown = _values.Keys.FirstOrDefault(key => !_used.Contains(key));
            if (unknown != null) throw new LabException($"There is no option \"{unknown}\" here. The options are: {string.Join(", ", _used)}.");
        }
    }

    /// <summary>
    /// Runs independent pieces of work on several threads, at low priority so that the computer stays usable.
    /// </summary>
    public static class Parallelism
    {
        public static int UsualThreads => Math.Max(1, Environment.ProcessorCount * 2 / 3);

        public static void Run(int count, int threads, Action<int> work)
        {
            int next = -1, done = 0;
            Exception failure = null;
            var workers = Enumerable.Range(0, threads).Select(_ => new Thread(() =>
            {
                try
                {
                    int index;
                    while (failure == null && (index = Interlocked.Increment(ref next)) < count)
                    {
                        work(index);
                        int finished = Interlocked.Increment(ref done);
                        if (finished * 10L / count != (finished - 1) * 10L / count) Console.Error.Write($"{finished * 100L / count}% ");
                    }
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
            }, 16 * 1024 * 1024) { Priority = ThreadPriority.BelowNormal, IsBackground = true }).ToList();
            workers.ForEach(w => w.Start());
            workers.ForEach(w => w.Join());
            Console.Error.WriteLine();
            if (failure != null) throw new InvalidOperationException("A battle failed.", failure);
        }
    }
}
