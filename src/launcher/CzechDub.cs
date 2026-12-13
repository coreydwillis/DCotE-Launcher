using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;

namespace CoCHD
{
    // Keep the user's audio in its own overlay, outside the managed mod-pack output.
    static class CzechDub
    {
        public const string Download = "https://www.moddb.com/mods/voln-cthulhu-esk-dabing-czech-dubbing/addons/coc-cz-dabing";
        const string Sound = "Pc Sound";
        const string Ready = ".imported";
        static readonly Regex Audio = new Regex(
            @"^(?:Voice|SFX|Music)/(?:[A-Za-z0-9_ !'-]+/)*[A-Za-z0-9_ !'.-]+\.ogg\z",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static string Root(string game) { return Path.Combine(game, @"mods\.VoicePacks\Czech"); }

        public static bool Available(string game) { return File.Exists(Path.Combine(Root(game), Ready)); }

        public static bool Import(string game, string source, Job job)
        {
            string root = Root(game);
            Directory.CreateDirectory(Path.GetDirectoryName(root));
            using (var importLock = new FileStream(root + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None))
            {
                string staged = root + ".import-" + Guid.NewGuid().ToString("N");
                string backup = root + ".previous";
                if (Directory.Exists(backup))
                {
                    if (!Directory.Exists(root))
                        Directory.Move(backup, root);
                    else
                        Directory.Delete(backup, true);
                }
                try
                {
                    var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    if (Directory.Exists(source))
                    {
                        string sounds = Directory.Exists(Path.Combine(source, Sound)) ? Path.Combine(source, Sound) : source;
                        foreach (string section in new[] { "Voice", "SFX", "Music" })
                        {
                            string folder = Path.Combine(sounds, section);
                            if (Directory.Exists(folder))
                                foreach (string file in Directory.EnumerateFiles(folder, "*.ogg", SearchOption.AllDirectories))
                                {
                                    job.Check();
                                    string relative = file.Substring(sounds.Length + 1).Replace('\\', '/');
                                    if (Audio.IsMatch(relative))
                                        using (var input = File.OpenRead(file))
                                            Copy(staged, files, relative, input);
                                }
                        }
                    }
                    else
                    {
                        Archive.CheckZipSpace(source, game);
                        using (var zip = ZipFile.OpenRead(source))
                        {
                            int done = 0;
                            foreach (var entry in zip.Entries)
                            {
                                job.Check();
                                job.Percent = 100 * done++ / zip.Entries.Count;
                                string name = entry.FullName.Replace('\\', '/');
                                if (!name.StartsWith(Sound + "/", StringComparison.OrdinalIgnoreCase))
                                    continue;
                                string relative = name.Substring(Sound.Length + 1);
                                if (Audio.IsMatch(relative))
                                    using (var input = entry.Open())
                                        Copy(staged, files, relative, input);
                            }
                        }
                    }

                    // The game expects the same voice IDs as its original audio. Require samples
                    // from the two main branches so a music-only selection cannot be enabled.
                    if (!files.Any(f => f.StartsWith("Voice/GLOBAL/", StringComparison.OrdinalIgnoreCase)) ||
                        !files.Any(f => f.StartsWith("Voice/01_HOUSE/", StringComparison.OrdinalIgnoreCase)))
                        return false;

                    File.WriteAllText(Path.Combine(staged, Ready), "");
                    if (Directory.Exists(root))
                        Directory.Move(root, backup);
                    try { Directory.Move(staged, root); }
                    catch
                    {
                        if (Directory.Exists(backup))
                            Directory.Move(backup, root);
                        throw;
                    }
                    return true;
                }
                finally
                {
                    if (Directory.Exists(staged))
                        Directory.Delete(staged, true);
                    if (Directory.Exists(root) && Directory.Exists(backup))
                        Directory.Delete(backup, true);
                }
            }
        }

        static void Copy(string staged, HashSet<string> files, string relative, Stream input)
        {
            if (!files.Add(relative))
                throw new InvalidDataException(relative);
            if (input.ReadByte() != 'O' || input.ReadByte() != 'g' || input.ReadByte() != 'g' || input.ReadByte() != 'S')
                throw new InvalidDataException(relative);
            string dest = Path.Combine(staged, Sound, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            using (var output = File.Create(dest))
            {
                output.WriteByte((byte)'O');
                output.WriteByte((byte)'g');
                output.WriteByte((byte)'g');
                output.WriteByte((byte)'S');
                input.CopyTo(output);
            }
        }
    }
}
