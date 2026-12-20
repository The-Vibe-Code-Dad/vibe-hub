"""WebKitGTK local asset scheme and restricted bridge to the desktop host."""

import json
from urllib.parse import urlsplit
from gi.repository import Gdk, Gio, GLib, Gtk, WebKit2
from engine import UI, HERE
from controls import WAYLAND

TYPES = {
    "html": "text/html; charset=utf-8",
    "js": "text/javascript; charset=utf-8",
    "css": "text/css; charset=utf-8",
    "woff2": "font/woff2",
    "svg": "image/svg+xml",
    "webp": "image/webp",
    "gif": "image/gif",
    "png": "image/png",
    "jpg": "image/jpeg",
    "jpeg": "image/jpeg",
    "bmp": "image/bmp",
    "mp3": "audio/mpeg",
    "ogg": "audio/ogg",
    "wav": "audio/wav",
    "m4a": "audio/mp4",
}
ORIGIN = "vibe://local"
LABELS = {
    "https://assets.vibe.local": ORIGIN,
    "Check Windows shortcuts": "Check installed commands",
    "check Windows shortcuts": "check installed commands",
    "Look for known apps on the desktop and in the Start menu.": "Look for known Linux programs on your PATH.",
    "Windows app or shortcut": "Linux program, AppImage or .desktop entry",
    "Windows picker": "Linux folder picker",
    "Windows may outline the captured window.": "Window previews use X11. Wayland uses save images and game art.",
    "Start with Windows": "Start at sign-in",
    "Open on a controller click in a text field. Mouse clicks stay separate.": "X11 opens verified text fields. Use the keyboard shortcut on Wayland or when the field cannot be verified.",
    "with Windows": "at sign-in",
    "control Windows": "control your desktop",
    "Xbox or XInput": "compatible SDL",
    "Start menu": "Applications",
    "system tray": "background",
    "Windows": "Linux",
    "split('\\\\').pop()": "split('/').pop()",
    "a.toLowerCase()===b.toLowerCase()": "a===b",
}


def content(path):
    raw = path.read_bytes()
    if path.suffix not in (".js", ".html") or path.name == "icons.js":
        return raw
    text = raw.decode("utf-8-sig")
    for a, b in LABELS.items():
        text = text.replace(a, b)
    if path.name == "system.js":
        text = (
            "window.wayland="
            + json.dumps(WAYLAND)
            + ";\n"
            + (HERE / "bridge.js").read_text()
            + "\n"
            + text
        )
    return text.encode()


def configure(service):
    context = WebKit2.WebContext.get_default()

    def serve(req):
        try:
            uri = urlsplit(req.get_uri())
            name = uri.path.lstrip("/")
            suffix = name.rsplit(".", 1)[-1]
            if uri.netloc != "local" or ".." in name or suffix not in TYPES:
                raise ValueError()
            if name.startswith("media/"):
                path = service.media_file(name[6:])
                if not path:
                    raise ValueError()
            else:
                path = (UI / name).resolve()
                if not path.is_relative_to(UI):
                    raise ValueError()
            raw = content(path)
            mime = TYPES[suffix]
        except (ValueError, OSError):
            raw, mime = b"", "text/plain"
        req.finish(Gio.MemoryInputStream.new_from_bytes(GLib.Bytes.new(raw)), len(raw), mime)

    context.register_uri_scheme("vibe", serve)
    sec = context.get_security_manager()
    sec.register_uri_scheme_as_secure("vibe")
    sec.register_uri_scheme_as_cors_enabled("vibe")


class View:
    def __init__(self, host, role):
        self.role = role
        self.host = host
        self.window = Gtk.ApplicationWindow(application=host)
        self.window.set_title("VibeHub" if role == "hub" else "Vibe Pad")
        self.window.set_default_size(*((1180, 740) if role == "hub" else (820, 740)))
        self.window.set_position(Gtk.WindowPosition.CENTER)
        self.window.connect("delete-event", lambda *_: host.close_view(role) or True)
        if role == "hub":
            self.window.connect("window-state-event", self.window_state)
        self.url = ORIGIN + "/" + role + ".html"
        manager = WebKit2.UserContentManager()
        manager.connect("script-message-received::vibe", self.message)
        manager.register_script_message_handler("vibe")
        self.web = WebKit2.WebView.new_with_user_content_manager(manager)
        self.web.get_settings().set_enable_developer_extras(False)
        self.web.connect("decide-policy", self.policy)
        self.web.connect("context-menu", lambda *_: True)
        self.window.add(self.web)
        self.document = 0
        self.ready = False
        self.web.connect("load-changed", self.page_load)
        self.web.load_uri(self.url)

    def page_load(self, view, event):
        if event == WebKit2.LoadEvent.STARTED:
            self.document += 1
            self.ready = False

    def window_state(self, window, event):
        flag = Gdk.WindowState.ICONIFIED
        if event.changed_mask & flag and not event.new_window_state & flag and self.host.service.owner:
            self.send(reopened=True)
        return False

    def policy(self, view, decision, kind):
        if kind == WebKit2.PolicyDecisionType.NEW_WINDOW_ACTION or (
            kind == WebKit2.PolicyDecisionType.NAVIGATION_ACTION
            and decision.get_navigation_action().get_request().get_uri() != self.url
        ):
            decision.ignore()
            return True
        return False

    def message(self, manager, result):
        if self.web.get_uri() != self.url:
            return
        msg = json.loads(result.get_js_value().to_string())
        self.ready = True
        self.host.request(self, msg)

    def js(self, script):
        if self.ready:
            self.web.evaluate_javascript(script, -1, None, None, None, None, None)

    def send(self, **data):
        self.js("deliver(" + json.dumps(data) + ")")

    def open(self, full=False):
        self.window.show_all()
        if full:
            self.window.fullscreen()
        self.window.deiconify()
        self.window.present()
        self.web.grab_focus()
