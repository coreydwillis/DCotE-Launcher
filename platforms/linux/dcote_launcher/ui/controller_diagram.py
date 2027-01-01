"""Clean-room contoured vector controller button mapping preview (Cairo / GTK 4) for Xbox and PlayStation layouts."""
import math

import gi

gi.require_version("Gtk", "4.0")
gi.require_version("Adw", "1")
from gi.repository import Adw, Gtk  # noqa: E402

from ..core.i18n import t  # noqa: E402

try:
    import cairo
except ImportError:
    cairo = None


# The rebindable buttons, in the order of the controller_bind_* settings, and what they can do (0 is nothing).
BIND_KEYS = ["controller_bind_a", "controller_bind_b", "controller_bind_x", "controller_bind_y", "controller_bind_lb",
             "controller_bind_rb", "controller_bind_r3", "controller_bind_back", "controller_bind_dpad_up",
             "controller_bind_dpad_down", "controller_bind_dpad_left", "controller_bind_dpad_right"]
ACTION_NAMES = ["act_none", "act_action", "act_crouch", "act_reload", "act_jump", "act_heal", "act_inv", "act_sneak",
                "act_skip", "act_weapon", "act_leanl", "act_leanr", "pad_nextweapon"]
DEFAULT_BINDS = [1, 2, 3, 4, 5, 12, 7, 6, 8, 9, 10, 11]


def touchpad_choices():
    """What each half of the touchpad can press: the numbers of controller_touchpad_left and _right."""
    return [(0, t("act_none")), (1, t("pad_view")), (2, t("pad_menu")), (3, t("pad_a")), (4, t("pad_b")), (5, t("pad_x")),
            (6, t("pad_y")), (7, "LB / L1"), (8, "RB / R1"), (9, "L3"), (10, "R3"), (11, t("pad_dup")), (12, t("pad_ddown")),
            (13, t("pad_dleft")), (14, t("pad_dright"))]


def action_name(number: int) -> str:
    return t(ACTION_NAMES[number if 0 <= number < len(ACTION_NAMES) else 0])


def _round_rect(cr, x, y, w, h, r):
    r = min(r, w * 0.5, h * 0.5)
    cr.new_sub_path()
    cr.arc(x + w - r, y + r, r, -math.pi / 2, 0)
    cr.arc(x + w - r, y + h - r, r, 0, math.pi / 2)
    cr.arc(x + r, y + h - r, r, math.pi / 2, math.pi)
    cr.arc(x + r, y + r, r, math.pi, 3 * math.pi / 2)
    cr.close_path()


