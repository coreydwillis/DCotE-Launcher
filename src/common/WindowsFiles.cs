using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

// Windows DLLs come from Windows' own folder, never from the one this program is in (the setup runs from Downloads).
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace CoCHD
{
    /// <summary>Starts programs of Windows by their full path. By name alone, a file next to ours could be started instead.</summary>
    static class WindowsFiles
    {
        public static string Explorer { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"); } }

        public static string System(string name) { return Path.Combine(Environment.SystemDirectory, name); }

        public static void OpenFolder(string folder)
        {
            using (Process.Start(new ProcessStartInfo(Explorer, "\"" + folder + "\"") { UseShellExecute = false })) { }
        }
    }
}
