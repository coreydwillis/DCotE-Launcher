// MIT License - Copyright (c) 2026 Corey Willis
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace CoCHD
{
    public sealed partial class LauncherForm
    {
        sealed class GameCheckState
        {
            public bool Steam;
        }

        // Shared host fields used by partial page files (AccessibilityPage, ModsPage, MultiplayerPage, AddOns, Editions, SimpleView, UpdateCheck)
        const int PageW = 680;
        const int CardGap = 8;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        string dir { get { return _gameDir; } }
        PatchSettings s { get { return _settings; } }
        bool snapshot { get { return !string.IsNullOrEmpty(_snapshotDir); } }
        HeroBanner hero;
        bool leaving;
        Process playing;
        GameCheckState check = new GameCheckState();
        int page;
        ToggleSwitch chkSubtitles = new ToggleSwitch { Checked = true };
        readonly List<KeyValuePair<DataGridView, bool>> grids = new List<KeyValuePair<DataGridView, bool>>();
        readonly List<Control> pages = new List<Control>();
        readonly List<Control> navItems = new List<Control>();
        readonly List<string> pageSnapshotNames = new List<string>();

        static Color InkColor(Ink ink)
        {
            return ink == Ink.Secondary ? Theme.TextSecondary
                : ink == Ink.Good ? Theme.Good
                : ink == Ink.Warn ? Theme.Warn
                : ink == Ink.Bad ? Theme.Bad
                : Theme.Text;
        }

        bool LeaveChanges() { return !_dirty || SaveSettings(); }
        void Play() { Play(null, false, true); }
        void Play(bool force, bool allowMods) { Play(null, force, allowMods); }

        void Play(string mpSession, bool force, bool allowMods = true)
        {
            if (Busy()) return;
            if (!SaveSettings()) return;
            if (!ApplyMods(allowMods)) return;
            if (!string.IsNullOrEmpty(_gameDir))
            {
                string sessionPath = Path.Combine(_gameDir, Game.EngineDir, "multiplayer-session.txt");
                try
                {
                    if (!string.IsNullOrEmpty(mpSession))
                        File.WriteAllText(sessionPath, mpSession, Encoding.UTF8);
                    else if (File.Exists(sessionPath))
                        File.Delete(sessionPath);
                }
                catch (Exception ex)
                {
                    SetStatus((!string.IsNullOrEmpty(mpSession)
                        ? "Failed to write multiplayer session: "
                        : "Failed to clear previous multiplayer session: ") + ex.Message, Ink.Bad);
                    return;
                }
            }
            SetStatus("Launching game...", Ink.Secondary);
            LaunchGame(force);
        }

        void ShowFocus() { Theme.FocusVisible = true; Invalidate(true); }
        void LayoutNavigation() { }

        void SetStatus(string text, Ink ink = Ink.Secondary)
        {
            if (_lblStatus == null) return;
            _lblStatus.Text = text ?? "";
            _lblStatus.ForeColor = InkColor(ink);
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

        void WriteStartLog(StringBuilder log)
        {
            if (log == null) return;
            WriteStartLog(_gameDir, log.ToString());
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

        Panel NewPage(string title, out int y)
        {
            var p = new Panel
            {
                BackColor = Theme.Window,
                AutoScroll = true,
                Dock = DockStyle.Fill,
                Padding = new Padding(0, 0, Theme.S(12), Theme.S(12)),
            };
            p.HandleCreated += (sender, e) => Theme.StyleScrollBars(p);
            p.Resize += (sender, e) =>
            {
                int w = Math.Max(Theme.S(480), p.ClientSize.Width - Theme.S(18));
                p.SuspendLayout();
                int shift = 0;
                foreach (Control c in p.Controls)
                {
                    if (shift != 0) c.Top += shift;
                    if (c is Surface || c is SubtitlePreview || c is Label)
                    {
                        int oldH = c.Height;
                        c.Width = w;
                        if (c is Label && c.Font == Theme.Caption && !string.IsNullOrEmpty(c.Text))
                        {
                            c.Height = Math.Max(Theme.S(22),
                                TextRenderer.MeasureText(c.Text, Theme.Caption, new Size(w, 0),
                                    TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl).Height + Theme.S(8));
                        }
                        else if (c is Surface && c.Tag is Action<int>)
                        {
                            ((Action<int>)c.Tag)(w);
                        }
                        shift += c.Height - oldH;
                    }
                }
                p.ResumeLayout();
            };
            y = 0;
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
                    Width = CardWidth(),
                    Height = Theme.S(42),
                };
                p.Controls.Add(lbl);
                y = lbl.Bottom + Theme.S(8);
            }
            return p;
        }

        static int CardWidth() { return Theme.S(PageW); }

        Label Note(Panel p, ref int y, string text, Ink ink = Ink.Secondary)
        {
            int w = CardWidth();
            var lbl = new Label
            {
                Text = text ?? "",
                Font = Theme.Caption,
                ForeColor = InkColor(ink),
                BackColor = Color.Transparent,
                Left = 0,
                Top = y,
                Width = w,
                AutoSize = false,
                Height = Math.Max(Theme.S(22), TextRenderer.MeasureText(text ?? "", Theme.Caption, new Size(w, 0), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl).Height + Theme.S(8)),
            };
            p.Controls.Add(lbl);
            y = lbl.Bottom + Theme.S(8);
            return lbl;
        }

        Label SubHead(Panel p, ref int y, string text, string description = null)
        {
            var lbl = new Label
            {
                Text = text ?? "",
                Font = Theme.Subtitle,
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Left = 0,
                Top = y,
                Width = CardWidth(),
                Height = Theme.S(28),
            };
            p.Controls.Add(lbl);
            y = lbl.Bottom + Theme.S(4);
            if (!string.IsNullOrEmpty(description))
                Note(p, ref y, description, Ink.Secondary);
            return lbl;
        }

        Surface Card(Panel p, ref int y, string glyph, string title, string description, Control right)
        {
            InkLabel ignored;
            return Card(p, ref y, glyph, title, description, right, out ignored);
        }

        Surface Card(Panel p, ref int y, string glyph, string title, string description, Control right, out InkLabel descLabel)
        {
            int cw = CardWidth();
            int rightW = right != null ? right.Width : 0;
            int textX = Theme.S(48);
            int rightPad = right != null ? rightW + Theme.S(34) : Theme.S(20);
            int textW = Math.Max(Theme.S(160), cw - textX - rightPad);

            int descH = 0;
            if (!string.IsNullOrEmpty(description))
            {
                descH = Math.Max(Theme.S(20),
                    TextRenderer.MeasureText(description, Theme.Caption, new Size(textW, 0),
                        TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl).Height + Theme.S(4));
            }
            int contentH = string.IsNullOrEmpty(description) ? Theme.S(44) : Theme.S(14) + Theme.S(22) + Theme.S(2) + descH + Theme.S(14);
            int rightH = right != null ? right.Height + Theme.S(24) : 0;
            int cardH = Math.Max(Theme.S(68), Math.Max(contentH, rightH));

            var card = new Surface
            {
                Left = 0,
                Top = y,
                Width = cw,
                Height = cardH,
                Glyph = glyph,
            };
            var lbl = new InkLabel
            {
                Text = title ?? "",
                Font = Theme.BodyStrong,
                Ink = Ink.Default,
                Left = textX,
                Top = string.IsNullOrEmpty(description) ? (cardH - Theme.S(22)) / 2 : Theme.S(13),
                Width = textW,
                Height = Theme.S(22),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            };
            card.Controls.Add(lbl);
            descLabel = new InkLabel
            {
                Text = description ?? "",
                Font = Theme.Caption,
                Ink = Ink.Secondary,
                Left = textX,
                Top = Theme.S(37),
                Width = textW,
                Height = Math.Max(Theme.S(20), descH),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            };
            if (!string.IsNullOrEmpty(description))
                card.Controls.Add(descLabel);
            if (right != null)
            {
                right.Left = card.Width - Theme.S(18) - right.Width;
                right.Top = (card.Height - right.Height) / 2;
                right.Anchor = AnchorStyles.Top | AnchorStyles.Right;
                card.Controls.Add(right);
            }
            var capturedTitle = lbl;
            var capturedDesc = descLabel;
            var capturedRight = right;
            card.Tag = (Action<int>)(newW =>
            {
                int rw = capturedRight != null ? capturedRight.Width : 0;
                int rp = capturedRight != null ? rw + Theme.S(34) : Theme.S(20);
                int tw = Math.Max(Theme.S(160), newW - textX - rp);
                string descText = capturedDesc.Text ?? "";
                int dh = 0;
                if (!string.IsNullOrEmpty(descText))
                {
                    dh = Math.Max(Theme.S(20),
                        TextRenderer.MeasureText(descText, Theme.Caption, new Size(tw, 0),
                            TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl).Height + Theme.S(4));
                    capturedDesc.Height = dh;
                }
                int ch = string.IsNullOrEmpty(descText) ? Theme.S(44) : Theme.S(14) + Theme.S(22) + Theme.S(2) + dh + Theme.S(14);
                int rh = capturedRight != null ? capturedRight.Height + Theme.S(24) : 0;
                card.Height = Math.Max(Theme.S(68), Math.Max(ch, rh));
                capturedTitle.Top = string.IsNullOrEmpty(descText) ? (card.Height - Theme.S(22)) / 2 : Theme.S(13);
                if (capturedRight != null)
                    capturedRight.Top = (card.Height - capturedRight.Height) / 2;
            });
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
                Width = CardWidth(),
                Height = Theme.S(height),
                Padding = new Padding(Theme.S(8)),
            };
            grid.Dock = DockStyle.Fill;
            card.Controls.Add(grid);
            p.Controls.Add(card);
            y = card.Bottom + Theme.S(CardGap);
            return card;
        }

        static void StyleGrid(DataGridView g, bool compact = false)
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
            if (compact) g.RowTemplate.Height = Theme.S(26);
        }

        static T Stretch<T>(T c) where T : Control
        {
            c.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            return c;
        }

        static void ButtonRow(Panel p, ref int y, params Control[] buttons)
        {
            int x = 0, maxH = Theme.S(36);
            foreach (var b in buttons)
            {
                if (b == null) continue;
                var fb = b as FluentButton;
                if (fb != null) fb.Fit(88);
                b.Left = x;
                b.Top = y;
                p.Controls.Add(b);
                x = b.Right + Theme.S(8);
                if (b.Height > maxH) maxH = b.Height;
            }
            y += maxH + Theme.S(10);
        }

        static FluentCombo Options(params string[] pairs)
        {
            var cb = new FluentCombo();
            if (pairs != null)
            {
                for (int i = 0; i + 1 < pairs.Length; i += 2)
                    cb.Items.Add(new Choice(pairs[i], pairs[i + 1]));
            }
            if (cb.Items.Count > 0) cb.SelectedIndex = 0;
            return cb;
        }

        FluentCombo ComboRow(Panel p, ref int y, string glyph, string title, FluentCombo combo, string description = null)
        {
            var fc = combo ?? new FluentCombo();
            if (fc.Width < Theme.S(120)) fc.Width = Theme.S(200);
            fc.AccessibleName = title;
            Card(p, ref y, glyph, title, description, fc);
            return fc;
        }

        ToggleSwitch Toggle(Panel p, ref int y, string glyph, string title, string description = null)
        {
            var sw = new ToggleSwitch { AccessibleName = title };
            Card(p, ref y, glyph, title, description, sw);
            return sw;
        }

        FluentSlider Slider(Panel p, ref int y, string glyph, string title, int min, int max, out InkLabel valueLabel, string description = null)
        {
            var wrap = new Panel { Width = Theme.S(250), Height = Theme.S(34), BackColor = Theme.CardLit };
            valueLabel = new InkLabel
            {
                Text = min.ToString(CultureInfo.InvariantCulture),
                Font = Theme.BodyStrong,
                Ink = Ink.Secondary,
                TextAlign = ContentAlignment.MiddleRight,
                Left = Theme.S(194),
                Top = Theme.S(4),
                Width = Theme.S(54),
                Height = Theme.S(26),
            };
            var sl = new FluentSlider
            {
                Minimum = min,
                Maximum = max,
                Value = min,
                AccessibleName = title,
                BackColor = Theme.CardLit,
                Left = 0,
                Top = Theme.S(1),
                Width = Theme.S(186),
                Height = Theme.S(32),
            };
            wrap.Controls.Add(sl);
            wrap.Controls.Add(valueLabel);
            Card(p, ref y, glyph, title, description, wrap);
            return sl;
        }

        static string Value(FluentCombo cb)
        {
            if (cb == null) return "";
            var c = cb.SelectedItem as Choice;
            return c != null ? c.Value : (cb.SelectedItem != null ? cb.SelectedItem.ToString() : "");
        }

        static void Select(FluentCombo cb, string value)
        {
            if (cb == null) return;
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

        FluentCheckBox CheckBox(Panel p, ref int y, string text, bool isChecked, string description = null)
        {
            var cb = new FluentCheckBox
            {
                Text = text,
                Checked = isChecked,
                Left = 0,
                Top = y,
                Width = PageW,
            };
            p.Controls.Add(cb);
            y = cb.Bottom + Theme.S(4);
            if (!string.IsNullOrEmpty(description))
                Note(p, ref y, description, Ink.Secondary);
            return cb;
        }
    }
}
