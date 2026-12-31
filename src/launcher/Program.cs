// MIT License - Copyright (c) 2026 Corey Willis
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CoCHD
{
    static class Program
    {
        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        public static bool Simple { get; private set; }
        public static bool Editions { get; private set; }

        [STAThread]
        static void Main(string[] args)
        {
            string gameDir = null, snapshot = null, lang = null, theme = null;
            foreach (var a in args)
            {
                if (a.Equals("/simple", StringComparison.OrdinalIgnoreCase)) Simple = true;
                else if (a.Equals("/editions", StringComparison.OrdinalIgnoreCase)) Editions = true;
                else if (a.StartsWith("/demo=", StringComparison.OrdinalIgnoreCase))
                {
                    Game.DemoDir = a.Substring(6).Trim('"');
                    gameDir = Game.DemoDir;
                }
                else if (a.StartsWith("/dir=", StringComparison.OrdinalIgnoreCase)) gameDir = a.Substring(5).Trim('"');
                else if (a.StartsWith("/snapshot=", StringComparison.OrdinalIgnoreCase)) snapshot = a.Substring(10).Trim('"');
                else if (a.StartsWith("/lang=", StringComparison.OrdinalIgnoreCase)) lang = a.Substring(6).Trim('"');
                else if (a.StartsWith("/theme=", StringComparison.OrdinalIgnoreCase)) theme = a.Substring(7).Trim('"');
            }

            if (string.IsNullOrEmpty(gameDir))
            {
                string exeDir = Path.GetDirectoryName(Application.ExecutablePath);
                if (!string.IsNullOrEmpty(exeDir))
                {
                    string parent = Path.GetDirectoryName(exeDir);
                    if (Game.IsGameDir(parent)) gameDir = parent;
                    else if (Game.IsGameDir(exeDir)) gameDir = exeDir;
                }
            }
            if (!string.IsNullOrEmpty(lang))
            {
                T.Lang = lang;
            }
            else if (!string.IsNullOrEmpty(gameDir))
            {
                string savedLang = IniDoc.Load(Path.Combine(gameDir, PatchSettings.CocHdIni)).Get("Launcher", "Language", "");
                if (!string.IsNullOrWhiteSpace(savedLang)) T.Lang = savedLang.Trim();
            }

            try { SetProcessDPIAware(); } catch (Exception) { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Theme.ScaleToDpi();
            Theme.SetDark(!string.Equals(theme, "light", StringComparison.OrdinalIgnoreCase));

            using (var form = new LauncherForm(gameDir ?? "", snapshot))
                Application.Run(form);
        }
    }
}
