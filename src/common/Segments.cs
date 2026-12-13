using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CoCHD
{
    /// <summary>A choice between two or more short words, next to each other. The chosen one is filled.</summary>
    class Segments : Control
    {
        readonly string[] words;
        int selected, hover = -1;

        /// <summary>Paints what is behind it on the dark header. The control is then white.</summary>
        public Action<Graphics> Backdrop { get; set; }
        /// <summary>The player chose another one.</summary>
        public event EventHandler Chosen;

        public Segments(params string[] words)
        {
            this.words = words;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            Font = Theme.Body;
            TabStop = true;
            AccessibleRole = AccessibleRole.ComboBox;
            Size = new Size(72 * words.Length, 30);
            Theme.Changed += Invalidate;
        }

        /// <summary>Setting it doesn't raise Chosen.</summary>
        public int Selected
        {
            get { return selected; }
            set { selected = value; AccessibleDescription = words[value]; Invalidate(); }
        }

        void Choose(int index)
        {
            if (index < 0 || index >= words.Length || index == selected)
                return;
            Selected = index;
            if (Chosen != null)
                Chosen(this, EventArgs.Empty);
        }

        int At(int x) { return Math.Max(0, Math.Min(words.Length - 1, x * words.Length / Math.Max(1, Width))); }

        protected override void OnMouseMove(MouseEventArgs e) { int h = At(e.X); if (h != hover) { hover = h; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            Theme.FocusVisible = false;
            Focus();
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) Choose(At(e.X));
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            Theme.FocusVisible = true;
            if (e.KeyCode == Keys.Left) Choose(selected - 1);
            if (e.KeyCode == Keys.Right) Choose(selected + 1);
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            bool dark = Backdrop != null && !Theme.HighContrast;
            if (Backdrop != null)
                Backdrop(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float radius = Theme.S(5);
            var all = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            Theme.Surface(g, all, radius, dark ? Color.FromArgb(30, 255, 255, 255) : Theme.SwitchOff, dark ? Color.FromArgb(120, 120, 120) : Theme.StrongStroke);
            float w = (float)Width / words.Length;
            for (int i = 0; i < words.Length; i++)
            {
                var part = new RectangleF(i * w + Theme.S(3), Theme.S(3), w - 2 * Theme.S(3), Height - 2 * Theme.S(3));
                var ink = dark ? Color.White : Theme.Text;
                if (i == selected)
                {
                    Theme.Surface(g, part, radius - 1, dark ? Color.FromArgb(235, 235, 235) : Theme.Accent, null);
                    ink = dark ? Color.FromArgb(24, 24, 24) : Theme.OnAccent;
                }
                else if (i == hover)
                    Theme.Surface(g, part, radius - 1, dark ? Color.FromArgb(40, 255, 255, 255) : Theme.CardLit, null);
                TextRenderer.DrawText(g, words[i], Font, Rectangle.Round(part), ink,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
            if (Focused && Theme.FocusVisible)
                using (var p = new Pen(dark ? Color.White : Theme.Text, Theme.S(2)))
                    g.DrawRectangle(p, 1, 1, Width - 2, Height - 2);
        }

        protected override void Dispose(bool disposing)
        {
            Theme.Changed -= Invalidate;
            base.Dispose(disposing);
        }
    }
}
