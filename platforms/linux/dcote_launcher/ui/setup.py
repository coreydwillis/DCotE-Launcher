"""Finding the game: the first thing the launcher shows, and what About > Change game opens again."""
import threading
from pathlib import Path

import gi

gi.require_version("Gtk", "4.0")
gi.require_version("Adw", "1")
from gi.repository import Adw, GLib, Gtk  # noqa: E402

from ..core import data, game  # noqa: E402
from ..core.i18n import t  # noqa: E402
from .widgets import PLATFORM, action, button, hero  # noqa: E402


class SetupView(Adw.Bin):
    """A header bar over the search results. Adw.ToolbarView is final, so the view holds one instead of being one."""

    def __init__(self, win):
        super().__init__()
        self.win = win
        view = Adw.ToolbarView()
        self.set_child(view)
        self.rows = []
        header = Adw.HeaderBar()
        header.set_title_widget(Adw.WindowTitle(title=t("app_title"), subtitle=t("preview_badge", PLATFORM)))
        view.add_top_bar(header)

        self.search_button = button(t("setup_search"), self.start_search, "view-refresh-symbolic")
        tools = Gtk.Box(spacing=6)
        tools.append(self.search_button)
        tools.append(button(t("setup_browse"), self.browse, "folder-open-symbolic"))

        self.results = Adw.PreferencesGroup(title=t("setup_title"), description=t("setup_desc_linux"))
        self.results.set_header_suffix(tools)
        note = Adw.PreferencesGroup(description=t("setup_later"))

        page = Adw.PreferencesPage(vexpand=True)
        page.add(self.results)
        page.add(note)
        body = Gtk.Box(orientation=Gtk.Orientation.VERTICAL)
        body.append(hero(t("su_hero_plain", data.product()["version"])))
        body.append(page)
        view.set_content(body)

    # ---- results ----------------------------------------------------------------------------------------------

    def _clear(self):
        for row in self.rows:
            self.results.remove(row)
        self.rows = []

    def _add(self, row):
        self.results.add(row)
        self.rows.append(row)

    def start_search(self):
        self._clear()
        spinner = Gtk.Spinner(spinning=True)
        self._add(action(t("setup_searching"), "", "", spinner))
        self.search_button.set_sensitive(False)

        def work():
            found = game.search("linux")
            GLib.idle_add(self.show_results, found)

        threading.Thread(target=work, daemon=True).start()

    def show_results(self, found):
        self._clear()
        self.search_button.set_sensitive(True)
        if not found:
            self._add(action(t("setup_none"), "", "dialog-information-symbolic"))
        for g in found:
            self._add(self._row(g))
        return False

    def _row(self, g: game.FoundGame) -> Adw.ActionRow:
        c = g.check
        if c.ok:
            state = c.version + "  ·  " + (t("su_ok_tested") if c.tested else t("su_ok_untested"))
        else:
            state = t("setup_bad") + " " + " | ".join(c.problems)
        where = t("runner_manual") if g.runner == "manual" else t("setup_found_in", t("runner_" + g.runner))
        icon = "emblem-ok-symbolic" if c.ok else "dialog-warning-symbolic"
        use = button(t("setup_use"), lambda: self.win.use_game(g.folder), suggested=c.ok, sensitive=c.ok)
        use.set_tooltip_text(None)
        return action(self.win.display(g.folder), where + "\n" + state, icon, use)

    # ---- choose a folder --------------------------------------------------------------------------------------

    def browse(self):
        dialog = Gtk.FileDialog(title=t("setup_browse_title"), modal=True)

        def done(d, result):
            try:
                folder = d.select_folder_finish(result)
            except GLib.Error:
                return                                   # cancelled
            if folder is None or folder.get_path() is None:
                return
            path = Path(folder.get_path())
            self._clear()
            self._add(self._row(game.FoundGame(path, "manual", game.check(path))))

        dialog.select_folder(self.win, None, done)
