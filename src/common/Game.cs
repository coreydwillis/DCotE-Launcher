// MIT License - Copyright (c) 2026 Corey Willis
using System;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace CoCHD
{
    public sealed class GameCopy
    {
        public string Dir;
        public bool Steam;
    }

    /// <summary>Paths and install discovery for Call of Cthulhu: Dark Corners of the Earth.</summary>
    public static class Game
    {
        public const string EngineDir = "Engine";
        public const string GameExe = @"Engine\CoCMainWin32.exe";
        public const string LauncherExe = @"Engine\DCotELauncher.exe";
        public const string PatchDir = "_DCoTELauncher";
        public const string LegacyPatchDir = "_CoCHD";
        public const string SetupFileName = "DCotELauncher_Setup.exe";
        public const string RegSettings = @"Software\Bethesda Softworks\Call Of Cthulhu DCoTE\Settings";

        public static string DemoDir { get; set; }

        public static bool IsGameDir(string dir)
        {
            return !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, GameExe));
        }

        public static bool IsSteamDir(string dir)
        {
            return IsGameDir(dir) &&
                   (File.Exists(Path.Combine(dir, @"Engine\steam_api.dll")) ||
                    dir.IndexOf(@"\steamapps\common\", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        public static bool IsRunning()
        {
            try
            {
                var procs = Process.GetProcessesByName("CoCMainWin32");
                bool any = procs.Length > 0;
                foreach (var p in procs) p.Dispose();
                return any;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static GameCopy OtherCopy(string currentDir)
        {
            string norm = string.IsNullOrEmpty(currentDir) ? "" : Path.GetFullPath(currentDir).TrimEnd('\\');
            string[] candidates = {
                TryRegPath(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\GOG.com\Games\1189711155", "path"),
                TryRegPath(Registry.LocalMachine, @"SOFTWARE\GOG.com\Games\1189711155", "path"),
                TryRegPath(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 22340", "InstallLocation"),
                @"C:\GOG Games\Call of Cthulhu - Dark Corners of the Earth",
                @"C:\Program Files (x86)\Steam\steamapps\common\Call of Cthulhu",
            };
            foreach (var c in candidates)
            {
                if (!IsGameDir(c)) continue;
                string full = Path.GetFullPath(c).TrimEnd('\\');
                if (string.Equals(full, norm, StringComparison.OrdinalIgnoreCase)) continue;
                return new GameCopy { Dir = full, Steam = IsSteamDir(full) };
            }
            return null;
        }

        static string TryRegPath(RegistryKey root, string subkey, string name)
        {
            try
            {
                using (var k = root.OpenSubKey(subkey))
                {
                    return k == null ? null : k.GetValue(name) as string;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }
    }

    public static class Product
    {
        public const string Name = "Dark Corners of the Earth Launcher";
        public const string Repo = "https://github.com/coreydwillis/DCotE-Launcher";
        public const string ModStudio = "https://github.com/coreydwillis/DCoTE-mods/releases/latest";
    }
}
