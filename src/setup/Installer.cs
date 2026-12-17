using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace CoCHD
{
    class InstallOptions
    {
        public bool DesktopShortcut = true;
        public bool StartMenuShortcut = true;
        public bool LargeAddressAware = true;
        public bool SkipIntro = true;
    }

    /// <summary>Install / uninstall. Every step logs; any exception aborts before the next step.</summary>
    class Installer
    {
        const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\DCoTELauncher";
        const string LegacyUninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\CoCDCotEHDPatch";
        public const string ShortcutName = Product.Name + ".lnk";
        // both versions can be installed, so the Steam version's shortcuts and Apps & Features entry have their own names
        const string SteamSuffix = " (Steam)";
        static string ShortcutFor(bool steam) { return steam ? Product.Name + SteamSuffix + ".lnk" : ShortcutName; }
        static string UninstallKeyFor(bool steam) { return steam ? UninstallKey + "Steam" : UninstallKey; }
        static string LegacyUninstallKeyFor(bool steam) { return steam ? LegacyUninstallKey + "Steam" : LegacyUninstallKey; }
        // the shortcut's earlier names (HD Patch 1.3.4 and earlier, Complete Launcher 1.4.0): removed on update and uninstall
        static readonly string[] OldShortcutNames = { "Call of Cthulhu - HD Launcher.lnk", "Dark Corners of the Earth Complete Launcher.lnk" };
        // start menu entries that run the uninstaller (every language, old and new names, so any of them is removed again)
        static readonly string[] UninstallShortcuts = T.All("lnk_uninstall").SelectMany(n => new[] { n + ".lnk", n + SteamSuffix + ".lnk" }).Concat(new[]
        {
            "Dark Corners of the Earth Complete Launcher entfernen.lnk", "Uninstall Dark Corners of the Earth Complete Launcher.lnk",
            "Call of Cthulhu – HD Patch entfernen.lnk", "Call of Cthulhu - Remove HD Patch.lnk",
        }).Distinct().ToArray();
        const string Resource = "payload/";
        static readonly string[] LegacySetupFiles = { "CoCLauncher_Setup.exe", "CoCHD_Setup.exe" };

        // files of the game the patch replaces or changes; backed up before the first install
        static readonly string[] Replaced = { Game.GogLauncherExe, Game.Exe, @"Engine\dinput8.dll" };
        // files the patch adds (removed again on uninstall, unless restored from the backup)
        static readonly string[] Added =
        {
            @"Engine\dinput8.dll", @"Engine\scripts\CoCHD.asi", @"Engine\scripts\CoCHD.ini", @"Engine\scripts\CoCHD.log",
            Game.LauncherExe, ShortcutName, ShortcutFor(true),
            "Call of Cthulhu - HD Launcher.lnk", "Dark Corners of the Earth Complete Launcher.lnk",
        };
        const string MovementPackManifest = @"mods\ModPacks\dcote-launcher-fast-as-fuck\modpack.json";
        const string EnemyPackManifest = @"mods\ModPacks\dcote-launcher-snail-mail\modpack.json";

        /// <summary>Deletes a built-in pack on uninstall. A copy the player has edited stays.</summary>
        void RemoveBuiltInPack(string dir, string name)
        {
            var path = Path.Combine(dir, name);
            if (!File.Exists(path))
                return;
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(Resource + name.Replace('\\', '/')))
            using (var ms = new MemoryStream())
            {
                s.CopyTo(ms);
                if (!File.ReadAllBytes(path).SequenceEqual(ms.ToArray()))
                    return;
            }
            Delete(path);
            Trees.DeleteEmpty(Path.GetDirectoryName(path), dir);
        }

        static bool KeepExistingPayload(string relative, string path)
        {
            if (!File.Exists(path))
                return false;
            if (string.Equals(relative, PatchSettings.CocHdIni, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(relative, EnemyPackManifest, StringComparison.OrdinalIgnoreCase))
                return true;
            if (!string.Equals(relative, MovementPackManifest, StringComparison.OrdinalIgnoreCase))
                return false;

            // Update the unmodified packs of the 2.5x preview and of 0.5.1 (all speeds 5x). Keep any player-edited copy.
            string[] oldHashes =
            {
                "A6F9D05D115C0ECAAA9729E6A2FC299539DA98EA42753A41AD8F9148F93BA10B",
                "77748EDB4AC3E69FFB3CE406E09DA516137D035B64746965484D8342E1C789AE",
            };
            string manifest = File.ReadAllText(path).Replace("\r\n", "\n").TrimEnd();
            using (var sha = SHA256.Create())
                return !oldHashes.Contains(BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(manifest))).Replace("-", ""));
        }

        readonly Action<string> log;
        public Installer(Action<string> log) { this.log = log; }

        public static bool IsInstalled(string dir)
        {
            if (dir == null)
                return false;
            return (Directory.Exists(Path.Combine(dir, Game.BackupDir)) &&
                    File.Exists(Path.Combine(dir, Game.BackupDir, Game.GogLauncherExe))) ||
                   (Directory.Exists(Path.Combine(dir, Game.LegacyBackupDir)) &&
                    File.Exists(Path.Combine(dir, Game.LegacyBackupDir, Game.GogLauncherExe)));
        }

        /// <summary>Moves legacy _HDPatch and _HDPatch_Backup folders into _DCoTELauncher / _DCoTELauncher_Backup.</summary>
        void MigrateLegacyDirs(string dir)
        {
            MoveOrMergeDir(Path.Combine(dir, Game.LegacyBackupDir), Path.Combine(dir, Game.BackupDir));
            MoveOrMergeDir(Path.Combine(dir, Game.LegacyPatchDir), Path.Combine(dir, Game.PatchDir));
        }

        static void MoveOrMergeDir(string legacy, string current)
        {
            if (!Directory.Exists(legacy))
                return;
            if (!Directory.Exists(current))
            {
                try
                {
                    Directory.Move(legacy, current);
                    return;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            Directory.CreateDirectory(current);
            foreach (var file in Directory.GetFiles(legacy, "*", SearchOption.AllDirectories))
            {
                var rel = file.Substring(legacy.Length).TrimStart('\\', '/');
                var dst = Path.Combine(current, rel);
                if (!File.Exists(dst))
                {
                    try
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(dst));
                        File.Copy(file, dst, false);
                    }
                    catch (Exception) { }
                }
            }
            try { Directory.Delete(legacy, true); }
            catch (Exception) { }
        }

        // ---- install ---------------------------------------------------------------------------------

        public void Install(string dir, InstallOptions o)
        {
            if (Game.IsRunning())
                throw new InvalidOperationException(T.Get("err_running"));
            var check = Game.Check(dir);
            if (!check.Ok)
                throw new InvalidOperationException(T.Get("err_check") + "\n" + string.Join("\n", check.Problems));
            bool update = IsInstalled(dir);
            MigrateLegacyDirs(dir);

            // 1. back up the GOG originals (only once: on an update the backup already holds them)
            var backup = Path.Combine(dir, Game.BackupDir);
            if (!update)
            {
                if (!File.Exists(Path.Combine(dir, Game.GogLauncherExe)))
                    throw new FileNotFoundException(T.Get("chk_missing", Game.GogLauncherExe));
                // Steam's exe is never changed, and Steam may replace it: no copy of it
                foreach (var name in Replaced.Where(n => !check.Steam || n != Game.Exe))
                    BackUp(dir, backup, name);
                log(T.Get("log_backup", backup));
            }
            else
            {
                log(T.Get("log_update"));
            }

            // Remove the bundled ThirteenAG Call of Cthulhu plugin from older launcher installs.
            // It crashes at high back-buffer resolutions; only remove the exact bundled binary.
            RemoveLegacyWidescreenPlugin(dir);

            // 2. payload: Engine\... into the game, doc\... into _DCoTELauncher, DCoTE-mods\... (dcotemod.exe,
            //    which the launcher runs for mod packs that edit level scripts) into _DCoTELauncher\DCoTE-mods
            // migrate any existing packs from the old <game>\ModPacks folder into mods\ModPacks
            try { new DCoTEMods.Packs.ModLibrary(dir); }
            catch (Exception ex) { log(ex.Message); }
            var asm = Assembly.GetExecutingAssembly();
            var gogResource = Resource + Game.GogLauncherExe.Replace('\\', '/');
            // Install the target before replacing GOG's entry point with the forwarder.
            var resources = asm.GetManifestResourceNames().Where(r => r.StartsWith(Resource))
                .OrderBy(r => r == gogResource).ThenBy(r => r);
            foreach (var res in resources)
            {
                var rel = res.Substring(Resource.Length).Replace('/', '\\');
                string target = rel.StartsWith(@"doc\") ? Path.Combine(dir, Game.PatchDir, rel.Substring(4))
                    : rel.StartsWith(@"DCoTE-mods\") ? Path.Combine(dir, Game.PatchDir, rel)
                    : Path.Combine(dir, rel);
                if (KeepExistingPayload(rel, target))
                {
                    log(T.Get("log_keep", rel));
                    continue;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                using (var s = asm.GetManifestResourceStream(res))
                using (var ms = new MemoryStream())
                {
                    s.CopyTo(ms);
                    FileUtil.WriteAtomic(target, ms.ToArray());
                }
                Unblock(target);
                log(T.Get("log_copy", rel));
            }

            // 3. Large Address Aware: one header bit of the exe (the original is in the backup)
            var exe = Path.Combine(dir, Game.Exe);
            var bytes = File.ReadAllBytes(exe);
            if (!check.Steam && o.LargeAddressAware != Game.IsLargeAddressAware(bytes) && Game.SetLargeAddressAware(bytes, o.LargeAddressAware))
            {
                FileUtil.WriteAtomic(exe, bytes);
                if (o.LargeAddressAware)
                    log(T.Get("log_laa"));
            }

            // 4. the game's own settings: a fresh install starts with the patch's defaults
            if (!update)
            {
                bool subtitles = PatchSettings.SubtitlesOn(GameOptions.Load().Subtitles);
                string language = null;
                using (var k = Registry.CurrentUser.OpenSubKey(Game.RegSettings))
                {
                    if (k != null)
                    {
                        language = k.GetValue("Language") as string;
                    }
                }
                if (string.IsNullOrEmpty(language))
                {
                    var ui = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
                    language = ui == "de" ? "Deutsch" : ui == "fr" ? "Francais" : "English";
                }
                PatchSettings.WriteRegistry("auto", 4, subtitles, language);
                log(T.Get("log_registry"));
            }

            // 5. intro videos: a new install skips the recommended ones; an update keeps the launcher's choice
            if (!o.SkipIntro)
                PatchSettings.SetIntrosHidden(dir, false);
            else if (!update)
            {
                PatchSettings.SetHiddenIntros(dir, PatchSettings.RecommendedSkips);
                log(T.Get("log_intro"));
            }
            else
                PatchSettings.SetHiddenIntros(dir, PatchSettings.HiddenIntros(dir));

            // 6. uninstaller copy, shortcuts, Apps & Features entry
            var self = Assembly.GetExecutingAssembly().Location;
            var copy = Path.Combine(dir, Game.PatchDir, Game.SetupFileName);
            Directory.CreateDirectory(Path.GetDirectoryName(copy));
            if (!string.Equals(Path.GetFullPath(self), Path.GetFullPath(copy), StringComparison.OrdinalIgnoreCase))
                FileUtil.WriteAtomic(copy, File.ReadAllBytes(self));
            var launcher = Path.Combine(dir, Game.LauncherExe);
            var icon = launcher;      // the launcher's own icon, not the game's
            var engine = Path.Combine(dir, Game.EngineDir);
            // shortcuts under the old names give way to the new ones
            foreach (var old in OldShortcutNames)
            {
                DeleteShortcut(Path.Combine(dir, old), dir);
                DeleteShortcut(Path.Combine(StartMenuDir(), old), dir);
                DeleteShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), old), dir);
            }
            foreach (var name in UninstallShortcuts)
                DeleteShortcut(Path.Combine(StartMenuDir(), name), dir);
            Shortcut.Create(Path.Combine(dir, ShortcutFor(check.Steam)), launcher, engine, icon);
            if (o.StartMenuShortcut)
            {
                Shortcut.Create(Path.Combine(StartMenuDir(), ShortcutFor(check.Steam)), launcher, engine, icon);
                Shortcut.Create(Path.Combine(StartMenuDir(), T.Get("lnk_uninstall") + (check.Steam ? SteamSuffix : "") + ".lnk"), copy, dir, icon, "/uninstall");
            }
            else
                DeleteShortcut(Path.Combine(StartMenuDir(), ShortcutFor(check.Steam)), dir);
            var desktopLink = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), ShortcutFor(check.Steam));
            if (o.DesktopShortcut)
                Shortcut.Create(desktopLink, launcher, engine, icon);
            else
                DeleteShortcut(desktopLink, dir);
            log(T.Get("log_shortcuts"));
            Register(dir, check.Steam);
            RemoveLegacyLauncher(dir);
            foreach (var name in LegacySetupFiles)
            {
                var old = Path.Combine(dir, Game.PatchDir, name);
                if (!string.Equals(Path.GetFullPath(self), Path.GetFullPath(old), StringComparison.OrdinalIgnoreCase))
                    Delete(old);
            }
            log(T.Get("log_done"));
        }

        void RemoveLegacyLauncher(string dir)
        {
            var path = Path.Combine(dir, Game.LegacyLauncherExe);
            if (!File.Exists(path))
                return;
            string assembly;
            try { assembly = AssemblyName.GetAssemblyName(path).Name; }
            catch (BadImageFormatException) { return; }
            catch (FileLoadException) { return; }
            if (string.Equals(assembly, Path.GetFileNameWithoutExtension(path), StringComparison.OrdinalIgnoreCase))
                Delete(path);
        }

        void RemoveLegacyWidescreenPlugin(string dir)
        {
            const string relative = @"Engine\scripts\CallOfCthulhu.WidescreenFix.asi";
            const string bundledSha256 = "72AB2F28A0F69C188895AC9B13F1715F3E5817F805410F242B199D0A984BBC0F";
            string path = Path.Combine(dir, relative);
            if (!File.Exists(path)) return;
            using (var sha = System.Security.Cryptography.SHA256.Create())
            using (var stream = File.OpenRead(path))
            {
                string hash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
                if (!string.Equals(hash, bundledSha256, StringComparison.OrdinalIgnoreCase))
                {
                    log("kept modified legacy widescreen plugin");
                    return;
                }
            }
            File.Delete(path);
            log("removed legacy widescreen plugin (replaced by CoCHD hooks)");
        }

        static void BackUp(string dir, string backup, string name)
        {
            var src = Path.Combine(dir, name);
            if (!File.Exists(src))
                return;
            var dst = Path.Combine(backup, name);
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            File.Copy(src, dst, true);
        }

        /// <summary>Which of this copy's own shortcuts are there now, on the desktop and in the Start menu.</summary>
        public static void ShortcutsNow(string dir, out bool desktop, out bool startMenu)
        {
            var name = ShortcutFor(Game.Check(dir).Steam);
            desktop = File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), name));
            startMenu = File.Exists(Path.Combine(StartMenuDir(), name));
        }

        static string StartMenuDir()
        {
            return Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        }

        static void Register(string dir, bool steam)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(UninstallKeyFor(steam)))
            {
                k.SetValue("DisplayName", Product.Name + (steam ? SteamSuffix : ""));
                k.SetValue("DisplayVersion", Version.Text);
                k.SetValue("Publisher", "Corey Willis");
                k.SetValue("InstallLocation", dir);
                k.SetValue("DisplayIcon", Path.Combine(dir, Game.LauncherExe));
                k.SetValue("UninstallString", "\"" + Path.Combine(dir, Game.PatchDir, Game.SetupFileName) + "\" /uninstall");
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                k.SetValue("EstimatedSize", 4000, RegistryValueKind.DWord);
            }
            foreach (var legacyKey in new[] { LegacyUninstallKeyFor(false), LegacyUninstallKeyFor(true) })
                if (RegisteredFor(legacyKey, dir))
                    Registry.CurrentUser.DeleteSubKeyTree(legacyKey, false);
        }

        // ---- uninstall -------------------------------------------------------------------------------

        // Clear applied changes and the build cache. Leave the player's mod library in place.
        void RemoveModPacks(string dir)
        {
            try { new DCoTEMods.Packs.ModLibrary(dir).Clear(); }
            catch (Exception ex) { log(ex.Message); }
            var packs = Path.Combine(dir, DCoTEMods.Packs.ModLibrary.PacksFolder);
            if (!Directory.Exists(packs))
                return;
            var cache = Path.Combine(packs, ".cache");
            if (Directory.Exists(cache))
                Directory.Delete(cache, true);
            if (!Directory.EnumerateFileSystemEntries(packs).Any())
                Directory.Delete(packs);
        }

        public void Uninstall(string dir)
        {
            if (Game.IsRunning())
                throw new InvalidOperationException(T.Get("err_running"));
            if (!IsInstalled(dir))
                throw new InvalidOperationException(T.Get("err_nobackup"));
            MigrateLegacyDirs(dir);
            var backup = Path.Combine(dir, Game.BackupDir);

            // intro videos come back first: they live in the backup folder
            PatchSettings.SetIntrosHidden(dir, false);
            foreach (var name in Added)
                Delete(Path.Combine(dir, name));
            RemoveLegacyLauncher(dir);
            RemoveLegacyWidescreenPlugin(dir);
            RemoveModPacks(dir);
            foreach (var name in new[] { MovementPackManifest, EnemyPackManifest })
                RemoveBuiltInPack(dir, name);
            // the launcher's copies of the Czech dub and (up to 0.4.22) of a texture pack, and the ReShade files it added (its list is in _DCoTELauncher)
            Trees.Delete(Path.Combine(dir, @"mods\.VoicePacks"));
            Trees.Delete(Path.Combine(dir, @"mods\.TexturePacks"));
            new ReShade(dir).Uninstall();
            foreach (var name in Replaced)
            {
                var b = Path.Combine(backup, name);
                if (File.Exists(b))
                {
                    CopyRetrying(b, Path.Combine(dir, name));
                    log(T.Get("log_restore", name));
                }
            }
            var scripts = Path.Combine(dir, @"Engine\scripts");
            if (Directory.Exists(scripts) && !Directory.EnumerateFileSystemEntries(scripts).Any())
                Directory.Delete(scripts);
            // shortcuts and the Apps & Features entry are shared by name: only remove them when they belong to this folder
            foreach (var lnk in new[] { ShortcutName, ShortcutFor(true) }.Concat(OldShortcutNames))
            {
                DeleteShortcut(Path.Combine(StartMenuDir(), lnk), dir);
                DeleteShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), lnk), dir);
            }
            foreach (var name in UninstallShortcuts)
                DeleteShortcut(Path.Combine(StartMenuDir(), name), dir);
            Directory.Delete(backup, true);
            foreach (var patch in new[] { Path.Combine(dir, Game.PatchDir), Path.Combine(dir, Game.LegacyPatchDir) })
            {
                try
                {
                    if (Directory.Exists(patch))
                        Directory.Delete(patch, true);
                }
                catch (Exception ex)
                {
                    // only the folder of a still-running uninstaller copy can be locked; the game is clean
                    log(T.Get("log_leftover", patch, ex.Message));
                }
            }
            foreach (var key in new[] { UninstallKeyFor(false), UninstallKeyFor(true), LegacyUninstallKeyFor(false), LegacyUninstallKeyFor(true) })
                if (RegisteredFor(key, dir))
                    Registry.CurrentUser.DeleteSubKeyTree(key, false);
            // what the launcher keeps for itself (quotes, start profile), unless it's still installed for the other version
            if (!new[] { UninstallKeyFor(false), UninstallKeyFor(true), LegacyUninstallKeyFor(false), LegacyUninstallKeyFor(true) }.Any(key => { using (var k = Registry.CurrentUser.OpenSubKey(key)) return k != null; }))
                try { Trees.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DCoTE Launcher")); }
                catch (Exception) { }
            log(T.Get("log_uninstalled"));
        }

        /// <summary>The launcher that started the uninstall may still be closing: give it a few seconds.</summary>
        static void CopyRetrying(string from, string to)
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    File.Copy(from, to, true);
                    return;
                }
                catch (IOException)
                {
                    if (attempt >= 25)
                        throw;
                    System.Threading.Thread.Sleep(200);
                }
            }
        }

        void DeleteShortcut(string lnk, string dir)
        {
            if (File.Exists(lnk) && IsInside(Shortcut.Target(lnk), dir))
                Delete(lnk);
        }

        static bool RegisteredFor(string key, string dir)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(key))
                return k != null && IsInside(k.GetValue("InstallLocation") as string, dir);
        }

        static bool IsInside(string path, string dir)
        {
            if (string.IsNullOrEmpty(path))
                return false;
            var root = Path.GetFullPath(dir).TrimEnd('\\') + '\\';
            return (Path.GetFullPath(path).TrimEnd('\\') + '\\').StartsWith(root, StringComparison.OrdinalIgnoreCase);
        }

        void Delete(string path)
        {
            if (File.Exists(path))
            {
                File.SetAttributes(path, FileAttributes.Normal);
                File.Delete(path);
                log(T.Get("log_delete", Path.GetFileName(path)));
            }
        }

        // ---- helpers ---------------------------------------------------------------------------------

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern bool DeleteFile(string path);

        /// <summary>Drop the "downloaded from the internet" mark so Windows loads the DLLs without prompts.</summary>
        static void Unblock(string path)
        {
            DeleteFile(path + ":Zone.Identifier");
        }

        public static bool CanWrite(string dir)
        {
            try
            {
                var probe = Path.Combine(dir, Game.EngineDir, "_dcotelauncher_write_test.tmp");
                File.WriteAllText(probe, "x");
                File.Delete(probe);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool IsElevated()
        {
            using (var id = WindowsIdentity.GetCurrent())
                return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }
    }

    static class Shortcut
    {
        public static void Create(string lnk, string target, string workDir, string icon, string arguments = "")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(lnk));
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            dynamic shell = Activator.CreateInstance(shellType);
            try
            {
                dynamic sc = shell.CreateShortcut(lnk);
                sc.TargetPath = target;
                sc.Arguments = arguments;
                sc.WorkingDirectory = workDir;
                sc.IconLocation = icon + ",0";
                sc.Description = Product.Name;
                sc.Save();
                Marshal.FinalReleaseComObject(sc);
            }
            finally
            {
                Marshal.FinalReleaseComObject(shell);
            }
        }

        public static string Target(string lnk)
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            try
            {
                dynamic sc = shell.CreateShortcut(lnk);
                string target = sc.TargetPath;
                Marshal.FinalReleaseComObject(sc);
                return target;
            }
            finally
            {
                Marshal.FinalReleaseComObject(shell);
            }
        }
    }
}
