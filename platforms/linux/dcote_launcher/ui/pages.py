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
from .widgets import Rows, action, button, esc, group  # noqa: E402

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
    from ..controller import is_playstation_name
    from .controller_diagram import ControllerDiagramWidget
    win, rows = page.win, page.rows

    def used():
        return win.settings["controller"] == 1

    enable = rows.switch("controller", "pad_enable")
    diagram = ControllerDiagramWidget(False)
    last_names = [None]

    def status(*_):
        names = [] if win.demo else controllers()
        enable.set_subtitle(", ".join(names) or t("pad_off"))
        if names != last_names[0]:
            last_names[0] = list(names)
            diagram.set_playstation(any(is_playstation_name(n) for n in names))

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
        rows.shown_when(rows.enabled_when(rows.switch("controller_analog_lean", "pad_lean", "pad_lean_desc"), used), lambda: not win.simple)))
    page.add(group("", "", Adw.PreferencesRow(child=diagram, activatable=False)))
    # as pad_buttons in DCoTE Recomp's pad.c
    layout = [("pad_lstick", "pad_move"), ("pad_rstick", "pad_lookaround"), ("pad_r3", "act_sneak"), ("LT / L2", "act_aim"),
              ("RT / R2", "act_fire"), ("LB / L1", "act_heal"), ("RB / R1", "pad_nextweapon"), ("pad_a", "act_action"), ("pad_b", "act_crouch"),
              ("pad_x", "act_reload"), ("pad_y", "act_jump"), ("pad_dup", "act_skip"), ("pad_ddown", "act_weapon"), ("pad_dleft", "act_leanl"),
              ("pad_dright", "act_leanr"), ("pad_view", "act_inv"), ("Menu / Options", "pad_menu")]
    page.add(group(t("pad_layout"), t("pad_layout_hint") + " " + t("pad_menus"),
                   *[action(t(key), "", Gtk.Label(label=t(what), css_classes=["dim-label"])) for key, what in layout]))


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
    (docs/multiplayer.md). The same page, with the same fields, is in the Windows and macOS launchers."""
    win = page.win
    prefs = win.multiplayer_prefs()
    mine = tools.local_addresses()
    name = Adw.EntryRow(title="Player Name")
    name.set_text(prefs.get("name") or "Player")   # not the user's account name: a listed room shows it to everyone
    address = Adw.EntryRow(title="Host Address or Room Code")
    address.set_text(prefs.get("address", ""))
    mode_ids = [m[0] for m in tools.MULTIPLAYER_MODES]
    mode = Adw.ComboRow(title="Mode",
                        subtitle="When you host: Co-op, Deathmatch, Team Deathmatch, Last Stand (Horde), Escape from Innsmouth and other arcade modes.",
                        model=Gtk.StringList.new([m[1] for m in tools.MULTIPLAYER_MODES]))
    mode.set_selected(mode_ids.index(prefs["mode"]) if prefs.get("mode") in mode_ids else 0)
    map_ids = [m[0] for m in tools.MULTIPLAYER_MAPS]
    mp_map = Adw.ComboRow(title="Map",
                          subtitle="When you host: the level everyone starts in. Players who join load the host's map.",
                          model=Gtk.StringList.new([m[1] for m in tools.MULTIPLAYER_MAPS]))
    mp_map.set_selected(map_ids.index(prefs["level"]) if prefs.get("level") in map_ids else 0)
    difficulty = Adw.ComboRow(title="Difficulty", subtitle="When you host: everyone plays at this difficulty. Players who join get the host's.",
                              model=Gtk.StringList.new(["Easy", "Normal", "Hard", "Mythos"]))
    saved = prefs.get("difficulty", "2")
    difficulty.set_selected(int(saved) - 1 if saved in ("1", "2", "3", "4") else 1)
    allow_mods = Adw.SwitchRow(title="Allow Mods",
                               subtitle="When you host: off turns off everyone's mod packs while in multiplayer. On lets players keep their own mods.")
    allow_mods.set_active(prefs.get("allow_mods") == "1")
    friendly_fire = Adw.SwitchRow(title="Friendly Fire",
                                  subtitle="When you host: players' shots hurt each other. Off: shooting another player does nothing in co-op and on the same team.")
    friendly_fire.set_active(prefs.get("friendly_fire") == "1")
    coop_enemies = Adw.SwitchRow(title="Twice the Enemies", subtitle="When you host: each enemy a level adds comes twice, in every player's game.")
    coop_enemies.set_active(prefs.get("coop_enemies") == "1")
    online = Adw.SwitchRow(title="Online Room (PsyNet)",
                           subtitle="When you host: players join with a room code through the PsyNet server, with no port forwarding. "
                                    "Off: they type your address, on your network or a VPN.")
    online.set_active(prefs.get("online", "1") == "1")
    listed = Adw.SwitchRow(title="List Publicly", subtitle="When you host online: your room and player name show in Public Games, and anyone can join. "
                                    "Off: only players with the room code.")
    listed.set_active(prefs.get("listed", "1") == "1")
    room_name = Adw.EntryRow(title="Room Name")
    room_name.set_text(prefs.get("room_name", ""))
    server = Adw.EntryRow(title="PsyNet Server")
    server.set_text(prefs.get("server") or tools.PSYNET_SERVER)

    def sync_online(*_args):
        listed.set_sensitive(online.get_active())
        room_name.set_sensitive(online.get_active())

    online.connect("notify::active", sync_online)
    sync_online()
    host = button("Host", lambda: win.start_multiplayer("host", name.get_text(), address.get_text(), difficulty.get_selected() + 1,
                                                        friendly_fire.get_active(), coop_enemies.get_active(),
                                                        mode_ids[mode.get_selected()], map_ids[mp_map.get_selected()],
                                                        allow_mods.get_active(), online.get_active(), listed.get_active(),
                                                        room_name.get_text(), server.get_text()),
                  style="suggested-action")
    join = button("Join", lambda: win.start_multiplayer("join", name.get_text(), address.get_text(), difficulty.get_selected() + 1,
                                                        friendly_fire.get_active(), coop_enemies.get_active(),
                                                        mode_ids[mode.get_selected()], map_ids[mp_map.get_selected()],
                                                        allow_mods.get_active(), online.get_active(), listed.get_active(),
                                                        room_name.get_text(), server.get_text()))
    # PsyNet's public list (#244): the DCotE rooms on the server, each with its own Join. It updates while the page shows:
    # every 5 seconds, or 15 while another window is in front, and never while the game runs
    public_note = Gtk.Label(xalign=0, wrap=True, css_classes=["dim-label"], label="Checking PsyNet server...")
    public_group = group("Public Games", "Rooms that hosts listed on the PsyNet server. Joining one needs no address. The list updates by itself.")
    public_rows = []
    lobby = {"asking": False, "asked": 0.0, "misses": 0, "shown": None, "server": "", "timer": 0}

    def show_rooms(where, by_button, rooms, problem) -> bool:
        lobby["asking"] = False
        lobby["misses"] = lobby["misses"] + 1 if problem else 0
        if problem and not by_button and lobby["misses"] < 2 and public_rows and where == lobby["server"]:
            return False                      # one lost answer doesn't empty the list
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
            return False                      # leave the rows, and the focus in them, alone
        lobby["shown"] = (where, rooms, win.can_play)
        for row in public_rows:
            public_group.remove(row)
        public_rows.clear()
        for room in rooms:
            join_room = button("Join", lambda r=room: win.start_multiplayer(
                "join", name.get_text(), tools.invite(r.code, where),
                difficulty.get_selected() + 1, friendly_fire.get_active(), coop_enemies.get_active(),
                mode_ids[mode.get_selected()], map_ids[mp_map.get_selected()], allow_mods.get_active(),
                online.get_active(), listed.get_active(), room_name.get_text(), server.get_text()))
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
            except Exception as error:        # an error must not end the updates
                rooms, problem = [], f"Can't list public games: {error}"
            GLib.idle_add(show_rooms, where, by_button, rooms, problem)

        threading.Thread(target=ask, daemon=True).start()

    def update_rooms() -> bool:
        typing = server.get_state_flags() & Gtk.StateFlags.FOCUS_WITHIN
        wait = 5 if win.is_active() else 15
        if not (win.playing or typing) and (not lobby["asked"] or time.monotonic() - lobby["asked"] >= wait):
            refresh_rooms(False)
        return GLib.SOURCE_CONTINUE

    def page_shown(*_args):
        if not lobby["timer"]:
            update_rooms()
            lobby["timer"] = GLib.timeout_add(500, update_rooms)

    def page_hidden(*_args):
        if lobby["timer"]:
            GLib.source_remove(lobby["timer"])
            lobby["timer"] = 0

    public_group.connect("map", page_shown)
    public_group.connect("unmap", page_hidden)
    public_group.set_header_suffix(button("Refresh", refresh_rooms, icon="view-refresh-symbolic"))
    note_row = action("", "", public_note)
    public_group.add(note_row)

    def catch_up():
        try:
            tools.request_catchup(win.game_dir)
        except (tools.LauncherError, OSError) as error:
            show(str(error))

    catchup = button("Teleport to Player", catch_up)
    note = Gtk.Label(xalign=0, wrap=True, css_classes=["dim-label"])
    page.add(group("", "Up to 8 players across Windows, macOS and Linux. Host chooses the mode, map and whether mod packs are allowed."
                       " After Host, the game waits at its main menu until another player joins, then everyone starts together: don't choose anything in the menu."),
             group("", "", name),
             public_group,
             group("", "", address, mode, mp_map, difficulty, allow_mods, friendly_fire, coop_enemies),
             group("Online", "Host a room on the PsyNet server, the community server DCotE shares with Psychonauts, and friends join with its code "
                             "from anywhere, with no port forwarding. Join takes a room code, an invite (CODE@server) or an address.",
                   online, listed, room_name, server),
             group("", "", action("Play Together", (f"Your address: {', '.join(mine)}. " if mine else "")
                                  + f"Hosting by address uses UDP port {tools.MULTIPLAYER_PORT}: a firewall must let it in.", join, host),
                   action("Catch Up", "Go to where another player is, such as past a door that closed behind you. Or press F10 "
                                      "in the game. With more players, each use goes on to the next one.", catchup)))
    last_group = group("", "", note)
    page.add(last_group)

    def show(text: str) -> None:
        note.set_label(text)
        last_group.set_visible(bool(text))

    win.multiplayer_note = show

    def refresh():
        host.set_sensitive(win.can_play)
        join.set_sensitive(win.can_play)
        last = win.last_multiplayer_start()
        note.set_label(last or "")
        last_group.set_visible(bool(last))

    page.rows.on_refresh(refresh)


BUILDERS = {"display": _display, "graphics": _graphics, "sound": _sound, "mouse-keyboard": _mouse_keyboard, "controller": _controller,
            "game": _game, "accessibility": _accessibility, "cheats": _cheats, "mods": _mods,
            "multiplayer": _multiplayer}
