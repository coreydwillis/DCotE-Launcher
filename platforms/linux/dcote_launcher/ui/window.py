"""The launcher's window: the first start, then the pages. It holds what they show, and does what they ask for."""
import os
import shutil
import tempfile
import threading
import time
from pathlib import Path

import gi

gi.require_version("Gtk", "4.0")
gi.require_version("Adw", "1")
gi.require_version("Graphene", "1.0")
from gi.repository import Adw, Gdk, Gio, GLib, Graphene, Gtk, Pango  # noqa: E402

from .. import controller  # noqa: E402
from ..core import config, data, dub, game, i18n, modpacks, options as game_options, selfupdate, settings, tools  # noqa: E402
from ..core.i18n import t  # noqa: E402
from .pages import PAGES, Page, game_folder_row  # noqa: E402
from .widgets import Rows, action, button, esc, group, open_folder, open_uri  # noqa: E402

DEMO_DISPLAY = "~/Games/Call of Cthulhu - DCotE"
CREDITS = [("Corey Willis", "https://github.com/coreydwillis"),
           ("Alyx-ML", "https://github.com/Alyx-ML/Call-of-Cthulhu-Dark-Corners-of-the-Earth-MacOS-Metal"),
           ("NightSightProductions", "https://github.com/Alyx-ML/Call-of-Cthulhu-Dark-Corners-of-the-Earth-MacOS-Metal/tree/main/Recomp-Framework"),
           ("cerwym", "https://github.com/cerwym/CoCFix"), ("sucklead", "https://github.com/sucklead/DCoTETools"),
           ("DXVK", "https://github.com/doitsujin/dxvk")]


