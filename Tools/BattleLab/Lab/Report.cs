using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace BattleLab
{
    /// <summary>
    /// Puts all saved results into one page with graphs, Results/report.html, which works without internet.
    /// </summary>
    public static class Report
    {
        public static string Write()
        {
            var versions = AiVersion.LoadAll();
            History history = History.Load();
            var ratings = history.GetRatings(versions);
            var armies = ArmyTest.LoadRows(false).ToDictionary(r => r[0], r => r);
            var data = new
            {
                made = DateTime.Now.ToString("d MMMM yyyy", CultureInfo.InvariantCulture),
                versions = versions.Select(v => new { name = v.Name, note = v.Note, date = v.Date.ToString("d MMM yyyy", CultureInfo.InvariantCulture), source = v.Source, rating = ratings[v.Name] }),
                matches = history.Matches.Select(m => new { first = m.First, second = m.Second, score = m.Score, margin = m.Margin, battles = m.Battles }),
                speeds = history.Speeds.Select(s => new { name = s.Name, ms3 = s.MsAtDepth3, ms4 = s.MsAtDepth4, slowest = s.SlowestMs, kb = s.Kilobytes }),
                creatures = DuelTable.LoadSaved().Select(c => new { name = c[0], faction = c[1], tier = int.Parse(c[2]), power = int.Parse(c[6]), measured = int.Parse(c[7]), change = double.Parse(c[8], CultureInfo.InvariantCulture), best = c[9], worst = c[10],
                    army = armies.TryGetValue(c[0], out string[] row) ? int.Parse(row[5]) : 0 }),
                exam = ArmyTest.LoadRows(true).Select(r => new { name = r[0], share = double.Parse(r[1], CultureInfo.InvariantCulture) })
            };
            string template = File.ReadAllText(Path.Combine(Folders.Lab, "Lab", "report.html"));
            string path = Path.Combine(Folders.Results, "report.html");
            Directory.CreateDirectory(Folders.Results);
            File.WriteAllText(path, template.Replace("/*DATA*/null", JsonSerializer.Serialize(data)));
            return path;
        }
    }
}
