"""Dedicated browser sessions. Never load websites in the Hub's privileged WebKit context."""

import hashlib
import shutil
import subprocess
import time
from urllib.parse import urlsplit
from engine import DATA
from stream_extras import Features

EXTERNAL = (
    "netflix.com",
    "disneyplus.com",
    "primevideo.com",
    "amazon.com",
    "amazon.co.uk",
    "spotify.com",
    "hbomax.com",
    "max.com",
    "hulu.com",
    "apple.com",
    "paramountplus.com",
    "bbc.co.uk",
    "crunchyroll.com",
    "youtube.com",
    "twitch.tv",
)
BROWSERS = {
    "Brave": ("brave-browser", "brave", "brave-browser-stable"),
    "Firefox": ("firefox", "firefox-esr"),
    "Vivaldi": ("vivaldi-stable", "vivaldi"),
    "Chrome": ("google-chrome", "google-chrome-stable"),
    "Edge": ("microsoft-edge", "microsoft-edge-stable"),
    "Chromium": ("chromium", "chromium-browser"),
}
CONTROL = {
    "Standard": ("space", "Left", "Right"),
    "Video": ("k", "j", "l"),
    "System": ("AudioPlay", "AudioPrev", "AudioNext"),
}


def address(raw):
    if not isinstance(raw, str) or len(raw) > 2048 or "\\" in raw or any(ord(c) < 32 for c in raw):
        raise ValueError("Enter a web address.")
    u = urlsplit(raw)
    if u.scheme not in ("https", "http") or not u.hostname or u.username is not None or u.port == 0:
        raise ValueError("Use an HTTP or HTTPS website without saved credentials.")
    return u.hostname.lower()


def external(host):
    return any(host == key or host.endswith("." + key) for key in EXTERNAL)


def locate(choice):
    for name, candidates in BROWSERS.items():
        if choice == name or choice == "Any" and name in ("Chrome", "Chromium", "Edge"):
            for candidate in candidates:
                if path := shutil.which(candidate):
                    return name, path


def folder(owner):
    if not owner:
        raise ValueError("Choose a player.")
    return DATA / "Streaming" / hashlib.sha256(owner.encode()).hexdigest()


def binding(scheme, action):
    play, prev, nxt = CONTROL[scheme]
    return {
        "play": (play,),
        "prev": (prev,),
        "next": (nxt,),
        "down": ("AudioLowerVolume",),
        "up": ("AudioRaiseVolume",),
        "back": ("Left", "Alt_L"),
        "reload": ("F5",),
    }.get(action)


