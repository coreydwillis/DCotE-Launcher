"""The launcher's pages: the same ones, in the same order and with the same texts, as on Windows and macOS. Settings that the
game's program for Linux doesn't have yet (the effects that use Metal on macOS) aren't here."""
import threading
import time
from pathlib import Path

import gi

gi.require_version("Gtk", "4.0")
gi.require_version("Adw", "1")
from gi.repository import Adw, Gdk, Gio, GLib, Gtk  # noqa: E402

from ..core import data, dub, options, settings, tools  # noqa: E402
from ..core.i18n import t  # noqa: E402
from .keys import KeyDialog, typed  # noqa: E402
from .widgets import Rows, action, button, esc, group, whole_value  # noqa: E402

# name, title, icon, and whether the simple view hides it (as on Windows)
PAGES = [
    ("display", "nav_display", "video-display-symbolic", False),
    ("graphics", "nav_gfx", "image-x-generic-symbolic", True),
    ("sound", "nav_audio", "audio-speakers-symbolic", False),
    ("mouse-keyboard", "nav_mouse", "input-keyboard-symbolic", False),
    ("controller", "nav_pad", "input-gaming-symbolic", False),
    ("game", "nav_game", "applications-games-symbolic", False),
    ("accessibility", "nav_access", "preferences-desktop-accessibility-symbolic", False),
    ("cheats", "nav_cheats", "starred-symbolic", True),
    ("mods", "nav_mods", "application-x-addon-symbolic", True),
    ("multiplayer", "nav_multiplayer", "network-workgroup-symbolic", False),
]


class Page:
    """A page: `widget` is what it shows, and refresh() puts the current values in it."""

    def __init__(self, win, name: str):
        self.win = win
        self.rows = Rows(win)
        self.widget = Adw.PreferencesPage()
        BUILDERS[name](self)
        if self.rows.keys:
            restore = button(t("mac_defaults"), lambda: win.restore_defaults(self.rows.keys))
            restore.set_halign(Gtk.Align.END)
            self.rows.enabled_when(restore, lambda: any(win.settings[k] != settings.limits(k)[2] for k in self.rows.keys))
            self.add(group("", "", restore))

    def add(self, *groups) -> None:
        for g in groups:
            self.widget.add(g)

    def refresh(self) -> None:
        self.rows.refresh()


# ---- display ----

SIZES = [(7680, 4320), (5120, 2880), (5120, 1440), (3840, 2160), (3840, 1600), (3440, 1440), (3200, 1800), (2880, 1800), (2560, 1600),
         (2560, 1440), (2560, 1080), (1920, 1200), (1920, 1080), (1680, 1050), (1600, 900), (1440, 900), (1366, 768), (1280, 1024),
         (1280, 800), (1280, 720), (1024, 768), (800, 600)]


