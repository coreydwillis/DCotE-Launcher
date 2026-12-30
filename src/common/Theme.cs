// MIT License - Copyright (c) 2026 Corey Willis
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CoCHD
{
    public static class Theme
    {
        public static bool HighContrast { get; set; }
        public static bool FocusVisible { get; set; }
        public static event Action Changed;

        public static float Scale = 1f;
        public static int OverlayRadius { get { return S(8); } }

        // Dark palette defaults
        public static Color Window = Hex(0x141518);
        public static Color CardLit = Hex(0x1F2127);
        public static Color Control = Hex(0x282B33);
        public static Color ControlStroke = Hex(0x3B404C);
        public static Color StrongStroke = Hex(0x555C6C);
        public static Color SwitchOff = Hex(0x343844);
        public static Color Accent = Hex(0x4C8DFF);
        public static Color OnAccent = Color.White;
        public static Color Text = Hex(0xF0F2F5);
        public static Color TextSecondary = Hex(0xA6AEBD);
        public static Color TextDisabled = Hex(0x6C7380);
        public static Color Good = Hex(0x3FB950);
        public static Color Warn = Hex(0xD29922);
        public static Color Bad = Hex(0xF85149);

        public static Font Title = new Font("Segoe UI", 18f, FontStyle.Bold);
        public static Font Subtitle = new Font("Segoe UI", 12f, FontStyle.Bold);
        public static Font BodyStrong = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        public static Font Body = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        public static Font Caption = new Font("Segoe UI", 8.25f, FontStyle.Regular);
        public static Font Icons = new Font("Segoe MDL2 Assets", 11f, FontStyle.Regular);
        public static Font Icon16 = new Font("Segoe MDL2 Assets", 12f, FontStyle.Regular);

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
                Font = new Font("Segoe MDL2 Assets", size, FontStyle.Regular),
                ForeColor = color ?? Text,
                BackColor = Color.Transparent,
            };
        }

        public static FluentButton Button(string text, bool primary = false)
        {
            return new FluentButton { Text = text ?? "", Primary = primary };
        }

        public static CheckBox CheckBox(string text, bool isChecked = false)
        {
            return new CheckBox
            {
                Text = text ?? "",
                Checked = isChecked,
                AutoSize = true,
                Font = Body,
                ForeColor = Text,
                BackColor = Color.Transparent,
            };
        }

        public static void ScaleToDpi(Control root)
        {
            if (root == null) return;
            using (var g = root.CreateGraphics())
                Scale = Math.Max(1f, g.DpiX / 96f);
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
                int dark = 1;
                DwmSetWindowAttribute(form.Handle, 20, ref dark, sizeof(int));
            }
            catch (Exception) { }
        }

        public static void StyleScrollBars(Control control)
        {
            // Uses default Windows dark theme when available via manifest.
        }
    }

    public class FluentButton : Button
    {
        public bool Primary { get; set; }
        public Func<Graphics, bool> Backdrop { get; set; }
        bool _hover;

        public FluentButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            Font = Theme.BodyStrong;
            Height = Theme.S(32);
            Padding = new Padding(Theme.S(12), 0, Theme.S(12), 0);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        public FluentButton Fit()
        {
            int w = TextRenderer.MeasureText(Text ?? "", Font).Width + Theme.S(28);
            Width = Math.Max(Theme.S(80), w);
            return this;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Window);
            if (Backdrop != null) Backdrop(g);
            Color fill = !Enabled ? Theme.SwitchOff
                : Primary ? (_hover ? Theme.Blend(Theme.Accent, Color.White, 0.12) : Theme.Accent)
                : (_hover ? Theme.Blend(Theme.Control, Color.White, 0.08) : Theme.Control);
            Color border = Primary ? fill : Theme.ControlStroke;
            Color ink = !Enabled ? Theme.TextDisabled : Primary ? Theme.OnAccent : Theme.Text;
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Theme.Surface(g, r, Theme.S(5), fill, border);
            TextRenderer.DrawText(g, Text ?? "", Font, ClientRectangle, ink,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (Focused) Theme.FocusRing(g, ClientRectangle);
        }
    }

    public class FluentCombo : ComboBox
    {
        public FluentCombo()
        {
            DropDownStyle = ComboBoxStyle.DropDownList;
            BackColor = Theme.Control;
            ForeColor = Theme.Text;
            FlatStyle = FlatStyle.Flat;
            Font = Theme.Body;
        }
    }

    public class ToggleSwitch : CheckBox
    {
        public ToggleSwitch()
        {
            Appearance = Appearance.Normal;
            AutoSize = false;
            Width = Theme.S(42);
            Height = Theme.S(22);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Window);
            var r = new RectangleF(1f, 1f, Width - 2f, Height - 2f);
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
}