class Player:
    def __init__(self, host):
        self.host = host
        self.window = self.web = self.process = self.context = None
        self.end_note = ""
        self.xid = self.retry = 0
        self.held = 0
        self.pressed = 0
        self.next_check = 0
        self.focused = False

    @property
    def opened(self):
        return self.window is not None or self.process is not None

    def launch(self, d, features=None):
        from gi.repository import GLib

        if self.opened:
            self.menu()
            raise ValueError("Close the active service before opening another.")
        url = d["url"]
        self.site = address(url)
        mode = d["mode"]
        choice = d["browser"]
        self.scheme = d["keys"]
        if (
            mode not in ("External", "Built-in", "Automatic")
            or choice not in ("Any", *BROWSERS)
            or self.scheme not in CONTROL
        ):
            raise ValueError("Check this service’s browser and controls.")
        path = folder(self.host.service.owner)
        path.mkdir(parents=True, exist_ok=True, mode=0o700)
        self.features = features or Features(path, d)
        self.end_note = ""
        self.host.board.hide()
        self.host.release()
        self.host.rearm = True
        self.host.pad_on = True
        self.xid = self.held = self.pressed = 0
        self.focused = False
        note = ""
        if mode == "External" or mode == "Automatic" and external(self.site):
            found = locate(choice)
            if found:
                name, cmd = found
                profile = path / name
                profile.mkdir(exist_ok=True, mode=0o700)
                ext = self.features.extension(name)
                if name == "Firefox":
                    args = [cmd, "-no-remote", "-profile", str(profile), "-kiosk", url]
                else:
                    args = [
                        cmd,
                        "--user-data-dir=" + str(profile),
                        "--no-first-run",
                        "--no-default-browser-check",
                        "--disable-background-mode",
                    ]
                    if ext:
                        args.append("--load-extension=" + str(ext))
                    args.extend(
                        ["--new-window", url]
                        if d.get("toolbar")
                        else ["--start-fullscreen", "--app=" + url]
                    )
                try:
                    self.process = subprocess.Popen(args, start_new_session=True)
                except OSError:
                    if mode == "External":
                        raise
                else:
                    self.start = time.monotonic()
                    GLib.timeout_add(350, self.monitor)
                    return dict(engine=name, note=note)
            if mode == "External":
                raise ValueError("Install Chrome, Edge or Chromium, or choose Built-in.")
            note = "External browser unavailable. Using the built-in player."
        try:
            self.embedded(path, url)
        except Exception:
            if self.window:
                self.window.destroy()
            self.window = self.web = self.context = None
            raise
        return dict(engine="Built-in", note=note)

    def embedded(self, path, url):
        from gi.repository import Gtk, WebKit2, Gdk

        manager = WebKit2.WebsiteDataManager(
            base_data_directory=str(path / "web"), base_cache_directory=str(path / "cache")
        )
        self.context = WebKit2.WebContext.new_with_website_data_manager(manager)
        self.context.get_cookie_manager().set_persistent_storage(
            str(path / "cookies.sqlite"), WebKit2.CookiePersistentStorage.SQLITE
        )
        self.context.connect("download-started", lambda _, download: download.cancel())
        self.web = WebKit2.WebView.new_with_context(self.context)
        self.web.get_settings().set_enable_developer_extras(False)
        self.web.connect("permission-request", lambda _, request: request.deny() or True)
        self.web.connect("decide-policy", self.policy)
        self.web.connect("close", lambda *_: self.stop())
        self.window = Gtk.ApplicationWindow(application=self.host)
        self.window.set_title("VibeHub · Media")
        self.window.set_default_size(1180, 740)
        self.window.add(self.web)
        self.window.connect("destroy", lambda *_: self.end())

        def key(_, event):
            if event.keyval == Gdk.KEY_F10:
                self.menu()
                return True
            return False

        self.window.connect("key-press-event", key)
        self.window.fullscreen()
        self.window.show_all()
        self.window.present()
        self.web.grab_focus()
        self.features.attach(self, url)

    def policy(self, view, decision, kind):
        from gi.repository import WebKit2

        if kind in (
            WebKit2.PolicyDecisionType.NAVIGATION_ACTION,
            WebKit2.PolicyDecisionType.NEW_WINDOW_ACTION,
        ):
            action = decision.get_navigation_action()
            uri = action.get_request().get_uri()
            try:
                address(uri)
            except ValueError:
                decision.ignore()
                return True
            if kind == WebKit2.PolicyDecisionType.NEW_WINDOW_ACTION:
                decision.ignore()
                if action.is_user_gesture():
                    view.load_uri(uri)
                return True
        return False

    def monitor(self):
        if not self.process:
            return False
        if self.process.poll() is None:
            return True
        self.end(
            "Browser exited. Try another browser in service options."
            if time.monotonic() - self.start < 2
            else ""
        )
        return False

    def active(self, force=False):
        if self.window:
            return self.window.is_active()
        if not self.process or self.process.poll() is not None:
            return False
        # Query X11 directly. On Wayland only use a confirmed focused accessibility object.
        now = time.monotonic()
        if not force and now < self.next_check:
            return self.focused
        self.next_check = now + 0.13
        pid, xid, _ = self.host.desktop.active()
        if pid == self.process.pid:
            self.xid = xid
            self.focused = True
        else:
            self.focused = False
            if not pid and self.host.last_focus:
                try:
                    f = self.host.last_focus
                    self.focused = f.get_process_id() == self.process.pid and f.get_state_set().contains(
                        self.host.atspi.StateType.FOCUSED
                    )
                except Exception:
                    pass
        return self.focused

    def stop(self):
        if self.window:
            self.window.destroy()
        elif self.process and self.process.poll() is None:
            # Only signal the isolated process started by launch(), never a desktop browser.
            self.process.terminate()
            self.host.show("hub")
        return True

    def end(self, note=""):
        self.process = self.window = self.context = self.web = None
        self.host.release()
        self.host.board.hide()
        self.host.rearm = True
        self.host.show("hub")
        self.host.views["hub"].send(mediaEvent="closed", note=note or self.end_note)

    def menu(self):
        self.host.release()
        self.host.board.hide()
        self.host.rearm = True
        self.host.show("hub")
        site = urlsplit(self.web.get_uri() or "").hostname if self.web else self.site
        self.host.views["hub"].send(mediaEvent="menu", host=site)

    def command(self, action):
        from gi.repository import GLib

        if not self.opened:
            return False
        if action == "stop":
            return self.stop()
        if self.window:
            self.window.present()
            self.web.grab_focus()
        elif self.xid and hasattr(self.host.desktop, "activate"):
            self.host.desktop.activate(self.xid)
        else:
            self.host.views["hub"].window.iconify()
        self.host.rearm = True
        target = self.window or self.process

        def send():
            if target is (self.window or self.process) and self.active(True):
                self.apply(action)
            return False

        if action != "resume":
            GLib.timeout_add(165, send)
        return True

    def apply(self, action):
        if action == "back" and self.web:
            if self.web.can_go_back():
                self.web.go_back()
        elif action == "reload" and self.web:
            self.web.reload()
        elif self.host.desktop.ready and (keys := binding(self.scheme, action)):
            self.host.tap(*keys)

    def input(self, edge, mask, t):
        if edge & 16:
            self.pressed = 16
        elif self.pressed and not mask & 16:
            self.pressed = 0
            self.menu()
            return
        held = mask & (768 | 196608)
        if held != self.held:
            self.held = held
            self.retry = t + 0.4
        elif held and t >= self.retry:
            edge |= held
            self.retry = t + 0.11
        for bit, key in ((1, "Up"), (2, "Down"), (4, "Left"), (8, "Right"), (32, "Return")):
            if edge & mask & bit:
                self.host.tap(key)
        for bit, action in (
            (8192, "back"),
            (32768, "play"),
            (256, "prev"),
            (512, "next"),
            (65536, "down"),
            (131072, "up"),
        ):
            if edge & bit:
                self.apply(action)
