using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace CoCHD
{
    /// <summary>A problem with a download that the player can act on. The message is ready to show.</summary>
    class DownloadException : Exception
    {
        public DownloadException(string message) : base(message) { }
    }

    /// <summary>Progress and cancel for work on another thread.</summary>
    class Job
    {
        volatile bool cancelled;
        public volatile int Percent;

        public bool Cancelled { get { return cancelled; } }
        public void Cancel() { cancelled = true; }

        public void Check()
        {
            if (Cancelled)
                throw new OperationCanceledException();
        }
    }

    /// <summary>
    /// Unpacks what the player downloaded (.zip, .rar, .7z, or ReShade's setup, which carries a zip) with the tar.exe
    /// that comes with Windows, or with 7-Zip. Sharp Corners is an LZMA zip and Nostalgy a rar, which .NET can't read.
    /// Nothing from an archive is run.
    /// </summary>
    static class Archive
    {
        static string SystemTar()
        {
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            // a 32-bit process sees SysWOW64 as System32, which has no tar.exe
            return new[] { "Sysnative", "System32" }.Select(d => Path.Combine(windows, d, "tar.exe")).FirstOrDefault(File.Exists);
        }

        static string SevenZip()
        {
            return new[] { "ProgramW6432", "ProgramFiles", "ProgramFiles(x86)" }
                .Select(Environment.GetEnvironmentVariable).Where(d => !string.IsNullOrEmpty(d))
                .Select(d => Path.Combine(d, @"7-Zip\7z.exe")).FirstOrDefault(File.Exists);
        }

        /// <summary>Unpacks file into the empty folder target.</summary>
        public static void Extract(string file, string target, Job job)
        {
            if (!File.Exists(file) || new FileInfo(file).Length == 0)
                throw new DownloadException(T.Get("dl_empty", Path.GetFileName(file)));
            if (IsCutZip(file))
                throw new DownloadException(T.Get("dl_unreadable", Path.GetFileName(file)));
            string tar = SystemTar(), seven = SevenZip();
            if (tar != null && Tar(tar, file, target, job))
                return;
            if (seven != null)
            {
                Clear(target);
                if (Run(seven, "x -y -bd -o" + Quote(target) + " -- " + Quote(file), job, null) == 0)
                    return;
            }
            throw new DownloadException(T.Get("dl_unreadable", Path.GetFileName(file)));
        }

        /// <summary>A zip ends with its index. Without it, tar.exe would unpack the files that did arrive and report success.</summary>
        static bool IsCutZip(string file)
        {
            using (var s = File.OpenRead(file))
            {
                var head = new byte[4];
                if (s.Read(head, 0, 4) < 4 || head[0] != 'P' || head[1] != 'K' || head[2] != 3 || head[3] != 4)
                    return false;
                var tail = new byte[(int)Math.Min(s.Length, 22 + 65535)];
                s.Position = s.Length - tail.Length;
                int at = 0, n;
                while (at < tail.Length && (n = s.Read(tail, at, tail.Length - at)) > 0) at += n;
                for (int i = tail.Length - 22; i >= 0; i--)
                    if (tail[i] == 'P' && tail[i + 1] == 'K' && tail[i + 2] == 5 && tail[i + 3] == 6)
                        return false;
                return true;
            }
        }

        static bool Tar(string tar, string file, string target, Job job)
        {
            // the list first: sizes for the progress and the free space
            var sizes = new Dictionary<string, long>(StringComparer.Ordinal);
            long total = 0, done = 0;
            if (Run(tar, "-tvf " + Quote(file), job, line =>
                {
                    var m = Regex.Match(line, @"^\S+\s+\d+\s+\S+\s+\S+\s+(\d+)\s+\S+\s+\d+\s+[\d:]+\s(.+)$");
                    long size;
                    if (!m.Success || !long.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out size)) return;
                    sizes[m.Groups[2].Value] = size;
                    total += size;
                }) != 0)
                return false;
            NeedSpace(target, total);
            long previous = 0;
            return Run(tar, "-xvf " + Quote(file) + " -C " + Quote(target), job, line =>
            {
                long size;
                done += previous;       // a name is printed when its file starts
                previous = line.StartsWith("x ", StringComparison.Ordinal) && sizes.TryGetValue(line.Substring(2), out size) ? size : 0;
                job.Percent = total > 0 ? (int)(100 * done / total) : 0;
            }) == 0;
        }

        public static void NeedSpace(string folder, long bytes)
        {
            long free;
            try { free = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))).AvailableFreeSpace; }
            catch (ArgumentException) { return; }      // a network path
            const long spare = 256L << 20;
            if (free < bytes + spare)
                throw new DownloadException(T.Get("dl_space", ((bytes + spare) / 1e9).ToString("0.0"), (free / 1e9).ToString("0.0")));
        }

        static string Quote(string path) { return "\"" + path.TrimEnd('\\') + "\""; }

        static int Run(string exe, string arguments, Job job, Action<string> output)
        {
            job.Check();
            var psi = new ProcessStartInfo(exe, arguments)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                WorkingDirectory = Environment.SystemDirectory,
            };
            using (var proc = new Process { StartInfo = psi })
            {
                var gate = new object();
                DataReceivedEventHandler read = (o, e) =>
                {
                    if (e.Data == null || output == null) return;
                    lock (gate) output(e.Data);
                };
                proc.OutputDataReceived += read;
                proc.ErrorDataReceived += read;
                proc.Start();
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();
                while (!proc.WaitForExit(100))
                {
                    if (!job.Cancelled) continue;
                    try { proc.Kill(); } catch (InvalidOperationException) { }
                    proc.WaitForExit(5000);
                    throw new OperationCanceledException();
                }
                proc.WaitForExit();     // until the output has been read as well
                return proc.ExitCode;
            }
        }

        static void Clear(string folder)
        {
            Trees.Delete(folder);
            Directory.CreateDirectory(folder);
        }
    }

    static class Trees
    {
        /// <summary>Deletes a folder, read-only files included. A link inside is removed, not followed.</summary>
        public static void Delete(string folder)
        {
            if (!Directory.Exists(folder))
                return;
            if (!IsLink(folder))
            {
                foreach (var f in Directory.GetFiles(folder))
                {
                    File.SetAttributes(f, FileAttributes.Normal);
                    File.Delete(f);
                }
                foreach (var d in Directory.GetDirectories(folder))
                    Delete(d);
            }
            for (int attempt = 0; ; attempt++)
            {
                try { Directory.Delete(folder); return; }
                catch (IOException)
                {
                    if (attempt >= 10) throw;
                    Thread.Sleep(100);      // a virus scanner or Explorer is still looking at it
                }
            }
        }

        public static bool IsLink(string path)
        {
            return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
        }

        /// <summary>Every real file below a folder, links left out.</summary>
        public static IEnumerable<string> Files(string folder)
        {
            foreach (var f in Directory.GetFiles(folder))
                if (!IsLink(f)) yield return f;
            foreach (var d in Directory.GetDirectories(folder))
                if (!IsLink(d))
                    foreach (var f in Files(d)) yield return f;
        }

        public static string Relative(string root, string path)
        {
            return path.Substring(root.TrimEnd('\\').Length + 1);
        }

        /// <summary>Removes the folder, and the ones above it up to root, as long as they're empty.</summary>
        public static void DeleteEmpty(string folder, string root)
        {
            root = Path.GetFullPath(root).TrimEnd('\\');
            folder = Path.GetFullPath(folder).TrimEnd('\\');
            while (folder.Length > root.Length && folder.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase))
            {
                if (Directory.Exists(folder))
                {
                    if (Directory.EnumerateFileSystemEntries(folder).Any()) return;
                    Directory.Delete(folder);
                }
                folder = Path.GetDirectoryName(folder);
            }
        }

        public static bool SameContent(string a, string b)
        {
            if (new FileInfo(a).Length != new FileInfo(b).Length)
                return false;
            using (var x = File.OpenRead(a))
            using (var y = File.OpenRead(b))
            {
                byte[] p = new byte[1 << 16], q = new byte[1 << 16];
                while (true)
                {
                    int n = Fill(x, p), m = Fill(y, q);
                    if (n != m) return false;
                    if (n == 0) return true;
                    for (int i = 0; i < n; i++)
                        if (p[i] != q[i]) return false;
                }
            }
        }

        static int Fill(Stream s, byte[] buffer)
        {
            int at = 0, n;
            while (at < buffer.Length && (n = s.Read(buffer, at, buffer.Length - at)) > 0) at += n;
            return at;
        }
    }

    /// <summary>
    /// Sharp Corners of the Earth, the player's own download. Its files go to mods\.TexturePacks\SharpCorners, laid out
    /// like the game folder. CoCHD.asi opens them in place of the game's while [Enhancements] TexturePack=1, so the game's
    /// files are never replaced. A file in mods\ (a mod pack) comes before the texture pack's.
    /// </summary>
    class TexturePack
    {
        public const string Url = "https://www.nexusmods.com/callofcthulhudarkcornersoftheearth/mods/1";
        public const string Root = @"mods\.TexturePacks", Folder = Root + @"\SharpCorners";
        static readonly string[] GameFolders = { "Backgrounds", "Development", "Fonts", "MainMenu", "Resources" };
        static readonly string[] Types = { ".bmp", ".dds", ".naf", ".tga", ".xbd" };

        readonly string dir;
        public TexturePack(string dir) { this.dir = dir; }
        string Store { get { return Path.Combine(dir, Folder); } }

        public bool Installed { get { return Directory.Exists(Store) && Trees.Files(Store).Any(); } }

        public long Size(out int files)
        {
            var all = Directory.Exists(Store) ? Trees.Files(Store).ToList() : new List<string>();
            files = all.Count;
            return all.Sum(f => new FileInfo(f).Length);
        }

        public void Remove()
        {
            Trees.Delete(Store);
            Trees.DeleteEmpty(Path.Combine(dir, Root), Path.Combine(dir, "mods"));
        }

        /// <summary>
        /// Adds archives or an unpacked folder, the main pack or a patch for it. Only pictures and models that the game has
        /// too are kept, and only where they differ. When two downloads bring the same file, the newer one stays, so
        /// the order they're added in doesn't matter. Returns how many files were added.
        /// </summary>
        public int Add(IEnumerable<string> sources, Job job)
        {
            string work = Path.Combine(dir, Root, ".new"), unpacked = Path.Combine(work, "archive"), ready = Path.Combine(work, "ready");
            try
            {
                Trees.Delete(work);
                int known = 0;
                foreach (var source in sources)
                {
                    bool folder = Directory.Exists(source);
                    string from = source;
                    if (!folder)
                    {
                        Trees.Delete(unpacked);
                        Directory.CreateDirectory(from = unpacked);
                        Archive.Extract(source, unpacked, job);
                    }
                    int found = Collect(from, ready, !folder, job);
                    if (found == 0)
                        throw new DownloadException(T.Get("tex_wrong", Path.GetFileName(source.TrimEnd('\\'))));
                    known += found;
                }
                job.Check();
                var files = Directory.Exists(ready) ? Trees.Files(ready).ToList() : new List<string>();
                if (files.Count == 0)
                    throw new DownloadException(T.Get("tex_same"));
                int added = 0;
                foreach (var f in files)
                    if (Place(f, Path.Combine(Store, Trees.Relative(ready, f)), true)) added++;
                return added;
            }
            finally
            {
                try
                {
                    Trees.Delete(work);
                    Trees.DeleteEmpty(Path.Combine(dir, Root), Path.Combine(dir, "mods"));
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        // the files of the folder that the game has too; changed ones go to ready. Returns how many belong to the game.
        int Collect(string folder, string ready, bool move, Job job)
        {
            string root = GameRoot(folder);
            if (root == null)
                return 0;
            var files = GameFolders.Select(d => Path.Combine(root, d)).Where(Directory.Exists).SelectMany(Trees.Files)
                .Where(f => Types.Contains(Path.GetExtension(f).ToLowerInvariant()) && File.Exists(Path.Combine(dir, Trees.Relative(root, f)))).ToList();
            if (!move)
                Archive.NeedSpace(dir, files.Sum(f => new FileInfo(f).Length));
            long total = files.Sum(f => new FileInfo(f).Length), done = 0;
            foreach (var f in files)
            {
                job.Check();
                long size = new FileInfo(f).Length;
                string rel = Trees.Relative(root, f);
                if (!Trees.SameContent(f, Path.Combine(dir, rel)))
                    Place(f, Path.Combine(ready, rel), move);
                done += size;
                if (!move && total > 0) job.Percent = (int)(100 * done / total);
            }
            return files.Count;
        }

        // the folder with the game's folders in it: the one given, or one or two levels down
        static string GameRoot(string folder)
        {
            IEnumerable<string> level = new[] { folder };
            for (int depth = 0; depth < 3; depth++)
            {
                var here = level.ToList();
                var match = here.FirstOrDefault(d => GameFolders.Any(g => Directory.Exists(Path.Combine(d, g))));
                if (match != null) return match;
                level = here.SelectMany(Directory.GetDirectories).Where(d => !Trees.IsLink(d));
            }
            return null;
        }

        static bool Place(string from, string to, bool move)
        {
            if (File.Exists(to))
            {
                if (File.GetLastWriteTimeUtc(to) > File.GetLastWriteTimeUtc(from))
                    return false;
                File.SetAttributes(to, FileAttributes.Normal);
                File.Delete(to);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            if (move) File.Move(from, to);
            else File.Copy(from, to);
            return true;
        }
    }
}
