using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CoCHD
{
    // Accessibility: how subtitles look, and how strong the game's shakes, flashes and distortion are. Each value is a
    // share of what the game does (see src/asi/accessibility.h); the defaults leave the game as it is.
    partial class LauncherForm
    {
        FluentCombo cbSubtitleColor;
        FluentSlider slSubtitleSize, slSubtitleBack, slShake, slFlashes, slDistortion, slDrift;
        SubtitlePreview subtitlePreview;

        Control BuildAccessibilityPage()
        {
            int y;
            var p = NewPage(T.Get("nav_access"), out y);
            Note(p, ref y, T.Get("acc_note"));

            SubHead(p, ref y, T.Get("au_subtitles"), null);
            chkSubtitles = Toggle(p, ref y, Theme.GlyphCaptions, T.Get("acc_show"));
            cbSubtitleColor = Options(PatchSettings.GameColor, T.Get("acc_color_game"), "FFFFFF", T.Get("acc_color_white"),
                "FFE14D", T.Get("acc_color_yellow"), "7CFC8A", T.Get("acc_color_green"), "66E0FF", T.Get("acc_color_blue"),
                "FF6666", T.Get("acc_color_red"));
            cbSubtitleColor.Width = Theme.S(160);
            cbSubtitleColor.AccessibleName = T.Get("acc_color");
            var pick = Theme.Button(T.Get("acc_color_pick"), false).Fit(116);
            pick.Click += (sender, e) =>
            {
                using (var dialog = new SubtitleColorPicker(Value(cbSubtitleColor)))
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                        Select(cbSubtitleColor, dialog.SelectedColor);
            };
            int rowH = Math.Max(cbSubtitleColor.Height, pick.Height);
            cbSubtitleColor.Location = new Point(0, (rowH - cbSubtitleColor.Height) / 2);
            pick.Location = new Point(cbSubtitleColor.Right + Theme.S(8), (rowH - pick.Height) / 2);
            var colors = new Panel { BackColor = Theme.CardLit, Size = new Size(pick.Right, rowH) };
            colors.Controls.AddRange(new Control[] { cbSubtitleColor, pick });
            Card(p, ref y, Theme.GlyphColor, T.Get("acc_color"), T.Get("acc_color_desc"), colors);
            slSubtitleSize = Percent(p, ref y, Theme.GlyphFontSize, T.Get("acc_size"), 50, 200, null);
            slSubtitleBack = Percent(p, ref y, Theme.GlyphCaptions, T.Get("acc_back"), 0, 100, T.Get("acc_back_desc"));
            subtitlePreview = Stretch(new SubtitlePreview { Bounds = new Rectangle(0, y, CardWidth(), Theme.S(208)), Text = T.Get("acc_preview") });
            p.Controls.Add(subtitlePreview);
            y += subtitlePreview.Height + Theme.S(CardGap);
            EventHandler show = (o, e) => ShowSubtitlePreview();
            chkSubtitles.CheckedChanged += show;
            cbSubtitleColor.SelectedIndexChanged += show;
            slSubtitleSize.ValueChanged += show;
            slSubtitleBack.ValueChanged += show;

            SubHead(p, ref y, T.Get("acc_effects"), T.Get("acc_effects_hint"));
            slShake = Percent(p, ref y, Theme.GlyphShake, T.Get("acc_shake"), 0, 100, T.Get("acc_shake_desc"));
            slFlashes = Percent(p, ref y, Theme.GlyphBright, T.Get("acc_flash"), 0, 100, T.Get("acc_flash_desc"));
            slDistortion = Percent(p, ref y, Theme.GlyphEye, T.Get("acc_distort"), 0, 100, T.Get("acc_distort_desc"));
            slDrift = Percent(p, ref y, Theme.GlyphSwap, T.Get("acc_drift"), 0, 100, T.Get("acc_drift_desc"));
            var resetBtn = Theme.Button("Reset", false).Fit(96);
            resetBtn.Click += (sender, e) => ResetPageDefaults("accessibility", "Accessibility", () =>
            {
                var d = new PatchSettings();
                _settings.Subtitles = d.Subtitles;
                _settings.SubtitleColor = d.SubtitleColor;
                _settings.SubtitleSize = d.SubtitleSize;
                _settings.SubtitleBackground = d.SubtitleBackground;
                _settings.ScreenShake = d.ScreenShake;
                _settings.Flashes = d.Flashes;
                _settings.ViewDistortion = d.ViewDistortion;
                _settings.ControlDrift = d.ControlDrift;
                LoadAccessibility();
            });
            Card(p, ref y, Theme.GlyphRefresh, "Reset Accessibility defaults", "Restores subtitle and visual comfort settings on this page back to defaults.", resetBtn);
            return p;
        }

        FluentSlider Percent(Panel p, ref int y, string glyph, string label, int min, int max, string description)
        {
            InkLabel value;
            var slider = Slider(p, ref y, glyph, label, min, max, out value, description);
            value.Text = slider.Value + "%";
            slider.ValueChanged += (o, e) => value.Text = slider.Value + "%";
            return slider;
        }

        void ShowSubtitlePreview()
        {
            if (cbSubtitleColor.SelectedItem != null)
                subtitlePreview.Set(chkSubtitles.Checked, Value(cbSubtitleColor), slSubtitleSize.Value, slSubtitleBack.Value);
        }

        void LoadAccessibility()
        {
            chkSubtitles.Checked = s.Subtitles;
            Select(cbSubtitleColor, s.SubtitleColor);
            slSubtitleSize.Value = s.SubtitleSize;
            slSubtitleBack.Value = s.SubtitleBackground;
            slShake.Value = s.ScreenShake;
            slFlashes.Value = s.Flashes;
            slDistortion.Value = s.ViewDistortion;
            slDrift.Value = s.ControlDrift;
            ShowSubtitlePreview();
        }

        void TakeAccessibility()
        {
            s.Subtitles = chkSubtitles.Checked;
            s.SubtitleColor = Value(cbSubtitleColor);
            s.SubtitleSize = slSubtitleSize.Value;
            s.SubtitleBackground = slSubtitleBack.Value;
            s.ScreenShake = slShake.Value;
            s.Flashes = slFlashes.Value;
            s.ViewDistortion = slDistortion.Value;
            s.ControlDrift = slDrift.Value;
        }
    }

    /// <summary>A line of subtitles over a dim scene, drawn with the chosen color, size and background.</summary>
    class SubtitlePreview : Control
    {
        const int TextSize = 34;        // at 100%: about as large as the game's text looks in fullscreen
        bool on = true;
        Color color = Color.FromArgb(153, Color.White);
        int size = 100, back = 80;

        public SubtitlePreview()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
        }

        public void Set(bool shown, string value, int percent, int background)
        {
            on = shown;
            color = PatchSettings.IsColor(value) ? Color.FromArgb(255, Color.FromArgb(Convert.ToInt32(value, 16)))
                                                 : Color.FromArgb(153, Color.White);      // the game's: 60% white
            size = percent;
            back = background;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            using (var scene = new LinearGradientBrush(ClientRectangle, Color.FromArgb(150, 158, 150), Color.FromArgb(46, 58, 60), 70f))
                g.FillRectangle(scene, ClientRectangle);
            if (!on)
            {
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                using (var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                using (var ink = new SolidBrush(Color.FromArgb(190, Color.White)))
                    g.DrawString("Subtitles are off", Theme.Body, ink, ClientRectangle, center);
                return;
            }
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            using (var font = new Font(Theme.Body.FontFamily, Theme.S(TextSize) * size / 100f, GraphicsUnit.Pixel))
            using (var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (var ink = new SolidBrush(color))
            using (var box = new SolidBrush(Color.FromArgb(255 * back / 100, Color.Black)))
            {
                int width = Width * 3 / 4;      // as wide as the game's lines
                int h = (int)Math.Ceiling(g.MeasureString(Text, font, width, center).Height) + Theme.S(6);
                var line = new Rectangle(0, (Height - h) / 2, Width, h);
                g.FillRectangle(box, line);
                g.DrawString(Text, font, ink, new RectangleF((Width - width) / 2f, line.Top, width, h), center);
            }
        }
    }
}
