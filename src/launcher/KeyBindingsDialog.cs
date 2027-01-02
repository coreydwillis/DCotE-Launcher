// MIT License - Copyright (c) 2026 Corey Willis
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace CoCHD
{
    /// <summary>Dark-themed editor for the 18 game actions in Configuration.Data.</summary>
    sealed class KeyBindingsEditorDialog : Form
    {
        readonly GameOptions _options;
        readonly List<GameAction> _actions;
        readonly List<Label> _valueLabels = new List<Label>();
        readonly Timer _padTimer = new Timer { Interval = 40 };
        PadButtons _prevPad;

        public KeyBindingsEditorDialog(GameOptions options)
        {
            _options = options;
            _actions = options.ReadActions();

            Text = T.Get("keys_title");
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Window;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(Theme.S(560), Theme.S(540));

            var topBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = Theme.S(54),
                BackColor = Theme.Window,
                Padding = new Padding(Theme.S(20), Theme.S(12), Theme.S(20), Theme.S(8)),
            };
            var lblTitle = Theme.Label(T.Get("keys_title"), Theme.Subtitle);
            lblTitle.Dock = DockStyle.Left;
            lblTitle.AutoSize = true;

            var btnOriginal = new FluentButton { Text = T.Get("keys_original"), Height = Theme.S(30), Dock = DockStyle.Right };
            btnOriginal.Fit(92);
            btnOriginal.Click += (s, e) => { _options.ApplyLayout(false); RefreshLabels(); };

            var gapTop = new Panel { Dock = DockStyle.Right, Width = Theme.S(8), BackColor = Color.Transparent };
            var btnModern = new FluentButton { Text = T.Get("keys_modern"), Height = Theme.S(30), Dock = DockStyle.Right };
            btnModern.Fit(126);
            btnModern.Click += (s, e) => { _options.ApplyLayout(true); RefreshLabels(); };

            topBar.Controls.Add(lblTitle);
            topBar.Controls.Add(btnOriginal);
            topBar.Controls.Add(gapTop);
            topBar.Controls.Add(btnModern);

            var bottomBar = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = Theme.S(58),
                BackColor = Theme.Window,
                Padding = new Padding(Theme.S(20), Theme.S(10), Theme.S(20), Theme.S(14)),
            };
            var btnSave = new FluentButton { Text = "Save", Primary = true, Width = Theme.S(104), Height = Theme.S(34), Dock = DockStyle.Right };
            btnSave.Click += (s, e) =>
            {
                try
                {
                    _options.Save();
                    DialogResult = DialogResult.OK;
                }
                catch (Exception ex)
                {
                    MessageDialog.Show(this, Text, ex.Message, Severity.Error);
                }
            };
            var gapBot = new Panel { Dock = DockStyle.Right, Width = Theme.S(8), BackColor = Color.Transparent };
            var btnCancel = new FluentButton { Text = "Cancel", Width = Theme.S(104), Height = Theme.S(34), Dock = DockStyle.Right };
            btnCancel.Click += (s, e) => DialogResult = DialogResult.Cancel;
            bottomBar.Controls.Add(btnCancel);
            bottomBar.Controls.Add(gapBot);
            bottomBar.Controls.Add(btnSave);

            var scroll = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = Theme.Window,
                Padding = new Padding(Theme.S(20), Theme.S(4), Theme.S(20), Theme.S(8)),
            };
            scroll.HandleCreated += (s, e) => Theme.StyleScrollBars(scroll);

            var stack = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Top,
                BackColor = Theme.Window,
            };

            int rowW = Theme.S(496);
            foreach (var action in _actions)
            {
                var captured = action;
                var row = new CardPanel
                {
                    Width = rowW,
                    Height = Theme.S(44),
                    Margin = new Padding(0, 0, 0, Theme.S(6)),
                };
                var lblName = new Label
                {
                    Text = captured.Name,
                    Font = Theme.BodyStrong,
                    ForeColor = Theme.Text,
                    BackColor = Color.Transparent,
                    Left = Theme.S(14),
                    Top = Theme.S(11),
                    Width = Theme.S(210),
                    Height = Theme.S(22),
                };
                var lblKey = new Label
                {
                    Text = GameOptions.FormatKey(captured.Binding),
                    Font = Theme.Body,
                    ForeColor = Theme.TextSecondary,
                    BackColor = Color.Transparent,
                    Left = Theme.S(230),
                    Top = Theme.S(11),
                    Width = Theme.S(150),
                    Height = Theme.S(22),
                    TextAlign = ContentAlignment.MiddleRight,
                };
                var btnRebind = new FluentButton
                {
                    Text = T.Get("keys_edit"),
                    Height = Theme.S(28),
                    Top = Theme.S(8),
                };
                btnRebind.Fit(84);
                btnRebind.Left = rowW - Theme.S(12) - btnRebind.Width;
                btnRebind.Click += (s, e) =>
                {
                    using (var dlg = new KeyBindDialog(captured))
                    {
                        if (dlg.ShowDialog(this) == DialogResult.OK && dlg.Result.HasValue)
                        {
                            _options.SetAction(captured, dlg.Result.Value);
                            RefreshLabels();
                        }
                    }
                };
                row.Controls.AddRange(new Control[] { lblName, lblKey, btnRebind });
                stack.Controls.Add(row);
                _valueLabels.Add(lblKey);
            }

            scroll.Controls.Add(stack);
            Controls.Add(scroll);
            Controls.Add(bottomBar);
            Controls.Add(topBar);
            _prevPad = Pad.Poll().Buttons;
            _padTimer.Tick += (s, e) => PadTick();
            _padTimer.Start();
        }

        void PadTick()
        {
            PadState st = Pad.Poll();
            PadButtons btns = st.Connected ? st.Buttons : PadButtons.None;
            PadButtons pressed = btns & ~_prevPad;
            _prevPad = btns;
            if (Form.ActiveForm == this && (pressed & (PadButtons.B | PadButtons.Back)) != 0)
            {
                _padTimer.Stop();
                DialogResult = DialogResult.Cancel;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _padTimer.Dispose();
            base.Dispose(disposing);
        }

        void RefreshLabels()
        {
            var latest = _options.ReadActions();
            for (int i = 0; i < latest.Count && i < _valueLabels.Count; i++)
            {
                _actions[i].Binding = latest[i].Binding;
                _valueLabels[i].Text = GameOptions.FormatKey(latest[i].Binding);
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.StyleFrame(this);
        }
    }
}
