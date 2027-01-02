// MIT License - Copyright (c) 2026 Corey Willis
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CoCHD
{
    public sealed partial class LauncherForm : Form
    {
        readonly string _gameDir;
        readonly string _snapshotDir;
        PatchSettings _settings;
        readonly List<Control> _pages = new List<Control>();
        readonly List<string> _pageKeys = new List<string>();
        readonly List<NavItem> _navItems = new List<NavItem>();
        readonly Panel _host;
        readonly Panel _navPanel;
        readonly Panel _bottomBar;
        readonly Label _lblStatus;
        readonly Panel _padBanner;
        readonly Label _padLabel;
        readonly System.Windows.Forms.Timer _padTimer;
        PadButtons _prevPadButtons;
        PadButtons _repeatDir;
        long _repeatAtMs;
        bool _padWasConnected;
        bool _padIsPlayStation;
        bool _padIsNintendo;
        string _padLastName = "";
        string _padFocusedTitle = "";
        ControllerDiagramCard _controllerDiagram;
        Label _lblPadStatusDesc;
        Label _lblPadGyroDesc;
        Label _lblPadBindDesc;
        readonly FluentButton _btnPlay;
        readonly FluentButton _btnApply;
        readonly FluentButton _btnClose;
        readonly FluentButton _btnHome;
        readonly Label _lblQuote;
        readonly System.Windows.Forms.Timer _onlineTimer = new System.Windows.Forms.Timer { Interval = 10000 };
        bool _onlineChecking;
        readonly Stopwatch _onlineChecked = new Stopwatch();
        bool _dirty;

        public LauncherForm(string gameDir, string snapshotDir)
        {
            _gameDir = gameDir ?? "";
            _snapshotDir = snapshotDir;
            _settings = PatchSettings.Load(_gameDir);

            AutoScaleMode = AutoScaleMode.None;
            Text = "Dark Corners of the Earth Launcher";
            ClientSize = new Size(Theme.S(980), Theme.S(760));
            MinimumSize = new Size(Theme.S(860), Theme.S(640));
            StartPosition = FormStartPosition.CenterScreen;
            Font = Theme.Body;
            Theme.StyleFrame(this);

            int pad = Theme.S(16);

            var topBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = Theme.S(142),
                BackColor = Theme.Window,
                Padding = new Padding(pad, Theme.S(12), pad, Theme.S(12)),
            };
            this.hero = new HeroBanner
            {
                Dock = DockStyle.Fill,
                Kicker = "CALL OF CTHULHU",
                Heading = "Dark Corners of the Earth",
                Meta = "Launcher  \u00B7  Version " + Version.Text,
            };
            check.Steam = Game.IsSteamDir(_gameDir);
            topBar.Controls.Add(this.hero);
            BuildEditionChoice();
            _btnHome = Theme.Button("Home", false, "\uE72B").Fit(96);
            _btnHome.Height = Theme.S(34);
            _btnHome.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnHome.Backdrop = g => { this.hero.PaintBackdrop(g, _btnHome); return true; };
            _btnHome.Visible = false;
            _btnHome.Click += (s, e) => ShowPageByKey("home");
            _btnHome.Enter += (s, e) => { _padFocusedTitle = "Home"; UpdatePadBanner(); };
            this.hero.Controls.Add(_btnHome);
            this.hero.Resize += (s, e) => PositionHeroControls();

            var bottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = Theme.S(64),
                BackColor = Theme.Window,
                Padding = new Padding(pad, Theme.S(12), pad, Theme.S(14)),
            };
            _btnPlay = new FluentButton
            {
                Text = "Play",
                Primary = true,
                Width = Theme.S(134),
                Height = Theme.S(38),
                Dock = DockStyle.Right,
            };
            _btnPlay.Click += (s, e) => Play();
            _btnPlay.Enter += (s, e) => { _padFocusedTitle = "Play"; UpdatePadBanner(); };

            var gap1 = new Panel { Dock = DockStyle.Right, Width = Theme.S(10), BackColor = Color.Transparent };
            _btnApply = new FluentButton
            {
                Text = "Apply",
                Width = Theme.S(124),
                Height = Theme.S(38),
                Dock = DockStyle.Right,
            };
            _btnApply.Click += (s, e) => SaveSettings();
            _btnApply.Enter += (s, e) => { _padFocusedTitle = "Apply"; UpdatePadBanner(); };

            var gap2 = new Panel { Dock = DockStyle.Right, Width = Theme.S(10), BackColor = Color.Transparent };
            _btnClose = new FluentButton
            {
                Text = "Close",
                Width = Theme.S(120),
                Height = Theme.S(38),
                Dock = DockStyle.Right,
            };
            _btnClose.Click += (s, e) => Close();
            _btnClose.Enter += (s, e) => { _padFocusedTitle = "Close"; UpdatePadBanner(); };

            _lblStatus = new Label
            {
                Text = string.IsNullOrEmpty(_gameDir) ? "No game folder selected." : DisplayGameDir,
                Font = Theme.Caption,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                UseMnemonic = false,
            };
            bottom.Controls.Add(_lblStatus);
            bottom.Controls.Add(_btnClose);
            bottom.Controls.Add(gap2);
            bottom.Controls.Add(_btnApply);
            bottom.Controls.Add(gap1);
            bottom.Controls.Add(_btnPlay);

            var body = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.Window,
                Padding = new Padding(pad, 0, pad, 0),
            };

            var nav = new Panel
            {
                Dock = DockStyle.Left,
                Width = Theme.S(224),
                BackColor = Theme.Window,
                Padding = new Padding(0, 0, Theme.S(14), 0),
            };
            _lblQuote = new Label
            {
                Text = "\"That is not dead\r\nwhich can eternal lie ...\"",
                Font = Theme.Caption,
                ForeColor = Theme.TextDisabled,
                BackColor = Color.Transparent,
                Dock = DockStyle.Bottom,
                Height = Theme.S(54),
                Padding = new Padding(Theme.S(10), Theme.S(4), 0, 0),
                UseMnemonic = false,
                AutoEllipsis = true,
            };
            if (string.IsNullOrEmpty(_snapshotDir))
            {
                string picked = Quotes.Pick();
                if (!string.IsNullOrEmpty(picked))
                    _lblQuote.Text = "\"" + picked + "\"";
            }
            var navList = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.Window,
                AutoScroll = true,
            };
            navList.HandleCreated += (s, e) => Theme.StyleScrollBars(navList);
            nav.Controls.Add(navList);
            nav.Controls.Add(_lblQuote);

            _host = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.Window,
            };

            body.Controls.Add(_host);
            body.Controls.Add(nav);
            _navPanel = nav;
            _bottomBar = bottom;

            _padBanner = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = Theme.S(34),
                BackColor = Theme.CardLit,
                Padding = new Padding(pad, 0, pad, 0),
                Visible = false,
            };
            var padIcon = new Label
            {
                Text = Theme.GlyphGamepad,
                Font = Theme.Icon16,
                ForeColor = Theme.Accent,
                BackColor = Color.Transparent,
                Dock = DockStyle.Left,
                Width = Theme.S(28),
                TextAlign = ContentAlignment.MiddleCenter,
            };
            _padLabel = new Label
            {
                Text = "",
                Font = Theme.Caption,
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false,
            };
            _padBanner.Controls.Add(_padLabel);
            _padBanner.Controls.Add(padIcon);

            Controls.Add(body);
            Controls.Add(_padBanner);
            Controls.Add(bottom);
            Controls.Add(topBar);

            AddPage("home", "Home", "\uE80F", BuildHomePage());
            AddPage("display", "Display", Theme.GlyphBright, BuildDisplayPage());
            AddPage("graphics", "Graphics", Theme.GlyphFilter, BuildGraphicsPage());
            AddPage("reshade", "ReShade", Theme.GlyphColor, BuildReShadePage());
            AddPage("compatibility", "Compatibility", "\uE950", BuildCompatibilityPage());
            AddPage("sound", "Sound", "\uE767", BuildSoundPage());
            AddPage("mouse-keyboard", "Mouse & Keyboard", "\uE765", BuildMouseKeyboardPage());
            AddPage("controller", "Controller", Theme.GlyphGamepad, BuildControllerPage());
            AddPage("game", "Game", "\uE82D", BuildGamePage());
            AddPage("accessibility", "Accessibility", "\uE776", BuildAccessibilityPage());
            AddPage("cheats", "Cheats", Theme.GlyphCode, BuildCheatsPage());
            AddPage("mods", "Mods", Theme.GlyphPuzzle, BuildModsPage());
            AddPage("multiplayer", "Multiplayer", "\uE716", BuildMultiplayerPage());
            AddPage("settings", "Settings", "\uE713", BuildSettingsPage());
            AddPage("about", "About", Theme.GlyphInfo, BuildAboutPage());

            for (int i = _navItems.Count - 1; i >= 0; i--)
                navList.Controls.Add(_navItems[i]);

            LoadAccessibility();
            ShowReShade();
            BuildSimpleSwitch();
            PositionHeroControls();
            ShowPage(0);

            _padTimer = new System.Windows.Forms.Timer { Interval = 33 };
            _padTimer.Tick += OnPadTick;
            _onlineTimer.Tick += (s, e) =>
            {
                if (Form.ActiveForm != null && WindowState != FormWindowState.Minimized)
                    RefreshOnlinePlayers();
            };

            Activated += (s, e) => RefreshOnlinePlayers();
            Shown += (s, e) =>
            {
                if (!string.IsNullOrEmpty(_snapshotDir))
                {
                    CaptureAllSnapshots(_snapshotDir);
                    Close();
                    return;
                }
                Pad.Start();
                MessageDialog.PollController = PollDialogPad;
                _padTimer.Start();
                _onlineTimer.Start();
                RefreshOnlinePlayers(true);
                if (!Quotes.Cached && !string.IsNullOrEmpty(_gameDir))
                {
                    string tool = ModTool();
                    string dirCopy = _gameDir;
                    if (!string.IsNullOrEmpty(tool))
                    {
                        ThreadPool.QueueUserWorkItem(ignored =>
                        {
                            if (!Quotes.Build(tool, dirCopy))
                                return;
                            string picked = Quotes.Pick();
                            if (string.IsNullOrEmpty(picked))
                                return;
                            try
                            {
                                if (!IsDisposed && IsHandleCreated)
                                    BeginInvoke(new Action(() =>
                                    {
                                        if (!IsDisposed && _lblQuote != null)
                                            _lblQuote.Text = "\"" + picked + "\"";
                                    }));
                            }
                            catch (InvalidOperationException) { }
                        });
                    }
                }
                UpdateCheck.OnStart(this, _gameDir);
                ContinueFromSteam();
            };
            FormClosing += (s, e) =>
            {
                MessageDialog.PollController = null;
                _onlineTimer.Stop();
                _padTimer.Stop();
                Pad.Stop();
            };
            Disposed += (s, e) => _onlineTimer.Dispose();
        }

        void PositionHeroControls()
        {
            if (this.hero == null) return;
            if (chkSimple != null)
                chkSimple.Location = new Point(this.hero.Width - Theme.S(24) - chkSimple.Width, Theme.S(22));
            if (_btnHome != null)
            {
                int right = chkSimple != null ? chkSimple.Left - Theme.S(10) : this.hero.Width - Theme.S(24);
                _btnHome.Location = new Point(right - _btnHome.Width, Theme.S(22));
            }
            if (editionChoice != null)
                editionChoice.Left = this.hero.Width - Theme.S(24) - editionChoice.Width;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Alt | Keys.Left))
            {
                bool onHome = page >= 0 && page < _pageKeys.Count && _pageKeys[page] == "home";
                if (!onHome)
                {
                    ShowPageByKey("home");
                    return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void UpdateCatchupButton()
        {
            if (_btnMpCatchup != null && !_btnMpCatchup.IsDisposed)
            {
                bool running = false;
                try { running = playing != null && !playing.HasExited; }
                catch (InvalidOperationException) { }
                _btnMpCatchup.Enabled = running;
            }
        }

        void SetGameButtonsEnabled(bool enabled)
        {
            if (_btnPlay != null && !_btnPlay.IsDisposed) _btnPlay.Enabled = enabled;
            if (_btnMpHost != null && !_btnMpHost.IsDisposed) _btnMpHost.Enabled = enabled;
            if (_btnMpJoin != null && !_btnMpJoin.IsDisposed) _btnMpJoin.Enabled = enabled;
            UpdateCatchupButton();
        }

        void RefreshOnlinePlayers(bool force = false)
        {
            if (!string.IsNullOrEmpty(_snapshotDir) || _onlineChecking || (playing != null && !playing.HasExited))
                return;
            bool onHome = page >= 0 && page < _pageKeys.Count && _pageKeys[page] == "home";
            if (!onHome)
                return;
            if (!force && _onlineChecked.IsRunning && _onlineChecked.ElapsedMilliseconds < 5000)
                return;
            string server = (tbMpServer != null && !string.IsNullOrWhiteSpace(tbMpServer.Box.Text))
                ? tbMpServer.Box.Text.Trim()
                : PsyNetServer;
            _onlineChecking = true;
            _onlineChecked.Restart();
            ThreadPool.QueueUserWorkItem(ignored =>
            {
                int? count;
                try { count = QueryOnlinePlayerCount(server); }
                catch (Exception) { count = null; }
                try
                {
                    if (!IsDisposed && IsHandleCreated)
                        BeginInvoke(new Action(() =>
                        {
                            _onlineChecking = false;
                            if (IsDisposed) return;
                            if (_homePanel != null && !_homePanel.IsDisposed)
                                _homePanel.SetOnlinePlayers(count);
                            _onlineTimer.Interval = count == 0 ? 10000 : 30000;
                        }));
                }
                catch (InvalidOperationException) { _onlineChecking = false; }
            });
        }

        static int PollDialogPad()
        {
            PadState st = Pad.Poll();
            if (!st.Connected) return 0;
            int mask = 0;
            if ((st.Buttons & (PadButtons.Left | PadButtons.Up)) != 0 || st.LX < -0.55f || st.LY < -0.55f) mask |= 1;
            if ((st.Buttons & (PadButtons.Right | PadButtons.Down)) != 0 || st.LX > 0.55f || st.LY > 0.55f) mask |= 2;
            if ((st.Buttons & PadButtons.A) != 0) mask |= 4;
            if ((st.Buttons & PadButtons.B) != 0) mask |= 8;
            return mask;
        }

        void UpdatePadBanner()
        {
            if (!_padWasConnected || _padLabel == null) return;
            string focusPart = string.IsNullOrEmpty(_padFocusedTitle) ? "" : "  \u00B7  Selected: " + _padFocusedTitle;
            if (_padIsPlayStation)
                _padLabel.Text = _padLastName + focusPart + "  (L1/R1 tabs, \u2191\u2193 move, \u2190\u2192 adjust, \u00D7 select, \u25A1 apply, \u25B3 KISS, \u25CB back/close, Options play)";
            else
                _padLabel.Text = _padLastName + focusPart + "  (LB/RB tabs, \u2191\u2193 move, \u2190\u2192 adjust, A select, X apply, Y KISS, B back/close, Start play)";
        }

        static void CollectPageControls(Control parent, List<Control> result)
        {
            if (parent == null || !parent.Visible) return;
            foreach (Control c in parent.Controls)
            {
                if (!c.Visible || !c.Enabled) continue;
                if (c is ToggleSwitch || c is FluentSlider || c is FluentCombo || c is FluentButton || c is Button || c is TextBox || c is FluentCheckBox)
                    result.Add(c);
                else if (c.HasChildren)
                    CollectPageControls(c, result);
            }
        }

        List<Control> GetPageFocusables(int pageIdx)
        {
            var list = new List<Control>();
            if (pageIdx < 0 || pageIdx >= _pages.Count) return list;
            CollectPageControls(_pages[pageIdx], list);
            return list;
        }

        List<Control> GetFooterFocusables()
        {
            var list = new List<Control>();
            if (_btnClose != null && _btnClose.Visible && _btnClose.Enabled) list.Add(_btnClose);
            if (_btnApply != null && _btnApply.Visible && _btnApply.Enabled) list.Add(_btnApply);
            if (_btnPlay != null && _btnPlay.Visible && _btnPlay.Enabled) list.Add(_btnPlay);
            return list;
        }

        List<Control> GetNavFocusables(int pageIdx)
        {
            var list = new List<Control>();
            if (_btnHome != null && _btnHome.Visible && _btnHome.Enabled) list.Add(_btnHome);
            if (chkSimple != null && chkSimple.Visible && chkSimple.Enabled) list.Add(chkSimple);
            list.AddRange(GetPageFocusables(pageIdx));
            list.AddRange(GetFooterFocusables());
            return list;
        }

        static void ScrollCardIntoView(Control card)
        {
            Control p = card != null ? card.Parent : null;
            while (p != null)
            {
                var sp = p as ScrollableControl;
                if (sp != null && sp.AutoScroll)
                {
                    sp.ScrollControlIntoView(card);
                    break;
                }
                p = p.Parent;
            }
        }

        void WireCardFocus(CardPanel card, Control target, string title)
        {
            if (card == null || target == null) return;
            target.TabStop = true;
            target.Enter += (s, e) =>
            {
                card.FocusedCard = true;
                card.Invalidate(true);
                _padFocusedTitle = title ?? "";
                ScrollCardIntoView(card);
                UpdatePadBanner();
            };
            target.Leave += (s, e) =>
            {
                card.FocusedCard = false;
                card.Invalidate(true);
            };
            card.Click += (s, e) => { if (target.CanFocus) target.Focus(); };
        }

        void FocusFirstInPage(int pageIdx)
        {
            var items = GetPageFocusables(pageIdx);
            if (items.Count > 0)
            {
                Theme.FocusVisible = true;
                items[0].Focus();
            }
            else
            {
                _padFocusedTitle = "";
                UpdatePadBanner();
            }
        }

        Control GetFocusedLeafControl()
        {
            Control ac = ActiveControl;
            while (ac is ContainerControl)
            {
                Control inner = ((ContainerControl)ac).ActiveControl;
                if (inner == null || inner == ac) break;
                ac = inner;
            }
            if (ac == null)
            {
                var items = GetNavFocusables(page);
                for (int i = 0; i < items.Count; i++)
                    if (items[i].Focused || items[i].ContainsFocus) return items[i];
            }
            return ac;
        }

        void MovePageFocus(int delta)
        {
            var items = GetNavFocusables(page);
            if (items.Count == 0) return;
            Theme.FocusVisible = true;
            Control cur = GetFocusedLeafControl();
            int idx = items.IndexOf(cur);
            if (idx < 0)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    if (items[i].ContainsFocus) { idx = i; break; }
                }
            }
            int next;
            if (idx < 0)
                next = delta > 0 ? 0 : items.Count - 1;
            else
                next = Math.Max(0, Math.Min(items.Count - 1, idx + delta));
            items[next].Focus();
        }

        void OnPadTick(object sender, EventArgs e)
        {
            PadState st = Pad.Poll();
            bool isNin = st.Connected && !st.IsPlayStation && (st.IsNintendo || Pad.IsNintendoDeviceName(st.DeviceName));
            if (st.Connected != _padWasConnected || (st.Connected && (st.DeviceName != _padLastName || st.IsPlayStation != _padIsPlayStation || isNin != _padIsNintendo)))
            {
                _padWasConnected = st.Connected;
                _padIsPlayStation = st.IsPlayStation;
                _padIsNintendo = isNin;
                _padLastName = st.DeviceName ?? "";
                if (_controllerDiagram != null)
                    _controllerDiagram.Style = (st.Connected && st.IsPlayStation) ? PadLayoutStyle.PlayStation : isNin ? PadLayoutStyle.Nintendo : PadLayoutStyle.Xbox;
                if (_lblPadStatusDesc != null && !_lblPadStatusDesc.IsDisposed)
                    _lblPadStatusDesc.Text = PadConnectedStatusText();
                if (_lblPadGyroDesc != null && !_lblPadGyroDesc.IsDisposed)
                    _lblPadGyroDesc.Text = PadGyroSupportText();
                if (st.Connected)
                {
                    UpdatePadBanner();
                    _padBanner.Visible = true;
                }
                else
                {
                    _padBanner.Visible = false;
                }
            }
            FluentCombo openCombo = FluentCombo.ActiveDropDown;
            bool dropHere = openCombo != null && !openCombo.IsDisposed && openCombo.FindForm() == this;
            if (!st.Connected || !(ContainsFocus || dropHere) || (playing != null && !playing.HasExited))
            {
                _prevPadButtons = st.Buttons;
                _repeatDir = PadButtons.None;
                return;
            }

            PadButtons cur = st.Buttons;
            // Dominant-axis stick filter prevents diagonal thumbstick pushes from triggering both Move and Adjust.
            float ax = Math.Abs(st.LX), ay = Math.Abs(st.LY);
            const float stickThresh = 0.55f;
            if (ay >= ax && ay > stickThresh)
                cur |= st.LY < 0 ? PadButtons.Up : PadButtons.Down;
            else if (ax > ay && ax > stickThresh)
                cur |= st.LX < 0 ? PadButtons.Left : PadButtons.Right;

            PadButtons pressed = cur & ~_prevPadButtons;
            _prevPadButtons = cur;

            long now = Environment.TickCount;
            PadButtons dir = cur & (PadButtons.Up | PadButtons.Down | PadButtons.Left | PadButtons.Right);
            PadButtons navPress = pressed & (PadButtons.Up | PadButtons.Down | PadButtons.Left | PadButtons.Right);
            if (navPress != PadButtons.None)
            {
                _repeatDir = navPress;
                _repeatAtMs = now + 380;
            }
            else if (dir != PadButtons.None && (dir & _repeatDir) != PadButtons.None && now >= _repeatAtMs)
            {
                navPress = _repeatDir;
                _repeatAtMs = now + 140;
            }
            else if (dir == PadButtons.None)
            {
                _repeatDir = PadButtons.None;
            }

            if (dropHere)
            {
                if ((navPress & (PadButtons.Down | PadButtons.Right)) != 0)
                    openCombo.MoveDropSelection(1);
                else if ((navPress & (PadButtons.Up | PadButtons.Left)) != 0)
                    openCombo.MoveDropSelection(-1);
                else if ((pressed & PadButtons.A) != 0)
                    openCombo.ConfirmDropSelection();
                else if ((pressed & PadButtons.B) != 0)
                    openCombo.Close();
                return;
            }

            bool onHome = page >= 0 && page < _pageKeys.Count && _pageKeys[page] == "home";
            if (!onHome && (pressed & PadButtons.LB) != 0)
            {
                ShowPage(PageAfter(page, -1));
                FocusFirstInPage(page);
                return;
            }
            if (!onHome && (pressed & PadButtons.RB) != 0)
            {
                ShowPage(PageAfter(page, 1));
                FocusFirstInPage(page);
                return;
            }
            if ((pressed & PadButtons.Start) != 0)
            {
                Play();
                return;
            }
            Control leaf = GetFocusedLeafControl();
            if (!(leaf is TextBox))
            {
                if ((pressed & PadButtons.X) != 0)
                {
                    Theme.FocusVisible = true;
                    SaveSettings();
                    return;
                }
                if ((pressed & PadButtons.Y) != 0)
                {
                    if (!onHome && chkSimple != null && chkSimple.Visible)
                    {
                        Theme.FocusVisible = true;
                        chkSimple.Checked = !chkSimple.Checked;
                    }
                    return;
                }
            }
            if ((navPress & (PadButtons.Left | PadButtons.Right)) != 0)
            {
                int delta = (navPress & PadButtons.Right) != 0 ? 1 : -1;
                var sl = leaf as FluentSlider;
                if (sl != null)
                {
                    Theme.FocusVisible = true;
                    int step = Math.Max(1, (sl.Maximum - sl.Minimum) / 20);
                    sl.Value = Math.Max(sl.Minimum, Math.Min(sl.Maximum, sl.Value + delta * step));
                    return;
                }
                var fc = leaf as FluentCombo;
                if (fc != null)
                {
                    Theme.FocusVisible = true;
                    fc.Step(delta);
                    return;
                }
                var sw = leaf as ToggleSwitch;
                if (sw != null)
                {
                    Theme.FocusVisible = true;
                    sw.Checked = delta > 0;
                    return;
                }
                var footer = GetFooterFocusables();
                int fi = footer.IndexOf(leaf);
                if (fi >= 0)
                {
                    Theme.FocusVisible = true;
                    int fnext = Math.Max(0, Math.Min(footer.Count - 1, fi + delta));
                    footer[fnext].Focus();
                    return;
                }
                if (delta > 0 && leaf is NavItem)
                {
                    FocusFirstInPage(page);
                    return;
                }
                // Never jump tabs or move vertically when pressing Left/Right on a non-adjustable control.
                return;
            }
            if ((navPress & PadButtons.Down) != 0)
            {
                MovePageFocus(1);
                return;
            }
            if ((navPress & PadButtons.Up) != 0)
            {
                MovePageFocus(-1);
                return;
            }
            if ((pressed & PadButtons.A) != 0)
            {
                Theme.FocusVisible = true;
                if (leaf is Button) ((Button)leaf).PerformClick();
                else if (leaf is ToggleSwitch) ((ToggleSwitch)leaf).Checked = !((ToggleSwitch)leaf).Checked;
                else if (leaf is FluentCheckBox) ((FluentCheckBox)leaf).Checked = !((FluentCheckBox)leaf).Checked;
                else if (leaf is FluentCombo) ((FluentCombo)leaf).DroppedDown = !((FluentCombo)leaf).DroppedDown;
                else if (leaf is NavItem) FocusFirstInPage(page);
                else FocusFirstInPage(page);
                return;
            }
            if ((pressed & PadButtons.B) != 0)
            {
                if (leaf is FluentCombo && ((FluentCombo)leaf).DroppedDown)
                    ((FluentCombo)leaf).DroppedDown = false;
                else if (!onHome)
                    ShowPageByKey("home");
                else
                    Close();
            }
        }

        void MarkDirty()
        {
            _dirty = true;
            _lblStatus.Text = "Unsaved changes. Click Apply or Play to save.";
        }

        bool SaveIfDirty()
        {
            return !_dirty || SaveSettings();
        }

        TextBox _customResBox;

        bool SaveSettings()
        {
            if (_customResBox != null)
            {
                string raw = (_customResBox.Text ?? "").Trim();
                int cw, ch;
                if (!string.IsNullOrEmpty(raw) && !PatchSettings.TryParseCustom(raw, out cw, out ch))
                {
                    SetStatus("Invalid custom resolution. Enter WxH (640x480 to 7680x4320) or leave blank.", Ink.Warn);
                    return false;
                }
            }
            try
            {
                TakeAccessibility();
                SaveReShade();
                _settings.Save(_gameDir);
                SaveCheats();
                _dirty = false;
                _lblStatus.Text = "Settings saved to " + PatchSettings.CocHdIni;
                return true;
            }
            catch (Exception ex)
            {
                _lblStatus.Text = "Failed to save settings: " + ex.Message;
                return false;
            }
        }

        void AddPage(string key, string title, string glyph, Control panel)
        {
            int idx = _pages.Count;
            panel.Dock = DockStyle.Fill;
            panel.Visible = false;
            _pageKeys.Add(key);
            _pages.Add(panel);
            _host.Controls.Add(panel);

            var item = new NavItem(title, glyph);
            item.Dock = DockStyle.Top;
            item.Height = Theme.S(32);
            item.Click += (s, e) => ShowPage(idx);
            _navItems.Add(item);
            pageSnapshotNames.Add(key);
            pages.Add(panel);
            navItems.Add(item);
        }

        void ShowPage(int index)
        {
            this.page = index;
            bool onHome = index >= 0 && index < _pageKeys.Count && _pageKeys[index] == "home";
            if (_navPanel != null) _navPanel.Visible = !onHome;
            if (_bottomBar != null) _bottomBar.Visible = !onHome;
            if (_btnHome != null) _btnHome.Visible = !onHome;
            if (chkSimple != null) chkSimple.Visible = !onHome;
            for (int i = 0; i < _pages.Count; i++)
            {
                _pages[i].Visible = (i == index);
                _navItems[i].Active = (i == index);
                _navItems[i].Invalidate();
            }
            if (onHome)
            {
                RefreshHomeStatus();
                if (_homePanel != null) _homePanel.PerformLayout();
                RefreshOnlinePlayers();
            }
        }

        Panel NewPageShell(string heading, out FlowLayoutPanel stack)
        {
            var page = new Panel { BackColor = Theme.Window };
            var scroll = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = Theme.Window,
            };
            scroll.HandleCreated += (s, e) => Theme.StyleScrollBars(scroll);
            var lbl = new Label
            {
                Text = heading,
                UseMnemonic = false,
                Font = Theme.Title,
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = Theme.S(44),
                TextAlign = ContentAlignment.MiddleLeft,
            };
            stack = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Top,
                BackColor = Theme.Window,
                Padding = new Padding(0, Theme.S(6), Theme.S(6), Theme.S(12)),
            };
            var hostStack = stack;
            scroll.Resize += (s, e) =>
            {
                int w = Math.Max(Theme.S(460), scroll.ClientSize.Width - Theme.S(12));
                foreach (Control c in hostStack.Controls) c.Width = w;
            };
            scroll.Controls.Add(stack);
            page.Controls.Add(scroll);
            page.Controls.Add(lbl);
            return page;
        }

        static int MeasureCardDescHeight(string desc, int width)
        {
            if (string.IsNullOrEmpty(desc)) return Theme.S(28);
            int measured = TextRenderer.MeasureText(desc, Theme.Caption, new Size(Math.Max(Theme.S(120), width), 0),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + Theme.S(4);
            return Math.Max(Theme.S(28), measured);
        }

        CardPanel MakeToggleCard(string glyph, string title, string desc, bool value, Action<bool> onChanged)
        {
            int descW = Theme.S(500);
            int descH = MeasureCardDescHeight(desc, descW);
            int cardH = Math.Max(Theme.S(74), Theme.S(36) + descH + Theme.S(12));
            var card = new CardPanel
            {
                Width = Theme.S(700),
                Height = cardH,
                Margin = new Padding(0, 0, 0, Theme.S(10)),
            };
            var icon = new Label
            {
                Text = glyph,
                Font = Theme.Icon16,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Left = Theme.S(18),
                Top = (cardH - Theme.S(26)) / 2,
                Width = Theme.S(28),
                Height = Theme.S(26),
            };
            var lblTitle = new Label
            {
                Text = title,
                UseMnemonic = false,
                Font = Theme.BodyStrong,
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Left = Theme.S(54),
                Top = Theme.S(14),
                AutoSize = true,
            };
            var lblDesc = new Label
            {
                Text = desc,
                UseMnemonic = false,
                Font = Theme.Caption,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Left = Theme.S(54),
                Top = Theme.S(36),
                Width = Theme.S(520),
                Height = descH,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            };
            var sw = new ToggleSwitch
            {
                Checked = value,
                AccessibleName = title,
                Left = card.Width - Theme.S(64),
                Top = (cardH - Theme.S(24)) / 2,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
            var lblState = new Label
            {
                Text = value ? "On" : "Off",
                UseMnemonic = false,
                Font = Theme.Caption,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Left = card.Width - Theme.S(104),
                Top = (cardH - Theme.S(20)) / 2,
                Width = Theme.S(36),
                Height = Theme.S(20),
                TextAlign = ContentAlignment.MiddleRight,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
            sw.CheckedChanged += (s, e) =>
            {
                lblState.Text = sw.Checked ? "On" : "Off";
                onChanged(sw.Checked);
                MarkDirty();
            };
            card.Controls.AddRange(new Control[] { icon, lblTitle, lblDesc, lblState, sw });
            WireCardFocus(card, sw, title);
            return card;
        }

        CardPanel MakeSliderCard(string glyph, string title, string desc, int min, int max, int value, Func<int, string> format, Action<int> onChanged)
        {
            var card = new CardPanel
            {
                Width = Theme.S(700),
                Height = Theme.S(68),
                Margin = new Padding(0, 0, 0, Theme.S(10)),
            };
            var icon = new Label
            {
                Text = glyph,
                Font = Theme.Icon16,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Left = Theme.S(18),
                Top = Theme.S(21),
                Width = Theme.S(28),
                Height = Theme.S(26),
            };
            var lblTitle = new Label
            {
                Text = title,
                UseMnemonic = false,
                Font = Theme.BodyStrong,
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Left = Theme.S(54),
                Top = Theme.S(13),
                AutoSize = true,
            };
            var lblDesc = new Label
            {
                Text = desc,
                UseMnemonic = false,
                Font = Theme.Caption,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Left = Theme.S(54),
                Top = Theme.S(34),
                Width = Theme.S(360),
                Height = Theme.S(22),
                AutoEllipsis = true,
            };
            var lblVal = new Label
            {
                Text = format(value),
                UseMnemonic = false,
                Font = Theme.BodyStrong,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Width = Theme.S(58),
                Height = Theme.S(26),
                Top = Theme.S(21),
                Left = card.Width - Theme.S(18 + 58),
                TextAlign = ContentAlignment.MiddleRight,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
            var sl = new FluentSlider
            {
                Minimum = min,
                Maximum = max,
                Value = Math.Max(min, Math.Min(max, value)),
                AccessibleName = title,
                BackColor = Theme.CardLit,
                Width = Theme.S(172),
                Height = Theme.S(32),
                Top = Theme.S(18),
                Left = lblVal.Left - Theme.S(172 + 8),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
            sl.ValueChanged += (s, e) =>
            {
                lblVal.Text = format(sl.Value);
                onChanged(sl.Value);
                MarkDirty();
            };
            card.Controls.AddRange(new Control[] { icon, lblTitle, lblDesc, sl, lblVal });
            WireCardFocus(card, sl, title);
            return card;
        }

        CardPanel MakeComboCard(string glyph, string title, string desc, string[] items, int selectedIndex, Action<int> onChanged)
        {
            int descW = Theme.S(410);
            int descH = MeasureCardDescHeight(desc, descW);
            int cardH = Math.Max(Theme.S(74), Theme.S(36) + descH + Theme.S(12));
            var card = new CardPanel
            {
                Width = Theme.S(700),
                Height = cardH,
                Margin = new Padding(0, 0, 0, Theme.S(10)),
            };
            var icon = new Label
            {
                Text = glyph,
                Font = Theme.Icon16,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Left = Theme.S(18),
                Top = (cardH - Theme.S(26)) / 2,
                Width = Theme.S(28),
                Height = Theme.S(26),
            };
            var lblTitle = new Label
            {
                Text = title,
                UseMnemonic = false,
                Font = Theme.BodyStrong,
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Left = Theme.S(54),
                Top = Theme.S(14),
                AutoSize = true,
            };
            var lblDesc = new Label
            {
                Text = desc,
                UseMnemonic = false,
                Font = Theme.Caption,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Left = Theme.S(54),
                Top = Theme.S(36),
                Width = Theme.S(410),
                Height = descH,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            };
            var cb = new FluentCombo
            {
                AccessibleName = title,
                Left = card.Width - Theme.S(220),
                Top = (cardH - Theme.S(32)) / 2,
                Width = Theme.S(200),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
            cb.Items.AddRange(items);
            cb.SelectedIndex = Math.Max(0, Math.Min(items.Length - 1, selectedIndex));
            cb.SelectedIndexChanged += (s, e) => { onChanged(cb.SelectedIndex); MarkDirty(); };
            card.Controls.AddRange(new Control[] { icon, lblTitle, lblDesc, cb });
            WireCardFocus(card, cb, title);
            return card;
        }

        CardPanel MakeInfoCard(string glyph, string title, string desc)
        {
            Label ignored;
            return MakeInfoCard(glyph, title, desc, out ignored);
        }

        CardPanel MakeInfoCard(string glyph, string title, string desc, out Label lblDesc)
        {
            int descW = Theme.S(600);
            int descH = MeasureCardDescHeight(desc, descW);
            int cardH = Math.Max(Theme.S(76), Theme.S(36) + descH + Theme.S(12));
            var card = new CardPanel
            {
                Width = Theme.S(700),
                Height = cardH,
                Margin = new Padding(0, 0, 0, Theme.S(10)),
            };
            var icon = new Label
            {
                Text = glyph,
                Font = Theme.Icon16,
                ForeColor = Theme.Accent,
                BackColor = Color.Transparent,
                Left = Theme.S(18),
                Top = (cardH - Theme.S(26)) / 2,
                Width = Theme.S(28),
                Height = Theme.S(26),
            };
            var lblTitle = new Label
            {
                Text = title,
                UseMnemonic = false,
                Font = Theme.BodyStrong,
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Left = Theme.S(54),
                Top = Theme.S(14),
                AutoSize = true,
            };
            lblDesc = new Label
            {
                Text = desc,
                UseMnemonic = false,
                Font = Theme.Caption,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Left = Theme.S(54),
                Top = Theme.S(36),
                Width = Theme.S(620),
                Height = descH,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            };
            card.Controls.AddRange(new Control[] { icon, lblTitle, lblDesc });
            return card;
        }

        static readonly int[] ResolutionWidths = { 0, 1280, 1920, 2560, 3840 };

        static int ResolutionIndex(int width)
        {
            int idx = Array.IndexOf(ResolutionWidths, width);
            return idx >= 0 ? idx : 0;
        }

        void ShowPageByKey(string key)
        {
            for (int i = 0; i < _pageKeys.Count; i++)
            {
                if (string.Equals(_pageKeys[i], key, StringComparison.OrdinalIgnoreCase))
                {
                    ShowPage(i);
                    return;
                }
            }
        }

        string DisplayGameDir { get { return !string.IsNullOrEmpty(_snapshotDir) ? @"C:\Games\Call of Cthulhu - DCotE" : _gameDir; } }

        HomePagePanel _homePanel;

        void RefreshHomeStatus()
        {
            if (_homePanel == null) return;
            bool hasExe = !string.IsNullOrEmpty(_gameDir) && File.Exists(Path.Combine(_gameDir, Game.GameExe));
            bool hasHook = !string.IsNullOrEmpty(_gameDir) &&
                           File.Exists(Path.Combine(_gameDir, @"Engine\dinput8.dll")) &&
                           File.Exists(Path.Combine(_gameDir, @"Engine\scripts\CoCHD.asi"));
            string edition = check.Steam ? "Steam edition" : "GOG / retail edition";
            string resText = !string.IsNullOrEmpty(_settings.CustomResolution) ? _settings.CustomResolution
                : _settings.Resolution == 1280 ? "720p"
                : _settings.Resolution == 1920 ? "1080p"
                : _settings.Resolution == 2560 ? "1440p"
                : _settings.Resolution == 3840 ? "4K"
                : _settings.Resolution > 0 ? (_settings.Resolution + "w")
                : "Native";
            string modeText = _settings.Mode == 0 ? "Fullscreen" : _settings.Mode == 1 ? "Borderless" : "Windowed";

            string title = hasExe && hasHook ? "Ready to play (" + edition + ")"
                : hasExe ? "Hook files missing - re-run setup to repair"
                : "No game folder selected";
            string sub = string.IsNullOrEmpty(_gameDir)
                ? "Select your Call of Cthulhu: Dark Corners of the Earth installation folder."
                : DisplayGameDir + "  \u00B7  " + resText + "  \u00B7  " + modeText + "  \u00B7  " + _settings.FpsLimit + " FPS";
            _homePanel.SetStatus(title, sub, hasExe && hasHook);
        }

        Panel BuildHomePage()
        {
            _homePanel = new HomePagePanel();
            _homePanel.LaunchClicked += () => Play();
            _homePanel.JoinClicked += () => ShowMultiplayerSection(false);
            _homePanel.HostClicked += () => ShowMultiplayerSection(true);
            _homePanel.SettingsClicked += () => ShowPageByKey("display");
            _homePanel.ModsClicked += () => ShowPageByKey("mods");
            _homePanel.CheckUpdatesClicked += () => UpdateCheck.Now(this, _gameDir);
            RefreshHomeStatus();
            return _homePanel;
        }

        void RebuildPage(string key)
        {
            int idx = _pageKeys.IndexOf(key);
            if (idx < 0 || _host == null) return;
            Control panel = null;
            switch (key)
            {
                case "display": panel = BuildDisplayPage(); break;
                case "graphics": panel = BuildGraphicsPage(); break;
                case "compatibility": panel = BuildCompatibilityPage(); break;
                case "sound": panel = BuildSoundPage(); break;
                case "mouse-keyboard": panel = BuildMouseKeyboardPage(); break;
                case "controller": panel = BuildControllerPage(); break;
                case "game": panel = BuildGamePage(); break;
                case "cheats": panel = BuildCheatsPage(); break;
                case "settings": panel = BuildSettingsPage(); break;
            }
            if (panel == null) return;
            panel.Dock = DockStyle.Fill;
            panel.Visible = (idx == page);
            Control old = _pages[idx];
            _host.Controls.Remove(old);
            _pages[idx] = panel;
            pages[idx] = panel;
            _host.Controls.Add(panel);
            old.Dispose();
            ShowPage(page);
        }

        void ResetPageDefaults(string pageKey, string pageName, Action resetAction)
        {
            if (!MessageDialog.Ask(this, Text, "Reset " + pageName + " settings back to defaults?", Severity.Warning, "Reset"))
                return;
            resetAction();
            if (!SaveSettings())
                return;
            if (pageKey == "accessibility")
                LoadAccessibility();
            else if (!string.IsNullOrEmpty(pageKey) && !IsDisposed && IsHandleCreated)
                BeginInvoke(new Action(() => { if (!IsDisposed) RebuildPage(pageKey); }));
            RefreshHomeStatus();
            SetStatus(pageName + " settings reset to defaults.", Ink.Good);
        }

        void OpenSavesFolder()
        {
            string saveDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"Bethesda\Call of Cthulhu\Save");
            if (!Directory.Exists(saveDir))
                saveDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"Bethesda\Call of Cthulhu");
            if (!Directory.Exists(saveDir))
                saveDir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            try { Process.Start(new ProcessStartInfo(WindowsFiles.Explorer, "\"" + saveDir + "\"") { UseShellExecute = false }); }
            catch (Exception) { }
        }

        Panel BuildDisplayPage()
        {
            FlowLayoutPanel s;
            var p = NewPageShell("Display", out s);
            int selectedPresetIdx = ResolutionIndex(_settings.Resolution);
            TextBox customBox = null;
            Label cDesc = null;
            bool syncingRes = false;

            s.Controls.Add(MakeComboCard(Theme.GlyphOpen, "Resolution", "Automatic uses your monitor's native resolution.", new[] { "Automatic", "1280 x 720", "1920 x 1080", "2560 x 1440", "3840 x 2160" }, selectedPresetIdx, i =>
            {
                selectedPresetIdx = i;
                _settings.Resolution = ResolutionWidths[i];
                _settings.CustomResolution = "";
                if (!syncingRes && customBox != null)
                {
                    syncingRes = true;
                    customBox.Text = "";
                    if (cDesc != null)
                    {
                        cDesc.ForeColor = Theme.TextSecondary;
                        cDesc.Text = "Optional override such as 2560x1080 or 3440x1440. Leave blank to use the preset above.";
                    }
                    syncingRes = false;
                }
            }));

            var customCard = new CardPanel
            {
                Width = Theme.S(700),
                Height = Theme.S(72),
                Margin = new Padding(0, 0, 0, Theme.S(10)),
            };
            var cIcon = new Label
            {
                Text = Theme.GlyphOpen,
                Font = Theme.Icon16,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Left = Theme.S(16),
                Top = Theme.S(22),
                Width = Theme.S(28),
                Height = Theme.S(28),
                TextAlign = ContentAlignment.MiddleCenter,
            };
            var cTitle = new Label
            {
                Text = "Custom resolution (WxH)",
                UseMnemonic = false,
                Font = Theme.BodyStrong,
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Left = Theme.S(54),
                Top = Theme.S(14),
                Width = Theme.S(430),
                Height = Theme.S(22),
            };
            cDesc = new Label
            {
                Text = "Optional override such as 2560x1080 or 3440x1440. Leave blank to use the preset above.",
                UseMnemonic = false,
                Font = Theme.Caption,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Left = Theme.S(54),
                Top = Theme.S(38),
                Width = Theme.S(430),
                Height = Theme.S(22),
            };
            customBox = new TextBox
            {
                Text = _settings.CustomResolution ?? "",
                Font = Theme.Body,
                BackColor = Theme.Control,
                ForeColor = Theme.Text,
                BorderStyle = BorderStyle.FixedSingle,
                Left = customCard.Width - Theme.S(18) - Theme.S(160),
                Top = Theme.S(22),
                Width = Theme.S(160),
                Height = Theme.S(28),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
            _customResBox = customBox;
            customBox.TextChanged += (sender, e) =>
            {
                if (syncingRes) return;
                string val = (customBox.Text ?? "").Trim();
                int cw, ch;
                if (string.IsNullOrEmpty(val))
                {
                    _settings.CustomResolution = "";
                    _settings.Resolution = ResolutionWidths[selectedPresetIdx];
                    cDesc.ForeColor = Theme.TextSecondary;
                    cDesc.Text = "Optional override such as 2560x1080 or 3440x1440. Leave blank to use the preset above.";
                    MarkDirty();
                }
                else if (PatchSettings.TryParseCustom(val, out cw, out ch))
                {
                    _settings.CustomResolution = cw + "x" + ch;
                    _settings.Resolution = cw;
                    cDesc.ForeColor = Theme.Good;
                    cDesc.Text = "Custom resolution active: " + cw + " x " + ch;
                    MarkDirty();
                }
                else
                {
                    _settings.CustomResolution = "";
                    _settings.Resolution = ResolutionWidths[selectedPresetIdx];
                    cDesc.ForeColor = Theme.Warn;
                    cDesc.Text = "Enter width x height (for example 2560x1080, between 640x480 and 7680x4320).";
                }
            };
            customCard.Controls.AddRange(new Control[] { cIcon, cTitle, cDesc, customBox });
            WireCardFocus(customCard, customBox, "Custom resolution");
            s.Controls.Add(customCard);

            s.Controls.Add(MakeComboCard(Theme.GlyphBright, "Display mode", "Choose fullscreen, borderless window, or windowed.", new[] { "Fullscreen", "Borderless Window", "Windowed" }, Math.Max(0, Math.Min(2, _settings.Mode)), i => _settings.Mode = i));
            s.Controls.Add(MakeToggleCard(Theme.GlyphRefresh, "VSync", "Syncs frames to the display. Recommended at 60 FPS.", _settings.VSync, v => _settings.VSync = v));
            s.Controls.Add(MakeComboCard(Theme.GlyphSwap, "Frame rate limit", "Caps the frame rate. 60 FPS matches the game's original scripts.", new[] { "60 FPS (recommended)", "30 FPS", "120 FPS (experimental)" }, _settings.FpsLimit == 30 ? 1 : _settings.FpsLimit == 120 ? 2 : 0, i => _settings.FpsLimit = i == 1 ? 30 : i == 2 ? 120 : 60));
            s.Controls.Add(MakeToggleCard(Theme.GlyphEye, "Film grain", "Enables the original atmospheric film grain filter.", _settings.FilmGrain, v => _settings.FilmGrain = v));
            s.Controls.Add(MakeToggleCard(Theme.GlyphDocument, "Pillarbox videos", "Keeps cutscenes in their original 4:3 aspect ratio.", _settings.PillarboxVideos, v => _settings.PillarboxVideos = v));
            s.Controls.Add(MakeButtonCard(Theme.GlyphRefresh, "Reset Display defaults", "Restores Display settings on this page back to defaults.", "Reset", () => ResetPageDefaults("display", "Display", () =>
            {
                var d = new PatchSettings();
                _settings.Resolution = d.Resolution;
                _settings.CustomResolution = d.CustomResolution;
                if (customBox != null)
                {
                    syncingRes = true;
                    customBox.Text = "";
                    cDesc.ForeColor = Theme.TextSecondary;
                    cDesc.Text = "Optional override such as 2560x1080 or 3440x1440. Leave blank to use the preset above.";
                    syncingRes = false;
                }
                _settings.Mode = d.Mode;
                _settings.VSync = d.VSync;
                _settings.FpsLimit = d.FpsLimit;
                _settings.FilmGrain = d.FilmGrain;
                _settings.PillarboxVideos = d.PillarboxVideos;
            })));
            return p;
        }

        Panel BuildGraphicsPage()
        {
            FlowLayoutPanel s;
            var p = NewPageShell("Graphics", out s);
            int msaaIdx = _settings.Msaa == 2 ? 1 : _settings.Msaa == 4 ? 2 : _settings.Msaa == 8 ? 3 : 0;
            s.Controls.Add(MakeComboCard(Theme.GlyphFilter, "Anti-aliasing (MSAA)", "Smooths jagged edges (writes MultisampleMode in the game registry).", new[] { "Off", "2x", "4x", "8x" }, msaaIdx, i => _settings.Msaa = i == 1 ? 2 : i == 2 ? 4 : i == 3 ? 8 : 0));
            s.Controls.Add(MakeComboCard(Theme.GlyphFilter, "Anisotropic filtering", "Sharpens floor and wall textures viewed at an angle.", new[] { "Off", "4x", "8x", "16x" }, _settings.Anisotropy == 0 ? 0 : _settings.Anisotropy == 4 ? 1 : _settings.Anisotropy == 8 ? 2 : 3, i => _settings.Anisotropy = i == 0 ? 0 : i == 1 ? 4 : i == 2 ? 8 : 16));

            var shaderCard = new CardPanel
            {
                Width = Theme.S(700),
                Height = Theme.S(72),
                Margin = new Padding(0, 0, 0, Theme.S(10)),
            };
            var shIcon = new Label
            {
                Text = Theme.GlyphColor,
                Font = Theme.Icon16,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Left = Theme.S(16),
                Top = Theme.S(22),
                Width = Theme.S(28),
                Height = Theme.S(28),
                TextAlign = ContentAlignment.MiddleCenter,
            };
            var shTitle = new Label
            {
                Text = "Shader / ReShade profile",
                UseMnemonic = false,
                Font = Theme.BodyStrong,
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Left = Theme.S(54),
                Top = Theme.S(14),
                Width = Theme.S(390),
                Height = Theme.S(22),
            };
            var shDesc = new Label
            {
                Text = "Select an installed ReShade preset from Mods & ReShade.",
                UseMnemonic = false,
                Font = Theme.Caption,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Left = Theme.S(54),
                Top = Theme.S(38),
                Width = Theme.S(390),
                Height = Theme.S(22),
            };
            shaderProfile = new FluentCombo
            {
                Left = shaderCard.Width - Theme.S(18) - Theme.S(210),
                Top = Theme.S(20),
                Width = Theme.S(210),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
            shaderProfile.SelectedIndexChanged += (sender, e) => SelectShaderProfile();
            shaderCard.Controls.AddRange(new Control[] { shIcon, shTitle, shDesc, shaderProfile });
            WireCardFocus(shaderCard, shaderProfile, "Shader / ReShade profile");
            s.Controls.Add(shaderCard);
            LoadShaderProfiles();

            s.Controls.Add(MakeToggleCard(Theme.GlyphBright, "Lamp glow", "Improves lighting halos around lanterns and lamps.", _settings.LampGlow, v => _settings.LampGlow = v));
            s.Controls.Add(MakeToggleCard(Theme.GlyphBright, "Xbox brightness", "Uses the warmer contrast and brightness balance of the Xbox release.", _settings.Brightness == 1, v => _settings.Brightness = v ? 1 : 0));
            s.Controls.Add(MakeToggleCard(Theme.GlyphEye, "Xbox lighting", "Restores the Xbox release's world and prop lighting model.", _settings.Lighting == 1, v => _settings.Lighting = v ? 1 : 0));
            s.Controls.Add(MakeComboCard(Theme.GlyphColor, "Character lighting", "Controls how characters respond to lights in the scene.", new[] { "Automatic", "PC original", "Xbox" }, Math.Max(0, Math.Min(2, _settings.CharacterLighting)), i => _settings.CharacterLighting = i));
            s.Controls.Add(MakeSliderCard(Theme.GlyphColor, "Character specular", "Adjusts highlights on characters and clothing.", 0, 100, _settings.CharacterSpecular, v => v + "%", v => _settings.CharacterSpecular = v));
            int fovPct = Math.Max(50, Math.Min(160, (int)Math.Round(_settings.FovScale * 100.0)));
            s.Controls.Add(MakeSliderCard(Theme.GlyphOpen, "Field of view", "Scales the horizontal camera field of view.", 50, 160, fovPct, v => v + "%", v => _settings.FovScale = v / 100.0));
            s.Controls.Add(MakeButtonCard(Theme.GlyphRefresh, "Reset Graphics defaults", "Restores Graphics settings on this page back to defaults.", "Reset", () => ResetPageDefaults("graphics", "Graphics", () =>
            {
                var d = new PatchSettings();
                _settings.Msaa = d.Msaa;
                _settings.Anisotropy = d.Anisotropy;
                _settings.LampGlow = d.LampGlow;
                _settings.Brightness = d.Brightness;
                _settings.Lighting = d.Lighting;
                _settings.CharacterLighting = d.CharacterLighting;
                _settings.CharacterSpecular = d.CharacterSpecular;
                _settings.FovScale = d.FovScale;
                if (mods != null)
                {
                    foreach (var profile in mods.Packs)
                        if (profile.IsShaderOnly)
                            mods.SetEnabled(profile.Id, false);
                    mods.Save();
                    LoadMods();
                }
            })));
            return p;
        }

        Panel BuildCompatibilityPage()
        {
            FlowLayoutPanel s;
            var p = NewPageShell("Compatibility", out s);
            s.Controls.Add(MakeToggleCard("\uE950", "Large Address Aware", "Lets the 32-bit game use 4 GB of memory instead of 2 GB. Backs up CoCMainWin32.exe before patching.", _settings.LargeAddressAware, v => _settings.LargeAddressAware = v));
            s.Controls.Add(MakeToggleCard(Theme.GlyphCode, "Single CPU core affinity", "Limits the game to one CPU core to prevent timing glitches on older multi-core systems.", _settings.SingleCore, v => _settings.SingleCore = v));
            s.Controls.Add(MakeButtonCard(Theme.GlyphRefresh, "Reset Compatibility defaults", "Restores Compatibility settings on this page back to defaults.", "Reset", () => ResetPageDefaults("compatibility", "Compatibility", () =>
            {
                var d = new PatchSettings();
                _settings.LargeAddressAware = d.LargeAddressAware;
                _settings.SingleCore = d.SingleCore;
            })));
            return p;
        }

        Panel BuildSettingsPage()
        {
            FlowLayoutPanel s;
            var p = NewPageShell("Settings", out s);

            var langLabels = new string[T.Languages.Length];
            int langIdx = 1;
            string curLang = string.IsNullOrWhiteSpace(_settings.Language) ? T.Lang : _settings.Language;
            for (int i = 0; i < T.Languages.Length; i++)
            {
                langLabels[i] = T.Languages[i][1];
                if (string.Equals(T.Languages[i][0], curLang, StringComparison.OrdinalIgnoreCase))
                    langIdx = i;
            }
            s.Controls.Add(MakeComboCard(Theme.GlyphCaptions, T.Get("info_lang"), "Sets the launcher display language (restart the launcher to apply).", langLabels, langIdx, i =>
            {
                if (i >= 0 && i < T.Languages.Length)
                {
                    _settings.Language = T.Languages[i][0];
                    T.Lang = T.Languages[i][0];
                }
            }));

            GameCopy other = Game.OtherCopy(_gameDir);
            if (other != null && !string.IsNullOrEmpty(other.Dir))
            {
                string otherLabel = other.Steam ? "Steam edition" : "GOG edition";
                s.Controls.Add(MakeButtonCard(Theme.GlyphSwap, "Switch to " + otherLabel, other.Dir, "Switch", () =>
                {
                    string otherLauncher = Path.Combine(other.Dir, @"Engine\DCotELauncher.exe");
                    string setupExe = Path.Combine(_gameDir ?? "", Game.PatchDir, Game.SetupFileName);
                    try
                    {
                        if (File.Exists(otherLauncher))
                        {
                            Process.Start(new ProcessStartInfo(otherLauncher) { WorkingDirectory = Path.GetDirectoryName(otherLauncher), UseShellExecute = false });
                            Close();
                        }
                        else if (File.Exists(setupExe))
                        {
                            Process.Start(new ProcessStartInfo(setupExe, "/dir=\"" + other.Dir + "\"") { UseShellExecute = false });
                        }
                        else
                        {
                            MessageDialog.Show(this, Text, "Install DCoTE Launcher into the " + otherLabel + " folder first:\n" + other.Dir, Severity.Info);
                        }
                    }
                    catch (Exception ex)
                    {
                        MessageDialog.Show(this, Text, ex.Message, Severity.Error);
                    }
                }));
            }

            s.Controls.Add(MakeButtonCard(Theme.GlyphRefresh, "Launcher updates", "Running version " + Version.Text + ". Check GitHub Releases now and install newer versions automatically.", "Check now", () => UpdateCheck.Now(this, _gameDir)));
            s.Controls.Add(MakeToggleCard(Theme.GlyphRefresh, "Check for updates automatically", "Checks GitHub Releases once a day when the launcher opens.", _settings.CheckUpdates, v => { _settings.CheckUpdates = v; UpdateCheck.SetEnabled(_gameDir, v); }));
            s.Controls.Add(MakeToggleCard(Theme.GlyphWarning, "Crash report", "Writes Engine\\scripts\\CoCHD.crash.txt if the game crashes.", _settings.CrashReport, v => _settings.CrashReport = v));
            s.Controls.Add(MakeToggleCard(Theme.GlyphDocument, "Crash dump", "Writes a minidump (CoCHD.dmp) alongside the crash report for debugging.", _settings.CrashDump, v => _settings.CrashDump = v));
            s.Controls.Add(MakeToggleCard(Theme.GlyphDocument, "Diagnostic log", "Writes Engine\\scripts\\CoCHD.log with hook startup and runtime details.", _settings.Log, v => _settings.Log = v));
            s.Controls.Add(MakeToggleCard("\uE767", "Audio trace", "Logs FMOD speaker setup and audio events to CoCHD.log.", _settings.AudioTrace, v => _settings.AudioTrace = v));
            s.Controls.Add(MakeButtonCard(Theme.GlyphFolder, "Open game folder", "Opens your Call of Cthulhu: Dark Corners of the Earth installation folder.", "Open folder", () =>
            {
                if (string.IsNullOrEmpty(_gameDir)) return;
                try { Process.Start(new ProcessStartInfo(WindowsFiles.Explorer, "\"" + _gameDir + "\"") { UseShellExecute = false }); }
                catch (Exception) { }
            }));
            s.Controls.Add(MakeButtonCard(Theme.GlyphFolder, "Open saves folder", "Opens Documents\\Bethesda\\Call of Cthulhu\\Save.", "Open folder", OpenSavesFolder));
            s.Controls.Add(MakeButtonCard(Theme.GlyphRefresh, "Reset all settings", "Resets launcher display, graphics, controller, gameplay, and debug settings back to defaults.", "Reset", () =>
            {
                if (!MessageDialog.Ask(this, Text, "Reset all launcher settings back to defaults?", Severity.Warning, "Reset"))
                    return;
                int savedGameLang = _settings.GameLanguage;
                string savedLang = _settings.Language;
                bool savedCheckUpdates = _settings.CheckUpdates;
                _settings = new PatchSettings
                {
                    GameLanguage = savedGameLang,
                    Language = savedLang,
                    CheckUpdates = savedCheckUpdates,
                };
                var cheatKeys = new List<string>(_cheats.Keys);
                foreach (var k in cheatKeys) _cheats[k] = false;
                if (_customResBox != null) _customResBox.Text = "";
                LoadAccessibility();
                if (!SaveSettings())
                    return;
                if (!IsDisposed && IsHandleCreated)
                    BeginInvoke(new Action(() =>
                    {
                        if (IsDisposed) return;
                        foreach (var key in new[] { "display", "graphics", "compatibility", "sound", "mouse-keyboard", "controller", "game", "cheats", "settings" })
                            RebuildPage(key);
                    }));
                RefreshHomeStatus();
                SetStatus("Settings reset to defaults.", Ink.Good);
            }));
            s.Controls.Add(MakeButtonCard(Theme.GlyphWarning, "Uninstall DCoTE Launcher", "Removes launcher hooks and restores backed-up original game files.", "Uninstall...", () =>
            {
                if (!MessageDialog.Ask(this, Text, "Uninstall DCoTE Launcher from this game folder and restore original files?", Severity.Warning, "Uninstall"))
                    return;
                string setupExe = Path.Combine(_gameDir ?? "", Game.PatchDir, Game.SetupFileName);
                if (!File.Exists(setupExe))
                {
                    MessageDialog.Show(this, Text, "Setup executable not found at:\n" + setupExe, Severity.Warning);
                    return;
                }
                try
                {
                    Process.Start(new ProcessStartInfo(setupExe, "/uninstall /dir=\"" + (_gameDir ?? "").TrimEnd('\\') + "\"") { UseShellExecute = false });
                    Close();
                }
                catch (Exception ex)
                {
                    MessageDialog.Show(this, Text, ex.Message, Severity.Error);
                }
            }));
            return p;
        }

        Panel BuildSoundPage()
        {
            FlowLayoutPanel s;
            var p = NewPageShell("Sound", out s);
            s.Controls.Add(MakeToggleCard("\uE767", "Headphone mix", "Optimizes stereo spatial balance for headphones.", _settings.Headphones, v => _settings.Headphones = v));
            s.Controls.Add(MakeToggleCard("\uE995", "Surround sound", "Enables multi-channel audio output when available.", _settings.Surround, v => _settings.Surround = v));
            s.Controls.Add(MakeButtonCard("\uE767", "Windows Sound settings", "Opens the Windows Sound control panel to check speaker configuration.", "Open", () =>
            {
                try { Process.Start(new ProcessStartInfo("control.exe", "mmsys.cpl") { UseShellExecute = false }); }
                catch (Exception) { }
            }));
            CardPanel czToggleCard = MakeToggleCard(Theme.GlyphCaptions, "Czech dub support", "Uses Czech voice-over packs when installed.", _settings.CzechDub, v => _settings.CzechDub = v);
            s.Controls.Add(czToggleCard);
            bool czInstalled = !string.IsNullOrEmpty(_gameDir) && CzechDub.Available(_gameDir);
            s.Controls.Add(MakeButtonCard(Theme.GlyphImport,
                czInstalled ? "Czech dub pack installed" : "Import Czech dub pack",
                czInstalled ? "Ready to use when Czech dub support is enabled. Select a new ZIP to replace it." : "Optional community voice pack. Select the downloaded ZIP archive to import it.",
                "Import ZIP...",
                () =>
                {
                    if (string.IsNullOrWhiteSpace(_gameDir))
                    {
                        MessageDialog.Show(this, "Czech dub", "No game folder is selected.", Severity.Warning);
                        return;
                    }
                    using (var dlg = new OpenFileDialog
                    {
                        Title = "Import Czech dub pack",
                        Filter = "ZIP archives (*.zip)|*.zip|All files (*.*)|*.*",
                        CheckFileExists = true,
                    })
                    {
                        if (dlg.ShowDialog(this) != DialogResult.OK) return;
                        bool ok = false;
                        using (var jobDlg = new JobDialog("Importing Czech dub...", job =>
                        {
                            ok = CzechDub.Import(_gameDir, dlg.FileName, job);
                        }))
                        {
                            jobDlg.ShowDialog(this);
                            if (jobDlg.Error is OperationCanceledException)
                                return;
                            if (jobDlg.Error != null)
                            {
                                MessageDialog.Show(this, "Czech dub", jobDlg.Error.Message, Severity.Error);
                                return;
                            }
                        }
                        if (!ok)
                        {
                            MessageDialog.Show(this, "Czech dub", "The selected archive did not contain the expected Czech voice files (Voice/GLOBAL and Voice/01_HOUSE).", Severity.Warning);
                        }
                        else
                        {
                            _settings.CzechDub = true;
                            foreach (Control c in czToggleCard.Controls)
                            {
                                var sw = c as ToggleSwitch;
                                if (sw != null) sw.Checked = true;
                            }
                            MarkDirty();
                            SetStatus("Czech dub pack imported successfully.", Ink.Good);
                        }
                    }
                }));
            s.Controls.Add(MakeButtonCard(Theme.GlyphRefresh, "Reset Sound defaults", "Restores Sound settings on this page back to defaults.", "Reset", () => ResetPageDefaults("sound", "Sound", () =>
            {
                var d = new PatchSettings();
                _settings.Headphones = d.Headphones;
                _settings.Surround = d.Surround;
                _settings.CzechDub = d.CzechDub;
            })));
            return p;
        }

        Panel BuildMouseKeyboardPage()
        {
            FlowLayoutPanel s;
            var p = NewPageShell("Mouse & Keyboard", out s);
            s.Controls.Add(MakeComboCard("\uE962", "Mouse look mode", "Raw input bypasses Windows pointer acceleration.", new[] { "Original", "Raw Input" }, Math.Max(0, Math.Min(1, _settings.MouseMode)), i => _settings.MouseMode = i));
            s.Controls.Add(MakeToggleCard(Theme.GlyphRefresh, "Frame-independent look", "Keeps turning speed consistent regardless of FPS.", _settings.FrameIndependent, v => _settings.FrameIndependent = v));
            int sensPct = Math.Max(10, Math.Min(300, (int)Math.Round(_settings.MouseSens * 100.0)));
            s.Controls.Add(MakeSliderCard(Theme.GlyphSwap, "Mouse sensitivity", "Scales camera turning speed with the mouse.", 10, 300, sensPct, v => (v / 100.0).ToString("0.00") + "x", v => _settings.MouseSens = v / 100.0));
            s.Controls.Add(MakeToggleCard(Theme.GlyphSwap, T.Get("mo_invert"), "Inverts vertical mouse look during gameplay.", _settings.MouseInvert, v => _settings.MouseInvert = v));
            int curPct = Math.Max(0, Math.Min(300, (int)Math.Round(_settings.CursorScale * 100.0)));
            s.Controls.Add(MakeSliderCard(Theme.GlyphEye, "Cursor size", "Adjusts menu pointer scaling (0% = Auto).", 0, 300, curPct, v => v == 0 ? "Auto" : v + "%", v => _settings.CursorScale = v / 100.0));
            s.Controls.Add(MakeButtonCard("\uE765", T.Get("keys_title"), "Rebind game keys or switch between Modern (WASD) and Original layouts.", "Edit bindings...", () =>
            {
                var opts = GameOptions.Load();
                if (!opts.IsValid)
                {
                    MessageDialog.Show(this, T.Get("keys_title"), T.Get("keys_nofile"), Severity.Info);
                    return;
                }
                using (var dlg = new KeyBindingsEditorDialog(opts))
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                        SetStatus("Key bindings saved to Configuration.Data.", Ink.Good);
                }
            }));
            s.Controls.Add(MakeButtonCard(Theme.GlyphRefresh, "Reset Mouse & Keyboard defaults", "Restores Mouse & Keyboard settings on this page back to defaults.", "Reset", () => ResetPageDefaults("mouse-keyboard", "Mouse & Keyboard", () =>
            {
                var d = new PatchSettings();
                _settings.MouseMode = d.MouseMode;
                _settings.FrameIndependent = d.FrameIndependent;
                _settings.MouseSens = d.MouseSens;
                _settings.MouseInvert = d.MouseInvert;
                _settings.CursorScale = d.CursorScale;
            })));
            return p;
        }

        string PadConnectedStatusText()
        {
            if (_padWasConnected && !string.IsNullOrEmpty(_padLastName))
                return "Connected: " + _padLastName + " (" + (_padIsPlayStation ? "PlayStation" : _padIsNintendo ? "Nintendo" : "Xbox / XInput") + ")";
            return "No controller connected. Connect an Xbox, PlayStation, or Nintendo Switch Pro controller via USB or Bluetooth.";
        }

        string PadGyroSupportText()
        {
            string t = "Gyro (motion) controls work with PlayStation DualShock 4, DualSense, and Nintendo Switch Pro controllers over USB or Bluetooth. Xbox and other controllers have no gyro, so the options below do nothing with them. Pick one mode: gyro lean or gyro aim, not both.";
            if (_padWasConnected && !string.IsNullOrEmpty(_padLastName))
                t += (_padIsPlayStation || _padIsNintendo) ? " Detected controller: gyro supported." : " Detected controller: no gyro.";
            return t;
        }

        Panel BuildControllerPage()
        {
            FlowLayoutPanel s;
            var p = NewPageShell("Controller", out s);
            s.Controls.Add(MakeInfoCard(Theme.GlyphGamepad, "Controller status", PadConnectedStatusText(), out _lblPadStatusDesc));

            CardPanel cardLookSpeed = null;
            CardPanel cardDeadzone = null;
            CardPanel cardCurve = null;
            CardPanel cardInvertY = null;
            CardPanel cardRumble = null;
            CardPanel cardRumbleStrength = null;
            CardPanel cardAnalogLean = null;
            CardPanel cardLeanMode = null;
            CardPanel cardGyroMode = null;
            CardPanel cardGyroSens = null;
            CardPanel cardGyroInvert = null;
            CardPanel cardTpMode = null;
            CardPanel cardTpLeft = null;
            CardPanel cardTpRight = null;
            var cardBind = new CardPanel[PatchSettings.PadBindKeys.Length];
            CardPanel cardRadial = null;
            Action syncPadEnabled = () =>
            {
                bool on = _settings.PadEnabled;
                if (cardLookSpeed != null) cardLookSpeed.Enabled = on;
                if (cardDeadzone != null) cardDeadzone.Enabled = on;
                if (cardCurve != null) cardCurve.Enabled = on;
                if (cardInvertY != null) cardInvertY.Enabled = on;
                if (cardRumble != null) cardRumble.Enabled = on;
                if (cardRumbleStrength != null) cardRumbleStrength.Enabled = on && _settings.PadRumble;
                if (cardAnalogLean != null) cardAnalogLean.Enabled = on;
                if (cardLeanMode != null) cardLeanMode.Enabled = on && _settings.PadAnalogLean;
                if (cardGyroMode != null) cardGyroMode.Enabled = on;
                if (cardGyroSens != null) cardGyroSens.Enabled = on && _settings.PadGyroMode != 0;
                if (cardGyroInvert != null) cardGyroInvert.Enabled = on && _settings.PadGyroMode != 0;
                if (cardTpMode != null) cardTpMode.Enabled = on;
                if (cardTpLeft != null) cardTpLeft.Enabled = on && _settings.PadTouchpad == 1;
                if (cardTpRight != null) cardTpRight.Enabled = on && _settings.PadTouchpad == 1;
                for (int bi = 0; bi < cardBind.Length; bi++) if (cardBind[bi] != null) cardBind[bi].Enabled = on;
                if (cardRadial != null) cardRadial.Enabled = on;
            };

            s.Controls.Add(MakeToggleCard(Theme.GlyphGamepad, "Controller support", "Enables XInput and PlayStation controllers (USB and Bluetooth).", _settings.PadEnabled, v => { _settings.PadEnabled = v; syncPadEnabled(); }));
            int lookPct = Math.Max(60, Math.Min(400, (int)Math.Round(_settings.PadLookSpeed * 100.0)));
            cardLookSpeed = MakeSliderCard(Theme.GlyphSwap, "Look speed", "Scales right-stick camera turning speed.", 60, 400, lookPct, v => (v / 100.0).ToString("0.00") + "x", v => _settings.PadLookSpeed = v / 100.0);
            s.Controls.Add(cardLookSpeed);
            int dzPct = Math.Max(5, Math.Min(60, (int)Math.Round(_settings.PadDeadzone * 100.0)));
            cardDeadzone = MakeSliderCard(Theme.GlyphFilter, "Stick deadzone", "Ignores small stick drift near center.", 5, 60, dzPct, v => v + "%", v => _settings.PadDeadzone = v / 100.0);
            s.Controls.Add(cardDeadzone);
            int curveVal = Math.Max(100, Math.Min(300, (int)Math.Round(_settings.PadCurve * 100.0)));
            cardCurve = MakeSliderCard(Theme.GlyphColor, "Response curve", "Higher values give finer precision near center.", 100, 300, curveVal, v => (v / 100.0).ToString("0.00"), v => _settings.PadCurve = v / 100.0);
            s.Controls.Add(cardCurve);
            cardInvertY = MakeToggleCard(Theme.GlyphSwap, "Invert Y axis", "Inverts vertical right-stick look on controllers only.", _settings.PadInvertY, v => _settings.PadInvertY = v);
            s.Controls.Add(cardInvertY);
            cardRumble = MakeToggleCard(Theme.GlyphShake, "Rumble", "Enables vibration feedback on supported controllers.", _settings.PadRumble, v => { _settings.PadRumble = v; syncPadEnabled(); });
            s.Controls.Add(cardRumble);
            int rumblePct = Math.Max(0, Math.Min(200, (int)Math.Round(_settings.PadRumbleStrength * 100.0)));
            cardRumbleStrength = MakeSliderCard(Theme.GlyphShake, "Rumble strength", "Scales controller vibration intensity.", 0, 200, rumblePct, v => v + "%", v => _settings.PadRumbleStrength = v / 100.0);
            s.Controls.Add(cardRumbleStrength);
            cardAnalogLean = MakeToggleCard(Theme.GlyphOpen, "Analog lean", "Lean smoothly around corners by tilting the left stick. Pick how to start the lean below.", _settings.PadAnalogLean, v => { _settings.PadAnalogLean = v; syncPadEnabled(); });
            s.Controls.Add(cardAnalogLean);
            cardLeanMode = MakeComboCard(Theme.GlyphOpen, "Lean control", "How to lean with the left stick. The D-pad left and right always lean too.", new[] { "Hold L3 and tilt", "Click L3 to toggle, then tilt", "Hold aim trigger (LT/L2) and tilt" }, Math.Max(0, Math.Min(2, _settings.PadLeanMode)), i => _settings.PadLeanMode = i);
            s.Controls.Add(cardLeanMode);
            var gyroControls = new System.Collections.Generic.List<Control>();
            bool gyroOpen = false;
            var btnGyroToggle = MakeButtonCard(Theme.GlyphSwap, "Gyro settings", "DualShock 4 / DualSense motion lean and aim options.", "Show", null);
            Action syncGyroOpen = () =>
            {
                for (int gi = 0; gi < gyroControls.Count; gi++) gyroControls[gi].Visible = gyroOpen;
                foreach (Control c in btnGyroToggle.Controls)
                    if (c is FluentButton) c.Text = gyroOpen ? "Hide" : "Show";
            };
            foreach (Control c in btnGyroToggle.Controls)
                if (c is FluentButton) c.Click += (o, e) => { gyroOpen = !gyroOpen; syncGyroOpen(); };
            s.Controls.Add(btnGyroToggle);

            var gyroInfo = MakeInfoCard(Theme.GlyphGamepad, "Gyro support", PadGyroSupportText(), out _lblPadGyroDesc);
            cardGyroMode = MakeComboCard(Theme.GlyphSwap, "Gyro mode (DualShock 4 / DualSense)", "Off, lean by tilting the controller left or right, or aim by turning the controller.", new[] { "Off", "Gyro lean (tilt left or right)", "Gyro aim", "Gyro aim (hold LT/L2)" }, Math.Max(0, Math.Min(3, _settings.PadGyroMode)), i => { _settings.PadGyroMode = i; syncPadEnabled(); });
            int gyroPct = Math.Max(25, Math.Min(400, (int)Math.Round(_settings.PadGyroSensitivity * 100.0)));
            cardGyroSens = MakeSliderCard(Theme.GlyphSwap, "Gyro sensitivity", "Gyro aim turning speed, or how little tilt is needed to lean fully.", 25, 400, gyroPct, v => (v / 100.0).ToString("0.00") + "x", v => _settings.PadGyroSensitivity = v / 100.0);
            cardGyroInvert = MakeToggleCard(Theme.GlyphSwap, "Invert gyro lean", "Flips the lean direction if tilting the controller leans the wrong way. Gyro aim up and down follows Invert Y axis.", _settings.PadGyroInvert, v => _settings.PadGyroInvert = v);
            gyroControls.Add(gyroInfo);
            gyroControls.Add(cardGyroMode);
            gyroControls.Add(cardGyroSens);
            gyroControls.Add(cardGyroInvert);
            for (int gi = 0; gi < gyroControls.Count; gi++) { gyroControls[gi].Visible = false; s.Controls.Add(gyroControls[gi]); }

            var bindControls = new System.Collections.Generic.List<Control>();
            bool bindsOpen = false;
            var btnBindsToggle = MakeButtonCard(Theme.GlyphGamepad, "Gamepad bindings", "Touchpad mode, button remapping (12 buttons), and weapon wheel button.", "Show", null);
            Action syncBindsOpen = () =>
            {
                for (int bi2 = 0; bi2 < bindControls.Count; bi2++) bindControls[bi2].Visible = bindsOpen;
                foreach (Control c in btnBindsToggle.Controls)
                    if (c is FluentButton) c.Text = bindsOpen ? "Hide" : "Show";
            };
            foreach (Control c in btnBindsToggle.Controls)
                if (c is FluentButton) c.Click += (o, e) => { bindsOpen = !bindsOpen; syncBindsOpen(); };
            s.Controls.Add(btnBindsToggle);

            string[] tpActs = ControllerDiagramCard.TouchpadActions;
            Action syncTpDiagram = () => { if (_controllerDiagram != null) _controllerDiagram.SetTouchpad(_settings.PadTouchpad, _settings.PadTouchpadLeft, _settings.PadTouchpadRight); };
            cardTpMode = MakeComboCard(Theme.GlyphGamepad, "Touchpad mode (DualShock 4 / DualSense)", "Use the touchpad as a mouse cursor (default), or click its left and right halves as controller buttons.", new[] { "Mouse cursor", "Buttons (click left or right half)" }, Math.Max(0, Math.Min(1, _settings.PadTouchpad)), i => { _settings.PadTouchpad = i; syncPadEnabled(); syncTpDiagram(); });
            cardTpLeft = MakeComboCard(Theme.GlyphGamepad, "Touchpad left half", "Button sent when you click the left half of the touchpad.", tpActs, Math.Max(0, Math.Min(14, _settings.PadTouchpadLeft)), i => { _settings.PadTouchpadLeft = i; syncTpDiagram(); });
            cardTpRight = MakeComboCard(Theme.GlyphGamepad, "Touchpad right half", "Button sent when you click the right half of the touchpad.", tpActs, Math.Max(0, Math.Min(14, _settings.PadTouchpadRight)), i => { _settings.PadTouchpadRight = i; syncTpDiagram(); });
            bindControls.Add(cardTpMode);
            bindControls.Add(cardTpLeft);
            bindControls.Add(cardTpRight);

            string[] bindActions = { "None", "Action", "Crouch", "Reload", "Jump", "Quick heal", "Inventory", "Sneak", "Skip", "Holster", "Lean left", "Lean right", "Cycle weapons" };
            string[] bindButtons = { "A (Cross)", "B (Circle)", "X (Square)", "Y (Triangle)", "LB (L1)", "RB (R1)", "R3 (right stick click)", "View (Share)", "D-pad up", "D-pad down", "D-pad left", "D-pad right" };
            Action syncBindDiagram = () => { if (_controllerDiagram != null) _controllerDiagram.SetBindings(_settings.PadBind, _settings.PadRadial); };
            var bindInfo = MakeInfoCard(Theme.GlyphGamepad, "Button layout", "Choose what each button does. The default is the layout in the diagram below. The triggers, L3 and Menu keep their jobs. Works with Xbox and PlayStation controllers.", out _lblPadBindDesc);
            bindControls.Add(bindInfo);
            for (int bi = 0; bi < bindButtons.Length; bi++)
            {
                int which = bi;
                cardBind[bi] = MakeComboCard(Theme.GlyphGamepad, bindButtons[bi], "What this button does in the game.", bindActions, Math.Max(0, Math.Min(12, _settings.PadBind[bi])), i => { _settings.PadBind[which] = i; syncBindDiagram(); });
                bindControls.Add(cardBind[bi]);
            }
            string[] radialChoices = new string[bindButtons.Length + 1];
            radialChoices[0] = "Off";
            for (int bi = 0; bi < bindButtons.Length; bi++) radialChoices[bi + 1] = bindButtons[bi];
            cardRadial = MakeComboCard(Theme.GlyphGamepad, "Weapon wheel button", "Off by default. Hold this button, point the right stick at a slot, and let go to pick that weapon. The view stops turning while it is open. That button does nothing else. Works with every controller.", radialChoices, Math.Max(0, Math.Min(12, _settings.PadRadial)), i => { _settings.PadRadial = i; syncBindDiagram(); });
            bindControls.Add(cardRadial);
            for (int bi2 = 0; bi2 < bindControls.Count; bi2++) { bindControls[bi2].Visible = false; s.Controls.Add(bindControls[bi2]); }
            syncPadEnabled();

            s.Controls.Add(MakeToggleCard(Theme.GlyphDocument, "Controller debug log", "Writes Engine\\scripts\\controller-debug.log with detected controllers, HID reports, and in-game input actions.", _settings.ControllerLog, v => _settings.ControllerLog = v));
            s.Controls.Add(MakeButtonCard(Theme.GlyphFolder, "Open controller log folder", "Opens Engine\\scripts where controller-debug.log is written.", "Open folder", () =>
            {
                if (string.IsNullOrEmpty(_gameDir)) return;
                string scriptsDir = Path.Combine(_gameDir, @"Engine\scripts");
                if (!Directory.Exists(scriptsDir)) scriptsDir = Path.Combine(_gameDir, "Engine");
                if (!Directory.Exists(scriptsDir)) scriptsDir = _gameDir;
                try { Process.Start(new ProcessStartInfo(WindowsFiles.Explorer, "\"" + scriptsDir + "\"") { UseShellExecute = false }); }
                catch (Exception) { }
            }));

            _controllerDiagram = new ControllerDiagramCard(_padIsPlayStation);
            if (!_padIsPlayStation && _padIsNintendo) _controllerDiagram.Style = PadLayoutStyle.Nintendo;
            s.Controls.Add(_controllerDiagram);
            syncTpDiagram();
            syncBindDiagram();

            s.Controls.Add(MakeButtonCard(Theme.GlyphRefresh, "Reset Controller defaults", "Restores Controller settings on this page back to defaults.", "Reset", () => ResetPageDefaults("controller", "Controller", () =>
            {
                var d = new PatchSettings();
                _settings.PadEnabled = d.PadEnabled;
                _settings.PadLookSpeed = d.PadLookSpeed;
                _settings.PadDeadzone = d.PadDeadzone;
                _settings.PadCurve = d.PadCurve;
                _settings.PadInvertY = d.PadInvertY;
                _settings.PadRumble = d.PadRumble;
                _settings.PadRumbleStrength = d.PadRumbleStrength;
                _settings.PadAnalogLean = d.PadAnalogLean;
                _settings.PadLeanMode = d.PadLeanMode;
                _settings.PadGyroMode = d.PadGyroMode;
                _settings.PadGyroSensitivity = d.PadGyroSensitivity;
                _settings.PadGyroInvert = d.PadGyroInvert;
                _settings.PadTouchpad = d.PadTouchpad;
                _settings.PadTouchpadLeft = d.PadTouchpadLeft;
                _settings.PadTouchpadRight = d.PadTouchpadRight;
                _settings.PadBind = (int[])d.PadBind.Clone();
                _settings.PadRadial = d.PadRadial;
                _settings.ControllerLog = d.ControllerLog;
            })));
            return p;
        }

        readonly Dictionary<string, bool> _cheats = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        Panel BuildGamePage()
        {
            FlowLayoutPanel s;
            var p = NewPageShell("Game", out s);

            var lblStartup = new Label
            {
                Text = T.Get("ga_startup_group"),
                UseMnemonic = false,
                Font = Theme.Subtitle,
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Width = Theme.S(700),
                Height = Theme.S(28),
                Margin = new Padding(0, Theme.S(2), 0, Theme.S(4)),
                TextAlign = ContentAlignment.BottomLeft,
            };
            s.Controls.Add(lblStartup);

            var introEntries = new[]
            {
                new { Bit = 1,  Key = "intro_legal" },
                new { Bit = 2,  Key = "intro_beth_logo" },
                new { Bit = 4,  Key = "intro_hf_logo" },
                new { Bit = 8,  Key = "intro_warning" },
                new { Bit = 16, Key = "intro_cocdcote_logo" },
            };
            bool customMode = _settings.SkipVideos != 0 && _settings.SkipVideos != 3 && _settings.SkipVideos != 31;
            bool syncingIntros = false;

            Func<string> introDescText = () =>
            {
                if (customMode) return T.Get("ga_intro_desc_custom");
                if (_settings.SkipVideos == 0) return T.Get("ga_intro_desc_none");
                if (_settings.SkipVideos == 3) return T.Get("ga_intro_desc_recommended");
                return T.Get("ga_intro_desc_all");
            };

            var introCard = new CardPanel
            {
                Width = Theme.S(700),
                Height = Theme.S(82),
                Margin = new Padding(0, 0, 0, Theme.S(8)),
            };
            var introIcon = new Label
            {
                Text = Theme.GlyphEye,
                Font = Theme.Icon16,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Left = Theme.S(18),
                Top = Theme.S(26),
                Width = Theme.S(28),
                Height = Theme.S(26),
            };
            var introTitle = new Label
            {
                Text = T.Get("ga_intro"),
                UseMnemonic = false,
                Font = Theme.BodyStrong,
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Left = Theme.S(54),
                Top = Theme.S(13),
                AutoSize = true,
            };
            var introDesc = new Label
            {
                Text = introDescText(),
                UseMnemonic = false,
                Font = Theme.Caption,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Left = Theme.S(54),
                Top = Theme.S(35),
                Width = Theme.S(410),
                Height = Theme.S(38),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            };
            var introCombo = new FluentCombo
            {
                AccessibleName = T.Get("ga_intro"),
                Left = introCard.Width - Theme.S(220),
                Top = Theme.S(25),
                Width = Theme.S(200),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
            introCombo.Items.AddRange(new[]
            {
                T.Get("ga_intro_none"),
                T.Get("ga_intro_rec"),
                T.Get("ga_intro_all"),
                T.Get("ga_intro_custom"),
            });
            introCombo.SelectedIndex = customMode ? 3 : _settings.SkipVideos == 0 ? 0 : _settings.SkipVideos == 3 ? 1 : 2;
            introCard.Controls.AddRange(new Control[] { introIcon, introTitle, introDesc, introCombo });
            WireCardFocus(introCard, introCombo, T.Get("ga_intro"));
            s.Controls.Add(introCard);

            int rowH = Theme.S(40);
            var customCard = new CardPanel
            {
                Width = Theme.S(700),
                Height = introEntries.Length * rowH + Theme.S(12),
                Margin = new Padding(0, 0, 0, Theme.S(10)),
                Visible = customMode,
            };
            var checks = new List<FluentCheckBox>();
            for (int i = 0; i < introEntries.Length; i++)
            {
                var entry = introEntries[i];
                var chk = new FluentCheckBox
                {
                    Text = T.Get(entry.Key),
                    Checked = (_settings.SkipVideos & entry.Bit) != 0,
                    AccessibleName = T.Get(entry.Key),
                    Left = Theme.S(18),
                    Top = Theme.S(6) + i * rowH + (rowH - Theme.S(28)) / 2,
                    Width = customCard.Width - Theme.S(36),
                    Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                };
                chk.CheckedChanged += (sender, e) =>
                {
                    if (syncingIntros) return;
                    _settings.SkipVideos = chk.Checked
                        ? (_settings.SkipVideos | entry.Bit)
                        : (_settings.SkipVideos & ~entry.Bit);
                    MarkDirty();
                };
                customCard.Controls.Add(chk);
                checks.Add(chk);
                if (i < introEntries.Length - 1)
                {
                    customCard.Controls.Add(new Panel
                    {
                        Left = Theme.S(18),
                        Top = Theme.S(6) + (i + 1) * rowH,
                        Width = customCard.Width - Theme.S(36),
                        Height = 1,
                        BackColor = Theme.ControlStroke,
                        Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                    });
                }
            }
            s.Controls.Add(customCard);

            introCombo.SelectedIndexChanged += (sender, e) =>
            {
                int idx = introCombo.SelectedIndex;
                customMode = (idx == 3);
                if (!customMode)
                {
                    _settings.SkipVideos = idx == 0 ? 0 : idx == 1 ? 3 : 31;
                    syncingIntros = true;
                    for (int i = 0; i < introEntries.Length; i++)
                        checks[i].Checked = (_settings.SkipVideos & introEntries[i].Bit) != 0;
                    syncingIntros = false;
                }
                introDesc.Text = introDescText();
                customCard.Visible = customMode;
                s.PerformLayout();
                MarkDirty();
            };

            s.Controls.Add(MakeComboCard(Theme.GlyphCaptions, "Game language", "Language used for in-game text and subtitles (stored in the game registry).", new[] { "English", "Deutsch", "Fran\u00E7ais" }, Math.Max(0, Math.Min(2, _settings.GameLanguage)), i => _settings.GameLanguage = i));
            s.Controls.Add(MakeToggleCard(Theme.GlyphGame, "Skip legal intro screens", "Allows pressing a key to skip startup logo screens.", _settings.AllowLegalSkip, v => _settings.AllowLegalSkip = v));
            s.Controls.Add(MakeToggleCard(Theme.GlyphDocument, "24-hour save timestamps", "Shows save times in 24-hour format.", _settings.SaveTime24h, v => _settings.SaveTime24h = v));
            s.Controls.Add(MakeComboCard(Theme.GlyphRefresh, "Enemy body fade delay", "Controls how long defeated enemies remain visible.", new[] { "Original", "1 minute", "5 minutes", "15 minutes", "Never fade" }, _settings.BodyFadeSeconds == 60 ? 1 : _settings.BodyFadeSeconds == 300 ? 2 : _settings.BodyFadeSeconds == 900 ? 3 : _settings.BodyFadeSeconds == 0 ? 4 : 0, i => _settings.BodyFadeSeconds = i == 1 ? 60 : i == 2 ? 300 : i == 3 ? 900 : i == 4 ? 0 : -1));
            s.Controls.Add(MakeComboCard(Theme.GlyphOpen, "Minimum loading screen time", "Keeps loading hints visible longer on fast SSDs.", new[] { "Original", "5 seconds", "10 seconds", "20 seconds", "Until button pressed" }, _settings.LoadingScreenTime == 5 ? 1 : _settings.LoadingScreenTime == 10 ? 2 : _settings.LoadingScreenTime == 20 ? 3 : _settings.LoadingScreenTime == -1 ? 4 : 0, i => _settings.LoadingScreenTime = i == 1 ? 5 : i == 2 ? 10 : i == 3 ? 20 : i == 4 ? -1 : 0));
            s.Controls.Add(MakeButtonCard(Theme.GlyphFolder, "Open saves folder", "Opens Documents\\Bethesda\\Call of Cthulhu\\Save.", "Open folder", OpenSavesFolder));
            s.Controls.Add(MakeButtonCard(Theme.GlyphRefresh, "Reset Game defaults", "Restores Game settings on this page back to defaults.", "Reset", () => ResetPageDefaults("game", "Game", () =>
            {
                var d = new PatchSettings();
                _settings.GameLanguage = d.GameLanguage;
                _settings.SkipVideos = d.SkipVideos;
                _settings.AllowLegalSkip = d.AllowLegalSkip;
                _settings.SaveTime24h = d.SaveTime24h;
                _settings.BodyFadeSeconds = d.BodyFadeSeconds;
                _settings.LoadingScreenTime = d.LoadingScreenTime;
            })));
            return p;
        }

        Panel BuildCheatsPage()
        {
            FlowLayoutPanel s;
            var p = NewPageShell("Cheats", out s);
            var ini = IniDoc.Load(Path.Combine(_gameDir ?? "", PatchSettings.CocHdIni));
            var items = new[]
            {
                new[] { "GodMode", "God mode", "Prevents player damage." },
                new[] { "InfiniteAmmo", "Infinite ammo", "Weapons do not run out of ammunition." },
                new[] { "GiveAllWeapons", "Give all weapons", "Unlocks every weapon in stock and rebuilt levels." },
                new[] { "DoubleEscapeTime", "Double escape time", "Gives twice as much time during timed escapes." },
                new[] { "UnlockDifficulty", "Unlock Mythos difficulty", "Makes Mythos available from the start." },
                new[] { "UnlockCinematics", "Unlock cinematics", "Unlocks the movie gallery." },
                new[] { "UnlockAllContent", "Unlock all content", "Unlocks hidden extras and bonus content." },
                new[] { "ExtendedEndMovie", "Extended end movie", "Plays the extended ending sequence." },
                new[] { "DebugMenu", "Debug menu", "Enables the original developer debug menu." },
                new[] { "DevContinue", "Developer continue", "Enables developer continue behavior." },
                new[] { "StartInFlyMode", "Start in fly mode", "Starts levels in free-fly camera mode." },
                new[] { "ReachArm", "Extended reach", "Allows interacting with objects from farther away." },
                new[] { "PickStartMap", "Pick start map", "Allows choosing a starting map directly." },
            };
            foreach (var it in items)
            {
                string key = it[0];
                bool cur = ini.Get("Cheats", key, "0") == "1";
                _cheats[key] = cur;
                s.Controls.Add(MakeToggleCard(Theme.GlyphCode, it[1], it[2], cur, v => _cheats[key] = v));
            }
            s.Controls.Add(MakeButtonCard(Theme.GlyphRefresh, "Reset Cheats defaults", "Turns off all cheats on this page.", "Reset", () => ResetPageDefaults("cheats", "Cheats", () =>
            {
                var keys = new List<string>(_cheats.Keys);
                foreach (var k in keys) _cheats[k] = false;
                SaveCheats();
            })));
            return p;
        }

        void SaveCheats()
        {
            if (string.IsNullOrWhiteSpace(_gameDir) || _cheats.Count == 0) return;
            var ini = IniDoc.Load(Path.Combine(_gameDir, PatchSettings.CocHdIni));
            foreach (var kv in _cheats)
                ini.Set("Cheats", kv.Key, kv.Value ? "1" : "0");
            ini.Save();
        }

        CardPanel MakeButtonCard(string glyph, string title, string desc, string buttonText, Action onClick)
        {
            var card = new CardPanel
            {
                Width = Theme.S(700),
                Height = Theme.S(72),
                Margin = new Padding(0, 0, 0, Theme.S(10)),
            };
            var icon = new Label
            {
                Text = glyph,
                Font = Theme.Icon16,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Left = Theme.S(18),
                Top = Theme.S(22),
                Width = Theme.S(28),
                Height = Theme.S(26),
            };
            var lblTitle = new Label
            {
                Text = title,
                UseMnemonic = false,
                Font = Theme.BodyStrong,
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Left = Theme.S(54),
                Top = Theme.S(14),
                AutoSize = true,
            };
            var lblDesc = new Label
            {
                Text = desc,
                UseMnemonic = false,
                Font = Theme.Caption,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Left = Theme.S(54),
                Top = Theme.S(36),
                Width = Theme.S(460),
                Height = Theme.S(26),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            };
            var btn = new FluentButton
            {
                Text = buttonText,
                Height = Theme.S(34),
                Top = Theme.S(19),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
            btn.Fit(120);
            btn.Left = card.Width - Theme.S(18) - btn.Width;
            btn.Click += (s, e) => onClick();
            card.Controls.AddRange(new Control[] { icon, lblTitle, lblDesc, btn });
            WireCardFocus(card, btn, title);
            return card;
        }

        Panel BuildAboutPage()
        {
            FlowLayoutPanel s;
            var p = NewPageShell("About", out s);
            string edition = check != null && check.Steam ? "Steam edition" : "GOG / retail edition";
            bool hasExe = !string.IsNullOrEmpty(_gameDir) && File.Exists(Path.Combine(_gameDir, Game.GameExe));
            bool hasHook = !string.IsNullOrEmpty(_gameDir) &&
                File.Exists(Path.Combine(_gameDir, @"Engine\dinput8.dll")) &&
                File.Exists(Path.Combine(_gameDir, @"Engine\scripts\CoCHD.asi"));
            string compatDesc = hasExe && hasHook
                ? "Game executable and CoCHD.asi hook are installed and ready (" + edition + ")."
                : "Game folder or hook files are incomplete. Re-run Setup to repair.";

            s.Controls.Add(MakeInfoCard(Theme.GlyphInfo, "Dark Corners of the Earth Launcher " + Version.Text, "Clean-room MIT launcher and runtime patcher by Corey Willis. No copyrighted game files are included; supply your own legal copy of the game."));
            s.Controls.Add(MakeInfoCard(hasExe && hasHook ? Theme.GlyphCheck : Theme.GlyphWarning, "Installation & compatibility", compatDesc + (string.IsNullOrEmpty(_gameDir) ? "" : "\n" + DisplayGameDir)));
            s.Controls.Add(MakeButtonCard(Theme.GlyphRefresh, "Check for updates", "Check GitHub Releases now and install newer versions automatically.", "Check now", () => UpdateCheck.Now(this, _gameDir)));
            s.Controls.Add(MakeButtonCard(Theme.GlyphDocument, "README & documentation", "View setup instructions, controller reference, and troubleshooting on GitHub.", "Open README", () =>
            {
                try { Process.Start(new ProcessStartInfo("https://github.com/coreydwillis/DCotE-Launcher#readme") { UseShellExecute = true }); }
                catch (Exception) { }
            }));
            s.Controls.Add(MakeButtonCard(Theme.GlyphCode, "Source code & releases", "Browse the open-source MIT repository and release history on GitHub.", "Open GitHub", () =>
            {
                try { Process.Start(new ProcessStartInfo("https://github.com/coreydwillis/DCotE-Launcher/releases") { UseShellExecute = true }); }
                catch (Exception) { }
            }));
            s.Controls.Add(MakeButtonCard(Theme.GlyphFolder, "Open game folder", "Opens your Call of Cthulhu: Dark Corners of the Earth installation folder.", "Open folder", () =>
            {
                if (string.IsNullOrEmpty(_gameDir)) return;
                try { Process.Start(new ProcessStartInfo(WindowsFiles.Explorer, "\"" + _gameDir + "\"") { UseShellExecute = false }); }
                catch (Exception) { }
            }));
            s.Controls.Add(MakeButtonCard(Theme.GlyphFolder, "Open logs folder", "Opens Engine\\scripts containing CoCHD.ini, CoCHD.log, crash reports, and controller-debug.log.", "Open folder", () =>
            {
                if (string.IsNullOrEmpty(_gameDir)) return;
                string scriptsDir = Path.Combine(_gameDir, @"Engine\scripts");
                if (!Directory.Exists(scriptsDir)) scriptsDir = _gameDir;
                try { Process.Start(new ProcessStartInfo(WindowsFiles.Explorer, "\"" + scriptsDir + "\"") { UseShellExecute = false }); }
                catch (Exception) { }
            }));
            s.Controls.Add(MakeInfoCard(Theme.GlyphDocument, "License & credits", "Licensed under the MIT License. Multiplayer relay powered by PsyNet. Built independently without third-party proprietary patches."));
            return p;
        }

        void LaunchGame(bool force = false)
        {
            string exe = Path.Combine(_gameDir, Game.GameExe);
            if (!File.Exists(exe))
            {
                SetStatus("Game executable not found", Ink.Bad);
                MessageDialog.Show(this, Text, "Game executable not found:\n" + exe, Severity.Warning);
                return;
            }
            string dinput = Path.Combine(_gameDir, @"Engine\dinput8.dll");
            string asi = Path.Combine(_gameDir, @"Engine\scripts\CoCHD.asi");
            if (!File.Exists(dinput) || !File.Exists(asi))
            {
                SetStatus("Hook files missing", Ink.Bad);
                MessageDialog.Show(this, Text,
                    "Launcher hook files are missing from the Engine folder (" +
                    (!File.Exists(dinput) ? "Engine\\dinput8.dll" : "Engine\\scripts\\CoCHD.asi") +
                    "). Re-run the Windows setup installer to repair the installation.",
                    Severity.Warning);
                return;
            }
            if (check.Steam && !FromSteam && !force)
            {
                SetStatus("Ready", Ink.Secondary);
                AskSteamToPlay();
                return;
            }
            try
            {
                SetGameButtonsEnabled(false);
                if (_homePanel != null)
                    _homePanel.SetGameState("Launching...", "Starting Dark Corners of the Earth...", true);
                NativeMethods.AllowSetForegroundWindow(-1);
                var log = new StringBuilder();
                log.Append("launch exe=").Append(exe)
                    .Append(" steam=").Append(check.Steam ? "1" : "0")
                    .Append(" fromSteam=").Append(FromSteam ? "1" : "0")
                    .Append(" force=").Append(force ? "1" : "0");

                var proc = Process.Start(new ProcessStartInfo(exe)
                {
                    WorkingDirectory = Path.GetDirectoryName(exe),
                    UseShellExecute = !check.Steam,
                });
                if (proc != null)
                {
                    log.Append(" pid=").Append(proc.Id);
                    TrackGameProcess(proc);
                    SetStatus("Game running", Ink.Good);
                    if (_homePanel != null)
                        _homePanel.SetGameState("Running", "Dark Corners of the Earth is running", false);
                    bool isSteam = check.Steam;
                    Task.Factory.StartNew(() => VerifyHookLoaded(proc, exe, isSteam, log));
                }
                else
                {
                    log.Append(" proc=null");
                    WriteStartLog(log);
                    SetStatus("Ready", Ink.Secondary);
                    SetGameButtonsEnabled(true);
                    if (_homePanel != null) _homePanel.ClearGameState();
                }
            }
            catch (Exception ex)
            {
                SetStatus("Launch failed", Ink.Bad);
                SetGameButtonsEnabled(true);
                if (_homePanel != null) _homePanel.ClearGameState();
                MessageDialog.Show(this, Text, ex.Message, Severity.Error);
            }
        }

        void OnGameExited(Process proc)
        {
            if (playing != proc)
                return;
            playing = null;
            SetStatus("Ready", Ink.Secondary);
            SetGameButtonsEnabled(true);
            if (_homePanel != null)
                _homePanel.ClearGameState();
            RefreshHomeStatus();
        }

        void TrackGameProcess(Process proc)
        {
            if (proc == null) return;
            playing = proc;
            UpdateCatchupButton();
            try
            {
                proc.EnableRaisingEvents = true;
                proc.Exited += (s, ev) =>
                {
                    if (!IsDisposed && IsHandleCreated)
                        BeginInvoke(new Action(() => OnGameExited(proc)));
                    else if (playing == proc)
                        playing = null;
                };
            }
            catch (Exception) { OnGameExited(proc); }
            if (_settings.SingleCore)
            {
                try { proc.ProcessorAffinity = new IntPtr(1); } catch (Exception) { }
            }
        }

        static bool IsAsiLoaded(Process proc)
        {
            if (proc == null) return false;
            int pid = proc.Id;
            if (NativeMethods.HookMarked(pid, "started") || NativeMethods.HookMarked(pid, "loaded"))
                return true;
            foreach (var mod in NativeMethods.ModulesOf(proc))
            {
                if (mod.EndsWith("\\CoCHD.asi", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        static bool WaitForHook(Process proc, int maxMs, StringBuilder log)
        {
            int elapsed = 0;
            int windowWait = -1;
            while (elapsed < maxMs)
            {
                bool exited = false;
                try { exited = proc.HasExited; } catch (Exception) { exited = true; }
                if (exited)
                {
                    log.Append(" exited_at=").Append(elapsed).Append("ms");
                    return false;
                }
                if (IsAsiLoaded(proc))
                {
                    log.Append(" hook_ok_at=").Append(elapsed).Append("ms");
                    return true;
                }
                try
                {
                    proc.Refresh();
                    if (proc.MainWindowHandle != IntPtr.Zero)
                    {
                        if (windowWait < 0)
                        {
                            windowWait = 0;
                            log.Append(" hwnd_at=").Append(elapsed).Append("ms");
                        }
                        else
                        {
                            windowWait += 200;
                            if (windowWait >= 2400)
                                return false;
                        }
                    }
                }
                catch (Exception) { }
                Thread.Sleep(200);
                elapsed += 200;
            }
            return IsAsiLoaded(proc);
        }

        Process StartGameFromExplorer(string exe, StringBuilder log)
        {
            try
            {
                var before = new HashSet<int>();
                foreach (var p in Process.GetProcessesByName("CoCMainWin32"))
                {
                    before.Add(p.Id);
                    p.Dispose();
                }
                using (Process.Start(new ProcessStartInfo(WindowsFiles.Explorer, "\"" + exe + "\"") { UseShellExecute = false })) { }
                for (int waited = 0; waited < 6000; waited += 200)
                {
                    Thread.Sleep(200);
                    foreach (var p in Process.GetProcessesByName("CoCMainWin32"))
                    {
                        if (!before.Contains(p.Id))
                        {
                            log.Append(" explorer_pid=").Append(p.Id);
                            return p;
                        }
                        p.Dispose();
                    }
                }
            }
            catch (Exception ex)
            {
                log.Append(" explorer_err=").Append(ex.Message);
            }
            return null;
        }

        void VerifyHookLoaded(Process proc, string exe, bool isSteam, StringBuilder log)
        {
            try
            {
                if (WaitForHook(proc, 15000, log))
                {
                    WriteStartLog(log);
                    return;
                }
                bool exited = false;
                try { exited = proc.HasExited; } catch (Exception) { exited = true; }
                if (exited)
                {
                    WriteStartLog(log);
                    return;
                }

                string[] mods = NativeMethods.ModulesOf(proc);
                log.Append(" hook_missing mods=").Append(mods.Length);
                if (!isSteam)
                {
                    log.Append(" retry=explorer");
                    try
                    {
                        proc.Kill();
                        proc.WaitForExit(2000);
                    }
                    catch (Exception) { }

                    Process retried = StartGameFromExplorer(exe, log);
                    if (retried != null)
                    {
                        if (!IsDisposed && IsHandleCreated)
                            BeginInvoke(new Action(() => TrackGameProcess(retried)));
                        if (WaitForHook(retried, 10000, log))
                        {
                            WriteStartLog(log);
                            return;
                        }
                        mods = NativeMethods.ModulesOf(retried);
                        log.Append(" retry_hook_missing mods=").Append(mods.Length);
                    }
                }

                WriteStartLog(log);
                if (!IsDisposed && IsHandleCreated)
                {
                    BeginInvoke(new Action(() =>
                    {
                        if (IsDisposed) return;
                        SetStatus("Warning: CoCHD.asi did not load into the game. See Engine\\launcher-start.log.", Ink.Warn);
                        MessageDialog.Show(this, Text,
                            "The game started, but DCoTE Launcher's hook (Engine\\scripts\\CoCHD.asi) did not load into CoCMainWin32.exe.\n\n" +
                            "Launcher settings will not apply until Engine\\dinput8.dll is allowed to load. Check antivirus exclusions and see Engine\\launcher-start.log for details.",
                            Severity.Warning);
                    }));
                }
            }
            catch (Exception ex)
            {
                log.Append(" verify_err=").Append(ex.Message);
                WriteStartLog(log);
            }
        }

        void CaptureAllSnapshots(string outDir)
        {
            Directory.CreateDirectory(outDir);
            string suffix = Theme.Dark ? "-dark.png" : "-light.png";
            for (int i = 0; i < _pages.Count; i++)
            {
                ShowPage(i);
                Application.DoEvents();
                using (var bmp = new Bitmap(Width, Height))
                {
                    DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                    bmp.Save(Path.Combine(outDir, "launcher-" + _pageKeys[i] + suffix), ImageFormat.Png);
                }
                if (_pageKeys[i] == "controller" && _pages[i].Controls.Count > 0 && _pages[i].Controls[0] is Panel)
                {
                    var scroll = (Panel)_pages[i].Controls[0];
                    scroll.AutoScrollPosition = new Point(0, Theme.S(890));
                    Application.DoEvents();
                    using (var bmp = new Bitmap(Width, Height))
                    {
                        DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                        bmp.Save(Path.Combine(outDir, "launcher-controller-debug" + suffix), ImageFormat.Png);
                    }
                    scroll.AutoScrollPosition = new Point(0, 0);
                }
            }
        }

        sealed class NavItem : Control
        {
            public bool Active;
            readonly string _text;
            readonly string _glyph;
            bool _hover;

            public NavItem(string text, string glyph)
            {
                _text = text;
                _glyph = glyph;
                Cursor = Cursors.Hand;
                TabStop = true;
                AccessibleName = text;
                AccessibleRole = AccessibleRole.PushButton;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            }

            protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
            protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
                {
                    e.Handled = true;
                    OnClick(EventArgs.Empty);
                    return;
                }
                base.OnKeyDown(e);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                g.Clear(Parent != null ? Parent.BackColor : Theme.Window);

                if (Active || _hover)
                {
                    Color fill = Active ? Theme.CardLit : Theme.Blend(Theme.Window, Theme.CardLit, 0.55);
                    var r = new RectangleF(0, Theme.S(2), Width - Theme.S(2), Height - Theme.S(4));
                    Theme.Surface(g, r, Theme.S(6), fill, null);
                }
                if (Active)
                {
                    var bar = new RectangleF(Theme.S(2), Theme.S(10), Theme.S(3), Height - Theme.S(20));
                    Theme.Surface(g, bar, Theme.S(2), Theme.Accent, null);
                }
                if (Focused)
                {
                    var fr = new RectangleF(1, Theme.S(2) + 1, Math.Max(1, Width - 3), Math.Max(1, Height - Theme.S(4) - 2));
                    using (var path = Theme.Round(fr, Theme.S(6)))
                    using (var pen = new Pen(Theme.Accent, 1.5f))
                        g.DrawPath(pen, path);
                }

                Color ink = Active ? Theme.Text : Theme.TextSecondary;
                TextRenderer.DrawText(g, _glyph, Theme.Icon16, new Rectangle(Theme.S(14), 0, Theme.S(24), Height), ink, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, _text, Active ? Theme.BodyStrong : Theme.Body, new Rectangle(Theme.S(44), 0, Width - Theme.S(48), Height), ink, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
    }
}
