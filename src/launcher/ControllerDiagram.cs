// MIT License - Copyright (c) 2026 Corey Willis
// Clean-room vector controller button mapping preview for Xbox, PlayStation, and Nintendo layouts.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace CoCHD
{
    enum PadLayoutStyle { Xbox = 0, PlayStation = 1, Nintendo = 2 }

    sealed class ControllerDiagramCard : CardPanel
    {
        PadLayoutStyle _style;
        readonly Button _btnXbox;
        readonly Button _btnPlayStation;
        readonly Button _btnNintendo;
        readonly ControllerDiagramCanvas _canvas;

        public static readonly string[] TouchpadActions = { "None", "Back (Share)", "Start (Options)", "A (Cross)", "B (Circle)", "X (Square)", "Y (Triangle)", "LB (L1)", "RB (R1)", "L3", "R3", "D-pad up", "D-pad down", "D-pad left", "D-pad right" };

        public void SetBindings(int[] binds, int radial)
        {
            _canvas.Binds = binds;
            _canvas.Radial = radial;
            _canvas.Invalidate();
        }

        public void SetTouchpad(int mode, int left, int right)
        {
            _canvas.TouchpadMode = mode;
            _canvas.TouchpadLeft = left;
            _canvas.TouchpadRight = right;
            _canvas.Invalidate();
        }

        public PadLayoutStyle Style
        {
            get { return _style; }
            set
            {
                if (_style == value) return;
                _style = value;
                _canvas.Style = value;
                UpdateButtons();
                _canvas.Invalidate();
            }
        }

        public bool PlayStation
        {
            get { return _style == PadLayoutStyle.PlayStation; }
            set { Style = value ? PadLayoutStyle.PlayStation : PadLayoutStyle.Xbox; }
        }

        public ControllerDiagramCard(bool defaultPlayStation)
        {
            _style = defaultPlayStation ? PadLayoutStyle.PlayStation : PadLayoutStyle.Xbox;
            Width = Theme.S(700);
            Height = Theme.S(364);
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

            _btnXbox = MakeToggleBtn("Xbox", () => Style = PadLayoutStyle.Xbox);
            _btnPlayStation = MakeToggleBtn("PlayStation", () => Style = PadLayoutStyle.PlayStation);
            _btnNintendo = MakeToggleBtn("Nintendo", () => Style = PadLayoutStyle.Nintendo);
            Controls.Add(_btnXbox);
            Controls.Add(_btnPlayStation);
            Controls.Add(_btnNintendo);

            _canvas = new ControllerDiagramCanvas(_style)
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
            StyleBtn(_btnXbox, _style == PadLayoutStyle.Xbox);
            StyleBtn(_btnPlayStation, _style == PadLayoutStyle.PlayStation);
            StyleBtn(_btnNintendo, _style == PadLayoutStyle.Nintendo);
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
            _btnNintendo.Left = right - _btnNintendo.Width;
            _btnNintendo.Top = Theme.S(13);
            _btnPlayStation.Left = _btnNintendo.Left - Theme.S(6) - _btnPlayStation.Width;
            _btnPlayStation.Top = Theme.S(13);
            _btnXbox.Left = _btnPlayStation.Left - Theme.S(6) - _btnXbox.Width;
            _btnXbox.Top = Theme.S(13);
            _canvas.Width = Math.Max(Theme.S(420), Width - pad * 2);
            _canvas.Height = Math.Max(Theme.S(220), Height - Theme.S(62));
        }
    }

    sealed class ControllerDiagramCanvas : Control
    {
        public PadLayoutStyle Style;
        bool PlayStation { get { return Style == PadLayoutStyle.PlayStation; } }
        bool Nintendo { get { return Style == PadLayoutStyle.Nintendo; } }
        public int TouchpadMode;
        /// <summary>What each button does (PatchSettings.PadBind), or null for the default layout.</summary>
        public int[] Binds;
        /// <summary>The weapon wheel's button: 0 off, or 1 to 12 in the order of Binds.</summary>
        public int Radial;

        static readonly string[] ActionLabels = { "None", "Action", "Crouch", "Reload", "Jump", "Quick Heal", "Inventory", "Sneak", "Skip", "Holster", "Lean Left", "Lean Right", "Cycle Weapons" };
        static readonly int[] DefaultBinds = { 1, 2, 3, 4, 5, 12, 7, 6, 8, 9, 10, 11 };
        // Buttons in the order of the bindings: A B X Y LB RB R3 Back, D-pad up down left right.
        static readonly string[] XboxButtons = { "A", "B", "X", "Y", "LB", "RB", "R3", "View", "D-pad up", "D-pad down", "D-pad left", "D-pad right" };
        static readonly string[] PlayStationButtons = { "Cross", "Circle", "Square", "Triangle", "L1", "R1", "R3", "Share / Create", "D-pad up", "D-pad down", "D-pad left", "D-pad right" };
        static readonly string[] NintendoButtons = { "B", "A", "Y", "X", "L", "R", "R3", "Minus (-)", "D-pad up", "D-pad down", "D-pad left", "D-pad right" };

        string Act(int button)
        {
            int[] b = (Binds != null && Binds.Length == DefaultBinds.Length) ? Binds : DefaultBinds;
            int a = b[button];
            return ActionLabels[a >= 0 && a < ActionLabels.Length ? a : 0];
        }

        bool DefaultLayout()
        {
            if (Binds == null) return true;
            if (Binds.Length != DefaultBinds.Length) return true;
            for (int i = 0; i < DefaultBinds.Length; i++) if (Binds[i] != DefaultBinds[i]) return false;
            return true;
        }

        string DPadText()
        {
            if (DefaultLayout()) return "L/R Lean · Up Skip · Down Holster";
            return "Up " + Act(8) + " · Down " + Act(9) + " · Left " + Act(10) + " · Right " + Act(11);
        }

        string WheelHint()
        {
            string[] names = PlayStation ? PlayStationButtons : Nintendo ? NintendoButtons : XboxButtons;
            return "Weapon wheel: hold " + names[Radial - 1] + ", point the right stick, let go";
        }
        public int TouchpadLeft = 1;
        public int TouchpadRight = 2;

        static string TouchpadName(int i)
        {
            string[] n = ControllerDiagramCard.TouchpadActions;
            return (i >= 0 && i < n.Length) ? n[i] : n[0];
        }

        string TouchpadHint()
        {
            if (TouchpadMode != 1) return "Touchpad: Mouse Cursor (Bluetooth & USB)";
            return "Touchpad: click left = " + TouchpadName(TouchpadLeft) + ", right = " + TouchpadName(TouchpadRight);
        }

        public ControllerDiagramCanvas(PadLayoutStyle style)
        {
            Style = style;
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
            string hint = PlayStation
                ? TouchpadHint() + "   ·   Menus: D-Pad / Stick navigates, Cross confirms, Circle goes back"
                : Nintendo
                    ? "Switch Pro: USB & Bluetooth (gyro supported)   ·   Menus: B confirms, A goes back"
                    : "Menus: D-Pad or Stick navigates, A confirms, B goes back   ·   LB / RB switches launcher tabs";
            if (Radial >= 1 && Radial <= 12)
                hint = (PlayStation ? TouchpadHint() + "   ·   " : "") + WheelHint();
            float hintPadX = Theme.S(8);
            float hintW = Math.Max(100f, w - hintPadX * 2f);
            float hintH;
            using (var hintFmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                SizeF measured = g.MeasureString(hint, Theme.Caption, new SizeF(hintW, Theme.S(120)), hintFmt);
                hintH = Math.Max(Theme.S(24), (float)Math.Ceiling(measured.Height) + Theme.S(8));
            }
            float diagramH = Math.Max(120f, h - hintH - Theme.S(6));
            float cx = w * 0.5f;
            float cy = diagramH * 0.48f;
            float scale = Math.Min(w / 660f, diagramH / 245f);
            if (scale < 0.55f) scale = 0.55f;

            Func<float, float, PointF> P = (x, y) => new PointF(cx + x * scale, cy + y * scale);

            Color bodyTop = Theme.Dark ? Color.FromArgb(62, 62, 74) : Color.FromArgb(246, 247, 251);
            Color bodyBot = Theme.Dark ? Color.FromArgb(36, 36, 44) : Color.FromArgb(218, 222, 232);
            Color bodyStroke = Theme.Dark ? Color.FromArgb(108, 108, 126) : Color.FromArgb(156, 162, 178);
            Color trimFill = Theme.Dark ? Color.FromArgb(28, 28, 34) : Color.FromArgb(46, 48, 58);
            Color wellFill = Theme.Dark ? Color.FromArgb(24, 24, 30) : Color.FromArgb(202, 207, 218);
            Color capTop = Theme.Dark ? Color.FromArgb(84, 84, 98) : Color.FromArgb(250, 251, 254);
            Color capBot = Theme.Dark ? Color.FromArgb(52, 52, 62) : Color.FromArgb(222, 226, 236);
            Color capStroke = Theme.Dark ? Color.FromArgb(132, 132, 152) : Color.FromArgb(142, 148, 164);
            Color lineCol = Theme.Dark ? Color.FromArgb(115, 115, 134) : Color.FromArgb(150, 156, 172);
            Color shadowCol = Theme.Dark ? Color.FromArgb(60, 0, 0, 0) : Color.FromArgb(28, 20, 25, 40);

            // Triggers and bumpers behind the shoulders
            using (var trigPath = BuildShoulderPath(P, -78f, -44f, -66f, -54f))
            using (var trigPathR = BuildShoulderPath(P, 44f, 78f, -66f, -54f))
            using (var bumpPath = BuildShoulderPath(P, -86f, -38f, -58f, -44f))
            using (var bumpPathR = BuildShoulderPath(P, 38f, 86f, -58f, -44f))
            using (var tb = new SolidBrush(wellFill))
            using (var bb = new SolidBrush(Theme.Dark ? Color.FromArgb(50, 50, 62) : Color.FromArgb(212, 216, 228)))
            using (var sp = new Pen(bodyStroke, 1.2f * scale))
            {
                g.FillPath(tb, trigPath); g.DrawPath(sp, trigPath);
                g.FillPath(tb, trigPathR); g.DrawPath(sp, trigPathR);
                g.FillPath(bb, bumpPath); g.DrawPath(sp, bumpPath);
                g.FillPath(bb, bumpPathR); g.DrawPath(sp, bumpPathR);
            }

            // Contoured controller silhouette
            using (var body = PlayStation ? BuildPlayStationBody(P) : (Nintendo ? BuildNintendoBody(P) : BuildXboxBody(P)))
            {
                // Subtle drop shadow
                using (var shift = new Matrix())
                {
                    shift.Translate(0f, 3.5f * scale);
                    using (var shadow = (GraphicsPath)body.Clone())
                    {
                        shadow.Transform(shift);
                        using (var sb = new SolidBrush(shadowCol))
                            g.FillPath(sb, shadow);
                    }
                }

                RectangleF bounds = body.GetBounds();
                using (var gb = new LinearGradientBrush(bounds, bodyTop, bodyBot, LinearGradientMode.Vertical))
                    g.FillPath(gb, body);

                // Inner PlayStation lower black accent trim around twin sticks (DualSense style)
                if (PlayStation)
                {
                    using (var trim = new GraphicsPath())
                    {
                        trim.StartFigure();
                        trim.AddBezier(P(-44f, -10f), P(-24f, -6f), P(24f, -6f), P(44f, -10f));
                        trim.AddBezier(P(44f, -10f), P(62f, -4f), P(72f, 20f), P(64f, 38f));
                        trim.AddBezier(P(64f, 38f), P(48f, 32f), P(24f, 32f), P(0f, 32f));
                        trim.AddBezier(P(0f, 32f), P(-24f, 32f), P(-48f, 32f), P(-64f, 38f));
                        trim.AddBezier(P(-64f, 38f), P(-72f, 20f), P(-62f, -4f), P(-44f, -10f));
                        trim.CloseFigure();
                        using (var fb = new SolidBrush(Color.FromArgb(Theme.Dark ? 120 : 210, trimFill)))
                            g.FillPath(fb, trim);
                    }
                }

                using (var sp = new Pen(bodyStroke, 1.6f * scale))
                    g.DrawPath(sp, body);
            }

            PointF ltPt = P(-60f, -60f);
            PointF lbPt = P(-62f, -50f);
            PointF rtPt = P(60f, -60f);
            PointF rbPt = P(62f, -50f);

            PointF viewPt = PlayStation ? P(-43f, -34f) : P(-18f, -18f);
            PointF menuPt = PlayStation ? P(43f, -34f) : P(18f, -18f);
            PointF lsPt = PlayStation ? P(-36f, 12f) : P(-54f, -14f);
            PointF dpadPt = PlayStation ? P(-66f, -16f) : P(-30f, 18f);
            PointF facePt = PlayStation ? P(66f, -16f) : P(54f, -14f);
            PointF rsPt = PlayStation ? P(36f, 12f) : P(30f, 18f);

            if (PlayStation)
            {
                // Trapezoid touchpad with subtle accent lightbar border
                using (var tp = new GraphicsPath())
                {
                    tp.AddPolygon(new[]
                    {
                        P(-34f, -52f), P(34f, -52f),
                        P(29f, -18f), P(-29f, -18f),
                    });
                    using (var tb = new SolidBrush(wellFill))
                    using (var tpen = new Pen(Theme.Accent, 1.5f * scale))
                    {
                        g.FillPath(tb, tp);
                        g.DrawPath(tpen, tp);
                    }
                }
                // Angled Create / Options pills
                DrawPill(g, viewPt, 5f * scale, 10f * scale, -14f, capTop, capStroke, scale);
                DrawPill(g, menuPt, 5f * scale, 10f * scale, 14f, capTop, capStroke, scale);
                // Small PS home button
                using (var fb = new SolidBrush(capTop))
                using (var sp = new Pen(capStroke, 1.0f * scale))
                {
                    var psb = P(0f, 12f);
                    float r = 6f * scale;
                    g.FillEllipse(fb, psb.X - r, psb.Y - r, r * 2f, r * 2f);
                    g.DrawEllipse(sp, psb.X - r, psb.Y - r, r * 2f, r * 2f);
                }
                // Subtle speaker grille dots
                using (var db = new SolidBrush(bodyStroke))
                {
                    for (int row = 0; row < 2; row++)
                    {
                        for (int col = -2; col <= 2; col++)
                        {
                            var dp = P(col * 3.8f, -6f + row * 3.5f);
                            g.FillEllipse(db, dp.X - 0.9f * scale, dp.Y - 0.9f * scale, 1.8f * scale, 1.8f * scale);
                        }
                    }
                }
            }
            else
            {
                // Xbox guide button with ring glow
                var guide = P(0f, -38f);
                float gr = 10f * scale;
                using (var gb = new SolidBrush(Theme.Dark ? Color.FromArgb(40, 40, 48) : Color.FromArgb(248, 250, 254)))
                using (var gp = new Pen(Theme.Accent, 1.8f * scale))
                {
                    g.FillEllipse(gb, guide.X - gr, guide.Y - gr, gr * 2f, gr * 2f);
                    g.DrawEllipse(gp, guide.X - gr, guide.Y - gr, gr * 2f, gr * 2f);
                }
                // View & Menu circles + Share pill
                using (var fb = new SolidBrush(capTop))
                using (var sp = new Pen(capStroke, 1.0f * scale))
                {
                    float sr = 5.2f * scale;
                    g.FillEllipse(fb, viewPt.X - sr, viewPt.Y - sr, sr * 2f, sr * 2f);
                    g.DrawEllipse(sp, viewPt.X - sr, viewPt.Y - sr, sr * 2f, sr * 2f);
                    g.FillEllipse(fb, menuPt.X - sr, menuPt.Y - sr, sr * 2f, sr * 2f);
                    g.DrawEllipse(sp, menuPt.X - sr, menuPt.Y - sr, sr * 2f, sr * 2f);
                }
                DrawPill(g, P(0f, -6f), 9f * scale, 4.5f * scale, 0f, capTop, capStroke, scale);
            }

            // Analog sticks
            DrawStick(g, lsPt, scale, wellFill, capTop, capBot, capStroke);
            DrawStick(g, rsPt, scale, wellFill, capTop, capBot, capStroke);

            // D-pad (PlayStation 4-piece split vs Xbox rounded dish cross)
            if (PlayStation)
                DrawSplitDPad(g, dpadPt, scale, wellFill, capTop, capStroke);
            else
                DrawXboxDPad(g, dpadPt, scale, wellFill, capTop, capStroke);

            // Face buttons with subtle iconic color rings
            float fd = 13.5f * scale;
            if (PlayStation)
            {
                DrawFaceButton(g, facePt.X, facePt.Y - fd, scale, "△", wellFill, Color.FromArgb(64, 214, 178));
                DrawFaceButton(g, facePt.X - fd, facePt.Y, scale, "□", wellFill, Color.FromArgb(228, 128, 210));
                DrawFaceButton(g, facePt.X + fd, facePt.Y, scale, "○", wellFill, Color.FromArgb(238, 108, 118));
                DrawFaceButton(g, facePt.X, facePt.Y + fd, scale, "×", wellFill, Color.FromArgb(116, 168, 246));
            }
            else if (Nintendo)
            {
                DrawFaceButton(g, facePt.X, facePt.Y - fd, scale, "X", wellFill, Color.FromArgb(180, 190, 205));
                DrawFaceButton(g, facePt.X - fd, facePt.Y, scale, "Y", wellFill, Color.FromArgb(180, 190, 205));
                DrawFaceButton(g, facePt.X + fd, facePt.Y, scale, "A", wellFill, Color.FromArgb(235, 95, 105));
                DrawFaceButton(g, facePt.X, facePt.Y + fd, scale, "B", wellFill, Color.FromArgb(240, 200, 72));
            }
            else
            {
                DrawFaceButton(g, facePt.X, facePt.Y - fd, scale, "Y", wellFill, Color.FromArgb(240, 200, 72));
                DrawFaceButton(g, facePt.X - fd, facePt.Y, scale, "X", wellFill, Color.FromArgb(90, 165, 245));
                DrawFaceButton(g, facePt.X + fd, facePt.Y, scale, "B", wellFill, Color.FromArgb(235, 95, 105));
                DrawFaceButton(g, facePt.X, facePt.Y + fd, scale, "A", wellFill, Color.FromArgb(92, 205, 118));
            }

            // Callout labels on left and right sides
            float leftTextRight = cx - 138f * scale;
            float rightTextLeft = cx + 138f * scale;

            using (var linePen = new Pen(lineCol, 1f))
            using (var dotBrush = new SolidBrush(Theme.Accent))
            using (var titleFont = new Font(Theme.Caption.FontFamily, Math.Max(10f, 11.5f * scale), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var subFont = new Font(Theme.Caption.FontFamily, Math.Max(9.5f, 10.5f * scale), FontStyle.Regular, GraphicsUnit.Pixel))
            using (var titleBrush = new SolidBrush(Theme.Text))
            using (var subBrush = new SolidBrush(Theme.TextSecondary))
            {
                // Left column
                DrawCallout(g, w, scale, linePen, dotBrush, titleFont, subFont, titleBrush, subBrush,
                    ltPt, leftTextRight, cy - 64f * scale, true,
                    PlayStation ? "L2" : Nintendo ? "ZL" : "LT", "Aim / Iron Sights");
                DrawCallout(g, w, scale, linePen, dotBrush, titleFont, subFont, titleBrush, subBrush,
                    lbPt, leftTextRight, cy - 32f * scale, true,
                    PlayStation ? "L1" : Nintendo ? "L" : "LB", Act(4));
                DrawCallout(g, w, scale, linePen, dotBrush, titleFont, subFont, titleBrush, subBrush,
                    viewPt, leftTextRight, cy + 2f * scale, true,
                    PlayStation ? "Share / Create" : Nintendo ? "Minus (-)" : "View", Act(7));
                DrawCallout(g, w, scale, linePen, dotBrush, titleFont, subFont, titleBrush, subBrush,
                    lsPt, leftTextRight, cy + 36f * scale, true,
                    "Left Stick / L3", "Move (360°) · Tilt to Lean");
                DrawCallout(g, w, scale, linePen, dotBrush, titleFont, subFont, titleBrush, subBrush,
                    dpadPt, leftTextRight, cy + 70f * scale, true,
                    "D-Pad", DPadText());

                // Right column
                DrawCallout(g, w, scale, linePen, dotBrush, titleFont, subFont, titleBrush, subBrush,
                    rtPt, rightTextLeft, cy - 64f * scale, false,
                    PlayStation ? "R2" : Nintendo ? "ZR" : "RT", "Fire / Attack");
                DrawCallout(g, w, scale, linePen, dotBrush, titleFont, subFont, titleBrush, subBrush,
                    rbPt, rightTextLeft, cy - 32f * scale, false,
                    PlayStation ? "R1" : Nintendo ? "R" : "RB", Act(5));
                DrawCallout(g, w, scale, linePen, dotBrush, titleFont, subFont, titleBrush, subBrush,
                    menuPt, rightTextLeft, cy + 2f * scale, false,
                    PlayStation ? "Options" : Nintendo ? "Plus (+)" : "Menu", "Pause / Menu");
                DrawCallout(g, w, scale, linePen, dotBrush, titleFont, subFont, titleBrush, subBrush,
                    facePt, rightTextLeft, cy + 36f * scale, false,
                    PlayStation ? "△ □ × ○" : Nintendo ? "X Y B A" : "Y X A B", Act(3) + " · " + Act(2) + " · " + Act(0) + " · " + Act(1));
                DrawCallout(g, w, scale, linePen, dotBrush, titleFont, subFont, titleBrush, subBrush,
                    rsPt, rightTextLeft, cy + 70f * scale, false,
                    "Right Stick / R3", "Look / Aim · R3 " + Act(6));
            }

            // Bottom hint bar (measured above so wrapped text is never clipped)
            using (var hb = new SolidBrush(Theme.TextSecondary))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.DrawString(hint, Theme.Caption, hb, new RectangleF(hintPadX, h - hintH - Theme.S(2), hintW, hintH), sf);
            }
        }

        static GraphicsPath BuildShoulderPath(Func<float, float, PointF> P, float x0, float x1, float y0, float y1)
        {
            var path = new GraphicsPath();
            float xm = (x0 + x1) * 0.5f;
            path.AddBezier(P(x0, y1), P(x0 + 2f, y0), P(x1 - 2f, y0), P(x1, y1));
            path.AddLine(P(x1, y1), P(xm, y1));
            path.CloseFigure();
            return path;
        }

        static GraphicsPath BuildNintendoBody(Func<float, float, PointF> P)
        {
            var path = new GraphicsPath();
            path.StartFigure();
            path.AddBezier(P(-46f, -52f), P(-18f, -55f), P(18f, -55f), P(46f, -52f));
            path.AddBezier(P(46f, -52f), P(76f, -49f), P(96f, -38f), P(102f, -14f));
            path.AddBezier(P(102f, -14f), P(112f, 18f), P(118f, 52f), P(103f, 69f));
            path.AddBezier(P(103f, 69f), P(92f, 81f), P(76f, 77f), P(65f, 62f));
            path.AddBezier(P(65f, 62f), P(56f, 50f), P(46f, 44f), P(34f, 42f));
            path.AddBezier(P(34f, 42f), P(14f, 41f), P(-14f, 41f), P(-34f, 42f));
            path.AddBezier(P(-34f, 42f), P(-46f, 44f), P(-56f, 50f), P(-65f, 62f));
            path.AddBezier(P(-65f, 62f), P(-76f, 77f), P(-92f, 81f), P(-103f, 69f));
            path.AddBezier(P(-103f, 69f), P(-118f, 52f), P(-112f, 18f), P(-102f, -14f));
            path.AddBezier(P(-102f, -14f), P(-96f, -38f), P(-76f, -49f), P(-46f, -52f));
            path.CloseFigure();
            return path;
        }

        static GraphicsPath BuildXboxBody(Func<float, float, PointF> P)
        {
            var path = new GraphicsPath();
            path.StartFigure();
            // Top center bridge
            path.AddBezier(P(-42f, -54f), P(-16f, -58f), P(16f, -58f), P(42f, -54f));
            // Right shoulder
            path.AddBezier(P(42f, -54f), P(68f, -52f), P(90f, -44f), P(98f, -20f));
            // Right outer grip
            path.AddBezier(P(98f, -20f), P(112f, 16f), P(122f, 54f), P(108f, 72f));
            // Right bottom tip
            path.AddBezier(P(108f, 72f), P(98f, 82f), P(80f, 78f), P(68f, 62f));
            // Right inner grip
            path.AddBezier(P(68f, 62f), P(59f, 50f), P(50f, 43f), P(38f, 41f));
            // Bottom center arch
            path.AddBezier(P(38f, 41f), P(16f, 39f), P(-16f, 39f), P(-38f, 41f));
            // Left inner grip
            path.AddBezier(P(-38f, 41f), P(-50f, 43f), P(-59f, 50f), P(-68f, 62f));
            // Left bottom tip
            path.AddBezier(P(-68f, 62f), P(-80f, 78f), P(-98f, 82f), P(-108f, 72f));
            // Left outer grip
            path.AddBezier(P(-108f, 72f), P(-122f, 54f), P(-112f, 16f), P(-98f, -20f));
            // Left shoulder back to top
            path.AddBezier(P(-98f, -20f), P(-90f, -44f), P(-68f, -52f), P(-42f, -54f));
            path.CloseFigure();
            return path;
        }

        static GraphicsPath BuildPlayStationBody(Func<float, float, PointF> P)
        {
            var path = new GraphicsPath();
            path.StartFigure();
            // Top center bridge
            path.AddBezier(P(-44f, -54f), P(-18f, -54f), P(18f, -54f), P(44f, -54f));
            // Right shoulder
            path.AddBezier(P(44f, -54f), P(72f, -52f), P(96f, -44f), P(102f, -18f));
            // Right outer flared grip
            path.AddBezier(P(102f, -18f), P(116f, 20f), P(124f, 56f), P(108f, 74f));
            // Right bottom tip
            path.AddBezier(P(108f, 74f), P(96f, 82f), P(78f, 76f), P(66f, 52f));
            // Right inner grip curving into lower bridge
            path.AddBezier(P(66f, 52f), P(58f, 36f), P(44f, 32f), P(28f, 32f));
            // Flat bottom arch
            path.AddBezier(P(28f, 32f), P(10f, 32f), P(-10f, 32f), P(-28f, 32f));
            // Left inner grip
            path.AddBezier(P(-28f, 32f), P(-44f, 32f), P(-58f, 36f), P(-66f, 52f));
            // Left bottom tip
            path.AddBezier(P(-66f, 52f), P(-78f, 76f), P(-96f, 82f), P(-108f, 74f));
            // Left outer flared grip
            path.AddBezier(P(-108f, 74f), P(-124f, 56f), P(-116f, 20f), P(-102f, -18f));
            // Left shoulder back to top
            path.AddBezier(P(-102f, -18f), P(-96f, -44f), P(-72f, -52f), P(-44f, -54f));
            path.CloseFigure();
            return path;
        }

        static void DrawPill(Graphics g, PointF c, float pw, float ph, float angle, Color fill, Color stroke, float scale)
        {
            var state = g.Save();
            g.TranslateTransform(c.X, c.Y);
            if (angle != 0f) g.RotateTransform(angle);
            using (var p = RoundRectPath(-pw * 0.5f, -ph * 0.5f, pw, ph, Math.Min(pw, ph) * 0.5f))
            using (var fb = new SolidBrush(fill))
            using (var sp = new Pen(stroke, 1.0f * scale))
            {
                g.FillPath(fb, p);
                g.DrawPath(sp, p);
            }
            g.Restore(state);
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

        static void DrawStick(Graphics g, PointF c, float scale, Color well, Color capTop, Color capBot, Color stroke)
        {
            float ro = 16.5f * scale;
            float ri = 11.2f * scale;
            float rr = 7.4f * scale;
            using (var wb = new SolidBrush(well))
            using (var sp = new Pen(stroke, 1.2f * scale))
            using (var rp = new Pen(Color.FromArgb(90, stroke), 1.0f * scale))
            {
                g.FillEllipse(wb, c.X - ro, c.Y - ro, ro * 2f, ro * 2f);
                g.DrawEllipse(rp, c.X - ro, c.Y - ro, ro * 2f, ro * 2f);
                var capRect = new RectangleF(c.X - ri, c.Y - ri, ri * 2f, ri * 2f);
                using (var cb = new LinearGradientBrush(capRect, capTop, capBot, LinearGradientMode.Vertical))
                    g.FillEllipse(cb, capRect);
                g.DrawEllipse(sp, capRect);
                g.DrawEllipse(rp, c.X - rr, c.Y - rr, rr * 2f, rr * 2f);
            }
        }

        static void DrawXboxDPad(Graphics g, PointF c, float scale, Color well, Color fill, Color stroke)
        {
            float dish = 15.5f * scale;
            using (var wb = new SolidBrush(well))
            using (var wp = new Pen(Color.FromArgb(100, stroke), 1.0f * scale))
            {
                g.FillEllipse(wb, c.X - dish, c.Y - dish, dish * 2f, dish * 2f);
                g.DrawEllipse(wp, c.X - dish, c.Y - dish, dish * 2f, dish * 2f);
            }
            float a = 4.6f * scale;
            float b = 12.2f * scale;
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
                using (var sp = new Pen(stroke, 1.0f * scale))
                {
                    g.FillPath(fb, p);
                    g.DrawPath(sp, p);
                }
            }
        }

        static void DrawSplitDPad(Graphics g, PointF c, float scale, Color well, Color fill, Color stroke)
        {
            using (var fb = new SolidBrush(fill))
            using (var sp = new Pen(stroke, 1.0f * scale))
            {
                // Up
                using (var p = new GraphicsPath())
                {
                    p.AddPolygon(new[]
                    {
                        new PointF(c.X - 4.5f * scale, c.Y - 14f * scale),
                        new PointF(c.X + 4.5f * scale, c.Y - 14f * scale),
                        new PointF(c.X + 4.5f * scale, c.Y - 6.5f * scale),
                        new PointF(c.X, c.Y - 2.5f * scale),
                        new PointF(c.X - 4.5f * scale, c.Y - 6.5f * scale),
                    });
                    g.FillPath(fb, p); g.DrawPath(sp, p);
                }
                // Down
                using (var p = new GraphicsPath())
                {
                    p.AddPolygon(new[]
                    {
                        new PointF(c.X - 4.5f * scale, c.Y + 14f * scale),
                        new PointF(c.X + 4.5f * scale, c.Y + 14f * scale),
                        new PointF(c.X + 4.5f * scale, c.Y + 6.5f * scale),
                        new PointF(c.X, c.Y + 2.5f * scale),
                        new PointF(c.X - 4.5f * scale, c.Y + 6.5f * scale),
                    });
                    g.FillPath(fb, p); g.DrawPath(sp, p);
                }
                // Left
                using (var p = new GraphicsPath())
                {
                    p.AddPolygon(new[]
                    {
                        new PointF(c.X - 14f * scale, c.Y - 4.5f * scale),
                        new PointF(c.X - 14f * scale, c.Y + 4.5f * scale),
                        new PointF(c.X - 6.5f * scale, c.Y + 4.5f * scale),
                        new PointF(c.X - 2.5f * scale, c.Y),
                        new PointF(c.X - 6.5f * scale, c.Y - 4.5f * scale),
                    });
                    g.FillPath(fb, p); g.DrawPath(sp, p);
                }
                // Right
                using (var p = new GraphicsPath())
                {
                    p.AddPolygon(new[]
                    {
                        new PointF(c.X + 14f * scale, c.Y - 4.5f * scale),
                        new PointF(c.X + 14f * scale, c.Y + 4.5f * scale),
                        new PointF(c.X + 6.5f * scale, c.Y + 4.5f * scale),
                        new PointF(c.X + 2.5f * scale, c.Y),
                        new PointF(c.X + 6.5f * scale, c.Y - 4.5f * scale),
                    });
                    g.FillPath(fb, p); g.DrawPath(sp, p);
                }
            }
        }

        static void DrawFaceButton(Graphics g, float x, float y, float scale, string glyph, Color fill, Color ring)
        {
            float r = 7.2f * scale;
            using (var fb = new SolidBrush(fill))
            using (var sp = new Pen(Color.FromArgb(190, ring), 1.3f * scale))
            using (var f = new Font(Theme.Caption.FontFamily, Math.Max(7.5f, 8.8f * scale), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var tb = new SolidBrush(ring))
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
    }
}
