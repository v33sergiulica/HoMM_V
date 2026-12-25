using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace BattleLab
{
    /// <summary>
    /// A copy of the AI and its rules at one moment, compiled to Versions/name.dll.
    /// </summary>
    public sealed class AiVersion
    {
        public string Name { get; set; }
        public DateTime Date { get; set; }
        public string Source { get; set; } // Commit, or "working copy"
        public string Note { get; set; } = "";

        private static string ListFile => Path.Combine(Folders.Versions, "versions.json");

        /// <summary>
        /// Oldest first.
        /// </summary>
        public static List<AiVersion> LoadAll()
        {
            return File.Exists(ListFile) ? JsonSerializer.Deserialize<List<AiVersion>>(File.ReadAllText(ListFile)).OrderBy(v => v.Date).ToList() : new List<AiVersion>();
        }

        /// <param name="commit">Null for the scripts as they are now.</param>
        public static void Freeze(string name, string commit, string note)
        {
            if (name == Players.Current || name.Any(c => !char.IsLetterOrDigit(c) && c != '-' && c != '.')) throw new LabException("Use letters, digits, dots and dashes for the name of a version.");
            List<AiVersion> versions = LoadAll();
            if (versions.Any(v => v.Name == name)) throw new LabException($"There is already a version \"{name}\".");

            string work = Path.Combine(Path.GetTempPath(), "battle-lab-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(work);
                string scripts = Path.Combine(Folders.Assets, "Scripts");
                var version = new AiVersion { Name = name, Date = DateTime.Now, Source = "working copy", Note = note };
                if (commit != null)
                {
                    version.Source = RunTool("git", "rev-parse", "--short", commit).Trim();
                    version.Date = DateTime.Parse(RunTool("git", "show", "-s", "--format=%cI", commit).Trim());
                    string archive = Path.Combine(work, "scripts.zip");
                    RunTool("git", "archive", "--format=zip", "-o", archive, commit, "Assets/Scripts/AI", "Assets/Scripts/Creatures", "Assets/Scripts/Spells");
                    System.IO.Compression.ZipFile.ExtractToDirectory(archive, Path.Combine(work, "old"));
                    scripts = Path.Combine(work, "old", "Assets", "Scripts");
                }

                // A copy of the projects, so that building an old version does not disturb the Lab's own files
                File.Copy(Path.Combine(Folders.Lab, "Directory.Build.props"), Path.Combine(work, "Directory.Build.props"));
                foreach (string file in new[] { "Unity/BattleLab.Unity.csproj", "Unity/UnityStandIns.cs", "Rules/BattleLab.Rules.csproj" })
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(work, file)));
                    File.Copy(Path.Combine(Folders.Lab, file), Path.Combine(work, file));
                }
                string output = Path.Combine(work, "out");
                RunTool("dotnet", "build", Path.Combine(work, "Rules", "BattleLab.Rules.csproj"), "-c", "Release", "-v", "q", "--nologo", "-o", output, "-p:IsFrozen=true", "-p:ScriptsDir=" + scripts.Replace('\\', '/') + "/");

                Directory.CreateDirectory(Folders.Versions);
                File.Copy(Path.Combine(output, "BattleLab.Rules.dll"), Path.Combine(Folders.Versions, name + ".dll"), true);
                versions.Add(version);
                File.WriteAllText(ListFile, JsonSerializer.Serialize(versions.OrderBy(v => v.Date), new JsonSerializerOptions { WriteIndented = true }));
            }
            finally
            {
                if (Directory.Exists(work)) Directory.Delete(work, true);
            }
        }

        public static string RunTool(string tool, params string[] arguments)
        {
            var start = new ProcessStartInfo(tool) { WorkingDirectory = Folders.Project, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (string argument in arguments) start.ArgumentList.Add(argument);
            using Process process = Process.Start(start);
            var errors = process.StandardError.ReadToEndAsync();
            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0) throw new LabException($"{tool} {string.Join(" ", arguments)} failed:\n{output}{errors.Result}");
            return output;
        }
    }
}
