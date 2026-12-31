// MIT License - Copyright (c) 2026 Corey Willis
// Clean-room vector controller button mapping preview for Xbox and PlayStation layouts.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace CoCHD
{
    sealed class ControllerDiagramCard : CardPanel
    {
        bool _playstation;
        readonly Button _btnXbox;
        readonly Button _btnPlayStation;
        readonly ControllerDiagramCanvas _canvas;

        public bool PlayStation
        {
            get { return _playstation; }
            set
            {
                if (_playstation == value) return;
                _playstation = value;
                _canvas.PlayStation = value;
                UpdateButtons();
                _canvas.Invalidate();
            }
        }

        public ControllerDiagramCard(bool defaultPlayStation)
        {
            _playstation = defaultPlayStation;
            Width = Theme.S(700);
            Height = Theme.S(342);
            Margin = new Padding(0, 0, 0, Theme.S(10));

            Controls.Add(new Label
            {
                Text = Theme.GlyphGamepad,
                Font = Theme.Icon16,
                ForeColor = Theme.Accent,
                BackColor = Color.Transparent,
                Left = Theme.S(16),
                Top = Theme.S(14),
                Width = Theme.S(28),
                Height = Theme.S(28),
                TextAlign = ContentAlignment.MiddleCenter,
            });
            Controls.Add(new Label
            {
                Text = "Controller button layout",
                Font = Theme.Subtitle,
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Left = Theme.S(54),
                Top = Theme.S(15),
                Width = Theme.S(320),
                Height = Theme.S(24),
            });

            _btnXbox = MakeToggleBtn("Xbox", () => PlayStation = false);
            _btnPlayStation = MakeToggleBtn("PlayStation", () => PlayStation = true);
            Controls.Add(_btnXbox);
            Controls.Add(_btnPlayStation);

            _canvas = new ControllerDiagramCanvas(_playstation)
            {
                Left = Theme.S(16),
                Top = Theme.S(50),
                Width = Width - Theme.S(32),
                Height = Height - Theme.S(62),
            };
            Controls.Add(_canvas);

            UpdateButtons();
            LayoutChildren();
            Resize += (s, e) => LayoutChildren();
        }

        Button MakeToggleBtn(string label, Action onClick)
        {
            var b = new Button
            {
                Text = label,
                Width = Theme.S(96),
                Height = Theme.S(28),
                FlatStyle = FlatStyle.Flat,
                Font = Theme.Caption,
                Cursor = Cursors.Hand,
                UseMnemonic = false,
            };
            b.FlatAppearance.BorderSize = 1;
            b.Click += (s, e) => onClick();
            return b;
        }

        void UpdateButtons()
        {
            StyleBtn(_btnXbox, !_playstation);
            StyleBtn(_btnPlayStation, _playstation);
        }

        static void StyleBtn(Button b, bool active)
        {
            b.BackColor = active ? Theme.Accent : Theme.Control;
            b.ForeColor = active ? Theme.OnAccent : Theme.TextSecondary;
            b.FlatAppearance.BorderColor = active ? Theme.Accent : Theme.ControlStroke;
        }

        void LayoutChildren()
        {
            int pad = Theme.S(16);
            int right = Width - pad;
            _btnPlayStation.Left = right - _btnPlayStation.Width;
            _btnPlayStation.Top = Theme.S(13);
            _btnXbox.Left = _btnPlayStation.Left - Theme.S(6) - _btnXbox.Width;
            _btnXbox.Top = Theme.S(13);
            _canvas.Width = Math.Max(Theme.S(420), Width - pad * 2);
            _canvas.Height = Math.Max(Theme.S(220), Height - Theme.S(62));
        }
    }

    sealed class ControllerDiagramCanvas : Control
    {
        public bool PlayStation;

        public ControllerDiagramCanvas(bool playStation)
        {
            PlayStation = playStation;
            DoubleBuffered = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Theme.CardLit);

            float w = Width;
            float h = Height;
            float cx = w * 0.5f;
            float cy = h * 0.45f;
            float scale = Math.Min(w / 660f, h / 276f);
            if (scale < 0.55f) scale = 0.55f;

            // Controller body dimensions
            float bw = 228f * scale;
            float bh = 128f * scale;
            float bx = cx - bw * 0.5f;
            float by = cy - bh * 0.5f;

            Color bodyFill = Theme.Dark ? Color.FromArgb(46, 46, 54) : Color.FromArgb(236, 238, 244);
            Color bodyStroke = Theme.Dark ? Color.FromArgb(94, 94, 110) : Color.FromArgb(170, 174, 186);
            Color wellFill = Theme.Dark ? Color.FromArgb(30, 30, 36) : Color.FromArgb(214, 218, 226);
            Color capFill = Theme.Dark ? Color.FromArgb(72, 72, 84) : Color.FromArgb(248, 249, 252);
            Color capStroke = Theme.Dark ? Color.FromArgb(124, 124, 142) : Color.FromArgb(148, 152, 164);
            Color lineCol = Theme.Dark ? Color.FromArgb(115, 115, 134) : Color.FromArgb(156, 160, 174);

            // Bumpers and triggers
            using (var trigBrush = new SolidBrush(wellFill))
            using (var trigPen = new Pen(bodyStroke, 1.2f * scale))
            {
                DrawRoundRect(g, trigBrush, trigPen, bx + 28f * scale, by - 14f * scale, 48f * scale, 16f * scale, 5f * scale);
                DrawRoundRect(g, trigBrush, trigPen, bx + bw - 76f * scale, by - 14f * scale, 48f * scale, 16f * scale, 5f * scale);
                DrawRoundRect(g, trigBrush, trigPen, bx + 22f * scale, by - 4f * scale, 58f * scale, 12f * scale, 4f * scale);
                DrawRoundRect(g, trigBrush, trigPen, bx + bw - 80f * scale, by - 4f * scale, 58f * scale, 12f * scale, 4f * scale);
            }

            // Main controller silhouette (clean geometric handles + bridge)
            using (var body = new GraphicsPath())
            {
                float r = 26f * scale;
                // Left grip
                body.AddEllipse(bx - 16f * scale, by + 26f * scale, 74f * scale, 108f * scale);
                // Right grip
                body.AddEllipse(bx + bw - 58f * scale, by + 26f * scale, 74f * scale, 108f * scale);
                // Center shell
                using (var shell = RoundRectPath(bx + 10f * scale, by + 4f * scale, bw - 20f * scale, 88f * scale, r))
                {
                    body.AddPath(shell, false);
                }
                using (var fb = new SolidBrush(bodyFill))
                    g.FillPath(fb, body);
                using (var sp = new Pen(bodyStroke, 1.6f * scale))
                    g.DrawPath(sp, body);
            }
            // Smooth inner fill to cover overlapping ellipse seams
            using (var inner = RoundRectPath(bx + 12f * scale, by + 6f * scale, bw - 24f * scale, 84f * scale, 24f * scale))
            using (var fb = new SolidBrush(bodyFill))
                g.FillPath(fb, inner);

            // Key control positions depend on Xbox vs PlayStation layout
            PointF ltPt = new PointF(bx + 52f * scale, by - 8f * scale);
            PointF lbPt = new PointF(bx + 51f * scale, by + 2f * scale);
            PointF rtPt = new PointF(bx + bw - 52f * scale, by - 8f * scale);
            PointF rbPt = new PointF(bx + bw - 51f * scale, by + 2f * scale);

            PointF viewPt = new PointF(cx - 24f * scale, by + (PlayStation ? 22f : 34f) * scale);
            PointF menuPt = new PointF(cx + 24f * scale, by + (PlayStation ? 22f : 34f) * scale);

            PointF lsPt = PlayStation
                ? new PointF(cx - 38f * scale, by + 70f * scale)
                : new PointF(bx + 52f * scale, by + 38f * scale);
            PointF dpadPt = PlayStation
                ? new PointF(bx + 44f * scale, by + 38f * scale)
                : new PointF(cx - 38f * scale, by + 70f * scale);
            PointF facePt = new PointF(bx + bw - 48f * scale, by + 38f * scale);
            PointF rsPt = new PointF(cx + 38f * scale, by + 70f * scale);

            // Touchpad on PlayStation
            RectangleF touchRect = new RectangleF(cx - 28f * scale, by + 12f * scale, 56f * scale, 24f * scale);
            if (PlayStation)
            {
                using (var tb = new SolidBrush(wellFill))
                using (var tp = new Pen(Theme.Accent, 1.3f * scale))
                    DrawRoundRect(g, tb, tp, touchRect.X, touchRect.Y, touchRect.Width, touchRect.Height, 5f * scale);
                // Share / Options pills beside touchpad
                using (var sb = new SolidBrush(capFill))
                using (var sp = new Pen(capStroke, 1f * scale))
                {
                    DrawRoundRect(g, sb, sp, cx - 38f * scale, by + 18f * scale, 6f * scale, 10f * scale, 3f * scale);
                    DrawRoundRect(g, sb, sp, cx + 32f * scale, by + 18f * scale, 6f * scale, 10f * scale, 3f * scale);
                }
            }
            else
            {
                // Xbox Guide button
                using (var gb = new SolidBrush(capFill))
                using (var gp = new Pen(Theme.Accent, 1.4f * scale))
                {
                    g.FillEllipse(gb, cx - 9f * scale, by + 14f * scale, 18f * scale, 18f * scale);
                    g.DrawEllipse(gp, cx - 9f * scale, by + 14f * scale, 18f * scale, 18f * scale);
                }
                using (var sb = new SolidBrush(capFill))
                using (var sp = new Pen(capStroke, 1f * scale))
                {
                    g.FillEllipse(sb, viewPt.X - 5f * scale, viewPt.Y - 5f * scale, 10f * scale, 10f * scale);
                    g.DrawEllipse(sp, viewPt.X - 5f * scale, viewPt.Y - 5f * scale, 10f * scale, 10f * scale);
                    g.FillEllipse(sb, menuPt.X - 5f * scale, menuPt.Y - 5f * scale, 10f * scale, 10f * scale);
                    g.DrawEllipse(sp, menuPt.X - 5f * scale, menuPt.Y - 5f * scale, 10f * scale, 10f * scale);
                }
            }

            // Sticks
            DrawStick(g, lsPt, scale, wellFill, capFill, capStroke);
            DrawStick(g, rsPt, scale, wellFill, capFill, capStroke);

            // D-Pad
            DrawDPad(g, dpadPt, scale, capFill, capStroke);

            // Face buttons
            float fd = 13f * scale;
            DrawFaceButton(g, facePt.X, facePt.Y - fd, scale, PlayStation ? "△" : "Y", capFill, capStroke);
            DrawFaceButton(g, facePt.X - fd, facePt.Y, scale, PlayStation ? "□" : "X", capFill, capStroke);
            DrawFaceButton(g, facePt.X + fd, facePt.Y, scale, PlayStation ? "○" : "B", capFill, capStroke);
            DrawFaceButton(g, facePt.X, facePt.Y + fd, scale, PlayStation ? "×" : "A", capFill, capStroke);

            // Callout labels on left and right sides
            float leftTextRight = bx - 28f * scale;
            float rightTextLeft = bx + bw + 28f * scale;

            using (var linePen = new Pen(lineCol, 1f))
            using (var dotBrush = new SolidBrush(Theme.Accent))
            using (var titleFont = new Font(Theme.Caption.FontFamily, Math.Max(10f, 11.5f * scale), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var subFont = new Font(Theme.Caption.FontFamily, Math.Max(9.5f, 10.5f * scale), FontStyle.Regular, GraphicsUnit.Pixel))
            using (var titleBrush = new SolidBrush(Theme.Text))
            using (var subBrush = new SolidBrush(Theme.TextSecondary))
            {
                // Left column
                DrawCallout(g, w, scale, linePen, dotBrush, titleFont, subFont, titleBrush, subBrush,
                    ltPt, leftTextRight, by - 4f * scale, true,
                    PlayStation ? "L2" : "LT", "Aim / Iron Sights");
                DrawCallout(g, w, scale, linePen, dotBrush, titleFont, subFont, titleBrush, subBrush,
                    lbPt, leftTextRight, by + 26f * scale, true,
                    PlayStation ? "L1" : "LB", "Quick Heal");
                DrawCallout(g, w, scale, linePen, dotBrush, titleFont, subFont, titleBrush, subBrush,
                    viewPt, leftTextRight, by + 56f * scale, true,
                    PlayStation ? "Share / Create" : "View", "Inventory");
                DrawCallout(g, w, scale, linePen, dotBrush, titleFont, subFont, titleBrush, subBrush,
                    lsPt, leftTextRight, by + 88f * scale, true,
                    "Left Stick / L3", "Move (360°) · L3 Lean / Sneak");
                DrawCallout(g, w, scale, linePen, dotBrush, titleFont, subFont, titleBrush, subBrush,
                    dpadPt, leftTextRight, by + 122f * scale, true,
                    "D-Pad", "L/R Lean · Up Skip · Down Holster");

                // Right column
                DrawCallout(g, w, scale, linePen, dotBrush, titleFont, subFont, titleBrush, subBrush,
                    rtPt, rightTextLeft, by - 4f * scale, false,
                    PlayStation ? "R2" : "RT", "Fire / Attack");
                DrawCallout(g, w, scale, linePen, dotBrush, titleFont, subFont, titleBrush, subBrush,
                    rbPt, rightTextLeft, by + 26f * scale, false,
                    PlayStation ? "R1" : "RB", "Cycle Weapons");
                DrawCallout(g, w, scale, linePen, dotBrush, titleFont, subFont, titleBrush, subBrush,
                    menuPt, rightTextLeft, by + 56f * scale, false,
                    PlayStation ? "Options" : "Menu", "Pause / Menu");
                DrawCallout(g, w, scale, linePen, dotBrush, titleFont, subFont, titleBrush, subBrush,
                    facePt, rightTextLeft, by + 88f * scale, false,
                    PlayStation ? "△ □ × ○" : "Y X A B", "Jump · Reload · Action · Crouch");
                DrawCallout(g, w, scale, linePen, dotBrush, titleFont, subFont, titleBrush, subBrush,
                    rsPt, rightTextLeft, by + 122f * scale, false,
                    "Right Stick / R3", "Look / Aim · Hold R3 Sneak");
            }

            // Bottom hint bar
            string hint = PlayStation
                ? "Touchpad: Mouse Cursor (Bluetooth & USB)   ·   Menus: D-Pad / Stick navigates, Cross confirms, Circle goes back"
                : "Menus: D-Pad or Stick navigates, A confirms, B goes back   ·   LB / RB switches launcher tabs";
            using (var hb = new SolidBrush(Theme.TextSecondary))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.DrawString(hint, Theme.Caption, hb, new RectangleF(4f, h - Theme.S(24), w - 8f, Theme.S(22)), sf);
            }
        }

        static void DrawCallout(Graphics g, float canvasW, float scale, Pen pen, Brush dot, Font titleFont, Font subFont, Brush titleBrush, Brush subBrush,
            PointF anchor, float labelEdgeX, float labelY, bool leftSide, string title, string subtitle)
        {
            float elbowX = leftSide ? anchor.X - 10f * scale : anchor.X + 10f * scale;
            float lineEndX = leftSide ? labelEdgeX + 6f * scale : labelEdgeX - 6f * scale;
            float dotR = 2.5f * scale;
            g.DrawLine(pen, anchor.X, anchor.Y, elbowX, labelY);
            g.DrawLine(pen, elbowX, labelY, lineEndX, labelY);
            g.FillEllipse(dot, anchor.X - dotR, anchor.Y - dotR, dotR * 2f, dotR * 2f);

            using (var fmt = new StringFormat
            {
                Alignment = leftSide ? StringAlignment.Far : StringAlignment.Near,
                LineAlignment = StringAlignment.Near,
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap,
            })
            {
                float boxW = Math.Max(80f * scale, leftSide ? labelEdgeX : (canvasW - labelEdgeX));
                float boxX = leftSide ? (labelEdgeX - boxW) : labelEdgeX;
                float rowH = Math.Max(14f, 16f * scale);
                g.DrawString(title, titleFont, titleBrush, new RectangleF(boxX, labelY - rowH + 2f * scale, boxW, rowH), fmt);
                g.DrawString(subtitle, subFont, subBrush, new RectangleF(boxX, labelY + 1f * scale, boxW, rowH), fmt);
            }
        }

        static void DrawStick(Graphics g, PointF c, float scale, Color well, Color cap, Color stroke)
        {
            float ro = 16f * scale;
            float ri = 11f * scale;
            using (var wb = new SolidBrush(well))
            using (var cb = new SolidBrush(cap))
            using (var sp = new Pen(stroke, 1.2f * scale))
            {
                g.FillEllipse(wb, c.X - ro, c.Y - ro, ro * 2f, ro * 2f);
                g.FillEllipse(cb, c.X - ri, c.Y - ri, ri * 2f, ri * 2f);
                g.DrawEllipse(sp, c.X - ri, c.Y - ri, ri * 2f, ri * 2f);
            }
        }

        static void DrawDPad(Graphics g, PointF c, float scale, Color fill, Color stroke)
        {
            float a = 5f * scale;
            float b = 13f * scale;
            using (var p = new GraphicsPath())
            {
                p.AddPolygon(new[]
                {
                    new PointF(c.X - a, c.Y - b), new PointF(c.X + a, c.Y - b),
                    new PointF(c.X + a, c.Y - a), new PointF(c.X + b, c.Y - a),
                    new PointF(c.X + b, c.Y + a), new PointF(c.X + a, c.Y + a),
                    new PointF(c.X + a, c.Y + b), new PointF(c.X - a, c.Y + b),
                    new PointF(c.X - a, c.Y + a), new PointF(c.X - b, c.Y + a),
                    new PointF(c.X - b, c.Y - a), new PointF(c.X - a, c.Y - a),
                });
                using (var fb = new SolidBrush(fill))
                using (var sp = new Pen(stroke, 1.1f * scale))
                {
                    g.FillPath(fb, p);
                    g.DrawPath(sp, p);
                }
            }
        }

        static void DrawFaceButton(Graphics g, float x, float y, float scale, string glyph, Color fill, Color stroke)
        {
            float r = 6.8f * scale;
            using (var fb = new SolidBrush(fill))
            using (var sp = new Pen(stroke, 1.0f * scale))
            using (var f = new Font(Theme.Caption.FontFamily, Math.Max(7.5f, 8.6f * scale), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var tb = new SolidBrush(Theme.Text))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.FillEllipse(fb, x - r, y - r, r * 2f, r * 2f);
                g.DrawEllipse(sp, x - r, y - r, r * 2f, r * 2f);
                g.DrawString(glyph, f, tb, new RectangleF(x - r, y - r, r * 2f, r * 2f), sf);
            }
        }

        static GraphicsPath RoundRectPath(float x, float y, float w, float h, float r)
        {
            var path = new GraphicsPath();
            float d = Math.Min(r * 2f, Math.Min(w, h));
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + w - d, y, d, d, 270, 90);
            path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            path.AddArc(x, y + h - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        static void DrawRoundRect(Graphics g, Brush fill, Pen stroke, float x, float y, float w, float h, float r)
        {
            using (var path = RoundRectPath(x, y, w, h, r))
            {
                g.FillPath(fill, path);
                g.DrawPath(stroke, path);
            }
        }
    }
}
