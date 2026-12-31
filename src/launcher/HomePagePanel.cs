using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CoCHD
{
    /// <summary>
    /// Brain Tumbler-style Home front page: centered column with a prominent Launch hero button,
    /// compact stacked navigation rows (Join a Game, Host a Game, Settings, Mods), and a bottom
    /// status card with live game state and Check Updates button.
    /// </summary>
    sealed class HomePagePanel : Panel
    {
        static readonly Color StatusGreen = Color.FromArgb(0x22, 0xC5, 0x5E);
        static readonly Color StatusAmber = Color.FromArgb(0xF5, 0x9E, 0x0B);

        public event Action LaunchClicked;
        public event Action JoinClicked;
        public event Action HostClicked;
        public event Action SettingsClicked;
        public event Action ModsClicked;
        public event Action CheckUpdatesClicked;

        readonly HomeLaunchButton _btnLaunch;
        readonly HomeRowCard _rowJoin;
        readonly HomeRowCard _rowHost;
        readonly HomeRowCard _rowSettings;
        readonly HomeRowCard _rowMods;
        readonly FluentButton _btnUpdates;
        readonly Timer _spinner = new Timer { Interval = 50 };

        Rectangle _rectStatus;
        string _statusTitle = "Ready to play";
        string _statusSubtitle = "";
        bool _statusReady = true;
        string _gameStatus;

        public HomePagePanel()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Window;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);

            _btnLaunch = new HomeLaunchButton("Launch", "Play Dark Corners of the Earth") { TabIndex = 0 };
            _btnLaunch.Click += (s, e) => { if (LaunchClicked != null) LaunchClicked(); };

            _rowJoin = new HomeRowCard("Join a Game", "Find a room online or on your network", "\uE774", false) { Badge = "Online & LAN", TabIndex = 1 };
            _rowJoin.Click += (s, e) => { if (JoinClicked != null) JoinClicked(); };

            _rowHost = new HomeRowCard("Host a Game", "Set up your room, then start it", "\uE716", true) { TabIndex = 2 };
            _rowHost.Click += (s, e) => { if (HostClicked != null) HostClicked(); };

            _rowSettings = new HomeRowCard("Settings", "Display, controls, gameplay and fixes", "\uE713", true) { TabIndex = 3 };
            _rowSettings.Click += (s, e) => { if (SettingsClicked != null) SettingsClicked(); };

            _rowMods = new HomeRowCard("Mods & ReShade", "Manage mod packs, load order, and presets", Theme.GlyphPuzzle, true) { TabIndex = 4 };
            _rowMods.Click += (s, e) => { if (ModsClicked != null) ModsClicked(); };

            _btnUpdates = Theme.Button("Check Updates", false, Theme.GlyphRefresh).Fit(142);
            _btnUpdates.TabIndex = 5;
            _btnUpdates.Click += (s, e) => { if (CheckUpdatesClicked != null) CheckUpdatesClicked(); };

            Controls.Add(_btnLaunch);
            Controls.Add(_rowJoin);
            Controls.Add(_rowHost);
            Controls.Add(_rowSettings);
            Controls.Add(_rowMods);
            Controls.Add(_btnUpdates);

            _spinner.Tick += (s, e) => _btnLaunch.Spin();
            LayoutChildren();
        }

        public static string FormatOnlinePlayers(int players)
        {
            if (players <= 0) return T.Get("home_online_none");
            if (players == 1) return T.Get("home_online_one");
            return T.Get("home_online_many", players);
        }

        public void SetOnlinePlayers(int? players)
        {
            _rowJoin.Badge = players.HasValue ? FormatOnlinePlayers(players.Value) : T.Get("home_join_badge");
        }

        public void SetStatus(string title, string subtitle, bool ready)
        {
            _statusTitle = title ?? "";
            _statusSubtitle = subtitle ?? "";
            _statusReady = ready;
            Invalidate();
        }

        public void SetGameState(string badge, string status, bool spin)
        {
            _gameStatus = status;
            _btnLaunch.BusyText = badge;
            _btnLaunch.Spinning = spin;
            _btnLaunch.Enabled = false;
            _rowJoin.Enabled = false;
            _rowHost.Enabled = false;
            _spinner.Enabled = spin;
            Refresh();
        }

        public void ClearGameState()
        {
            _gameStatus = null;
            _btnLaunch.BusyText = null;
            _btnLaunch.Spinning = false;
            _btnLaunch.Enabled = true;
            _rowJoin.Enabled = true;
            _rowHost.Enabled = true;
            _spinner.Stop();
            Refresh();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _spinner.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            LayoutChildren();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutChildren();
        }

        void LayoutChildren()
        {
            if (Width <= 0 || Height <= 0 || _btnLaunch == null) return;

            int columnW = Math.Min(Theme.S(640), Math.Max(Theme.S(360), Width - Theme.S(48)));
            int x = (Width - columnW) / 2;
            bool compact = Height < Theme.S(470);
            int launchH = Theme.S(compact ? 70 : 84);
            int rowH = Theme.S(compact ? 52 : 58);
            int statusH = Theme.S(compact ? 62 : 70);
            int gap = Theme.S(compact ? 10 : 14);
            int rowGap = Theme.S(5);

            int blockH = launchH + rowH * 4 + rowGap * 3 + statusH + gap * 2;
            int y = Math.Max(Theme.S(14), (Height - blockH) / 2);

            _btnLaunch.Bounds = new Rectangle(x, y, columnW, launchH);
            y += launchH + gap;

            foreach (var row in new[] { _rowJoin, _rowHost, _rowSettings, _rowMods })
            {
                row.Bounds = new Rectangle(x, y, columnW, rowH);
                y += rowH + rowGap;
            }

            _rectStatus = new Rectangle(x, y - rowGap + gap, columnW, statusH);
            int btnW = _btnUpdates.Width;
            int btnH = Theme.S(34);
            _btnUpdates.Bounds = new Rectangle(
                _rectStatus.Right - btnW - Theme.S(16),
                _rectStatus.Y + (_rectStatus.Height - btnH) / 2,
                btnW,
                btnH);

            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (ClientRectangle.Width <= 0 || ClientRectangle.Height <= 0 || _rectStatus.Width <= 0) return;

            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            DrawRoundedSurface(g, _rectStatus, Theme.S(8), Theme.CardLit, Theme.ControlStroke);

            int dotSize = Theme.S(10);
            int dotX = _rectStatus.X + Theme.S(18);
            int dotY = _rectStatus.Y + (_rectStatus.Height - dotSize) / 2;
            using (var dot = new SolidBrush(_statusReady ? StatusGreen : StatusAmber))
                g.FillEllipse(dot, dotX, dotY, dotSize, dotSize);

            var flags = TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            int textX = _rectStatus.X + Theme.S(42);
            int textW = Math.Max(Theme.S(100), _btnUpdates.Left - textX - Theme.S(14));
            int titleH = TextRenderer.MeasureText("Ag", Theme.BodyStrong).Height;
            int subH = TextRenderer.MeasureText("Ag", Theme.Caption).Height;
            int y = _rectStatus.Y + (_rectStatus.Height - titleH - subH - Theme.S(2)) / 2;
            TextRenderer.DrawText(g, _gameStatus ?? _statusTitle, Theme.BodyStrong, new Rectangle(textX, y, textW, titleH), Theme.Text, flags);
            TextRenderer.DrawText(g, _statusSubtitle, Theme.Caption, new Rectangle(textX, y + titleH + Theme.S(2), textW, subH), Theme.TextSecondary, flags);
        }

        static GraphicsPath RoundedRectPath(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            int d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0)
            {
                path.AddRectangle(r);
                return path;
            }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        internal static void DrawRoundedSurface(Graphics g, Rectangle rect, int radius, Color fill, Color? stroke)
        {
            var r = new Rectangle(rect.X, rect.Y, Math.Max(1, rect.Width - 1), Math.Max(1, rect.Height - 1));
            using (var path = RoundedRectPath(r, radius))
            using (var brush = new SolidBrush(fill))
            {
                g.FillPath(brush, path);
                if (stroke.HasValue)
                {
                    using (var pen = new Pen(stroke.Value, 1f))
                        g.DrawPath(pen, path);
                }
            }
        }

        sealed class HomeRowCard : Button
        {
            readonly string _subtitle;
            readonly string _glyph;
            readonly bool _chevron;
            bool _hover;
            bool _down;
            string _badge;

            public HomeRowCard(string title, string subtitle, string glyph, bool chevron)
            {
                Text = title;
                _subtitle = subtitle;
                _glyph = glyph;
                _chevron = chevron;
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                Cursor = Cursors.Hand;
                AccessibleName = title;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            }

            public string Badge
            {
                get { return _badge; }
                set { if (_badge != value) { _badge = value; Invalidate(); } }
            }

            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _down = false; Invalidate(); }
            protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); _down = true; Invalidate(); }
            protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _down = false; Invalidate(); }
            protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
            protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Theme.Window);

                Color fill = Enabled && (_hover || _down) ? Theme.Control : Theme.CardLit;
                DrawRoundedSurface(g, ClientRectangle, Theme.S(8), fill, Focused ? Theme.Accent : Theme.ControlStroke);

                Color ink = Enabled ? Theme.Text : Theme.TextSecondary;
                Color soft = Theme.TextSecondary;
                Theme.Glyph(g, _glyph, Theme.Icons(15f), new Rectangle(Theme.S(14), 0, Theme.S(24), Height), ink);

                var flags = TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
                int right = Width - Theme.S(16);
                if (_chevron)
                {
                    Theme.Glyph(g, "\uE76C", Theme.Icons(11f), new Rectangle(right - Theme.S(16), 0, Theme.S(16), Height), soft);
                    right -= Theme.S(22);
                }
                if (_badge != null)
                {
                    var size = TextRenderer.MeasureText(g, _badge, Theme.Caption, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                    var pill = new Rectangle(right - size.Width - Theme.S(16), (Height - size.Height - Theme.S(6)) / 2,
                        size.Width + Theme.S(16), size.Height + Theme.S(6));
                    DrawRoundedSurface(g, pill, pill.Height / 2, Theme.Control, Theme.ControlStroke);
                    TextRenderer.DrawText(g, _badge, Theme.Caption, pill, soft,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                    right = pill.Left - Theme.S(10);
                }

                int textX = Theme.S(48);
                int textW = Math.Max(10, right - textX);
                int titleH = TextRenderer.MeasureText("Ag", Theme.BodyStrong).Height;
                int subH = TextRenderer.MeasureText("Ag", Theme.Caption).Height;
                int y = (Height - titleH - subH - Theme.S(2)) / 2;
                TextRenderer.DrawText(g, Text, Theme.BodyStrong, new Rectangle(textX, y, textW, titleH), ink, flags);
                TextRenderer.DrawText(g, _subtitle, Theme.Caption, new Rectangle(textX, y + titleH + Theme.S(2), textW, subH), soft, flags);

                if (Focused)
                    Theme.FocusRing(g, ClientRectangle);
            }
        }

        sealed class HomeLaunchButton : Button
        {
            readonly string _heading;
            readonly string _subtitle;
            bool _hover;
            bool _down;
            float _angle;

            public string BusyText { get; set; }
            public bool Spinning { get; set; }

            public HomeLaunchButton(string heading, string subtitle)
            {
                _heading = heading;
                _subtitle = subtitle;
                Text = heading;
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                Cursor = Cursors.Hand;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            }

            public void Spin()
            {
                if (!Spinning) return;
                _angle = (_angle + 18f) % 360f;
                Invalidate();
            }

            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _down = false; Invalidate(); }
            protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); _down = true; Invalidate(); }
            protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _down = false; Invalidate(); }
            protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
            protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (Width <= 4 || Height <= 4) return;
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Theme.Window);

                Color fill = (!Enabled && BusyText == null) ? Theme.Control
                    : BusyText != null ? Theme.Accent
                    : _down ? Theme.Accent
                    : _hover ? Theme.AccentHover : Theme.Accent;
                Color ink = (!Enabled && BusyText == null) ? Theme.TextSecondary : Theme.OnAccent;
                DrawRoundedSurface(g, ClientRectangle, Theme.S(8), fill, null);

                var flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
                string title = BusyText ?? _heading;
                var titleSize = TextRenderer.MeasureText(g, title, Theme.Title, Size.Empty, flags);
                var subSize = TextRenderer.MeasureText(g, _subtitle, Theme.Body, Size.Empty, flags);
                int icon = Theme.S(28);
                int space = Theme.S(14);
                int textW = Math.Min(Width - icon - space - Theme.S(32), Math.Max(titleSize.Width, subSize.Width));
                int x = (Width - icon - space - textW) / 2;
                int y = (Height - titleSize.Height - subSize.Height) / 2;

                if (Spinning)
                {
                    int ring = Theme.S(22);
                    using (var pen = new Pen(ink, Theme.S(3)))
                        g.DrawArc(pen, x + (icon - ring) / 2, (Height - ring) / 2, ring, ring, _angle, 270);
                }
                else
                {
                    Theme.Glyph(g, "\uE768", Theme.Icons(18f), new Rectangle(x, 0, icon, Height), ink);
                }

                int textX = x + icon + space;
                TextRenderer.DrawText(g, title, Theme.Title, new Rectangle(textX, y, textW, titleSize.Height), ink, flags);
                TextRenderer.DrawText(g, _subtitle, Theme.Body, new Rectangle(textX, y + titleSize.Height, textW, subSize.Height), ink,
                    flags | TextFormatFlags.EndEllipsis);

                if (Focused)
                    Theme.FocusRing(g, ClientRectangle);
            }
        }
    }
}
