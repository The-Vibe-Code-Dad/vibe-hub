"""Optional playback extras for a dedicated WebKit or Chromium-family session."""

import hashlib
import json
import re
import threading
import time
from urllib.error import HTTPError
from urllib.parse import urlsplit
from urllib.request import build_opener, HTTPRedirectHandler
from engine import UI

ROOT = UI
KEYS = ("sponsor", "chapters", "bttv", "ads", "skipIntro", "dim", "clean", "shorts", "autoNext")
DOMAINS = json.loads((ROOT / "stream-ads.json").read_bytes())


class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self, *args):
        return None


def fetch(url, limit):
    with build_opener(NoRedirect).open(url, timeout=10) as r:
        body = r.read(limit + 1)
        if len(body) > limit:
            raise ValueError("Response too large")
        return body.decode("utf8")


def matches(url, domain):
    parsed = urlsplit(url)
    host = parsed.hostname or ""
    return parsed.scheme == "https" and (host == domain or host.endswith("." + domain))


class Features:
    def __init__(self, path, d):
        self.path = path
        self.options = f = {k: d.get("extras", {}).get(k) is True for k in KEYS}
        f["bttv"] &= matches(d["url"], "twitch.tv")
        f["sponsor"] &= matches(d["url"], "youtube.com")
        self.enabled = any(f.values())
        self.bttv = ""
        self.last = ""
        self.pending = False
        self.refresh = 0

    def prepare(self):
        if not self.options["bttv"]:
            return
        self.path.mkdir(parents=True, exist_ok=True, mode=0o700)
        copy = self.path / "BetterTTV.js"
        if not copy.exists() or time.time() - copy.stat().st_mtime > 86400:
            try:
                body = fetch("https://cdn.betterttv.net/betterttv.js", 8 * 1024 * 1024)
                if len(body) < 10000 or "NightDev" not in body or "BetterTTV" not in body:
                    raise ValueError("Unexpected BetterTTV response.")
                temp = copy.with_suffix(".new")
                temp.write_text(body, encoding="utf8")
                temp.replace(copy)
            except (OSError, ValueError):
                if not copy.exists():
                    raise ValueError("BetterTTV could not load. Retry or turn it off in Media settings.")
        self.bttv = copy.read_text(encoding="utf8")

    def script(self, native):
        config = json.dumps(dict(self.options, native=native))
        return (ROOT / "stream-features.js").read_text(encoding="utf8").strip() + "(" + config + ");"

    def extension(self, browser):
        if browser not in ("Edge", "Brave", "Chromium"):
            if self.enabled:
                raise ValueError("Open this browser without VibeHub extras.")
            return None
        dst = self.path / ("Extras-" + browser)
        if not self.enabled and not dst.exists():
            return None
        dst.mkdir(mode=0o700, exist_ok=True, parents=True)
        manifest = json.loads((ROOT / "stream-manifest.json").read_bytes())
        if not self.options["sponsor"]:
            del manifest["background"], manifest["host_permissions"]
        if not self.options["ads"]:
            del manifest["permissions"], manifest["declarative_net_request"]
        if not self.bttv:
            manifest["content_scripts"].pop()
        rules = [
            dict(
                id=1,
                priority=1,
                action=dict(type="block"),
                condition=dict(requestDomains=DOMAINS, excludedResourceTypes=["main_frame"]),
            )
        ]
        (dst / "rules.json").write_text(json.dumps(rules))
        (dst / "worker.js").write_bytes(
            (ROOT / "stream-worker.js").read_bytes() if self.options["sponsor"] else b""
        )
        (dst / "features.js").write_text(self.script(False) if self.enabled else "", encoding="utf8")
        (dst / "betterttv.js").write_text(self.bttv, encoding="utf8")
        (dst / "manifest.json").write_text(json.dumps(manifest))
        return dst if self.enabled else None

    def attach(self, player, url):
        from gi.repository import WebKit2, GLib

        web = player.web
        if not self.enabled:
            web.load_uri(url)
            return
        manager = web.get_user_content_manager()

        def add(code, allowed):
            manager.add_script(
                WebKit2.UserScript.new(
                    code,
                    WebKit2.UserContentInjectedFrames.TOP_FRAME,
                    WebKit2.UserScriptInjectionTime.END,
                    allowed,
                    None,
                )
            )

        add(self.script(True), ["https://*/*"])
        if self.bttv:
            add(self.bttv, ["https://*.twitch.tv/*"])
        if self.options["sponsor"]:
            GLib.timeout_add(1500, self.check, player, web)
        if not self.options["ads"]:
            web.load_uri(url)
            return
        path = self.path / "filters"
        path.mkdir(exist_ok=True)
        store = WebKit2.UserContentFilterStore.new(str(path))
        rules = [
            {
                "trigger": {
                    "url-filter": r"^https?://([^/]+\.)?" + re.escape(domain) + "[/:]",
                    "resource-type": ["image", "style-sheet", "script", "font", "raw", "media", "popup"],
                },
                "action": {"type": "block"},
            }
            for domain in DOMAINS
        ]

        def ready(obj, res, *_):
            if player.web is not web:
                return
            try:
                manager.add_filter(obj.save_finish(res))
                web.load_uri(url)
            except GLib.Error:
                player.end_note = "The ad filter could not start. Disable it in Media settings and retry."
                player.stop()

        store.save("networks", GLib.Bytes.new(json.dumps(rules).encode()), None, ready, None)

    def check(self, player, web):
        from gi.repository import GLib

        if web is not player.web:
            return False
        url = web.get_uri() or ""
        match = re.search(r"(?:[?&]v=|/(?:shorts|embed|live)/)([a-zA-Z0-9_-]{11})(?:[?&/]|$)", url)
        if not match or not matches(url, "youtube.com"):
            self.last = ""
            return True
        vid = match[1]
        if self.pending or self.last == vid and time.monotonic() < self.refresh:
            return True
        self.pending = True
        self.last = vid

        def finish(data):
            self.pending = False
            self.refresh = time.monotonic() + (300 if data is not None else 60)
            if player.web is web and web.get_uri() == url:
                code = (
                    "window.__vibeSegments?.("
                    + json.dumps(vid)
                    + ","
                    + json.dumps(data, allow_nan=False)
                    + ")"
                )
                web.evaluate_javascript(code, -1, None, None, None, None, None)
            else:
                self.last = ""
            return False

        def worker():
            prefix = hashlib.sha256(vid.encode()).hexdigest()[:4]
            try:
                data = json.loads(
                    fetch(
                        "https://sponsor.ajay.app/api/skipSegments/"
                        + prefix
                        + "?category=sponsor&category=intro&category=outro&category=selfpromo",
                        2000000,
                    )
                )
                if not isinstance(data, list):
                    data = None
                json.dumps(data, allow_nan=False)
            except HTTPError as ex:
                data = [] if ex.code == 404 else None
            except (ValueError, OSError, RecursionError):
                data = None
            GLib.idle_add(finish, data)

        threading.Thread(target=worker, daemon=True).start()
        return True
