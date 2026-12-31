// MIT License - Copyright (c) 2026 Corey Willis
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace CoCHD
{
    /// <summary>Installs and removes DCoTE Launcher files inside a game directory.</summary>
    public static class Installer
    {
        const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\DCotELauncher";
        const string ManifestName = "installed-files.txt";
        const string ShortcutName = "Dark Corners of the Earth Launcher.lnk";
        const string StartMenuFolder = "DCoTE Launcher";

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool DeleteFileW(string path);

        public static bool IsInstalled(string gameDir)
        {
            if (string.IsNullOrEmpty(gameDir)) return false;
            try
            {
                return File.Exists(Path.Combine(gameDir, Game.PatchDir, ManifestName));
            }
            catch (Exception) { return false; }
        }

        public static void Install(string gameDir, Action<string> progress = null, bool desktopShortcut = false, bool startMenu = false)
        {
            if (string.IsNullOrEmpty(gameDir) || !Game.IsGameDir(gameDir))
                throw new InvalidOperationException("Select a valid Call of Cthulhu: Dark Corners of the Earth folder.");

            string root = Path.GetFullPath(gameDir).TrimEnd('\\');
            string rootPrefix = root + "\\";
            var installed = new List<string>();
            var asm = Assembly.GetExecutingAssembly();

            string backupDir = Path.Combine(root, Game.BackupDir);
            string origGog = Path.Combine(root, Game.GogLauncherExe);
            string backupGog = Path.Combine(backupDir, Game.GogLauncherExe);
            if (File.Exists(origGog) && !File.Exists(backupGog))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(backupGog));
                File.Copy(origGog, backupGog, false);
                if (progress != null) progress("Backed up original " + Game.GogLauncherExe);
            }

            RemoveLegacyWidescreenPlugin(root, backupDir, progress);

            foreach (string resName in asm.GetManifestResourceNames())
            {
                if (!resName.StartsWith("payload/", StringComparison.Ordinal)) continue;
                string rel = resName.Substring("payload/".Length).Replace('/', Path.DirectorySeparatorChar);
                if (string.IsNullOrEmpty(rel)) continue;

                string dest = Path.GetFullPath(Path.Combine(root, rel));
                if (!dest.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Refusing to write outside the game directory: " + rel);

                // Keep user's existing CoCHD.ini if already present
                if (rel.Equals(PatchSettings.CocHdIni, StringComparison.OrdinalIgnoreCase) && File.Exists(dest))
                {
                    installed.Add(rel);
                    if (progress != null) progress("Kept existing " + rel);
                    continue;
                }

                string parent = Path.GetDirectoryName(dest);
                if (!string.IsNullOrEmpty(parent) && !Directory.Exists(parent))
                    Directory.CreateDirectory(parent);

                using (var s = asm.GetManifestResourceStream(resName))
                {
                    if (s == null) continue;
                    using (var fs = File.Create(dest))
                        s.CopyTo(fs);
                }
                // Clear Zone.Identifier on files extracted from our own embedded resources
                try { DeleteFileW(dest + ":Zone.Identifier"); } catch (Exception) { }
                installed.Add(rel);
                if (progress != null) progress("Installed " + rel);
            }

            string patchDir = Path.Combine(root, Game.PatchDir);
            Directory.CreateDirectory(patchDir);
            File.WriteAllLines(Path.Combine(patchDir, ManifestName), installed.ToArray());

            // Copy setup executable into _DCoTELauncher for uninstall/edition switching
            try
            {
                string selfCopy = Path.Combine(patchDir, Game.SetupFileName);
                string current = Path.GetFullPath(System.Windows.Forms.Application.ExecutablePath);
                if (!string.Equals(current, Path.GetFullPath(selfCopy), StringComparison.OrdinalIgnoreCase))
                    File.Copy(current, selfCopy, true);
            }
            catch (Exception) { }

            string launcherExe = Path.Combine(root, "Engine", "DCotELauncher.exe");
            if (desktopShortcut && File.Exists(launcherExe))
            {
                string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), ShortcutName);
                CreateShortcut(lnk, launcherExe, Path.GetDirectoryName(launcherExe), "Dark Corners of the Earth Launcher");
                if (progress != null) progress("Created Desktop shortcut");
            }
            if (startMenu && File.Exists(launcherExe))
            {
                string smDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), StartMenuFolder);
                Directory.CreateDirectory(smDir);
                CreateShortcut(Path.Combine(smDir, ShortcutName), launcherExe, Path.GetDirectoryName(launcherExe), "Dark Corners of the Earth Launcher");
                string uninst = Path.Combine(patchDir, Game.SetupFileName);
                if (File.Exists(uninst))
                    CreateShortcut(Path.Combine(smDir, "Uninstall DCoTE Launcher.lnk"), uninst, patchDir, "Uninstall DCoTE Launcher", "/uninstall /dir=\"" + root + "\"");
                if (progress != null) progress("Created Start menu entries");
            }

            try
            {
                PatchSettings.Load(root).Save(root);
            }
            catch (Exception) { }

            WriteUninstallEntry(root);
        }

        public static void Uninstall(string gameDir, Action<string> progress = null)
        {
            if (string.IsNullOrEmpty(gameDir)) return;
            string root = Path.GetFullPath(gameDir).TrimEnd('\\');
            string rootPrefix = root + "\\";
            string manifest = Path.Combine(root, Game.PatchDir, ManifestName);
            if (File.Exists(manifest))
            {
                foreach (string rel in File.ReadAllLines(manifest))
                {
                    if (string.IsNullOrWhiteSpace(rel)) continue;
                    string target = Path.GetFullPath(Path.Combine(root, rel.Trim()));
                    if (!target.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase)) continue;
                    try
                    {
                        if (File.Exists(target)) File.Delete(target);
                        if (progress != null) progress("Removed " + rel.Trim());
                    }
                    catch (Exception) { }
                }
                try { File.Delete(manifest); } catch (Exception) { }
            }
            try
            {
                string backupDir = Path.Combine(root, Game.BackupDir);
                if (Directory.Exists(backupDir))
                {
                    string backupPrefix = backupDir.TrimEnd('\\') + "\\";
                    foreach (string src in Directory.GetFiles(backupDir, "*", SearchOption.AllDirectories))
                    {
                        if (!src.StartsWith(backupPrefix, StringComparison.OrdinalIgnoreCase)) continue;
                        string rel = src.Substring(backupPrefix.Length);
                        string targetRel = rel.StartsWith("pcvideo\\", StringComparison.OrdinalIgnoreCase)
                            ? Path.Combine("Development", rel)
                            : rel;
                        string dst = Path.GetFullPath(Path.Combine(root, targetRel));
                        if (!dst.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase)) continue;
                        Directory.CreateDirectory(Path.GetDirectoryName(dst));
                        File.Copy(src, dst, true);
                        if (progress != null) progress("Restored original " + targetRel);
                    }
                    Directory.Delete(backupDir, true);
                }
            }
            catch (Exception) { }
            try
            {
                string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), ShortcutName);
                if (File.Exists(desktopLnk)) File.Delete(desktopLnk);
                string smDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), StartMenuFolder);
                if (Directory.Exists(smDir)) Directory.Delete(smDir, true);
            }
            catch (Exception) { }
            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
            }
            catch (Exception) { }
        }

        static void CreateShortcut(string lnkPath, string targetPath, string workDir, string description, string arguments = "")
        {
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return;
                dynamic shell = Activator.CreateInstance(shellType);
                dynamic shortcut = shell.CreateShortcut(lnkPath);
                shortcut.TargetPath = targetPath;
                shortcut.WorkingDirectory = workDir;
                shortcut.Description = description;
                shortcut.Arguments = arguments ?? "";
                shortcut.Save();
            }
            catch (Exception) { }
        }

        static void RemoveLegacyWidescreenPlugin(string root, string backupDir, Action<string> progress)
        {
            const string rel = @"Engine\scripts\CallOfCthulhu.WidescreenFix.asi";
            const string bundledSha256 = "72AB2F28A0F69C188895AC9B13F1715F3E5817F805410F242B199D0A984BBC0F";
            try
            {
                string src = Path.Combine(root, rel);
                if (!File.Exists(src)) return;
                string hash;
                using (var sha = System.Security.Cryptography.SHA256.Create())
                using (var stream = File.OpenRead(src))
                    hash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
                if (!string.Equals(hash, bundledSha256, StringComparison.OrdinalIgnoreCase))
                {
                    if (progress != null) progress("Kept modified " + Path.GetFileName(rel));
                    return;
                }
                string dst = Path.Combine(backupDir, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(dst));
                if (!File.Exists(dst)) File.Copy(src, dst, false);
                File.Delete(src);
                if (progress != null) progress("Backed up and removed conflicting " + Path.GetFileName(rel));
            }
            catch (Exception) { }
        }

        static void WriteUninstallEntry(string gameDir)
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
                {
                    if (k == null) return;
                    string setup = Path.Combine(gameDir, Game.PatchDir, Game.SetupFileName);
                    k.SetValue("DisplayName", "DCoTE Launcher");
                    k.SetValue("DisplayVersion", Version.Text);
                    k.SetValue("Publisher", "Corey Willis");
                    k.SetValue("InstallLocation", gameDir);
                    k.SetValue("UninstallString", "\"" + setup + "\" /uninstall /dir=\"" + gameDir.TrimEnd('\\') + "\"");
                    k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                }
            }
            catch (Exception) { }
        }
    }
}
