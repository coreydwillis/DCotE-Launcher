"""The launcher's pages, laid out as on Windows. Settings show how they will look; changing them comes later."""
import gi

gi.require_version("Gtk", "4.0")
gi.require_version("Adw", "1")
from gi.repository import Adw, Gtk  # noqa: E402

from ..core import data, modpacks  # noqa: E402
from ..core.i18n import t  # noqa: E402
from .widgets import PLATFORM, action, button, combo, switch  # noqa: E402


def _page(*groups: Adw.PreferencesGroup) -> Adw.PreferencesPage:
    page = Adw.PreferencesPage()
    for g in groups:
        page.add(g)
    return page


def _preview_group(*rows) -> Adw.PreferencesGroup:
    """The first group of a settings page says that the settings can't be changed yet."""
    g = Adw.PreferencesGroup(description=t("page_note_preview"))
    for r in rows:
        g.add(r)
    return g


def graphics(win) -> Adw.PreferencesPage:
    return _page(_preview_group(
        combo(t("gfx_res"), [t("gfx_res_auto_plain")], icon="view-fullscreen-symbolic"),
        switch(t("gfx_res_custom_row"), False, t("gfx_res_custom_off"), icon="document-edit-symbolic"),
        combo(t("gfx_mode"), [t("gfx_mode_fs"), t("gfx_mode_bl"), t("gfx_mode_win")], icon="video-display-symbolic"),
        combo(t("gfx_aa"), [t("gfx_off"), "2x MSAA", "4x MSAA", "8x MSAA"], 3, icon="applications-graphics-symbolic"),
        combo(t("gfx_af"), [t("gfx_af_off")] + [t("gfx_af_x", n) for n in (2, 4, 8, 16)], 4, icon="image-x-generic-symbolic"),
        switch(t("gfx_vsync"), True, icon="view-refresh-symbolic"),
        switch(t("gfx_stretch"), True, icon="image-x-generic-symbolic"),
        switch(t("gfx_grain"), True, icon="camera-video-symbolic"),
    ))


def sound(win) -> Adw.PreferencesPage:
    g = _preview_group(switch(t("au_subtitles"), True, icon="media-view-subtitles-symbolic"))
    return _page(g, Adw.PreferencesGroup(description=t("au_note")))


def mouse_keyboard(win) -> Adw.PreferencesPage:
    sens = Adw.SpinRow.new_with_range(0.1, 20.0, 0.1)
    sens.set_title(t("mo_sens"))
    sens.set_digits(1)
    sens.set_value(2.0)
    sens.set_sensitive(False)
    first = _preview_group(
        switch(t("mo_modern"), True, t("mo_modern_desc"), icon="input-mouse-symbolic"),
        sens,
        switch(t("mo_invert"), False),
    )
    keys = Adw.PreferencesGroup(title=t("keys_title"))
    keys.add(action(t("keys_title"), "", "input-keyboard-symbolic",
                    button(t("keys_original"), sensitive=False), button(t("keys_modern"), sensitive=False)))
    return _page(first, keys)


def controller(win) -> Adw.PreferencesPage:
    look = Gtk.Scale.new_with_range(Gtk.Orientation.HORIZONTAL, 60, 360, 10)
    look.set_value(180)
    look.set_size_request(200, -1)
    look.set_sensitive(False)
    look_row = action(t("pad_look"), "", "", look)
    look_row.set_sensitive(False)
    return _page(_preview_group(
        switch(t("pad_enable"), True, icon="input-gaming-symbolic"),
        look_row,
        switch(t("pad_invert"), False),
    ))


def game(win) -> Adw.PreferencesPage:
    saves = action(t("ga_saves"), "", "folder-documents-symbolic", button(t("ga_saves_open"), sensitive=False))
    saves.set_sensitive(False)
    return _page(_preview_group(
        combo(t("ga_lang"), ["English", "Deutsch"], icon="preferences-desktop-locale-symbolic"),
        combo(t("ga_intro"), [t("ga_intro_none"), t("ga_intro_rec"), t("ga_intro_all"), t("ga_intro_custom")], 1,
              t("ga_intro_desc_recommended"), icon="media-skip-forward-symbolic"),
        switch(t("ga_savetime"), True, t("ga_savetime_note"), icon="document-save-symbolic"),
        switch(t("ga_laa"), win.game_check.large_address_aware, t("ga_laa_desc"), icon="drive-harddisk-solidstate-symbolic"),
        saves,
    ))


def mods(win) -> Adw.PreferencesPage:
    group = Adw.PreferencesGroup(description=t("mods_note_preview"))
    packs = modpacks.list_packs(win.game_dir)
    if not packs:
        group.add(action(t("mods_none_preview")))
    for p in packs:
        row = Adw.ExpanderRow(title=p.name + ("  " + p.version if p.version else ""), subtitle=p.summary())
        check = Gtk.CheckButton(active=p.enabled, sensitive=False, valign=Gtk.Align.CENTER)
        row.add_prefix(check)
        details = Gtk.Label(label=p.details(), xalign=0, wrap=True, selectable=True)
        for side in ("top", "bottom", "start", "end"):
            getattr(details, "set_margin_" + side)(12)
        row.add_row(details)
        group.add(row)
    studio = Adw.PreferencesGroup()
    studio.add(action(t("mods_studio"), t("mods_studio_desc"), "applications-engineering-symbolic",
                      button(t("mods_studio_get"), lambda: win.open_uri(data.product()["modStudio"]), "external-link-symbolic")))
    return _page(group, studio)


def about(win) -> Adw.PreferencesPage:
    product = data.product()
    first = Adw.PreferencesGroup()
    first.add(action(product["name"], t("info_version", product["version"]), "help-about-symbolic",
                     button(t("info_site"), lambda: win.open_uri(product["repo"]), "external-link-symbolic")))
    first.add(action(t("info_platform"), t("preview_body", PLATFORM), "computer-symbolic",
                     button(t("preview_roadmap"), lambda: win.open_uri(product["roadmap"]))))

    check = win.game_check
    if win.game_dir:
        state = t("info_tested") if check.tested else t("info_untested") if check.ok else " | ".join(check.problems)
        laa = "  ·  Large Address Aware" if check.large_address_aware else ""
        desc = win.display(win.game_dir) + "\n" + check.version + laa + "\n" + state
    else:
        desc = t("game_none")
    first.add(action(t("info_gamecard"), desc, "applications-games-symbolic",
                     button(t("game_open"), win.open_game_folder, "folder-open-symbolic", sensitive=bool(win.game_dir)),
                     button(t("setup_change"), win.change_game)))

    credits = Adw.PreferencesGroup(title=t("info_credits"), description=t("info_components"))
    for label, url in ((t("info_link_original"), product["original"]), (t("info_studio"), product["modStudio"]),
                       ("Widescreen Fixes Pack", "https://github.com/ThirteenAG/WidescreenFixesPack"),
                       (t("info_link_license"), product["license"])):
        row = Adw.ActionRow(title=label, activatable=True)
        row.add_suffix(Gtk.Image.new_from_icon_name("external-link-symbolic"))
        row.connect("activated", lambda _r, u=url: win.open_uri(u))
        credits.add(row)
    return _page(first, credits)


BUILDERS = {
    "graphics": graphics, "sound": sound, "mouse-keyboard": mouse_keyboard, "controller": controller,
    "game": game, "mods": mods, "about": about,
}
