using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CoCHD
{
    class SetupForm : Form
    {
        readonly TextField path = new TextField();
        readonly InfoBar checkBar = new InfoBar();
        readonly CheckBox chkDesktop = Theme.Check(T.Get("su_desktop"));
        readonly CheckBox chkStart = Theme.Check(T.Get("su_startmenu"));
        readonly TextField logBox = new TextField(true);
        readonly FluentButton btnInstall = Theme.Button(T.Get("su_install"), true);
        readonly FluentButton btnUninstall = Theme.Button(T.Get("su_uninstall"), false, Theme.GlyphDelete);
        readonly FluentButton btnClose = Theme.Button(T.Get("btn_close"));
        readonly FluentButton btnLaunch = Theme.Button(T.Get("su_launch"), true, Theme.GlyphPlay);
        readonly Surface options = new Surface { IsCard = true };
        readonly Surface bottom = new Surface();
        InkLabel optionsHead, note;
        bool scaled;

        const int W = 720, H = 640, M = 20;

        public SetupForm(string initialDir)
        {
            Text = T.Get("su_title");
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Window;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(W, H);
            DoubleBuffered = true;

            var head = new DoubleBufferedPanel { Bounds = new Rectangle(M - 4, M - 4, W - 2 * M + 8, 96) };
            head.Paint += (o, e) => Banner.Paint(e.Graphics, head.ClientRectangle, Theme.Window, T.Get("su_hero", Version.Text));
            Controls.Add(head);

            int y = 132;
            var l = Theme.Label(T.Get("su_folder"), Theme.BodyStrong);
            l.Location = new Point(M, y);
            Controls.Add(l);
            // both versions installed: choose one
            var other = initialDir == null || Game.DemoDir != null ? null : Game.OtherCopy(initialDir);
            if (other != null)
            {
                var edition = new Segments("GOG", "Steam") { Selected = other.Steam ? 0 : 1, AccessibleName = T.Get("ed_choice"), Height = 28 };
                edition.Location = new Point(W - M - edition.Width, y - 8);
                edition.Chosen += (o, e) => path.Text = (edition.Selected == 1) == other.Steam ? other.Dir : initialDir;
                Controls.Add(edition);
            }
            path.Bounds = new Rectangle(M, y + 26, W - 2 * M - 128, 32);
            path.Text = Game.Display(initialDir) ?? "";
            path.Box.TextChanged += (o, e) => Revalidate();
            Controls.Add(path);
            var browse = Theme.Button(T.Get("su_browse"), false, Theme.GlyphFolder);
            browse.Fit(120);
            browse.Location = new Point(W - M - browse.Width, y + 26);
            path.Width = browse.Left - 8 - M;
            browse.Click += (o, e) => Browse();
            Controls.Add(browse);

            checkBar.Bounds = new Rectangle(M, y + 70, W - 2 * M, 48);
            Controls.Add(checkBar);

            y += 132;
            var ol = optionsHead = Theme.Label(T.Get("su_options"), Theme.BodyStrong);
            ol.Location = new Point(M, y);
            Controls.Add(ol);
            options.Bounds = new Rectangle(M, y + 26, W - 2 * M, 80);
            chkDesktop.Checked = chkStart.Checked = true;
            int oy = 12;
            foreach (var c in new[] { chkDesktop, chkStart })
            {
                c.Location = new Point(14, oy);
                options.Controls.Add(c);
                oy += 28;
            }
            btnUninstall.Fit(120);
            btnUninstall.Location = new Point(options.Width - 16 - btnUninstall.Width, 12);
            btnUninstall.Click += (o, e) => RunUninstall();
            options.Controls.Add(btnUninstall);
            Controls.Add(options);

            y += 174;
            note = Theme.Label(T.Get("su_note"), Theme.Caption, Ink.Secondary);
            note.MaximumSize = new Size(W - 2 * M, 0);
            note.Location = new Point(M, y);
            Controls.Add(note);
            y += 24;
            logBox.Bounds = new Rectangle(M, y, W - 2 * M, H - 68 - y - 8);
            logBox.Box.Font = Theme.Mono;
            Controls.Add(logBox);

            bottom.Bounds = new Rectangle(0, H - 64, W, 64);
            bottom.Paint += (o, e) =>
            {
                using (var p = new Pen(Theme.Divider))
                    e.Graphics.DrawLine(p, 0, 0, bottom.Width, 0);
            };
            btnClose.Fit(120);
            btnClose.Location = new Point(W - M - btnClose.Width, 16);
            btnClose.Click += (o, e) => Close();
            btnLaunch.Fit(140);
            btnInstall.Width = btnLaunch.Width;
            btnInstall.Location = new Point(btnClose.Left - 8 - btnInstall.Width, 16);
            btnInstall.Click += (o, e) => RunInstall();
            btnLaunch.Bounds = btnInstall.Bounds;
            btnLaunch.Visible = false;
            btnLaunch.Click += (o, e) =>
            {
                // Explorer starts it, as a double-click does, so the launcher and the game it starts don't run with
                // this setup's admin rights after a setup that asked for them (#184)
                if (Installer.IsElevated())
                    using (Process.Start(new ProcessStartInfo(WindowsFiles.Explorer, "\"" + Path.Combine(Dir, Game.LauncherExe) + "\"") { UseShellExecute = false })) { }
                else
                    using (Process.Start(new ProcessStartInfo(Path.Combine(Dir, Game.LauncherExe)) { WorkingDirectory = Path.Combine(Dir, Game.EngineDir) })) { }
                Close();
            };
            bottom.Controls.AddRange(new Control[] { btnClose, btnInstall, btnLaunch });
            Controls.Add(bottom);
            Revalidate();
            Theme.ScaleToDpi(this);
            scaled = true;
            Relayout();
            ActiveControl = btnInstall;
            Theme.Changed += OnThemeChanged;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.StyleFrame(this);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            // light / dark mode, accent colour and high contrast are followed live
            if ((m.Msg == 0x001A || m.Msg == 0x0015 || m.Msg == 0x031A || m.Msg == 0x0320) && IsHandleCreated)
                BeginInvoke(new Action(() => Theme.Reload()));
        }

        void OnThemeChanged()
        {
            BackColor = Theme.Window;
            ForeColor = Theme.Text;
            Theme.StyleFrame(this);
            Invalidate(true);
        }

        string Dir { get { return Game.Resolve(path.Text.Trim().Trim('"')); } }

        void Browse()
        {
            string selected = FolderPicker.Select(this, T.Get("su_browse_desc"), Dir);
            if (selected != null)
                path.Text = selected;
        }

        void Revalidate()
        {
            var c = Game.Check(Dir);
            if (!c.Ok)
            {
                checkBar.Severity = Severity.Error;
                checkBar.Text = T.Get("su_bad") + "\n• " + string.Join("\n• ", c.Problems);
            }
            else
            {
                checkBar.Severity = c.Tested ? Severity.Success : c.Steam ? Severity.Info : Severity.Warning;
                checkBar.Text = T.Get(c.Steam ? "su_ok_steam" : c.Tested ? "su_ok_tested" : "su_ok_untested") + "\n" + c.Version;
            }
            Relayout();
            bool installed = Installer.IsInstalled(Dir);
            btnInstall.Enabled = c.Ok;
            btnInstall.Text = installed ? T.Get("su_update") : T.Get("su_install");
            btnUninstall.Visible = installed;
        }

        /// <summary>The game check can take several lines: what follows it moves down, and the log gets shorter.</summary>
        void Relayout()
        {
            if (!scaled)
                return;
            checkBar.Fit();
            optionsHead.Top = checkBar.Bottom + Theme.S(16);
            options.Top = optionsHead.Bottom + Theme.S(6);
            note.Top = options.Bottom + Theme.S(14);
            logBox.Top = note.Bottom + Theme.S(6);
            logBox.Height = Math.Max(Theme.S(48), bottom.Top - Theme.S(14) - logBox.Top);
        }

        void Log(string line)
        {
            logBox.Box.AppendText(line + Environment.NewLine);
        }

        InstallOptions Options()
        {
            return new InstallOptions
            {
                DesktopShortcut = chkDesktop.Checked,
                StartMenuShortcut = chkStart.Checked,
                // A new install turns both on. An update keeps the launcher's choices.
                LargeAddressAware = !Installer.IsInstalled(Dir) || Game.Check(Dir).LargeAddressAware,
                SkipIntro = !Installer.IsInstalled(Dir) || PatchSettings.IntrosHidden(Dir),
            };
        }

        void RunInstall()
        {
            if (!EnsureWritable("/install"))
                return;
            var o = Options();
            if (Run(() => new Installer(Log).Install(Dir, o)))
            {
                btnInstall.Visible = false;
                btnUninstall.Visible = false;
                btnLaunch.Visible = true;
                MessageDialog.Show(this, Text, T.Get("su_success"), Severity.Success);
            }
        }

        void RunUninstall()
        {
            if (!MessageDialog.Ask(this, Text, T.Get("su_uninstall_confirm"), Severity.Info, T.Get("su_uninstall")))
                return;
            if (!EnsureWritable("/uninstall"))
                return;
            if (Run(() => new Installer(Log).Uninstall(Dir)))
            {
                MessageDialog.Show(this, Text, T.Get("su_removed"), Severity.Success);
                Revalidate();
            }
        }

        bool Run(Action work)
        {
            Cursor = Cursors.WaitCursor;
            try
            {
                work();
                return true;
            }
            catch (Exception ex)
            {
                Log("!! " + ex.Message);
                MessageDialog.Show(this, Text, ex.Message, Severity.Error);
                return false;
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        /// <summary>Folders under Program Files need admin rights: restart elevated for that folder.</summary>
        bool EnsureWritable(string verb)
        {
            if (Installer.CanWrite(Dir))
                return true;
            if (Installer.IsElevated())
            {
                MessageDialog.Show(this, Text, T.Get("err_nowrite", Dir), Severity.Error);
                return false;
            }
            var args = verb + " /dir=\"" + Dir + "\"" + (verb == "/install" ? Program.OptionArgs(Options()) : "");
            try
            {
                Process.Start(new ProcessStartInfo(Application.ExecutablePath, args) { Verb = "runas", UseShellExecute = true });
                Close();
            }
            catch (Exception)
            {
                // the user declined the UAC prompt
            }
            return false;
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Theme.Changed -= OnThemeChanged;
            base.OnFormClosed(e);
        }
    }
}
