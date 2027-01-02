using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CoCHD
{
    /// <summary>"Press a key": captures one key, mouse button or wheel step as the game's DirectInput code.</summary>
    class KeyBindDialog : Form
    {
        public GameKey? Result { get; private set; }

        [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint type);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);

        // Del: a short press binds Del, holding it for a second clears the binding
        const int ClearHoldMs = 1000;
        readonly Timer delTimer = new Timer { Interval = 50 };
        readonly Timer padTimer = new Timer { Interval = 40 };
        PadButtons prevPad;
        DateTime delDown;
        Label hint;

        public KeyBindDialog(GameAction action)
        {
            Text = action.Name;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Window;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(504, 156);
            KeyPreview = true;

            var title = Theme.Label(action.Name, Theme.Subtitle);
            title.Location = new Point(24, 18);
            title.AutoSize = false;
            title.Size = new Size(456, 30);
            hint = Theme.Label(T.Get("keys_press"), Theme.Body);
            hint.AutoSize = false;
            hint.Location = new Point(24, 58);
            hint.Size = new Size(456, 46);
            var esc = Theme.Label(T.Get("keys_esc"), Theme.Caption, Ink.Secondary);
            esc.AutoSize = false;
            esc.Location = new Point(24, 112);
            esc.Size = new Size(456, 24);
            Controls.AddRange(new Control[] { title, hint, esc });
            foreach (Control c in Controls)
                c.MouseDown += (o, e) => OnMouseDown(e);
            delTimer.Tick += (o, e) => DelTick();
            prevPad = Pad.Poll().Buttons;
            padTimer.Tick += (o, e) => PadTick();
            padTimer.Start();
            Theme.ScaleToDpi(this);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.StyleFrame(this);
        }

        // keys like Tab, arrows and Alt never reach KeyDown of a form: take everything here
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            const int WM_KEYDOWN = 0x100, WM_SYSKEYDOWN = 0x104;
            if (msg.Msg != WM_KEYDOWN && msg.Msg != WM_SYSKEYDOWN)
                return base.ProcessCmdKey(ref msg, keyData);
            var vk = keyData & Keys.KeyCode;
            if (vk == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                return true;
            }
            if (vk == Keys.Delete)
            {
                // auto-repeat while held (bit 30: key was already down) - the timer decides
                if ((((long)msg.LParam >> 30) & 1) == 0)
                {
                    delDown = DateTime.UtcNow;
                    delTimer.Start();
                }
                return true;
            }
            int dik = ToDik(vk, ((long)msg.LParam & (1 << 24)) != 0, (int)(((long)msg.LParam >> 16) & 0xFF));
            if (dik > 0)
                Finish(GameKey.Key(dik));
            return true;
        }

        static int ToDik(Keys vk, bool extended, int scan)
        {
            // left/right of the modifiers: Windows reports the generic key
            switch (vk)
            {
                case Keys.ShiftKey: return (GetAsyncKeyState(0xA1) & 0x8000) != 0 ? 0x36 : 0x2A;
                case Keys.ControlKey: return (GetAsyncKeyState(0xA3) & 0x8000) != 0 ? 0x9D : 0x1D;
                case Keys.Menu: return (GetAsyncKeyState(0xA5) & 0x8000) != 0 ? 0xB8 : 0x38;
            }
            if (scan == 0)
                scan = (int)MapVirtualKey((uint)vk, 0);
            if (scan == 0 || scan > 0x7F)
                return 0;
            // DirectInput key codes are the set-1 scan codes, extended keys with bit 7 set
            return scan | (extended ? 0x80 : 0);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            switch (e.Button)
            {
                case MouseButtons.Left: Finish(GameKey.Button(GameKey.MouseLeft)); break;
                case MouseButtons.Right: Finish(GameKey.Button(GameKey.MouseRight)); break;
                case MouseButtons.Middle: Finish(GameKey.Button(GameKey.MouseMiddle)); break;
                case MouseButtons.XButton1: Finish(GameKey.Button(GameKey.Mouse4)); break;
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            Finish(GameKey.Button(e.Delta > 0 ? GameKey.WheelUp : GameKey.WheelDown));
        }

        void DelTick()
        {
            double held = (DateTime.UtcNow - delDown).TotalMilliseconds;
            if ((GetAsyncKeyState((int)Keys.Delete) & 0x8000) == 0)
            {
                delTimer.Stop();
                Finish(GameKey.Key(0xD3)); // released early: bind Del itself
            }
            else if (held >= ClearHoldMs)
            {
                delTimer.Stop();
                Finish(GameKey.None);
            }
            else
                hint.Text = T.Get("keys_press") + "  " + new string('■', 1 + (int)(held * 5 / ClearHoldMs));
        }

        void PadTick()
        {
            PadState st = Pad.Poll();
            PadButtons btns = st.Connected ? st.Buttons : PadButtons.None;
            PadButtons pressed = btns & ~prevPad;
            prevPad = btns;
            if ((pressed & (PadButtons.B | PadButtons.Back)) != 0)
            {
                padTimer.Stop();
                DialogResult = DialogResult.Cancel;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                delTimer.Dispose();
                padTimer.Dispose();
            }
            base.Dispose(disposing);
        }

        void Finish(GameKey k)
        {
            Result = k;
            DialogResult = DialogResult.OK;
        }
    }
}