def parse_size(text: str):
    """(2560, 1440) from "2560x1440", or from only the width, which gives 16:9. None when it isn't a size."""
    import re
    numbers = [int(n) for n in re.findall(r"\d+", text)]
    if len(numbers) not in (1, 2):
        return None
    width, height = numbers if len(numbers) == 2 else (numbers[0], (numbers[0] * 9 + 8) // 16)
    return (width, height) if 640 <= width <= 16384 and 480 <= height <= 16384 else None


def screen_size():
    """The main screen in pixels"""
    monitors = Gdk.Display.get_default().get_monitors()
    if not monitors.get_n_items():
        return None
    monitor = monitors.get_item(0)
    area, scale = monitor.get_geometry(), monitor.get_scale()
    return round(area.width * scale), round(area.height * scale)


def _display(page: Page):
    win, rows = page.win, page.rows
    screen = screen_size()
    sizes = [s for s in SIZES if not screen or (s[0] <= screen[0] and s[1] <= screen[1])]
    if screen and screen not in sizes:
        sizes = sorted(sizes + [screen], reverse=True)
    custom = {"on": False}

    def current():
        return win.settings["resolution_width"], win.settings["resolution_height"]

    def listed():
        return current()[0] == 0 or current() in sizes

    automatic = t("gfx_res_auto", *screen) if screen else t("gfx_res_auto_plain")
    # 0 is automatic, -1 the player's own size, and the others are places in the list
    values = [(0, automatic)] + [(i + 1, "%d × %d" % s) for i, s in enumerate(sizes)]

    def get():
        if custom["on"] or not listed():
            return -1
        return 0 if current()[0] == 0 else sizes.index(current()) + 1

    def put(value):
        custom["on"] = value == -1
        if value == -1:
            entry.set_text("%d×%d" % current() if current()[0] else "")
            rows.refresh()
        else:
            width, height = sizes[value - 1] if value else (0, 0)
            win.change({"resolution_width": width, "resolution_height": height})

    def typed_size(*_):
        size = parse_size(entry.get_text())
        entry.set_title(t("gfx_res_custom_row") + (" " + t("gfx_res_custom_ok", *size) if size else ""))
        if size and not rows.busy and size != current():
            win.change({"resolution_width": size[0], "resolution_height": size[1]})

    rows.keys += ["resolution_width", "resolution_height"]
    resolution = rows.choice_of(t("gfx_res"), t("mac_res_desc"), lambda: values + [(-1, t("ga_intro_custom"))], get, put)
    entry = Adw.EntryRow(title=t("gfx_res_custom_row"), tooltip_text=t("gfx_res_custom_bad"))
    entry.set_use_markup(False)
    if not listed():
        entry.set_text("%d×%d" % current())
    entry.connect("changed", typed_size)
    rows.shown_when(entry, lambda: get() == -1)
    page.add(group("", "",
        resolution, entry,
        rows.choice("windowed", "gfx_mode", "", [(0, t("gfx_mode_fs")), (1, t("gfx_mode_win"))]),
        rows.choice("frame_rate", "gfx_fps", "gfx_fps_desc", [(n, f"{n} fps") for n in (30, 60, 90, 120, 144, 165, 240)]),
        rows.shown_when(rows.switch("vsync", "gfx_vsync", "display_vsync_desc"), lambda: not win.simple),
        rows.slider("field_of_view_percent", "enh_fov", "enh_fov_desc")))


# ---- graphics and sound ----

def _graphics(page: Page):
    win, rows = page.win, page.rows
    specular = rows.choice("character_specular", "enh_specular", "enh_specular_desc", [(n, f"{n}%") for n in (0, 25, 50, 75, 100)])
    rows.enabled_when(specular, lambda: win.settings["character_lighting"] == 2
                      or (win.settings["character_lighting"] == 0 and win.settings["xbox_lighting"] == 1))
    page.add(
        group(t("gfx_quality"), "",
              # in the program for Linux, 1 to 3 are the game's own MSAA
              rows.choice("anti_aliasing", "gfx_aa", "gfx_msaa_desc", [(0, t("gfx_off")), (1, "2x MSAA"), (2, "4x MSAA"), (3, "8x MSAA")]),
              rows.choice("anisotropic_filtering", "gfx_af", "",
                          [(0, t("gfx_af_off")), (2, t("gfx_af_x", 4)), (3, t("gfx_af_x", 8)), (4, t("gfx_af_x", 16))]),
              rows.choice("xbox_brightness", "enh_brightness", "enh_brightness_desc", [(0, "PC"), (1, "Xbox")]),
              rows.switch("film_grain", "gfx_grain", on=0),
              rows.switch("pillarbox_videos", "gfx_videos", "gfx_videos_desc")),
        group(t("gfx_effects"), "",
              rows.choice("xbox_lighting", "enh_lighting", "enh_lighting_desc", [(0, "PC"), (1, "Xbox")]),
              rows.choice("character_lighting", "enh_characters", "enh_characters_desc",
                          [(0, t("enh_characters_follow")), (1, "PC"), (2, "Xbox")]),
              specular,
              rows.switch("lamp_glow", "enh_glow", "enh_glow_desc")))


def _sound(page: Page):
    page.add(group("", t("mac_sound_note"), page.rows.choice(
        "headphone_audio", "au_output", "mac_headphones_desc", [(0, t("au_output_default")), (1, t("mac_headphones")), (2, t("spk_51"))])))


# ---- mouse and keyboard ----

def _mouse_keyboard(page: Page):
    win, rows = page.win, page.rows

    def set_invert(on):
        win.change_options(lambda o: setattr(o, "invert_mouse", on))

    page.add(group("", "",
        rows.switch("modern_mouse", "mo_modern", "mo_modern_desc"),
        rows.enabled_when(rows.slider("mouse_sensitivity", "mo_sens", step=10, shown=lambda v: "%.1f" % (v / 100)),
                          lambda: win.settings["modern_mouse"] == 1),
        rows.enabled_when(rows.switch_of(t("mo_invert"), "", lambda: bool(win.options and win.options.invert_mouse), set_invert),
                          lambda: win.options is not None),
        rows.shown_when(rows.choice("cursor_size", "enh_cursor", "enh_cursor_desc",
                                    [(0, t("enh_auto"))] + [(n, f"{n}%") for n in (100, 150, 200, 300, 400)]), lambda: not win.simple)))

    def change(name):
        KeyDialog(t("act_" + name), lambda key: win.change_options(lambda o: o.assign(key, name))).present(win)

    keys = group(t("keys_title"))
    missing = rows.shown_when(action(t("keys_nofile")), lambda: win.options is None)
    keys.add(missing)
    for name in options.ACTIONS:
        press = button("", lambda name=name: change(name))
        press.set_tooltip_text(t("keys_edit"))

        def refresh(name=name, press=press):
            if win.options:
                press.set_label(options.key_name(win.options[name], typed))

        rows.on_refresh(refresh)
        keys.add(rows.shown_when(action(t("act_" + name), "", press), lambda: win.options is not None))
    both = []
    for text, layout in (("keys_modern", options.MODERN), ("keys_original", options.ORIGINAL)):
        b = button(t(text), lambda layout=layout: win.change_options(lambda o: o.apply(layout)))
        both.append(rows.enabled_when(b, lambda layout=layout: bool(win.options and not win.options.has(layout))))
    keys.add(rows.shown_when(action(t("pad_layout"), "", *both), lambda: win.options is not None))
    page.add(keys)


# ---- controller ----

def controllers():
    names = []
    for file in sorted(Path("/sys/class/input").glob("js*/device/name")):
        try:
            names.append(file.read_text().strip())
        except OSError:
            pass
    return names


def _controller(page: Page):
    from ..controller import is_nintendo_name, is_playstation_name
    from .controller_diagram import ACTION_NAMES, BIND_KEYS, ControllerDiagramWidget, action_name, touchpad_choices
    win, rows = page.win, page.rows

    def used():
        return win.settings["controller"] == 1

    enable = rows.switch("controller", "pad_enable")
    diagram = ControllerDiagramWidget(False)
    rows.on_refresh(lambda: diagram.set_bindings([win.settings[k] for k in BIND_KEYS]))
    rows.on_refresh(lambda: diagram.set_touchpad(*[win.settings[k] for k in ("controller_touchpad_mode", "controller_touchpad_left", "controller_touchpad_right")]))
    last_names = [None]

    def status(*_):
        names = [] if win.demo else controllers()
        enable.set_subtitle(", ".join(names) or t("pad_off"))
        if names != last_names[0]:
            last_names[0] = list(names)
            if any(is_playstation_name(n) for n in names):
                diagram.set_style("playstation")
            elif any(is_nintendo_name(n) for n in names):
                diagram.set_style("nintendo")
            else:
                diagram.set_style("xbox")

    rows.on_refresh(status)
    # kept on the page: the watch ends with it
    page.watch = Gio.File.new_for_path("/dev/input").monitor_directory(Gio.FileMonitorFlags.NONE, None)
    page.watch.connect("changed", status)
    page.add(group("", "", enable, *[rows.enabled_when(row, used) for row in (
        rows.slider("controller_look_speed", "pad_look", step=5, shown=lambda v: f"{v}°/s"),
        rows.switch("controller_invert", "pad_invert"),
        rows.switch("controller_rumble", "pad_rumble", "mac_rumble_desc"))],
        rows.shown_when(rows.enabled_when(rows.slider("controller_rumble_strength_percent", "pad_rumble_strength", step=5, shown=lambda v: f"{v}%"), lambda: used() and win.settings["controller_rumble"] == 1), lambda: not win.simple),
        rows.shown_when(rows.enabled_when(rows.slider("controller_deadzone_percent", "pad_deadzone", step=1, shown=lambda v: f"{v}%"), used), lambda: not win.simple),
        rows.shown_when(rows.enabled_when(rows.slider("controller_curve_percent", "pad_curve", step=5, shown=lambda v: f"{v / 100:.2f}"), used), lambda: not win.simple),
        rows.shown_when(rows.enabled_when(rows.switch("controller_analog_lean", "pad_lean", "pad_lean_desc"), used), lambda: not win.simple),
        rows.shown_when(rows.enabled_when(rows.choice("controller_gyro_mode", "pad_gyro", "pad_gyro_desc",
                                                      [(0, t("pad_gyro_off")), (1, t("pad_gyro_lean")), (2, t("pad_gyro_aim")), (3, t("pad_gyro_aim_lt"))]), used), lambda: not win.simple),
        rows.shown_when(rows.enabled_when(rows.slider("controller_gyro_sensitivity_percent", "pad_gyro_sens", step=5, shown=lambda v: f"{v / 100:.2f}x"), lambda: used() and win.settings["controller_gyro_mode"] != 0), lambda: not win.simple),
        rows.shown_when(rows.enabled_when(rows.switch("controller_gyro_invert", "pad_gyro_invert", "pad_gyro_invert_desc"), lambda: used() and win.settings["controller_gyro_mode"] != 0), lambda: not win.simple)))
    # what each rebindable button does (the defaults are the layout of pad.c in DCoTE Recomp)
    titles = ["pad_a", "pad_b", "pad_x", "pad_y", "LB / L1", "RB / R1", "pad_r3", "pad_view", "pad_dup", "pad_ddown", "pad_dleft", "pad_dright"]
    actions = [(i, t(name)) for i, name in enumerate(ACTION_NAMES)]
    bind_group = group(t("pad_layout"), t("pad_bind_desc"),
                       *[rows.enabled_when(rows.choice(key, title, "", actions), used) for key, title in zip(BIND_KEYS, titles)])
    page.add(rows.shown_when(bind_group, lambda: not win.simple))
    touchpad = touchpad_choices()
    touch_on = lambda: used() and win.settings["controller_touchpad_mode"] == 1
    page.add(rows.shown_when(group("", "",
        rows.enabled_when(rows.switch("controller_touchpad_mode", "pad_touch", "pad_touch_desc"), used),
        rows.enabled_when(rows.choice("controller_touchpad_left", "pad_touch_left", "", touchpad), touch_on),
        rows.enabled_when(rows.choice("controller_touchpad_right", "pad_touch_right", "", touchpad), touch_on)), lambda: not win.simple))
    page.add(group("", "", Adw.PreferencesRow(child=diagram, activatable=False)))
    # 0..11 is the button of BIND_KEYS, a name is a fixed job
    layout = [("pad_lstick", "pad_move"), ("pad_rstick", "pad_lookaround"), ("pad_r3", 6), ("LT / L2", "act_aim"),
              ("RT / R2", "act_fire"), ("LB / L1", 4), ("RB / R1", 5), ("pad_a", 0), ("pad_b", 1),
              ("pad_x", 2), ("pad_y", 3), ("pad_dup", 8), ("pad_ddown", 9), ("pad_dleft", 10),
              ("pad_dright", 11), ("pad_view", 7), ("Menu / Options", "pad_menu")]
    shown = [(Gtk.Label(label="", css_classes=["dim-label"]), what) for _, what in layout]
    rows.on_refresh(lambda: [label.set_label(action_name(win.settings[BIND_KEYS[what]]) if isinstance(what, int) else t(what))
                             for label, what in shown])
    page.add(group(t("pad_layout"), t("pad_layout_hint") + " " + t("pad_menus"),
                   *[action(t(key), "", label) for (key, _), (label, _) in zip(layout, shown)]))


# ---- game ----

def _game(page: Page):
    win, rows = page.win, page.rows
    custom = {"on": False}
    texts = {0: "ga_intro_desc_none", settings.INTROS_RECOMMENDED: "ga_intro_desc_recommended", settings.INTROS_ALL: "ga_intro_desc_all",
             -1: "ga_intro_desc_custom"}

    def get():
        value = win.settings["skip_intro_videos"]
        return -1 if custom["on"] or value not in texts else value

    def put(value):
        custom["on"] = value == -1
        if value == -1:
            rows.refresh()
        else:
            win.change({"skip_intro_videos": value})

    rows.keys.append("skip_intro_videos")
    intro = rows.choice_of(t("ga_intro"), "", lambda: [(0, t("ga_intro_none")), (settings.INTROS_RECOMMENDED, t("ga_intro_rec")),
                                                       (settings.INTROS_ALL, t("ga_intro_all")), (-1, t("ga_intro_custom"))], get, put)
    rows.on_refresh(lambda: intro.set_subtitle(t(texts[get()])))
    videos = []
    for bit, title in settings.INTROS:
        check = Gtk.CheckButton(valign=Gtk.Align.CENTER)
        row = Adw.ActionRow(title=t(title), activatable_widget=check)
        row.set_use_markup(False)
        row.add_prefix(check)
        rows.on_refresh(lambda check=check, bit=bit: check.set_active(bool(win.settings["skip_intro_videos"] & bit)))

        def toggled(check, bit=bit):
            if not rows.busy:
                value = win.settings["skip_intro_videos"]
                win.change({"skip_intro_videos": value | bit if check.get_active() else value & ~bit})

        check.connect("toggled", toggled)
        videos.append(rows.shown_when(row, lambda: get() == -1))

    # the voices: the game's own, or the Czech dub after the player has added it
    rows.keys.append("czech_voices")
    voices = rows.choice_of(t("dub_voice"), t("dub_note"),
                            lambda: [(0, t("dub_original"))] + [(1, "Čeština (dabing)")] * dub.available(win.game_dir),
                            lambda: win.settings["czech_voices"] if dub.available(win.game_dir) else 0,
                            lambda value: win.change({"czech_voices": value}))
    get_dub = action(t("dub_download"), "", button(t("dub_zip"), lambda: win.browse_dub(False)),
                     button(t("dub_folder"), lambda: win.browse_dub(True)))
    get_dub.add_prefix(Gtk.Image(icon_name="adw-external-link-symbolic"))
    get_dub.set_activatable(True)
    get_dub.connect("activated", lambda _row: win.open_uri(dub.download_page()))

    saves = group(t("ga_saves_group"), "", rows.switch("save_time_24h", "ga_savetime", "mac_savetime_note"),
                  action(t("ga_saves"), "", button(t("mac_show"), win.show_saves)))
    page.add(
        group("", "", rows.choice("language", "ga_lang", "", [(0, "English"), (1, "Deutsch"), (2, "Français")]), voices,
              rows.shown_when(get_dub, lambda: not win.simple)),
        group(t("ga_startup_group"), "", intro, *videos,
              rows.shown_when(rows.switch("skip_legal_video", "ga_legal_skip", "ga_legal_skip_desc"), lambda: not win.simple)),
        group(t("ga_gameplay_group"), "",
              rows.choice("body_fade_seconds", "ga_body_fade", "ga_body_fade_desc",
                          [(-1, t("ga_body_original")), (60, t("ga_body_one")), (300, t("ga_body_five")), (900, t("ga_body_fifteen")),
                           (0, t("ga_body_never"))]),
              rows.choice("loading_screen_time", "ga_loading", "ga_loading_desc",
                          [(0, t("ga_body_original"))] + [(n, t("ga_loading_seconds", n)) for n in (5, 10, 20)] + [(-1, t("ga_loading_button"))])),
        rows.shown_when(saves, lambda: not win.simple),
        group("", "", game_folder_row(win)))


def game_folder_row(win) -> Adw.ActionRow:
    show = button(t("mac_show"), win.show_game_folder)
    show.set_sensitive(win.game_dir is not None)
    return action(t("mac_folder"), win.display(win.game_dir) or t("game_none"), show, button(t("mac_choose"), win.browse_folder))


# ---- accessibility ----

COLORS = [(-1, "acc_color_game"), (0xFFFFFF, "acc_color_white"), (0xFFE14D, "acc_color_yellow"), (0x7CFC8A, "acc_color_green"),
          (0x66E0FF, "acc_color_blue"), (0xFF6666, "acc_color_red")]


def _subtitle_preview(page: Page) -> Gtk.Widget:
    """Subtitles roughly as the game shows them, over a dim room."""
    win = page.win
    text = Gtk.Label(justify=Gtk.Justification.CENTER, wrap=True, hexpand=True, css_classes=["subtitle-text"])
    room = Gtk.Box(css_classes=["subtitle-room"], height_request=130, overflow=Gtk.Overflow.HIDDEN)
    text.set_valign(Gtk.Align.END)
    text.set_margin_bottom(10)
    room.append(text)
    css = Gtk.CssProvider()
    Gtk.StyleContext.add_provider_for_display(Gdk.Display.get_default(), css, Gtk.STYLE_PROVIDER_PRIORITY_APPLICATION)

    def refresh():
        color, size = win.settings["subtitle_color"], win.settings["subtitle_size_percent"]
        text.set_markup('<span size="%d"><span color="#808080">Jack Walters</span>\n<span color="#%06X">%s</span></span>' % (
            10 * 1024 * size // 100, 0xBFBFBF if color < 0 else color, esc(t("acc_preview"))))
        css.load_from_string(".subtitle-text { background-color: rgba(0, 0, 0, %.2f); }" % (win.settings["subtitle_background"] / 100))

    page.rows.on_refresh(refresh)
    return room


def _accessibility(page: Page):
    win, rows = page.win, page.rows
    picking = {"on": False}

    def get():
        value = win.settings["subtitle_color"]
        return -2 if picking["on"] or all(v != value for v, _ in COLORS) else value

    def put(value):
        picking["on"] = value == -2
        if value == -2:
            rows.refresh()
        else:
            win.change({"subtitle_color": value})

    picker = Gtk.ColorDialogButton(dialog=Gtk.ColorDialog(with_alpha=False))

    def show_color():
        value, color = max(win.settings["subtitle_color"], 0), Gdk.RGBA()
        color.parse("#%06X" % value)
        picker.set_rgba(color)

    def picked(*_):
        c = picker.get_rgba()
        value = round(c.red * 255) << 16 | round(c.green * 255) << 8 | round(c.blue * 255)
        if not rows.busy and value != win.settings["subtitle_color"]:
            win.change({"subtitle_color": value})

    rows.on_refresh(show_color)
    picker.connect("notify::rgba", picked)
    rows.keys.append("subtitle_color")

    def subtitles():
        return win.options is not None and win.options.subtitles is not None

    show = rows.switch_of(t("acc_show"), "", lambda: win.options.subtitles if subtitles() else True,
                          lambda on: win.change_options(lambda o: setattr(o, "subtitles", on)))
    rows.enabled_when(show, subtitles)
    rows.on_refresh(lambda: show.set_tooltip_text(None if win.options else t("keys_nofile")))
    page.add(
        group(t("au_subtitles"), "", _subtitle_preview(page)),
        group("", "", show,
              rows.choice_of(t("acc_color"), t("acc_color_desc"), lambda: [(v, t(k)) for v, k in COLORS] + [(-2, t("ga_intro_custom"))], get, put),
              rows.shown_when(action(t("acc_color_pick"), "", picker), lambda: get() == -2),
              rows.slider("subtitle_size_percent", "acc_size", step=5),
              rows.slider("subtitle_background", "acc_back", "acc_back_desc", step=5)),
        group(t("acc_effects"), t("acc_effects_hint") + ". " + t("acc_note"),
              rows.slider("screen_shake", "acc_shake", "acc_shake_desc", step=5),
              rows.slider("flashes", "acc_flash", "acc_flash_desc", step=5),
              rows.slider("view_distortion", "acc_distort", "acc_distort_desc", step=5),
              rows.slider("control_drift", "acc_drift", "acc_drift_desc", step=5)))


# ---- cheats ----

CHEATS = [
    ("Play", [("god_mode", "GodMode"), ("infinite_ammo", "InfiniteAmmo"), ("all_weapons", "GiveAllWeapons"),
              ("double_escape_time", "DoubleEscapeTime")]),
    ("Unlocks", [("unlock_difficulty", "UnlockDifficulty"), ("unlock_cinematics", "UnlockCinematics"),
                 ("unlock_bonus_content", "UnlockAllContent"), ("extended_end_movie", "ExtendedEndMovie")]),
    ("Developer", [("debug_menu", "DebugMenu"), ("dev_continue", "DevContinue"), ("start_in_fly_mode", "StartInFlyMode"),
                   ("reach_arm", "ReachArm"), ("pick_start_map", "PickStartMap")])]


def _cheats(page: Page):
    page.add(group("", t("cheat_restart")))
    for name, cheats in CHEATS:
        page.add(group(t("cheat_" + name), "", *[
            page.rows.switch("cheat_" + key, "cheat_" + text, "cheat_" + text + "_desc") for key, text in cheats]))


# ---- mods ----

def _mods(page: Page):
    win = page.win
    holder = {"group": None}
    studio = button(t("mods_studio_get"), lambda: win.open_uri(data.product()["modStudio"]))
    imports = button(t("mods_import") + "…", win.browse_pack)
    imports.set_sensitive(tools.included(tools.dcotemod()))
    page.add(group("", "", action(t("mac_mods_add"), t("mac_mods_add_desc"), imports, button(t("mods_folder"), win.show_mods)),
                   action(t("mods_studio"), t("mods_studio_desc"), studio)))

    def refresh():
        state = [(p.id, p.enabled, p.summary(), p.details()) for p in win.packs], win.changing_mods
        if holder.get("state") == state:
            return
        holder["state"] = state
        if holder["group"]:
            page.widget.remove(holder["group"])
        packs = group("", t("mac_mods_note") if win.packs else "", *[_pack_row(win, i, p) for i, p in enumerate(win.packs)])
        if not win.packs:
            packs.add(action(t("mac_mods_none"), t("mac_mods_none_desc")))
        packs.set_sensitive(not win.changing_mods)
        holder["group"] = packs
        page.add(packs)

    page.rows.on_refresh(refresh)
    drop = Gtk.DropTarget.new(Gio.File, Gdk.DragAction.COPY)

    def dropped(_target, file, _x, _y):
        if not (file.get_path() or "").lower().endswith(".zip"):
            return False
        win.import_pack(Path(file.get_path()))
        return True

    drop.connect("drop", dropped)
    page.widget.add_controller(drop)


def _pack_row(win, index: int, pack) -> Adw.ExpanderRow:
    row = Adw.ExpanderRow(title=pack.name, subtitle=pack.summary())
    row.set_use_markup(False)
    usable = not pack.broken and tools.included(tools.dcotemod())
    for icon, text, way, there in (("go-up-symbolic", "mods_up", "up", index > 0),
                                   ("go-down-symbolic", "mods_down", "down", index < len(win.packs) - 1)):
        b = Gtk.Button(icon_name=icon, tooltip_text=t(text), valign=Gtk.Align.CENTER, css_classes=["flat"], sensitive=usable and there)
        b.connect("clicked", lambda _b, way=way: win.change_mods(["move", pack.id, way]))
        row.add_suffix(b)
    on = Gtk.Switch(active=pack.enabled, valign=Gtk.Align.CENTER, sensitive=usable)
    on.update_property([Gtk.AccessibleProperty.LABEL], [pack.name])
    on.connect("notify::active", lambda s, _p: win.change_mods(["enable" if s.get_active() else "disable", pack.id]))
    row.add_suffix(on)
    details = Gtk.Label(label=pack.details(), xalign=0, wrap=True, selectable=True, margin_top=12, margin_bottom=12, margin_start=12, margin_end=12)
    row.add_row(details)
    return row


# ---- multiplayer ----

def _multiplayer(page: Page):
    """Host or Join start the game as Play does, with a session file that takes it straight to the chosen map
    (docs/multiplayer.md). The same layout, with the same fields, is in the Windows and macOS launchers."""
    win = page.win
    prefs = win.multiplayer_prefs()
    mine = tools.local_addresses()

    who_choices = [
        ("anyone", "Anyone Online (Public)"),
        ("friends", "Friends I Invite (Room Code)"),
        ("network", "My Network Only (LAN)"),
    ]
    who_ids = [w[0] for w in who_choices]
    who_help = {
        "anyone": "Your room is listed in Public Games on PsyNet, and anyone can join.",
        "friends": "Online via PsyNet, not in Public Games. Friends join with your room code or invite.",
        "network": "People on the same local network find your game automatically in Join a Game, Local Network (LAN).",
    }
    weapon_ids = [w[0] for w in tools.MULTIPLAYER_WEAPONS]
    score_choices = [(0, "Mode Default"), (3, "3"), (5, "5"), (10, "10"), (15, "15"), (20, "20"),
                     (30, "30"), (50, "50"), (60, "60"), (100, "100"), (150, "150"), (200, "200")]
    time_choices = [(0, "Mode Default"), (180, "3 minutes"), (300, "5 minutes"), (600, "10 minutes"),
                    (900, "15 minutes"), (1200, "20 minutes")]
    lives_choices = [(0, "Mode Default (3)"), (1, "1"), (2, "2"), (3, "3"), (5, "5"), (10, "10")]

    def combo(title: str, subtitle: str, labels) -> Adw.ComboRow:
        row = Adw.ComboRow(title=title, subtitle=subtitle, model=Gtk.StringList.new(list(labels)))
        row.set_use_markup(False)
        whole_value(row)
        return row

    def select_value(row: Adw.ComboRow, values, value, fallback_idx=0):
        row.set_selected(values.index(value) if value in values else fallback_idx)

    def saved_int(key: str, choices):
        raw = prefs.get(key, "0")
        try:
            val = int(raw)
        except ValueError:
            val = 0
        allowed = [c[0] for c in choices]
        return allowed.index(val) if val in allowed else 0

    def initial_who() -> str:
        saved_who = prefs.get("who_can_join", "")
        if saved_who in who_ids:
            return saved_who
        on = prefs.get("online", "1") == "1"
        pub = prefs.get("listed", "1") == "1"
        if not on:
            return "network"
        return "anyone" if pub else "friends"

    # Join / Host switcher at top
    switcher = Gtk.Box(css_classes=["linked"], halign=Gtk.Align.CENTER)
    btn_tab_join = Gtk.ToggleButton(label="Join a Game", active=True)
    btn_tab_host = Gtk.ToggleButton(label="Host a Game", group=btn_tab_join)
    switcher.append(btn_tab_join)
    switcher.append(btn_tab_host)
    switch_group = group()
    switch_row = Adw.PreferencesRow(activatable=False, selectable=False, child=switcher)
    switcher.set_margin_top(6)
    switcher.set_margin_bottom(6)
    switch_group.add(switch_row)

    # Shared player name
    name = Adw.EntryRow(title="Player Name")
    name.set_use_markup(False)
    name.set_text(prefs.get("name") or "Player")   # not the user's account name: a listed room shows it to everyone
    name_group = group("", "", name)

    # Join controls
    address = Adw.EntryRow(title="Host Address or Room Code")
    address.set_use_markup(False)
    address.set_text(prefs.get("address", ""))
    server = Adw.EntryRow(title="PsyNet Server")
    server.set_use_markup(False)
    server.set_text(prefs.get("server") or tools.PSYNET_SERVER)

    # Host controls
    mode_ids = [m[0] for m in tools.MULTIPLAYER_MODES]
    mode = combo("Mode", "Game mode when you host.", [m[1] for m in tools.MULTIPLAYER_MODES])
    select_value(mode, mode_ids, prefs.get("mode", "coop"))
    map_ids = [m[0] for m in tools.MULTIPLAYER_MAPS]
    mp_map = combo("Map", "Starting level. Players who join load the host's map.", [m[1] for m in tools.MULTIPLAYER_MAPS])
    select_value(mp_map, map_ids, prefs.get("level", "01_HOUSE"))
    difficulty = combo("Difficulty", "Everyone plays at this difficulty.", ["Easy", "Normal", "Hard", "Mythos"])
    saved_diff = prefs.get("difficulty", "2")
    difficulty.set_selected(int(saved_diff) - 1 if saved_diff in ("1", "2", "3", "4") else 1)

    try:
        save_folder = tools._engine(win.game_dir) if getattr(win, "game_dir", None) else None
    except OSError:
        save_folder = None
    coop_slot = combo("Co-op Save Slot", "Reserves a shared world slot (1 to 3) for the host co-op save store.", tools.coop_save_slot_labels(save_folder))
    saved_slot = prefs.get("coop_slot", "0")
    coop_slot.set_selected(int(saved_slot) if saved_slot in ("1", "2", "3") else 0)

    who = combo("Who Can Join", "", [w[1] for w in who_choices])
    select_value(who, who_ids, initial_who())
    room_name = Adw.EntryRow(title="Room Name")
    room_name.set_use_markup(False)
    room_name.set_text(prefs.get("room_name", ""))
    host_server = Adw.EntryRow(title="PsyNet Server")
    host_server.set_use_markup(False)
    host_server.set_text(prefs.get("server") or tools.PSYNET_SERVER)

    def sync_server_fields(src, dst):
        if dst.get_text() != src.get_text():
            dst.set_text(src.get_text())

    server.connect("changed", lambda *_: sync_server_fields(server, host_server))
    host_server.connect("changed", lambda *_: sync_server_fields(host_server, server))

    weapon_set = combo("Weapon Set", "Starting weapons granted each round or match.", [w[1] for w in tools.MULTIPLAYER_WEAPONS])
    select_value(weapon_set, weapon_ids, prefs.get("weapon_set", "default"))
    score_limit = combo("Score Limit", "Target score to win the match.", [c[1] for c in score_choices])
    score_limit.set_selected(saved_int("score_limit", score_choices))
    time_limit = combo("Time Limit", "Maximum match length.", [c[1] for c in time_choices])
    time_limit.set_selected(saved_int("time_limit", time_choices))
    lives = combo("Lives", "Lives per player in Elimination.", [c[1] for c in lives_choices])
    lives.set_selected(saved_int("lives", lives_choices))

    allow_mods = Adw.SwitchRow(title="Allow Mods",
                               subtitle="Off turns off everyone's mod packs while in multiplayer. On lets players keep their own mods.")
    allow_mods.set_use_markup(False)
    allow_mods.set_active(prefs.get("allow_mods") == "1")
    friendly_fire = Adw.SwitchRow(title="Friendly Fire",
                                  subtitle="Players' shots hurt each other. Off disables team damage.")
    friendly_fire.set_use_markup(False)
    friendly_fire.set_active(prefs.get("friendly_fire") == "1")
    coop_enemies = Adw.SwitchRow(title="Twice the Enemies", subtitle="Each enemy a level adds comes twice in every player's game.")
    coop_enemies.set_use_markup(False)
    coop_enemies.set_active(prefs.get("coop_enemies") == "1")

    def current_who() -> str:
        return who_ids[who.get_selected()]

    def current_online_listed():
        choice = current_who()
        if choice == "anyone":
            return True, True
        if choice == "friends":
            return True, False
        return False, False

    def launch_mp(role: str, override_address=None) -> None:
        on, pub = current_online_listed()
        m_id = mode_ids[mode.get_selected()]
        win.start_multiplayer(
            role,
            name.get_text(),
            address.get_text() if override_address is None else override_address,
            difficulty.get_selected() + 1,
            friendly_fire.get_active(),
            coop_enemies.get_active(),
            m_id,
            map_ids[mp_map.get_selected()],
            allow_mods.get_active(),
            on,
            pub,
            room_name.get_text(),
            server.get_text(),
            who_can_join=current_who(),
            weapon_set=weapon_ids[weapon_set.get_selected()],
            score_limit=score_choices[score_limit.get_selected()][0],
            time_limit=time_choices[time_limit.get_selected()][0],
            lives=lives_choices[lives.get_selected()][0],
            coop_slot=coop_slot.get_selected(),
        )

    def sync_host_rules(*_args):
        m_id = mode_ids[mode.get_selected()]
        choice = current_who()
        who.set_subtitle(who_help[choice])
        host_server.set_visible(choice != "network")
        coop_slot.set_visible(m_id == "coop")
        score_limit.set_visible(m_id in tools.SCORE_LIMIT_MODES)
        time_limit.set_visible(m_id not in ("coop", "last_stand"))
        lives.set_visible(m_id == "elimination")
        friendly_fire.set_visible(m_id in tools.FRIENDLY_FIRE_MODES)
        coop_enemies.set_visible(m_id in tools.COOP_ENEMIES_MODES)

    mode.connect("notify::selected", sync_host_rules)
    who.connect("notify::selected", sync_host_rules)
    sync_host_rules()

    def reset_hosting():
        dialog = Adw.AlertDialog(heading="Reset Hosting?", body="This puts every hosting setting back to defaults while keeping your player name.")
        dialog.add_response("cancel", t("btn_cancel"))
        dialog.add_response("reset", "Reset")
        dialog.set_response_appearance("reset", Adw.ResponseAppearance.DESTRUCTIVE)
        dialog.set_close_response("cancel")

        def answered(_dialog, response: str):
            if response == "reset":
                mode.set_selected(0)
                mp_map.set_selected(0)
                difficulty.set_selected(1)
                coop_slot.set_selected(0)
                who.set_selected(0)
                room_name.set_text("")
                server.set_text(tools.PSYNET_SERVER)
                weapon_set.set_selected(0)
                score_limit.set_selected(0)
                time_limit.set_selected(0)
                lives.set_selected(0)
                allow_mods.set_active(False)
                friendly_fire.set_active(False)
                coop_enemies.set_active(False)
                sync_host_rules()

        dialog.connect("response", answered)
        dialog.present(win)

    host = button("Start Hosting", lambda: launch_mp("host"), style="suggested-action")
    reset_host_btn = button("Reset Hosting", reset_hosting)
    join = button("Join", lambda: launch_mp("join"), style="suggested-action")

    # Full-width PsyNet public rooms group
    public_note = Gtk.Label(
        xalign=0, wrap=True, css_classes=["dim-label"], label="Checking PsyNet server...",
        margin_top=10, margin_bottom=10, margin_start=12, margin_end=12,
    )
    note_row = Adw.PreferencesRow(activatable=False, selectable=False, child=public_note)
    public_group = group("Public Games", "Rooms listed on the PsyNet server. Joining one needs no address.")
    public_group.add(note_row)
    public_rows = []
    lobby = {"asking": False, "asked": 0.0, "misses": 0, "shown": None, "server": "", "timer": 0}

    # Local network (LAN) discovery group (UDP 39742)
    lan_note = Gtk.Label(
        xalign=0, wrap=True, css_classes=["dim-label"],
        label=f"Listening for games on your local network (UDP {tools.MULTIPLAYER_LAN_PORT})...",
        margin_top=10, margin_bottom=10, margin_start=12, margin_end=12,
    )
    lan_note_row = Adw.PreferencesRow(activatable=False, selectable=False, child=lan_note)
    lan_group = group("Local Network (LAN)", "Games found automatically on your network. Click Join to check and enter.")
    lan_group.add(lan_note_row)
    lan_rows = []
    lan_state = {"listener": tools.LanDiscovery(), "shown": None, "timer": 0}

    def show_rooms(where, by_button, rooms, problem) -> bool:
        lobby["asking"] = False
        lobby["misses"] = lobby["misses"] + 1 if problem else 0
        if problem and not by_button and lobby["misses"] < 2 and public_rows and where == lobby["server"]:
            return False
        lobby["server"] = where
        total_players = sum(max(0, r.players) for r in rooms)
        room_word = "public game" if len(rooms) == 1 else "public games"
        public_note.set_label(problem or (
            f"Connected to PsyNet ({where}). {tools.online_players_label(total_players)} in {len(rooms)} {room_word}." if rooms
            else f"Connected to PsyNet ({where}). No public games right now. Host one and it shows here."
        ))
        note_row.set_visible(bool(public_note.get_label()))
        win._show_online_players(None if problem else total_players)
        rooms = sorted(rooms, key=lambda r: (not r.joinable(), r.code))
        if (where, rooms, win.can_play) == lobby["shown"]:
            return False
        lobby["shown"] = (where, rooms, win.can_play)
        for row in public_rows:
            public_group.remove(row)
        public_rows.clear()
        for room in rooms:
            join_room = button("Join", lambda r=room: launch_mp("join", tools.invite(r.code, where)))
            join_room.set_sensitive(room.joinable() and win.can_play)
            row = action(room.name or room.code, f"{room.summary()}. Room {room.code}.", join_room)
            public_group.add(row)
            public_rows.append(row)
        return False

    def refresh_rooms(by_button=True):
        if lobby["asking"]:
            return
        lobby["asking"], lobby["asked"] = True, time.monotonic()
        where = server.get_text().strip() or tools.PSYNET_SERVER

        def ask():
            try:
                rooms, problem = tools.query_public_rooms(where)
            except Exception as error:
                rooms, problem = [], f"Can't list public games: {error}"
            GLib.idle_add(show_rooms, where, by_button, rooms, problem)

        threading.Thread(target=ask, daemon=True).start()

    def update_rooms() -> bool:
        typing = server.get_state_flags() & Gtk.StateFlags.FOCUS_WITHIN
        wait = 5 if win.is_active() else 15
        if not (win.playing or typing) and (not lobby["asked"] or time.monotonic() - lobby["asked"] >= wait):
            refresh_rooms(False)
        return GLib.SOURCE_CONTINUE

    def poll_lan() -> bool:
        if win.demo or win.playing:
            return GLib.SOURCE_CONTINUE
        hosts = lan_state["listener"].poll(timeout=5.0)
        key = (tuple((h.address, h.port, h.version, h.players, h.max_players, h.mode, h.level, h.host, h.password, h.name) for h in hosts), win.can_play)
        if key == lan_state["shown"]:
            return GLib.SOURCE_CONTINUE
        lan_state["shown"] = key
        lan_note_row.set_visible(not hosts)
        for row in lan_rows:
            lan_group.remove(row)
        lan_rows.clear()
        for host_info in hosts:
            label = host_info.action()
            target = host_info.endpoint()
            btn = button(label, lambda t=target: (address.set_text(t), launch_mp("join", t)))
            btn.set_sensitive(host_info.joinable() and win.can_play)
            title = host_info.name or host_info.host
            row = action(title, f"{host_info.summary()}. {target}.", btn)
            lan_group.add(row)
            lan_rows.append(row)
        return GLib.SOURCE_CONTINUE

    def page_shown(*_args):
        if not lobby["timer"]:
            update_rooms()
            lobby["timer"] = GLib.timeout_add(500, update_rooms)
        if not win.demo and not lan_state["timer"]:
            lan_state["listener"].start()
            poll_lan()
            lan_state["timer"] = GLib.timeout_add(500, poll_lan)

    def page_hidden(*_args):
        if lobby["timer"]:
            GLib.source_remove(lobby["timer"])
            lobby["timer"] = 0
        if lan_state["timer"]:
            GLib.source_remove(lan_state["timer"])
            lan_state["timer"] = 0
        lan_state["listener"].stop()

    public_group.connect("map", page_shown)
    public_group.connect("unmap", page_hidden)
    public_group.set_header_suffix(button("Refresh", refresh_rooms, icon="view-refresh-symbolic"))

    direct_join_group = group(
        "Join by Address or Room Code",
        "Enter a host address, a room code, or an invite (CODE@server).",
        address, server, action("Join Game", "Checks the host before launching the game.", join),
    )

    host_top_group = group(
        "Host a Game",
        (f"Your address: {', '.join(mine)}. " if mine else "") +
        f"Hosting uses UDP port {tools.MULTIPLAYER_PORT} (and UDP {tools.MULTIPLAYER_LAN_PORT} for LAN discovery).",
        action("Start Hosting", "Starts the game and opens your room.", host),
        action("Reset Hosting", "Restores hosting options on this tab back to defaults.", reset_host_btn),
    )
    host_game_group = group("Game", "", mode, mp_map, difficulty, coop_slot)
    host_room_group = group("Room", "", who, room_name, host_server)
    host_rules_group = group("Match Rules", "", weapon_set, score_limit, time_limit, lives, allow_mods, friendly_fire, coop_enemies)

    def catch_up():
        try:
            tools.request_catchup(win.game_dir)
        except (tools.LauncherError, OSError) as error:
            show(str(error))

    catchup = button("Teleport to Player", catch_up)
    catchup_group = group(
        "", "",
        action("Catch Up", "Go to where another player is, such as past a door that closed behind you. Or press F10 in the game.", catchup),
    )
    note = Gtk.Label(xalign=0, wrap=True, css_classes=["dim-label"])
    last_group = group("", "", Adw.PreferencesRow(activatable=False, selectable=False, child=note))
    note.set_margin_top(10)
    note.set_margin_bottom(10)
    note.set_margin_start(12)
    note.set_margin_end(12)

    join_groups = (public_group, lan_group, direct_join_group)
    host_groups = (host_top_group, host_game_group, host_room_group, host_rules_group)

    def set_tab(tab: str):
        is_host = tab == "host"
        btn_tab_join.set_active(not is_host)
        btn_tab_host.set_active(is_host)
        if is_host:
            btn_tab_host.add_css_class("suggested-action")
            btn_tab_join.remove_css_class("suggested-action")
        else:
            btn_tab_join.add_css_class("suggested-action")
            btn_tab_host.remove_css_class("suggested-action")
        for g in join_groups:
            g.set_visible(not is_host)
        for g in host_groups:
            g.set_visible(is_host)

    btn_tab_join.connect("toggled", lambda b: set_tab("join") if b.get_active() else None)
    btn_tab_host.connect("toggled", lambda b: set_tab("host") if b.get_active() else None)
    win.set_multiplayer_tab = set_tab
    set_tab("join")

    page.add(
        group("", "Up to 8 players across Windows, macOS and Linux. After Start Hosting, wait at the main menu until another player joins."),
        switch_group,
        name_group,
        *join_groups,
        *host_groups,
        catchup_group,
        last_group,
    )

    def show(text: str) -> None:
        note.set_label(text)
        last_group.set_visible(bool(text))

    win.multiplayer_note = show

    def refresh():
        host.set_sensitive(win.can_play)
        join.set_sensitive(win.can_play)
        catchup.set_sensitive(win.playing)
        last = win.last_multiplayer_start()
        note.set_label(last or "")
        last_group.set_visible(bool(last))

    page.rows.on_refresh(refresh)


BUILDERS = {"display": _display, "graphics": _graphics, "sound": _sound, "mouse-keyboard": _mouse_keyboard, "controller": _controller,
            "game": _game, "accessibility": _accessibility, "cheats": _cheats, "mods": _mods,
            "multiplayer": _multiplayer}
