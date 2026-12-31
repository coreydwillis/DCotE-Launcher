using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using DCoTEMods.Packs;

namespace CoCHD
{
    /// <summary>Asks GitHub for the launcher's latest release and offers it when it is newer than this one. Optional
    /// ([Launcher] CheckUpdates in CoCHD.ini, on by default): on start it asks at most once a day, and it tells about
    /// each new version once. The player can install it from here, or open its page and use the setup from there.
    /// Install downloads the release's setup, checks it against the SHA-256 that GitHub lists for it, and runs it over
    /// this copy of the game: the setup waits for the launcher to close, updates, and opens the new one. A file that
    /// the launcher downloads itself has no mark of the web, so Windows doesn't warn about it.</summary>
    static class UpdateCheck
    {
        const string Api = "https://api.github.com/repos/coreydwillis/DCotE-Launcher/releases/latest";
        const string TempFolder = "DCotELauncher-update-";

        /// <summary>Set by /update-check: check on start even if it was done today (tests).</summary>
        public static bool Forced;

        /// <summary>A release as GitHub lists it. Setup is null when it can't be installed from the launcher.</summary>
        public class Release
        {
            public string Version;
            public Asset Setup;
        }

        public class Asset
        {
            public string Name, Url, Sha256;
            public long Size;
        }

        static string Ini(string dir) { return Path.Combine(dir, PatchSettings.CocHdIni); }

        public static bool Enabled(string dir)
        {
            try { return IniDoc.Load(Ini(dir)).Get("Launcher", "CheckUpdates", "1") != "0"; }
            catch (Exception) { return true; }
        }

        public static void SetEnabled(string dir, bool on)
        {
            try
            {
                var ini = IniDoc.Load(Ini(dir));
                ini.Set("Launcher", "CheckUpdates", on ? "1" : "0");
                ini.Save();
            }
            catch (Exception) { }
        }

        /// <summary>The check made when the window opens: only when it is on and not already done today.</summary>
        public static void OnStart(LauncherForm owner, string dir)
        {
            if (Game.DemoDir != null && !Forced)
                return;
            if (!Enabled(dir) && !Forced)
                return;
            string today = DateTime.UtcNow.ToString("yyyy-MM-dd");
            string last = "";
            try { last = IniDoc.Load(Ini(dir)).Get("Launcher", "UpdateChecked", ""); } catch (Exception) { }
            if (last == today && !Forced)
                return;
            Run(owner, dir, false, today);
        }

        /// <summary>The Check for Updates button: always asks, and always says what it found.</summary>
        public static void Now(LauncherForm owner, string dir)
        {
            Run(owner, dir, true, DateTime.UtcNow.ToString("yyyy-MM-dd"));
        }

        static void Run(LauncherForm owner, string dir, bool manual, string today)
        {
            Task.Factory.StartNew(() =>
            {
                string err;
                Release rel = Latest(out err);
                return new KeyValuePair<Release, string>(rel, err);
            }).ContinueWith(t =>
            {
                if (owner.IsDisposed)
                    return;
                Release rel = t.IsFaulted ? null : t.Result.Key;
                string err = t.IsFaulted
                    ? (t.Exception != null ? t.Exception.GetBaseException().Message : "Unknown error")
                    : t.Result.Value;
                owner.BeginInvoke(new Action(() => Report(owner, dir, manual, today, rel, err)));
            });
        }

        /// <summary>The latest release, or null when GitHub can't be reached.</summary>
        static Release Latest(out string error)
        {
            error = null;
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                using (var wc = new WebClient())
                {
                    wc.Headers[HttpRequestHeader.UserAgent] = "DCotE-Launcher";
                    wc.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
                    wc.Encoding = System.Text.Encoding.UTF8;
                    return Parse(wc.DownloadString(Api));
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return null;
            }
        }

