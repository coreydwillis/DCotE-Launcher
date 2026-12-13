using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CoCHD
{
    sealed class SubtitleColorPicker : Form
    {
        readonly HueWheel wheel;
        readonly FluentSlider brightness;
        readonly TextField hex;
        readonly FluentButton ok;
        readonly Panel swatch;
        bool syncing;

        public string SelectedColor { get { return hex.Text.ToUpperInvariant(); } }

        public SubtitleColorPicker(string color)
        {
            Text = T.Get("acc_color_pick");
            BackColor = Theme.Window;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = MaximizeBox = ShowInTaskbar = false;
            ClientSize = new Size(378, 386);

            wheel = new HueWheel
            {
                Bounds = new Rectangle(72, 12, 234, 234),
                AccessibleName = T.Get("acc_color_wheel"),
                AccessibleDescription = T.Get("acc_color_keys")
            };
            var lightLabel = Theme.Label(T.Get("acc_color_light"));
            lightLabel.Location = new Point(24, 255);
            brightness = new FluentSlider
            {
                Bounds = new Rectangle(154, 247, 200, 32),
                Maximum = 255,
                AccessibleName = lightLabel.Text,
                AccessibleRole = AccessibleRole.Slider
            };
            var hexLabel = Theme.Label("HEX");
            hexLabel.Location = new Point(24, 300);
            hex = new TextField { Bounds = new Rectangle(76, 292, 126, 32) };
            hex.Box.AccessibleName = "HEX (RRGGBB)";
            hex.Box.MaxLength = 6;
            hex.Box.CharacterCasing = CharacterCasing.Upper;
            swatch = new Panel
            {
                Bounds = new Rectangle(222, 292, 130, 32),
                BorderStyle = BorderStyle.FixedSingle
            };
            ok = Theme.Button(T.Get("btn_ok"), true).Fit();
            var cancel = Theme.Button(T.Get("btn_cancel"), false).Fit();
            ok.Location = new Point(354 - ok.Width, 338);
            cancel.Location = new Point(ok.Left - 8 - cancel.Width, 338);

            Controls.AddRange(new Control[] { wheel, lightLabel, brightness, hexLabel, hex, swatch, cancel, ok });
            wheel.ColorChanged += (sender, e) => FromWheel();
            brightness.ValueChanged += (sender, e) => FromWheel();
            hex.Box.TextChanged += (sender, e) => FromHex();
            ok.Click += (sender, e) => DialogResult = DialogResult.OK;
            cancel.Click += (sender, e) => DialogResult = DialogResult.Cancel;

            hex.Text = PatchSettings.IsColor(color) ? color : "FFFFFF";
            Theme.ScaleToDpi(this);
            ActiveControl = wheel;
        }

        void FromHex()
        {
            if (syncing)
                return;
            ok.Enabled = PatchSettings.IsColor(hex.Text);
            if (!ok.Enabled)
                return;

            int rgb = int.Parse(hex.Text, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            Color color = Color.FromArgb(255, Color.FromArgb(rgb));
            syncing = true;
            wheel.SetColor(color);
            brightness.Value = Math.Max(color.R, Math.Max(color.G, color.B));
            swatch.BackColor = color;
            syncing = false;
        }

        void FromWheel()
        {
            if (syncing)
                return;
            Color color = wheel.GetColor(brightness.Value);
            // Update the hex display without re-quantizing the wheel's coordinates.
            syncing = true;
            hex.Text = (color.ToArgb() & 0xFFFFFF).ToString("X6", CultureInfo.InvariantCulture);
            swatch.BackColor = color;
            ok.Enabled = true;
            syncing = false;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.StyleFrame(this);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                return true;
            }
            if (keyData == Keys.Enter && hex.Box.Focused)
            {
                if (ok.Enabled)
                    DialogResult = DialogResult.OK;
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }

    sealed class HueWheel : FluentControl
    {
        const int BitmapSize = 240;
        Bitmap bitmap;
        double hue, saturation;
        bool dragging;

        public event EventHandler ColorChanged;

        public void SetColor(Color color)
        {
            int max = Math.Max(color.R, Math.Max(color.G, color.B));
            int min = Math.Min(color.R, Math.Min(color.G, color.B));
            hue = color.GetHue();
            saturation = max == 0 ? 0 : (max - min) / (double)max;
            Invalidate();
        }

        public Color GetColor(int value) { return FromHsv(hue, saturation, value); }

        static Color FromHsv(double hue, double saturation, int value)
        {
            // A triangular channel wave, offset by 120 degrees for each RGB channel.
            double phase = hue / 60;
            return Color.FromArgb(Channel(phase + 5, saturation, value),
                                  Channel(phase + 3, saturation, value),
                                  Channel(phase + 1, saturation, value));
        }

        static int Channel(double phase, double saturation, int value)
        {
            phase %= 6;
            double wave = Math.Max(0, Math.Min(1, Math.Min(phase, 4 - phase)));
            return (int)Math.Round(value * (1 - saturation * wave));
        }

        static Bitmap BuildWheel()
        {
            var image = new Bitmap(BitmapSize, BitmapSize, PixelFormat.Format32bppArgb);
            var pixels = new int[BitmapSize * BitmapSize];
            double radius = BitmapSize / 2.0;
            for (int y = 0; y < BitmapSize; y++)
            {
                for (int x = 0; x < BitmapSize; x++)
                {
                    double dx = x + 0.5 - radius, dy = radius - (y + 0.5);
                    double distance = Math.Sqrt(dx * dx + dy * dy);
                    if (distance < radius)
                    {
                        double angle = (Math.Atan2(dy, dx) * 180 / Math.PI + 360) % 360;
                        pixels[y * BitmapSize + x] = FromHsv(angle, distance / radius, 255).ToArgb();
                    }
                }
            }
            var bits = image.LockBits(new Rectangle(0, 0, BitmapSize, BitmapSize), ImageLockMode.WriteOnly, image.PixelFormat);
            try { Marshal.Copy(pixels, 0, bits.Scan0, pixels.Length); }
            finally { image.UnlockBits(bits); }
            return image;
        }

        float Radius { get { return Math.Max(1, Math.Min(Width, Height) / 2f - Theme.S(8)); } }

        void Pick(Point point)
        {
            double x = point.X - Width / 2f, y = Height / 2f - point.Y;
            double distance = Math.Sqrt(x * x + y * y);
            if (distance > 0)
                hue = (Math.Atan2(y, x) * 180 / Math.PI + 360) % 360;
            saturation = Math.Min(1, distance / Radius);
            NotifyColorChanged();
        }

        void NotifyColorChanged()
        {
            Invalidate();
            ColorChanged?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left)
                return;
            Focus();
            Capture = dragging = true;
            Pick(e.Location);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging)
                Pick(e.Location);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left)
                Capture = dragging = false;
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            if (!Capture)
                dragging = false;
            base.OnMouseCaptureChanged(e);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData == Keys.Left || keyData == Keys.Right || keyData == Keys.Up || keyData == Keys.Down ||
                   base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.Left: hue = (hue + 355) % 360; break;
                case Keys.Right: hue = (hue + 5) % 360; break;
                case Keys.Up: saturation = Math.Min(1, saturation + 0.025); break;
                case Keys.Down: saturation = Math.Max(0, saturation - 0.025); break;
                default: base.OnKeyDown(e); return;
            }
            e.Handled = true;
            NotifyColorChanged();
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (bitmap == null)
                bitmap = BuildWheel();
            var g = e.Graphics;
            float radius = Radius, cx = Width / 2f, cy = Height / 2f;
            var circle = new RectangleF(cx - radius, cy - radius, radius * 2, radius * 2);
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.DrawImage(bitmap, circle);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            double angle = hue * Math.PI / 180;
            float x = cx + (float)(Math.Cos(angle) * saturation * radius);
            float y = cy - (float)(Math.Sin(angle) * saturation * radius);
            float size = Theme.S(6);
            using (var outer = new Pen(Color.Black, Theme.S(3)))
            using (var inner = new Pen(Color.White, Theme.S(1)))
            {
                g.DrawEllipse(outer, x - size, y - size, size * 2, size * 2);
                g.DrawEllipse(inner, x - size, y - size, size * 2, size * 2);
            }
            if (ShowFocus)
                Theme.FocusRing(g, ClientRectangle);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && bitmap != null)
                bitmap.Dispose();
            base.Dispose(disposing);
        }
    }
}
