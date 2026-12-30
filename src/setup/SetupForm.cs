// MIT License - Copyright (c) 2026 Corey Willis
using System;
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
        readonly Label _lblStatus;
        readonly FluentButton _btnInstall, _btnUninstall, _btnBrowse;
        readonly string _snapshotDir;

        public SetupForm(string initialDir, bool uninstallMode, string snapshotDir)
        {
            _snapshotDir = snapshotDir;
            Text = "DCoTE Launcher Setup";
            Width = Theme.S(620);
            Height = Theme.S(340);
            MinimumSize = Size;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            Font = Theme.Body;
            Theme.StyleFrame(this);

            var lblTitle = new Label
            {
                Text = "Dark Corners of the Earth Launcher " + Version.Text,
                Font = Theme.Title,
                ForeColor = Theme.Text,
                AutoSize = true,
                Left = Theme.S(24),
                Top = Theme.S(20),
            };
            var lblSub = Theme.Label("Install or remove the launcher and game hook for Windows (MIT License).", true);
            lblSub.Left = Theme.S(24);
            lblSub.Top = Theme.S(58);

            var lblDir = Theme.Label("Game folder:");
            lblDir.Left = Theme.S(24);
            lblDir.Top = Theme.S(104);

            _tbDir = new TextBox
            {
                Left = Theme.S(24),
                Top = Theme.S(128),
                Width = Theme.S(460),
                BackColor = Theme.Control,
                ForeColor = Theme.Text,
                BorderStyle = BorderStyle.FixedSingle,
                Text = initialDir ?? "",
            };

            _btnBrowse = Theme.Button("Browse...", false).Fit();
            _btnBrowse.Left = Theme.S(494);
            _btnBrowse.Top = Theme.S(124);
            _btnBrowse.Click += (s, e) =>
            {
                string picked = FolderPicker.Select(this, "Choose Dark Corners of the Earth Folder", _tbDir.Text.Trim());
                if (!string.IsNullOrEmpty(picked)) _tbDir.Text = picked;
            };

            _lblStatus = Theme.Label(uninstallMode ? "Ready to uninstall." : "Ready to install.", true);
            _lblStatus.Left = Theme.S(24);
            _lblStatus.Top = Theme.S(172);
            _lblStatus.MaximumSize = new Size(Theme.S(560), Theme.S(48));

            _btnInstall = Theme.Button("Install", true).Fit();
            _btnInstall.Left = Theme.S(24);
            _btnInstall.Top = Theme.S(240);
            _btnInstall.Click += (s, e) => RunInstall();

            _btnUninstall = Theme.Button("Uninstall", false).Fit();
            _btnUninstall.Left = Theme.S(140);
            _btnUninstall.Top = Theme.S(240);
            _btnUninstall.Click += (s, e) => RunUninstall();

            Controls.AddRange(new Control[] { lblTitle, lblSub, lblDir, _tbDir, _btnBrowse, _lblStatus, _btnInstall, _btnUninstall });
            Shown += (s, e) =>
            {
                if (!string.IsNullOrEmpty(_snapshotDir))
                {
                    CaptureSnapshot(_snapshotDir);
                    Close();
                }
            };
        }

        void SetBusy(bool busy, string text)
        {
            _btnInstall.Enabled = !busy;
            _btnUninstall.Enabled = !busy;
            _btnBrowse.Enabled = !busy;
            _lblStatus.Text = text;
        }

        void RunInstall()
        {
            string dir = _tbDir.Text.Trim();
            SetBusy(true, "Installing...");
            Task.Factory.StartNew(() =>
            {
                string err = null;
                try { Installer.Install(dir); }
                catch (Exception ex) { err = ex.Message; }
                BeginInvoke((Action)(() =>
                {
                    SetBusy(false, err == null ? "Installed successfully." : "Error: " + err);
                }));
            });
        }

        void RunUninstall()
        {
            string dir = _tbDir.Text.Trim();
            SetBusy(true, "Uninstalling...");
            Task.Factory.StartNew(() =>
            {
                string err = null;
                try { Installer.Uninstall(dir); }
                catch (Exception ex) { err = ex.Message; }
                BeginInvoke((Action)(() =>
                {
                    SetBusy(false, err == null ? "Uninstalled." : "Error: " + err);
                }));
            });
        }

        void CaptureSnapshot(string outDir)
        {
            Directory.CreateDirectory(outDir);
            using (var bmp = new Bitmap(Width, Height))
            {
                DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                bmp.Save(Path.Combine(outDir, "setup-dark.png"), ImageFormat.Png);
            }
        }
    }
}
