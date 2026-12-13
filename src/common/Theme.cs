using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CoCHD
{
    /// <summary>Text colour roles: a label keeps its role and is recoloured when the Windows theme changes.</summary>
    enum Ink { Primary, Secondary, Tertiary, Disabled, Accent, Good, Warn, Bad, OnHero }

    /// <summary>
    /// Fluent colours, fonts and shapes, shared by the launcher and the setup. Follows Windows: light or dark app
    /// mode, the accent colour and high contrast, and changes live when they change. Windows 11 gets the WinUI 3
    /// look (Segoe UI Variable, Segoe Fluent Icons, rounded corners); Windows 10 gets Segoe UI, Segoe MDL2 Assets
    /// and square corners, as its own apps have.
    /// </summary>
    static class Theme
    {
        public static readonly bool Win11 = Environment.OSVersion.Version.Major >= 10 && Environment.OSVersion.Version.Build >= 22000;

        /// <summary>"light" or "dark" forces a mode (screenshots); anything else follows Windows.</summary>
        public static string Forced = "";

        public static bool Dark { get; private set; }
        public static bool HighContrast { get; private set; }

        public static Color Window, Card, CardLit, CardStroke, Divider;
        public static Color Control, ControlHover, ControlPressed, ControlDisabled, ControlStroke, ControlStrokeBottom;
        public static Color StrongStroke, SwitchOff, Thumb, InputActive;
        public static Color Text, TextSecondary, TextTertiary, TextDisabled;
        public static Color Accent, AccentHover, AccentPressed, AccentDisabled, OnAccent, OnAccentDisabled, AccentText, Selection;
        public static Color NavHover, NavSelected, NavPressed, Flyout, FlyoutStroke;
        public static Color Good, Warn, Bad, GoodBack, WarnBack, BadBack, InfoBack;

        /// <summary>Raised after the colours changed (light/dark, accent, high contrast).</summary>
        public static event Action Changed;

        static Theme()
        {
            Load();
        }

        // ---- colours ------------------------------------------------------------------------------------

        static string signature;

        /// <summary>Reads the Windows settings again; true (and Changed raised) if anything is different.</summary>
        public static bool Reload()
        {
            string before = signature;
            Load();
            if (before == signature)
                return false;
            var h = Changed;
            if (h != null)
                h();
            return true;
        }

        static void Load()
        {
            HighContrast = SystemInformation.HighContrast;
            var accent = AccentPalette();
            if (HighContrast)
                LoadHighContrast();
            else
            {
                Dark = Forced == "dark" || (Forced != "light" && !AppsUseLightTheme());
                if (Dark)
                    LoadDark(accent);
                else
                    LoadLight(accent);
            }
            signature = string.Join(",", HighContrast, Dark, Accent.ToArgb(), Window.ToArgb(), Text.ToArgb());
        }

        static void LoadLight(Color[] a)
        {
            Window = Hex(0xF3F3F3);
            Card = Hex(0xFBFBFB);
            CardLit = Hex(0xF6F6F6);
            CardStroke = Hex(0xE5E5E5);
            Divider = Hex(0xE5E5E5);
            Control = Hex(0xFDFDFD);
            ControlHover = Hex(0xF6F6F6);
            ControlPressed = Hex(0xF3F3F3);
            ControlDisabled = Hex(0xF5F5F5);
            ControlStroke = Hex(0xE5E5E5);
            ControlStrokeBottom = Hex(0xCCCCCC);
            StrongStroke = Hex(0x8A8A8A);
            SwitchOff = Hex(0xF3F3F3);
            Thumb = Hex(0xFFFFFF);
            InputActive = Hex(0xFFFFFF);
            Text = Hex(0x1A1A1A);
            TextSecondary = Hex(0x5D5D5D);
            TextTertiary = Hex(0x8A8A8A);
            TextDisabled = Hex(0xA0A0A0);
            Accent = a[4];                              // SystemAccentColorDark1
            AccentHover = Blend(Accent, Window, 0.90);
            AccentPressed = Blend(Accent, Window, 0.80);
            AccentDisabled = Hex(0xBFBFBF);
            OnAccent = Color.White;
            OnAccentDisabled = Color.White;
            AccentText = a[5];                          // SystemAccentColorDark2
            Selection = Blend(a[3], Card, 0.16);
            NavHover = Hex(0xEAEAEA);
            NavSelected = Hex(0xEAEAEA);
            NavPressed = Hex(0xEDEDED);
            Flyout = Hex(0xF9F9F9);
            FlyoutStroke = Hex(0xDADADA);
            Good = Hex(0x0F7B0F);
            Warn = Hex(0x9D5D00);
            Bad = Hex(0xC42B1C);
            GoodBack = Hex(0xDFF6DD);
            WarnBack = Hex(0xFFF4CE);
            BadBack = Hex(0xFDE7E9);
            InfoBack = Hex(0xF6F6F6);
        }

        static void LoadDark(Color[] a)
        {
            Window = Hex(0x202020);
            Card = Hex(0x2B2B2B);
            CardLit = Hex(0x323232);
            CardStroke = Hex(0x1D1D1D);
            Divider = Hex(0x333333);
            Control = Hex(0x2D2D2D);
            ControlHover = Hex(0x323232);
            ControlPressed = Hex(0x272727);
            ControlDisabled = Hex(0x2A2A2A);
            ControlStroke = Hex(0x363636);
            ControlStrokeBottom = Hex(0x2F2F2F);
            StrongStroke = Hex(0x9A9A9A);
            SwitchOff = Hex(0x262626);
            Thumb = Hex(0x454545);
            InputActive = Hex(0x1F1F1F);
            Text = Hex(0xFFFFFF);
            TextSecondary = Hex(0xCFCFCF);
            TextTertiary = Hex(0x9A9A9A);
            TextDisabled = Hex(0x717171);
            Accent = a[1];                              // SystemAccentColorLight2
            AccentHover = Blend(Accent, Window, 0.90);
            AccentPressed = Blend(Accent, Window, 0.80);
            AccentDisabled = Hex(0x434343);
            OnAccent = Color.Black;
            OnAccentDisabled = Hex(0x878787);
            AccentText = a[0];                          // SystemAccentColorLight3
            Selection = Blend(a[1], Card, 0.20);
            NavHover = Hex(0x292929);
            NavSelected = Hex(0x2D2D2D);
            NavPressed = Hex(0x272727);
            Flyout = Hex(0x2C2C2C);
            FlyoutStroke = Hex(0x404040);
            Good = Hex(0x6CCB5F);
            Warn = Hex(0xFCE100);
            Bad = Hex(0xFF99A4);
            GoodBack = Hex(0x393D1B);
            WarnBack = Hex(0x433519);
            BadBack = Hex(0x442726);
            InfoBack = Hex(0x2D2D2D);
        }

        static void LoadHighContrast()
        {
            var bg = SystemColors.Window;
            Dark = bg.GetBrightness() < 0.5f;
            Window = Card = CardLit = Control = ControlHover = ControlPressed = ControlDisabled = SwitchOff = Thumb = InputActive = Flyout = bg;
            NavHover = NavSelected = NavPressed = bg;
            GoodBack = WarnBack = BadBack = InfoBack = bg;
            CardStroke = Divider = ControlStroke = ControlStrokeBottom = StrongStroke = FlyoutStroke = SystemColors.WindowText;
            Text = TextSecondary = TextTertiary = SystemColors.WindowText;
            TextDisabled = SystemColors.GrayText;
            Accent = AccentHover = AccentPressed = SystemColors.Highlight;
            AccentDisabled = SystemColors.GrayText;
            OnAccent = SystemColors.HighlightText;
            OnAccentDisabled = bg;
            AccentText = SystemColors.HotTrack;
            Selection = SystemColors.Highlight;
            Good = Warn = Bad = SystemColors.WindowText;
        }

        static bool AppsUseLightTheme()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    var v = k == null ? null : k.GetValue("AppsUseLightTheme");
                    return !(v is int) || (int)v != 0;
                }
            }
            catch (Exception)
            {
                return true;
            }
        }

        /// <summary>The accent colour in its seven shades: Light3, Light2, Light1, Base, Dark1, Dark2, Dark3.</summary>
        static Color[] AccentPalette()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent"))
                {
                    var b = k == null ? null : k.GetValue("AccentPalette") as byte[];
                    if (b != null && b.Length >= 28)
                    {
                        var p = new Color[7];
                        for (int i = 0; i < 7; i++)
                            p[i] = Color.FromArgb(255, b[i * 4], b[i * 4 + 1], b[i * 4 + 2]);
                        return p;
                    }
                }
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM"))
                {
                    var v = k == null ? null : k.GetValue("AccentColor");
                    if (v is int)
                    {
                        int abgr = (int)v;
                        var c = Color.FromArgb(255, abgr & 255, (abgr >> 8) & 255, (abgr >> 16) & 255);
                        return new[]
                        {
                            Blend(c, Color.White, 0.40), Blend(c, Color.White, 0.60), Blend(c, Color.White, 0.80), c,
                            Blend(c, Color.Black, 0.85), Blend(c, Color.Black, 0.60), Blend(c, Color.Black, 0.40),
                        };
                    }
                }
            }
            catch (Exception) { }
            // the default Windows blue
            return new[] { Hex(0x99EBFF), Hex(0x4CC2FF), Hex(0x0091F8), Hex(0x0078D4), Hex(0x0067C0), Hex(0x003E92), Hex(0x001A68) };
        }

        public static Color InkColor(Ink ink)
        {
            switch (ink)
            {
                case CoCHD.Ink.Secondary: return TextSecondary;
                case CoCHD.Ink.Tertiary: return TextTertiary;
                case CoCHD.Ink.Disabled: return TextDisabled;
                case CoCHD.Ink.Accent: return AccentText;
                case CoCHD.Ink.Good: return Good;
                case CoCHD.Ink.Warn: return Warn;
                case CoCHD.Ink.Bad: return Bad;
                case CoCHD.Ink.OnHero: return Color.White;
                default: return Text;
            }
        }

        public static Color Hex(int v) { return Color.FromArgb(255, (v >> 16) & 255, (v >> 8) & 255, v & 255); }

        /// <summary>a over b with opacity t.</summary>
        public static Color Blend(Color a, Color b, double t)
        {
            return Color.FromArgb(255, (int)Math.Round(a.R * t + b.R * (1 - t)), (int)Math.Round(a.G * t + b.G * (1 - t)), (int)Math.Round(a.B * t + b.B * (1 - t)));
        }

        // ---- fonts --------------------------------------------------------------------------------------

        [DllImport("user32.dll")]
        static extern bool SystemParametersInfo(uint action, uint param, out bool value, uint flags);

        /// <summary>Settings > Accessibility > Visual effects > Animation effects.</summary>
        public static bool Animations
        {
            get
            {
                bool on;
                return !SystemParametersInfo(0x1042, 0, out on, 0) || on;     // SPI_GETCLIENTAREAANIMATION
            }
        }

        static Font Pick(float size, FontStyle style, params string[] names)
        {
            foreach (var name in names)
            {
                using (var probe = new Font(name, size, style))
                    if (probe.Name == name)
                        return new Font(name, size, style);
            }
            return new Font(FontFamily.GenericSansSerif, size, style);
        }

        // Segoe UI has no Japanese, so that comes from Windows' own Japanese interface font. The language is set before
        // the first window, and changing it restarts the launcher.
        static readonly bool Japanese = T.Code == "ja";
        static readonly string[] JapaneseFaces = { "Yu Gothic UI", "Meiryo UI", "MS UI Gothic" };
        static readonly string[] JapaneseStrongFaces = { "Yu Gothic UI Semibold", "Meiryo UI", "MS UI Gothic" };

        static string[] Faces(string windows11, params string[] windows10)
        {
            return Win11 ? new[] { windows11 }.Concat(windows10).ToArray() : windows10;
        }

        static readonly string[] SmallFaces = Japanese ? JapaneseFaces : Faces("Segoe UI Variable Small", "Segoe UI");
        static readonly string[] TextFaces = Japanese ? JapaneseFaces : Faces("Segoe UI Variable Text", "Segoe UI");
        static readonly string[] TextStrongFaces = Japanese ? JapaneseStrongFaces : Faces("Segoe UI Variable Text Semibold", "Segoe UI Semibold", "Segoe UI");
        static readonly string[] DisplayStrongFaces = Japanese ? JapaneseStrongFaces : Faces("Segoe UI Variable Display Semibold", "Segoe UI Semibold", "Segoe UI");

        /// <summary>WinUI type ramp: Caption 12 px, Body 14 px, Body Strong 14 px, Subtitle 20 px, Title 28 px.</summary>
        public static readonly Font Caption = Pick(9f, FontStyle.Regular, SmallFaces);
        public static readonly Font Body = Pick(10.5f, FontStyle.Regular, TextFaces);
        public static readonly Font BodyStrong = Pick(10.5f, FontStyle.Regular, TextStrongFaces);
        public static readonly Font Subtitle = Pick(15f, FontStyle.Regular, DisplayStrongFaces);
        public static readonly Font Title = Pick(21f, FontStyle.Regular, DisplayStrongFaces);
        public static readonly Font Mono = Pick(9f, FontStyle.Regular, "Cascadia Mono", "Consolas");

        /// <summary>Segoe Fluent Icons on Windows 11, Segoe MDL2 Assets on Windows 10 (same code points).</summary>
        public static Font Icons(float size)
        {
            return Pick(size, FontStyle.Regular, Win11 ? new[] { "Segoe Fluent Icons", "Segoe MDL2 Assets" } : new[] { "Segoe MDL2 Assets" });
        }

        public static readonly Font Icon16 = Icons(12f);
        public static readonly Font Icon12 = Icons(9f);

        // icon code points (the same in both icon fonts)
        public const string GlyphDisplay = "", GlyphVolume = "", GlyphKeyboard = "", GlyphGamepad = "",
            GlyphGame = "", GlyphSettings = "", GlyphPuzzle = "", GlyphInfo = "", GlyphPlay = "",
            GlyphSave = "", GlyphFolder = "", GlyphImport = "", GlyphRefresh = "", GlyphUp = "",
            GlyphDown = "", GlyphCheck = "", GlyphChevronDown = "", GlyphEdit = "", GlyphDocument = "",
            GlyphBook = "", GlyphDelete = "", GlyphOpen = "", GlyphMouse = "", GlyphLanguage = "",
            GlyphCompleted = "", GlyphWarning = "", GlyphError = "", GlyphSpeaker = "", GlyphCaptions = "",
            GlyphSpeed = "", GlyphSwap = "", GlyphFilm = "", GlyphPhoto = "", GlyphResize = "",
            GlyphSync = "", GlyphFilter = "", GlyphClock = "", GlyphSkip = "", GlyphLink = "",
            GlyphCode = "", GlyphHelp = "", GlyphMemory = "", GlyphAccess = "\uE776", GlyphColor = "\uE790",
            GlyphFontSize = "\uE8E9", GlyphShake = "\uE877", GlyphBright = "\uE706", GlyphEye = "\uE7B3",
            GlyphPerson = "\uE77B", GlyphShine = "\uE734", GlyphLamp = "\uEA80", GlyphSliders = "\uE9E9";

        // ---- shapes and sizes -----------------------------------------------------------------------------

        /// <summary>Screen DPI / 96: layouts are written for 96 DPI and scaled once after building.</summary>
        public static readonly float Scale = GetScale();

        static float GetScale()
        {
            using (var g = Graphics.FromHwnd(IntPtr.Zero))
                return g.DpiX / 96f;
        }

        /// <summary>A size measured on screen (fonts are already DPI-sized) in 96-DPI layout units.</summary>
        public static int Unscaled(int px) { return (int)Math.Ceiling(px / Scale); }

        /// <summary>A 96-DPI layout value in screen pixels, for painting.</summary>
        public static int S(float v) { return (int)Math.Round(v * Scale); }

        /// <summary>Corner radius of controls (4) and of cards and the window's surfaces (8); square on Windows 10.</summary>
        public static float ControlRadius { get { return Win11 && !HighContrast ? 4 * Scale : 0; } }
        public static float OverlayRadius { get { return Win11 && !HighContrast ? 8 * Scale : 0; } }

        /// <summary>
        /// Layouts are written in 96-DPI pixels. Fonts (in points) already follow the system DPI, so only
        /// bounds need scaling; done once, explicitly, after the form is built.
        /// </summary>
        public static void ScaleToDpi(Form form)
        {
            if (Math.Abs(Scale - 1f) > 0.005f)
                form.Scale(new SizeF(Scale, Scale));
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d < 1)
            {
                p.AddRectangle(r);
                return p;
            }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        /// <summary>A filled rounded rectangle with a 1-px border (pixel-aligned).</summary>
        public static void Surface(Graphics g, RectangleF r, float radius, Color fill, Color? stroke)
        {
            var sm = g.SmoothingMode;
            g.SmoothingMode = radius > 0 ? SmoothingMode.AntiAlias : SmoothingMode.None;
            var inner = new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1);
            using (var path = Round(inner, radius))
            {
                using (var b = new SolidBrush(fill))
                    g.FillPath(b, path);
                if (stroke.HasValue)
                    using (var p = new Pen(stroke.Value))
                        g.DrawPath(p, path);
            }
            g.SmoothingMode = sm;
        }

        /// <summary>
        /// The Fluent control body: fill, a 1-px border whose bottom edge is a little darker (the WinUI "elevation"
        /// border), and the keyboard focus ring when focused.
        /// </summary>
        public static void ControlBody(Graphics g, Rectangle bounds, Color fill, Color stroke, Color bottom, bool focus)
        {
            float rad = ControlRadius;
            Surface(g, bounds, rad, fill, stroke);
            if (bottom != stroke && !HighContrast)
            {
                var sm = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.None;
                using (var p = new Pen(bottom))
                    g.DrawLine(p, bounds.X + rad, bounds.Bottom - 1, bounds.Right - 1 - rad, bounds.Bottom - 1);
                g.SmoothingMode = sm;
            }
            if (focus)
                FocusRing(g, bounds);
        }

        /// <summary>WinUI's focus visual: a 2-px ring in the text colour with a 1-px ring inside it.</summary>
        public static void FocusRing(Graphics g, Rectangle bounds)
        {
            var sm = g.SmoothingMode;
            g.SmoothingMode = ControlRadius > 0 ? SmoothingMode.AntiAlias : SmoothingMode.None;
            float w = Math.Max(2f, 2 * Scale);
            using (var p = new Pen(Text, w))
            using (var path = Round(new RectangleF(bounds.X + w / 2, bounds.Y + w / 2, bounds.Width - w, bounds.Height - w), ControlRadius))
                g.DrawPath(p, path);
            using (var p = new Pen(Dark ? Color.Black : Color.White))
            using (var path = Round(new RectangleF(bounds.X + w, bounds.Y + w, bounds.Width - 2 * w - 1, bounds.Height - 2 * w - 1), Math.Max(0, ControlRadius - w)))
                g.DrawPath(p, path);
            g.SmoothingMode = sm;
        }

        public static void Glyph(Graphics g, string glyph, Font font, Rectangle r, Color color)
        {
            TextRenderer.DrawText(g, glyph, font, r, color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        /// <summary>The Fluent check box square (setup and the Mods list).</summary>
        public static void CheckBox(Graphics g, Rectangle box, bool on, bool enabled, bool hover)
        {
            float rad = ControlRadius;
            if (on)
            {
                var fill = !enabled ? AccentDisabled : hover ? AccentHover : Accent;
                Surface(g, box, rad, fill, null);
                // a drawn stroke, heavier than the font glyph, so it reads on light accent colors too
                var ink = enabled ? OnAccent : OnAccentDisabled;
                float w = box.Width, h = box.Height;
                var pts = new[]
                {
                    new PointF(box.X + w * 0.24f, box.Y + h * 0.52f),
                    new PointF(box.X + w * 0.43f, box.Y + h * 0.70f),
                    new PointF(box.X + w * 0.77f, box.Y + h * 0.32f),
                };
                var mode = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var pen = new Pen(ink, Math.Max(2f, w * 0.12f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    g.DrawLines(pen, pts);
                g.SmoothingMode = mode;
            }
            else
                Surface(g, box, rad, hover && enabled ? CardLit : SwitchOff, enabled ? StrongStroke : TextDisabled);
        }

        /// <summary>Keyboard (or controller) focus is shown; a mouse click hides it again, as in WinUI.</summary>
        public static bool FocusVisible = false;

        // ---- window frame ---------------------------------------------------------------------------------

        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out RECT value, int size);

        /// <summary>A picture of the window as it shows on screen, title bar included, with transparent rounded corners on Windows 11 (screenshots).</summary>
        public static Bitmap CaptureWindow(Form form)
        {
            RECT r;
            Rectangle b = DwmGetWindowAttribute(form.Handle, 9 /* DWMWA_EXTENDED_FRAME_BOUNDS */, out r, Marshal.SizeOf(typeof(RECT))) == 0
                ? Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom) : form.Bounds;
            var bmp = new Bitmap(b.Width, b.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
                g.CopyFromScreen(b.Location, Point.Empty, b.Size);
            if (Win11)
            {
                // the desktop shows in the rounded corners: make them transparent
                float rad = 8 * Scale;
                using (var path = Round(new RectangleF(0, 0, b.Width, b.Height), rad))
                using (var mask = new Bitmap(b.Width, b.Height))
                {
                    using (var g = Graphics.FromImage(mask))
                    {
                        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                        g.FillPath(Brushes.White, path);
                    }
                    int corner = (int)Math.Ceiling(rad) + 1;
                    foreach (var o in new[] { new Point(0, 0), new Point(b.Width - corner, 0), new Point(0, b.Height - corner), new Point(b.Width - corner, b.Height - corner) })
                        for (int y = o.Y; y < o.Y + corner; y++)
                            for (int x = o.X; x < o.X + corner; x++)
                            {
                                var c = bmp.GetPixel(x, y);
                                bmp.SetPixel(x, y, Color.FromArgb(mask.GetPixel(x, y).A * c.A / 255, c));
                            }
                }
            }
            return bmp;
        }


        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr hwnd, string app, string idList);

        /// <summary>
        /// The standard Windows title bar in the app's mode: dark on dark mode (Windows 10 1809 and later); on
        /// Windows 11 also coloured like the window, so title bar and content read as one surface.
        /// </summary>
        public static void StyleFrame(Form form)
        {
            if (!form.IsHandleCreated)
                return;
            try
            {
                int dark = Dark ? 1 : 0;
                if (DwmSetWindowAttribute(form.Handle, 20, ref dark, 4) != 0)       // DWMWA_USE_IMMERSIVE_DARK_MODE
                    DwmSetWindowAttribute(form.Handle, 19, ref dark, 4);            // before Windows 10 20H1
                if (Win11)
                {
                    int corners = 2;                                                // DWMWCP_ROUND
                    DwmSetWindowAttribute(form.Handle, 33, ref corners, 4);
                    int caption = HighContrast ? -1 : ColorRef(Window);             // DWMWA_CAPTION_COLOR (-1: default)
                    DwmSetWindowAttribute(form.Handle, 35, ref caption, 4);
                    int text = HighContrast ? -1 : ColorRef(Text);                  // DWMWA_TEXT_COLOR
                    DwmSetWindowAttribute(form.Handle, 36, ref text, 4);
                }
            }
            catch (Exception) { }
        }

        /// <summary>Rounded corners for a popup (combo box list) on Windows 11.</summary>
        public static void RoundPopup(IntPtr handle)
        {
            if (!Win11)
                return;
            try
            {
                int small = 3;                                                      // DWMWCP_ROUNDSMALL
                DwmSetWindowAttribute(handle, 33, ref small, 4);
            }
            catch (Exception) { }
        }

        /// <summary>Scroll bars in the app's mode (dark ones need Windows 10 1809 or later).</summary>
        public static void StyleScrollBars(Control c)
        {
            if (!c.IsHandleCreated)
                return;
            try { SetWindowTheme(c.Handle, Dark ? "DarkMode_Explorer" : "Explorer", null); }
            catch (Exception) { }
        }

        static int ColorRef(Color c) { return c.R | c.G << 8 | c.B << 16; }

        // ---- factories ------------------------------------------------------------------------------------

        public static InkLabel Label(string text, Font font = null, Ink ink = CoCHD.Ink.Primary)
        {
            return new InkLabel { Text = text, Font = font ?? Body, Ink = ink };
        }

        public static FluentButton Button(string text, bool accent = false, string glyph = null)
        {
            return new FluentButton { Text = text, Accent = accent, Glyph = glyph };
        }

        public static FluentCheck Check(string text)
        {
            return new FluentCheck { Text = text };
        }
    }

    /// <summary>A label with a colour role, recoloured when the theme changes.</summary>
    class InkLabel : Label
    {
        Ink ink;

        public InkLabel()
        {
            AutoSize = true;
            BackColor = Color.Transparent;
            UseMnemonic = false;
            Theme.Changed += Recolor;
        }

        public Ink Ink { get { return ink; } set { ink = value; Recolor(); } }

        void Recolor() { ForeColor = Theme.InkColor(ink); }

        protected override void Dispose(bool disposing)
        {
            Theme.Changed -= Recolor;
            base.Dispose(disposing);
        }
    }

    /// <summary>A panel painted in one of the theme's surface colours: the window, or a card with its border.</summary>
    class Surface : Panel
    {
        public bool IsCard { get; set; }
        /// <summary>The icon a setting card shows at its left.</summary>
        public string Glyph { get; set; }
        /// <summary>A logo in place of the icon.</summary>
        public Image Picture { get; set; }
        bool lit;

        public Surface()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Theme.Changed += Restyle;
            Restyle();
        }

        /// <summary>A setting card that holds the keyboard or controller focus is drawn a little lighter.</summary>
        public bool Lit
        {
            get { return lit; }
            set { if (lit != value) { lit = value; Invalidate(true); } }
        }

        protected override void OnEnter(EventArgs e) { if (IsCard) Lit = true; base.OnEnter(e); }
        protected override void OnLeave(EventArgs e) { Lit = false; base.OnLeave(e); }

        void Restyle()
        {
            BackColor = Theme.Window;
            Invalidate(true);
            if (AutoScroll)
                Theme.StyleScrollBars(this);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (AutoScroll)
                Theme.StyleScrollBars(this);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Window);
            if (IsCard)
                Theme.Surface(g, ClientRectangle, Theme.OverlayRadius > 0 ? Theme.ControlRadius : 0, lit ? Theme.CardLit : Theme.Card, Theme.CardStroke);
            if (IsCard && Glyph != null)
                Theme.Glyph(g, Glyph, Theme.Icon16, new Rectangle(Theme.S(16), 0, Theme.S(24), Height), Enabled ? Theme.Text : Theme.TextDisabled);
            if (Picture != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                int side = Theme.S(32);
                g.DrawImage(Picture, Theme.S(12), (Height - side) / 2, side, side);
            }
            base.OnPaint(e);
        }

        protected override void Dispose(bool disposing)
        {
            Theme.Changed -= Restyle;
            if (disposing && Picture != null) Picture.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>Common base: hover, pressed and focus state, transparent background, repaint on theme change.</summary>
    class FluentControl : Control
    {
        protected bool Hover, Down;

        public FluentControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            Font = Theme.Body;
            TabStop = true;
            Theme.Changed += Invalidate;
        }

        protected bool ShowFocus { get { return Focused && Theme.FocusVisible; } }

        protected override void OnMouseEnter(EventArgs e) { Hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Hover = Down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            Theme.FocusVisible = false;
            if (e.Button == MouseButtons.Left) { Down = true; Invalidate(); }
            base.OnMouseDown(e);
        }
        protected override void OnMouseUp(MouseEventArgs e) { Down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (!Theme.FocusVisible) { Theme.FocusVisible = true; Invalidate(); } base.OnKeyDown(e); }

        protected override void Dispose(bool disposing)
        {
            Theme.Changed -= Invalidate;
            base.Dispose(disposing);
        }
    }

    /// <summary>The WinUI button: standard, or the accent button for the main action. An icon may stand before the text.</summary>
    class FluentButton : FluentControl
    {
        public bool Accent { get; set; }
        public string Glyph { get; set; }

        public FluentButton()
        {
            Size = new Size(120, 32);
        }

        public void PerformClick() { if (Enabled) OnClick(EventArgs.Empty); }

        /// <summary>Makes the button wide enough for its icon and text (in 96-DPI layout units, before scaling).</summary>
        public FluentButton Fit(int min = 96)
        {
            int w = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
            int units = Theme.Unscaled(w) + 2 * 20 + (string.IsNullOrEmpty(Glyph) ? 0 : 16 + 8);
            Width = Math.Max(min, units);
            return this;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
                OnClick(EventArgs.Empty);
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = ClientRectangle;
            Color fill, stroke, bottom, text;
            if (Accent)
            {
                fill = !Enabled ? Theme.AccentDisabled : Down ? Theme.AccentPressed : Hover ? Theme.AccentHover : Theme.Accent;
                stroke = fill;
                bottom = Enabled ? Theme.Blend(Color.Black, fill, Theme.Dark ? 0.14 : 0.25) : fill;
                text = !Enabled ? Theme.OnAccentDisabled : Down ? Theme.Blend(Theme.OnAccent, fill, 0.75) : Theme.OnAccent;
            }
            else
            {
                fill = !Enabled ? Theme.ControlDisabled : Down ? Theme.ControlPressed : Hover ? Theme.ControlHover : Theme.Control;
                stroke = Theme.ControlStroke;
                bottom = Enabled && !Down ? Theme.ControlStrokeBottom : stroke;
                text = !Enabled ? Theme.TextDisabled : Down ? Theme.TextSecondary : Theme.Text;
            }
            Theme.ControlBody(g, r, fill, stroke, bottom, ShowFocus);
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
            if (string.IsNullOrEmpty(Glyph))
            {
                TextRenderer.DrawText(g, Text, Font, r, text, flags | TextFormatFlags.HorizontalCenter);
                return;
            }
            int icon = Theme.S(16), gap = Theme.S(8);
            int tw = TextRenderer.MeasureText(g, Text, Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
            int total = icon + (Text.Length > 0 ? gap + tw : 0);
            int x = Math.Max(Theme.S(8), (Width - total) / 2);
            Theme.Glyph(g, Glyph, Theme.Icon16, new Rectangle(x, 0, icon, Height), text);
            if (Text.Length > 0)
                TextRenderer.DrawText(g, Text, Font, new Rectangle(x + icon + gap, 0, Width - x - icon - gap - Theme.S(4), Height), text, flags);
        }
    }

    /// <summary>A NavigationView item: icon and label; the selected one has a light fill and an accent pill.</summary>
    class NavItem : FluentControl
    {
        bool selected;
        public string Glyph { get; set; }

        public NavItem()
        {
            Size = new Size(200, 36);
        }

        public bool Selected { get { return selected; } set { if (selected != value) { selected = value; Invalidate(); } } }

        public void PerformClick() { if (Enabled) OnClick(EventArgs.Empty); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
                OnClick(EventArgs.Empty);
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = ClientRectangle;
            var fill = Down ? Theme.NavPressed : selected ? Theme.NavSelected : Hover ? Theme.NavHover : (Color?)null;
            if (fill.HasValue)
                Theme.Surface(g, r, Theme.ControlRadius, fill.Value, null);
            if (selected)
            {
                float h = Theme.S(16), w = Theme.S(3);
                Theme.Surface(g, new RectangleF(0, (Height - h) / 2f, w + 1, h + 1), Theme.ControlRadius > 0 ? w / 2 + 0.5f : 0,
                              Theme.HighContrast ? Theme.Text : Theme.Accent, null);
            }
            var ink = Down ? Theme.TextSecondary : Theme.Text;
            Theme.Glyph(g, Glyph ?? "", Theme.Icon16, new Rectangle(Theme.S(12), 0, Theme.S(20), Height), ink);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(Theme.S(44), 0, Width - Theme.S(48), Height), ink,
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            if (ShowFocus)
                Theme.FocusRing(g, r);
        }
    }

    /// <summary>A value on its way to another: fast at first, then slowing down, as controls move in Windows 11.
    /// The time runs from the first frame, so work done at the start doesn't cut the motion short.</summary>
    struct Motion
    {
        float from, to;
        int length;
        System.Diagnostics.Stopwatch clock;
        bool moving;

        public float Value { get; private set; }
        public bool Done { get { return !moving; } }

        public void Go(float target, int milliseconds)
        {
            if (target == (moving ? to : Value))
                return;
            from = Value;
            to = target;
            length = milliseconds;
            clock = null;
            moving = true;
        }

        public void Finish()
        {
            if (moving)
                Value = to;
            moving = false;
        }

        public void Step()
        {
            if (!moving)
                return;
            if (clock == null)
                clock = System.Diagnostics.Stopwatch.StartNew();
            float left = 1 - clock.ElapsedMilliseconds / (float)length;
            if (left <= 0)
                Finish();
            else
                Value = to + (from - to) * left * left * left;
        }

        public static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }
    }

    /// <summary>The WinUI toggle switch, with its On / Off word to the left as in Windows Settings.</summary>
    class ToggleSwitch : CheckBox
    {
        bool hover, pressed;
        Motion at, size;        // the knob: 0 off to 1 on, and 0 at rest, 1 under the pointer, 2 pressed
        Timer frames;

        /// <summary>The knob has arrived after a change. Work that would make it stutter belongs here.</summary>
        public event EventHandler Settled;

        /// <summary>The text to the left of the switch, in place of On / Off.</summary>
        public string Word { get; set; }
        /// <summary>Paints what is behind a switch on the dark header. The switch is then white.</summary>
        public Action<Graphics> Backdrop { get; set; }

        public ToggleSwitch()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.SupportsTransparentBackColor, true);
            // ButtonBase paints "opaque" (no background pass): without this the card is never painted under the switch
            SetStyle(ControlStyles.Opaque, false);
            AutoSize = false;
            BackColor = Color.Transparent;
            Font = Theme.Body;
            Size = new Size(96, 32);
            Theme.Changed += Invalidate;
        }

        protected override void OnCheckedChanged(EventArgs e)
        {
            base.OnCheckedChanged(e);
            at.Go(Checked ? 1 : 0, 200);
            settling = true;
            Animate();
        }

        bool settling;

        /// <summary>Runs the motions frame by frame. Without a visible window, or with Windows' animation effects off,
        /// they jump to their end.</summary>
        void Animate()
        {
            if (Visible && IsHandleCreated && Theme.Animations)
            {
                if (frames == null)
                {
                    frames = new Timer { Interval = 10 };
                    frames.Tick += (o, e) => Step();
                }
                frames.Start();
            }
            else
            {
                at.Finish();
                size.Finish();
                Step();
            }
        }

        void Step()
        {
            at.Step();
            size.Step();
            Invalidate();
            if (at.Done && size.Done && frames != null)
                frames.Stop();
            if (at.Done && settling)
            {
                settling = false;
                if (Settled != null)
                {
                    Update();
                    Settled(this, EventArgs.Empty);
                }
            }
        }

        void SizeKnob() { size.Go(pressed ? 2 : hover ? 1 : 0, 120); Animate(); }

        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnMouseEnter(EventArgs e) { hover = true; SizeKnob(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = pressed = false; SizeKnob(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            Theme.FocusVisible = false;
            pressed = e.Button == MouseButtons.Left;
            SizeKnob();
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; SizeKnob(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            Theme.FocusVisible = true;
            if (e.KeyCode == Keys.Left) Checked = false;
            if (e.KeyCode == Keys.Right) Checked = true;
            Invalidate();
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            bool dark = Backdrop != null && !Theme.HighContrast;
            if (Backdrop != null)
                Backdrop(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float w = Theme.S(40), h = Theme.S(20);
            var track = new RectangleF(Width - w - Theme.S(2), (Height - h) / 2f, w, h);
            float rad = h / 2f;
            Color on, off, knobOn, knobOff;
            Color stroke;
            if (dark)
            {
                var white = hover ? Color.White : Color.FromArgb(230, 230, 230);
                on = knobOff = white;
                off = Color.FromArgb(hover ? 60 : 40, 255, 255, 255);
                stroke = Color.FromArgb(170, 170, 170);
                knobOn = Color.FromArgb(24, 24, 24);
            }
            else
            {
                on = !Enabled ? Theme.AccentDisabled : hover ? Theme.AccentHover : Theme.Accent;
                off = hover && Enabled ? Theme.CardLit : Theme.SwitchOff;
                stroke = Enabled ? Theme.StrongStroke : Theme.TextDisabled;
                knobOn = Enabled ? Theme.OnAccent : Theme.OnAccentDisabled;
                knobOff = Enabled ? Theme.TextSecondary : Theme.TextDisabled;
            }
            // the colors fade into each other while the knob moves
            float p = at.Value, s = Enabled ? size.Value : 0;
            if (p < 1)
                Theme.Surface(g, track, rad, off, stroke);
            if (p > 0)
                Theme.Surface(g, track, rad, Color.FromArgb((int)(on.A * p), on), null);
            // 12 px at rest, 14 under the pointer, and 17 wide while pressed, toward the middle
            float press = Math.Max(0, s - 1), unit = Theme.S(100) / 100f;
            float kh = (12 + 2 * Math.Min(1, s)) * unit, kw = kh + 3 * press * unit;
            float inset = (10 + 1.5f * press) * unit;
            float kx = track.X + inset + p * (track.Width - 2 * inset) - kw / 2;
            Theme.Surface(g, new RectangleF(kx - 0.5f, track.Y + (h - kh - 1) / 2f, kw + 1, kh + 1), kh / 2f, Motion.Mix(knobOff, knobOn, p), null);
            if (Focused && Theme.FocusVisible)
                Theme.FocusRing(g, Rectangle.Round(new RectangleF(track.X - Theme.S(3), track.Y - Theme.S(3), w + Theme.S(6), h + Theme.S(6))));
            var word = Word ?? (Checked ? T.Get("tg_on") : T.Get("tg_off"));
            TextRenderer.DrawText(g, word, Font, new Rectangle(0, 0, (int)track.X - Theme.S(12), Height),
                dark ? Color.White : Enabled ? Theme.Text : Theme.TextDisabled,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        protected override void Dispose(bool disposing)
        {
            Theme.Changed -= Invalidate;
            if (disposing && frames != null)
                frames.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>The Fluent check box (setup options).</summary>
    class FluentCheck : CheckBox
    {
        bool hover;

        public FluentCheck()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.SupportsTransparentBackColor, true);
            SetStyle(ControlStyles.Opaque, false);
            AutoSize = false;
            BackColor = Color.Transparent;
            Font = Theme.Body;
            Theme.Changed += Invalidate;
        }

        int Box { get { return Theme.S(20); } }

        // the size follows the (already DPI-sized) font; DPI scaling must only move the box
        protected override void ScaleControl(SizeF factor, BoundsSpecified specified)
        {
            base.ScaleControl(factor, specified & BoundsSpecified.Location);
        }

        protected override void OnTextChanged(EventArgs e) { FitSize(); base.OnTextChanged(e); }
        protected override void OnFontChanged(EventArgs e) { FitSize(); base.OnFontChanged(e); }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { Theme.FocusVisible = false; base.OnMouseDown(e); }
        protected override void OnKeyDown(KeyEventArgs e) { Theme.FocusVisible = true; Invalidate(); base.OnKeyDown(e); }
        protected override void OnCheckedChanged(EventArgs e) { Invalidate(); base.OnCheckedChanged(e); }

        void FitSize()
        {
            var t = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPrefix);
            Size = new Size(Box + Theme.S(8) + t.Width + Theme.S(6), Math.Max(Box, t.Height) + Theme.S(10));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var box = new Rectangle(Theme.S(2), (Height - Box) / 2, Box, Box);
            Theme.CheckBox(g, box, Checked, Enabled, hover);
            if (Focused && Theme.FocusVisible)
                Theme.FocusRing(g, new Rectangle(0, box.Y - Theme.S(2), Width, Box + Theme.S(4)));
            TextRenderer.DrawText(g, Text, Font, new Rectangle(box.Right + Theme.S(8), 0, Width - box.Right - Theme.S(8), Height),
                Enabled ? Theme.Text : Theme.TextDisabled, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        protected override void Dispose(bool disposing)
        {
            Theme.Changed -= Invalidate;
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// The WinUI combo box: a control body with the chosen item and a chevron; click, Enter or F4 opens the list,
    /// the arrow keys step through it.
    /// </summary>
    class FluentCombo : FluentControl
    {
        public readonly List<object> Items = new List<object>();
        int index = -1;
        public event EventHandler SelectedIndexChanged;

        public FluentCombo()
        {
            Size = new Size(260, 32);
        }

        public int SelectedIndex
        {
            get { return index; }
            set
            {
                int v = Items.Count == 0 ? -1 : Math.Max(-1, Math.Min(Items.Count - 1, value));
                if (v == index)
                    return;
                index = v;
                Invalidate();
                if (SelectedIndexChanged != null)
                    SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        public object SelectedItem
        {
            get { return index >= 0 && index < Items.Count ? Items[index] : null; }
            set { SelectedIndex = Items.IndexOf(value); }
        }

        protected override bool IsInputKey(Keys k)
        {
            return k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down || base.IsInputKey(k);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Up) { Step(-1); e.Handled = true; }
            else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Down) { Step(1); e.Handled = true; }
            else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space || e.KeyCode == Keys.F4) { Open(); e.Handled = true; }
            base.OnKeyDown(e);
        }

        public void Step(int d)
        {
            if (Enabled && Items.Count > 0)
                SelectedIndex = Math.Max(0, Math.Min(Items.Count - 1, index + d));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                Focus();
                Down = false;
                Open();
            }
        }

        public void Open()
        {
            if (!Enabled || Items.Count == 0)
                return;
            int itemH = Theme.S(36), pad = Theme.S(4);
            var list = new ListBox
            {
                BorderStyle = BorderStyle.None,
                DrawMode = DrawMode.OwnerDrawFixed,
                Font = Font,
                ItemHeight = itemH,
                BackColor = Theme.Flyout,
                ForeColor = Theme.Text,
                IntegralHeight = false,
            };
            foreach (var item in Items)
                list.Items.Add(item);
            list.SelectedIndex = index;
            int hot = index;
            list.Size = new Size(Width, Math.Min(Items.Count, 10) * itemH);
            list.DrawItem += (o, e) =>
            {
                if (e.Index < 0)
                    return;
                var g = e.Graphics;
                using (var b = new SolidBrush(Theme.Flyout))
                    g.FillRectangle(b, e.Bounds);
                bool sel = e.Index == index, isHot = e.Index == hot;
                var cell = new Rectangle(e.Bounds.X + pad, e.Bounds.Y + Theme.S(2), e.Bounds.Width - 2 * pad, e.Bounds.Height - Theme.S(4));
                if (sel || isHot)
                    Theme.Surface(g, cell, Theme.ControlRadius, isHot && !sel ? Theme.NavHover : Theme.NavSelected, null);
                if (sel)
                {
                    float h = Theme.S(16), w = Theme.S(3);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    Theme.Surface(g, new RectangleF(cell.X, cell.Y + (cell.Height - h) / 2f, w + 1, h + 1), Theme.ControlRadius > 0 ? w / 2 + 0.5f : 0, Theme.Accent, null);
                }
                TextRenderer.DrawText(g, list.Items[e.Index].ToString(), Font,
                    new Rectangle(cell.X + Theme.S(12), cell.Y, cell.Width - Theme.S(16), cell.Height),
                    Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                if (isHot && Theme.FocusVisible)
                    Theme.FocusRing(g, cell);
            };
            var frame = new Panel { Padding = new Padding(1, pad, 1, pad), BackColor = Theme.Flyout, Size = new Size(list.Width + 2, list.Height + 2 * pad) };
            frame.Paint += (o, e) =>
            {
                using (var p = new Pen(Theme.FlyoutStroke))
                    e.Graphics.DrawRectangle(p, 0, 0, frame.Width - 1, frame.Height - 1);
            };
            list.Dock = DockStyle.Fill;
            frame.Controls.Add(list);
            var host = new ToolStripControlHost(frame) { Margin = Padding.Empty, Padding = Padding.Empty, AutoSize = false, Size = frame.Size };
            var drop = new ToolStripDropDown { Padding = Padding.Empty, AutoClose = true, DropShadowEnabled = true };
            drop.Items.Add(host);
            list.HandleCreated += (o, e) => Theme.StyleScrollBars(list);
            list.MouseMove += (o, e) =>
            {
                int i = list.IndexFromPoint(e.Location);
                if (i >= 0 && i != hot)
                {
                    hot = i;
                    Theme.FocusVisible = false;
                    list.Invalidate();
                }
            };
            list.MouseClick += (o, e) =>
            {
                int i = list.IndexFromPoint(e.Location);
                drop.Close();
                if (i >= 0)
                    SelectedIndex = i;
            };
            list.KeyDown += (o, e) =>
            {
                if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
                {
                    hot = Math.Max(0, Math.Min(Items.Count - 1, hot + (e.KeyCode == Keys.Down ? 1 : -1)));
                    list.SelectedIndex = hot;
                    Theme.FocusVisible = true;
                    list.Invalidate();
                    e.Handled = true;
                }
                else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
                {
                    drop.Close();
                    if (hot >= 0)
                        SelectedIndex = hot;
                    e.Handled = true;
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    drop.Close();
                    e.Handled = true;
                }
            };
            drop.Opened += (o, e) => Theme.RoundPopup(drop.Handle);
            drop.Closed += (o, e) => BeginInvoke(new Action(() => { drop.Dispose(); if (!IsDisposed) Focus(); }));
            drop.Show(this, new Point(0, Height + Theme.S(2)));
            list.Focus();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = ClientRectangle;
            var fill = !Enabled ? Theme.ControlDisabled : Down ? Theme.ControlPressed : Hover ? Theme.ControlHover : Theme.Control;
            Theme.ControlBody(g, r, fill, Theme.ControlStroke, Enabled ? Theme.ControlStrokeBottom : Theme.ControlStroke, ShowFocus);
            var ink = Enabled ? Theme.Text : Theme.TextDisabled;
            int chev = Theme.S(12);
            Theme.Glyph(g, Theme.GlyphChevronDown, Theme.Icon12, new Rectangle(Width - chev - Theme.S(12), 0, chev, Height), Enabled ? Theme.TextSecondary : Theme.TextDisabled);
            var item = SelectedItem;
            if (item != null)
                TextRenderer.DrawText(g, item.ToString(), Font, new Rectangle(Theme.S(12), 0, Width - chev - Theme.S(32), Height),
                    ink, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }
    }

    /// <summary>The WinUI slider: a thin track filled with the accent colour and a round thumb with an accent core.</summary>
    class FluentSlider : FluentControl
    {
        int value, minimum, maximum = 100;
        bool dragging;
        public event EventHandler ValueChanged;

        public FluentSlider()
        {
            Size = new Size(240, 32);
        }

        public int Minimum { get { return minimum; } set { minimum = value; Value = this.value; } }
        public int Maximum { get { return maximum; } set { maximum = value; Value = this.value; } }

        public int Value
        {
            get { return value; }
            set
            {
                int v = Math.Max(minimum, Math.Min(maximum, value));
                if (v == this.value)
                    return;
                this.value = v;
                Invalidate();
                if (ValueChanged != null)
                    ValueChanged(this, EventArgs.Empty);
            }
        }

        int Track0 { get { return Theme.S(12); } }
        int Track1 { get { return Width - Theme.S(12) - 1; } }

        void SetFromX(int x)
        {
            float t = (float)(x - Track0) / Math.Max(1, Track1 - Track0);
            Value = minimum + (int)Math.Round(t * (maximum - minimum));
        }

        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); dragging = true; SetFromX(e.X); }
        protected override void OnMouseMove(MouseEventArgs e) { if (dragging) SetFromX(e.X); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { dragging = false; base.OnMouseUp(e); }

        protected override bool IsInputKey(Keys k)
        {
            return k == Keys.Left || k == Keys.Right || base.IsInputKey(k);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left) Value--;
            if (e.KeyCode == Keys.Right) Value++;
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float cy = Height / 2f, th = Theme.S(4);
            float t = maximum == minimum ? 0 : (float)(value - minimum) / (maximum - minimum);
            float x = Track0 + t * (Track1 - Track0);
            var track = new RectangleF(Track0, cy - th / 2, Track1 - Track0, th);
            Theme.Surface(g, track, th / 2, Enabled ? Theme.StrongStroke : Theme.TextDisabled, null);
            if (x - Track0 > 1)
                Theme.Surface(g, new RectangleF(Track0, track.Y, x - Track0, th), th / 2, Enabled ? Theme.Accent : Theme.AccentDisabled, null);
            float k = Theme.S(20);
            var thumb = new RectangleF(x - k / 2, cy - k / 2, k, k);
            using (var b = new SolidBrush(Theme.Thumb))
                g.FillEllipse(b, thumb);
            using (var p = new Pen(Theme.ControlStroke))
                g.DrawEllipse(p, thumb);
            float core = Theme.S(!Enabled ? 12 : Down || dragging ? 10 : Hover ? 14 : 12);
            using (var b = new SolidBrush(Enabled ? Theme.Accent : Theme.AccentDisabled))
                g.FillEllipse(b, x - core / 2, cy - core / 2, core, core);
            if (ShowFocus)
                Theme.FocusRing(g, ClientRectangle);
        }
    }

    /// <summary>
    /// The WinUI text box: a TextBox without its own border inside a control body; the bottom edge turns into an
    /// accent line while it has the focus. Multiline makes a read-only text area (mod details, setup log).
    /// </summary>
    class TextField : FluentControl
    {
        public readonly TextBox Box = new TextBox();
        readonly bool multiline;

        public TextField(bool multiline = false)
        {
            this.multiline = multiline;
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            Box.BorderStyle = BorderStyle.None;
            Box.Font = Theme.Body;
            if (multiline)
            {
                Box.Multiline = true;
                Box.ReadOnly = true;
                Box.WordWrap = true;
                Box.ScrollBars = ScrollBars.Vertical;
                Box.TabStop = false;
            }
            Box.GotFocus += (o, e) => { Restyle(); Invalidate(); };
            Box.LostFocus += (o, e) => { Restyle(); Invalidate(); };
            Box.HandleCreated += (o, e) => Theme.StyleScrollBars(Box);
            Controls.Add(Box);
            Size = new Size(200, 32);
            Theme.Changed += Restyle;
            Restyle();
        }

        public override string Text { get { return Box.Text; } set { Box.Text = value; } }

        public Color TextColor { set { Box.ForeColor = value; } }

        void Restyle()
        {
            Box.BackColor = multiline ? Theme.Card : Box.Focused ? Theme.InputActive : Theme.Control;
            Box.ForeColor = Theme.Text;
            Theme.StyleScrollBars(Box);
        }

        protected override void OnFontChanged(EventArgs e) { Box.Font = Font; base.OnFontChanged(e); }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (multiline)
                Box.Bounds = new Rectangle(Theme.S(12), Theme.S(8), Width - Theme.S(16), Height - Theme.S(16));
            else
                Box.Bounds = new Rectangle(Theme.S(10), (Height - Box.Height) / 2, Width - Theme.S(20), Box.Height);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = ClientRectangle;
            if (multiline)
            {
                Theme.Surface(g, r, Theme.ControlRadius, Theme.Card, Theme.CardStroke);
                return;
            }
            bool focus = Box.Focused;
            var fill = !Enabled ? Theme.ControlDisabled : focus ? Theme.InputActive : Hover ? Theme.ControlHover : Theme.Control;
            Theme.ControlBody(g, r, fill, Theme.ControlStroke, Theme.ControlStroke, false);
            var sm = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.None;
            float rad = Theme.ControlRadius;
            int lw = focus ? Math.Max(2, Theme.S(2)) : 1;
            using (var b = new SolidBrush(focus ? Theme.Accent : Enabled ? Theme.StrongStroke : Theme.ControlStroke))
                g.FillRectangle(b, rad / 2, Height - lw, Width - rad, lw);
            g.SmoothingMode = sm;
        }

        protected override void Dispose(bool disposing)
        {
            Theme.Changed -= Restyle;
            base.Dispose(disposing);
        }
    }

    enum Severity { Info, Success, Warning, Error }

    /// <summary>The WinUI InfoBar: a tinted strip with a status icon and a message.</summary>
    class InfoBar : FluentControl
    {
        Severity severity;

        public InfoBar()
        {
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            Size = new Size(400, 48);
        }

        public Severity Severity { get { return severity; } set { severity = value; Invalidate(); } }

        /// <summary>Height for the current text at the current width.</summary>
        public int Fit()
        {
            int tw = Width - Theme.S(56);
            var sz = TextRenderer.MeasureText(Text, Font, new Size(Math.Max(10, tw), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            Height = Math.Max(Theme.S(48), sz.Height + Theme.S(28));
            return Height;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Color back, icon;
            string glyph;
            switch (severity)
            {
                case Severity.Success: back = Theme.GoodBack; icon = Theme.Good; glyph = Theme.GlyphCompleted; break;
                case Severity.Warning: back = Theme.WarnBack; icon = Theme.Warn; glyph = Theme.GlyphWarning; break;
                case Severity.Error: back = Theme.BadBack; icon = Theme.Bad; glyph = Theme.GlyphError; break;
                default: back = Theme.InfoBack; icon = Theme.Accent; glyph = Theme.GlyphInfo; break;
            }
            Theme.Surface(g, ClientRectangle, Theme.ControlRadius, back, Theme.CardStroke);
            Theme.Glyph(g, glyph, Theme.Icon16, new Rectangle(Theme.S(16), Theme.S(14), Theme.S(18), Theme.S(20)), icon);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(Theme.S(46), Theme.S(14), Width - Theme.S(56), Height - Theme.S(20)),
                Theme.Text, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>Controller button symbols, drawn flat: Xbox face buttons in their colours or PlayStation symbols.</summary>
    class GlyphIcon : Control
    {
        string[] keys = new string[0];
        string kind = "xbox";

        public GlyphIcon()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Theme.Changed += Invalidate;
        }

        public string[] Keys { get { return keys; } set { keys = value ?? new string[0]; FitWidth(); Invalidate(); } }
        public string Kind { get { return kind; } set { if (kind != value) { kind = value; FitWidth(); Invalidate(); } } }

        static readonly Dictionary<string, string[]> Words = new Dictionary<string, string[]>
        {
            // key: xbox word, playstation word
            { "lb", new[] { "LB", "L1" } }, { "rb", new[] { "RB", "R1" } },
            { "start", new[] { "Menu", "Options" } }, { "back", new[] { "View", "Share" } },
        };

        static bool Round(string key) { return key == "a" || key == "b" || key == "x" || key == "y"; }

        Font WordFont(float h) { return new Font(Theme.BodyStrong.FontFamily, Math.Max(6f, h * 0.46f), FontStyle.Regular, GraphicsUnit.Pixel); }

        float KeyWidth(string key, float h)
        {
            if (Round(key))
                return h;
            using (var f = WordFont(h))
                return TextRenderer.MeasureText(Words[key][kind == "ps" ? 1 : 0], f).Width + h * 0.4f;
        }

        void FitWidth()
        {
            if (Height <= 0)
                return;
            float w = 0, gap = Height * 0.2f;
            foreach (var k in keys)
                w += KeyWidth(k, Height) + gap;
            Width = Math.Max(1, (int)Math.Ceiling(w - gap) + 1);
        }

        public void Refit() { FitWidth(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float h = Height - 1, x = 0, gap = Height * 0.2f;
            foreach (var key in keys)
            {
                float w = KeyWidth(key, h);
                Draw(g, key, new RectangleF(x, 0, w, h));
                x += w + gap;
            }
        }

        void Draw(Graphics g, string key, RectangleF r)
        {
            bool ps = kind == "ps";
            var chip = Theme.Dark ? Theme.Hex(0x3A3A3A) : Theme.Hex(0x5A5A5A);
            if (!Round(key))
            {
                var pill = new RectangleF(r.X, r.Y + r.Height * 0.1f, r.Width, r.Height * 0.8f);
                Theme.Surface(g, pill, pill.Height / 2f, chip, null);
                using (var f = WordFont(r.Height))
                    TextRenderer.DrawText(g, Words[key][ps ? 1 : 0], f, Rectangle.Round(pill), Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                return;
            }
            if (!ps)
            {
                var c = key == "a" ? Theme.Hex(0x3C9B3C) : key == "b" ? Theme.Hex(0xD0393E) : key == "x" ? Theme.Hex(0x2F6FD6) : Theme.Hex(0xE0A800);
                using (var b = new SolidBrush(c))
                    g.FillEllipse(b, r);
                using (var f = new Font(Theme.BodyStrong.FontFamily, r.Height * 0.55f, FontStyle.Bold, GraphicsUnit.Pixel))
                    TextRenderer.DrawText(g, key.ToUpperInvariant(), f, Rectangle.Round(r), Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                return;
            }
            using (var b = new SolidBrush(chip))
                g.FillEllipse(b, r);
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, s = r.Height * 0.2f;
            using (var p = new Pen(Color.White, Math.Max(1.4f, r.Height * 0.09f)))
            {
                p.StartCap = p.EndCap = LineCap.Round;
                if (key == "a") { p.Color = Color.FromArgb(150, 190, 255); g.DrawLine(p, cx - s, cy - s, cx + s, cy + s); g.DrawLine(p, cx - s, cy + s, cx + s, cy - s); }
                else if (key == "b") { p.Color = Color.FromArgb(255, 120, 120); g.DrawEllipse(p, cx - s, cy - s, 2 * s, 2 * s); }
                else if (key == "x") { p.Color = Color.FromArgb(255, 160, 215); g.DrawRectangle(p, cx - s, cy - s, 2 * s, 2 * s); }
                else { p.Color = Color.FromArgb(90, 230, 180); g.DrawPolygon(p, new[] { new PointF(cx, cy - s * 1.1f), new PointF(cx + s * 1.1f, cy + s * 0.8f), new PointF(cx - s * 1.1f, cy + s * 0.8f) }); }
            }
        }

        protected override void Dispose(bool disposing)
        {
            Theme.Changed -= Invalidate;
            base.Dispose(disposing);
        }
    }

    /// <summary>Panel that paints without flicker.</summary>
    class DoubleBufferedPanel : Panel
    {
        public DoubleBufferedPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
        }
    }

    /// <summary>Image scaled with high-quality bicubic filtering (PictureBox scales crudely).</summary>
    class ImageBox : Control
    {
        readonly Image image;

        public ImageBox(Image image)
        {
            this.image = image;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            using (var b = new SolidBrush(BackColor))
                g.FillRectangle(b, ClientRectangle);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float scale = Math.Min((float)Width / image.Width, (float)Height / image.Height);
            float w = image.Width * scale, h = image.Height * scale;
            g.DrawImage(image, (Width - w) / 2, (Height - h) / 2, w, h);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                image.Dispose();
            base.Dispose(disposing);
        }
    }
}
