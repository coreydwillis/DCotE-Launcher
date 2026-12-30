"""Waits for a key, a mouse button or the wheel. Esc cancels, and holding Backspace clears the binding."""
from typing import Callable, Optional

import gi

gi.require_version("Gtk", "4.0")
gi.require_version("Adw", "1")
from gi.repository import Adw, Gdk, GLib, Gtk  # noqa: E402

from ..core import options  # noqa: E402
from ..core.i18n import t  # noqa: E402

X11 = 8        # GDK's key codes are the Linux ones and 8, also on Wayland


def typed(code: int) -> Optional[str]:
    """The character of a key in the keyboard layout in use. The codes of these keys are the same in Linux and in the game."""
    found, keys, values = Gdk.Display.get_default().map_keycode(code + X11)
    if not found:
        return None
    for key, value in zip(keys, values):
        text = chr(Gdk.keyval_to_unicode(value)).strip() if key.level == 0 else ""
        if text and text.isprintable() and ord(text) < 0x250:      # not a Russian letter, for example: the next layout may have a Latin one
            return text.upper()
    return None


class KeyDialog(Adw.Dialog):
    def __init__(self, title: str, done: Callable[[options.Key], None]):
        super().__init__(title=title, content_width=360)
        self.done, self.finished, self.clearing = done, False, 0
        self.box = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=12, margin_top=24, margin_bottom=24, margin_start=24, margin_end=24)
        self.box.append(Gtk.Label(label=title, css_classes=["title-2"]))
        self.box.append(Gtk.Label(label=t("keys_press"), wrap=True, justify=Gtk.Justification.CENTER))
        self.box.append(Gtk.Label(label=t("mac_keys_esc"), wrap=True, justify=Gtk.Justification.CENTER, css_classes=["dim-label"]))
        cancel = Gtk.Button(label=t("btn_cancel"), halign=Gtk.Align.CENTER, css_classes=["pill"])
        cancel.connect("clicked", lambda *_: self.finish(None))
        self.box.append(cancel)
        self.set_child(self.box)
        self.connect("closed", lambda *_: self._stop())

        keys = Gtk.EventControllerKey(propagation_phase=Gtk.PropagationPhase.CAPTURE)
        keys.connect("key-pressed", self._pressed)
        keys.connect("key-released", self._released)
        self.add_controller(keys)
        click = Gtk.GestureClick(button=0, propagation_phase=Gtk.PropagationPhase.CAPTURE)
        click.connect("pressed", self._clicked)
        self.box.add_controller(click)
        wheel = Gtk.EventControllerScroll(flags=Gtk.EventControllerScrollFlags.VERTICAL)
        wheel.connect("scroll", self._scrolled)
        self.box.add_controller(wheel)

    def finish(self, key: Optional[options.Key]) -> None:
        if self.finished:
            return
        self._stop()
        self.force_close()
        if key is not None:
            self.done(key)

    def _stop(self) -> None:
        self.finished = True
        if self.clearing:
            GLib.source_remove(self.clearing)
            self.clearing = 0

    def _clear(self) -> bool:
        self.clearing = 0
        self.finish(options.NO_KEY)
        return False

    def _pressed(self, _controller, _value, code, _state) -> bool:
        key = options.key_of(code - X11)
        if key == (True, 0x01):
            self.finish(None)
        elif key == (True, 0x0E):             # a press is the key, and holding it clears
            if not self.clearing:
                self.clearing = GLib.timeout_add(1000, self._clear)
        elif key:
            self.finish(key)
        return True

    def _released(self, _controller, _value, code, _state) -> None:
        if options.key_of(code - X11) == (True, 0x0E) and self.clearing:
            self.finish((True, 0x0E))

    def _clicked(self, gesture, _count, x, y) -> None:
        under = self.box.pick(x, y, Gtk.PickFlags.DEFAULT)
        if under and (isinstance(under, Gtk.Button) or under.get_ancestor(Gtk.Button)):
            return                            # Cancel
        key = {1: options.MOUSE_LEFT, 2: options.MOUSE_MIDDLE, 3: options.MOUSE_RIGHT, 8: options.MOUSE_SIDE}.get(gesture.get_current_button())
        if key:
            self.finish(key)

    def _scrolled(self, _controller, _dx, dy) -> bool:
        if dy:
            self.finish(options.WHEEL_DOWN if dy > 0 else options.WHEEL_UP)
        return True
