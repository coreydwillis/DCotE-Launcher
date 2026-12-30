using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

// GOG Galaxy's Settings task uses the original game's executable name.
static class GogLauncher
{
    [STAThread]
    static int Main()
    {
        try
        {
            string engine = AppDomain.CurrentDomain.BaseDirectory;
            string launcher = Path.Combine(engine, "DCotELauncher.exe");
            using (Process.Start(new ProcessStartInfo(launcher, ForwardedArguments(Environment.CommandLine))
            {
                WorkingDirectory = engine,
                UseShellExecute = false,
            })) { }
            return 0;
        }
        catch (Exception ex)
        {
            Application.SetCompatibleTextRenderingDefault(false);
            CoCHD.MessageDialog.Show(null, "Dark Corners of the Earth Launcher", ex.Message, CoCHD.Severity.Error);
            return 1;
        }
    }

    // Preserve the original quoting of the arguments. Only strip argv[0].
    static string ForwardedArguments(string commandLine)
    {
        bool quoted = false;
        int index = 0;
        while (index < commandLine.Length && char.IsWhiteSpace(commandLine[index]))
            index++;
        for (; index < commandLine.Length; index++)
        {
            char ch = commandLine[index];
            if (ch == '"')
                quoted = !quoted;
            else if (!quoted && char.IsWhiteSpace(ch))
                break;
        }
        return commandLine.Substring(index).TrimStart();
    }
}
