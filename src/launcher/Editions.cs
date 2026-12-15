using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CoCHD
{
    // With the GOG and the Steam version installed, a choice in the header switches between them. Each copy of the game
    // has its own launcher and settings, so switching opens the other copy's launcher. It's set up there first if needed.
    partial class LauncherForm
    {
        Segments editionChoice;
        GameCopy otherCopy;

        void BuildEditionChoice()
        {
            otherCopy = Game.DemoDir != null ? Program.Editions ? new GameCopy { Dir = dir, Steam = true } : null : Game.OtherCopy(dir);
            if (otherCopy == null)
                return;
            editionChoice = new Segments("GOG", "Steam") { Selected = otherCopy.Steam ? 0 : 1, AccessibleName = T.Get("ed_choice") };
            editionChoice.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            editionChoice.Location = new Point(hero.Width - 24 - editionChoice.Width, 62);
            editionChoice.Backdrop = g => Banner.Background(g, new Rectangle(-editionChoice.Left, -editionChoice.Top, hero.Width, hero.Height), Theme.Window);
            editionChoice.Chosen += (o, e) => BeginInvoke(new Action(() =>
            {
                if (!SwitchEdition() && !IsDisposed)
                    editionChoice.Selected = otherCopy.Steam ? 0 : 1;
            }));
            hero.Controls.Add(editionChoice);
        }

        bool SwitchEdition()
        {
            if (Game.DemoDir != null || !LeaveChanges())
                return false;
            string name = otherCopy.Steam ? "Steam" : "GOG", launcher = Path.Combine(otherCopy.Dir, Game.LauncherExe);
            try
            {
                bool there = File.Exists(launcher) && File.Exists(Path.Combine(otherCopy.Dir, @"Engine\scripts\CoCHD.asi"));
                if (there && !UpdateCheck.IsNewer(Version.Text, FileVersionInfo.GetVersionInfo(launcher).FileVersion ?? "0"))
                {
                    using (Process.Start(new ProcessStartInfo(launcher) { WorkingDirectory = Path.GetDirectoryName(launcher), UseShellExecute = false })) { }
                }
                else
                {
                    string setup = Path.Combine(dir, Game.PatchDir, Game.SetupFileName);
                    if (!File.Exists(setup))
                        throw new FileNotFoundException(T.Get("chk_missing", Path.Combine(Game.PatchDir, Game.SetupFileName)));
                    if (!MessageDialog.Ask(this, Text, T.Get(there ? "ed_update" : "ed_setup", name, otherCopy.Dir), Severity.Info, T.Get(there ? "su_update" : "su_install")))
                        return leaving = false;
                    using (Process.Start(new ProcessStartInfo(setup, "/install /open /dir=\"" + otherCopy.Dir + "\"") { UseShellExecute = false })) { }
                }
            }
            catch (Exception ex)
            {
                leaving = false;
                MessageDialog.Show(this, Text, ex.Message, Severity.Error);
                return false;
            }
            Close();
            return true;
        }

        // ---- Steam -------------------------------------------------------------------------------

        // Steam has to start its version, or the game asks Steam to start it again. Steam runs the launcher, not the
        // game. So Play leaves a note, and the launcher that Steam opens goes on from there.
        const string SteamId = "22340", SteamNote = "PlayFromSteam";
        static bool FromSteam { get { return Environment.GetEnvironmentVariable("SteamAppId") == SteamId; } }

        void AskSteamToPlay()
        {
            SaveLauncherIni(SteamNote, DateTime.UtcNow.Ticks.ToString(Inv));
            using (Process.Start(new ProcessStartInfo("steam://rungameid/" + SteamId) { UseShellExecute = true })) { }
            Close();
        }

        /// <summary>Opened by Steam after Play in another launcher window, up to two minutes ago.</summary>
        public void ContinueFromSteam()
        {
            string note = check.Steam ? LauncherIni(SteamNote) : "";
            if (note == "")
                return;
            SaveLauncherIni(SteamNote, "");
            long ticks;
            if (!FromSteam || !long.TryParse(note, System.Globalization.NumberStyles.None, Inv, out ticks))
                return;
            long age = DateTime.UtcNow.Ticks - ticks;
            if (age >= 0 && age < TimeSpan.FromMinutes(2).Ticks)
                Play(null, true);
        }
    }
}
