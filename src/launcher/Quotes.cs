using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using DCoTEMods.Packs;

namespace CoCHD
{
    /// <summary>
    /// The line at the bottom of the navigation: something a character says in the game. The lines come from the
    /// player's own copy (dcotemod text list --spoken) and are kept in a small cache in %LOCALAPPDATA%; the
    /// launcher ships no game text.
    /// </summary>
    static class Quotes
    {
        const int Count = 100;
        static readonly Random Rng = new Random();

        static readonly string[] Mood =
        {
            "dark", "deep", "sea", "water", "dead", "death", "die", "dream", "god", "gods", "old", "fear", "night",
            "blood", "father", "eye", "eyes", "devil", "curse", "ocean", "reef", "devil", "madness", "mad", "pray",
            "shadow", "evil", "soul", "dagon", "innsmouth", "marsh", "cult", "hell", "monster", "abyss", "forgive",
        };

        static string CachePath
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                    @"DCoTE Launcher\quotes.txt");
            }
        }

        /// <summary>A random line from the cache, or null when there is none yet.</summary>
        public static string Pick()
        {
            try
            {
                var lines = File.ReadAllLines(CachePath, Encoding.UTF8).Where(l => l.Trim().Length > 0).ToArray();
                return lines.Length == 0 ? null : lines[Rng.Next(lines.Length)];
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static bool Cached { get { return File.Exists(CachePath); } }

        /// <summary>Reads the spoken lines with dcotemod and keeps a hundred of them. Slow: call off the UI thread.</summary>
        public static bool Build(string tool, string dir)
        {
            try
            {
                var psi = new ProcessStartInfo(tool, "text list --spoken --json --game \"" + dir.TrimEnd('\\') + "\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    StandardOutputEncoding = Encoding.UTF8,
                };
                string json;
                using (var proc = Process.Start(psi))
                {
                    json = proc.StandardOutput.ReadToEnd();
                    if (!proc.WaitForExit(30000) || proc.ExitCode != 0)
                        return false;
                }
                var list = MiniJson.Parse(json) as List<object>;
                if (list == null)
                    return false;
                var lines = list.OfType<IDictionary<string, object>>()
                                .Select(o => MiniJson.Str(o, "original") ?? MiniJson.Str(o, "text"))
                                .Where(Suits)
                                .Distinct()
                                .ToList();
                var picked = lines.Select((t, i) => new { t, i, score = Score(t) })
                                  .OrderByDescending(x => x.score).ThenBy(x => x.i)
                                  .Take(Count).OrderBy(x => x.i).Select(x => x.t).ToArray();
                if (picked.Length == 0)
                    return false;
                Directory.CreateDirectory(Path.GetDirectoryName(CachePath));
                File.WriteAllLines(CachePath, picked, Encoding.UTF8);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>A whole sentence of a readable length, without markup.</summary>
        static bool Suits(string t)
        {
            if (string.IsNullOrEmpty(t))
                return false;
            t = t.Trim();
            return t.Length >= 30 && t.Length <= 110 && char.IsUpper(t[0]) && ".!?".IndexOf(t[t.Length - 1]) >= 0 &&
                   !Regex.IsMatch(t, @"[\[\]<>{}#_\\|~\r\n]");
        }

        static int Score(string t)
        {
            var words = Regex.Split(t.ToLowerInvariant(), @"[^a-z]+");
            return words.Count(w => Mood.Contains(w));
        }
    }
}