        /// <summary>GitHub's answer for releases/latest. That never lists a draft or a pre-release, so the test builds of
        /// one system (v0.6.9-windows.18) aren't offered; a version with anything but numbers is refused as well
        /// (version "0"). The setup is only taken from this repository's own download link, with GitHub's SHA-256.</summary>
        public static Release Parse(string json)
        {
            var o = MiniJson.Parse(json) as IDictionary<string, object>;
            string tag = MiniJson.Str(o, "tag_name");
            if (o == null || tag == null || tag.Length > 32)
                return null;
            string version = tag.TrimStart('v', 'V');
            if (MiniJson.Bool(o, "prerelease") || MiniJson.Bool(o, "draft") || !Regex.IsMatch(version, @"^[0-9]+(\.[0-9]+)*$"))
                return new Release { Version = "0" };
            var release = new Release { Version = version };
            string name = "DCoTE_Launcher_" + version + "_Windows_Setup.exe";
            foreach (var item in MiniJson.List(o, "assets"))
            {
                var a = item as IDictionary<string, object>;
                if (MiniJson.Str(a, "name") != name)
                    continue;
                string url = MiniJson.Str(a, "browser_download_url"), digest = MiniJson.Str(a, "digest") ?? "";
                long size = MiniJson.Int(a, "size");
                string hex = digest.StartsWith("sha256:", StringComparison.Ordinal) ? digest.Substring(7).ToLowerInvariant() : "";
                if (url == Product.Repo + "/releases/download/" + tag + "/" + name && size > 0 && Regex.IsMatch(hex, "^[0-9a-f]{64}$"))
                    release.Setup = new Asset { Name = name, Url = url, Sha256 = hex, Size = size };
            }
            return release;
        }

        static void Report(LauncherForm owner, string dir, bool manual, string today, Release found, string error)
        {
            IniDoc ini = null;
            try { ini = IniDoc.Load(Ini(dir)); } catch (Exception) { }
            if (found == null)
            {
                if (manual)
                {
                    string msg = string.IsNullOrEmpty(error) ? T.Get("upd_failed") : T.Get("upd_failed") + "\n\n" + error;
                    MessageDialog.Show(owner, Product.Name, msg, Severity.Warning);
                }
                return;     // not marked as done today: try again next start
            }
            string latest = found.Version;
            bool newer = IsNewer(latest, Version.Text);
            bool told = ini != null && ini.Get("Launcher", "UpdateTold", "") == latest;
            if (ini != null)
            {
                try
                {
                    ini.Set("Launcher", "UpdateChecked", today);
                    if (newer)
                        ini.Set("Launcher", "UpdateTold", latest);
                    ini.Save();
                }
                catch (Exception) { }
            }
            if (newer && (manual || !told || Forced))
            {
                if (found.Setup == null || Game.DemoDir != null)
                {
                    if (MessageDialog.Ask(owner, Product.Name, T.Get("upd_available", latest, Version.Text), Severity.Info, T.Get("upd_open")))
                        OpenPage();
                    return;
                }
                var answer = MessageDialog.Choose(owner, Product.Name, T.Get("upd_install_ask", latest, Version.Text), Severity.Info,
                                                  T.Get("upd_install"), T.Get("upd_open"));
                if (answer == DialogResult.OK)
                    owner.InstallUpdate(found);
                else if (answer == DialogResult.No)
                    OpenPage();
            }
            else if (manual)
                MessageDialog.Show(owner, Product.Name, T.Get("upd_current", Version.Text), Severity.Success);
        }

        public static void OpenPage()
        {
            try { using (Process.Start(new ProcessStartInfo(Product.Repo + "/releases/latest") { UseShellExecute = true })) { } }
            catch (Exception) { }
        }

        // ---- install ---------------------------------------------------------------------------------

