using System;
using System.Drawing;
using System.Media;
using System.Windows.Forms;

namespace CoCHD
{
    /// <summary>
    /// A message or a question in the app's own design, in place of the Windows message box. The first paragraph of
    /// a longer text is its heading. Esc closes it, Ctrl+C copies the text.
    /// </summary>
    class MessageDialog : Form
    {
        const int W = 460, Pad = 24, TextX = 64, MaxText = 360;
        readonly string message;

        /// <summary>Shows a message with an OK button. Without an owner it stands in the middle of the screen.</summary>
        public static void Show(IWin32Window owner, string title, string text, Severity severity)
        {
            using (var d = new MessageDialog(title, text, severity, null, owner == null))
                d.ShowDialog(owner);
        }

        /// <summary>Asks before doing something. The button names the action; true when it was chosen.</summary>
        public static bool Ask(IWin32Window owner, string title, string text, Severity severity, string action)
        {
            using (var d = new MessageDialog(title, text, severity, action, owner == null))
                return d.ShowDialog(owner) == DialogResult.OK;
        }

        /// <summary>Two ways to go on and Cancel: OK for the first (action), No for the second (other), Cancel.</summary>
        public static DialogResult Choose(IWin32Window owner, string title, string text, Severity severity, string action, string other)
        {
            using (var d = new MessageDialog(title, text, severity, action, owner == null, other))
                return d.ShowDialog(owner);
        }

        /// <summary>Asks whether to save before leaving: Yes, No, or Cancel to stay.</summary>
        public static DialogResult AskSave(IWin32Window owner, string title)
        {
            using (var d = new MessageDialog(title, T.Get("save_ask"), Severity.Info, T.Get("save_yes"), owner == null, T.Get("save_no")))
            {
                var answer = d.ShowDialog(owner);
                return answer == DialogResult.OK ? DialogResult.Yes : answer;
            }
        }

        /// <summary>Optional hook set by LauncherForm so modal popups respond to Xbox/PlayStation controllers.
        /// Bits: 1=Prev (Left/Up), 2=Next (Right/Down), 4=Confirm (A/Cross), 8=Cancel (B/Circle).</summary>
        public static Func<int> PollController;

        readonly System.Collections.Generic.List<FluentButton> dialogButtons = new System.Collections.Generic.List<FluentButton>();
        Timer padTimer;
        int prevPadMask = -1;

        MessageDialog(string title, string text, Severity severity, string action, bool alone, string no = null)
        {
            message = text;
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = alone;
            StartPosition = alone ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
            BackColor = Theme.Window;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            AutoScaleMode = AutoScaleMode.None;
            AccessibleRole = AccessibleRole.Alert;
            AccessibleDescription = text;

            // everything is measured in screen pixels here, because the height follows the text
            int pad = Theme.S(Pad), width = Theme.S(W), textW = Theme.S(W - Pad - TextX);
            var icon = Theme.Label(Glyph(severity), Theme.Icons(18f));
            icon.ForeColor = IconColor(severity);
            icon.Location = new Point(pad - Theme.S(3), pad);

            var body = new Panel { BackColor = Theme.Window, Location = new Point(Theme.S(TextX), pad) };
            int split = text.IndexOf("\n\n", StringComparison.Ordinal), y = 0;
            if (split > 0)
                y = AddText(body, text.Substring(0, split), Theme.BodyStrong, 0, textW) + Theme.S(8);
            y = AddText(body, split > 0 ? text.Substring(split + 2) : text, Theme.Body, y, textW);
            int shown = Math.Min(y, Theme.S(MaxText));
            body.AutoScroll = y > shown;
            body.Size = new Size(textW + (y > shown ? SystemInformation.VerticalScrollBarWidth : 0), shown);

            var ok = AddButton(action ?? T.Get("btn_ok"), true, DialogResult.OK);
            FluentButton other = no != null ? AddButton(no, false, DialogResult.No) : null;
            FluentButton cancel = action != null ? AddButton(T.Get("btn_cancel"), false, DialogResult.Cancel) : null;
            int gap = Theme.S(8);
            int buttonsW = ok.Width + (other != null ? other.Width + gap : 0) + (cancel != null ? cancel.Width + gap : 0);
            if (buttonsW + pad * 2 > width)
                width = buttonsW + pad * 2;

            int top = pad + Math.Max(shown, icon.PreferredHeight) + Theme.S(24), right = width - pad;
            foreach (var b in new[] { cancel, other, ok })
            {
                if (b == null) continue;
                b.Location = new Point(right - b.Width, top);
                right = b.Left - gap;
            }
            foreach (var b in new[] { ok, other, cancel })
            {
                if (b != null) dialogButtons.Add(b);
            }
            Controls.Add(icon);
            Controls.Add(body);
            ClientSize = new Size(width, top + ok.Height + pad);
            ok.AccessibleDescription = text;        // read out with the focused button, like a message box
            ActiveControl = ok;
            Shown += (o, e) =>
            {
                Sound(severity).Play();
                if (PollController != null)
                {
                    prevPadMask = PollController();
                    padTimer = new Timer { Interval = 33 };
                    padTimer.Tick += OnPadTick;
                    padTimer.Start();
                }
            };
            FormClosed += (o, e) =>
            {
                if (padTimer != null) { padTimer.Stop(); padTimer.Dispose(); padTimer = null; }
            };
        }

