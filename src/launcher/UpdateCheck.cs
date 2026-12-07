using System;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using System.Windows.Forms;
using DCoTEMods.Packs;

namespace CoCHD
{
    /// <summary>Asks GitHub for the launcher's latest release and offers to open its page when it is newer than
    /// this one. Optional ([Launcher] CheckUpdates in CoCHD.ini, on by default): on start it asks at most once a
    /// day, and it tells about each new version once. Nothing is downloaded or installed.</summary>
    static class UpdateCheck
    {
        const string Api = "https://api.github.com/repos/coreydwillis/DCotE-Launcher/releases/latest";

        /// <summary>Set by /update-check: check on start even if it was done today (tests).</summary>
        public static bool Forced;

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
        public static void OnStart(Form owner, string dir)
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
        public static void Now(Form owner, string dir)
        {
            Run(owner, dir, true, DateTime.UtcNow.ToString("yyyy-MM-dd"));
        }

        static void Run(Form owner, string dir, bool manual, string today)
        {
            Task.Factory.StartNew(() => Latest()).ContinueWith(t =>
            {
                if (owner.IsDisposed)
                    return;
                owner.BeginInvoke(new Action(() => Report(owner, dir, manual, today, t.IsFaulted ? null : t.Result)));
            });
        }

        /// <summary>The latest release's tag and page, or null when GitHub can't be reached.</summary>
        static string[] Latest()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                using (var wc = new WebClient())
                {
                    wc.Headers[HttpRequestHeader.UserAgent] = "DCotE-Launcher";
                    wc.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
                    wc.Encoding = System.Text.Encoding.UTF8;
                    var o = MiniJson.Parse(wc.DownloadString(Api)) as System.Collections.Generic.IDictionary<string, object>;
                    if (o == null)
                        return null;
                    string tag = MiniJson.Str(o, "tag_name");
                    string url = MiniJson.Str(o, "html_url") ?? Product.Repo + "/releases/latest";
                    return tag == null ? null : new[] { tag, url };
                }
            }
            catch (Exception) { return null; }
        }

        static void Report(Form owner, string dir, bool manual, string today, string[] found)
        {
            IniDoc ini = null;
            try { ini = IniDoc.Load(Ini(dir)); } catch (Exception) { }
            if (found == null)
            {
                if (manual)
                    MessageBox.Show(owner, T.Get("upd_failed"), Product.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;     // not marked as done today: try again next start
            }
            string latest = found[0].TrimStart('v', 'V');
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
                if (MessageBox.Show(owner, T.Get("upd_available", latest, Version.Text), Product.Name,
                                    MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                {
                    try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(found[1]) { UseShellExecute = true }); }
                    catch (Exception) { }
                }
            }
            else if (manual)
                MessageBox.Show(owner, T.Get("upd_current", Version.Text), Product.Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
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
}
