// MIT License - Copyright (c) 2026 Corey Willis
// Clean-room entry point replacing Engine\CoCDCoTELauncher.exe so Steam and GOG Galaxy
// open Engine\DCotELauncher.exe instead of the original Bethesda launcher.
using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace CoCHD
{
    static class LauncherForwarder
    {
        [STAThread]
        static int Main()
        {
            try
            {
                string engineDir = AppDomain.CurrentDomain.BaseDirectory;
                string launcher = Path.Combine(engineDir, "DCotELauncher.exe");
                if (!File.Exists(launcher))
                {
                    MessageBox.Show("DCotELauncher.exe was not found in:\n" + engineDir,
                        "Dark Corners of the Earth Launcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return 1;
                }
                using (Process.Start(new ProcessStartInfo(launcher, StripArgv0(Environment.CommandLine))
                {
                    WorkingDirectory = engineDir,
                    UseShellExecute = false,
                })) { }
                return 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Dark Corners of the Earth Launcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }

        static string StripArgv0(string cmdLine)
        {
            if (string.IsNullOrEmpty(cmdLine)) return "";
            int i = 0;
            while (i < cmdLine.Length && char.IsWhiteSpace(cmdLine[i])) i++;
            bool inQuotes = false;
            for (; i < cmdLine.Length; i++)
            {
                char c = cmdLine[i];
                if (c == '"') inQuotes = !inQuotes;
                else if (!inQuotes && char.IsWhiteSpace(c)) break;
            }
            return cmdLine.Substring(i).TrimStart();
        }
    }
}