        void OnPadTick(object sender, EventArgs e)
        {
            if (PollController == null || !ContainsFocus || dialogButtons.Count == 0)
                return;
            int cur = PollController();
            int pressed = (prevPadMask < 0) ? 0 : (cur & ~prevPadMask);
            prevPadMask = cur;
            if (pressed == 0)
                return;

            int idx = dialogButtons.IndexOf(ActiveControl as FluentButton);
            if (idx < 0) idx = 0;
            if ((pressed & 1) != 0 && dialogButtons.Count > 1)
            {
                Theme.FocusVisible = true;
                idx = (idx - 1 + dialogButtons.Count) % dialogButtons.Count;
                dialogButtons[idx].Focus();
                Invalidate(true);
            }
            else if ((pressed & 2) != 0 && dialogButtons.Count > 1)
            {
                Theme.FocusVisible = true;
                idx = (idx + 1) % dialogButtons.Count;
                dialogButtons[idx].Focus();
                Invalidate(true);
            }
            else if ((pressed & 4) != 0)
            {
                dialogButtons[idx].PerformClick();
            }
            else if ((pressed & 8) != 0)
            {
                DialogResult = DialogResult.Cancel;
            }
        }

        static int AddText(Control body, string text, Font font, int y, int width)
        {
            var l = Theme.Label(text, font);
            l.MaximumSize = new Size(width, 0);
            l.Margin = Padding.Empty;
            l.Location = new Point(0, y);
            body.Controls.Add(l);
            return y + l.GetPreferredSize(new Size(width, 0)).Height;
        }

        FluentButton AddButton(string text, bool accent, DialogResult result)
        {
            var b = Theme.Button(text, accent).Fit(112);
            b.Click += (o, e) => DialogResult = result;
            Controls.Add(b);
            return b;
        }

        static string Glyph(Severity s)
        {
            return s == Severity.Success ? Theme.GlyphCompleted : s == Severity.Warning ? Theme.GlyphWarning
                : s == Severity.Error ? Theme.GlyphError : Theme.GlyphInfo;
        }

        static Color IconColor(Severity s)
        {
            return s == Severity.Success ? Theme.Good : s == Severity.Warning ? Theme.Warn : s == Severity.Error ? Theme.Bad : Theme.Accent;
        }

        static SystemSound Sound(Severity s)
        {
            return s == Severity.Error ? SystemSounds.Hand : s == Severity.Warning ? SystemSounds.Exclamation : SystemSounds.Asterisk;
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
            if (keyData == (Keys.Control | Keys.C))
            {
                try { Clipboard.SetText(message); }
                catch (System.Runtime.InteropServices.ExternalException) { }
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
