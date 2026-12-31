// MIT License - Copyright (c) 2026 Corey Willis
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CoCHD
{
    public static class Theme
    {
        public static bool Dark { get; private set; }
        public static bool HighContrast { get; set; }
        public static bool FocusVisible { get; set; }
        public static event Action Changed;

        public static float Scale = 1f;
        public static int OverlayRadius { get { return S(8); } }

        // Active palette (defaults to Dark matching the polished launcher theme)
        public static Color Window = Hex(0x1B1B1E);
        public static Color CardLit = Hex(0x252529);
        public static Color Control = Hex(0x2E2E34);
        public static Color ControlStroke = Hex(0x3F3F47);
        public static Color StrongStroke = Hex(0x63636E);
        public static Color SwitchOff = Hex(0x383840);
        public static Color Accent = Hex(0xDF52E8);
        public static Color AccentHover = Hex(0xEA72F2);
        public static Color OnAccent = Hex(0x140A16);
        public static Color Text = Hex(0xF5F5F7);
        public static Color TextSecondary = Hex(0xB4B4BC);
        public static Color TextDisabled = Hex(0x6E6E78);
        public static Color Good = Hex(0x4ADE80);
        public static Color GoodBg = Hex(0x3B3E1D);
        public static Color GoodBorder = Hex(0x5B602C);
        public static Color Warn = Hex(0xFBBF24);
        public static Color WarnBg = Hex(0x3A2F14);
        public static Color WarnBorder = Hex(0x6B541F);
        public static Color Bad = Hex(0xF87171);
        public static Color BadBg = Hex(0x3D1D20);
        public static Color BadBorder = Hex(0x6E3238);
        public static Color HeroStart = Hex(0x2C1333);
        public static Color HeroEnd = Hex(0x0B0B0D);
        public static Color HeroBorder = Hex(0x3A2342);
        public static Color HeroKicker = Hex(0xDFC4E8);
        public static Color HeroMeta = Hex(0xC9B8CF);

        public static Font HeroKickerFont = new Font("Segoe UI", 10f, FontStyle.Bold, GraphicsUnit.Pixel);
        public static Font HeroTitleFont = new Font("Segoe UI", 28f, FontStyle.Bold, GraphicsUnit.Pixel);
        public static Font HeroSubFont = new Font("Segoe UI", 13f, FontStyle.Regular, GraphicsUnit.Pixel);
        public static Font Title = new Font("Segoe UI", 22f, FontStyle.Bold, GraphicsUnit.Pixel);
        public static Font Subtitle = new Font("Segoe UI", 15f, FontStyle.Bold, GraphicsUnit.Pixel);
        public static Font BodyStrong = new Font("Segoe UI", 13f, FontStyle.Bold, GraphicsUnit.Pixel);
        public static Font Body = new Font("Segoe UI", 13f, FontStyle.Regular, GraphicsUnit.Pixel);
        public static Font Caption = new Font("Segoe UI", 11.5f, FontStyle.Regular, GraphicsUnit.Pixel);
        public static Font Mono = new Font("Consolas", 11.5f, FontStyle.Regular, GraphicsUnit.Pixel);
        static readonly string IconFamily = ResolveIconFamily();
        public static Font IconsFont = new Font(IconFamily, 14f, FontStyle.Regular, GraphicsUnit.Pixel);
        public static Font Icons(float size) { return MakeFont(IconFamily, size, FontStyle.Regular); }
        public static Font Icon16 = new Font(IconFamily, 16f, FontStyle.Regular, GraphicsUnit.Pixel);

        static string ResolveIconFamily()
        {
            try
            {
                using (var installed = new InstalledFontCollection())
                {
                    foreach (var ff in installed.Families)
                        if (string.Equals(ff.Name, "Segoe Fluent Icons", StringComparison.OrdinalIgnoreCase))
                            return "Segoe Fluent Icons";
                }
            }
            catch (Exception) { }
            return "Segoe MDL2 Assets";
        }

        // Segoe MDL2 Assets glyph strings
        public const string GlyphBright = "\uE706";
        public const string GlyphCaptions = "\uE7F0";
        public const string GlyphCheck = "\uE73E";
        public const string GlyphCode = "\uE943";
        public const string GlyphColor = "\uE790";
        public const string GlyphCompleted = "\uE930";
        public const string GlyphDelete = "\uE74D";
        public const string GlyphDocument = "\uE8A5";
        public const string GlyphDown = "\uE74B";
        public const string GlyphError = "\uEA39";
        public const string GlyphEye = "\uE7B3";
        public const string GlyphFilter = "\uE71C";
        public const string GlyphFolder = "\uE8B7";
        public const string GlyphFontSize = "\uE8E9";
        public const string GlyphGame = "\uE7FC";
        public const string GlyphGamepad = "\uE7FC";
        public const string GlyphImport = "\uE8B5";
        public const string GlyphInfo = "\uE946";
        public const string GlyphLink = "\uE71B";
        public const string GlyphOpen = "\uE8A7";
        public const string GlyphPerson = "\uE77B";
        public const string GlyphPuzzle = "\uEA86";
        public const string GlyphRefresh = "\uE72C";
        public const string GlyphShake = "\uE7C4";
        public const string GlyphSwap = "\uE8AB";
        public const string GlyphUp = "\uE74A";
        public const string GlyphWarning = "\uE7BA";

        static Theme()
        {
            Dark = true;
            RebuildFonts();
        }

        public static void SetDark(bool dark)
        {
            Dark = dark;
            if (dark)
            {
                Window = Hex(0x1B1B1E);
                CardLit = Hex(0x252529);
                Control = Hex(0x2E2E34);
                ControlStroke = Hex(0x3F3F47);
                StrongStroke = Hex(0x63636E);
                SwitchOff = Hex(0x383840);
                Accent = Hex(0xDF52E8);
                AccentHover = Hex(0xEA72F2);
                OnAccent = Hex(0x140A16);
                Text = Hex(0xF5F5F7);
                TextSecondary = Hex(0xB4B4BC);
                TextDisabled = Hex(0x6E6E78);
                Good = Hex(0x4ADE80);
                GoodBg = Hex(0x3B3E1D);
                GoodBorder = Hex(0x5B602C);
                Warn = Hex(0xFBBF24);
                WarnBg = Hex(0x3A2F14);
                WarnBorder = Hex(0x6B541F);
                Bad = Hex(0xF87171);
                BadBg = Hex(0x3D1D20);
                BadBorder = Hex(0x6E3238);
                HeroStart = Hex(0x2C1333);
                HeroEnd = Hex(0x0B0B0D);
                HeroBorder = Hex(0x3A2342);
                HeroKicker = Hex(0xDFC4E8);
                HeroMeta = Hex(0xC9B8CF);
            }
            else
            {
                Window = Hex(0xF3F3F5);
                CardLit = Hex(0xFFFFFF);
                Control = Hex(0xFFFFFF);
                ControlStroke = Hex(0xD4D4DC);
                StrongStroke = Hex(0xA6A6B2);
                SwitchOff = Hex(0xD4D4DC);
                Accent = Hex(0xA62BB0);
                AccentHover = Hex(0xBA3CC4);
                OnAccent = Color.White;
                Text = Hex(0x1C1C20);
                TextSecondary = Hex(0x595966);
                TextDisabled = Hex(0x9898A4);
                Good = Hex(0x15803D);
                GoodBg = Hex(0xE8F5E9);
                GoodBorder = Hex(0xA5D6A7);
                Warn = Hex(0xB45309);
                WarnBg = Hex(0xFEF3C7);
                WarnBorder = Hex(0xFCD34D);
                Bad = Hex(0xB91C1C);
                BadBg = Hex(0xFEE2E2);
                BadBorder = Hex(0xFCA5A5);
                HeroStart = Hex(0x4A1E56);
                HeroEnd = Hex(0x1A1021);
                HeroBorder = Hex(0x5C2C6B);
                HeroKicker = Hex(0xEEDBF4);
                HeroMeta = Hex(0xDCC7E3);
            }
            RaiseChanged();
        }

        public static void ScaleToDpi(Control root = null)
        {
            float dpi = 96f;
            try
            {
                if (root != null)
                {
                    using (var g = root.CreateGraphics()) dpi = g.DpiX;
                }
                else
                {
                    using (var g = Graphics.FromHwnd(IntPtr.Zero)) dpi = g.DpiX;
                }
            }
            catch (Exception) { }
            Scale = Math.Max(1f, Math.Min(2.5f, dpi / 96f));
            RebuildFonts();
        }

        static void RebuildFonts()
        {
            HeroKickerFont = MakeFont("Segoe UI", 11.5f, FontStyle.Regular);
            HeroTitleFont = MakeFont("Segoe UI", 28f, FontStyle.Bold);
            HeroSubFont = MakeFont("Segoe UI", 13.5f, FontStyle.Regular);
            Title = MakeFont("Segoe UI", 22f, FontStyle.Bold);
            Subtitle = MakeFont("Segoe UI", 14.5f, FontStyle.Bold);
            BodyStrong = MakeFont("Segoe UI", 13.5f, FontStyle.Bold);
            Body = MakeFont("Segoe UI", 13.5f, FontStyle.Regular);
            Caption = MakeFont("Segoe UI", 12f, FontStyle.Regular);
            Mono = MakeFont("Consolas", 12f, FontStyle.Regular);
            IconsFont = MakeFont(IconFamily, 14f, FontStyle.Regular);
            Icon16 = MakeFont(IconFamily, 16f, FontStyle.Regular);
        }

        static Font MakeFont(string family, float px, FontStyle style)
        {
            // Pixel units prevent Windows from double-scaling fonts on top of Theme.Scale
            return new Font(family, px * Scale, style, GraphicsUnit.Pixel);
        }

        public static void RaiseChanged()
        {
            var handler = Changed;
            if (handler != null) handler();
        }

        public static int S(int px) { return (int)Math.Round(px * Scale); }
        public static float S(float px) { return px * Scale; }

        public static Color Hex(int rgb)
        {
            return Color.FromArgb(255, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
        }

        public static Color Blend(Color a, Color b, double t)
        {
            if (t < 0) t = 0; else if (t > 1) t = 1;
            int r = (int)Math.Round(a.R + (b.R - a.R) * t);
            int g = (int)Math.Round(a.G + (b.G - a.G) * t);
            int bl = (int)Math.Round(a.B + (b.B - a.B) * t);
            return Color.FromArgb(255, r, g, bl);
        }

        public static Color SurfaceBehind(Control c)
        {
            Control p = c != null ? c.Parent : null;
            while (p != null)
            {
                var card = p as CardPanel;
                if (card != null)
                    return card.EffectiveFill;
                if (p.BackColor != Color.Transparent && !p.BackColor.IsEmpty)
                    return p.BackColor;
                p = p.Parent;
            }
            return Theme.Window;
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            float d = Math.Max(0.5f, Math.Min(radius * 2f, Math.Min(r.Width, r.Height)));
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void Surface(Graphics g, RectangleF r, float radius, Color fill, Color? border)
        {
            using (var p = Round(r, radius))
            {
                using (var b = new SolidBrush(fill)) g.FillPath(b, p);
                if (border.HasValue)
                {
                    using (var pen = new Pen(border.Value, 1f)) g.DrawPath(pen, p);
                }
            }
        }

        public static void FocusRing(Graphics g, Rectangle r)
        {
            if (!FocusVisible) return;
            var rf = new RectangleF(r.X + 1, r.Y + 1, Math.Max(1, r.Width - 3), Math.Max(1, r.Height - 3));
            using (var p = Round(rf, S(4)))
            using (var pen = new Pen(Accent, 2f))
                g.DrawPath(pen, p);
        }

        public static Label Label(string text, bool secondary = false)
        {
            return new Label
            {
                Text = text ?? "",
                AutoSize = true,
                Font = Body,
                ForeColor = secondary ? TextSecondary : Text,
                BackColor = Color.Transparent,
            };
        }

        public static Label Glyph(string glyph, Color? color = null, int size = 14)
        {
            return new Label
            {
                Text = glyph ?? "",
                AutoSize = true,
                Font = new Font("Segoe MDL2 Assets", size * Scale, FontStyle.Regular, GraphicsUnit.Pixel),
                ForeColor = color ?? Text,
                BackColor = Color.Transparent,
            };
        }

        public static InkLabel Label(string text, Font font, Ink ink = Ink.Default)
        {
            return new InkLabel
            {
                Text = text ?? "",
                AutoSize = true,
                Font = font ?? Body,
                Ink = ink,
            };
        }

        public static void Glyph(Graphics g, string glyph, Font font, Rectangle bounds, Color color)
        {
            TextRenderer.DrawText(g, glyph ?? "", font ?? IconsFont, bounds, color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        public static void CheckBox(Graphics g, Rectangle box, bool isChecked, bool enabled, bool focused)
        {
            var br = new RectangleF(box.X + 0.5f, box.Y + 0.5f, box.Width - 1f, box.Height - 1f);
            Color fill = !enabled ? SwitchOff : isChecked ? Accent : Control;
            Color border = !enabled ? ControlStroke : isChecked ? Accent : StrongStroke;
            Surface(g, br, S(4), fill, border);
            if (isChecked)
            {
                using (var pen = new Pen(OnAccent, S(2f)))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    g.DrawLines(pen, new[]
                    {
                        new PointF(br.X + br.Width * 0.22f, br.Y + br.Height * 0.52f),
                        new PointF(br.X + br.Width * 0.43f, br.Y + br.Height * 0.74f),
                        new PointF(br.X + br.Width * 0.78f, br.Y + br.Height * 0.28f),
                    });
                }
            }
            if (focused) FocusRing(g, box);
        }

        public static FluentButton Button(string text, bool primary = false, string glyph = null)
        {
            return new FluentButton { Text = text ?? "", Primary = primary, Glyph = glyph };
        }

        public static CheckBox CheckBox(string text, bool isChecked = false)
        {
            return new FluentCheckBox { Text = text ?? "", Checked = isChecked };
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        public static void StyleFrame(Form form)
        {
            if (form == null) return;
            form.BackColor = Window;
            form.ForeColor = Text;
            try
            {
                var appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (appIcon != null) form.Icon = appIcon;
            }
            catch (Exception) { }
            try
            {
                int dark = Dark ? 1 : 0;
                DwmSetWindowAttribute(form.Handle, 20, ref dark, sizeof(int));
            }
            catch (Exception) { }
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hwnd, string subAppName, string subIdList);

        public static void StyleScrollBars(Control control)
        {
            if (control == null) return;
            try
            {
                if (!control.IsHandleCreated) return;
                SetWindowTheme(control.Handle, Dark ? "DarkMode_Explorer" : "Explorer", null);
            }
            catch (Exception) { }
        }
    }

    public sealed class HeroBanner : Panel
    {
        public string Kicker = "CALL OF CTHULHU";
        public string Heading = "Dark Corners of the Earth";
        public string Meta = "";

        public HeroBanner()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = Theme.S(116);
        }

        public void PaintBackdrop(Graphics g, Control child)
        {
            if (child == null || Width <= 0 || Height <= 0) return;
            var full = new RectangleF(-child.Left, -child.Top, Math.Max(1, Width), Math.Max(1, Height));
            using (var br = new LinearGradientBrush(full, Theme.HeroStart, Theme.HeroEnd, LinearGradientMode.Horizontal))
                g.FillRectangle(br, child.ClientRectangle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Theme.SurfaceBehind(this));

            var r = new RectangleF(0.5f, 0.5f, Math.Max(1, Width - 1.5f), Math.Max(1, Height - 1.5f));
            using (var path = Theme.Round(r, Theme.S(10)))
            {
                using (var br = new LinearGradientBrush(r, Theme.HeroStart, Theme.HeroEnd, LinearGradientMode.Horizontal))
                    g.FillPath(br, path);
                using (var pen = new Pen(Theme.HeroBorder, 1f))
                    g.DrawPath(pen, path);
            }

            int x = Theme.S(26);
            int y = Theme.S(20);
            TextRenderer.DrawText(g, Kicker, Theme.HeroKickerFont, new Rectangle(x, y, Width - x * 2, Theme.S(18)), Theme.HeroKicker, TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, Heading, Theme.HeroTitleFont, new Rectangle(x, y + Theme.S(19), Width - x * 2, Theme.S(38)), Color.White, TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, Meta, Theme.HeroSubFont, new Rectangle(x, y + Theme.S(60), Width - x * 2, Theme.S(22)), Theme.HeroMeta, TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    public class CardPanel : Panel
    {
        public Color FillColor = Color.Empty;
        public Color BorderColor = Color.Empty;
        public int CornerRadius = 8;
        public bool FocusedCard;

        public CardPanel()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        public Color EffectiveFill
        {
            get
            {
                var fill = FillColor.IsEmpty ? Theme.CardLit : FillColor;
                return FocusedCard ? Theme.Blend(fill, Theme.Accent, 0.09) : fill;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.SurfaceBehind(this));
            var fill = EffectiveFill;
            var border = FocusedCard ? Theme.Accent : (BorderColor.IsEmpty ? Theme.ControlStroke : BorderColor);
            var r = new RectangleF(1f, 1f, Math.Max(1, Width - 2.5f), Math.Max(1, Height - 2.5f));
            using (var path = Theme.Round(r, Theme.S(CornerRadius)))
            {
                using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                using (var pen = new Pen(border, FocusedCard ? 2f : 1f)) g.DrawPath(pen, path);
            }
            if (FocusedCard)
            {
                var bar = new RectangleF(Theme.S(4), Theme.S(12), Theme.S(3), Math.Max(Theme.S(8), Height - Theme.S(24)));
                Theme.Surface(g, bar, Theme.S(2), Theme.Accent, null);
            }
        }
    }

    public enum StatusKind { Info, Good, Warn, Bad }

    public sealed class StatusBanner : CardPanel
    {
        public StatusKind Kind = StatusKind.Info;
        public string Message = "";

        public StatusBanner()
        {
            CornerRadius = 8;
        }

        public void SetStatus(StatusKind kind, string message)
        {
            Kind = kind;
            Message = message ?? "";
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Color bg = Theme.CardLit, border = Theme.ControlStroke, ink = Theme.TextSecondary;
            string glyph = Theme.GlyphInfo;
            if (Kind == StatusKind.Good) { bg = Theme.GoodBg; border = Theme.GoodBorder; ink = Theme.Good; glyph = Theme.GlyphCompleted; }
            else if (Kind == StatusKind.Warn) { bg = Theme.WarnBg; border = Theme.WarnBorder; ink = Theme.Warn; glyph = Theme.GlyphWarning; }
            else if (Kind == StatusKind.Bad) { bg = Theme.BadBg; border = Theme.BadBorder; ink = Theme.Bad; glyph = Theme.GlyphError; }

            FillColor = bg;
            BorderColor = border;
            base.OnPaint(e);

            var g = e.Graphics;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            int padX = Theme.S(18);
            int iconW = Theme.S(26);
            var iconRect = new Rectangle(padX, Theme.S(14), iconW, Height - Theme.S(28));
            TextRenderer.DrawText(g, glyph, Theme.Icon16, iconRect, ink, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            var textRect = new Rectangle(padX + iconW + Theme.S(6), Theme.S(10), Math.Max(10, Width - padX * 2 - iconW - Theme.S(6)), Math.Max(10, Height - Theme.S(20)));
            TextRenderer.DrawText(g, Message, Theme.Body, textRect, Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }
    }

    public sealed class FluentCheckBox : CheckBox
    {
        bool _hover;

        public FluentCheckBox()
        {
            AutoSize = false;
            Height = Theme.S(28);
            Width = Theme.S(320);
            Cursor = Cursors.Hand;
            Font = Theme.Body;
            ForeColor = Theme.Text;
            BackColor = Color.Transparent;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Theme.SurfaceBehind(this));

            int box = Theme.S(18);
            int by = (Height - box) / 2;
            var br = new RectangleF(1f, by, box, box);
            Color fill = Checked ? (_hover ? Theme.AccentHover : Theme.Accent) : (_hover ? Theme.Blend(Theme.Control, Color.White, 0.08) : Theme.Control);
            Color border = Checked ? fill : Theme.StrongStroke;
            Theme.Surface(g, br, Theme.S(4), fill, border);

            if (Checked)
            {
                using (var pen = new Pen(Theme.OnAccent, Theme.S(2f)))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    g.DrawLines(pen, new[]
                    {
                        new PointF(br.X + box * 0.22f, br.Y + box * 0.52f),
                        new PointF(br.X + box * 0.43f, br.Y + box * 0.74f),
                        new PointF(br.X + box * 0.78f, br.Y + box * 0.28f),
                    });
                }
            }

            var tr = new Rectangle(box + Theme.S(12), 0, Math.Max(10, Width - box - Theme.S(14)), Height);
            TextRenderer.DrawText(g, Text ?? "", Font, tr, Enabled ? Theme.Text : Theme.TextDisabled, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    public sealed class FluentProgressBar : Control
    {
        public int Maximum = 100;
        int _value;
        public int Value
        {
            get { return _value; }
            set { _value = Math.Max(0, Math.Min(Maximum, value)); Invalidate(); }
        }

        public FluentProgressBar()
        {
            Height = Theme.S(6);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.SurfaceBehind(this));
            var track = new RectangleF(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            Theme.Surface(g, track, track.Height / 2f, Theme.SwitchOff, null);
            if (_value > 0 && Maximum > 0)
            {
                float w = Math.Max(track.Height, track.Width * (_value / (float)Maximum));
                var fill = new RectangleF(0, 0, Math.Min(track.Width, w), track.Height);
                Theme.Surface(g, fill, fill.Height / 2f, Theme.Accent, null);
            }
        }
    }

    public class FluentButton : Button
    {
        public bool Primary { get; set; }
        public string Glyph { get; set; }
        public Func<Graphics, bool> Backdrop { get; set; }
        bool _hover;

        public FluentButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            Font = Theme.BodyStrong;
            Height = Theme.S(36);
            Padding = new Padding(Theme.S(14), 0, Theme.S(14), 0);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        public FluentButton Fit(int minWidth = 104)
        {
            int gw = string.IsNullOrEmpty(Glyph) ? 0 : Theme.S(24);
            int w = TextRenderer.MeasureText(Text ?? "", Font).Width + gw + Theme.S(34);
            Width = Math.Max(Theme.S(minWidth), w);
            return this;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            if (Backdrop == null || !Backdrop(g))
                g.Clear(Theme.SurfaceBehind(this));
            Color fill = !Enabled ? Theme.SwitchOff
                : Primary ? (_hover ? Theme.AccentHover : Theme.Accent)
                : (_hover ? Theme.Blend(Theme.Control, Color.White, 0.08) : Theme.Control);
            Color border = Primary ? fill : Theme.ControlStroke;
            Color ink = !Enabled ? Theme.TextDisabled : Primary ? Theme.OnAccent : Theme.Text;
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Theme.Surface(g, r, Theme.S(6), fill, border);

            if (!string.IsNullOrEmpty(Glyph))
            {
                int textW = TextRenderer.MeasureText(g, Text ?? "", Font, Size.Empty, TextFormatFlags.NoPadding).Width;
                int gw = Theme.S(20);
                int total = gw + Theme.S(6) + textW;
                int x = Math.Max(Theme.S(8), (Width - total) / 2);
                TextRenderer.DrawText(g, Glyph, Theme.IconsFont, new Rectangle(x, 0, gw, Height), ink, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, Text ?? "", Font, new Rectangle(x + gw + Theme.S(4), 0, Width - x - gw, Height), ink, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
            else
            {
                TextRenderer.DrawText(g, Text ?? "", Font, ClientRectangle, ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
            if (Focused) Theme.FocusRing(g, ClientRectangle);
        }
    }

    public class FluentCombo : FluentControl
    {
        public static FluentCombo ActiveDropDown { get; private set; }
        public readonly System.Collections.Generic.List<object> Items = new System.Collections.Generic.List<object>();
        int _index = -1;
        ToolStripDropDown _openDrop;
        ListBox _openList;
        int _openHot = -1;
        public event EventHandler SelectedIndexChanged;

        public FluentCombo()
        {
            Size = new Size(Theme.S(200), Theme.S(34));
            Font = Theme.Body;
            BackColor = Theme.Control;
            ForeColor = Theme.Text;
            Cursor = Cursors.Hand;
        }

        public bool DroppedDown
        {
            get { return _openDrop != null && !_openDrop.IsDisposed && _openDrop.Visible; }
            set { if (value) Open(); else Close(); }
        }

        public int SelectedIndex
        {
            get { return _index; }
            set
            {
                int v = Items.Count == 0 ? -1 : Math.Max(-1, Math.Min(Items.Count - 1, value));
                if (v == _index) return;
                _index = v;
                Invalidate();
                var h = SelectedIndexChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        public object SelectedItem
        {
            get { return _index >= 0 && _index < Items.Count ? Items[_index] : null; }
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
                SelectedIndex = Math.Max(0, Math.Min(Items.Count - 1, _index + d));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                Focus();
                Open();
            }
        }

        public void Close()
        {
            if (_openDrop != null && !_openDrop.IsDisposed)
                _openDrop.Close();
        }

        public void Open()
        {
            if (!Enabled || Items.Count == 0 || DroppedDown) return;
            int itemH = Theme.S(34), pad = Theme.S(4);
            Color flyout = Theme.Blend(Theme.Window, Theme.CardLit, 0.92);
            var list = new ListBox
            {
                BorderStyle = BorderStyle.None,
                DrawMode = DrawMode.OwnerDrawFixed,
                Font = Font,
                ItemHeight = itemH,
                BackColor = flyout,
                ForeColor = Theme.Text,
                IntegralHeight = false,
            };
            foreach (var item in Items)
                list.Items.Add(item);
            list.SelectedIndex = _index;
            _openList = list;
            _openHot = _index >= 0 ? _index : 0;
            ActiveDropDown = this;
            list.Size = new Size(Width, Math.Min(Items.Count, 10) * itemH);
            list.DrawItem += (o, e) =>
            {
                if (e.Index < 0) return;
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var b = new SolidBrush(flyout))
                    g.FillRectangle(b, e.Bounds);
                bool sel = e.Index == _index, isHot = e.Index == _openHot;
                var cell = new Rectangle(e.Bounds.X + pad, e.Bounds.Y + Theme.S(2), e.Bounds.Width - 2 * pad, e.Bounds.Height - Theme.S(4));
                if (sel || isHot)
                    Theme.Surface(g, cell, Theme.S(5), isHot && !sel ? Theme.Control : Theme.Blend(Theme.Control, Theme.Accent, 0.24), null);
                if (sel)
                {
                    float h = Theme.S(16), w = Theme.S(3);
                    Theme.Surface(g, new RectangleF(cell.X, cell.Y + (cell.Height - h) / 2f, w + 1, h + 1), Theme.S(2), Theme.Accent, null);
                }
                TextRenderer.DrawText(g, list.Items[e.Index].ToString(), Font,
                    new Rectangle(cell.X + Theme.S(12), cell.Y, Math.Max(1, cell.Width - Theme.S(16)), cell.Height),
                    Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                if (isHot && Theme.FocusVisible)
                    Theme.FocusRing(g, cell);
            };
            var frame = new Panel { Padding = new Padding(1, pad, 1, pad), BackColor = flyout, Size = new Size(list.Width + 2, list.Height + 2 * pad) };
            frame.Paint += (o, e) =>
            {
                using (var p = new Pen(Theme.StrongStroke))
                    e.Graphics.DrawRectangle(p, 0, 0, frame.Width - 1, frame.Height - 1);
            };
            list.Dock = DockStyle.Fill;
            frame.Controls.Add(list);
            var host = new ToolStripControlHost(frame) { Margin = Padding.Empty, Padding = Padding.Empty, AutoSize = false, Size = frame.Size };
            var drop = new ToolStripDropDown { Padding = Padding.Empty, AutoClose = true, DropShadowEnabled = true };
            drop.Items.Add(host);
            _openDrop = drop;
            list.HandleCreated += (o, e) => Theme.StyleScrollBars(list);
            list.MouseMove += (o, e) =>
            {
                int i = list.IndexFromPoint(e.Location);
                if (i >= 0 && i != _openHot) { _openHot = i; list.Invalidate(); }
            };
            list.MouseClick += (o, e) =>
            {
                int i = list.IndexFromPoint(e.Location);
                drop.Close();
                if (i >= 0) SelectedIndex = i;
            };
            list.KeyDown += (o, e) =>
            {
                if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
                {
                    _openHot = Math.Max(0, Math.Min(Items.Count - 1, _openHot + (e.KeyCode == Keys.Down ? 1 : -1)));
                    list.SelectedIndex = _openHot;
                    list.Invalidate();
                    e.Handled = true;
                }
                else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
                {
                    int pick = _openHot;
                    drop.Close();
                    if (pick >= 0) SelectedIndex = pick;
                    e.Handled = true;
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    drop.Close();
                    e.Handled = true;
                }
            };
            drop.Closed += (o, e) =>
            {
                _openDrop = null;
                _openList = null;
                _openHot = -1;
                if (ActiveDropDown == this) ActiveDropDown = null;
                if (!IsDisposed && IsHandleCreated)
                    BeginInvoke(new Action(() => { if (!drop.IsDisposed) drop.Dispose(); if (!IsDisposed) Focus(); }));
            };
            drop.Show(this, new Point(0, Height + Theme.S(2)));
            list.Focus();
        }

        public void MoveDropSelection(int delta)
        {
            if (_openList == null || _openList.IsDisposed || Items.Count == 0) return;
            int baseIdx = _openHot >= 0 ? _openHot : Math.Max(0, _index);
            _openHot = Math.Max(0, Math.Min(Items.Count - 1, baseIdx + delta));
            Theme.FocusVisible = true;
            _openList.SelectedIndex = _openHot;
            _openList.Invalidate();
        }

        public void ConfirmDropSelection()
        {
            int pick = _openHot >= 0 ? _openHot : _index;
            Close();
            if (pick >= 0 && pick < Items.Count)
                SelectedIndex = pick;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Theme.SurfaceBehind(this));
            var r = new RectangleF(0.5f, 0.5f, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            Color fill = !Enabled ? Theme.Blend(Theme.CardLit, Theme.Control, 0.5) : Theme.Control;
            Color stroke = Focused ? Theme.Accent : Theme.ControlStroke;
            Theme.Surface(g, r, Theme.S(6), fill, stroke);
            int chev = Theme.S(14);
            var chevRect = new Rectangle(Width - chev - Theme.S(10), 0, chev, Height);
            TextRenderer.DrawText(g, Theme.GlyphDown, Theme.Icons(11), chevRect,
                Enabled ? Theme.TextSecondary : Theme.TextDisabled,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            var item = SelectedItem;
            if (item != null)
            {
                var tr = new Rectangle(Theme.S(12), 0, Math.Max(1, Width - chev - Theme.S(26)), Height);
                TextRenderer.DrawText(g, item.ToString(), Font, tr,
                    Enabled ? Theme.Text : Theme.TextDisabled,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
            if (Focused) Theme.FocusRing(g, ClientRectangle);
        }
    }

    public class ToggleSwitch : CheckBox
    {
        public Action<Graphics> Backdrop { get; set; }
        public string Word { get; set; }
        public event EventHandler Settled;

        public ToggleSwitch()
        {
            Appearance = Appearance.Normal;
            AutoSize = false;
            Width = Theme.S(44);
            Height = Theme.S(24);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnCheckedChanged(EventArgs e)
        {
            base.OnCheckedChanged(e);
            Invalidate();
            var h = Settled;
            if (h != null) h(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            if (Backdrop != null) Backdrop(g);
            else g.Clear(Theme.SurfaceBehind(this));

            float swW = Theme.S(42);
            float swH = Theme.S(22);
            float swX = Math.Max(0, Width - swW - 1f);
            float swY = (Height - swH) / 2f;

            if (!string.IsNullOrEmpty(Word))
            {
                var tr = new Rectangle(0, 0, Math.Max(1, (int)swX - Theme.S(8)), Height);
                TextRenderer.DrawText(g, Word, Theme.BodyStrong, tr, Theme.HeroKicker,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }

            var r = new RectangleF(swX, swY, swW, swH);
            Color fill = Checked ? Theme.Accent : Theme.SwitchOff;
            Color border = Checked ? Theme.Accent : Theme.StrongStroke;
            Theme.Surface(g, r, r.Height / 2f, fill, border);
            float knob = r.Height - 6f;
            float x = Checked ? r.Right - knob - 3f : r.X + 3f;
            using (var b = new SolidBrush(Color.White))
                g.FillEllipse(b, x, r.Y + 3f, knob, knob);
            if (Focused) Theme.FocusRing(g, ClientRectangle);
        }
    }

    public enum Ink
    {
        Default,
        Secondary,
        Good,
        Warn,
        Bad,
    }

    public enum Severity
    {
        Info,
        Success,
        Warning,
        Error,
    }

    public sealed class Choice
    {
        public readonly string Value;
        public readonly string Label;

        public Choice(string value, string label)
        {
            Value = value ?? "";
            Label = label ?? "";
        }

        public override string ToString() { return Label; }
    }

    public class FluentControl : Control
    {
        public Func<Graphics, bool> Backdrop { get; set; }

        public FluentControl()
        {
            DoubleBuffered = true;
            TabStop = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        }

        protected bool ShowFocus { get { return Focused && Theme.FocusVisible; } }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    }

    public class InkLabel : Label
    {
        Ink _ink = Ink.Default;
        public Ink Ink
        {
            get { return _ink; }
            set
            {
                _ink = value;
                ForeColor = value == Ink.Secondary ? Theme.TextSecondary
                    : value == Ink.Good ? Theme.Good
                    : value == Ink.Warn ? Theme.Warn
                    : value == Ink.Bad ? Theme.Bad
                    : Theme.Text;
            }
        }

        public InkLabel()
        {
            AutoSize = false;
            BackColor = Color.Transparent;
            ForeColor = Theme.Text;
            Font = Theme.Body;
        }
    }

    public class Surface : CardPanel
    {
        public string Glyph { get; set; }

        public Surface()
        {
            CornerRadius = 8;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (!string.IsNullOrEmpty(Glyph))
            {
                var g = e.Graphics;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                TextRenderer.DrawText(g, Glyph, Theme.Icon16,
                    new Rectangle(Theme.S(16), 0, Theme.S(26), Height),
                    Theme.TextSecondary,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }
    }

    public class FluentSlider : FluentControl
    {
        int _min;
        int _max = 100;
        int _value;
        bool _dragging;

        public event EventHandler ValueChanged;

        public int Minimum
        {
            get { return _min; }
            set { _min = value; if (_max < _min) _max = _min; Value = _value; Invalidate(); }
        }

        public int Maximum
        {
            get { return _max; }
            set { _max = value; if (_min > _max) _min = _max; Value = _value; Invalidate(); }
        }

        public int Value
        {
            get { return _value; }
            set
            {
                int clamped = Math.Max(_min, Math.Min(_max, value));
                if (clamped == _value) return;
                _value = clamped;
                Invalidate();
                var h = ValueChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        public FluentSlider()
        {
            Height = Theme.S(32);
            Width = Theme.S(200);
            Cursor = Cursors.Hand;
        }

        void SetFromX(int x)
        {
            int pad = Theme.S(10);
            int span = Math.Max(1, Width - pad * 2);
            float t = Math.Max(0f, Math.Min(1f, (x - pad) / (float)span));
            Value = _min + (int)Math.Round(t * (_max - _min));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                Focus();
                _dragging = true;
                SetFromX(e.X);
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging) SetFromX(e.X);
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _dragging = false;
            base.OnMouseUp(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            int step = Math.Max(1, (_max - _min) / 20);
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down) { Value -= 1; e.Handled = true; }
            else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up) { Value += 1; e.Handled = true; }
            else if (e.KeyCode == Keys.PageDown) { Value -= step; e.Handled = true; }
            else if (e.KeyCode == Keys.PageUp) { Value += step; e.Handled = true; }
            else if (e.KeyCode == Keys.Home) { Value = _min; e.Handled = true; }
            else if (e.KeyCode == Keys.End) { Value = _max; e.Handled = true; }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color bg = Theme.SurfaceBehind(this);
            if (Backdrop == null || !Backdrop(g))
                g.Clear(bg);

            int pad = Theme.S(10);
            float trackH = Theme.S(4);
            float cy = Height / 2f;
            float span = Math.Max(1, Width - pad * 2);
            float t = _max > _min ? (_value - _min) / (float)(_max - _min) : 0f;
            float kx = pad + t * span;

            Theme.Surface(g, new RectangleF(pad, cy - trackH / 2f, span, trackH), trackH / 2f, Theme.SwitchOff, null);
            if (kx > pad)
                Theme.Surface(g, new RectangleF(pad, cy - trackH / 2f, kx - pad, trackH), trackH / 2f, Theme.Accent, null);

            float kr = Theme.S(8);
            using (var b = new SolidBrush(Theme.Accent))
                g.FillEllipse(b, kx - kr, cy - kr, kr * 2f, kr * 2f);
            using (var pen = new Pen(bg, Theme.S(2f)))
                g.DrawEllipse(pen, kx - kr, cy - kr, kr * 2f, kr * 2f);

            if (Focused) Theme.FocusRing(g, ClientRectangle);
        }
    }

    public class TextField : CardPanel
    {
        public readonly TextBox Box;

        public override string Text
        {
            get { return Box.Text; }
            set { Box.Text = value ?? ""; }
        }

        public Color TextColor
        {
            get { return Box.ForeColor; }
            set { Box.ForeColor = value; }
        }

        public TextField(bool multiline = false)
        {
            CornerRadius = 6;
            FillColor = Theme.Control;
            BorderColor = Theme.ControlStroke;
            Height = multiline ? Theme.S(96) : Theme.S(34);
            Padding = new Padding(Theme.S(10), Theme.S(7), Theme.S(10), Theme.S(7));
            Box = new TextBox
            {
                Multiline = multiline,
                ReadOnly = false,
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Control,
                ForeColor = Theme.Text,
                Font = Theme.Body,
                Dock = DockStyle.Fill,
                ScrollBars = multiline ? ScrollBars.Vertical : ScrollBars.None,
            };
            Controls.Add(Box);
        }
    }
}
