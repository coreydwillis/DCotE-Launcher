using System;
using System.Windows.Forms;

namespace CoCHD
{
    static class Program
    {
        public static bool Simple, Scrolled, Editions;      // /kiss: open in the simple view (screenshots)

        /// <summary>The compatibility layers this launcher was started with (__COMPAT_LAYER), "" for none.</summary>
        public static string InheritedCompatLayer = "";

        [STAThread]
        static int Main(string[] args)
        {
            // A program Windows runs with compatibility layers passes them on to every program it starts, in
            // __COMPAT_LAYER: a setup's to this launcher, and this launcher's to the game and the Mod Studio. The game
            // gets only its own settings (#184).
            try
            {
                InheritedCompatLayer = Environment.GetEnvironmentVariable("__COMPAT_LAYER") ?? "";
                if (InheritedCompatLayer.Length > 0)
                    Environment.SetEnvironmentVariable("__COMPAT_LAYER", null);
            }
            catch (Exception) { }
            // .NET notes which code a start needs, and prepares it on a second core at the next start
            try
            {
                string profile = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DCoTE Launcher");
                System.IO.Directory.CreateDirectory(profile);
                System.Runtime.ProfileOptimization.SetProfileRoot(profile);
                System.Runtime.ProfileOptimization.StartProfile("start.profile");
            }
            catch (Exception) { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var dir = Game.FindInstallDir();
            foreach (var a in args)
                if (a.StartsWith("/demo=", StringComparison.OrdinalIgnoreCase))     // screenshots: a clean copy of the game
                    dir = Game.DemoDir = System.IO.Path.GetFullPath(a.Substring(6).Trim('"'));
            if (dir == null)
            {
                MessageDialog.Show(null, Product.Name, T.Get("err_nogame"), Severity.Error);
                return 1;
            }
            T.LoadLanguage(dir);
            string[] only = null;
            foreach (var a in args)
            {
                if (a.Equals("/kiss", StringComparison.OrdinalIgnoreCase))
                    Simple = true;
                if (a.Equals("/editions", StringComparison.OrdinalIgnoreCase))      // screenshots: as if both versions were installed
                    Editions = true;
                if (a.Equals("/scrolled", StringComparison.OrdinalIgnoreCase))      // for /snapshot: the end of each page
                    Scrolled = true;
                if (a.StartsWith("/pages=", StringComparison.OrdinalIgnoreCase))    // for /snapshot: only these pages
                    only = a.Substring(7).Split(',');
                if (a.StartsWith("/lang=", StringComparison.OrdinalIgnoreCase))     // tests / screenshots
                    T.SetLanguage(a.Substring(6));
                if (a.StartsWith("/theme=", StringComparison.OrdinalIgnoreCase))    // screenshots: light | dark
                {
                    Theme.Forced = a.Substring(7).ToLowerInvariant();
                    Theme.Reload();
                }
            }
            // /keys=modern|original: apply a key layout to the game's options without opening the window (tests)
            foreach (var a in args)
            {
                if (a.StartsWith("/keys=", StringComparison.OrdinalIgnoreCase))
                {
                    var o = GameOptions.Load();
                    if (!o.Loaded)
                        return 2;
                    o.Apply(a.Substring(6).Equals("modern", StringComparison.OrdinalIgnoreCase) ? GameOptions.ModernLayout() : GameOptions.OriginalLayout());
                    o.Save();
                    return 0;
                }
            }
            var form = new LauncherForm(dir);
            // a newer release on GitHub (optional, at most once a day); /update-check forces it (tests)
            foreach (var a in args)
                if (a.Equals("/update-check", StringComparison.OrdinalIgnoreCase))
                    UpdateCheck.Forced = true;
            form.Shown += (o, e) => UpdateCheck.OnStart(form, dir);
            form.Shown += (o, e) => form.BeginInvoke(new Action(form.ContinueFromSteam));
            // /snapshot=<folder>: show every page for a moment and save it as a PNG (documentation, tests)
            foreach (var a in args)
            {
                if (a.StartsWith("/snapshot=", StringComparison.OrdinalIgnoreCase))
                {
                    form.TopMost = true;
                    form.Shown += (o, e) => form.Snapshot(a.Substring(10).Trim('"'), only);
                }
            }
            Application.Run(form);
            return 0;
        }
    }
}
