"""Rows for the settings. Each row shows its value again after every change, because the game's menus write the same file."""
from typing import Callable, List, Optional, Tuple

import gi

gi.require_version("Gtk", "4.0")
gi.require_version("Adw", "1")
from gi.repository import Adw, Gio, GLib, Gtk  # noqa: E402

from ..core import settings  # noqa: E402
from ..core.i18n import t  # noqa: E402

Values = List[Tuple[int, str]]


def esc(text: str) -> str:
    """Titles and descriptions in libadwaita are markup."""
    return GLib.markup_escape_text(text)


def group(title: str = "", description: str = "", *rows) -> Adw.PreferencesGroup:
    g = Adw.PreferencesGroup(title=esc(title), description=esc(description))
    for row in rows:
        g.add(row)
    return g


def describe(row: Adw.ActionRow, title: str, detail: str = "") -> Adw.ActionRow:
    row.set_use_markup(False)
    row.set_title(title)
    row.set_subtitle(detail)
    return row


def action(title: str, detail: str = "", *suffixes: Gtk.Widget) -> Adw.ActionRow:
    row = describe(Adw.ActionRow(), title, detail)
    for widget in suffixes:
        widget.set_valign(Gtk.Align.CENTER)
        row.add_suffix(widget)
    return row


def button(label: str, on_click: Optional[Callable[[], None]] = None, icon: str = "", style: str = "") -> Gtk.Button:
    b = Gtk.Button()
    if icon:
        b.set_child(Adw.ButtonContent(icon_name=icon, label=label))
    else:
        b.set_label(label)
    if style:
        b.add_css_class(style)
    if on_click:
        b.connect("clicked", lambda *_: on_click())
    return b


def open_uri(window: Gtk.Window, uri: str) -> None:
    Gtk.UriLauncher.new(uri).launch(window, None, None, None)


def open_folder(window: Gtk.Window, path) -> None:
    Gtk.FileLauncher.new(Gio.File.new_for_path(str(path))).launch(window, None, None, None)


def whole_value(row: Adw.ComboRow) -> None:
    """Shows all of the row's value. libadwaita cuts it off before it wraps the text on the left."""
    factory = Gtk.SignalListItemFactory()
    factory.connect("setup", lambda _f, item: item.set_child(Gtk.Label(xalign=1)))
    factory.connect("bind", lambda _f, item: item.get_child().set_label(item.get_item().get_string()))
    row.set_list_factory(row.get_factory())   # the list keeps its check mark
    row.set_factory(factory)


class Rows:
    """The rows of one page. refresh() puts the current values in them."""

    def __init__(self, win):
        self.win = win
        self.refreshers: List[Callable[[], None]] = []
        self.keys: List[str] = []             # the settings on the page, for Restore Defaults
        self.busy = False

    def on_refresh(self, what: Callable[[], None]) -> None:
        self.refreshers.append(what)

    def refresh(self) -> None:
        self.busy = True                      # what the rows report now isn't from the player
        try:
            for what in self.refreshers:
                what()
        finally:
            self.busy = False

    def value(self, key: str) -> int:
        return self.win.settings[key]

    def enabled_when(self, row: Gtk.Widget, test: Callable[[], bool]) -> Gtk.Widget:
        self.on_refresh(lambda: row.set_sensitive(test()))
        return row

    def shown_when(self, row: Gtk.Widget, test: Callable[[], bool]) -> Gtk.Widget:
        self.on_refresh(lambda: row.set_visible(test()))
        return row

    def choice_of(self, title: str, detail: str, values: Callable[[], Values], get: Callable[[], int], put: Callable[[int], None]) -> Adw.ComboRow:
        row = Adw.ComboRow()
        describe(row, title, detail)
        whole_value(row)
        shown: List[Values] = [[]]

        def refresh():
            items, current = list(values()), get()
            if all(v != current for v, _ in items):      # from the game's menu or the file, and not in the list
                items.append((current, t("opt_custom", current)))
            if items != shown[0]:
                shown[0] = items
                row.set_model(Gtk.StringList.new([name for _, name in items]))
            row.set_selected(next(i for i, (v, _) in enumerate(items) if v == current))

        def selected(*_):
            at = row.get_selected()
            if not self.busy and at < len(shown[0]) and shown[0][at][0] != get():
                put(shown[0][at][0])

        row.connect("notify::selected", selected)
        self.on_refresh(refresh)
        return row

    def choice(self, key: str, title: str, detail: str, values: Values) -> Adw.ComboRow:
        self.keys.append(key)
        return self.choice_of(t(title), t(detail) if detail else "", lambda: values, lambda: self.value(key), lambda v: self.win.change({key: v}))

    def switch_of(self, title: str, detail: str, get: Callable[[], bool], put: Callable[[bool], None]) -> Adw.SwitchRow:
        row = Adw.SwitchRow()
        describe(row, title, detail)
        self.on_refresh(lambda: row.set_active(get()))
        row.connect("notify::active", lambda *_: None if self.busy or row.get_active() == get() else put(row.get_active()))
        return row

    def switch(self, key: str, title: str, detail: str = "", on: int = 1) -> Adw.SwitchRow:
        """on: the value in the settings file that shows as switched on"""
        self.keys.append(key)
        return self.switch_of(t(title), t(detail) if detail else "", lambda: self.value(key) == on,
                              lambda active: self.win.change({key: on if active else 1 - on}))

    def slider(self, key: str, title: str, detail: str = "", step: int = 1, shown: Callable[[int], str] = lambda v: f"{v}%") -> Adw.ActionRow:
        self.keys.append(key)
        low, high, _ = settings.limits(key)
        scale = Gtk.Scale.new_with_range(Gtk.Orientation.HORIZONTAL, low, high, step)
        scale.set_size_request(180, -1)
        # the wheel moves the page, not the value under the pointer
        for controller in list(scale.observe_controllers()):
            if isinstance(controller, Gtk.EventControllerScroll):
                scale.remove_controller(controller)
        number = Gtk.Label(width_chars=7, xalign=1, css_classes=["numeric", "dim-label"])
        row = action(t(title), t(detail) if detail else "", scale, number)
        scale.update_property([Gtk.AccessibleProperty.LABEL], [t(title)])

        def refresh():
            scale.set_value(self.value(key))
            number.set_label(shown(self.value(key)))

        def moved(*_):
            value = min(max(round(scale.get_value() / step) * step, low), high)
            if not self.busy and value != self.value(key):
                self.win.change({key: value})

        scale.connect("value-changed", moved)
        self.on_refresh(refresh)
        return row
