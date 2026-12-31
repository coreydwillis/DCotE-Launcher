"""Clean-room vector controller button mapping preview (Cairo / GTK 4) for Xbox and PlayStation layouts."""
import math

import gi

gi.require_version("Gtk", "4.0")
gi.require_version("Adw", "1")
from gi.repository import Adw, Gtk  # noqa: E402

from ..core.i18n import t  # noqa: E402


def _round_rect(cr, x, y, w, h, r):
    r = min(r, w * 0.5, h * 0.5)
    cr.new_sub_path()
    cr.arc(x + w - r, y + r, r, -math.pi / 2, 0)
    cr.arc(x + w - r, y + h - r, r, 0, math.pi / 2)
    cr.arc(x + r, y + h - r, r, math.pi / 2, math.pi)
    cr.arc(x + r, y + r, r, math.pi, 3 * math.pi / 2)
    cr.close_path()


class ControllerDiagramWidget(Gtk.Box):
    """Xbox / PlayStation toggle + crisp Cairo vector diagram."""

    def __init__(self, playstation: bool = False):
        super().__init__(orientation=Gtk.Orientation.VERTICAL, spacing=8, margin_top=8, margin_bottom=8, margin_start=12, margin_end=12)
        self._playstation = bool(playstation)

        header = Gtk.Box(spacing=8)
        header.append(Gtk.Label(label=t("pad_layout"), xalign=0, hexpand=True, css_classes=["heading"]))
        toggle_box = Gtk.Box(css_classes=["linked"])
        self._btn_xbox = Gtk.ToggleButton(label="Xbox", active=not self._playstation)
        self._btn_ps = Gtk.ToggleButton(label="PlayStation", active=self._playstation)
        self._btn_ps.set_group(self._btn_xbox)
        self._btn_xbox.connect("toggled", self._on_toggled)
        self._btn_ps.connect("toggled", self._on_toggled)
        toggle_box.append(self._btn_xbox)
        toggle_box.append(self._btn_ps)
        header.append(toggle_box)
        self.append(header)

        self._area = Gtk.DrawingArea(content_height=220, hexpand=True)
        self._area.set_draw_func(self._draw)
        self.append(self._area)

        Adw.StyleManager.get_default().connect("notify::dark", lambda *_: self._area.queue_draw())

    def set_playstation(self, playstation: bool) -> None:
        playstation = bool(playstation)
        if self._playstation == playstation:
            return
        self._playstation = playstation
        self._btn_ps.set_active(playstation)
        self._btn_xbox.set_active(not playstation)
        self._area.queue_draw()

    def _on_toggled(self, _btn) -> None:
        self._playstation = self._btn_ps.get_active()
        self._area.queue_draw()

    def _draw(self, _area, cr, width, height) -> None:
        dark = Adw.StyleManager.get_default().get_dark()
        ps = self._playstation

        body_fill = (0.18, 0.18, 0.21) if dark else (0.92, 0.93, 0.96)
        body_stroke = (0.37, 0.37, 0.43) if dark else (0.67, 0.68, 0.73)
        well_fill = (0.12, 0.12, 0.14) if dark else (0.84, 0.85, 0.89)
        cap_fill = (0.28, 0.28, 0.33) if dark else (0.97, 0.98, 0.99)
        cap_stroke = (0.49, 0.49, 0.56) if dark else (0.58, 0.60, 0.64)
        line_col = (0.45, 0.45, 0.53) if dark else (0.61, 0.63, 0.68)
        accent = (0.87, 0.32, 0.91)
        text_primary = (0.95, 0.95, 0.97) if dark else (0.12, 0.12, 0.14)
        text_secondary = (0.70, 0.70, 0.74) if dark else (0.38, 0.38, 0.44)

        cx = width * 0.5
        cy = height * 0.48
        scale = max(0.55, min(width / 620.0, height / 215.0))
        bw, bh = 228.0 * scale, 128.0 * scale
        bx, by = cx - bw * 0.5, cy - bh * 0.5

        # Triggers and bumpers
        cr.set_line_width(1.2 * scale)
        for rx, ry, rw, rh in (
            (bx + 28 * scale, by - 14 * scale, 48 * scale, 16 * scale),
            (bx + bw - 76 * scale, by - 14 * scale, 48 * scale, 16 * scale),
            (bx + 22 * scale, by - 4 * scale, 58 * scale, 12 * scale),
            (bx + bw - 80 * scale, by - 4 * scale, 58 * scale, 12 * scale),
        ):
            _round_rect(cr, rx, ry, rw, rh, 4 * scale)
            cr.set_source_rgb(*well_fill)
            cr.fill_preserve()
            cr.set_source_rgb(*body_stroke)
            cr.stroke()

        # Grips + center shell
        cr.set_line_width(1.5 * scale)
        for gx, gy in ((bx + 21 * scale, by + 80 * scale), (bx + bw - 21 * scale, by + 80 * scale)):
            cr.save()
            cr.translate(gx, gy)
            cr.scale(37 * scale, 54 * scale)
            cr.arc(0, 0, 1, 0, 2 * math.pi)
            cr.restore()
            cr.set_source_rgb(*body_fill)
            cr.fill_preserve()
            cr.set_source_rgb(*body_stroke)
            cr.stroke()

        _round_rect(cr, bx + 10 * scale, by + 4 * scale, bw - 20 * scale, 88 * scale, 26 * scale)
        cr.set_source_rgb(*body_fill)
        cr.fill_preserve()
        cr.set_source_rgb(*body_stroke)
        cr.stroke()
        _round_rect(cr, bx + 12 * scale, by + 6 * scale, bw - 24 * scale, 84 * scale, 24 * scale)
        cr.set_source_rgb(*body_fill)
        cr.fill()

        lt_pt = (bx + 52 * scale, by - 8 * scale)
        lb_pt = (bx + 51 * scale, by + 2 * scale)
        rt_pt = (bx + bw - 52 * scale, by - 8 * scale)
        rb_pt = (bx + bw - 51 * scale, by + 2 * scale)
        view_pt = (cx - 24 * scale, by + (22 if ps else 34) * scale)
        menu_pt = (cx + 24 * scale, by + (22 if ps else 34) * scale)
        ls_pt = (cx - 38 * scale, by + 70 * scale) if ps else (bx + 52 * scale, by + 38 * scale)
        dpad_pt = (bx + 44 * scale, by + 38 * scale) if ps else (cx - 38 * scale, by + 70 * scale)
        face_pt = (bx + bw - 48 * scale, by + 38 * scale)
        rs_pt = (cx + 38 * scale, by + 70 * scale)

        if ps:
            _round_rect(cr, cx - 28 * scale, by + 12 * scale, 56 * scale, 24 * scale, 5 * scale)
            cr.set_source_rgb(*well_fill)
            cr.fill_preserve()
            cr.set_source_rgb(*accent)
            cr.set_line_width(1.3 * scale)
            cr.stroke()
            cr.set_line_width(1.0 * scale)
            for sx in (cx - 38 * scale, cx + 32 * scale):
                _round_rect(cr, sx, by + 18 * scale, 6 * scale, 10 * scale, 3 * scale)
                cr.set_source_rgb(*cap_fill)
                cr.fill_preserve()
                cr.set_source_rgb(*cap_stroke)
                cr.stroke()
        else:
            cr.arc(cx, by + 23 * scale, 9 * scale, 0, 2 * math.pi)
            cr.set_source_rgb(*cap_fill)
            cr.fill_preserve()
            cr.set_source_rgb(*accent)
            cr.set_line_width(1.4 * scale)
            cr.stroke()
            cr.set_line_width(1.0 * scale)
            for px, py in (view_pt, menu_pt):
                cr.arc(px, py, 5 * scale, 0, 2 * math.pi)
                cr.set_source_rgb(*cap_fill)
                cr.fill_preserve()
                cr.set_source_rgb(*cap_stroke)
                cr.stroke()

        # Sticks
        for px, py in (ls_pt, rs_pt):
            cr.arc(px, py, 16 * scale, 0, 2 * math.pi)
            cr.set_source_rgb(*well_fill)
            cr.fill()
            cr.arc(px, py, 11 * scale, 0, 2 * math.pi)
            cr.set_source_rgb(*cap_fill)
            cr.fill_preserve()
            cr.set_source_rgb(*cap_stroke)
            cr.set_line_width(1.2 * scale)
            cr.stroke()

        # D-pad
        dx, dy = dpad_pt
        a, b = 5 * scale, 13 * scale
        pts = [
            (dx - a, dy - b), (dx + a, dy - b), (dx + a, dy - a), (dx + b, dy - a),
            (dx + b, dy + a), (dx + a, dy + a), (dx + a, dy + b), (dx - a, dy + b),
            (dx - a, dy + a), (dx - b, dy + a), (dx - b, dy - a), (dx - a, dy - a),
        ]
        cr.move_to(*pts[0])
        for pt in pts[1:]:
            cr.line_to(*pt)
        cr.close_path()
        cr.set_source_rgb(*cap_fill)
        cr.fill_preserve()
        cr.set_source_rgb(*cap_stroke)
        cr.set_line_width(1.1 * scale)
        cr.stroke()

        # Face buttons
        fx, fy = face_pt
        fd = 13 * scale
        cr.select_font_face("Sans", 0, 1)
        cr.set_font_size(max(6.5, 7 * scale))
        for bx_i, by_i, glyph in (
            (fx, fy - fd, "△" if ps else "Y"),
            (fx - fd, fy, "□" if ps else "X"),
            (fx + fd, fy, "○" if ps else "B"),
            (fx, fy + fd, "×" if ps else "A"),
        ):
            r = 6.5 * scale
            cr.arc(bx_i, by_i, r, 0, 2 * math.pi)
            cr.set_source_rgb(*cap_fill)
            cr.fill_preserve()
            cr.set_source_rgb(*cap_stroke)
            cr.set_line_width(1.0 * scale)
            cr.stroke()
            xb, yb, tw, th, _xa, _ya = cr.text_extents(glyph)
            cr.set_source_rgb(*text_primary)
            cr.move_to(bx_i - tw * 0.5 - xb, by_i - th * 0.5 - yb)
            cr.show_text(glyph)

        # Callouts
        def callout(anchor, edge_x, ly, left, title, sub):
            ax, ay = anchor
            elbow_x = ax - 10 if left else ax + 10
            end_x = edge_x + 6 if left else edge_x - 6
            cr.set_source_rgb(*line_col)
            cr.set_line_width(1.0)
            cr.move_to(ax, ay)
            cr.line_to(elbow_x, ly)
            cr.line_to(end_x, ly)
            cr.stroke()
            cr.set_source_rgb(*accent)
            cr.arc(ax, ay, 2.5, 0, 2 * math.pi)
            cr.fill()

            cr.select_font_face("Sans", 0, 1)
            cr.set_font_size(max(8.5, 9 * scale))
            _xb, _yb, tw, _th, _xa, _ya = cr.text_extents(title)
            cr.set_source_rgb(*text_primary)
            cr.move_to(edge_x - tw if left else edge_x, ly - 2)
            cr.show_text(title)

            cr.select_font_face("Sans", 0, 0)
            cr.set_font_size(max(7.5, 8 * scale))
            _xb, _yb, tw, _th, _xa, _ya = cr.text_extents(sub)
            cr.set_source_rgb(*text_secondary)
            cr.move_to(edge_x - tw if left else edge_x, ly + 10)
            cr.show_text(sub)

        left_edge = bx - 24 * scale
        right_edge = bx + bw + 24 * scale
        callout(lt_pt, left_edge, by - 4 * scale, True, "L2" if ps else "LT", t("act_aim"))
        callout(lb_pt, left_edge, by + 26 * scale, True, "L1" if ps else "LB", t("act_heal"))
        callout(view_pt, left_edge, by + 56 * scale, True, "Share" if ps else "View", t("act_inv"))
        callout(ls_pt, left_edge, by + 88 * scale, True, t("pad_lstick"), t("pad_move"))
        callout(dpad_pt, left_edge, by + 122 * scale, True, "D-Pad", f"{t('act_leanl')} / {t('act_leanr')}")

        callout(rt_pt, right_edge, by - 4 * scale, False, "R2" if ps else "RT", t("act_fire"))
        callout(rb_pt, right_edge, by + 26 * scale, False, "R1" if ps else "RB", t("pad_nextweapon"))
        callout(menu_pt, right_edge, by + 56 * scale, False, "Options" if ps else "Menu", t("pad_menu"))
        callout(
            face_pt, right_edge, by + 88 * scale, False,
            "△ □ × ○" if ps else "Y X A B",
            f"{t('act_jump')} · {t('act_reload')} · {t('act_action')} · {t('act_crouch')}",
        )
        callout(rs_pt, right_edge, by + 122 * scale, False, t("pad_rstick"), t("pad_lookaround"))
