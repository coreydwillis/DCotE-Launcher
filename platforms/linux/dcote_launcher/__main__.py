"""Starts the launcher: python -m dcote_launcher [--play] [--theme light|dark] [--demo <game folder>] [--snapshot <folder>] [--language <code>]"""
import argparse
import sys
from pathlib import Path


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(prog="dcote-launcher", description="Dark Corners of the Earth Launcher")
    parser.add_argument("--play", action="store_true", help="start the game right away, and close the launcher after it")
    parser.add_argument("--theme", choices=("light", "dark"), help="use light or dark style, whatever the system uses")
    parser.add_argument("--demo", metavar="FOLDER", help="screenshots: use this copy of the game and show it under a neutral path")
    parser.add_argument("--snapshot", metavar="FOLDER", help="save a picture of every page as linux-<page>-<light|dark>.png, then quit")
    parser.add_argument("--language", metavar="CODE", help="with --demo: the language of the texts")
    options = parser.parse_args(argv)
    if options.snapshot and not options.demo:
        parser.error("--snapshot needs --demo")

    import gi
    gi.require_version("Gtk", "4.0")
    gi.require_version("Adw", "1")
    from gi.repository import Adw, Gdk, Gio, Gtk

    from .core import config, data, i18n
    from .ui.window import LauncherWindow

    class App(Adw.Application):
        def __init__(self):
            super().__init__(application_id=data.product()["appId"], flags=Gio.ApplicationFlags.NON_UNIQUE if options.demo else Gio.ApplicationFlags.DEFAULT_FLAGS)
            self.connect("activate", self.on_activate)

        def on_activate(self, _app):
            if self.get_active_window():      # started again: the window that is open
                self.get_active_window().present()
                return
            i18n.choose(options.language if options.demo else config.load().get("language"))
            css = Gtk.CssProvider()
            css.load_from_path(str(Path(__file__).parent / "ui" / "style.css"))
            Gtk.StyleContext.add_provider_for_display(Gdk.Display.get_default(), css, Gtk.STYLE_PROVIDER_PRIORITY_APPLICATION)
            if options.theme:
                scheme = Adw.ColorScheme.FORCE_DARK if options.theme == "dark" else Adw.ColorScheme.FORCE_LIGHT
                Adw.StyleManager.get_default().set_color_scheme(scheme)
            window = LauncherWindow(self, options)
            window.present()
            if not options.demo:
                from .core import selfupdate
                selfupdate.confirm_started(selfupdate.launcher_folder())    # after an update: it started
            play = Gio.SimpleAction.new("play", None)
            play.connect("activate", lambda *_: window.play())
            self.add_action(play)

    app = App()
    if options.play and not options.demo:
        app.register(None)
        if app.get_is_remote():               # the launcher is open: its window starts the game
            app.activate()
            app.activate_action("play", None)
            app.get_dbus_connection().flush_sync(None)
            return 0
    return app.run([sys.argv[0]])


if __name__ == "__main__":
    sys.exit(main())
