using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace CoCHD
{
    /// <summary>
    /// DCotELauncher_Setup.exe [/install | /uninstall] [/dir="..."] [/silent] [/nodesktop] [/nostartmenu] [/keepshortcuts] [/nolaa] [/intros] [/open] [/waitpid=n] [/theme=light|dark] [/demo="..."] [/snapshot="..."]
    /// Without /install or /uninstall the setup window opens.
    /// </summary>
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            try
            {
                return Run(args);
            }
            finally
            {
                // the temporary uninstaller copy removes itself once it has exited
                if (Has(args, "/fromtemp"))
                    RemoveTemporaryCopy();
            }
        }

        const string TempName = "DCotELauncher_Uninstall.exe", TempFolder = "DCotELauncher-";

        static void RemoveTemporaryCopy()
        {
            string folder = Path.GetDirectoryName(Application.ExecutablePath);
            if (!Path.GetFileName(folder).StartsWith(TempFolder, StringComparison.OrdinalIgnoreCase))
                return;
            // the path goes in a variable, so no character in it can end the command and start another
            var psi = new ProcessStartInfo(WindowsFiles.System("cmd.exe"), "/v:off /c ping 127.0.0.1 -n 3 >nul & del \"%DCOTE_TMP%\\" + TempName + "\" & rmdir \"%DCOTE_TMP%\"")
            {
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                UseShellExecute = false,
                WorkingDirectory = Environment.SystemDirectory,
            };
            psi.EnvironmentVariables["DCOTE_TMP"] = folder;
            using (Process.Start(psi)) { }
        }

        static int Run(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool silent = Has(args, "/silent");
            bool install = Has(args, "/install"), uninstall = Has(args, "/uninstall");
            var dir = Arg(args, "/dir=") ?? Game.FindInstallDir();
            var demo = Arg(args, "/demo=");        // screenshots: a clean copy of the game, shown under a neutral path
            if (demo != null)
                dir = Game.DemoDir = Path.GetFullPath(demo);
            var lang = Arg(args, "/lang=");        // tests, screenshots
            if (lang != null)
                T.SetLanguage(lang);
            var theme = Arg(args, "/theme=");      // screenshots: light | dark
            if (theme != null)
            {
                Theme.Forced = theme.ToLowerInvariant();
                Theme.Reload();
            }
            // an update from the launcher: it closes once this has started, and its files can't change before that
            int pid;
            if (int.TryParse(Arg(args, "/waitpid="), out pid))
                WaitFor(pid);

            // the uninstaller lives in the folder it deletes: continue from a temporary copy
            // (compare folder names, not paths: 8.3 short names would defeat a path comparison)
            var exeDir = Path.GetDirectoryName(Application.ExecutablePath);
            if (uninstall && dir != null && !Has(args, "/fromtemp") &&
                string.Equals(Path.GetFileName(exeDir), Game.PatchDir, StringComparison.OrdinalIgnoreCase))
            {
                // a new folder each time: in one with a known name, another program could leave files for the copy to load
                var tmp = Path.Combine(Path.GetTempPath(), TempFolder + Guid.NewGuid().ToString("N"), TempName);
                Directory.CreateDirectory(Path.GetDirectoryName(tmp));
                File.Copy(Application.ExecutablePath, tmp);
                var rest = string.Join(" ", args.Select(Quote)) + " /fromtemp /dir=\"" + dir + "\"";
                Process.Start(new ProcessStartInfo(tmp, rest) { UseShellExecute = false });
                return 0;
            }

            if (silent && (install || uninstall))
            {
                var logPath = Path.Combine(Path.GetTempPath(), Path.ChangeExtension(Game.SetupFileName, ".log"));
                using (var w = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(true)))
                {
                    try
                    {
                        if (dir == null)
                            throw new InvalidOperationException(T.Get("err_nogame"));
                        var inst = new Installer(line => { w.WriteLine(line); w.Flush(); });
                        if (install)
                            inst.Install(dir, Options(args, dir));
                        else
                            inst.Uninstall(dir);
                        return 0;
                    }
                    catch (Exception ex)
                    {
                        w.WriteLine("!! " + ex);
                        return 1;
                    }
                }
            }

            if (uninstall && dir != null)
            {
                // Apps & Features / launcher: ask, then run like the button in the window
                if (!MessageDialog.Ask(null, T.Get("su_title"), T.Get("su_uninstall_confirm"), Severity.Info, T.Get("su_uninstall")))
                    return 0;
                try
                {
                    new Installer(_ => { }).Uninstall(dir);
                    MessageDialog.Show(null, T.Get("su_title"), T.Get("su_removed"), Severity.Success);
                    return 0;
                }
                catch (Exception ex)
                {
                    MessageDialog.Show(null, T.Get("su_title"), ex.Message, Severity.Error);
                    return 1;
                }
            }

            // from the launcher, for the other version of the game: the folder may need admin rights
            if (install && dir != null && !Installer.CanWrite(dir) && !Installer.IsElevated())
            {
                try { Process.Start(new ProcessStartInfo(Application.ExecutablePath, string.Join(" ", args.Select(Quote))) { Verb = "runas", UseShellExecute = true }); }
                catch (System.ComponentModel.Win32Exception) { }        // the user declined the UAC prompt
                return 0;
            }

            var form = new SetupForm(dir);
            if (install && dir != null)
                form.Shown += (o, e) => form.BeginInvoke(new Action(() => AutoInstall(form, args)));
            var snapshot = Arg(args, "/snapshot=");    // screenshots: save the window as setup-<light|dark>.png
            if (snapshot != null)
            {
                form.TopMost = true;
                form.Shown += (o, e) =>
                {
                    for (int n = 0; n < 10; n++)
                    {
                        Application.DoEvents();
                        System.Threading.Thread.Sleep(60);
                    }
                    Directory.CreateDirectory(snapshot);
                    using (var bmp = Theme.CaptureWindow(form))
                        bmp.Save(Path.Combine(snapshot, "setup-" + (Theme.Dark ? "dark" : "light") + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                    form.Close();
                };
            }
            Application.Run(form);
            return 0;
        }

        // restarted elevated with /install: run the installation right away with the chosen options
        static void AutoInstall(SetupForm form, string[] args)
        {
            var dir = Arg(args, "/dir=");
            try
            {
                new Installer(_ => { }).Install(dir, Options(args, dir));
                if (Has(args, "/open"))
                {
                    // Explorer starts it, so it doesn't inherit admin rights from the setup
                    using (Process.Start(new ProcessStartInfo(WindowsFiles.Explorer, "\"" + Path.Combine(dir, Game.LauncherExe) + "\"") { UseShellExecute = false })) { }
                }
                else
                    MessageDialog.Show(form, form.Text, T.Get("su_success"), Severity.Success);
            }
            catch (Exception ex)
            {
                MessageDialog.Show(form, form.Text, ex.Message, Severity.Error);
            }
            form.Close();
        }

        /// <summary>Waits up to a minute for process pid to end.</summary>
        static void WaitFor(int pid)
        {
            try
            {
                using (var p = Process.GetProcessById(pid))
                    p.WaitForExit(60000);
            }
            catch (ArgumentException) { }               // it has ended
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }

        /// <summary>/nolaa and /intros turn those off. Without them, a new install turns both on and an update keeps
        /// the launcher's saved choices.</summary>
        static InstallOptions Options(string[] args, string dir)
        {
            bool update = false, laa = true, skip = true, desktop = true, startMenu = true;
            try
            {
                update = !string.IsNullOrEmpty(dir) && Installer.IsInstalled(dir);
                if (update)
                {
                    laa = Game.Check(dir).LargeAddressAware;
                    skip = PatchSettings.IntrosHidden(dir);
                    Installer.ShortcutsNow(dir, out desktop, out startMenu);
                }
            }
            catch (Exception) { }
            // /keepshortcuts (updates from the launcher): an update leaves out the shortcuts that the player removed
            bool keep = update && Has(args, "/keepshortcuts");
            return new InstallOptions
            {
                DesktopShortcut = !Has(args, "/nodesktop") && (!keep || desktop),
                StartMenuShortcut = !Has(args, "/nostartmenu") && (!keep || startMenu),
                LargeAddressAware = laa && !Has(args, "/nolaa"),
                SkipIntro = skip && !Has(args, "/intros"),
            };
        }

        public static string OptionArgs(InstallOptions o)
        {
            return (o.DesktopShortcut ? "" : " /nodesktop") + (o.StartMenuShortcut ? "" : " /nostartmenu") +
                   (o.LargeAddressAware ? "" : " /nolaa") + (o.SkipIntro ? "" : " /intros");
        }

        static bool Has(string[] args, string flag)
        {
            return args.Any(a => string.Equals(a, flag, StringComparison.OrdinalIgnoreCase));
        }

        static string Arg(string[] args, string prefix)
        {
            var a = args.FirstOrDefault(x => x.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
            return a == null ? null : a.Substring(prefix.Length).Trim('"');
        }

        static string Quote(string a)
        {
            // a backslash at the end would take the closing quote with it
            return a.Contains(" ") ? "\"" + a + (a.EndsWith("\\") ? "\\" : "") + "\"" : a;
        }
    }
}
