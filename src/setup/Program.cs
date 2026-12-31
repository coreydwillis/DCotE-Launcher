// MIT License - Copyright (c) 2026 Corey Willis
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace CoCHD
{
    static class Program
    {
        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            string dir = null, snapshot = null, theme = null;
            bool uninstall = false, fromTemp = false, silent = false, openAfter = false, keepShortcuts = false;
            int waitPid = 0;

            foreach (var a in args)
            {
                if (a.Equals("/uninstall", StringComparison.OrdinalIgnoreCase)) uninstall = true;
                else if (a.Equals("/fromtemp", StringComparison.OrdinalIgnoreCase)) fromTemp = true;
                else if (a.Equals("/install", StringComparison.OrdinalIgnoreCase)) silent = true;
                else if (a.Equals("/open", StringComparison.OrdinalIgnoreCase)) openAfter = true;
                else if (a.Equals("/keepshortcuts", StringComparison.OrdinalIgnoreCase)) keepShortcuts = true;
                else if (a.StartsWith("/waitpid=", StringComparison.OrdinalIgnoreCase)) int.TryParse(a.Substring(9), out waitPid);
                else if (a.StartsWith("/dir=", StringComparison.OrdinalIgnoreCase)) dir = a.Substring(5).Trim('"');
                else if (a.StartsWith("/demo=", StringComparison.OrdinalIgnoreCase)) { Game.DemoDir = a.Substring(6).Trim('"'); dir = Game.DemoDir; }
                else if (a.StartsWith("/snapshot=", StringComparison.OrdinalIgnoreCase)) snapshot = a.Substring(10).Trim('"');
                else if (a.StartsWith("/theme=", StringComparison.OrdinalIgnoreCase)) theme = a.Substring(7).Trim('"');
                else if (a.StartsWith("/lang=", StringComparison.OrdinalIgnoreCase)) T.Lang = a.Substring(6).Trim('"');
            }

            if (waitPid > 0)
            {
                try
                {
                    using (var proc = Process.GetProcessById(waitPid))
                        proc.WaitForExit(30000);
                }
                catch (Exception) { }
            }

            if (uninstall && !fromTemp && !silent && string.IsNullOrEmpty(snapshot))
            {
                // Copy self into a unique per-run temp directory so the game folder copy can be removed safely
                string tempDir = Path.Combine(Path.GetTempPath(), "dcote-uninst-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(tempDir);
                string tempExe = Path.Combine(tempDir, Path.GetFileName(Application.ExecutablePath));
                File.Copy(Application.ExecutablePath, tempExe, true);
                var sb = new StringBuilder("/uninstall /fromtemp");
                if (!string.IsNullOrEmpty(dir)) sb.Append(" ").Append(Quote("/dir=" + dir.TrimEnd('\\')));
                Process.Start(new ProcessStartInfo(tempExe, sb.ToString()) { UseShellExecute = false });
                return;
            }

            if (silent && !uninstall)
            {
                if (!string.IsNullOrEmpty(dir))
                {
                    Installer.Install(dir, null, !keepShortcuts, !keepShortcuts);
                    if (openAfter)
                    {
                        string launcherExe = Path.Combine(dir, "Engine", "DCotELauncher.exe");
                        if (File.Exists(launcherExe))
                        {
                            try
                            {
                                Process.Start(new ProcessStartInfo(launcherExe)
                                {
                                    WorkingDirectory = Path.GetDirectoryName(launcherExe),
                                    UseShellExecute = false,
                                });
                            }
                            catch (Exception) { }
                        }
                    }
                }
                return;
            }

            if (fromTemp && uninstall && !string.IsNullOrEmpty(dir) && silent)
            {
                Installer.Uninstall(dir);
                ScheduleSelfDeleteIfInTemp();
                return;
            }

            try { SetProcessDPIAware(); } catch (Exception) { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Theme.ScaleToDpi();
            Theme.SetDark(!string.Equals(theme, "light", StringComparison.OrdinalIgnoreCase));

            if (string.IsNullOrEmpty(dir))
                dir = Game.FindDefaultDir();

            using (var form = new SetupForm(dir, uninstall, snapshot))
                Application.Run(form);

            if (fromTemp) ScheduleSelfDeleteIfInTemp();
        }

        static void ScheduleSelfDeleteIfInTemp()
        {
            string exe = Path.GetFullPath(Application.ExecutablePath);
            string tempRoot = Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\') + "\\";
            // Never self-delete unless actually running from inside %TEMP%
            if (!exe.StartsWith(tempRoot, StringComparison.OrdinalIgnoreCase)) return;
            string cmd = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe");
            string ping = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "ping.exe");
            if (!File.Exists(cmd) || !File.Exists(ping)) return;
            string dir = Path.GetDirectoryName(exe);
            string line = "/d /c " + Quote(ping) + " 127.0.0.1 -n 3 >nul & del /f /q " + Quote(exe) + " & rmdir /q " + Quote(dir);
            try
            {
                Process.Start(new ProcessStartInfo(cmd, line)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden,
                });
            }
            catch (Exception) { }
        }

        /// <summary>Windows CRT-safe argument quoting (escapes trailing backslashes and embedded quotes).</summary>
        public static string Quote(string arg)
        {
            if (arg == null) return "\"\"";
            if (arg.Length > 0 && arg.IndexOfAny(new[] { ' ', '\t', '\n', '\v', '"' }) < 0) return arg;
            var sb = new StringBuilder();
            sb.Append('"');
            int slashes = 0;
            foreach (char c in arg)
            {
                if (c == '\\') slashes++;
                else if (c == '"') { sb.Append('\\', slashes * 2 + 1).Append('"'); slashes = 0; }
                else { if (slashes > 0) { sb.Append('\\', slashes); slashes = 0; } sb.Append(c); }
            }
            if (slashes > 0) sb.Append('\\', slashes * 2);
            sb.Append('"');
            return sb.ToString();
        }
    }
}
