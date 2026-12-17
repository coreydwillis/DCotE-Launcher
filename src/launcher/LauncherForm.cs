using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CoCHD
{
    partial class LauncherForm : Form
    {
        readonly string dir;
        PatchSettings s;
        readonly GameCheck check;

        readonly DoubleBufferedPanel hero = new DoubleBufferedPanel();
        readonly Surface nav = new Surface();
        readonly Surface navButtons = new Surface { AutoScroll = true };
        InkLabel navMotto;
        readonly Surface content = new Surface();
        readonly Surface bottom = new Surface();
        readonly List<NavItem> navItems = new List<NavItem>();
        readonly List<Control> pages = new List<Control>();
        readonly List<string> pageSnapshotNames = new List<string>();
        readonly InkLabel status = Theme.Label("", Theme.Body, Ink.Secondary);
        readonly Timer statusTimer = new Timer { Interval = 4000 };
        readonly Panel padHints = new Panel();
        readonly List<GlyphIcon> glyphs = new List<GlyphIcon>();
        readonly Pads pads = new Pads();
        readonly Timer padTimer = new Timer { Interval = 50 };
        readonly List<KeyValuePair<DataGridView, bool>> grids = new List<KeyValuePair<DataGridView, bool>>();
        PadState lastPad;
        int page;
        bool snapshot;

        // display
        FluentCombo cbResolution, cbMode, cbFrameRate;
        FluentSlider slFov;
        decimal fovScale;
        TextField tbResolution;
        CheckBox chkCustomRes, chkVSync;
        InkLabel lblResolution, lblFov;
        // graphics
        FluentCombo cbLighting, cbCharacterLighting, cbCharacterSpecular, cbBrightness, cbMsaa, cbAniso;
        CheckBox chkGrain, chkLampGlow, chkPillarboxVideos;
        // compatibility
        CheckBox chkSingleCore, chkLaa, chkCrashReport, chkCrashDump;
        // sound
        CheckBox chkSubtitles;
        FluentCombo cbSpeakerOutput;
        // mouse & keyboard
        GameOptions options = GameOptions.Load();
        FluentCombo cbCursor;
        CheckBox chkModernMouse, chkInvert;
        FluentSlider slSens;
        InkLabel lblSens;
        DataGridView grid;
        // controller
        CheckBox chkPad, chkPadInvert, chkRumble, chkAnalogLean;
        FluentSlider slPadLook;
        InkLabel lblPadLook, lblPadStatus;
        // game
        FluentCombo cbLanguage, cbVoiceLanguage;
        FluentCombo cbBodyFade, cbLoading;
        CheckBox chkSaveTime, chkLegalSkip;
        readonly Dictionary<string, CheckBox> cheatChecks = new Dictionary<string, CheckBox>();
        FluentCombo cbIntro;
        InkLabel lblIntro;
        readonly Dictionary<string, CheckBox> introChecks = new Dictionary<string, CheckBox>();
        bool introFilling;

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public LauncherForm(string dir)
        {
            this.dir = dir;
            check = Game.Check(dir);
            s = PatchSettings.Load(dir);

            Text = Product.Name;
            FormBorderStyle = FormBorderStyle.Sizable;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Window;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(W, H);
            DoubleBuffered = true;
            KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

            BuildLayout();
            LoadValues();
            // what the controls make of the settings: rounding there isn't a change
            TakeValues();
            s.MarkShown();
            MarkSaved();
            ShowPage(0);
            UpdateStatus();
            Theme.ScaleToDpi(this);
            nav.Resize += (o, e) => LayoutNavigation();
            navMotto.SizeChanged += (o, e) => LayoutNavigation();
            FitToScreen();
            RememberFullView();
            Theme.Changed += OnThemeChanged;
            padTimer.Tick += (o, e) => PollPad();
            padTimer.Start();
        }

        // ---- window frame ------------------------------------------------------------------------

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.StyleFrame(this);
        }

        /// <summary>The window is laid out for 96 DPI; on a small or zoomed screen it is made to fit the work area.</summary>
        void FitToScreen()
        {
            var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            var min = new Size(Theme.S(820), Theme.S(560));
            MinimumSize = new Size(Math.Min(min.Width, wa.Width), Math.Min(min.Height, wa.Height));
            var size = SizeFromClientSize(ClientSize);
            Size = new Size(Math.Min(size.Width, wa.Width), Math.Min(size.Height, wa.Height));
        }

        const int WM_SYSCOLORCHANGE = 0x0015, WM_SETTINGCHANGE = 0x001A, WM_THEMECHANGED = 0x031A, WM_DWMCOLORIZATIONCOLORCHANGED = 0x0320;
        bool rethemePending;

        // light / dark mode, the accent colour and high contrast are followed live
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == WM_SETTINGCHANGE || m.Msg == WM_SYSCOLORCHANGE || m.Msg == WM_THEMECHANGED || m.Msg == WM_DWMCOLORIZATIONCOLORCHANGED)
            {
                if (!rethemePending && IsHandleCreated)
                {
                    rethemePending = true;
                    BeginInvoke(new Action(() => { rethemePending = false; Theme.Reload(); }));
                }
            }
        }

        void OnThemeChanged()
        {
            BackColor = Theme.Window;
            ForeColor = Theme.Text;
            Theme.StyleFrame(this);
            foreach (var g in grids)
                StyleGrid(g.Key, g.Value);
            Invalidate(true);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.S))
            {
                Apply();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            if ((keyData & Keys.KeyCode) == Keys.Tab && !Theme.FocusVisible)
                Theme.FocusVisible = true;
            return base.ProcessDialogKey(keyData);
        }

        // ---- layout ------------------------------------------------------------------------------

        const int W = 1000, H = 760, HeroH = 104, BottomH = 64, Gap = 12;
        const int NavW = 232;
        const int NavRow = 40;
        const int CardH = 60, CardGap = 4;
        int PageW { get { return content.Width - 18; } }

        void BuildLayout()
        {
            hero.Bounds = new Rectangle(Gap, Gap, W - 2 * Gap, HeroH);
            hero.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            hero.Paint += (o, e) => Banner.Paint(e.Graphics, hero.ClientRectangle, Theme.Window, T.Get("hero_launcher", Version.Text));
            BuildSimpleSwitch();
            BuildEditionChoice();
            Controls.Add(hero);

            int mainY = Gap + HeroH + Gap, mainH = H - mainY - BottomH;
            nav.Bounds = new Rectangle(Gap - 4, mainY, NavW, mainH);
            nav.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
            Controls.Add(nav);
            navButtons.Bounds = nav.ClientRectangle;
            nav.Controls.Add(navButtons);
            // a line from the game (see Quotes), or the motto until there is one; the screenshots keep the motto
            var motto = navMotto = Theme.Label(T.Get("motto"), Theme.Caption, Ink.Tertiary);
            motto.MaximumSize = new Size(NavW - 40, 0);
            motto.Location = new Point(18, mainH - 44);
            nav.Controls.Add(motto);
            if (Game.DemoDir == null)
            {
                var quote = Quotes.Pick();
                if (quote != null)
                    motto.Text = "“" + quote + "”";
                var tool = ModTool();
                if (!Quotes.Cached && tool != null)
                    System.Threading.ThreadPool.QueueUserWorkItem(_ =>
                    {
                        // the window may be gone by now: nothing here may throw on this thread
                        try
                        {
                            if (!Quotes.Build(tool, dir))
                                return;
                            var q = Quotes.Pick();
                            if (q != null && IsHandleCreated && !IsDisposed)
                                BeginInvoke(new Action(() => { if (!motto.IsDisposed) motto.Text = "“" + q + "”"; }));
                        }
                        catch (Exception) { }
                    });
            }

            content.Bounds = new Rectangle(NavW + Gap + 4, mainY, W - NavW - Gap - 4 - 4, mainH);
            content.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(content);

            AddPage("nav_display", Theme.GlyphDisplay, "display", BuildDisplayPage());
            AddPage("nav_gfx", Theme.GlyphFilter, "graphics", BuildGraphicsPage());
            AddPage("nav_reshade", Theme.GlyphPhoto, "reshade", BuildReShadePage());
            AddPage("nav_compatibility", Theme.GlyphMemory, "compatibility", BuildCompatibilityPage());
            AddPage("nav_audio", Theme.GlyphVolume, "sound", BuildAudioPage());
            AddPage("nav_mouse", Theme.GlyphKeyboard, "mouse-keyboard", BuildMousePage());
            AddPage("nav_pad", Theme.GlyphGamepad, "controller", BuildPadPage());
            AddPage("nav_game", Theme.GlyphFilm, "game", BuildGamePage());
            AddPage("nav_access", Theme.GlyphAccess, "accessibility", BuildAccessibilityPage());
            AddPage("nav_cheats", Theme.GlyphCode, "cheats", BuildCheatsPage());
            AddPage("nav_mods", Theme.GlyphPuzzle, "mods", BuildModsPage());
            if (Game.DemoDir == null)
                AddPage("nav_multiplayer", Theme.GlyphGamepad, "multiplayer", BuildMultiplayerPage());
            AddPage("nav_settings", Theme.GlyphSettings, "settings", BuildSettingsPage());
            AddPage("nav_info", Theme.GlyphInfo, "about", BuildInfoPage());
            foreach (var p in pages)
            {
                p.Dock = DockStyle.Fill;
                p.Visible = false;
                content.Controls.Add(p);
            }

            bottom.Bounds = new Rectangle(0, H - BottomH, W, BottomH);
            bottom.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            bottom.Paint += (o, e) =>
            {
                using (var p = new Pen(Theme.Divider))
                    e.Graphics.DrawLine(p, 0, 0, bottom.Width, 0);
            };
            Controls.Add(bottom);

            var play = Theme.Button(T.Get("btn_play"), true, Theme.GlyphPlay).Fit(132);
            play.Location = new Point(W - Gap - 4 - play.Width, 16);
            play.Click += (o, e) => Play();
            var apply = Theme.Button(T.Get("btn_apply"), false, Theme.GlyphSave).Fit(120);
            apply.Location = new Point(play.Left - 8 - apply.Width, 16);
            apply.Click += (o, e) => Apply();
            var closeButton = Theme.Button(T.Get("btn_close")).Fit(120);
            closeButton.Location = new Point(apply.Left - 8 - closeButton.Width, 16);
            closeButton.Click += (o, e) => Close();
            foreach (var b in new[] { play, apply, closeButton })
                b.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            bottom.Controls.AddRange(new Control[] { play, apply, closeButton });

            status.AutoSize = false;
            status.AutoEllipsis = true;
            status.TextAlign = ContentAlignment.MiddleLeft;
            status.Bounds = new Rectangle(Gap + 8, 16, closeButton.Left - Gap - 24, 32);
            status.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            bottom.Controls.Add(status);
            statusTimer.Tick += (o, e) => ShowWarning();
            BuildPadHints(closeButton.Left - Gap - 24);
        }

        // controller hints at the bottom left, only while a pad is connected: [LB][RB] Page  [A] Select  ...
        void BuildPadHints(int width)
        {
            padHints.Bounds = new Rectangle(Gap + 8, 20, width, 24);
            padHints.BackColor = Color.Transparent;
            padHints.Visible = false;
            var items = new[]
            {
                new[] { "lb", "rb" }, new[] { T.Get("hint_page") },
                new[] { "a" }, new[] { T.Get("hint_select") },
                new[] { "y" }, new[] { T.Get("hint_apply") },
                new[] { "start" }, new[] { T.Get("hint_play") },
            };
            for (int i = 0; i < items.Length; i += 2)
            {
                var icon = new GlyphIcon { Height = 20, Top = 2, Keys = items[i] };
                glyphs.Add(icon);
                padHints.Controls.Add(icon);
                padHints.Controls.Add(Theme.Label(items[i + 1][0], Theme.Caption, Ink.Secondary));
            }
            bottom.Controls.Add(padHints);
            padHints.BringToFront();
        }

        // after DPI scaling and whenever the glyph kind changes: line the icons and words up again
        void LayoutPadHints()
        {
            int x = 0, gap = Theme.S(6);
            foreach (Control c in padHints.Controls)
            {
                var icon = c as GlyphIcon;
                if (icon != null)
                    icon.Refit();
                c.Left = x;
                if (c is Label)
                    c.Top = (padHints.Height - c.Height) / 2;
                x += c.Width + (c is Label ? gap * 3 : gap);
            }
        }

        PadKind shownKind = (PadKind)(-1);

        void ShowPadHints(PadKind k)
        {
            bool show = k != PadKind.None && status.Text == "";
            if (k != PadKind.None && k != shownKind)
            {
                shownKind = k;
                foreach (var g in glyphs)
                    g.Kind = k == PadKind.PlayStation ? "ps" : "xbox";
                LayoutPadHints();
            }
            if (padHints.Visible != show)
                padHints.Visible = show;
            status.Visible = !show;
        }

        void AddPage(string titleKey, string glyph, string snapshotName, Control contentPage)
        {
            int index = pages.Count;
            var item = new NavItem { Text = T.Get(titleKey), Glyph = glyph, Bounds = new Rectangle(4, index * NavRow, NavW - 12, 36) };
            item.Click += (o, e) => ShowPage(index);
            navButtons.Controls.Add(item);
            navItems.Add(item);
            pages.Add(contentPage);
            pageSnapshotNames.Add(snapshotName);
        }

        void LayoutNavigation()
        {
            // Give the page list the full sidebar when space is tight.
            int listHeight = Enumerable.Range(0, navItems.Count).Count(PageShown) * Theme.S(NavRow);
            int footerHeight = navMotto.Height + Theme.S(28);
            bool showMotto = nav.ClientSize.Height >= listHeight + footerHeight;
            navMotto.Visible = showMotto;
            navMotto.Top = nav.ClientSize.Height - navMotto.Height - Theme.S(14);
            navButtons.SetBounds(0, 0, nav.ClientSize.Width, Math.Max(0, nav.ClientSize.Height - (showMotto ? footerHeight : 0)));
            int scrollWidth = navButtons.Height < listHeight ? SystemInformation.VerticalScrollBarWidth : 0;
            int row = 0;
            for (int i = 0; i < navItems.Count; i++)
            {
                navItems[i].Width = Math.Max(0, navButtons.Width - Theme.S(12) - scrollWidth);
                if (PageShown(i))
                    navItems[i].Top = row++ * Theme.S(NavRow) + navButtons.AutoScrollPosition.Y;
            }
        }

        void ShowPage(int index)
        {
            page = index;
            for (int i = 0; i < pages.Count; i++)
            {
                pages[i].Visible = i == index;
                navItems[i].Selected = i == index;
            }
            navButtons.ScrollControlIntoView(navItems[index]);
        }

        // ---- page building blocks --------------------------------------------------------------------

        /// <summary>A scrolling page with its title.</summary>
        Surface NewPage(string title, out int y)
        {
            var p = new Surface { AutoScroll = true, Bounds = new Rectangle(0, 0, content.Width, content.Height) };
            p.Resize += (o, e) => LayoutPage(p);
            p.Layout += (o, e) => LayoutPage(p);
            var head = Theme.Label(title, Theme.Title);
            head.Location = new Point(2, 0);
            p.Controls.Add(head);
            y = 52;
            return p;
        }

        /// <summary>Marks a page's child: it reaches the page's right edge (stretch), or keeps its distance to it.</summary>
        class Pin
        {
            public bool Stretch;
            public int Right;       // 96-DPI units from the right edge
        }

        static T Stretch<T>(T c) where T : Control { c.Tag = new Pin { Stretch = true }; return c; }

        T PinRight<T>(T c) where T : Control { c.Tag = new Pin { Right = PageW - c.Right }; return c; }

        /// <summary>
        /// Lines the page's cards up with its right edge. The edge stays where it is whether or not the page
        /// shows a scroll bar, so cards keep their width when switching pages.
        /// </summary>
        static void LayoutPage(Panel p)
        {
            int right = p.Width - SystemInformation.VerticalScrollBarWidth - Theme.S(2);
            foreach (Control c in p.Controls)
            {
                var pin = c.Tag as Pin;
                if (pin == null)
                    continue;
                if (pin.Stretch)
                {
                    int w = Math.Max(Theme.S(200), right - c.Left);
                    if (c.Width != w)
                        c.Width = w;
                }
                else
                {
                    int x = right - Theme.S(pin.Right) - c.Width;
                    if (c.Left != x)
                        c.Left = x;
                }
            }
        }

        /// <summary>
        /// A Windows Settings style card: icon, header and an optional description on the left, the control on
        /// the right. The description label is returned for texts that change.
        /// </summary>
        Surface Card(Panel p, ref int y, string glyph, string header, string description, Control control, out InkLabel desc)
        {
            var card = Stretch(new Surface { IsCard = true, Glyph = glyph, Bounds = new Rectangle(0, y, PageW, CardH) });
            int x = glyph != null ? 56 : 16;
            int cw = control != null ? control.Width + 32 : 16;
            // measured as wide as it will be once the window is scaled
            var limit = new Size(PageW - x - cw, 0);
            var head = Theme.Label(header);
            head.MaximumSize = new Size(Theme.S(limit.Width), 0);
            card.Controls.Add(head);
            desc = null;
            int textH = Theme.Unscaled(head.PreferredHeight);
            if (description != null)
            {
                desc = Theme.Label(description, Theme.Caption, Ink.Secondary);
                desc.MaximumSize = head.MaximumSize;
                card.Controls.Add(desc);
                textH += Theme.Unscaled(desc.PreferredHeight);
            }
            int headH = Theme.Unscaled(head.PreferredHeight);
            head.MaximumSize = limit;
            if (desc != null)
                desc.MaximumSize = limit;
            card.Height = Math.Max(CardH, textH + 26);
            head.Location = new Point(x, (card.Height - textH) / 2);
            if (desc != null)
                desc.Location = new Point(x, head.Top + headH);
            if (control != null)
            {
                control.Location = new Point(PageW - 16 - control.Width, (card.Height - control.Height) / 2);
                control.Anchor = AnchorStyles.Top | AnchorStyles.Right;
                card.Controls.Add(control);
            }
            p.Controls.Add(card);
            y += card.Height + CardGap;
            return card;
        }

        Surface Card(Panel p, ref int y, string glyph, string header, string description, Control control)
        {
            InkLabel desc;
            return Card(p, ref y, glyph, header, description, control, out desc);
        }

        CheckBox Toggle(Panel p, ref int y, string glyph, string label, string description = null)
        {
            var t = new ToggleSwitch();
            Card(p, ref y, glyph, label, description, t);
            return t;
        }

        FluentCombo ComboRow(Panel p, ref int y, string glyph, string label, FluentCombo cb, string description = null)
        {
            Card(p, ref y, glyph, label, description, cb);
            return cb;
        }

        /// <summary>A slider with its value written to its left.</summary>
        FluentSlider Slider(Panel p, ref int y, string glyph, string label, int min, int max, out InkLabel value, string description = null)
        {
            var sl = new FluentSlider { Minimum = min, Maximum = max, Width = 220, AccessibleName = label, AccessibleRole = AccessibleRole.Slider };
            var pair = new Panel { BackColor = Color.Transparent, Size = new Size(sl.Width + 76, 32) };
            value = Theme.Label("", Theme.Body, Ink.Secondary);
            value.AutoSize = false;
            value.TextAlign = ContentAlignment.MiddleRight;
            value.Bounds = new Rectangle(0, 0, 68, 32);
            sl.Location = new Point(76, 0);
            pair.Controls.Add(value);
            pair.Controls.Add(sl);
            Card(p, ref y, glyph, label, description, pair);
            return sl;
        }

        /// <summary>A section header between groups of cards, with an optional note to its right.</summary>
        InkLabel SubHead(Panel p, ref int y, string text, string note, Ink noteInk = Ink.Secondary)
        {
            y += 14;
            var l = Theme.Label(text, Theme.BodyStrong);
            l.Location = new Point(2, y);
            p.Controls.Add(l);
            InkLabel h = null;
            if (note != null)
            {
                h = Theme.Label(note, Theme.Caption, noteInk);
                h.Location = new Point(2 + Theme.Unscaled(l.PreferredWidth) + 12, y + 3);
                p.Controls.Add(h);
            }
            y += 30;
            return h;
        }

        InkLabel Note(Panel p, ref int y, string text)
        {
            var info = Theme.Label(text, Theme.Caption, Ink.Secondary);
            info.MaximumSize = new Size(PageW - 4, 0);
            info.Location = new Point(2, y);
            p.Controls.Add(info);
            y += Theme.Unscaled(info.PreferredHeight) + 10;
            return info;
        }

        /// <summary>A grid on a card: the key bindings, the controller layout and the mod list.</summary>
        Surface GridCard(Panel p, ref int y, DataGridView g, int height)
        {
            var card = Stretch(new Surface { IsCard = true, Bounds = new Rectangle(0, y, PageW, height) });
            g.Bounds = new Rectangle(6, 6, PageW - 12, height - 12);
            g.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            card.Controls.Add(g);
            p.Controls.Add(card);
            y += height + 8;
            return card;
        }

        void StyleGrid(DataGridView g, bool selectable)
        {
            g.BackgroundColor = Theme.Card;
            g.GridColor = Theme.Divider;
            g.DefaultCellStyle.BackColor = Theme.Card;
            g.DefaultCellStyle.ForeColor = Theme.TextSecondary;
            selectable &= g.Enabled;
            g.DefaultCellStyle.SelectionBackColor = selectable ? Theme.Selection : Theme.Card;
            g.DefaultCellStyle.SelectionForeColor = selectable ? Theme.Text : Theme.TextSecondary;
            g.AlternatingRowsDefaultCellStyle.BackColor = Theme.Card;
            g.AlternatingRowsDefaultCellStyle.SelectionBackColor = selectable ? Theme.Selection : Theme.Card;
            for (int c = 0; c < g.Columns.Count; c++)
            {
                if (g.Columns[c].Tag as string == "value")
                {
                    g.Columns[c].DefaultCellStyle.ForeColor = Theme.Text;
                    g.Columns[c].DefaultCellStyle.SelectionForeColor = Theme.Text;
                }
            }
            foreach (Control c in g.Controls)
                Theme.StyleScrollBars(c);
            g.Invalidate();
        }

        DataGridView Table(int columns, int rows, bool selectable, int nameWeight = 30, int valueWeight = 20)
        {
            var g = new DataGridView
            {
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                AllowUserToResizeColumns = false,
                ReadOnly = true,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.CellSelect,
                ScrollBars = ScrollBars.None,
                RowHeadersVisible = false,
                ColumnHeadersVisible = false,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            };
            g.DefaultCellStyle.Font = Theme.Body;
            g.DefaultCellStyle.Padding = new Padding(Theme.S(8), 0, Theme.S(4), 0);
            g.RowTemplate.Height = TextRenderer.MeasureText("Ag", Theme.Body).Height + Theme.S(10);
            // two entries per line: name, value, name, value
            for (int c = 0; c < columns; c++)
            {
                g.Columns.Add("c" + c, "");
                g.Columns[c].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                g.Columns[c].FillWeight = c % 2 == 0 ? nameWeight : valueWeight;
                g.Columns[c].SortMode = DataGridViewColumnSortMode.NotSortable;
                if (c % 2 == 1)
                    g.Columns[c].Tag = "value";
            }
            g.Height = Theme.Unscaled(g.RowTemplate.Height) * rows;
            g.HandleCreated += (o, e) => StyleGrid(g, selectable);
            StyleGrid(g, selectable);
            grids.Add(new KeyValuePair<DataGridView, bool>(g, selectable));
            return g;
        }

        /// <summary>Buttons side by side from the left, each as wide as its text.</summary>
        static void ButtonRow(Panel p, int y, params FluentButton[] buttons)
        {
            int x = 0;
            foreach (var b in buttons)
            {
                b.Fit(112);
                b.Location = new Point(x, y);
                x = b.Right + 8;
                p.Controls.Add(b);
            }
        }

        static FluentCombo Options(params string[] pairs)
        {
            var cb = new FluentCombo { Width = 260 };
            for (int i = 0; i + 1 < pairs.Length; i += 2)
                cb.Items.Add(new Choice(pairs[i], pairs[i + 1]));
            return cb;
        }

        static void Select(FluentCombo cb, string value)
        {
            foreach (Choice c in cb.Items)
            {
                if (string.Equals(c.Value, value, StringComparison.OrdinalIgnoreCase))
                {
                    cb.SelectedItem = c;
                    return;
                }
            }
            // value set by hand in the ini: show it rather than silently replacing it
            var custom = new Choice(value, T.Get("opt_custom", value));
            cb.Items.Add(custom);
            cb.SelectedItem = custom;
        }

        static string Value(FluentCombo cb) { return ((Choice)cb.SelectedItem).Value; }

        static void SelectEnhancementScale(FluentCombo cb, string value, string format, string fallback)
        {
            decimal number;
            Select(cb, decimal.TryParse(value, NumberStyles.Float, Inv, out number)
                ? number.ToString(format, Inv) : fallback);
        }

        static void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch (Exception) { }
        }

        // ---- pages -------------------------------------------------------------------------------

        Control BuildDisplayPage()
        {
            int y;
            var p = NewPage(T.Get("nav_display"), out y);
            // the list offers the monitor's modes; "custom" takes any valid WxH
            var auto = Display.Auto();
            cbResolution = Options("auto", T.Get("gfx_res_auto", auto.Width, auto.Height));
            foreach (var m in Display.Modes())
                cbResolution.Items.Add(new Choice(m.Width + "x" + m.Height, m.ToString()));
            ComboRow(p, ref y, Theme.GlyphResize, T.Get("gfx_res"), cbResolution, T.Get("gfx_res_hint"));
            // the check box shows the field and takes over from the list
            chkCustomRes = new FluentCheck();
            tbResolution = new TextField { Width = 160 };
            var pair = new Panel { BackColor = Color.Transparent, Size = new Size(tbResolution.Width + 12 + Theme.Unscaled(chkCustomRes.Width), 32) };
            tbResolution.Location = new Point(0, (pair.Height - tbResolution.Height) / 2);
            chkCustomRes.Location = new Point(tbResolution.Width + 12, (pair.Height - Theme.Unscaled(chkCustomRes.Height)) / 2);
            pair.Controls.Add(tbResolution);
            pair.Controls.Add(chkCustomRes);
            Optional(p, ref y, (ref int at) =>
            {
                Card(p, ref at, Theme.GlyphEdit, T.Get("gfx_res_custom_row"), T.Get("gfx_res_custom_off"), pair, out lblResolution);
            }, () => chkCustomRes.Checked);
            tbResolution.Box.TextChanged += (o, e) => UpdateResolutionUi();
            chkCustomRes.CheckedChanged += (o, e) =>
            {
                UpdateResolutionUi();
                if (chkCustomRes.Checked && chkCustomRes.Focused)
                    tbResolution.Box.Focus();
            };
            cbMode = ComboRow(p, ref y, Theme.GlyphDisplay, T.Get("gfx_mode"), Options("fullscreen", T.Get("gfx_mode_fs"), "borderless", T.Get("gfx_mode_bl"), "windowed", T.Get("gfx_mode_win")));
            cbFrameRate = ComboRow(p, ref y, Theme.GlyphSpeed, T.Get("gfx_fps"), Options("30", "30 fps", "60", "60 fps",
                "90", "90 fps", "120", "120 fps", "144", "144 fps", "165", "165 fps", "240", "240 fps"),
                T.Get("gfx_fps_desc"));
            slFov = Slider(p, ref y, Theme.GlyphResize, T.Get("enh_fov"), 50, 160, out lblFov,
                T.Get("enh_fov_desc"));
            slFov.ValueChanged += (o, e) =>
            {
                fovScale = slFov.Value / 100m;
                UpdateFovLabel();
            };
            Optional(p, ref y, (ref int at) =>
            {
                chkVSync = Toggle(p, ref at, Theme.GlyphSync, T.Get("gfx_vsync"), T.Get("display_vsync_desc"));
            });
            return p;
        }

        Control BuildGraphicsPage()
        {
            int y;
            var p = NewPage(T.Get("nav_gfx"), out y);
            SubHead(p, ref y, T.Get("gfx_quality"), null);
            cbMsaa = ComboRow(p, ref y, "", T.Get("gfx_aa"), Options("0", T.Get("gfx_off"), "2", "2x MSAA", "4", "4x MSAA", "8", "8x MSAA"),
                T.Get("gfx_msaa_desc"));
            cbAniso = ComboRow(p, ref y, Theme.GlyphFilter, T.Get("gfx_af"), Options("0", T.Get("gfx_af_off"), "4", T.Get("gfx_af_x", 4), "8", T.Get("gfx_af_x", 8), "16", T.Get("gfx_af_x", 16)));
            SubHead(p, ref y, T.Get("gfx_effects"), null);
            cbLighting = ComboRow(p, ref y, Theme.GlyphBright, T.Get("enh_lighting"),
                Options("PC", "PC", "Xbox", "Xbox"), T.Get("enh_lighting_desc"));
            cbCharacterLighting = ComboRow(p, ref y, Theme.GlyphPerson, T.Get("enh_characters"),
                Options("Follow", T.Get("enh_characters_follow"), "PC", "PC", "Xbox", "Xbox"), T.Get("enh_characters_desc"));
            cbCharacterSpecular = ComboRow(p, ref y, Theme.GlyphShine, T.Get("enh_specular"),
                Options("0", "0%", "25", "25%", "50", "50%", "75", "75%", "100", "100%"), T.Get("enh_specular_desc"));
            cbLighting.SelectedIndexChanged += (o, e) => UpdateSpecularAvailability();
            cbCharacterLighting.SelectedIndexChanged += (o, e) => UpdateSpecularAvailability();
            chkLampGlow = Toggle(p, ref y, Theme.GlyphLamp, T.Get("enh_glow"), T.Get("enh_glow_desc"));
            cbBrightness = ComboRow(p, ref y, Theme.GlyphDisplay, T.Get("enh_brightness"),
                Options("PC", "PC", "Xbox", "Xbox"), T.Get("enh_brightness_desc"));
            shaderProfile = ComboRow(p, ref y, Theme.GlyphSliders, T.Get("gfx_shader_profile"),
                Options("", T.Get("gfx_shader_none")), T.Get("gfx_shader_desc"));
            shaderProfile.SelectedIndexChanged += (o, e) => SelectShaderProfile();
            chkGrain = Toggle(p, ref y, Theme.GlyphFilm, T.Get("gfx_grain"));
            chkPillarboxVideos = Toggle(p, ref y, Theme.GlyphFilm, T.Get("gfx_videos"), T.Get("gfx_videos_desc"));
            return p;
        }

        void UpdateSpecularAvailability()
        {
            var characters = cbCharacterLighting.SelectedItem as Choice;
            var preset = cbLighting.SelectedItem as Choice;
            cbCharacterSpecular.Enabled = characters != null &&
                (characters.Value == "Xbox" || (characters.Value == "Follow" && preset != null && preset.Value == "Xbox"));
        }

        void UpdateResolutionUi()
        {
            DisplayMode m;
            bool ok = PatchSettings.TryParseCustom(tbResolution.Text, out m);
            bool custom = chkCustomRes.Checked;
            tbResolution.Visible = custom;
            cbResolution.Enabled = !custom;
            lblResolution.Text = !custom ? T.Get("gfx_res_custom_off") : ok ? T.Get("gfx_res_custom_ok", m.Width, m.Height) : T.Get("gfx_res_custom_bad");
            lblResolution.Ink = custom && !ok ? Ink.Warn : Ink.Secondary;
        }

        Control BuildCompatibilityPage()
        {
            int y;
            var p = NewPage(T.Get("nav_compatibility"), out y);
            chkLaa = Toggle(p, ref y, Theme.GlyphMemory, T.Get("ga_laa"), T.Get(check.Steam ? "ga_laa_steam" : "ga_laa_desc"));
            chkLaa.Enabled = !check.Steam;
            chkSingleCore = Toggle(p, ref y, Theme.GlyphSpeed, T.Get("enh_core"), T.Get("enh_core_desc"));
            Note(p, ref y, T.Get("enh_restart"));
            return p;
        }

        /// <summary>Shows the defaults on every page. Like any other change, they're saved by Apply or Play.</summary>
        void ResetSettings()
        {
            if (!MessageDialog.Ask(this, Text, T.Get("reset_confirm"), Severity.Warning, T.Get("reset_button")))
                return;
            LoadDefaults();
            SetStatus(T.Get("reset_done"), Ink.Good);
        }

        void LoadDefaults()
        {
            s = PatchSettings.Defaults(dir, Value(cbLanguage), ShippedIni());
            s.CzechDub = Value(cbVoiceLanguage) == "cs";
            options.Apply(GameOptions.ModernLayout());
            options.InvertMouse = false;
            options.WriteAll();
            tbResolution.Text = "";
            LoadValues();
            chkReShade.Checked = false;
        }

        static string[] ShippedIni()
        {
            using (var stream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("CoCHD.ini"))
            using (var reader = new StreamReader(stream, System.Text.Encoding.Default))
                return reader.ReadToEnd().Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
        }

        Control BuildAudioPage()
        {
            int y;
            var p = NewPage(T.Get("nav_audio"), out y);
            var spk = Speakers.Config();
            var open = Theme.Button(T.Get("au_open"), false, Theme.GlyphOpen).Fit(140);
            open.Click += (o, e) => { try { Process.Start(WindowsFiles.System("control.exe"), "mmsys.cpl"); } catch (Exception) { } };
            Optional(p, ref y, (ref int at) =>
            {
                Card(p, ref at, Theme.GlyphSpeaker, T.Get("au_windows"), T.Get("au_windows_desc", spk == null ? T.Get("spk_unknown") : T.Get(spk)), open);
            });
            cbSpeakerOutput = ComboRow(p, ref y, Theme.GlyphSpeaker, T.Get("au_output"),
                Options("default", T.Get("au_output_default"), "headphones", T.Get("au_headphones"),
                        "surround", T.Get("spk_51")), T.Get("au_output_desc"));
            Note(p, ref y, T.Get("au_surround_note"));
            return p;
        }

        Control BuildMousePage()
        {
            int y;
            var p = NewPage(T.Get("nav_mouse"), out y);
            chkModernMouse = Toggle(p, ref y, Theme.GlyphMouse, T.Get("mo_modern"), T.Get("mo_modern_desc"));
            chkModernMouse.CheckedChanged += (o, e) => UpdateMouseUi();
            slSens = Slider(p, ref y, Theme.GlyphSpeed, T.Get("mo_sens"), 1, 100, out lblSens);
            slSens.ValueChanged += (o, e) => UpdateMouseUi();
            chkInvert = Toggle(p, ref y, Theme.GlyphSwap, T.Get("mo_invert"));
            chkInvert.Enabled = options.Loaded;
            Optional(p, ref y, (ref int at) =>
            {
                cbCursor = ComboRow(p, ref at, Theme.GlyphMouse, T.Get("enh_cursor"),
                    Options("0", T.Get("enh_auto"), "1", "100%", "2", "200%", "3", "300%", "4", "400%"),
                    T.Get("enh_cursor_desc"));
            });

            SubHead(p, ref y, T.Get("keys_title"), options.Loaded ? T.Get("keys_hint") : T.Get("keys_nofile"), options.Loaded ? Ink.Secondary : Ink.Warn);
            grid = Table(4, Half, true);
            GridCard(p, ref y, grid, grid.Height + 12);
            grid.Enabled = options.Loaded;
            grid.EnabledChanged += (o, e) => StyleGrid(grid, true);
            StyleGrid(grid, true);
            grid.CellDoubleClick += (o, e) => EditKey(ActionAt(e.RowIndex, e.ColumnIndex));
            grid.KeyDown += (o, e) =>
            {
                if (e.KeyCode == Keys.Enter && grid.CurrentCell != null) { EditKey(ActionAt(grid.CurrentCell.RowIndex, grid.CurrentCell.ColumnIndex)); e.Handled = true; }
            };

            var edit = Theme.Button(T.Get("keys_edit"), false, Theme.GlyphEdit).Fit(120);
            edit.Location = new Point(0, y);
            edit.Click += (o, e) => { if (grid.CurrentCell != null) EditKey(ActionAt(grid.CurrentCell.RowIndex, grid.CurrentCell.ColumnIndex)); };
            var original = Theme.Button(T.Get("keys_original")).Fit(120);
            original.Location = new Point(PageW - original.Width, y);
            original.Click += (o, e) => { options.Apply(GameOptions.OriginalLayout()); FillKeys(); };
            var modern = Theme.Button(T.Get("keys_modern")).Fit(120);
            modern.Location = new Point(original.Left - 8 - modern.Width, y);
            modern.Click += (o, e) => { options.Apply(GameOptions.ModernLayout()); FillKeys(); };
            PinRight(original);
            PinRight(modern);
            foreach (var b in new[] { edit, modern, original })
                b.Enabled = options.Loaded;
            p.Controls.AddRange(new Control[] { edit, modern, original });
            return p;
        }

        Control BuildPadPage()
        {
            int y;
            var p = NewPage(T.Get("nav_pad"), out y);
            chkPad = new ToggleSwitch();
            Card(p, ref y, Theme.GlyphGamepad, T.Get("pad_enable"), T.Get("pad_off"), chkPad, out lblPadStatus);
            chkPad.CheckedChanged += (o, e) => UpdatePadUi();

            slPadLook = Slider(p, ref y, Theme.GlyphSpeed, T.Get("pad_look"), 60, 400, out lblPadLook);
            slPadLook.ValueChanged += (o, e) => UpdatePadUi();
            chkPadInvert = Toggle(p, ref y, Theme.GlyphSwap, T.Get("pad_invert"));
            chkRumble = Toggle(p, ref y, Theme.GlyphGamepad, T.Get("pad_rumble"), T.Get("pad_rumble_desc"));
            Optional(p, ref y, (ref int at) =>
            {
                chkAnalogLean = Toggle(p, ref at, Theme.GlyphGamepad, T.Get("pad_lean"), T.Get("pad_lean_desc"));
            });

            SubHead(p, ref y, T.Get("pad_layout"), T.Get("pad_layout_hint"));
            Func<string, string> act = id => GameOptions.Action(id).Name;
            var rows = new[]
            {
                // pad_buttons in src/asi/cochd.c
                new[] { T.Get("pad_lstick"), T.Get("pad_move"), "LB / L1", act("heal") },
                new[] { T.Get("pad_rstick"), T.Get("pad_lookaround"), "RB / R1", T.Get("pad_nextweapon") },
                new[] { "RT / R2", act("fire"), T.Get("pad_r3"), act("sneak") },
                new[] { "LT / L2", act("aim"), T.Get("pad_view"), act("inv") },
                new[] { T.Get("pad_a"), act("action"), "Menu / Options", T.Get("pad_menu") },
                new[] { T.Get("pad_b"), act("crouch"), T.Get("pad_dup"), act("skip") },
                new[] { T.Get("pad_x"), act("reload"), T.Get("pad_ddown"), act("weapon") },
                new[] { T.Get("pad_y"), act("jump"), T.Get("pad_dleft"), act("leanl") },
                new[] { "", "", T.Get("pad_dright"), act("leanr") },
            };
            var layout = Table(4, rows.Length, false, 24, 26);
            foreach (var r in rows)
                layout.Rows.Add(r[0], r[1], r[2], r[3]);
            layout.TabStop = false;
            layout.Enabled = false;
            GridCard(p, ref y, layout, layout.Height + 12);
            Note(p, ref y, T.Get("pad_menus"));
            return p;
        }

        Control BuildCheatsPage()
        {
            int y;
            var p = NewPage(T.Get("nav_cheats"), out y);
            Note(p, ref y, T.Get("cheat_restart"));
            string[] headings = { "cheat_Play", "cheat_Unlocks", "cheat_Developer" };
            for (int i = 0; i < PatchSettings.CheatGroups.Length; i++)
            {
                SubHead(p, ref y, T.Get(headings[i]), null);
                foreach (string key in PatchSettings.CheatGroups[i])
                    cheatChecks.Add(key, Toggle(p, ref y, Theme.GlyphSettings, T.Get("cheat_" + key),
                                               T.Get("cheat_" + key + "_desc")));
            }
            return p;
        }

        void BuildVoiceLanguage(Panel p, ref int y)
        {
            cbVoiceLanguage = ComboRow(p, ref y, Theme.GlyphLanguage, T.Get("dub_voice"),
                Options("original", T.Get("dub_original")), T.Get("dub_note"));
            EnableCzechDubOption();
            if (CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "cs" && !CzechDub.Available(dir))
                Card(p, ref y, Theme.GlyphLanguage, "Český dabing pro hru", "Stáhněte si balíček od týmu Vodníčkové a vyberte stažený ZIP nebo rozbalenou složku.", null);
            var download = Theme.Button(T.Get("dub_download"), false, Theme.GlyphLanguage);
            var zip = Theme.Button(T.Get("dub_zip"), false, Theme.GlyphFolder);
            var folder = Theme.Button(T.Get("dub_folder"), false, Theme.GlyphFolder);
            download.Click += (o, e) => OpenUrl(CzechDub.Download);
            zip.Click += (o, e) =>
            {
                using (var dialog = new OpenFileDialog { Filter = "ZIP (*.zip)|*.zip", Title = T.Get("dub_zip") })
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                        ImportCzechDub(dialog.FileName);
            };
            folder.Click += (o, e) =>
            {
                string selected = FolderPicker.Select(this, T.Get("dub_folder"));
                if (selected != null)
                    ImportCzechDub(selected);
            };
            ButtonRow(p, y, download, zip, folder);
            y += 45;
        }

        void EnableCzechDubOption()
        {
            if (CzechDub.Available(dir) && cbVoiceLanguage.Items.Count == 1)
                cbVoiceLanguage.Items.Add(new Choice("cs", "Čeština (dabing)"));
        }

        void ImportCzechDub(string source)
        {
            bool found = false;
            if (!RunJob(T.Get("dub_working"), job => found = CzechDub.Import(dir, source, job)))
                return;
            if (!found)
            {
                MessageDialog.Show(this, Text, T.Get("dub_invalid"), Severity.Warning);
                return;
            }
            EnableCzechDubOption();
            Select(cbVoiceLanguage, "cs");
            SetStatus(T.Get("dub_ready"), Ink.Good);
        }

        Control BuildGamePage()
        {
            int y;
            var p = NewPage(T.Get("nav_game"), out y);
            SubHead(p, ref y, T.Get("ga_startup_group"), null);
            cbLanguage = ComboRow(p, ref y, Theme.GlyphLanguage, T.Get("ga_lang"), Options("English", "English", "Deutsch", "Deutsch", "Francais", "Français"));
            BuildVoiceLanguage(p, ref y);
            BuildIntroCards(p, ref y);
            Optional(p, ref y, (ref int at) =>
            {
                chkLegalSkip = Toggle(p, ref at, Theme.GlyphSkip, T.Get("ga_legal_skip"), T.Get("ga_legal_skip_desc"));
            });
            SubHead(p, ref y, T.Get("ga_gameplay_group"), null);
            cbBodyFade = ComboRow(p, ref y, Theme.GlyphClock, T.Get("ga_body_fade"), Options(
                "-1", T.Get("ga_body_original"), "60", T.Get("ga_body_one"), "300", T.Get("ga_body_five"),
                "900", T.Get("ga_body_fifteen"), "0", T.Get("ga_body_never")), T.Get("ga_body_fade_desc"));
            cbLoading = ComboRow(p, ref y, Theme.GlyphClock, T.Get("ga_loading"), Options(
                "0", T.Get("ga_body_original"), "5", T.Get("ga_loading_seconds", 5), "10", T.Get("ga_loading_seconds", 10),
                "20", T.Get("ga_loading_seconds", 20), "-1", T.Get("ga_loading_button")), T.Get("ga_loading_desc"));
            Optional(p, ref y, (ref int at) =>
            {
                SubHead(p, ref at, T.Get("ga_saves_group"), null);
                chkSaveTime = Toggle(p, ref at, Theme.GlyphClock, T.Get("ga_savetime"), T.Get("ga_savetime_note"));
                var savesDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"Bethesda\Call of Cthulhu");
                var saves = Theme.Button(T.Get("ga_saves_open"), false, Theme.GlyphFolder).Fit(120);
                saves.Click += (o, e) =>
                {
                    if (Directory.Exists(savesDir))
                        WindowsFiles.OpenFolder(savesDir);
                };
                Card(p, ref at, "", T.Get("ga_saves"), Game.DemoDir != null ? @"C:\Users\Player\Documents\Bethesda\Call of Cthulhu" : savesDir, saves);
            });
            return p;
        }

        /// <summary>Intro videos: a preset (play all, skip recommended, skip all) or a custom pick. The check boxes always
        /// show what will be skipped; they can be changed with Custom.</summary>
        void BuildIntroCards(Panel p, ref int y)
        {
            cbIntro = Options("none", T.Get("ga_intro_none"), "recommended", T.Get("ga_intro_rec"),
                              "all", T.Get("ga_intro_all"), "custom", T.Get("ga_intro_custom"));
            Card(p, ref y, Theme.GlyphSkip, T.Get("ga_intro"), T.Get("ga_intro_desc_recommended"), cbIntro, out lblIntro);

            const int Top = 44, Row = 34, Col = 300;
            int rows = (PatchSettings.Intros.Length + 1) / 2;
            var list = Stretch(new Surface { IsCard = true, Bounds = new Rectangle(0, y, PageW, Top + rows * Row + 10) });
            var head = Theme.Label(T.Get("ga_intro_list"), Theme.Caption, Ink.Secondary);
            head.Location = new Point(56, 14);
            list.Controls.Add(head);
            for (int i = 0; i < PatchSettings.Intros.Length; i++)
            {
                var id = PatchSettings.Intros[i];
                var c = Theme.Check(T.Get("intro_" + id));
                c.Location = new Point(56 + (i / rows) * Col, Top + (i % rows) * Row);
                list.Controls.Add(c);
                introChecks[id] = c;
            }
            Optional(p, ref y, (ref int at) =>
            {
                p.Controls.Add(list);
                at += list.Height + CardGap;
            }, () => Value(cbIntro) == "custom");

            cbIntro.SelectedIndexChanged += (o, e) =>
            {
                if (introFilling)
                    return;
                var preset = IntroPreset(Value(cbIntro));
                if (preset != null)
                    ShowIntros(preset);
                UpdateIntroUi();
            };
        }

        static IEnumerable<string> IntroPreset(string mode)
        {
            switch (mode)
            {
                case "none": return new string[0];
                case "recommended": return PatchSettings.RecommendedSkips;
                case "all": return PatchSettings.Intros;
                default: return null;      // custom: the check boxes decide
            }
        }

        static string IntroMode(ICollection<string> skipped)
        {
            var set = new HashSet<string>(skipped);
            if (set.Count == 0) return "none";
            if (set.SetEquals(PatchSettings.RecommendedSkips)) return "recommended";
            if (set.SetEquals(PatchSettings.Intros)) return "all";
            return "custom";
        }

        void ShowIntros(IEnumerable<string> skipped)
        {
            var set = new HashSet<string>(skipped);
            foreach (var kv in introChecks)
                kv.Value.Checked = set.Contains(kv.Key);
        }

        void UpdateIntroUi()
        {
            var mode = Value(cbIntro);
            foreach (var c in introChecks.Values)
                c.Enabled = mode == "custom";
            lblIntro.Text = T.Get("ga_intro_desc_" + mode);
            ArrangeExtras((Panel)introChecks.Values.First().Parent.Parent);     // the list is shown with Custom
        }

        /// <summary>The launcher's own settings, and what applies to all of it.</summary>
        Control BuildSettingsPage()
        {
            int y;
            var p = NewPage(T.Get("nav_settings"), out y);

            // language: the window is rebuilt in the new language (settings are saved first)
            var langs = new List<string> { "auto", T.Get("lang_auto") };
            langs.AddRange(T.Languages.Cast<string>());
            var cbLang = Options(langs.ToArray());
            ComboRow(p, ref y, Theme.GlyphLanguage, T.Get("info_lang"), cbLang);
            Select(cbLang, T.Language);
            cbLang.SelectedIndexChanged += (o, e) =>
            {
                var lang = Value(cbLang);
                if (lang == T.Language)
                    return;
                if (!Game.IsRunning() && !SaveAll())
                {
                    Select(cbLang, T.Language);
                    return;
                }
                try { T.SaveLanguage(dir, lang); } catch (Exception) { }
                Application.Restart();
            };

            // updates: optional, saved at once (not with the game settings)
            var checkNow = Theme.Button(T.Get("info_check_now"), false, Theme.GlyphSync).Fit(120);
            checkNow.Click += (o, e) => UpdateCheck.Now(this, dir);
            var chkUpdates = new ToggleSwitch { AccessibleName = T.Get("info_updates") };
            Card(p, ref y, Theme.GlyphRefresh, T.Get("info_updates"), T.Get("info_updates_install_desc"), Side(checkNow, chkUpdates));
            chkUpdates.Checked = UpdateCheck.Enabled(dir);
            chkUpdates.CheckedChanged += (o, e) => UpdateCheck.SetEnabled(dir, chkUpdates.Checked);

            Optional(p, ref y, (ref int at) =>
            {
                SubHead(p, ref at, T.Get("diag_title"), null);
                chkCrashReport = Toggle(p, ref at, Theme.GlyphDocument, T.Get("diag_report"), T.Get("diag_report_desc"));
                chkCrashDump = Toggle(p, ref at, Theme.GlyphMemory, T.Get("diag_dump"), T.Get("diag_dump_desc"));
            });
            chkCrashReport.CheckedChanged += (o, e) => chkCrashDump.Enabled = chkCrashReport.Checked;

            SubHead(p, ref y, T.Get("set_reset"), null);
            var reset = Theme.Button(T.Get("reset_button"), false, Theme.GlyphRefresh).Fit(120);
            reset.Click += (o, e) => ResetSettings();
            Card(p, ref y, Theme.GlyphRefresh, T.Get("reset_all"), T.Get("reset_desc"), reset);
            var remove = Theme.Button(T.Get("info_uninstall"), false, Theme.GlyphDelete).Fit(120);
            remove.Click += (o, e) =>
            {
                // The uninstaller removes this executable after the launcher closes.
                var u = Path.Combine(dir, Game.PatchDir, Game.SetupFileName);
                if (!File.Exists(u))
                    return;
                Process.Start(new ProcessStartInfo(u, "/uninstall") { WorkingDirectory = dir });
                leaving = true;
                Close();
            };
            Card(p, ref y, Theme.GlyphDelete, T.Get("set_uninstall"), T.Get("set_uninstall_desc"), remove);
            return p;
        }

        Control BuildInfoPage()
        {
            int y;
            var p = NewPage(T.Get("nav_info"), out y);

            var readme = Theme.Button(T.Get("info_readme"), false, Theme.GlyphDocument).Fit(120);
            readme.Click += (o, e) =>
            {
                var r = Path.Combine(dir, Game.PatchDir, "README.txt");
                if (!File.Exists(r)) r = Path.Combine(dir, Game.LegacyPatchDir, "README.txt");
                if (File.Exists(r)) Process.Start(WindowsFiles.System("notepad.exe"), "\"" + r + "\"");
            };
            AppCard(p, ref y, "launcher.png", Product.Name, T.Get("info_version", Version.Text), Product.Repo, readme);
            AppCard(p, ref y, "mod-studio.png", "DCoTE Mod Studio", T.Get("info_studio_desc"), Product.ModStudio);

            var manual = Theme.Button(T.Get("info_manual"), false, Theme.GlyphBook).Fit(120);
            manual.Click += (o, e) => OpenManual();
            var folder = Theme.Button(T.Get("info_open"), false, Theme.GlyphFolder).Fit(120);
            folder.Click += (o, e) => WindowsFiles.OpenFolder(dir);
            string state = !check.Ok ? T.Get("info_problems") + " " + string.Join(" | ", check.Problems)
                         : check.Tested ? T.Get("info_tested") : T.Get("info_untested");
            InkLabel gameDesc;
            Card(p, ref y, Theme.GlyphGamepad, T.Get("info_gamecard"),
                 Game.Display(dir) + "\n" + state, Side(manual, folder), out gameDesc);
            if (!check.Ok)
                gameDesc.Ink = Ink.Warn;

            SubHead(p, ref y, T.Get("info_credits"), null);
            CreditsCard(p, ref y, "Corey Willis", T.Get("info_by_maintainer"), "BockwurstWilly", T.Get("info_by_original"),
                "cerwym", "CoCFix", "ThirteenAG", "Ultimate ASI Loader", "sucklead", T.Get("info_by_tools"), "PCGamingWiki", T.Get("info_by_wiki"));
            Note(p, ref y, T.Get("info_license"));
            return p;
        }

        /// <summary>One of the project's apps: logo, name and a link to its page.</summary>
        void AppCard(Panel p, ref int y, string logo, string name, string text, string url, Control extra = null)
        {
            var page = Theme.Button(T.Get("info_site"), false, Theme.GlyphOpen).Fit(120);
            page.AccessibleName = page.Text + ": " + name;
            page.Click += (o, e) => OpenUrl(url);
            using (var stream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(logo))
                Card(p, ref y, "", name, text, extra == null ? (Control)page : Side(extra, page)).Picture = new Bitmap(stream);
        }

        /// <summary>Who made what, in columns: pairs of a name and their part.</summary>
        void CreditsCard(Panel p, ref int y, params string[] pairs)
        {
            const int Top = 14, Row = 44, Columns = 3;
            int col = (PageW - 32) / Columns, rows = (pairs.Length / 2 + Columns - 1) / Columns;
            var card = Stretch(new Surface { IsCard = true, Bounds = new Rectangle(0, y, PageW, 2 * Top + rows * Row - 4) });
            for (int i = 0; i < pairs.Length / 2; i++)
            {
                var name = Theme.Label(pairs[2 * i], Theme.BodyStrong);
                name.Location = new Point(16 + i % Columns * col, Top + i / Columns * Row);
                var part = Theme.Label(pairs[2 * i + 1], Theme.Caption, Ink.Secondary);
                part.Location = new Point(name.Left, name.Top + Theme.Unscaled(name.PreferredHeight));
                card.Controls.Add(name);
                card.Controls.Add(part);
            }
            p.Controls.Add(card);
            y += card.Height + 10;
        }

        /// <summary>Opens the player's own copy of the game manual (a PDF that GOG gives owners as a separate
        /// download; the launcher does not ship it). Looks where it was found last time, in the game folder and in
        /// Downloads, and otherwise asks for the file once.</summary>
        void OpenManual()
        {
            string ini = Path.Combine(dir, PatchSettings.CocHdIni);
            string found = null;
            try { found = IniDoc.Load(ini).Get("Launcher", "Manual", ""); } catch (Exception) { }
            if (string.IsNullOrEmpty(found) || !found.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) || !File.Exists(found))
            {
                found = null;
                var places = new List<string> { dir, Path.Combine(dir, Game.PatchDir), Path.Combine(dir, Game.LegacyPatchDir) };
                string downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                places.Add(downloads);
                foreach (var place in places.Where(Directory.Exists))
                {
                    try
                    {
                        found = Directory.GetFiles(place, "*.pdf").FirstOrDefault(f =>
                        {
                            string n = Path.GetFileName(f).ToLowerInvariant();
                            return n.Contains("manual") && (place != downloads || n.Contains("cthulhu"));
                        });
                    }
                    catch (Exception) { }
                    if (found != null)
                        break;
                }
            }
            if (found == null)
            {
                using (var fd = new OpenFileDialog { Title = T.Get("manual_pick"), Filter = "PDF (*.pdf)|*.pdf" })
                {
                    if (fd.ShowDialog(this) != DialogResult.OK)
                        return;
                    found = fd.FileName;
                }
            }
            try
            {
                var doc = IniDoc.Load(ini);
                doc.Set("Launcher", "Manual", found);
                doc.Save();
            }
            catch (Exception) { }
            try { Process.Start(new ProcessStartInfo(found) { UseShellExecute = true }); }
            catch (Exception ex) { MessageDialog.Show(this, T.Get("info_manual"), ex.Message, Severity.Error); }
        }

        // ---- values --------------------------------------------------------------------------------

        void LoadValues()
        {
            // an explicit resolution that is not in the list goes into the custom field
            bool listed = false;
            foreach (Choice c in cbResolution.Items)
                listed |= string.Equals(c.Value, s.Resolution, StringComparison.OrdinalIgnoreCase);
            DisplayMode res;
            if (!listed && PatchSettings.TryParseCustom(s.Resolution, out res))
            {
                tbResolution.Text = res.Width + "x" + res.Height;
                chkCustomRes.Checked = true;
                Select(cbResolution, "auto");
            }
            else
            {
                chkCustomRes.Checked = false;
                Select(cbResolution, s.Resolution);
            }
            UpdateResolutionUi();
            Select(cbMode, s.Mode);
            Select(cbMsaa, s.Msaa.ToString(Inv));
            Select(cbAniso, s.Anisotropy <= 1 ? "0" : s.Anisotropy.ToString(Inv));
            chkVSync.Checked = s.VSync;
            var rate = s.FrameRate.ToString(Inv);
            if (!cbFrameRate.Items.Cast<Choice>().Any(c => c.Value == rate))
                cbFrameRate.Items.Add(new Choice(rate, rate + " fps"));     // set by hand in the ini
            Select(cbFrameRate, rate);
            chkGrain.Checked = s.FilmGrain;
            chkLampGlow.Checked = s.LampGlow;
            Select(cbLighting, s.XboxLighting ? "Xbox" : "PC");
            Select(cbCharacterLighting, s.CharacterLighting);
            Select(cbCharacterSpecular, s.CharacterSpecular.ToString(Inv));
            Select(cbBrightness, s.XboxBrightness ? "Xbox" : "PC");
            decimal savedFov;
            if (!decimal.TryParse(s.FovScale, NumberStyles.Float, Inv, out savedFov) ||
                savedFov < slFov.Minimum / 100m || savedFov > slFov.Maximum / 100m)
                savedFov = 1.00m;
            slFov.Value = (int)Math.Round(savedFov * 100m, MidpointRounding.AwayFromZero);
            // Keep hand-edited fractional percentages until the user moves the slider.
            fovScale = savedFov;
            UpdateFovLabel();
            SelectEnhancementScale(cbCursor, s.CursorScale, "0.########", "0");
            chkPillarboxVideos.Checked = s.PillarboxVideos;
            chkSingleCore.Checked = s.SingleCore;
            chkCrashReport.Checked = s.CrashReport;
            chkCrashDump.Checked = s.CrashDump;
            chkCrashDump.Enabled = chkCrashReport.Checked;

            chkSubtitles.Checked = s.Subtitles;
            LoadAccessibility();
            Select(cbSpeakerOutput, s.Headphones ? "headphones" : s.Surround ? "surround" : "default");

            chkModernMouse.Checked = s.ModernMouse;
            slSens.Value = (int)Math.Round(s.Sens * 10);
            chkInvert.Checked = options.InvertMouse;
            FillKeys();

            chkPad.Checked = s.Pad;
            slPadLook.Value = (int)Math.Round(s.PadLook);
            chkPadInvert.Checked = s.PadInvert;
            chkRumble.Checked = s.Rumble;
            chkAnalogLean.Checked = s.AnalogLean;

            Select(cbLanguage, s.Language);
            Select(cbVoiceLanguage, s.CzechDub && CzechDub.Available(dir) ? "cs" : "original");
            introFilling = true;
            Select(cbIntro, IntroMode(s.SkippedIntros));
            ShowIntros(s.SkippedIntros);
            introFilling = false;
            UpdateIntroUi();
            chkSaveTime.Checked = s.SaveTime24h;
            chkLegalSkip.Checked = s.AllowLegalSkip;
            Select(cbBodyFade, s.BodyFadeSeconds.ToString(Inv));
            Select(cbLoading, s.LoadingScreenTime.ToString(Inv));
            foreach (var check in cheatChecks)
                check.Value.Checked = s.EnabledCheats.Contains(check.Key);
            chkLaa.Checked = s.LargeAddressAware;
            ShowReShade();
            UpdateMouseUi();
            UpdatePadUi();
        }

        void UpdateFovLabel()
        {
            lblFov.Text = (fovScale * 100m).ToString("0.##") + "%";
        }

        void TakeValues()
        {
            s.Resolution = Value(cbResolution);
            if (chkCustomRes.Checked)
            {
                DisplayMode res;
                // SaveAll refuses an unreadable size
                s.Resolution = PatchSettings.TryParseCustom(tbResolution.Text, out res) ? res.Width + "x" + res.Height : "auto";
            }
            s.Mode = Value(cbMode);
            s.Msaa = int.Parse(Value(cbMsaa), Inv);
            s.Anisotropy = int.Parse(Value(cbAniso), Inv);
            s.VSync = chkVSync.Checked;
            s.FrameRate = int.Parse(Value(cbFrameRate), Inv);
            s.FilmGrain = chkGrain.Checked;
            s.LampGlow = chkLampGlow.Checked;
            s.XboxLighting = Value(cbLighting) == "Xbox";
            s.CharacterLighting = Value(cbCharacterLighting);
            s.CharacterSpecular = int.Parse(Value(cbCharacterSpecular), Inv);
            s.XboxBrightness = Value(cbBrightness) == "Xbox";
            s.FovScale = fovScale.ToString("0.00######", Inv);
            s.CursorScale = Value(cbCursor);
            s.PillarboxVideos = chkPillarboxVideos.Checked;
            s.SingleCore = chkSingleCore.Checked;
            s.CrashReport = chkCrashReport.Checked;
            s.CrashDump = chkCrashDump.Checked;

            s.Subtitles = chkSubtitles.Checked;
            options.Subtitles = s.Subtitles;
            TakeAccessibility();
            s.Headphones = Value(cbSpeakerOutput) == "headphones";
            s.Surround = Value(cbSpeakerOutput) == "surround";

            s.ModernMouse = chkModernMouse.Checked;
            s.Sens = slSens.Value / 10.0;
            options.InvertMouse = chkInvert.Checked;

            s.Pad = chkPad.Checked;
            s.PadLook = slPadLook.Value;
            s.PadInvert = chkPadInvert.Checked;
            s.Rumble = chkRumble.Checked;
            s.AnalogLean = chkAnalogLean.Checked;

            s.Language = Value(cbLanguage);
            s.CzechDub = Value(cbVoiceLanguage) == "cs" && CzechDub.Available(dir);
            s.SkippedIntros = new HashSet<string>(introChecks.Where(kv => kv.Value.Checked).Select(kv => kv.Key));
            s.SaveTime24h = chkSaveTime.Checked;
            s.AllowLegalSkip = chkLegalSkip.Checked;
            s.BodyFadeSeconds = int.Parse(Value(cbBodyFade), Inv);
            s.LoadingScreenTime = int.Parse(Value(cbLoading), Inv);
            s.EnabledCheats.Clear();
            foreach (var check in cheatChecks)
                if (check.Value.Checked)
                    s.EnabledCheats.Add(check.Key);
            s.LargeAddressAware = chkLaa.Checked;
        }

        void UpdateMouseUi()
        {
            slSens.Enabled = chkModernMouse.Checked;
            lblSens.Text = chkModernMouse.Checked ? (slSens.Value / 10.0).ToString("0.0", Inv) : T.Get("mo_sens_game");
        }

        void UpdatePadUi()
        {
            slPadLook.Enabled = chkPadInvert.Enabled = chkRumble.Enabled = chkAnalogLean.Enabled = chkPad.Checked;
            lblPadLook.Text = slPadLook.Value + " °/s";
        }

        void UpdatePadStatus(PadKind kind)
        {
            bool on = kind != PadKind.None;
            var text = kind == PadKind.PlayStation ? T.Get("pad_on_ps") : on ? T.Get("pad_on") : T.Get("pad_off");
            if (lblPadStatus.Text != text)
                lblPadStatus.Text = text;
            var ink = on ? Ink.Good : Ink.Secondary;
            if (lblPadStatus.Ink != ink)
                lblPadStatus.Ink = ink;
        }

        int Half { get { return (GameOptions.Actions.Length + 1) / 2; } }

        int ActionAt(int row, int col)
        {
            if (row < 0 || col < 0)
                return -1;
            int i = row + (col >= 2 ? Half : 0);
            return i < GameOptions.Actions.Length ? i : -1;
        }

        static string KeyText(GameAction a, GameOptions o)
        {
            var k = o.Get(a);
            if (!k.HasValue)
                return "–";
            // Windows names some keys in capitals ("UMSCHALT"): write them like the others
            var s = k.Value.ToString();
            return s.Length > 1 && s == s.ToUpperInvariant() && s.Any(char.IsLetter) ? s.Substring(0, 1) + s.Substring(1).ToLowerInvariant() : s;
        }

        void FillKeys()
        {
            var keep = grid.CurrentCell != null ? new Point(grid.CurrentCell.ColumnIndex, grid.CurrentCell.RowIndex) : Point.Empty;
            grid.Rows.Clear();
            var all = GameOptions.Actions;
            for (int r = 0; r < Half; r++)
            {
                var b = r + Half < all.Length ? all[r + Half] : null;
                grid.Rows.Add(all[r].Name, KeyText(all[r], options), b != null ? b.Name : "", b != null ? KeyText(b, options) : "");
            }
            if (grid.Rows.Count > 0)
                grid.CurrentCell = grid.Rows[Math.Min(keep.Y, grid.Rows.Count - 1)].Cells[keep.X];
        }

        void EditKey(int index)
        {
            if (index < 0 || !options.Loaded)
                return;
            var a = GameOptions.Actions[index];
            using (var dlg = new KeyBindDialog(a))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK && dlg.Result.HasValue)
                {
                    options.Assign(a, dlg.Result.Value);
                    FillKeys();
                }
            }
        }

        // ---- controller ----------------------------------------------------------------------------

        // The launcher with a controller: d-pad / left stick up-down moves through the page (and the buttons at
        // the bottom), left-right changes a list, slider or switch, A presses / switches, LB / RB change pages,
        // Y applies, Start plays.
        int repeatDir;
        DateTime repeatAt;

        void PollPad()
        {
            if (snapshot || !Visible)
                return;
            var p = pads.Poll();
            var k = pads.Kind;
            ShowPadHints(k);
            UpdatePadStatus(k);
            var last = lastPad;
            lastPad = p;
            if (!ContainsFocus || Form.ActiveForm != this || k == PadKind.None)
                return;

            Func<ushort, bool> pressed = b => p.Has(b) && !last.Has(b);
            bool any = p.Buttons != 0 || Math.Abs((int)p.LX) > 16000 || Math.Abs((int)p.LY) > 16000;
            if (any && !Theme.FocusVisible)
            {
                Theme.FocusVisible = true;
                var leaf = ActiveLeaf();
                if (leaf != null)
                    leaf.Invalidate();
            }
            if (pressed(Pads.Start)) { Play(); return; }
            if (pressed(Pads.LB)) { ShowPage(PageAfter(page, -1)); FocusFirst(); return; }
            if (pressed(Pads.RB)) { ShowPage(PageAfter(page, 1)); FocusFirst(); return; }
            if (pressed(Pads.Y)) { if (SaveAll()) SetStatus(T.Get("st_saved"), Ink.Good); return; }
            if (pressed(Pads.A)) { Activate(ActiveLeaf()); return; }

            // directions with key repeat (first after 400 ms, then every 110 ms)
            int dir = 0;
            const int dz = 16000;
            if (p.Has(Pads.DPadUp) || p.LY > dz) dir = 1;
            else if (p.Has(Pads.DPadDown) || p.LY < -dz) dir = 2;
            else if (p.Has(Pads.DPadLeft) || p.LX < -dz) dir = 3;
            else if (p.Has(Pads.DPadRight) || p.LX > dz) dir = 4;
            if (dir == 0)
            {
                repeatDir = 0;
                return;
            }
            var now = DateTime.UtcNow;
            if (dir == repeatDir && now < repeatAt)
                return;
            repeatAt = now.AddMilliseconds(dir == repeatDir ? 110 : 400);
            repeatDir = dir;
            if (dir <= 2)
                MoveFocus(dir == 2);
            else
                Adjust(ActiveLeaf(), dir == 4 ? 1 : -1);
        }

        /// <summary>The control that really holds the focus (ActiveControl stops at nested containers).</summary>
        Control ActiveLeaf()
        {
            Control c = ActiveControl;
            var container = c as ContainerControl;
            while (container != null && container.ActiveControl != null)
            {
                c = container.ActiveControl;
                container = c as ContainerControl;
            }
            return c;
        }

        /// <summary>Selectable controls of the visible page, top to bottom, then the buttons at the bottom.</summary>
        List<Control> FocusRing()
        {
            var list = new List<Control>();
            Collect(pages[page], list);
            // cards are nested panels: order by the position on screen
            list.Sort((a, b) =>
            {
                var pa = a.PointToScreen(Point.Empty);
                var pb = b.PointToScreen(Point.Empty);
                return pa.Y != pb.Y ? pa.Y.CompareTo(pb.Y) : pa.X.CompareTo(pb.X);
            });
            var buttons = new List<Control>();
            Collect(bottom, buttons);
            buttons.Sort((a, b) => a.Left.CompareTo(b.Left));
            list.AddRange(buttons);
            list.Add(chkSimple);
            return list;
        }

        static void Collect(Control parent, List<Control> list)
        {
            foreach (Control c in parent.Controls)
            {
                if (!c.Visible || !c.Enabled)
                    continue;
                if (c is FluentButton || c is CheckBox || c is FluentCombo || c is FluentSlider)
                    list.Add(c);
                else if (c.HasChildren && !(c is TextField))
                    Collect(c, list);
            }
        }

        void FocusFirst()
        {
            var ring = FocusRing();
            if (ring.Count > 0)
                FocusOn(ring[0]);
        }

        void FocusOn(Control c)
        {
            c.Focus();
            // keep it in view on a page that scrolls
            var page = pages[this.page] as ScrollableControl;
            if (page != null && page.Contains(c))
                page.ScrollControlIntoView(c.Parent is Surface && c.Parent != page ? c.Parent : c);
        }

        void MoveFocus(bool down)
        {
            var ring = FocusRing();
            if (ring.Count == 0)
                return;
            int i = ring.IndexOf(ActiveLeaf());
            if (i < 0)
                i = down ? -1 : 0;
            i = (i + (down ? 1 : -1) + ring.Count) % ring.Count;
            FocusOn(ring[i]);
        }

        void Activate(Control c)
        {
            var box = c as CheckBox;
            if (box != null) { box.Checked = !box.Checked; return; }
            var button = c as FluentButton;
            if (button != null) { button.PerformClick(); return; }
            var combo = c as FluentCombo;
            if (combo != null && combo.Items.Count > 0) { combo.SelectedIndex = (combo.SelectedIndex + 1) % combo.Items.Count; return; }
            if (c == null || !FocusRing().Contains(c))
                FocusFirst();
        }

        void Adjust(Control c, int step)
        {
            var toggle = c as CheckBox;
            if (toggle != null)
            {
                toggle.Checked = step > 0;
                return;
            }
            var combo = c as FluentCombo;
            if (combo != null)
            {
                combo.Step(step);
                return;
            }
            var slider = c as FluentSlider;
            if (slider != null)
            {
                slider.Value += step * Math.Max(1, (slider.Maximum - slider.Minimum) / 30);
                return;
            }
            // in the bottom row: left / right moves between the buttons
            if (c is FluentButton && c.Parent == bottom)
                MoveFocus(step > 0);
        }

        // ---- actions -------------------------------------------------------------------------------

        void Apply()
        {
            if (SaveAll())
                SetStatus(T.Get("st_saved"), Ink.Good);
        }

        string savedState;
        bool leaving;

        string State() { return s.State() + options.State() + ReShadeState() + (chkCustomRes.Checked ? tbResolution.Text : ""); }
        void MarkSaved() { savedState = State(); }

        /// <summary>Asks about changes that weren't applied. False: the player wants to stay.</summary>
        bool LeaveChanges()
        {
            if (leaving)
                return true;
            TakeValues();
            if (State() != savedState)
            {
                var answer = MessageDialog.AskSave(this, Text);
                if (answer == DialogResult.Cancel || answer == DialogResult.Yes && !SaveAll())
                    return false;
            }
            return leaving = true;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing && Visible && Game.DemoDir == null && !LeaveChanges())
                e.Cancel = true;
            base.OnFormClosing(e);
        }

        bool SaveAll()
        {
            if (Game.IsRunning())
            {
                MessageDialog.Show(this, Text, T.Get("err_running"), Severity.Warning);
                return false;
            }
            DisplayMode res;
            if (chkCustomRes.Checked && !PatchSettings.TryParseCustom(tbResolution.Text, out res))
            {
                ShowPage(0);
                tbResolution.Box.Focus();
                SetStatus(T.Get("gfx_res_custom_bad"), Ink.Warn);
                return false;
            }
            try
            {
                TakeValues();
                options.Save();
                // the game can have saved its own options since the launcher was opened
                s.Subtitles = options.Subtitles ?? s.Subtitles;
                s.Save();
                chkSubtitles.Checked = s.Subtitles;
                chkInvert.Checked = options.InvertMouse;
                FillKeys();
                SaveReShade();
                MarkSaved();
                return true;
            }
            catch (Exception ex)
            {
                MessageDialog.Show(this, Text, T.Get("err_save", ex.Message), Severity.Error);
                return false;
            }
        }

        void Play()
        {
            Play(null, false);
        }

        /// <param name="session">a multiplayer session for the game (MultiplayerPage.cs), or null</param>
        /// <param name="steamContinues">Steam opened this launcher after Play in another: a session it wrote stays</param>
        /// <remarks>
        /// Play, Host and Join all come here and start the game the same way (#184). The launcher then checks that the
        /// fixes run in the game, writes Engine\launcher-start.log, and stays open, minimized, until the game exits, as the
        /// macOS and Linux launchers do (#207).
        /// </remarks>
        void Play(string session, bool steamContinues, bool allowMods = true)
        {
            if (!SaveAll() || !ApplyMods(allowMods))
                return;
            var log = new System.Text.StringBuilder();
            try
            {
                if (session != null || !steamContinues)
                    WriteMultiplayerSession(session);
                bool multiplayer = session != null || (steamContinues && File.Exists(Path.Combine(dir, Game.EngineDir, "multiplayer-session.txt")));
                padTimer.Stop();
                if (check.Steam && !FromSteam)
                {
                    AskSteamToPlay();
                    return;
                }
                StartReport(log, multiplayer ? (session != null && session.Contains("role=host") ? "Host" : "Join") : "Play");
                // The game needs the foreground at startup. Let it take it, and only hide this window once the game's
                // window is in front - hiding earlier hands the focus to whatever window was before.
                NativeMethods.AllowSetForegroundWindow(-1);
                gameStarted = DateTime.Now;
                var game = StartGame();
                Hide();
                var launchTime = Stopwatch.StartNew();
                var loadedModules = new string[0];
                bool shown = WaitForWindow(game, ref loadedModules);
                var hook = shown ? CheckHook(game, ref loadedModules) : Hook.Unknown;
                AttemptReport(log, 1, game, launchTime, shown, hook, loadedModules);
                // A game whose window opened without the fixes is still at its intro: close it and start it once more.
                if (shown && Missing(hook))
                {
                    try
                    {
                        game.Kill();
                        game.WaitForExit(10000);
                    }
                    catch (InvalidOperationException) { }
                    catch (System.ComponentModel.Win32Exception) { }
                    if (multiplayer && session != null)
                        WriteMultiplayerSession(session);
                    // started again from Explorer, as a double-click does: nothing of this launcher's process (its
                    // rights, environment or DLL search) can reach the game this time (#184)
                    if (!check.Steam)
                        log.Append("\r\nStarting the game again through Explorer, as a double-click does\r\n");
                    game = check.Steam ? StartGame() : StartGameFromExplorer();
                    launchTime = Stopwatch.StartNew();
                    loadedModules = new string[0];
                    shown = WaitForWindow(game, ref loadedModules);
                    hook = shown ? CheckHook(game, ref loadedModules) : Hook.Unknown;
                    AttemptReport(log, 2, game, launchTime, shown, hook, loadedModules);
                }
                bool taken = !multiplayer || game == null || CheckSessionTaken(game, launchTime, ref loadedModules, log);
                WriteStartLog(log);
                if (!taken)
                {
                    ShowAfterGame();
                    return;
                }
                if (Missing(hook) && game != null && !game.HasExited)
                    MessageDialog.Show(null, Text, T.Get("err_nohook"), Severity.Warning);
                StayWhilePlaying(game);
            }
            catch (Exception ex)
            {
                log.Append("Error: ").Append(ex.Message).Append("\r\n");
                WriteStartLog(log);
                ShowAfterGame();
                MessageDialog.Show(this, Text, T.Get("err_start", ex.Message), Severity.Error);
            }
        }

        /// <summary>
        /// Starts the game, the same way for Play, Host and Join: through the Windows shell, as a double-click does, or
        /// directly for Steam's copy (Steam started this launcher, and the game has to be its child). The game must not
        /// start differently for multiplayer (#184).
        /// </summary>
        Process StartGame()
        {
            return Process.Start(new ProcessStartInfo(Path.Combine(dir, Game.Exe))
            {
                WorkingDirectory = Path.Combine(dir, Game.EngineDir),
                UseShellExecute = !check.Steam
            });
        }

        /// <summary>
        /// Starts the game as a double-click in Explorer does, and finds its process: a new CoCMainWin32.exe within
        /// 15 seconds, or null. Explorer, not this launcher, is then the game's parent (#184).
        /// </summary>
        Process StartGameFromExplorer()
        {
            var exe = Path.Combine(dir, Game.Exe);
            var name = Path.GetFileNameWithoutExtension(exe);
            var before = new HashSet<int>(Process.GetProcessesByName(name).Select(p => p.Id));
            using (Process.Start(new ProcessStartInfo(WindowsFiles.Explorer, "\"" + exe + "\"") { UseShellExecute = false })) { }
            var until = DateTime.Now.AddSeconds(15);
            while (DateTime.Now < until)
            {
                foreach (var p in Process.GetProcessesByName(name))
                    if (!before.Contains(p.Id))
                        return p;
                Application.DoEvents();
                System.Threading.Thread.Sleep(100);
            }
            return null;
        }

        // ---- while the game runs ----------------------------------------------------------------

        Process playing;
        DateTime gameStarted = DateTime.MaxValue;

        /// <summary>The launcher stays on the taskbar, minimized, while the game runs, and comes back when it exits.</summary>
        void StayWhilePlaying(Process game)
        {
            if (game == null || game.HasExited)
            {
                ShowAfterGame();
                SayIfCrashed(game);
                return;
            }
            playing = game;
            game.EnableRaisingEvents = true;
            game.Exited += (o, e) =>
            {
                try { BeginInvoke(new Action(() => { if (playing == game) { ShowAfterGame(); SayIfCrashed(game); } })); }
                catch (InvalidOperationException) { }       // the launcher was closed meanwhile
            };
            WindowState = FormWindowState.Minimized;
            NativeMethods.ShowMinimizedQuietly(Handle);
            if (game.HasExited && playing == game)
            {
                ShowAfterGame();
                SayIfCrashed(game);
            }
        }

        /// <summary>
        /// Says so when the game ended because of an error, as the Linux launcher does and as DCotE Recomp does on macOS
        /// (#207): CoCHD.asi wrote a crash report in Engine\crashes during this start, or Windows ended the game with an
        /// error code (an exception that CoCHD.asi didn't see, for example before it ran).
        /// </summary>
        void SayIfCrashed(Process game)
        {
            string report = NewCrashReport(gameStarted);
            uint code = ExitCode(game);
            // 0xC000013A: closed from the console; 0xFFFFFFFF: ended from outside (Task Manager, or this launcher)
            bool failed = code >= 0xC0000000u && code != 0xC000013Au && code != 0xFFFFFFFFu;
            if (report == null && !failed)
                return;
            string text;
            if (report != null)
            {
                string what = "";
                try
                {
                    var lines = File.ReadAllLines(report);
                    what = lines.FirstOrDefault(l => l.StartsWith("Exception ", StringComparison.Ordinal)) ?? "";
                }
                catch (Exception) { }
                text = T.Get("game_ended_crash", what.Length > 0 ? what : Path.GetFileName(report));
            }
            else
                text = T.Get("game_ended_code", code.ToString("X8", CultureInfo.InvariantCulture));
            var folder = report != null ? Path.GetDirectoryName(report) : Path.Combine(dir, Game.EngineDir);
            if (MessageDialog.Ask(this, T.Get("game_ended"), text, Severity.Error, T.Get("game_ended_folder")))
                WindowsFiles.OpenFolder(folder);
        }

        /// <summary>The newest crash report (Engine\crashes\crash-*.txt, from CoCHD.asi) written since `since`, or null.</summary>
        string NewCrashReport(DateTime since)
        {
            try
            {
                var folder = new DirectoryInfo(Path.Combine(dir, Game.EngineDir, "crashes"));
                if (!folder.Exists || since == DateTime.MaxValue)
                    return null;
                return folder.GetFiles("crash-*.txt").Where(f => f.LastWriteTime >= since.AddSeconds(-2))
                    .OrderBy(f => f.LastWriteTime).Select(f => f.FullName).LastOrDefault();
            }
            catch (Exception) { return null; }
        }

        /// <summary>The game's exit code, or 0 when it can't be read (a process this launcher didn't start may not say).</summary>
        static uint ExitCode(Process game)
        {
            try { return game != null && game.HasExited ? unchecked((uint)game.ExitCode) : 0u; }
            catch (InvalidOperationException) { return 0u; }
            catch (System.ComponentModel.Win32Exception) { return 0u; }
            catch (NotSupportedException) { return 0u; }
        }

        void ShowAfterGame()
        {
            playing = null;
            // the game may have changed its own options and CoCHD.ini: read them again, unless the player has
            // changes here that weren't applied
            TakeValues();
            if (State() == savedState)
            {
                try
                {
                    s = PatchSettings.Load(dir);
                    options = GameOptions.Load();
                    LoadValues();
                    TakeValues();
                    MarkSaved();
                }
                catch (Exception) { }
            }
            UpdateStatus();
            if (WindowState == FormWindowState.Minimized)
                WindowState = FormWindowState.Normal;
            Show();
            // The window was shown minimized behind WinForms' back while the game ran (StayWhilePlaying), so Show alone
            // left it minimized and half laid out, and the launcher had to be closed and opened again (#220).
            NativeMethods.RestoreIfMinimized(Handle);
            PerformLayout();
            Invalidate(true);
            Activate();
            padTimer.Start();
        }

        // ---- did the fixes start ----------------------------------------------------------------

        enum Hook { Started, LoadedNotStarted, NotLoaded, Unknown }

        static bool Missing(Hook hook) { return hook == Hook.NotLoaded || hook == Hook.LoadedNotStarted; }

        /// <summary>Waits up to 20 seconds for the game's window and brings it to the front. Notes the game's DLLs on the way.</summary>
        static bool WaitForWindow(Process game, ref string[] loadedModules)
        {
            var until = DateTime.Now.AddSeconds(20);
            while (game != null && !game.HasExited && DateTime.Now < until)
            {
                if (loadedModules.Length == 0)
                    loadedModules = NativeMethods.ModulesOf(game);
                game.Refresh();
                if (game.MainWindowHandle != IntPtr.Zero)
                {
                    NativeMethods.SetForegroundWindow(game.MainWindowHandle);
                    return true;
                }
                Application.DoEvents();
                System.Threading.Thread.Sleep(100);
            }
            return false;
        }

        static bool IsHook(string module)
        {
            return module.EndsWith(@"\CoCHD.asi", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Whether CoCHD.asi runs in the game, whose window has opened: the ASI loader loads it, and it starts its fixes,
        /// before the game makes its window. Its markers (NativeMethods.HookMarked) say so; a CoCHD.asi from before
        /// 0.6.9 makes none, and then the game's DLL list, read for 3 seconds, has to hold it.
        /// </summary>
        Hook CheckHook(Process game, ref string[] loadedModules)
        {
            if (!File.Exists(Path.Combine(dir, @"Engine\scripts\CoCHD.asi")))
                return Hook.Unknown;
            bool listed = false, read = false;
            var until = DateTime.Now.AddSeconds(3);
            while (!game.HasExited)
            {
                if (NativeMethods.HookMarked(game.Id, "started"))
                    return Hook.Started;
                var modules = NativeMethods.ModulesOf(game);
                if (modules.Length > 0)
                {
                    loadedModules = modules;
                    read = true;
                    listed |= modules.Any(IsHook);
                }
                if (DateTime.Now >= until)
                    break;
                Application.DoEvents();
                System.Threading.Thread.Sleep(200);
            }
            if (game.HasExited)
                return Hook.Unknown;
            if (NativeMethods.HookMarked(game.Id, "loaded"))
                return check.Steam ? Hook.Unknown : Hook.LoadedNotStarted;     // Steam's copy starts the fixes later
            if (listed)
                return Hook.Started;
            return read ? Hook.NotLoaded : Hook.Unknown;
        }

        // ---- Engine\launcher-start.log ----------------------------------------------------------

        static string Stamp(DateTime t) { return t.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture); }

        static string Describe(string path)
        {
            if (!File.Exists(path))
                return "missing";
            var text = new FileInfo(path).Length + " bytes, " + Stamp(File.GetLastWriteTime(path));
            try
            {
                var version = FileVersionInfo.GetVersionInfo(path).FileVersion;
                if (!string.IsNullOrEmpty(version))
                    text += ", version " + version;
            }
            catch (Exception) { }
            return text;
        }

        /// <summary>How this launcher runs and what the game will find: written before every start.</summary>
        void StartReport(System.Text.StringBuilder log, string button)
        {
            string engine = Path.Combine(dir, Game.EngineDir);
            log.Append("Game start from ").Append(button).Append(", ").Append(Stamp(DateTime.Now)).Append("\r\n");
            log.Append("Launcher ").Append(Version.Text).Append(", game ").Append(Path.Combine(dir, Game.Exe)).Append("\r\n");
            try
            {
                using (var me = Process.GetCurrentProcess())
                    log.Append("Launcher started by: ").Append(NativeMethods.ParentOf(me.Id)).Append("\r\n");
            }
            catch (Exception) { }
            bool admin = false;
            try { admin = new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent()).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator); }
            catch (Exception) { }
            log.Append("Launcher has admin rights: ").Append(admin ? "yes" : "no").Append("\r\n");
            log.Append("Launcher command line: ").Append(Environment.CommandLine).Append("\r\n");
            log.Append("Compatibility layers passed to the launcher (__COMPAT_LAYER, not passed on to the game): ").Append(
                Program.InheritedCompatLayer.Length > 0 ? Program.InheritedCompatLayer : "none").Append("\r\n");
            var dllFolder = NativeMethods.DllDirectory();
            log.Append("Launcher's DLL folder (SetDllDirectory): ").Append(dllFolder.Length > 0 ? dllFolder : "none").Append("\r\n");
            try
            {
                using (var me = Process.GetCurrentProcess())
                    log.Append("Launcher's DLL policy: ").Append(NativeMethods.ImageLoadPolicy(me.Id)).Append("\r\n");
            }
            catch (Exception) { }
            log.Append("Started ").Append(check.Steam ? "directly (Steam)" : "through the Windows shell").Append("\r\n");
            bool writable = false;
            try
            {
                var probe = Path.Combine(engine, "launcher-write-check.tmp");
                File.WriteAllText(probe, "");
                File.Delete(probe);
                writable = true;
            }
            catch (Exception) { }
            log.Append("Engine folder writable: ").Append(writable ? "yes" : "no").Append("\r\n");
            foreach (var f in new[] { @"Engine\dinput8.dll", @"Engine\scripts\CoCHD.asi", @"Engine\scripts\CoCHD.ini", @"Engine\multiplayer-session.txt" })
                log.Append(f).Append(": ").Append(Describe(Path.Combine(dir, f))).Append("\r\n");
            foreach (var hive in new[] { Microsoft.Win32.RegistryHive.CurrentUser, Microsoft.Win32.RegistryHive.LocalMachine })
            {
                try
                {
                    using (var root = Microsoft.Win32.RegistryKey.OpenBaseKey(hive, Environment.Is64BitOperatingSystem ? Microsoft.Win32.RegistryView.Registry64 : Microsoft.Win32.RegistryView.Default))
                    using (var key = root.OpenSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers"))
                    {
                        var value = key == null ? null : key.GetValue(Path.Combine(dir, Game.Exe)) as string;
                        if (value != null)
                            log.Append("Compatibility settings for the game (").Append(hive == Microsoft.Win32.RegistryHive.CurrentUser ? "you" : "all users").Append("): ").Append(value).Append("\r\n");
                    }
                }
                catch (Exception) { }
            }
            // A game without admin rights reads files from here instead of a protected Engine folder, if they exist.
            try
            {
                var full = Path.GetFullPath(engine);
                var store = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VirtualStore", full.Substring(Path.GetPathRoot(full).Length));
                if (Directory.Exists(store))
                {
                    log.Append("Windows' copies of game files (VirtualStore), which the game may read in place of the real ones:\r\n");
                    foreach (var f in Directory.GetFiles(store, "*", SearchOption.AllDirectories).Take(40))
                        log.Append("  ").Append(f).Append(": ").Append(Describe(f)).Append("\r\n");
                }
            }
            catch (Exception) { }
        }

        void AttemptReport(System.Text.StringBuilder log, int attempt, Process game, Stopwatch launchTime, bool shown, Hook hook, string[] loadedModules)
        {
            log.Append("\r\nStart ").Append(attempt).Append(": ");
            if (game == null)
            {
                log.Append("Windows started no game process\r\n");
                return;
            }
            log.Append("game process ").Append(game.Id).Append(", ");
            if (!shown)
                log.Append(game.HasExited ? "exited before its window opened" : "its window didn't open in 20 seconds");
            else
                log.Append("window open after ").Append(launchTime.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture)).Append(" seconds");
            log.Append("\r\nFixes (CoCHD.asi): ").Append(
                hook == Hook.Started ? "running" :
                hook == Hook.LoadedNotStarted ? "loaded, but they did not start" :
                hook == Hook.NotLoaded ? "NOT loaded" : "could not be checked").Append("\r\n");
            if (game.HasExited)
                log.Append("Exit code: ").Append(game.ExitCode).Append("\r\n");
            else
                log.Append("Game's DLL policy: ").Append(NativeMethods.ImageLoadPolicy(game.Id)).Append("\r\n");
            // the game's own dinput8.dll loads the fixes, and d3dx9_28.dll is the game's too: from System32, the game
            // looked in Windows' folder before its own (#184)
            foreach (var dll in new[] { @"\dinput8.dll", @"\d3dx9_28.dll" })
            {
                var found = loadedModules.Where(m => m.EndsWith(dll, StringComparison.OrdinalIgnoreCase)).ToArray();
                if (loadedModules.Length > 0)
                    log.Append(dll.Substring(1)).Append(": ").Append(found.Length == 0 ? "not loaded" : string.Join(", ", found)).Append(
                        found.Any(m => m.StartsWith(Path.Combine(dir, Game.EngineDir), StringComparison.OrdinalIgnoreCase)) ? " (the game's own)" :
                        found.Length > 0 ? " (NOT the game's own)" : "").Append("\r\n");
            }
            log.Append("Game modules:\r\n");
            if (loadedModules.Length == 0)
                log.Append("  none could be read\r\n");
            foreach (var module in loadedModules)
                log.Append("  ").Append(module).Append("\r\n");
        }

        /// <summary>Writes Engine\launcher-start.log, for #184 and bug reports.</summary>
        void WriteStartLog(System.Text.StringBuilder log)
        {
            try
            {
                File.WriteAllText(Path.Combine(dir, Game.EngineDir, "launcher-start.log"), log.ToString(), new System.Text.UTF8Encoding(false));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // a warning about the installation stays; everything else is a short confirmation
        string warning = "";

        void UpdateStatus()
        {
            if (!check.Ok)
                warning = T.Get("st_problem");
            else if (!File.Exists(Path.Combine(dir, @"Engine\dinput8.dll")) || !File.Exists(Path.Combine(dir, @"Engine\scripts\CoCHD.asi")))
                warning = T.Get("st_notinstalled");
            else
                warning = "";
            ShowWarning();
        }

        void ShowWarning()
        {
            statusTimer.Stop();
            status.Text = warning;
            status.Ink = Ink.Warn;
        }

        void SetStatus(string text, Ink ink)
        {
            status.Text = text;
            status.Ink = ink;
            statusTimer.Stop();
            statusTimer.Start();
        }

        // ---- screenshots -------------------------------------------------------------------------

        /// <summary>
        /// Saves a PNG of the window, title bar included, for every page (documentation). The window is shown on
        /// screen for this, on top, for a few seconds; the controller hints are shown on the Controller page.
        /// </summary>
        public void Snapshot(string folder, string[] only = null)
        {
            snapshot = true;
            padTimer.Stop();
            Directory.CreateDirectory(folder);
            ActiveControl = null;
            Theme.FocusVisible = false;
            for (int i = 0; i < pages.Count; i++)
            {
                var name = pageSnapshotNames[i];
                if (!PageShown(i) || only != null && !only.Contains(name))
                    continue;
                ShowPage(i);
                if (Program.Scrolled)
                    ((Panel)pages[i]).AutoScrollPosition = new Point(0, pages[i].DisplayRectangle.Height);
                status.Text = "";
                var demoPad = name == "controller" ? PadKind.Xbox : PadKind.None;
                ShowPadHints(demoPad);
                UpdatePadStatus(demoPad);
                Refresh();
                for (int n = 0; n < 6; n++)
                {
                    Application.DoEvents();
                    System.Threading.Thread.Sleep(60);
                }
                using (var bmp = Theme.CaptureWindow(this))
                    bmp.Save(Path.Combine(folder, "launcher-" + name + (Theme.Dark ? "-dark" : "-light") + ".png"), ImageFormat.Png);
            }
            Close();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Theme.Changed -= OnThemeChanged;
            padTimer.Stop();
            pads.Dispose();
            base.OnFormClosed(e);
        }
    }

    class Choice
    {
        public readonly string Value, Label;
        public Choice(string value, string label) { Value = value; Label = label; }
        public override string ToString() { return Label; }
    }
}