        /// <summary>Downloads the setup into a new folder in %TEMP% and checks it. Folders that earlier updates left go
        /// first. The file is deleted when it isn't the one GitHub lists.</summary>
        public static string Download(Asset setup, Job job)
        {
            string temp = Path.GetTempPath();
            foreach (var old in Directory.GetDirectories(temp, TempFolder + "*"))
            {
                try { Directory.Delete(old, true); } catch (Exception) { }
            }
            // a new folder each time: in one with a known name, another program could leave files for the setup to load
            string folder = Path.Combine(temp, TempFolder + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, setup.Name);
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                var request = (HttpWebRequest)WebRequest.Create(setup.Url);
                request.UserAgent = "DCotE-Launcher";
                request.Timeout = 60000;
                request.ReadWriteTimeout = 60000;
                using (var response = (HttpWebResponse)request.GetResponse())
                using (var from = response.GetResponseStream())
                using (var to = new FileStream(file, FileMode.CreateNew, FileAccess.Write))
                {
                    var buffer = new byte[1 << 16];
                    long done = 0;
                    int n;
                    while ((n = from.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        job.Check();
                        to.Write(buffer, 0, n);
                        done += n;
                        if (done > setup.Size)
                            break;      // Verify refuses it
                        job.Percent = (int)Math.Min(99, done * 100 / setup.Size);
                    }
                }
                job.Check();
                Verify(file, setup);
                return file;
            }
            catch (Exception)
            {
                try { Directory.Delete(folder, true); } catch (Exception) { }
                throw;
            }
        }

        /// <summary>The file is the one GitHub lists for the release, or it's deleted.</summary>
        public static void Verify(string file, Asset setup)
        {
            if (new FileInfo(file).Length != setup.Size || Sha256(file) != setup.Sha256)
            {
                File.Delete(file);
                throw new DownloadException(T.Get("upd_bad_file"));
            }
        }

        public static string Sha256(string file)
        {
            using (var sha = SHA256.Create())
            using (var s = File.OpenRead(file))
                return BitConverter.ToString(sha.ComputeHash(s)).Replace("-", "").ToLowerInvariant();
        }

        /// <summary>The setup's arguments for an update of this copy of the game. It waits until the launcher (process
        /// pid) has closed, keeps the shortcuts as they are, asks for admin rights only when the folder needs them, and
        /// opens the new launcher when it's done.</summary>
        public static string SetupArgs(string dir, int pid)
        {
            return "/install /open /keepshortcuts /dir=\"" + dir.TrimEnd('\\') + "\" /waitpid=" + pid;
        }

        /// <summary>True when version a (such as 0.3.11) is later than b. Parts that aren't numbers count as 0.</summary>
        public static bool IsNewer(string a, string b)
        {
            var pa = a.Split('.', '-');
            var pb = b.Split('.', '-');
            for (int i = 0; i < Math.Max(pa.Length, pb.Length); i++)
            {
                int x = 0, y = 0;
                if (i < pa.Length) int.TryParse(pa[i], out x);
                if (i < pb.Length) int.TryParse(pb[i], out y);
                if (x != y)
                    return x > y;
            }
            return false;
        }
    }

    partial class LauncherForm
    {
        /// <summary>Install in the update message: downloads and checks the setup behind a progress window, starts it,
        /// and closes. Not while the game runs, and changes that weren't saved are asked about first.</summary>
        internal void InstallUpdate(UpdateCheck.Release release)
        {
            if (Busy() || !LeaveChanges())
                return;
            string setup = null;
            Exception error;
            using (var d = new JobDialog(T.Get("upd_downloading", release.Version), job => setup = UpdateCheck.Download(release.Setup, job)))
            {
                d.ShowDialog(this);
                error = d.Error;
            }
            if (error == null && Game.IsRunning())
                error = new DownloadException(T.Get("err_running"));
            if (error == null)
            {
                try
                {
                    var start = new ProcessStartInfo(setup, UpdateCheck.SetupArgs(dir, Process.GetCurrentProcess().Id))
                    {
                        UseShellExecute = false,
                        WorkingDirectory = Path.GetDirectoryName(setup),
                    };
                    using (Process.Start(start)) { }
                    Close();
                    return;
                }
                catch (Exception ex) { error = ex; }
            }
            leaving = false;
            if (!(error is OperationCanceledException))
                MessageDialog.Show(this, Text, error is DownloadException ? error.Message : T.Get("upd_download_failed", error.Message), Severity.Warning);
        }
    }
}
