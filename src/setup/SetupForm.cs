// MIT License - Copyright (c) 2026 Corey Willis
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CoCHD
{
    public sealed class SetupForm : Form
    {
        readonly TextBox _tbDir;
        readonly TextBox _tbLog;
        readonly StatusBanner _status;
        readonly FluentCheckBox _cbDesktop;
        readonly FluentCheckBox _cbStartMenu;
        readonly FluentProgressBar _progress;
        readonly FluentButton _btnInstall;
        readonly FluentButton _btnUninstall;
        readonly FluentButton _btnBrowse;
        readonly FluentButton _btnClose;
        readonly string _snapshotDir;
        readonly bool _uninstallMode;
        bool _launchReady;

        public SetupForm(string initialDir, bool uninstallMode, string snapshotDir)
        {
            _snapshotDir = snapshotDir;
            _uninstallMode = uninstallMode;

            AutoScaleMode = AutoScaleMode.None;
            Text = "Dark Corners of the Earth Launcher Setup";
            ClientSize = new Size(Theme.S(760), Theme.S(714));
            MinimumSize = Size;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            Font = Theme.Body;
            Theme.StyleFrame(this);

            int pad = Theme.S(20);
            int innerW = ClientSize.Width - pad * 2;
            int y = Theme.S(16);

            var hero = new HeroBanner
            {
                Left = pad,
                Top = y,
                Width = innerW,
                Height = Theme.S(116),
                Kicker = "CALL OF CTHULHU",
                Heading = "Dark Corners of the Earth",
                Meta = "Setup  \u00B7  Version " + Version.Text,
            };
            Controls.Add(hero);
            y = hero.Bottom + Theme.S(20);

            var lblDir = new Label
            {
                Text = "Game folder",
                Font = Theme.BodyStrong,
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Left = pad,
                Top = y,
                Width = innerW,
                Height = Theme.S(22),
            };
            Controls.Add(lblDir);
            y = lblDir.Bottom + Theme.S(6);

            int browseW = Theme.S(122);
            int inputW = innerW - browseW - Theme.S(12);
            var inputCard = new CardPanel
            {
                Left = pad,
                Top = y,
                Width = inputW,
                Height = Theme.S(38),
                FillColor = Theme.Control,
                BorderColor = Theme.ControlStroke,
                CornerRadius = 6,
            };
            _tbDir = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Control,
                ForeColor = Theme.Text,
                Font = Theme.Body,
                Left = Theme.S(12),
                Top = Theme.S(11),
                Width = inputW - Theme.S(24),
                Text = initialDir ?? "",
            };
            _tbDir.TextChanged += (s, e) =>
            {
                _launchReady = false;
                RefreshGameStatus();
            };
            inputCard.Controls.Add(_tbDir);
            Controls.Add(inputCard);

            _btnBrowse = new FluentButton
            {
                Text = "Browse",
                Glyph = Theme.GlyphFolder,
                Left = inputCard.Right + Theme.S(12),
                Top = y,
                Width = browseW,
                Height = Theme.S(38),
            };
            _btnBrowse.Click += (s, e) =>
            {
                string picked = FolderPicker.Select(this, "Choose Dark Corners of the Earth Folder", _tbDir.Text.Trim());
                if (!string.IsNullOrEmpty(picked)) _tbDir.Text = picked;
            };
            Controls.Add(_btnBrowse);
            y = inputCard.Bottom + Theme.S(14);

            _status = new StatusBanner
            {
                Left = pad,
                Top = y,
                Width = innerW,
                Height = Theme.S(68),
            };
            Controls.Add(_status);
            y = _status.Bottom + Theme.S(20);

            var lblOpts = new Label
            {
                Text = "Options",
                Font = Theme.BodyStrong,
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Left = pad,
                Top = y,
                Width = innerW,
                Height = Theme.S(22),
            };
            Controls.Add(lblOpts);
            y = lblOpts.Bottom + Theme.S(8);

            var optsCard = new CardPanel
            {
                Left = pad,
                Top = y,
                Width = innerW,
                Height = Theme.S(86),
                FillColor = Theme.CardLit,
                BorderColor = Theme.ControlStroke,
                CornerRadius = 8,
            };
            _cbDesktop = new FluentCheckBox
            {
                Text = "Desktop shortcut",
                Checked = true,
                Left = Theme.S(18),
                Top = Theme.S(14),
                Width = innerW - Theme.S(36),
                Height = Theme.S(28),
            };
            _cbStartMenu = new FluentCheckBox
            {
                Text = "Start menu entries",
                Checked = true,
                Left = Theme.S(18),
                Top = Theme.S(46),
                Width = innerW - Theme.S(36),
                Height = Theme.S(28),
            };
            optsCard.Controls.Add(_cbDesktop);
            optsCard.Controls.Add(_cbStartMenu);
            Controls.Add(optsCard);
            y = optsCard.Bottom + Theme.S(16);

            var lblNote = new Label
            {
                Text = "After \"Verify / Repair\" in GOG Galaxy or Steam, run the setup again.",
                Font = Theme.Body,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Left = pad,
                Top = y,
                Width = innerW,
                Height = Theme.S(22),
            };
            Controls.Add(lblNote);
            y = lblNote.Bottom + Theme.S(10);

            var logCard = new CardPanel
            {
                Left = pad,
                Top = y,
                Width = innerW,
                Height = Theme.S(142),
                FillColor = Theme.Dark ? Theme.Hex(0x1E1E22) : Theme.CardLit,
                BorderColor = Theme.ControlStroke,
                CornerRadius = 8,
            };
            _tbLog = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.None,
                BackColor = logCard.FillColor,
                ForeColor = Theme.TextSecondary,
                Font = Theme.Mono,
                Left = Theme.S(12),
                Top = Theme.S(10),
                Width = innerW - Theme.S(24),
                Height = Theme.S(122),
            };
            _tbLog.HandleCreated += (s, e) => Theme.StyleScrollBars(_tbLog);
            logCard.Controls.Add(_tbLog);
            Controls.Add(logCard);
            y = logCard.Bottom + Theme.S(12);

            _progress = new FluentProgressBar
            {
                Left = pad,
                Top = y,
                Width = innerW,
                Height = Theme.S(6),
                Visible = false,
            };
            Controls.Add(_progress);

            int btnY = ClientSize.Height - Theme.S(54);
            _btnClose = new FluentButton
            {
                Text = "Close",
                Width = Theme.S(120),
                Height = Theme.S(36),
                Left = ClientSize.Width - pad - Theme.S(120),
                Top = btnY,
            };
            _btnClose.Click += (s, e) => Close();

            _btnInstall = new FluentButton
            {
                Text = "Install",
                Primary = true,
                Width = Theme.S(160),
                Height = Theme.S(36),
                Left = _btnClose.Left - Theme.S(12) - Theme.S(160),
                Top = btnY,
            };
            _btnInstall.Click += (s, e) =>
            {
                if (_launchReady) LaunchInstalled();
                else RunInstall();
            };

            _btnUninstall = new FluentButton
            {
                Text = "Uninstall",
                Width = Theme.S(124),
                Height = Theme.S(36),
                Left = pad,
                Top = btnY,
            };
            _btnUninstall.Click += (s, e) => RunUninstall();

            Controls.AddRange(new Control[] { _btnUninstall, _btnInstall, _btnClose });

            RefreshGameStatus();

            Shown += (s, e) =>
            {
                // Avoid highlighting the auto-detected path on open
                _tbDir.SelectionStart = _tbDir.TextLength;
                _tbDir.SelectionLength = 0;
                _btnInstall.Focus();
                if (!string.IsNullOrEmpty(_snapshotDir))
                {
                    CaptureSnapshot(_snapshotDir);
                    Close();
                }
            };
        }

        void RefreshGameStatus()
        {
            string dir = _tbDir.Text.Trim();
            if (string.IsNullOrEmpty(dir))
            {
                _status.SetStatus(StatusKind.Info, "Choose the folder containing Engine\\CoCMainWin32.exe.");
                _btnInstall.Text = "Install";
                _btnInstall.Enabled = false;
                _btnUninstall.Visible = _uninstallMode;
                return;
            }
            if (Game.IsGameDir(dir))
            {
                bool installed = Installer.IsInstalled(dir);
                bool steam = Game.IsSteamDir(dir);
                string edition = steam ? "Steam release" : "GOG / retail release";
                if (installed)
                    _status.SetStatus(StatusKind.Good, "Game found (" + edition + ") and launcher is installed.\r\n" + Game.GameExe + " (ready to update or uninstall)");
                else
                    _status.SetStatus(StatusKind.Good, "Game found (" + edition + "): ready to install DCoTE Launcher.\r\n" + Game.GameExe);
                _btnInstall.Text = _launchReady ? "Launch" : (installed ? "Update" : "Install");
                _btnInstall.Enabled = true;
                _btnUninstall.Visible = installed || _uninstallMode;
            }
            else
            {
                _status.SetStatus(StatusKind.Warn, "Game executable not found in this folder.\r\nExpected: " + Game.GameExe);
                _btnInstall.Text = "Install";
                _btnInstall.Enabled = false;
                _btnUninstall.Visible = _uninstallMode;
            }
        }

        void Log(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            if (InvokeRequired) { BeginInvoke((Action<string>)Log, line); return; }
            _tbLog.AppendText(line + "\r\n");
        }

        void SetBusy(bool busy)
        {
            _btnInstall.Enabled = !busy && Game.IsGameDir(_tbDir.Text.Trim());
            _btnUninstall.Enabled = !busy;
            _btnBrowse.Enabled = !busy;
            _btnClose.Enabled = !busy;
            _cbDesktop.Enabled = !busy;
            _cbStartMenu.Enabled = !busy;
            _progress.Visible = busy || _progress.Value > 0;
        }

        void LaunchInstalled()
        {
            string dir = _tbDir.Text.Trim();
            string launcherExe = Path.Combine(dir, Game.LauncherExe);
            if (!File.Exists(launcherExe))
            {
                _status.SetStatus(StatusKind.Bad, "Launcher executable not found:\r\n" + launcherExe);
                _launchReady = false;
                RefreshGameStatus();
                return;
            }
            try
            {
                Process.Start(new ProcessStartInfo(launcherExe)
                {
                    WorkingDirectory = Path.GetDirectoryName(launcherExe),
                    UseShellExecute = true,
                });
                Close();
            }
            catch (Exception ex)
            {
                _status.SetStatus(StatusKind.Bad, "Could not launch DCotELauncher.exe.\r\n" + ex.Message);
            }
        }

        void RunInstall()
        {
            string dir = _tbDir.Text.Trim();
            bool desktop = _cbDesktop.Checked;
            bool startMenu = _cbStartMenu.Checked;
            _launchReady = false;
            _tbLog.Clear();
            _progress.Value = 15;
            SetBusy(true);
            Log("Installing DCoTE Launcher " + Version.Text + " to " + dir);
            Task.Factory.StartNew(() =>
            {
                string err = null;
                int count = 0;
                try
                {
                    Installer.Install(dir, msg =>
                    {
                        count++;
                        Log("  " + msg);
                    }, desktop, startMenu);
                }
                catch (Exception ex) { err = ex.Message; }
                BeginInvoke((Action)(() =>
                {
                    _progress.Value = err == null ? 100 : 0;
                    SetBusy(false);
                    if (err == null)
                    {
                        _launchReady = true;
                        _btnInstall.Text = "Launch";
                        _btnInstall.Enabled = true;
                        _btnUninstall.Visible = true;
                        _btnInstall.Focus();
                        _status.SetStatus(StatusKind.Good, "Installed successfully (" + count + " items).\r\nClick Launch to open DCoTE Launcher.");
                        Log("Done.");
                    }
                    else
                    {
                        _status.SetStatus(StatusKind.Bad, "Installation failed.\r\n" + err);
                        Log("Error: " + err);
                    }
                }));
            });
        }

        void RunUninstall()
        {
            string dir = _tbDir.Text.Trim();
            _launchReady = false;
            _tbLog.Clear();
            _progress.Value = 25;
            SetBusy(true);
            Log("Removing DCoTE Launcher from " + dir);
            Task.Factory.StartNew(() =>
            {
                string err = null;
                try { Installer.Uninstall(dir, msg => Log("  " + msg)); }
                catch (Exception ex) { err = ex.Message; }
                BeginInvoke((Action)(() =>
                {
                    _progress.Value = err == null ? 100 : 0;
                    SetBusy(false);
                    if (err == null)
                    {
                        RefreshGameStatus();
                        Log("Uninstalled.");
                    }
                    else
                    {
                        _status.SetStatus(StatusKind.Bad, "Uninstall failed.\r\n" + err);
                        Log("Error: " + err);
                    }
                }));
            });
        }

        void CaptureSnapshot(string outDir)
        {
            Directory.CreateDirectory(outDir);
            string name = Theme.Dark ? "setup-dark.png" : "setup-light.png";
            using (var bmp = new Bitmap(Width, Height))
            {
                DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                bmp.Save(Path.Combine(outDir, name), ImageFormat.Png);
            }
        }
    }
}
