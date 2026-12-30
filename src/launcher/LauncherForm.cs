// MIT License - Copyright (c) 2026 Corey Willis
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace CoCHD
{
    public sealed class LauncherForm : Form
    {
        readonly string _gameDir;
        readonly string _snapshotDir;
        readonly PatchSettings _settings;
        readonly List<Panel> _pages = new List<Panel>();
        readonly List<string> _pageKeys = new List<string>();
        readonly Panel _host;
        readonly Label _lblStatus;

        public LauncherForm(string gameDir, string snapshotDir)
        {
            _gameDir = gameDir ?? "";
            _snapshotDir = snapshotDir;
            _settings = PatchSettings.Load(_gameDir);

            Text = "Dark Corners of the Earth Launcher " + Version.Text;
            Width = Theme.S(980);
            Height = Theme.S(680);
            MinimumSize = new Size(Theme.S(820), Theme.S(560));
            StartPosition = FormStartPosition.CenterScreen;
            Font = Theme.Body;
            Theme.StyleFrame(this);

            var nav = new Panel
            {
                Dock = DockStyle.Left,
                Width = Theme.S(200),
                BackColor = Theme.CardLit,
                Padding = new Padding(Theme.S(10)),
            };
            var bottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = Theme.S(56),
                BackColor = Theme.CardLit,
                Padding = new Padding(Theme.S(16), Theme.S(10), Theme.S(16), Theme.S(10)),
            };
            _host = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.Window,
                Padding = new Padding(Theme.S(20)),
            };

            _lblStatus = Theme.Label(string.IsNullOrEmpty(_gameDir) ? "No game folder selected." : _gameDir, true);
            _lblStatus.Dock = DockStyle.Left;
            _lblStatus.AutoEllipsis = true;
            _lblStatus.MaximumSize = new Size(Theme.S(620), Theme.S(36));

            var btnPlay = Theme.Button("Play", true).Fit();
            btnPlay.Dock = DockStyle.Right;
            btnPlay.Click += (s, e) => LaunchGame();
            bottom.Controls.Add(_lblStatus);
            bottom.Controls.Add(btnPlay);

            AddPage("display", "Display", BuildInfoPage("Display", "Resolution, mode, VSync, FPS limit, and film grain."));
            AddPage("graphics", "Graphics", BuildInfoPage("Graphics", "Lighting, shadows, FOV, and anisotropic filtering."));
            AddPage("sound", "Sound", BuildInfoPage("Sound", "Headphone mix, surround, and Czech dub options."));
            AddPage("mouse-keyboard", "Mouse & Keyboard", BuildInfoPage("Mouse & Keyboard", "Raw mouse look, sensitivity, and key bindings."));
            AddPage("controller", "Controller", BuildInfoPage("Controller", "XInput and PlayStation controller support (USB & Bluetooth)."));
            AddPage("accessibility", "Accessibility", BuildInfoPage("Accessibility", "Subtitle size/color/background, shake, flashes, and drift."));
            AddPage("mods", "Mods", BuildInfoPage("Mods", "Install and order DCoTE-mods packs."));
            AddPage("multiplayer", "Multiplayer", BuildInfoPage("Multiplayer", "PsyNet v2.8.0 online rooms, lobby list, and LAN discovery."));
            AddPage("about", "About", BuildInfoPage("About", "DCoTE Launcher " + Version.Text + " (MIT License). Standalone clean-room build."));

            for (int i = 0; i < _pageKeys.Count; i++)
            {
                int idx = i;
                string title = _pages[i].Tag as string;
                var b = Theme.Button(title, false);
                b.Dock = DockStyle.Top;
                b.Height = Theme.S(34);
                b.TextAlign = ContentAlignment.MiddleLeft;
                b.Click += (s, e) => ShowPage(idx);
                nav.Controls.Add(b);
                nav.Controls.SetChildIndex(b, 0);
            }

            Controls.Add(_host);
            Controls.Add(bottom);
            Controls.Add(nav);
            ShowPage(0);

            Shown += (s, e) =>
            {
                if (!string.IsNullOrEmpty(_snapshotDir))
                {
                    CaptureAllSnapshots(_snapshotDir);
                    Close();
                }
            };
        }

        void AddPage(string key, string title, Panel panel)
        {
            panel.Tag = title;
            panel.Dock = DockStyle.Fill;
            panel.Visible = false;
            _pageKeys.Add(key);
            _pages.Add(panel);
            _host.Controls.Add(panel);
        }

        void ShowPage(int index)
        {
            for (int i = 0; i < _pages.Count; i++) _pages[i].Visible = (i == index);
        }

        Panel BuildInfoPage(string heading, string description)
        {
            var p = new Panel { BackColor = Theme.Window };
            var h = new Label { Text = heading, Font = Theme.Title, ForeColor = Theme.Text, AutoSize = true, Left = 0, Top = 0 };
            var d = Theme.Label(description, true);
            d.Left = 0;
            d.Top = Theme.S(42);
            d.MaximumSize = new Size(Theme.S(680), 0);
            p.Controls.Add(h);
            p.Controls.Add(d);
            return p;
        }

        void LaunchGame()
        {
            string exe = Path.Combine(_gameDir, Game.GameExe);
            if (!File.Exists(exe))
            {
                MessageBox.Show(this, "Game executable not found:\n" + exe, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                Process.Start(new ProcessStartInfo(exe)
                {
                    WorkingDirectory = Path.GetDirectoryName(exe),
                    UseShellExecute = true,
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void CaptureAllSnapshots(string outDir)
        {
            Directory.CreateDirectory(outDir);
            for (int i = 0; i < _pages.Count; i++)
            {
                ShowPage(i);
                Application.DoEvents();
                using (var bmp = new Bitmap(Width, Height))
                {
                    DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                    bmp.Save(Path.Combine(outDir, "launcher-" + _pageKeys[i] + "-dark.png"), ImageFormat.Png);
                }
            }
        }
    }
}
