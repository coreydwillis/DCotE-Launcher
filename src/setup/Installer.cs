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

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool DeleteFileW(string path);

        public static void Install(string gameDir, Action<string> progress = null)
        {
            if (string.IsNullOrEmpty(gameDir) || !Game.IsGameDir(gameDir))
                throw new InvalidOperationException("Select a valid Call of Cthulhu: Dark Corners of the Earth folder.");

            string root = Path.GetFullPath(gameDir).TrimEnd('\\');
            string rootPrefix = root + "\\";
            var installed = new List<string>();
            var asm = Assembly.GetExecutingAssembly();

            foreach (string resName in asm.GetManifestResourceNames())
            {
                if (!resName.StartsWith("payload/", StringComparison.Ordinal)) continue;
                string rel = resName.Substring("payload/".Length).Replace('/', Path.DirectorySeparatorChar);
                if (string.IsNullOrEmpty(rel)) continue;

                // Keep user's existing CoCHD.ini if already present
                string dest = Path.GetFullPath(Path.Combine(root, rel));
                if (!dest.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Refusing to write outside the game directory: " + rel);

                if (rel.Equals(PatchSettings.CocHdIni, StringComparison.OrdinalIgnoreCase) && File.Exists(dest))
                {
                    installed.Add(rel);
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
                if (progress != null) progress(rel);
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
                        if (progress != null) progress(rel.Trim());
                    }
                    catch (Exception) { }
                }
                try { File.Delete(manifest); } catch (Exception) { }
            }
            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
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
