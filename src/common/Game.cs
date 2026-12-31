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
        public const string GogLauncherExe = @"Engine\CoCDCoTELauncher.exe";
        public const string PatchDir = "_DCoTELauncher";
        public const string BackupDir = "_DCoTELauncher_Backup";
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

        public static string FindDefaultDir()
        {
            foreach (var c in CandidateDirs())
            {
                if (IsGameDir(c))
                    return Path.GetFullPath(c).TrimEnd('\\');
            }
            return null;
        }

        static System.Collections.Generic.IEnumerable<string> CandidateDirs()
        {
            yield return TryRegPath(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\GOG.com\Games\1189711155", "path");
            yield return TryRegPath(Registry.LocalMachine, @"SOFTWARE\GOG.com\Games\1189711155", "path");
            yield return TryRegPath(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 22340", "InstallLocation");
            yield return TryRegPath(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 22340", "InstallLocation");
            yield return TryRegPath(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Bethesda Softworks\Call Of Cthulhu DCoTE", "InstallPath");
            yield return TryRegPath(Registry.LocalMachine, @"SOFTWARE\Bethesda Softworks\Call Of Cthulhu DCoTE", "InstallPath");
            yield return TryRegPath(Registry.CurrentUser, @"Software\Bethesda Softworks\Call Of Cthulhu DCoTE\Settings", "Path");

            string steamPath = TryRegPath(Registry.CurrentUser, @"Software\Valve\Steam", "SteamPath");
            if (string.IsNullOrEmpty(steamPath))
                steamPath = TryRegPath(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath");
            if (!string.IsNullOrEmpty(steamPath))
            {
                steamPath = steamPath.Replace('/', '\\').TrimEnd('\\');
                yield return Path.Combine(steamPath, @"steamapps\common\Call of Cthulhu");
                yield return Path.Combine(steamPath, @"steamapps\common\Call of Cthulhu Dark Corners of the Earth");
                string vdf = Path.Combine(steamPath, @"steamapps\libraryfolders.vdf");
                if (File.Exists(vdf))
                {
                    foreach (var line in SafeReadLines(vdf))
                    {
                        var m = System.Text.RegularExpressions.Regex.Match(line, "\"path\"\\s+\"([^\"]+)\"");
                        if (m.Success)
                        {
                            string lib = m.Groups[1].Value.Replace("\\\\", "\\").TrimEnd('\\');
                            yield return Path.Combine(lib, @"steamapps\common\Call of Cthulhu");
                            yield return Path.Combine(lib, @"steamapps\common\Call of Cthulhu Dark Corners of the Earth");
                        }
                    }
                }
            }

            foreach (var d in SafeFixedDrives())
            {
                yield return Path.Combine(d, @"GOG Games\Call of Cthulhu - DCotE");
                yield return Path.Combine(d, @"GOG Games\Call of Cthulhu - Dark Corners of the Earth");
                yield return Path.Combine(d, @"Games\Call of Cthulhu - DCotE");
                yield return Path.Combine(d, @"SteamLibrary\steamapps\common\Call of Cthulhu");
            }
            yield return @"C:\Program Files (x86)\GOG Galaxy\Games\Call of Cthulhu - DCotE";
            yield return @"C:\Program Files (x86)\GOG Galaxy\Games\Call of Cthulhu - Dark Corners of the Earth";
            yield return @"C:\Program Files (x86)\Steam\steamapps\common\Call of Cthulhu";
        }

        static string[] SafeReadLines(string path)
        {
            try { return File.ReadAllLines(path); }
            catch (Exception) { return new string[0]; }
        }

        static string[] SafeFixedDrives()
        {
            var list = new System.Collections.Generic.List<string>();
            try
            {
                foreach (var di in DriveInfo.GetDrives())
                    if (di.DriveType == DriveType.Fixed && di.IsReady) list.Add(di.RootDirectory.FullName);
            }
            catch (Exception) { }
            return list.ToArray();
        }

        public static GameCopy OtherCopy(string currentDir)
        {
            string norm = string.IsNullOrEmpty(currentDir) ? "" : Path.GetFullPath(currentDir).TrimEnd('\\');
            foreach (var c in CandidateDirs())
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

        const ushort IMAGE_FILE_MACHINE_I386 = 0x014C;
        const ushort IMAGE_FILE_LARGE_ADDRESS_AWARE = 0x0020;

        static int PeCharacteristicsOffset(byte[] pe)
        {
            if (pe == null || pe.Length < 0x40 || pe[0] != (byte)'M' || pe[1] != (byte)'Z')
                return -1;
            int peOff = BitConverter.ToInt32(pe, 0x3C);
            if (peOff < 0 || peOff + 24 > pe.Length)
                return -1;
            if (pe[peOff] != (byte)'P' || pe[peOff + 1] != (byte)'E' || pe[peOff + 2] != 0 || pe[peOff + 3] != 0)
                return -1;
            ushort machine = BitConverter.ToUInt16(pe, peOff + 4);
            if (machine != IMAGE_FILE_MACHINE_I386)
                return -1;
            return peOff + 22;
        }

        public static bool IsLargeAddressAware(byte[] pe)
        {
            int off = PeCharacteristicsOffset(pe);
            if (off < 0) return false;
            return (BitConverter.ToUInt16(pe, off) & IMAGE_FILE_LARGE_ADDRESS_AWARE) != 0;
        }

        public static bool IsLargeAddressAware(string gameDir)
        {
            try
            {
                if (string.IsNullOrEmpty(gameDir)) return false;
                string exe = Path.Combine(gameDir, GameExe);
                if (!File.Exists(exe)) return false;
                using (var fs = File.OpenRead(exe))
                {
                    var hdr = new byte[Math.Min(4096, (int)fs.Length)];
                    int n = fs.Read(hdr, 0, hdr.Length);
                    if (n < 0x40) return false;
                    return IsLargeAddressAware(hdr);
                }
            }
            catch (Exception) { return false; }
        }

        public static bool SetLargeAddressAware(string gameDir, bool on)
        {
            if (string.IsNullOrEmpty(gameDir)) return false;
            string exe = Path.Combine(gameDir, GameExe);
            if (!File.Exists(exe)) return false;
            byte[] pe = File.ReadAllBytes(exe);
            int off = PeCharacteristicsOffset(pe);
            if (off < 0) return false;
            ushort cur = BitConverter.ToUInt16(pe, off);
            ushort next = on ? (ushort)(cur | IMAGE_FILE_LARGE_ADDRESS_AWARE)
                             : (ushort)(cur & ~IMAGE_FILE_LARGE_ADDRESS_AWARE);
            if (cur == next) return true;

            string backupDir = Path.Combine(gameDir, BackupDir);
            string backupExe = Path.Combine(backupDir, "CoCMainWin32.exe");
            if (!File.Exists(backupExe))
            {
                Directory.CreateDirectory(backupDir);
                File.Copy(exe, backupExe, false);
            }

            pe[off] = (byte)(next & 0xFF);
            pe[off + 1] = (byte)((next >> 8) & 0xFF);
            // Clear PE optional header CheckSum (peOff + 88) if set, so Windows does not reject a stale checksum.
            int checksumOff = off - 22 + 88;
            if (checksumOff + 4 <= pe.Length)
            {
                pe[checksumOff] = 0;
                pe[checksumOff + 1] = 0;
                pe[checksumOff + 2] = 0;
                pe[checksumOff + 3] = 0;
            }
            File.WriteAllBytes(exe, pe);
            return true;
        }
    }

    public static class Product
    {
        public const string Name = "Dark Corners of the Earth Launcher";
        public const string Repo = "https://github.com/coreydwillis/DCotE-Launcher";
        public const string ModStudio = "https://github.com/coreydwillis/DCoTE-mods/releases/latest";
    }
}