class LauncherWindow(Adw.ApplicationWindow):
    def __init__(self, app, args):
        super().__init__(application=app, title=t("app_title"))
        self.set_default_size(980, 720)
        self.set_size_request(360, 480)
        self.demo = Path(args.demo).resolve() if args.demo else None
        self.cfg = {"language": args.language} if self.demo else config.load()
        self.data = Path(tempfile.mkdtemp(prefix="dcote-launcher-demo-")) if self.demo else tools.data_folder()
        self.settings_file = self.data / "Enhancements.cfg"
        self.saves = self.data / "Bethesda/Call of Cthulhu"
        self.options_file = self.saves / "Options/Configuration.Data"
        if self.demo:
            settings.replace_file(self.options_file, game_options.sample())
            self.connect("close-request", lambda *_: shutil.rmtree(self.data, ignore_errors=True))

        self.settings = settings.Settings()
        self.options = None                   # the game's own options, once the game has saved them
        self.packs, self.found = [], []
        self.changing_mods = self.searching = self.playing = False
        self.play_only = False                # --play: the window goes away with the game
        self.work = None                      # what takes a while now
        self.game_dir, self.game_check = None, game.GameCheck()
        folder = self.demo or (Path(self.cfg["game"]) if self.cfg.get("game") else None)
        if folder:
            self._load_game(folder)
        self._read()
        self._online_players = None
        self._online_checking = False
        self._online_checked = 0.0
        self._online_timer = None
        self._add_actions(app)
        self.build()

        self.controller = controller.ControllerMonitor()
        self._ctrl_last_name = ""
        self._ctrl_timer = None
        self.connect("close-request", self._close_controller)
        self.connect("notify::focus-widget", lambda *_: self._update_controller_banner())

        # the game's menus write the same files
        self.connect("notify::is-active", self._on_window_active)
        if args.snapshot:
            shots = self._snapshots(args.snapshot)
            GLib.timeout_add(1200, lambda: next(shots, False))
        else:
            self._ctrl_timer = GLib.timeout_add(33, self._poll_controller)
            self._online_timer = GLib.timeout_add_seconds(5, self._tick_online_players)
            GLib.idle_add(lambda: self._refresh_online_players() or False)
            if not self.ready:
                self.search()
            self.play_only = args.play and self.can_play
            if self.play_only:
                GLib.idle_add(lambda: self.play() or False)
            else:
                failed = None if self.demo else selfupdate.take_failed_update()
                if failed:
                    have = data.product()["version"]
                    GLib.idle_add(lambda: self.report(t("mac_upd_failed"), t("mac_upd_rolled_back", failed, have)) or False)
                else:
                    self.check_updates(asked=False)

    def _on_window_active(self, *_args) -> None:
        if self.is_active():
            self.reload()
            if not self.demo:
                self._refresh_online_players()

    def _close_controller(self, *_args) -> bool:
        if self._ctrl_timer is not None:
            GLib.source_remove(self._ctrl_timer)
            self._ctrl_timer = None
        if self._online_timer is not None:
            GLib.source_remove(self._online_timer)
            self._online_timer = None
        self.controller.close()
        return False

    def _tick_online_players(self) -> bool:
        if not self.demo and self.is_active() and not self.playing and hasattr(self, "root") and self.root.get_visible_child_name() == "home":
            wait = 10 if self._online_players == 0 else 30
            if time.monotonic() - self._online_checked >= wait:
                self._refresh_online_players()
        return True

    def _refresh_online_players(self) -> None:
        if self.demo or self._online_checking or self.playing:
            return
        if not hasattr(self, "root") or self.root.get_visible_child_name() != "home":
            return
        if self._online_checked and time.monotonic() - self._online_checked < 5:
            return
        self._online_checking = True
        self._online_checked = time.monotonic()
        server = self.multiplayer_prefs().get("server") or tools.PSYNET_SERVER

        def work():
            try:
                count = tools.online_player_count(server)
            except Exception:
                count = None
            GLib.idle_add(self._show_online_players, count)

        threading.Thread(target=work, daemon=True).start()

    def _show_online_players(self, count) -> bool:
        self._online_checking = False
        self._online_players = count
        if hasattr(self, "home_join_badge"):
            self.home_join_badge.set_text(t("home_join_badge") if count is None else tools.online_players_label(count))
        return False

    def _update_controller_banner(self) -> None:
        if not hasattr(self, "_ctrl_banner") or not hasattr(self, "_ctrl_label") or not hasattr(self, "controller"):
            return
        if not self.controller.connected:
            self._ctrl_banner.set_visible(False)
            return
        ps = self.controller.is_playstation
        tabs = "L1/R1" if ps else "LB/RB"
        sel = "Cross" if ps else "A"
        play = "Options" if ps else "Start"
        focus = self.get_focus()
        focused_name = ""
        row = focus
        while row is not None and not isinstance(row, Adw.PreferencesRow):
            row = row.get_parent()
        if row is not None and hasattr(row, "get_title"):
            focused_name = (row.get_title() or "").strip()
        selected_part = f"  ·  Selected: {focused_name}" if focused_name else ""
        self._ctrl_label.set_text(
            f"{self.controller.device_name}{selected_part}  ({tabs} tabs, ↑/↓ move, ←/→ adjust, {sel} select, {play} play)"
        )
        self._ctrl_banner.set_visible(True)

    def _adjust_focused_control(self, delta: int) -> bool:
        focus = self.get_focus()
        if focus is None:
            return False
        if isinstance(focus, Gtk.Scale):
            adj = focus.get_adjustment()
            step = max(adj.get_step_increment() or 1.0, (adj.get_upper() - adj.get_lower()) / 20.0)
            adj.set_value(max(adj.get_lower(), min(adj.get_upper(), adj.get_value() + delta * step)))
            return True
        if isinstance(focus, Gtk.Switch):
            focus.set_active(delta > 0)
            return True
        row = focus
        while row is not None and not isinstance(row, Adw.PreferencesRow):
            row = row.get_parent()
        if isinstance(row, Adw.ComboRow):
            model = row.get_model()
            if model is not None:
                n = model.get_n_items()
                if n > 0:
                    cur = row.get_selected()
                    row.set_selected(max(0, min(n - 1, cur + delta)))
                    return True
        if isinstance(row, Adw.SwitchRow):
            row.set_active(delta > 0)
            return True
        return False

    def _poll_controller(self) -> bool:
        pressed = self.controller.poll()
        name = self.controller.device_name if self.controller.connected else ""
        if name != self._ctrl_last_name:
            prev = self._ctrl_last_name
            self._ctrl_last_name = name
            self._update_controller_banner()
            if hasattr(self, "toast_overlay"):
                if name:
                    self.toast_overlay.add_toast(Adw.Toast(title=f"Controller detected: {name}"))
                elif prev:
                    self.toast_overlay.add_toast(Adw.Toast(title=f"Controller disconnected: {prev}"))
        if not self.controller.connected or not self.is_active() or self.playing:
            return True
        if not pressed:
            return True
        on_home = hasattr(self, "root") and self.root.get_visible_child_name() == "home"
        names = [p[0] for p in PAGES if not (self.simple and p[3])]
        if not names:
            return True
        cur_name = self.stack.get_visible_child_name() if hasattr(self, "stack") else names[0]
        cur_idx = names.index(cur_name) if cur_name in names else 0
        page_widget = None if on_home else (self.stack.get_visible_child() if hasattr(self, "stack") else None)
        for btn in pressed:
            if btn == "LB" and not on_home:
                self.show_page(names[(cur_idx - 1) % len(names)])
                page_widget = self.stack.get_visible_child()
                if page_widget is not None:
                    page_widget.child_focus(Gtk.DirectionType.TAB_FORWARD)
            elif btn == "RB" and not on_home:
                self.show_page(names[(cur_idx + 1) % len(names)])
                page_widget = self.stack.get_visible_child()
                if page_widget is not None:
                    page_widget.child_focus(Gtk.DirectionType.TAB_FORWARD)
            elif btn == "Start" and self.can_play:
                self.play()
            elif btn in ("Left", "Right") and not on_home:
                self._adjust_focused_control(1 if btn == "Right" else -1)
            elif btn == "Down":
                if page_widget is not None:
                    page_widget.child_focus(Gtk.DirectionType.TAB_FORWARD)
                else:
                    self.child_focus(Gtk.DirectionType.TAB_FORWARD)
            elif btn == "Up":
                if page_widget is not None:
                    page_widget.child_focus(Gtk.DirectionType.TAB_BACKWARD)
                else:
                    self.child_focus(Gtk.DirectionType.TAB_BACKWARD)
            elif btn == "A":
                focus = self.get_focus()
                if focus is not None:
                    focus.activate()
            elif btn == "B" and not on_home:
                self.show_home()
        self._update_controller_banner()
        return True

    # ---- the window ----

    @property
    def simple(self) -> bool:
        """Shows only what is needed to play. Hidden settings keep their values and still apply."""
        return bool(self.cfg.get("simple"))

    @property
    def ready(self) -> bool:
        return self.game_dir is not None and self.usable(self.game_check)

    def build(self, page: str = "display", show_home: bool = True) -> None:
        """Everything in the window, again after the language changed."""
        self.set_title(t("app_title"))
        self.root = Gtk.Stack(transition_type=Gtk.StackTransitionType.CROSSFADE, vexpand=True)
        self.root.add_named(self._build_welcome(), "welcome")
        self.root.add_named(self._build_home(), "home")
        self.root.add_named(self._build_main(), "main")
        self._ctrl_banner = Gtk.Box(
            orientation=Gtk.Orientation.HORIZONTAL,
            spacing=8,
            margin_start=14,
            margin_end=14,
            margin_top=6,
            margin_bottom=6,
            visible=False,
        )
        self._ctrl_banner.append(Gtk.Image.new_from_icon_name("input-gaming-symbolic"))
        self._ctrl_label = Gtk.Label(label="", xalign=0, hexpand=True, ellipsize=Pango.EllipsizeMode.END)
        self._ctrl_banner.append(self._ctrl_label)
        shell = Gtk.Box(orientation=Gtk.Orientation.VERTICAL)
        shell.append(self.root)
        shell.append(self._ctrl_banner)
        self.toast_overlay = Adw.ToastOverlay()
        self.toast_overlay.set_child(shell)
        self.set_content(self.toast_overlay)
        self.refresh()
        self.show_page(page)
        if not self.ready:
            self.root.set_visible_child_name("welcome")
        else:
            self.root.set_visible_child_name("home" if show_home else "main")
        self._update_controller_banner()

    def _menu(self) -> Gtk.MenuButton:
        menu = Gio.Menu()
        for entries in (((t("linux_settings"), "settings"), (t("mac_choose"), "choose")),
                        ((t("mac_check_updates"), "updates"), (t("mac_guide"), "guide"), (t("mac_report"), "report")),
                        ((t("mac_about"), "about"),)):
            section = Gio.Menu()
            for label, name in entries:
                section.append(label, "win." + name)
            menu.append_section(None, section)
        return Gtk.MenuButton(icon_name="open-menu-symbolic", menu_model=menu, tooltip_text=t("linux_settings"))

    def _build_home(self) -> Gtk.Widget:
        body = Gtk.Box(
            orientation=Gtk.Orientation.VERTICAL,
            spacing=14,
            margin_top=24,
            margin_bottom=24,
            margin_start=24,
            margin_end=24,
        )
        banner = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=4, margin_bottom=6)
        banner.append(Gtk.Label(label="CALL OF CTHULHU", xalign=0, css_classes=["caption-heading", "dim-label"]))
        banner.append(Gtk.Label(label="Dark Corners of the Earth", xalign=0, css_classes=["title-1"]))
        banner.append(Gtk.Label(
            label=t("home_version", data.product()["version"]),
            xalign=0,
            css_classes=["dim-label"],
        ))
        body.append(banner)

        self.home_play_button = Gtk.Button(css_classes=["suggested-action", "home-launch"])
        self.home_play_button.set_size_request(-1, 60)
        play_inner = Gtk.Box(spacing=12, halign=Gtk.Align.CENTER, valign=Gtk.Align.CENTER, margin_top=8, margin_bottom=8)
        play_inner.append(Gtk.Image.new_from_icon_name("media-playback-start-symbolic"))
        play_labels = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=2)
        self.home_play_title = Gtk.Label(label=t("btn_play"), xalign=0, css_classes=["title-3"])
        self.home_play_sub = Gtk.Label(label=t("home_play_sub"), xalign=0, css_classes=["caption"])
        play_labels.append(self.home_play_title)
        play_labels.append(self.home_play_sub)
        play_inner.append(play_labels)
        self.home_play_button.set_child(play_inner)
        self.home_play_button.connect("clicked", lambda *_: self.play())
        body.append(self.home_play_button)

        nav_list = Gtk.ListBox(css_classes=["boxed-list"], selection_mode=Gtk.SelectionMode.NONE)
        for icon, title, subtitle, target, is_join, mp_tab in (
            ("network-workgroup-symbolic", t("home_join"), t("home_join_sub"), "multiplayer", True, "join"),
            ("system-users-symbolic", t("home_host"), t("home_host_sub"), "multiplayer", False, "host"),
            ("emblem-system-symbolic", t("home_settings"), t("home_settings_sub"), "display", False, None),
            ("application-x-addon-symbolic", t("nav_mods"), t("home_mods_sub"), "mods", False, None),
        ):
            row = Adw.ActionRow(title=title, subtitle=subtitle, activatable=True)
            row.set_use_markup(False)
            row.add_prefix(Gtk.Image.new_from_icon_name(icon))
            if is_join:
                self.home_join_badge = Gtk.Label(
                    label=t("home_join_badge") if self._online_players is None else tools.online_players_label(self._online_players),
                    css_classes=["home-badge"],
                    valign=Gtk.Align.CENTER,
                )
                row.add_suffix(self.home_join_badge)
            row.add_suffix(Gtk.Image.new_from_icon_name("go-next-symbolic"))
            if mp_tab is not None:
                row.connect("activated", lambda _r, tab=mp_tab: self.open_multiplayer(tab))
            else:
                row.connect("activated", lambda _r, target=target: self.open_settings(target))
            nav_list.append(row)
        body.append(nav_list)

        status_list = Gtk.ListBox(css_classes=["boxed-list"], selection_mode=Gtk.SelectionMode.NONE)
        self.home_status_row = Adw.ActionRow(title=t("home_ready"), subtitle=self.display(self.game_dir))
        self.home_status_row.set_use_markup(False)
        self.home_status_dot = Gtk.Label(label="●", css_classes=["status-dot-ready"], valign=Gtk.Align.CENTER)
        self.home_status_row.add_prefix(self.home_status_dot)
        check_btn = button(t("mac_check_updates"), lambda: self.check_updates(asked=True))
        check_btn.set_valign(Gtk.Align.CENTER)
        self.home_status_row.add_suffix(check_btn)
        status_list.append(self.home_status_row)
        body.append(status_list)

        clamp = Adw.Clamp(child=body, maximum_size=640)
        view = Adw.ToolbarView(content=Gtk.ScrolledWindow(child=clamp, vexpand=True, hscrollbar_policy=Gtk.PolicyType.NEVER))
        header = Adw.HeaderBar(title_widget=Adw.WindowTitle(title=t("app_title")))
        header.pack_end(self._menu())
        view.add_top_bar(header)
        return view

    def open_settings(self, page: str = "display") -> None:
        self.show_page(page)
        self.root.set_visible_child_name("main")

    def open_multiplayer(self, tab: str = "join") -> None:
        self.open_settings("multiplayer")
        setter = getattr(self, "set_multiplayer_tab", None)
        if setter is not None:
            setter(tab)

    def show_home(self) -> None:
        if self.ready:
            self.root.set_visible_child_name("home")
            self._refresh_online_players()

    def _build_main(self) -> Gtk.Widget:
        self.split = Adw.NavigationSplitView(min_sidebar_width=210, max_sidebar_width=250)
        self.nav = Gtk.ListBox(css_classes=["navigation-sidebar"])
        self.nav_rows, self.pages = {}, {}
        self.stack = Gtk.Stack(vexpand=True)
        for name, title, icon, _extra in PAGES:
            box = Gtk.Box(spacing=12)
            box.append(Gtk.Image.new_from_icon_name(icon))
            box.append(Gtk.Label(label=t(title), xalign=0))
            self.nav_rows[name] = Gtk.ListBoxRow(child=box)
            self.nav.append(self.nav_rows[name])
            self.pages[name] = Page(self, name)
            self.stack.add_named(self.pages[name].widget, name)
        self.nav.connect("row-selected", self._page_selected)
        self.nav.connect("row-activated", lambda *_: self.split.set_show_content(True))
        side = Adw.ToolbarView(content=Gtk.ScrolledWindow(child=self.nav, hscrollbar_policy=Gtk.PolicyType.NEVER))
        header = Adw.HeaderBar(title_widget=Adw.WindowTitle(title="DCoTE Launcher"))
        header.pack_end(self._menu())
        side.add_top_bar(header)
        self.split.set_sidebar(Adw.NavigationPage(child=side, title=t("app_title")))

        self.play_button = button(t("btn_play"), self.play, "media-playback-start-symbolic", "suggested-action")
        kiss = Gtk.Switch(active=self.simple, valign=Gtk.Align.CENTER)
        kiss.update_property([Gtk.AccessibleProperty.LABEL], ["KISS"])
        kiss.connect("notify::active", lambda s, _p: self.set_simple(s.get_active()))
        self.kiss = Gtk.Box(spacing=6, margin_end=6)
        self.kiss.append(Gtk.Label(label="KISS", css_classes=["caption-heading"]))
        self.kiss.append(kiss)
        self.page_title = Adw.WindowTitle()
        header = Adw.HeaderBar(title_widget=self.page_title)
        home_btn = button(t("home_title"), self.show_home, "go-previous-symbolic")
        header.pack_start(home_btn)
        header.pack_end(self.play_button)
        header.pack_end(self.kiss)
        content = Adw.ToolbarView(content=self.stack)
        content.add_top_bar(header)
        self.content_page = Adw.NavigationPage(child=content, title=t(PAGES[0][1]))
        self.split.set_content(self.content_page)
        # narrow windows show the list or a page, as GNOME apps do
        narrow = Adw.BreakpointBin(child=self.split, width_request=360, height_request=360)
        point = Adw.Breakpoint.new(Adw.BreakpointCondition.parse("max-width: 640sp"))
        point.add_setter(self.split, "collapsed", True)
        narrow.add_breakpoint(point)
        return narrow

    @property
    def page(self) -> str:
        return self.stack.get_visible_child_name()

    def _page_selected(self, _list, row) -> None:
        for name, title, _icon, _extra in PAGES:
            if row is self.nav_rows[name]:
                self.stack.set_visible_child_name(name)
                self.page_title.set_title(t(title))
                self.content_page.set_title(t(title))

    def show_page(self, name: str) -> None:
        self.nav.select_row(self.nav_rows[name])

    def refresh(self) -> None:
        """Every row again, with the values of now."""
        for name, _title, _icon, extra in PAGES:
            self.nav_rows[name].set_visible(not (extra and self.simple))
            self.pages[name].refresh()
        self.kiss.set_tooltip_text("Keep It Simple Stupid")
        self._refresh_play()

    def _refresh_play(self) -> None:
        self.play_button.set_sensitive(self.can_play)
        tooltip = None if tools.included(tools.recomp()) else t("mac_play_later")
        self.play_button.set_tooltip_text(tooltip)
        if hasattr(self, "home_play_button"):
            self.home_play_button.set_sensitive(self.can_play)
            self.home_play_button.set_tooltip_text(tooltip)
            self.home_play_title.set_text(t("home_running") if self.playing else t("btn_play"))
            self.home_play_sub.set_text(t("home_running_sub") if self.playing else t("home_play_sub"))
            if self.playing:
                status_title = t("home_running")
                ready = True
            elif self.can_play:
                status_title = t("home_ready")
                ready = True
            else:
                status_title = t("home_setup_required")
                ready = False
            self.home_status_row.set_title(status_title)
            self.home_status_dot.set_css_classes(["status-dot-ready" if ready else "status-dot-warn"])
            self.home_status_row.set_subtitle(self.display(self.game_dir))

    def set_simple(self, on: bool) -> None:
        self.cfg["simple"] = on
        self._save_config()
        if on and any(extra and name == self.page for name, _title, _icon, extra in PAGES):
            self.show_page("display")
        self.refresh()

    def _save_config(self) -> None:
        if not self.demo:
            config.save(self.cfg)

    # ---- the first start ----

    def _build_welcome(self) -> Gtk.Widget:
        body = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=18, margin_top=24, margin_bottom=24, margin_start=18, margin_end=18,
                       valign=Gtk.Align.CENTER)
        body.append(Gtk.Label(label=t("mac_welcome"), css_classes=["title-1"]))
        body.append(Gtk.Label(label=t("mac_welcome_desc"), wrap=True, justify=Gtk.Justification.CENTER, max_width_chars=60))
        body.append(Gtk.LinkButton(uri=data.product()["getGame"], label=t("mac_get_game"), halign=Gtk.Align.CENTER))
        self.results = Gtk.Box(orientation=Gtk.Orientation.VERTICAL)
        body.append(Adw.Clamp(child=self.results, maximum_size=620))
        self.search_button = button(t("mac_search"), self.search, style="pill")
        choose = button(t("mac_choose"), self.browse_folder, style="pill")
        buttons = Gtk.Box(spacing=12, halign=Gtk.Align.CENTER)
        buttons.append(self.search_button)
        buttons.append(choose)
        if tools.included(tools.innoextract()):
            choose = button(t("linux_choose_installer"), self.browse_installer, style="pill")
            buttons.append(choose)
        choose.add_css_class("suggested-action")
        body.append(buttons)
        self._show_found()

        view = Adw.ToolbarView(content=Gtk.ScrolledWindow(child=body, vexpand=True, hscrollbar_policy=Gtk.PolicyType.NEVER))
        header = Adw.HeaderBar(title_widget=Adw.WindowTitle(title=t("app_title")))
        header.pack_end(self._menu())
        view.add_top_bar(header)
        drop = Gtk.DropTarget.new(Gio.File, Gdk.DragAction.COPY)

        def dropped(_target, file, _x, _y):
            if file.get_path():
                self.choose(Path(file.get_path()))
            return bool(file.get_path())

        drop.connect("drop", dropped)
        view.add_controller(drop)
        return view

    def _show_found(self) -> None:
        while child := self.results.get_first_child():
            self.results.remove(child)
        self.search_button.set_sensitive(not self.searching)
        if self.searching:
            self.results.append(Gtk.Label(label=t("mac_searching"), css_classes=["dim-label"]))
        elif self.found:
            rows = []
            for g in self.found:
                usable = self.usable(g.check)
                use = button(t("mac_use"), lambda g=g: self.choose(g.folder))
                use.set_sensitive(usable)
                where = t("setup_found_in", t("runner_" + g.runner)) if usable else self.reason(g.check)
                rows.append(action(self.display(g.folder), where, use))
            self.results.append(group(t("mac_found"), "", *rows))

    def search(self) -> None:
        if self.searching:
            return
        self.searching = True
        self._show_found()

        def done(found, _error=None):
            self.searching, self.found = False, found or []
            self._show_found()

        self._in_background(lambda: game.search("linux"), done)

    # ---- the game folder ----

    def usable(self, check: game.GameCheck) -> bool:
        """The game's program needs the exact GOG exe. The demo folder has a stand-in."""
        return check.ok and (check.tested or self.demo is not None)

    def reason(self, check: game.GameCheck) -> str:
        return t("mac_bad_version" if check.version else "mac_bad_folder")

    def _load_game(self, folder: Path) -> None:
        self.game_dir, self.game_check = folder, game.check(folder)
        if self.usable(self.game_check):
            modpacks.restore_mods(folder)
            modpacks.add_built_in(folder)

    def choose(self, chosen: Path) -> None:
        """The player's folder, or GOG's installer, which the game comes out of."""
        if chosen.is_file():
            if chosen.suffix.lower() == ".exe" and tools.included(tools.innoextract()):
                self.unpack(chosen)
            return
        folder = game.game_folder(chosen)
        check = game.check(folder)
        if not self.usable(check):
            self.report(t("mac_bad_title"), self.reason(check))
            return
        self._load_game(folder)
        self.cfg["game"] = str(folder)
        self._save_config()
        self._read()
        self.build()

    def browse_folder(self) -> None:
        def done(dialog, result):
            try:
                folder = dialog.select_folder_finish(result)
            except GLib.Error:
                return                        # cancelled
            if folder and folder.get_path():
                self.choose(Path(folder.get_path()))

        Gtk.FileDialog(title=t("mac_folder"), modal=True).select_folder(self, None, done)

    def _browse_file(self, title: str, ending: str, chosen) -> None:
        kind = Gtk.FileFilter(name="*." + ending)
        kind.add_suffix(ending)
        filters = Gio.ListStore.new(Gtk.FileFilter)
        filters.append(kind)

        def done(dialog, result):
            try:
                file = dialog.open_finish(result)
            except GLib.Error:
                return                        # cancelled
            if file and file.get_path():
                chosen(Path(file.get_path()))

        Gtk.FileDialog(title=title, modal=True, filters=filters).open(self, None, done)

    def browse_installer(self) -> None:
        self._browse_file(t("linux_choose_installer"), "exe", self.choose)

    def unpack(self, installer: Path) -> None:
        games = self.data / "Games" if self.demo else Path.home() / "Games"
        self._start(t("mac_unpacking"), t("mac_unpacking_desc"), t("mac_unpack_failed"),
                    lambda job: tools.unpack(installer, games, job), self.choose)

    def display(self, folder) -> str:
        """A folder as shown: the home folder as ~, and the screenshot copy under a neutral path."""
        if folder is None:
            return ""
        if self.demo and Path(folder) == self.demo:
            return DEMO_DISPLAY
        home, text = str(Path.home()), game.real_path(Path(folder))
        return "~" + text[len(home):] if text.startswith(home + os.sep) else text

    def show_game_folder(self) -> None:
        if self.game_dir:
            open_folder(self, self.game_dir)

    def show_saves(self) -> None:
        self.saves.mkdir(parents=True, exist_ok=True)
        open_folder(self, self.saves)

    def open_uri(self, uri: str) -> None:
        open_uri(self, uri)

    # ---- settings: saved as soon as they change ----

    def _read(self) -> None:
        try:
            self.settings = settings.load(self.settings_file)
        except (OSError, ValueError):
            pass
        self.options = game_options.load(self.options_file)
        self.packs = modpacks.list_packs(self.game_dir)

    def reload(self) -> None:
        self._read()
        self.refresh()

    def change(self, changes) -> None:
        try:
            self.settings = settings.change(self.settings_file, changes)
        except (OSError, ValueError) as e:
            self.report(t("mac_settings_failed"), str(e))
        self.refresh()

    def change_options(self, edit) -> None:
        try:
            self.options = game_options.change(self.options_file, edit)
        except (OSError, ValueError) as e:
            self.report(t("mac_settings_failed"), str(e))
        self.refresh()

    def restore_defaults(self, keys) -> None:
        self.change({k: settings.limits(k)[2] for k in keys})

    def restore_everything(self) -> None:
        """Every setting, the key bindings, and the game's own subtitle and mouse options"""
        self.restore_defaults(settings.keys())

        def edit(o):
            o.apply(game_options.MODERN)
            o.invert_mouse = False
            o.subtitles = True

        if self.options:
            self.change_options(edit)

    # ---- mod packs ----

    def browse_dub(self, folder: bool) -> None:
        """The Czech dub that the player downloaded: its .zip, or its unpacked folder."""
        if folder:
            def done(dialog, result):
                try:
                    chosen = dialog.select_folder_finish(result)
                except GLib.Error:
                    return                    # cancelled
                if chosen and chosen.get_path():
                    self.add_dub(Path(chosen.get_path()))

            Gtk.FileDialog(title=t("dub_folder"), modal=True).select_folder(self, None, done)
        else:
            self._browse_file(t("dub_zip"), "zip", self.add_dub)

    def add_dub(self, source: Path) -> None:
        def done(found):
            if found:
                self.change({"czech_voices": 1})
            else:
                self.report(t("dub_voice"), t("dub_invalid"))

        if self.game_dir:
            self._start(t("dub_working"), "", t("dub_voice"), lambda job: dub.add(self.game_dir, source, job), done,
                        pulse=source.is_dir())

    def show_mods(self) -> None:
        folder = game.find_file(self.game_dir, "mods/ModPacks") or self.game_dir / "mods/ModPacks"
        folder.mkdir(parents=True, exist_ok=True)
        open_folder(self, folder)

    def change_mods(self, arguments) -> None:
        if self.changing_mods or not self.game_dir:
            return
        self.changing_mods = True
        self.refresh()

        def done(errors, error=None):
            self.changing_mods = False
            self.reload()
            if error or errors:
                self.report(t("mac_mods_failed"), str(error) if error else "\n".join(errors))

        self._in_background(lambda: tools.mods(self.game_dir, arguments, tools.Job()), done)

    def browse_pack(self) -> None:
        self._browse_file(t("mac_mods_add_desc"), "zip", self.import_pack)

    def import_pack(self, file: Path) -> None:
        if not tools.included(tools.dcotemod()):
            return

        def add():
            self.change_mods(["import", str(file)])

        def done(pack_id, _error=None):
            there = next((p for p in self.packs if p.id == pack_id), None)
            if there:
                self.ask(t("mods_import"), t("mods_replace", there.name), t("mods_replace_yes"), add, destructive=True)
            else:
                add()

        self._in_background(lambda: tools.pack_id(file), done)

    # ---- playing ----

    @property
    def can_play(self) -> bool:
        return tools.included(tools.recomp()) and self.ready and not (self.work or self.playing or self.changing_mods)

    def play(self, session: str = None, allow_mods: bool = True) -> None:
        """session: a multiplayer session for the game (start_multiplayer), or None for a normal start.
        When allow_mods is False, applied mod files are cleared before launching without losing the player's saved mod selection."""
        if not self.can_play:
            return
        if allow_mods:
            modpacks.restore_mods(self.game_dir)
            if not tools.need_applying(self.game_dir):
                self._prepare(session)
                return

            def apply(job):
                errors = tools.mods(self.game_dir, ["apply"], job)
                if errors:
                    raise tools.ModsError("\n".join(errors))

            self._start(t("st_mods"), "", t("mac_mods_failed"), apply, lambda _result: self._prepare(session), pulse=True)
            return

        if not tools.need_applying(self.game_dir):
            self._prepare(session)
            return

        def clear_mods(job):
            modpacks.suspend_mods(self.game_dir)
            try:
                errors = tools.mods(self.game_dir, ["apply"], job)
                if errors:
                    raise tools.ModsError("\n".join(errors))
            finally:
                modpacks.restore_mods(self.game_dir)

        self._start(t("st_mods"), "", t("mac_mods_failed"), clear_mods, lambda _result: self._prepare(session), pulse=True)

    def start_multiplayer(self, role: str, name: str, address: str, difficulty: int = 2, friendly_fire: bool = False,
                          coop_enemies: bool = False, mode: str = "coop", level: str = "01_HOUSE",
                          allow_mods: bool = False, online: bool = False, listed: bool = True, room_name: str = "",
                          server: str = "", who_can_join: str = "", weapon_set: str = "default",
                          score_limit: int = 0, time_limit: int = 0, lives: int = 0, coop_slot: int = 0) -> None:
        """Host or Join from the Multiplayer page: start the game as Play does, with a session file. online: host a
        room on the PsyNet server (#244); Join takes a room code or an invite there as well as an address."""
        if not self.can_play:
            return
        address = address.strip()
        server = server.strip() or tools.PSYNET_SERVER
        if not who_can_join:
            who_can_join = ("anyone" if listed else "friends") if online else "network"
        # the room's own server: an invite can name another one than the PsyNet Server field
        room_server = server if role == "host" and online else ""
        if role == "join":
            target = tools.parse_join_target(address, server)
            room_server = target[2] if target[0] == "room" else ""
        self._save_multiplayer_prefs(name.strip(), address, difficulty, friendly_fire, coop_enemies, mode, level, allow_mods,
                                     online, listed, room_name.strip(), server, room_server, who_can_join,
                                     weapon_set, score_limit, time_limit, lives, coop_slot)
        if room_server:
            if not tools.parse_server(room_server):
                self._multiplayer_problem(f"The PsyNet server {room_server} isn't an address. Use host:port, such as "
                                          f"{tools.PSYNET_SERVER}.")
                return
        if role == "join":
            if target[0] == "room":
                # no PING through the relay: the game takes the host's map and mode from its welcome, and mods stay off
                session = tools.multiplayer_session("join", name, "", difficulty, friendly_fire, coop_enemies,
                                                    room=target[1], server=target[2])
                self._multiplayer_note(f"Joining room {target[1]} through the PsyNet server {target[2]}...")
                self.play(session, allow_mods=False)
                return
        if role == "join" and (not address or any(c.isspace() or c == "=" for c in address)):
            self._multiplayer_problem("Type the host's address or room code to join.")
            return
        if role == "host":
            mods_active = allow_mods and any(p.enabled for p in self.packs)
            room = tools.generate_room_code() if online else ""
            session = tools.multiplayer_session("host", name, "", difficulty, friendly_fire, coop_enemies,
                                                level=level, mode=mode, allow_mods=allow_mods, mods_active=mods_active,
                                                room=room, server=server if online else "", listed=listed,
                                                room_name=room_name, weapon_set=weapon_set, score_limit=score_limit,
                                                time_limit=time_limit, lives=lives, coop_slot=coop_slot)
            if online:
                self._multiplayer_note(f"Your room: {room}. Friends join with {tools.invite(room, server)}.")
            self._multiplayer_checked(session, tools.check_host_port(), None, allow_mods)
            return
        if role == "join":
            parsed = tools.parse_host_address(address)
            if parsed is None:
                self._multiplayer_problem("Enter a host address (with optional :port between 1024 and 65535) or a room code to join.")
                return
            host_addr, host_port = parsed
        self._multiplayer_note(f"Checking the host at {address}...")

        def check():
            problem, info = tools.check_host(host_addr, port=host_port)
            if problem or info is None:
                GLib.idle_add(self._multiplayer_checked, "", problem, None, False)
                return
            eff_allow = info.allow_mods
            mods_active = eff_allow and any(p.enabled for p in self.packs)
            session = tools.multiplayer_session("join", name, host_addr, difficulty, friendly_fire, coop_enemies,
                                                level=info.level, mode=info.mode, allow_mods=eff_allow,
                                                mods_active=mods_active, port=host_port)
            GLib.idle_add(self._multiplayer_checked, session, None, info.answer, eff_allow)

        threading.Thread(target=check, daemon=True).start()

    def _multiplayer_checked(self, session: str, problem, answer, allow_mods: bool = True) -> bool:
        self._multiplayer_note("")
        if problem:
            alert = Adw.MessageDialog(transient_for=self, modal=True, heading=t("nav_multiplayer"), body=problem)
            alert.add_response("close", t("btn_close"))
            alert.present()
        else:
            if answer:
                self._multiplayer_note(f"The host answered: {answer}. Starting the game...")
            self.play(session, allow_mods=allow_mods)
        return False

    def _multiplayer_problem(self, text: str) -> None:
        alert = Adw.MessageDialog(transient_for=self, modal=True, heading=t("nav_multiplayer"), body=text)
        alert.add_response("close", t("btn_close"))
        alert.present()

    def _multiplayer_note(self, text: str) -> None:
        show = getattr(self, "multiplayer_note", None)
        if show:
            show(text)

    def last_multiplayer_start(self):
        """What happened at the last Host or Join, from the files the game left, or None."""
        if not self.game_dir:
            return None
        if (tools._engine(self.game_dir) / "multiplayer-session.txt").exists():
            return "Last start: the game did not pick up the session. Try again; if it happens again, report it with the game's log."
        status = tools.multiplayer_status(self.game_dir)
        if status.get("room") and status.get("state") not in ("failed", "ended"):
            # PsyNet (#244): the room the game registered; its code changes when another game had it
            prefs = self.multiplayer_prefs()
            server = prefs.get("room_server") or prefs.get("server") or tools.PSYNET_SERVER
            line = f"Room {status['room']}: friends join with {tools.invite(status['room'], server)}."
            directory = status.get("directory", "")
            if directory == "no answer":
                line += " The PsyNet server hasn't answered: it may be an older server, before psynet-server 2.0."
            elif directory == "unsupported":
                line = f"The PsyNet server {server} doesn't take DCotE games. Its operator can add \"dcote\" to its games."
            elif directory == "refused":
                line += " The PsyNet server refused the room; the details are in multiplayer.log."
            elif directory == "other game":
                line = f"Room {status['room']} is another game's room on the PsyNet server. Check the code with the host."
            elif directory == "no room":
                line = f"The PsyNet server has no room {status['room']} yet. Check the code with the host."
            return line
        if status.get("state") == "failed":
            return (f"Last start failed: {status.get('reason', 'no reason given')}. The details are in "
                    f"{tools._engine(self.game_dir) / 'multiplayer.log'}.")
        return None

    def multiplayer_prefs(self) -> dict:
        values = {}
        try:
            for line in (tools.data_folder() / "multiplayer.txt").read_text().splitlines():
                key, _, value = line.partition("=")
                values[key.strip()] = value.strip()
        except OSError:
            pass
        return values

    def _save_multiplayer_prefs(self, name: str, address: str, difficulty: int = 2, friendly_fire: bool = False,
                                coop_enemies: bool = False, mode: str = "coop", level: str = "01_HOUSE",
                                allow_mods: bool = False, online: bool = False, listed: bool = True, room_name: str = "",
                                server: str = "", room_server: str = "", who_can_join: str = "anyone",
                                weapon_set: str = "default", score_limit: int = 0, time_limit: int = 0,
                                lives: int = 0, coop_slot: int = 0) -> None:
        try:
            tools.data_folder().mkdir(parents=True, exist_ok=True)
            (tools.data_folder() / "multiplayer.txt").write_text(
                f"name={name}\naddress={address}\nmode={mode}\nlevel={level}\n"
                f"difficulty={difficulty}\ncoop_slot={coop_slot}\nallow_mods={1 if allow_mods else 0}\n"
                f"friendly_fire={1 if friendly_fire else 0}\n"
                f"coop_enemies={1 if coop_enemies else 0}\n"
                f"who_can_join={who_can_join}\n"
                f"online={1 if online else 0}\nlisted={1 if listed else 0}\n"
                f"room_name={room_name}\nserver={server}\n"
                f"room_server={room_server}\n"
                f"weapon_set={weapon_set}\nscore_limit={score_limit}\n"
                f"time_limit={time_limit}\nlives={lives}\n")
        except OSError:
            pass

    def _prepare(self, session: str = None) -> None:
        folder = self.game_dir

        def prepare(job):
            if tools.running():               # the launcher was closed and opened again while the game runs
                return None
            tools.prepare(folder, job)
            return tools.start(folder, session)

        self._start(t("mac_preparing"), t("mac_preparing_desc"), t("mac_prepare_title"), prepare, self._started)

    def _started(self, process) -> None:
        self.playing = True
        self._refresh_play()
        if self.play_only:
            self.set_visible(False)           # in Steam's Gaming Mode only one window shows

        def wait():
            reason = tools.failure(process.wait()) if process else None
            while tools.running():
                time.sleep(2)
            return reason

        def ended(reason, _error=None):
            self.playing = False
            if self.play_only and not reason:
                self.close()
                return
            self.set_visible(True)
            self.reload()
            if reason:
                self._game_failed(reason)

        self._in_background(wait, ended)

    def _game_failed(self, reason: str) -> None:
        dialog = Adw.AlertDialog(heading=t("linux_game_ended"), body=reason[:600] + "\n\n" + t("linux_game_ended_desc"))
        dialog.add_response("folder", t("linux_log_folder"))
        dialog.add_response("close", t("btn_close"))
        dialog.set_default_response("close")
        dialog.set_close_response("close")

        def answered(_dialog, answer):
            if answer == "folder":
                open_folder(self, tools.data_folder())
            elif self.play_only:
                self.close()

        dialog.connect("response", answered)
        dialog.present(self)

    # ---- things that take a while ----

    def _in_background(self, what, done) -> None:
        """Runs `what` in a thread, then done(result) here, or done(None, error)."""
        def finish(result, error):
            if error:
                done(None, error)
            else:
                done(result)
            return False

        def run():
            try:
                result, error = what(), None
            except Exception as e:            # the player gets the message
                result, error = None, e
            GLib.idle_add(finish, result, error)

        threading.Thread(target=run, daemon=True).start()

    def _start(self, title, detail, failed, what, done, pulse=False) -> None:
        """Shows a dialog with the progress, which can cancel it."""
        if self.work:
            return
        bar = Gtk.ProgressBar()
        dialog = Adw.AlertDialog(heading=title, body=detail, extra_child=bar)
        dialog.add_response("cancel", t("btn_cancel"))
        dialog.set_close_response("cancel")
        job = tools.Job(lambda part: GLib.idle_add(bar.set_fraction, part), lambda text: GLib.idle_add(dialog.set_body, text))
        self.work = job
        closed = []

        def answered(*_):
            closed.append(True)
            if self.work is job:
                job.cancel()

        def finished(result, error=None):
            self.work = None
            if not closed:
                dialog.force_close()
            self._refresh_play()
            if error is None:
                done(result)
            elif isinstance(error, tools.ModsError):
                self.ask(t("mac_mods_failed"), t("mac_mods_anyway", error), t("btn_play"), self._prepare)
            elif not isinstance(error, tools.Cancelled):
                self.report(failed, str(error))

        dialog.connect("response", answered)
        if pulse:                             # how long it takes isn't known
            GLib.timeout_add(120, lambda: self.work is job and (bar.pulse() or True))
        dialog.present(self)
        self._refresh_play()
        self._in_background(lambda: what(job), finished)

    def report(self, title: str, message: str) -> None:
        dialog = Adw.AlertDialog(heading=title, body=message)
        dialog.add_response("close", t("btn_close"))
        dialog.present(self)

    def ask(self, title: str, message: str, yes: str, do, destructive=False) -> None:
        dialog = Adw.AlertDialog(heading=title, body=message)
        dialog.add_response("cancel", t("btn_cancel"))
        dialog.add_response("yes", yes)
        dialog.set_response_appearance("yes", Adw.ResponseAppearance.DESTRUCTIVE if destructive else Adw.ResponseAppearance.SUGGESTED)
        dialog.set_close_response("cancel")
        dialog.connect("response", lambda _d, answer: do() if answer == "yes" else None)
        dialog.present(self)

    # ---- the launcher's own settings, updates and About ----

    def _add_actions(self, app) -> None:
        product = data.product()
        for name, do, keys in (
                ("settings", self.show_settings, ["<Control>comma"]), ("choose", self.browse_folder, ["<Control>o"]),
                ("updates", lambda: self.check_updates(asked=True), []), ("guide", lambda: self.open_uri(product["guide"]), ["F1"]),
                ("report", lambda: self.open_uri(product["issues"]), []), ("about", self.show_about, []), ("play", self.play, ["<Control>r"]),
                ("close", self.close, ["<Control>q", "<Control>w"])):
            entry = Gio.SimpleAction.new(name, None)
            entry.connect("activate", lambda _a, _p, do=do: do())
            self.add_action(entry)
            app.set_accels_for_action("win." + name, keys)

    def show_settings(self) -> None:
        dialog = Adw.PreferencesDialog(title=t("linux_settings"))
        rows = Rows(self)
        codes = [None] + [code for code, _name in i18n.LANGUAGES]
        languages = [(0, t("mac_lang_auto"))] + [(i + 1, name) for i, (_code, name) in enumerate(i18n.LANGUAGES)]

        def rebuild():
            was_home = self.root.get_visible_child_name() == "home"
            dialog.force_close()
            self.build(self.page, show_home=was_home)
            return False

        def set_language(value):
            self.cfg["language"] = codes[value]
            self._save_config()
            i18n.choose(codes[value])
            GLib.idle_add(rebuild)            # not while the row still reports the change

        def set_updates(on):
            self.cfg["check_updates"] = on
            self._save_config()

        reset = button(t("reset_button") + "…", lambda: self.ask(
            t("reset_all"), t("mac_all_defaults_ask"), t("reset_button"), self.restore_everything, destructive=True), style="destructive-action")
        page = Adw.PreferencesPage()
        page.add(group(
            "", "", game_folder_row(self),
            rows.choice_of(t("info_lang"), "", lambda: languages,
                           lambda: codes.index(self.cfg.get("language")) if self.cfg.get("language") in codes else 0, set_language),
            rows.switch_of(t("info_updates"), t("mac_updates_desc") if selfupdate.place(selfupdate.launcher_folder()) == "ok" else t("info_updates_desc"),
                           lambda: bool(self.cfg.get("check_updates", True)), set_updates),
            action(t("info_version", data.product()["version"]), "", button(t("info_check_now"), lambda: self.check_updates(asked=True))),
            action(t("reset_all"), t("reset_desc"), reset)))
        rows.refresh()
        dialog.add(page)
        dialog.present(self)

    def check_updates(self, asked: bool) -> None:
        """At the start at most once a day, and only a newer version is worth a message."""
        if not asked and (self.demo or not self.cfg.get("check_updates", True) or time.time() - self.cfg.get("last_check", 0) < 86400):
            return
        have = data.product()["version"]

        def done(release, error=None):
            if error:
                if asked:
                    self.report(t("info_updates"), f"{t('upd_failed')}\n\n{error}")
                return
            self.cfg["last_check"] = int(time.time())
            self._save_config()
            if release and tools.is_newer(release.version, have):
                self.offer_update(release, have)
            elif asked:
                self.report(t("info_updates"), t("upd_current", have))

        self._in_background(tools.newest_release, done)

    def offer_update(self, release, have: str) -> None:
        """Installs it from here when install.sh put the launcher in a folder this account can change; otherwise its page."""
        where = selfupdate.place(selfupdate.launcher_folder())
        if release.setup and where == "ok" and not self.demo:
            self.ask(t("info_updates"), t("mac_upd_available", release.version, have), t("mac_upd_install"),
                     lambda: self.install_update(release, have))
        elif release.setup and where == "no_write":
            self.ask(t("info_updates"), t("mac_upd_no_write", release.version, have), t("upd_open"), lambda: self.open_uri(release.page))
        else:
            self.ask(t("info_updates"), t("upd_available", release.version, have), t("upd_open"), lambda: self.open_uri(release.page))

    def install_update(self, release, have: str) -> None:
        """Downloads, checks and installs it, then closes; a script starts the new launcher, or puts this one back."""
        if self.work:
            return
        if tools.running():
            self.report(t("mac_upd_failed"), t("mac_upd_game_running"))
            return
        self._start(t("mac_upd_title", release.version), t("mac_upd_downloading"), t("mac_upd_failed"),
                    lambda job: selfupdate.run(release.setup, release.version, have, job, tools.running),
                    lambda _result: self.get_application().quit())

    def show_about(self) -> None:
        product = data.product()
        about = Adw.AboutDialog(application_name=product["name"], application_icon=product["appId"], developer_name="Corey Willis",
                                version=product["version"], website=product["repo"], issue_url=product["issues"],
                                license_type=Gtk.License.CUSTOM,
                                license='<a href="%s">%s</a>' % (product["license"], esc("MIT License")))
        about.add_credit_section(None, ["%s %s" % credit for credit in CREDITS])
        if tools.recomp_version():
            about.set_comments("DCoTE Recomp " + tools.recomp_version())
        about.present(self)

    # ---- screenshots (--snapshot) ----

    def _snapshots(self, folder: str):
        """Shows each page, and takes its picture a moment later."""
        os.makedirs(folder, exist_ok=True)
        self.found = [game.FoundGame(self.game_dir, "heroic", self.game_check)]
        self._show_found()
        for name in ["welcome", "home"] + [p[0] for p in PAGES]:
            if name in ("welcome", "home"):
                self.root.set_visible_child_name(name)
            else:
                self.root.set_visible_child_name("main")
                self.show_page(name)
            yield True
            self._save_png(os.path.join(folder, "linux-%s-%s.png" % (name, "dark" if Adw.StyleManager.get_default().get_dark() else "light")))
        self.close()
        yield False

    def _save_png(self, file: str) -> None:
        picture = Gtk.WidgetPaintable.new(self)           # the window, which has the background
        w, h = picture.get_intrinsic_width(), picture.get_intrinsic_height()
        snapshot = Gtk.Snapshot()
        picture.snapshot(snapshot, w, h)
        node = snapshot.to_node()
        if node:
            self.get_renderer().render_texture(node, Graphene.Rect().init(0, 0, w, h)).save_to_png(file)