class ControllerDiagramWidget(Gtk.Box):
    """Xbox / PlayStation toggle + crisp contoured Cairo vector diagram."""

    def __init__(self, playstation: bool = False):
        super().__init__(orientation=Gtk.Orientation.VERTICAL, spacing=8, margin_top=8, margin_bottom=8, margin_start=12, margin_end=12)
        self._playstation = bool(playstation)
        self._nintendo = False
        self._binds = list(DEFAULT_BINDS)
        self._touchpad = (0, 1, 2)

        header = Gtk.Box(spacing=8)
        header.append(Gtk.Label(label=t("pad_layout"), xalign=0, hexpand=True, css_classes=["heading"]))
        toggle_box = Gtk.Box(css_classes=["linked"])
        self._btn_xbox = Gtk.ToggleButton(label="Xbox", active=not self._playstation)
        self._btn_ps = Gtk.ToggleButton(label="PlayStation", active=self._playstation)
        self._btn_nintendo = Gtk.ToggleButton(label="Nintendo", active=False)
        self._btn_ps.set_group(self._btn_xbox)
        self._btn_nintendo.set_group(self._btn_xbox)
        self._btn_xbox.connect("toggled", self._on_toggled)
        self._btn_ps.connect("toggled", self._on_toggled)
        self._btn_nintendo.connect("toggled", self._on_toggled)
        toggle_box.append(self._btn_xbox)
        toggle_box.append(self._btn_ps)
        toggle_box.append(self._btn_nintendo)
        self._sync_toggle_style()
        header.append(toggle_box)
        self.append(header)

        self._area = Gtk.DrawingArea(content_height=220, hexpand=True)
        self._area.set_draw_func(self._draw)
        self.append(self._area)
        self._touch_label = Gtk.Label(css_classes=["dim-label", "caption"], visible=self._playstation)
        self.append(self._touch_label)
        self._dpad_label = Gtk.Label(css_classes=["dim-label", "caption"], visible=False, wrap=True)
        self.append(self._dpad_label)
        self._show_touchpad()

        Adw.StyleManager.get_default().connect("notify::dark", lambda *_: self._area.queue_draw())

    def _sync_toggle_style(self) -> None:
        for btn, active in ((self._btn_xbox, not self._playstation and not self._nintendo),
                            (self._btn_ps, self._playstation),
                            (self._btn_nintendo, self._nintendo)):
            if active:
                btn.add_css_class("suggested-action")
            else:
                btn.remove_css_class("suggested-action")

    def _show_touchpad(self) -> None:
        mode, left, right = self._touchpad
        names = dict(touchpad_choices())
        if mode == 1:
            text = f"{t('pad_touch_left')}: {names.get(left, names[0])}, {t('pad_touch_right')}: {names.get(right, names[0])}"
        else:
            text = f"{t('pad_touch')}: {t('pad_gyro_off')}"
        self._touch_label.set_label(text)
        self._touch_label.set_visible(self._playstation)

    def set_touchpad(self, mode: int, left: int, right: int) -> None:
        if (mode, left, right) != self._touchpad:
            self._touchpad = (mode, left, right)
            self._show_touchpad()

    def set_bindings(self, binds) -> None:
        binds = list(binds)
        if binds != self._binds:
            self._binds = binds
            custom = binds[8:12] != DEFAULT_BINDS[8:12]
            self._dpad_label.set_visible(custom)
            if custom:
                self._dpad_label.set_label("D-Pad: " + ", ".join(f"{arrow} {action_name(n)}" for arrow, n in zip("↑↓←→", binds[8:12])))
            self._area.queue_draw()

    def set_style(self, style: str) -> None:
        ps = style == "playstation"
        nin = style == "nintendo"
        if self._playstation == ps and self._nintendo == nin:
            return
        self._playstation = ps
        self._nintendo = nin
        self._btn_ps.set_active(ps)
        self._btn_nintendo.set_active(nin)
        self._btn_xbox.set_active(not ps and not nin)
        self._sync_toggle_style()
        self._show_touchpad()
        self._area.queue_draw()

    def set_playstation(self, playstation: bool) -> None:
        self.set_style("playstation" if playstation else "xbox")

    def _on_toggled(self, _btn) -> None:
        self._playstation = self._btn_ps.get_active()
        self._nintendo = self._btn_nintendo.get_active()
        self._sync_toggle_style()
        self._show_touchpad()
        self._area.queue_draw()

    def _draw(self, _area, cr, width, height) -> None:
        dark = Adw.StyleManager.get_default().get_dark()
        ps = self._playstation
        nin = self._nintendo
        bound = self._binds

        body_top = (0.24, 0.24, 0.29) if dark else (0.96, 0.97, 0.98)
        body_bot = (0.14, 0.14, 0.17) if dark else (0.85, 0.87, 0.91)
        body_stroke = (0.42, 0.42, 0.49) if dark else (0.61, 0.64, 0.70)
        well_fill = (0.09, 0.09, 0.12) if dark else (0.79, 0.81, 0.86)
        cap_top = (0.33, 0.33, 0.38) if dark else (0.98, 0.98, 0.99)
        cap_bot = (0.20, 0.20, 0.24) if dark else (0.87, 0.89, 0.93)
        cap_stroke = (0.52, 0.52, 0.60) if dark else (0.56, 0.58, 0.64)
        line_col = (0.45, 0.45, 0.53) if dark else (0.59, 0.61, 0.67)
        accent = (0.21, 0.52, 0.89)
        text_primary = (0.95, 0.95, 0.97) if dark else (0.12, 0.12, 0.14)
        text_secondary = (0.70, 0.70, 0.74) if dark else (0.38, 0.38, 0.44)

        cx = width * 0.5
        cy = height * 0.45
        s = max(0.55, min(width / 620.0, height / 215.0))

        def p(x, y):
            return (cx + x * s, cy + y * s)

        def shoulder(x0, x1, y0, y1, fill):
            cr.new_path()
            cr.move_to(*p(x0, y1))
            cr.curve_to(*p(x0 + 2, y0), *p(x1 - 2, y0), *p(x1, y1))
            cr.close_path()
            cr.set_source_rgb(*fill)
            cr.fill_preserve()
            cr.set_source_rgb(*body_stroke)
            cr.set_line_width(1.2 * s)
            cr.stroke()

        # Triggers and bumpers
        shoulder(-78, -44, -66, -54, well_fill)
        shoulder(44, 78, -66, -54, well_fill)
        bump_fill = (0.20, 0.20, 0.24) if dark else (0.83, 0.85, 0.89)
        shoulder(-86, -38, -58, -44, bump_fill)
        shoulder(38, 86, -58, -44, bump_fill)

        # Contoured Bezier body
        def trace_body():
            cr.new_path()
            if ps:
                cr.move_to(*p(-44, -54))
                cr.curve_to(*p(-18, -54), *p(18, -54), *p(44, -54))
                cr.curve_to(*p(72, -52), *p(96, -44), *p(102, -18))
                cr.curve_to(*p(116, 20), *p(124, 56), *p(108, 74))
                cr.curve_to(*p(96, 82), *p(78, 76), *p(66, 52))
                cr.curve_to(*p(58, 36), *p(44, 32), *p(28, 32))
                cr.curve_to(*p(10, 32), *p(-10, 32), *p(-28, 32))
                cr.curve_to(*p(-44, 32), *p(-58, 36), *p(-66, 52))
                cr.curve_to(*p(-78, 76), *p(-96, 82), *p(-108, 74))
                cr.curve_to(*p(-124, 56), *p(-116, 20), *p(-102, -18))
                cr.curve_to(*p(-96, -44), *p(-72, -52), *p(-44, -54))
            else:
                cr.move_to(*p(-42, -54))
                cr.curve_to(*p(-16, -58), *p(16, -58), *p(42, -54))
                cr.curve_to(*p(68, -52), *p(90, -44), *p(98, -20))
                cr.curve_to(*p(112, 16), *p(122, 54), *p(108, 72))
                cr.curve_to(*p(98, 82), *p(80, 78), *p(68, 62))
                cr.curve_to(*p(59, 50), *p(50, 43), *p(38, 41))
                cr.curve_to(*p(16, 39), *p(-16, 39), *p(-38, 41))
                cr.curve_to(*p(-50, 43), *p(-59, 50), *p(-68, 62))
                cr.curve_to(*p(-80, 78), *p(-98, 82), *p(-108, 72))
                cr.curve_to(*p(-122, 54), *p(-112, 16), *p(-98, -20))
                cr.curve_to(*p(-90, -44), *p(-68, -52), *p(-42, -54))
            cr.close_path()

        cr.save()
        cr.translate(0.0, 3.5 * s)
        trace_body()
        cr.set_source_rgba(0.0, 0.0, 0.0, 0.35 if dark else 0.14)
        cr.fill()
        cr.restore()

        trace_body()

        if cairo is not None:
            grad = cairo.LinearGradient(*p(0, -56), *p(0, 78))
            grad.add_color_stop_rgb(0.0, *body_top)
            grad.add_color_stop_rgb(1.0, *body_bot)
            cr.set_source(grad)
        else:
            cr.set_source_rgb(*body_top)
        cr.fill_preserve()
        cr.save()
        cr.set_source_rgb(*body_stroke)
        cr.set_line_width(1.6 * s)
        cr.stroke()
        cr.restore()

        if ps:
            cr.new_path()
            cr.move_to(*p(-44, -10))
            cr.curve_to(*p(-24, -6), *p(24, -6), *p(44, -10))
            cr.curve_to(*p(62, -4), *p(72, 20), *p(64, 38))
            cr.curve_to(*p(48, 32), *p(24, 32), *p(0, 32))
            cr.curve_to(*p(-24, 32), *p(-48, 32), *p(-64, 38))
            cr.curve_to(*p(-72, 20), *p(-62, -4), *p(-44, -10))
            cr.close_path()
            cr.set_source_rgba(0.0, 0.0, 0.0, 0.42 if dark else 0.72)
            cr.fill()

        lt_pt = p(-60, -60)
        lb_pt = p(-62, -50)
        rt_pt = p(60, -60)
        rb_pt = p(62, -50)
        view_pt = p(-43, -34) if ps else p(-18, -18)
        menu_pt = p(43, -34) if ps else p(18, -18)
        ls_pt = p(-36, 12) if ps else p(-54, -14)
        dpad_pt = p(-66, -16) if ps else p(-30, 18)
        face_pt = p(66, -16) if ps else p(54, -14)
        rs_pt = p(36, 12) if ps else p(30, 18)

        if ps:
            cr.new_path()
            for idx, pt in enumerate((p(-34, -52), p(34, -52), p(29, -18), p(-29, -18))):
                cr.move_to(*pt) if idx == 0 else cr.line_to(*pt)
            cr.close_path()
            cr.set_source_rgb(*well_fill)
            cr.fill_preserve()
            cr.set_source_rgb(*accent)
            cr.set_line_width(1.5 * s)
            cr.stroke()

            for pt, deg in ((view_pt, -14.0), (menu_pt, 14.0)):
                cr.save()
                cr.translate(*pt)
                cr.rotate(math.radians(deg))
                _round_rect(cr, -2.5 * s, -5 * s, 5 * s, 10 * s, 2.5 * s)
                cr.set_source_rgb(*cap_top)
                cr.fill_preserve()
                cr.set_source_rgb(*cap_stroke)
                cr.set_line_width(1.0 * s)
                cr.stroke()
                cr.restore()

            psb = p(0, 12)
            cr.arc(psb[0], psb[1], 6 * s, 0, 2 * math.pi)
            cr.set_source_rgb(*cap_top)
            cr.fill_preserve()
            cr.set_source_rgb(*cap_stroke)
            cr.set_line_width(1.0 * s)
            cr.stroke()

            cr.set_source_rgb(*body_stroke)
            for row in range(2):
                for col in range(-2, 3):
                    dp = p(col * 3.8, -6 + row * 3.5)
                    cr.arc(dp[0], dp[1], 0.9 * s, 0, 2 * math.pi)
                    cr.fill()
        else:
            gp = p(0, -38)
            cr.arc(gp[0], gp[1], 10 * s, 0, 2 * math.pi)
            cr.set_source_rgb(*(0.16, 0.16, 0.19) if dark else (1.0, 1.0, 1.0))
            cr.fill_preserve()
            cr.set_source_rgb(*accent)
            cr.set_line_width(1.8 * s)
            cr.stroke()
            cr.set_line_width(1.0 * s)
            for px, py in (view_pt, menu_pt):
                cr.arc(px, py, 5.2 * s, 0, 2 * math.pi)
                cr.set_source_rgb(*cap_top)
                cr.fill_preserve()
                cr.set_source_rgb(*cap_stroke)
                cr.stroke()
            sh = p(0, -6)
            _round_rect(cr, sh[0] - 4.5 * s, sh[1] - 2.2 * s, 9 * s, 4.4 * s, 2.2 * s)
            cr.set_source_rgb(*cap_top)
            cr.fill_preserve()
            cr.set_source_rgb(*cap_stroke)
            cr.stroke()

        # Sculpted thumbsticks
        for px, py in (ls_pt, rs_pt):
            ro, ri, rr = 16.5 * s, 11.2 * s, 7.4 * s
            cr.arc(px, py, ro, 0, 2 * math.pi)
            cr.set_source_rgb(*well_fill)
            cr.fill_preserve()
            cr.set_source_rgba(*cap_stroke, 0.35)
            cr.set_line_width(1.0 * s)
            cr.stroke()
            cr.arc(px, py, ri, 0, 2 * math.pi)
            if cairo is not None:
                sg = cairo.LinearGradient(px, py - ri, px, py + ri)
                sg.add_color_stop_rgb(0.0, *cap_top)
                sg.add_color_stop_rgb(1.0, *cap_bot)
                cr.set_source(sg)
            else:
                cr.set_source_rgb(*cap_top)
            cr.fill_preserve()
            cr.set_source_rgb(*cap_stroke)
            cr.set_line_width(1.2 * s)
            cr.stroke()
            cr.arc(px, py, rr, 0, 2 * math.pi)
            cr.set_source_rgba(*cap_stroke, 0.45)
            cr.set_line_width(1.0 * s)
            cr.stroke()

        # D-pad
        dx, dy = dpad_pt
        if ps:
            cr.set_line_width(1.0 * s)
            for pts in (
                [(dx - 4.5 * s, dy - 14 * s), (dx + 4.5 * s, dy - 14 * s), (dx + 4.5 * s, dy - 6.5 * s), (dx, dy - 2.5 * s), (dx - 4.5 * s, dy - 6.5 * s)],
                [(dx - 4.5 * s, dy + 14 * s), (dx + 4.5 * s, dy + 14 * s), (dx + 4.5 * s, dy + 6.5 * s), (dx, dy + 2.5 * s), (dx - 4.5 * s, dy + 6.5 * s)],
                [(dx - 14 * s, dy - 4.5 * s), (dx - 14 * s, dy + 4.5 * s), (dx - 6.5 * s, dy + 4.5 * s), (dx - 2.5 * s, dy), (dx - 6.5 * s, dy - 4.5 * s)],
                [(dx + 14 * s, dy - 4.5 * s), (dx + 14 * s, dy + 4.5 * s), (dx + 6.5 * s, dy + 4.5 * s), (dx + 2.5 * s, dy), (dx + 6.5 * s, dy - 4.5 * s)],
            ):
                cr.new_path()
                cr.move_to(*pts[0])
                for pt in pts[1:]:
                    cr.line_to(*pt)
                cr.close_path()
                cr.set_source_rgb(*cap_top)
                cr.fill_preserve()
                cr.set_source_rgb(*cap_stroke)
                cr.stroke()
        else:
            cr.arc(dx, dy, 15.5 * s, 0, 2 * math.pi)
            cr.set_source_rgb(*well_fill)
            cr.fill_preserve()
            cr.set_source_rgba(*cap_stroke, 0.45)
            cr.set_line_width(1.0 * s)
            cr.stroke()
            a, b = 4.6 * s, 12.2 * s
            pts = [
                (dx - a, dy - b), (dx + a, dy - b), (dx + a, dy - a), (dx + b, dy - a),
                (dx + b, dy + a), (dx + a, dy + a), (dx + a, dy + b), (dx - a, dy + b),
                (dx - a, dy + a), (dx - b, dy + a), (dx - b, dy - a), (dx - a, dy - a),
            ]
            cr.new_path()
            cr.move_to(*pts[0])
            for pt in pts[1:]:
                cr.line_to(*pt)
            cr.close_path()
            cr.set_source_rgb(*cap_top)
            cr.fill_preserve()
            cr.set_source_rgb(*cap_stroke)
            cr.stroke()

        # Tinted face buttons
        fx, fy = face_pt
        fd = 13.5 * s
        cr.select_font_face("Sans", 0, 1)
        cr.set_font_size(max(7.5, 8.8 * s))
        faces = (
            [
                (fx, fy - fd, "△", (0.25, 0.84, 0.70)),
                (fx - fd, fy, "□", (0.89, 0.50, 0.82)),
                (fx + fd, fy, "○", (0.93, 0.42, 0.46)),
                (fx, fy + fd, "×", (0.45, 0.66, 0.96)),
            ]
            if ps
            else (
                [
                    (fx, fy - fd, "X", (0.71, 0.75, 0.80)),
                    (fx - fd, fy, "Y", (0.71, 0.75, 0.80)),
                    (fx + fd, fy, "A", (0.92, 0.37, 0.41)),
                    (fx, fy + fd, "B", (0.94, 0.78, 0.28)),
                ]
                if nin
                else [
                    (fx, fy - fd, "Y", (0.94, 0.78, 0.28)),
                    (fx - fd, fy, "X", (0.35, 0.65, 0.96)),
                    (fx + fd, fy, "B", (0.92, 0.37, 0.41)),
                    (fx, fy + fd, "A", (0.36, 0.80, 0.46)),
                ]
            )
        )
        for bx_i, by_i, glyph, ring in faces:
            r = 7.2 * s
            cr.arc(bx_i, by_i, r, 0, 2 * math.pi)
            cr.set_source_rgb(*well_fill)
            cr.fill_preserve()
            cr.set_source_rgba(*ring, 0.82)
            cr.set_line_width(1.3 * s)
            cr.stroke()
            xb, yb, tw, th, _xa, _ya = cr.text_extents(glyph)
            cr.set_source_rgb(*ring)
            cr.move_to(bx_i - tw * 0.5 - xb, by_i - th * 0.5 - yb)
            cr.show_text(glyph)

        # Callouts
        def callout(anchor, edge_x, ly, left, title, sub):
            ax, ay = anchor
            elbow_x = ax - 10 * s if left else ax + 10 * s
            end_x = edge_x + 6 * s if left else edge_x - 6 * s
            cr.set_source_rgb(*line_col)
            cr.set_line_width(1.0)
            cr.move_to(ax, ay)
            cr.line_to(elbow_x, ly)
            cr.line_to(end_x, ly)
            cr.stroke()
            cr.set_source_rgb(*accent)
            cr.arc(ax, ay, 2.5 * s, 0, 2 * math.pi)
            cr.fill()

            cr.select_font_face("Sans", 0, 1)
            cr.set_font_size(max(8.5, 9.5 * s))
            _xb, _yb, tw, _th, _xa, _ya = cr.text_extents(title)
            cr.set_source_rgb(*text_primary)
            cr.move_to(edge_x - tw if left else edge_x, ly - 2 * s)
            cr.show_text(title)

            cr.select_font_face("Sans", 0, 0)
            cr.set_font_size(max(7.5, 8.5 * s))
            _xb, _yb, tw, _th, _xa, _ya = cr.text_extents(sub)
            cr.set_source_rgb(*text_secondary)
            cr.move_to(edge_x - tw if left else edge_x, ly + 10 * s)
            cr.show_text(sub)

        left_edge = cx - 138 * s
        right_edge = cx + 138 * s
        callout(lt_pt, left_edge, cy - 64 * s, True, "L2" if ps else ("ZL" if nin else "LT"), t("act_aim"))
        callout(lb_pt, left_edge, cy - 32 * s, True, "L1" if ps else ("L" if nin else "LB"), action_name(bound[4]))
        callout(view_pt, left_edge, cy + 2 * s, True, "Share" if ps else ("-" if nin else "View"), action_name(bound[7]))
        callout(ls_pt, left_edge, cy + 36 * s, True, t("pad_lstick"), t("pad_move"))
        callout(dpad_pt, left_edge, cy + 70 * s, True, "D-Pad",
                f"{t('act_leanl')} / {t('act_leanr')}" if bound[8:12] == DEFAULT_BINDS[8:12] else t("pad_bind_custom"))

        callout(rt_pt, right_edge, cy - 64 * s, False, "R2" if ps else ("ZR" if nin else "RT"), t("act_fire"))
        callout(rb_pt, right_edge, cy - 32 * s, False, "R1" if ps else ("R" if nin else "RB"), action_name(bound[5]))
        callout(menu_pt, right_edge, cy + 2 * s, False, "Options" if ps else ("+" if nin else "Menu"), t("pad_menu"))
        callout(
            face_pt, right_edge, cy + 36 * s, False,
            "△ □ × ○" if ps else ("X Y B A" if nin else "Y X A B"),
            f"{action_name(bound[3])} · {action_name(bound[2])} · {action_name(bound[0])} · {action_name(bound[1])}",
        )
        callout(rs_pt, right_edge, cy + 70 * s, False, t("pad_rstick"),
                f"{t('pad_lookaround')} · R3: {action_name(bound[6])}")
