// MIT License - Copyright (c) 2026 Corey Willis
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CoCHD
{
    public sealed partial class LauncherForm
    {
        // Shared host fields used by partial page files (AccessibilityPage, ModsPage, MultiplayerPage, AddOns, Editions, SimpleView, UpdateCheck)
        const int PageW = 680;
        const int CardGap = 8;

        string dir { get { return _gameDir; } }
        PatchSettings s { get { return _settings; } }
        string snapshot { get { return _snapshotDir; } }
        HeroBanner hero;
        bool leaving;
        bool playing;
        Control check;
        Control page;
        FluentCheckBox chkSubtitles = new FluentCheckBox { Checked = true };
        readonly List<DataGridView> grids = new List<DataGridView>();
        readonly List<Control> pages = new List<Control>();
        readonly List<Control> navItems = new List<Control>();
        readonly List<string> pageSnapshotNames = new List<string>();

        static Color Ink(bool secondary = false)
        {
            return secondary ? Theme.TextSecondary : Theme.Text;
        }

        void Inv(Action a)
        {
            if (a == null || IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke(a); } catch (Exception) { } }
            else a();
        }

        bool Busy() { return playing; }
        bool LeaveChanges() { return !_dirty || SaveSettings(); }
        void Play() { if (SaveIfDirty()) LaunchGame(); }
        void ShowFocus() { Theme.FocusVisible = true; Invalidate(true); }
        void LayoutNavigation() { }

        void SetStatus(string text, Color? color = null)
        {
            if (_lblStatus == null) return;
            _lblStatus.Text = text ?? "";
            _lblStatus.ForeColor = color ?? Theme.TextSecondary;
        }

        static void OpenUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return;
            if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                return;
            try { using (Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })) { } }
            catch (Exception) { }
        }

        static void WriteStartLog(string gameDir, string line)
        {
            try
            {
                if (string.IsNullOrEmpty(gameDir)) return;
                string logPath = Path.Combine(gameDir, "Engine", "launcher-start.log");
                File.AppendAllText(logPath, DateTime.UtcNow.ToString("o") + " " + line + "\r\n");
            }
            catch (Exception) { }
        }

        Panel NewPage(string title = "")
        {
            var p = new Panel
            {
                BackColor = Theme.Window,
                AutoScroll = true,
                Dock = DockStyle.Fill,
            };
            if (!string.IsNullOrEmpty(title))
            {
                var lbl = new Label
                {
                    Text = title,
                    Font = Theme.Title,
                    ForeColor = Theme.Text,
                    BackColor = Color.Transparent,
                    Left = 0,
                    Top = 0,
                    Width = PageW,
                    Height = Theme.S(42),
                };
                p.Controls.Add(lbl);
            }
            return p;
        }

        Label Note(Panel p, ref int y, string text, Color? color = null)
        {
            var lbl = new Label
            {
                Text = text ?? "",
                Font = Theme.Caption,
                ForeColor = color ?? Theme.TextSecondary,
                BackColor = Color.Transparent,
                Left = 0,
                Top = y,
                Width = PageW,
                AutoSize = false,
                Height = Math.Max(Theme.S(22), TextRenderer.MeasureText(text ?? "", Theme.Caption, new Size(PageW, 0), TextFormatFlags.WordBreak).Height + Theme.S(6)),
            };
            p.Controls.Add(lbl);
            y = lbl.Bottom + Theme.S(8);
            return lbl;
        }

        Label SubHead(Panel p, ref int y, string text)
        {
            var lbl = new Label
            {
                Text = text ?? "",
                Font = Theme.Subtitle,
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Left = 0,
                Top = y,
                Width = PageW,
                Height = Theme.S(28),
            };
            p.Controls.Add(lbl);
            y = lbl.Bottom + Theme.S(6);
            return lbl;
        }

        Surface Card(Panel p, ref int y, string glyph, string title, string description = null, int height = 68)
        {
            var card = new Surface
            {
                Left = 0,
                Top = y,
                Width = PageW,
                Height = Theme.S(height),
                Glyph = glyph,
            };
            var lbl = new InkLabel
            {
                Text = title ?? "",
                Font = Theme.BodyStrong,
                Ink = Theme.Text,
                Left = Theme.S(48),
                Top = Theme.S(string.IsNullOrEmpty(description) ? 20 : 12),
                Width = PageW - Theme.S(260),
                Height = Theme.S(22),
            };
            card.Controls.Add(lbl);
            if (!string.IsNullOrEmpty(description))
            {
                var desc = new InkLabel
                {
                    Text = description,
                    Font = Theme.Caption,
                    Ink = Theme.TextSecondary,
                    Left = Theme.S(48),
                    Top = Theme.S(34),
                    Width = PageW - Theme.S(260),
                    Height = Theme.S(26),
                };
                card.Controls.Add(desc);
            }
            p.Controls.Add(card);
            y = card.Bottom + Theme.S(CardGap);
            return card;
        }

        Surface GridCard(Panel p, ref int y, Control grid, int height)
        {
            var card = new Surface
            {
                Left = 0,
                Top = y,
                Width = PageW,
                Height = Theme.S(height),
                Padding = new Padding(Theme.S(8)),
            };
            grid.Dock = DockStyle.Fill;
            card.Controls.Add(grid);
            p.Controls.Add(card);
            y = card.Bottom + Theme.S(CardGap);
            return card;
        }

        static void StyleGrid(DataGridView g)
        {
            if (g == null) return;
            g.BackgroundColor = Theme.CardLit;
            g.BorderStyle = BorderStyle.None;
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersDefaultCellStyle.BackColor = Theme.Control;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Text;
            g.DefaultCellStyle.BackColor = Theme.CardLit;
            g.DefaultCellStyle.ForeColor = Theme.Text;
            g.DefaultCellStyle.SelectionBackColor = Theme.Blend(Theme.CardLit, Theme.Accent, 0.25);
            g.DefaultCellStyle.SelectionForeColor = Theme.Text;
            g.GridColor = Theme.ControlStroke;
            g.RowHeadersVisible = false;
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
        }

        static T Stretch<T>(T c) where T : Control
        {
            c.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            return c;
        }

        static void ButtonRow(Panel p, ref int y, params Control[] buttons)
        {
            int x = 0;
            int maxH = 0;
            foreach (var b in buttons)
            {
                if (b == null) continue;
                b.Left = x;
                b.Top = y;
                p.Controls.Add(b);
                x = b.Right + Theme.S(8);
                if (b.Height > maxH) maxH = b.Height;
            }
            y += maxH + Theme.S(CardGap);
        }

        FluentCombo ComboRow(Panel p, ref int y, string glyph, string title, string description = null, int width = 200)
        {
            var card = Card(p, ref y, glyph, title, description, 68);
            var cb = new FluentCombo
            {
                AccessibleName = title,
                Left = card.Width - Theme.S(width + 18),
                Top = Theme.S(20),
                Width = Theme.S(width),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
            card.Controls.Add(cb);
            return cb;
        }

        ToggleSwitch Toggle(Panel p, ref int y, string glyph, string title, string description = null)
        {
            var card = Card(p, ref y, glyph, title, description, 68);
            var sw = new ToggleSwitch
            {
                AccessibleName = title,
                Left = card.Width - Theme.S(64),
                Top = Theme.S(22),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
            card.Controls.Add(sw);
            return sw;
        }

        FluentSlider Slider(Panel p, ref int y, string glyph, string title, int min, int max, out InkLabel valueLabel, string description = null)
        {
            var card = Card(p, ref y, glyph, title, description, 72);
            valueLabel = new InkLabel
            {
                Text = min.ToString(),
                Font = Theme.BodyStrong,
                Ink = Theme.TextSecondary,
                TextAlign = ContentAlignment.MiddleRight,
                Left = card.Width - Theme.S(68),
                Top = Theme.S(22),
                Width = Theme.S(52),
                Height = Theme.S(26),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
            var sl = new FluentSlider
            {
                Minimum = min,
                Maximum = max,
                Value = min,
                AccessibleName = title,
                Left = card.Width - Theme.S(260),
                Top = Theme.S(20),
                Width = Theme.S(184),
                Height = Theme.S(32),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
            card.Controls.Add(sl);
            card.Controls.Add(valueLabel);
            return sl;
        }

        static void Options(ComboBox cb, params Choice[] items)
        {
            cb.Items.Clear();
            foreach (var item in items) cb.Items.Add(item);
            if (cb.Items.Count > 0) cb.SelectedIndex = 0;
        }

        static string Value(ComboBox cb)
        {
            var c = cb.SelectedItem as Choice;
            return c != null ? c.Value : (cb.SelectedItem != null ? cb.SelectedItem.ToString() : "");
        }

        static void Select(ComboBox cb, string value)
        {
            for (int i = 0; i < cb.Items.Count; i++)
            {
                var c = cb.Items[i] as Choice;
                if (c != null && string.Equals(c.Value, value, StringComparison.OrdinalIgnoreCase))
                {
                    cb.SelectedIndex = i;
                    return;
                }
            }
            if (cb.Items.Count > 0 && cb.SelectedIndex < 0) cb.SelectedIndex = 0;
        }

        FluentCheckBox CheckBox(Panel p, ref int y, string text, bool isChecked, EventHandler changed = null)
        {
            var cb = new FluentCheckBox
            {
                Text = text,
                Checked = isChecked,
                Left = 0,
                Top = y,
                Width = PageW,
            };
            if (changed != null) cb.CheckedChanged += changed;
            p.Controls.Add(cb);
            y = cb.Bottom + Theme.S(6);
            return cb;
        }
    }
}
