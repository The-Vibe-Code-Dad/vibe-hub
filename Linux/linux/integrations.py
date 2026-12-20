"""Player-local connections and fixed, HTTPS-only catalogue routes."""

import hashlib
import json
import os
import re
import shutil
import socket
import struct
import subprocess
import threading
import base64
import uuid
from http.client import HTTPSConnection
from urllib.parse import quote, urlencode, urlsplit
from pathlib import Path
from engine import DATA, VERSION
from extras import _achievements

SITES = {
    "retro": "https://retroachievements.org/settings",
    "discord": "https://discord.com/developers/applications",
    "grid": "https://www.steamgriddb.com/profile/preferences/api",
    "screen": "https://www.screenscraper.fr/webapi2.php",
}
SCREEN = "https://api.screenscraper.fr/api2/"
LIMIT = 12 * 1024 * 1024


def validate(value, pattern):
    if not isinstance(value, str) or not re.fullmatch(pattern, value) or ".." in value:
        raise ValueError("Invalid artwork identifier.")
    return value


def read_url(url, token=""):
    try:
        u = urlsplit(url)
        if u.scheme != "https" or u.port not in (443, None) or u.username is not None:
            raise ValueError()
        headers = {"User-Agent": "VibeHub/" + VERSION}
        if token:
            headers["Authorization"] = "Bearer " + token
        conn = HTTPSConnection(u.hostname, timeout=16)
        try:
            conn.request("GET", u.path + ("?" + u.query if u.query else ""), headers=headers)
            with conn.getresponse() as res:
                if res.status == 404:
                    return b""
                if res.status in (401, 403, 429):
                    raise PermissionError()
                if res.status != 200:
                    raise ValueError()
                data = res.read(LIMIT + 1)
                if len(data) > LIMIT:
                    raise ValueError()
                return data
        finally:
            conn.close()
    except PermissionError:
        raise ValueError(
            "Access denied or rate limit reached. Check credentials or retry later."
        ) from None
    except Exception:
        raise ValueError("Artwork service unavailable. Try again later.") from None


def ss_query(fields):
    dev, password, user, secret = fields
    args = dict(devid=dev, devpassword=password, softname="VibeHub", output="json")
    if user:
        args.update(ssid=user, sspassword=secret)
    return urlencode(args)


def screen_rows(data):
    def label(rows, field, order):
        return next(
            (
                item["text"]
                for key in (*order, None)
                for item in rows
                if (key is None or item.get(field) == key) and item.get("text")
            ),
            "",
        )

    result = []
    for g in data["response"]["jeux"][:25]:
        names = g.get("noms") or []
        system = g.get("systeme") or {}
        result.append(
            dict(
                id=str(g["id"]),
                name=label(names, "region", ["us", "wor", "eu", "ss", "jp"]),
                names=[n.get("text", "") for n in names],
                system=str(system.get("id", "")),
                platform=system.get("text", ""),
                desc=label(g.get("synopsis") or [], "langue", ["en", "fr"]),
                media=[
                    dict(type=m.get("type", ""), region=m.get("region", ""))
                    for m in g.get("medias") or []
                    if m.get("parent", "jeu") in ("jeu", "")
                ],
            )
        )
    return result


def catalogue(cmd, d, credentials):
    term, value = d.get("term", "").strip(), str(d.get("value", ""))
    if len(term) > 256 or any(ord(c) < 32 for c in term):
        raise ValueError("Use a shorter game title.")
    term = quote(term, safe="")
    token = ""
    if cmd == "index":
        url = (
            "https://api.github.com/repos/libretro-thumbnails/"
            + validate(value, r"[a-zA-Z0-9_.-]{2,96}")
            + "/git/trees/master?recursive=1"
        )
    elif cmd == "steam":
        url = "https://store.steampowered.com/api/storesearch/?l=english&cc=US&term=" + term
    elif cmd == "info":
        url = "https://store.steampowered.com/api/appdetails?l=english&appids=" + validate(
            value, "[0-9]{1,12}"
        )
    elif cmd == "screen":
        url = SCREEN + "jeuRecherche.php?" + ss_query(credentials("screen")) + "&recherche=" + term
        if value:
            url += "&systemeid=" + validate(value, "[0-9]{1,12}")
    elif cmd in ("grid", "grids", "heroes", "logos"):
        token = credentials("grid")[0]
        url = "https://www.steamgriddb.com/api/v2/"
        if cmd == "grid":
            url += "search/autocomplete/" + term
        else:
            url += (
                cmd
                + "/game/"
                + validate(value, "[0-9]{1,12}")
                + "?types=static&nsfw=false&humor=false&epilepsy=false&mimes=image%2Fpng,image%2Fjpeg"
            )
            if cmd == "grids":
                url += "&dimensions=600x900"
    else:
        raise ValueError("Unknown catalogue.")
    raw = read_url(url, token)
    if not raw:
        return []
    try:
        j = json.loads(raw)
        if cmd == "index":
            return [
                p[14:-4]
                for x in j["tree"]
                if (p := x["path"]).startswith("Named_Boxarts/") and p.endswith(".png") and len(p) <= 300
            ]
        if cmd == "screen":
            return screen_rows(j)
        if cmd == "steam":
            return j.get("items", [])
        if cmd == "info":
            return j[value].get("data", {})
        return j["data"]
    except Exception:
        raise ValueError("Check your connection and provider credentials.") from None


def image_url(d, credentials):
    url = d["url"]
    if d.get("source") == "libretro":
        repo = validate(d["repo"], r"[a-zA-Z0-9_.-]{2,96}")
        if not re.fullmatch(r"[^/\\\x00-\x1f]{1,296}", url):
            raise ValueError("Invalid cover.")
        return (
            "https://raw.githubusercontent.com/libretro-thumbnails/"
            + repo
            + "/master/Named_Boxarts/"
            + quote(url, safe="")
            + ".png"
        )
    if d.get("source") == "screen":
        validate(url, r"(?i)(box-2D|box-3D|wheel|wheel-hd|fanart|marquee|ss|sstitle)(-[A-Za-z0-9]{1,8})?")
        return (
            SCREEN
            + "mediaJeu.php?"
            + ss_query(credentials("screen"))
            + "&jeuid="
            + validate(str(d["value"]), "[0-9]{1,12}")
            + "&media="
            + url
        )
    u = urlsplit(url)
    if (
        len(url) > 2048
        or u.scheme != "https"
        or not re.fullmatch(
            r"(?:cdn[0-9]*\.steamgriddb\.com|[a-z0-9.-]+\.(?:steamstatic|steamcontent)\.com)", u.netloc
        )
    ):
        raise ValueError("Untrusted image address.")
    return url


def picture_type(data):
    if data.startswith(b"\x89PNG\r\n\x1a\n"):
        ext = "png"
    elif data.startswith(b"\xff\xd8\xff"):
        ext = "jpg"
    else:
        return None
    from gi.repository import GdkPixbuf

    loader = GdkPixbuf.PixbufLoader.new_with_type("jpeg" if ext == "jpg" else ext)
    valid = []

    def sized(loader, w, h):
        valid.append(w >= 32 and h >= 24 and w * h <= 26000000)
        loader.set_size(1, 1)

    loader.connect("size-prepared", sized)
    try:
        loader.write(data)
        loader.close()
    except Exception:
        return None
    return ext if valid == [True] else None


class Presence:
    def __init__(self):
        self.sock = None
        self.lock = threading.Lock()
        self.epoch = 0

    def close(self):
        self.epoch += 1
        if self.sock:
            self.sock.close()
            self.sock = None

    def exchange(self, op, body, nonce=None):
        s = self.sock

        def recv(n):
            buf = b""
            while len(buf) < n:
                block = s.recv(n - len(buf))
                if not block:
                    raise OSError()
                buf += block
            return buf

        def send(code, raw):
            s.sendall(struct.pack("<II", code, len(raw)) + raw)

        send(op, json.dumps(body).encode())
        for _ in range(16):
            code, n = struct.unpack("<II", recv(8))
            if code == 2 or not 0 < n <= 65536:
                raise OSError()
            data = recv(n)
            if code == 3:
                send(4, data)
            elif code == 1:
                j = json.loads(data)
                if j.get("evt") == "ERROR":
                    raise OSError()
                if j.get("nonce") == nonce if nonce else j.get("evt") == "READY":
                    return
        raise OSError()

    def show(self, client, title, platform):
        epoch = self.epoch
        with self.lock:
            try:
                if not self.sock:
                    base = Path(os.environ.get("XDG_RUNTIME_DIR") or "/run/user/" + str(os.getuid()))
                    for folder in (base, base / "app/com.discordapp.Discord", Path("/tmp")):
                        for i in range(10):
                            p = folder / ("discord-ipc-" + str(i))
                            if not p.is_socket() or p.is_symlink() or p.stat().st_uid != os.getuid():
                                continue
                            s = socket.socket(socket.AF_UNIX, socket.SOCK_STREAM)
                            s.settimeout(2)
                            try:
                                s.connect(str(p))
                            except OSError:
                                s.close()
                                continue
                            self.sock = s
                            break
                        if self.sock:
                            break
                    if not self.sock:
                        return "Waiting for Discord desktop"
                    self.exchange(0, dict(v=1, client_id=client))
                if epoch != self.epoch:
                    self.close()
                    return "Off"
                nonce = uuid.uuid4().hex
                self.exchange(
                    1,
                    dict(
                        cmd="SET_ACTIVITY",
                        nonce=nonce,
                        args=dict(
                            pid=os.getpid(), activity=dict(details=title[:95], state=platform[:95])
                        ),
                    ),
                    nonce,
                )
                return "Sharing current game"
            except Exception:
                self.close()
                return "Check Discord and application ID"


class Connections:
    def __init__(self, owner, service):
        self.owner, self.service = owner, service
        self.identity = hashlib.sha256(owner.encode()).hexdigest()
        self.root = DATA / "Connections" / self.identity
        self.consent = self.root / "discord-enabled"
        self.cache = {}
        self.previews = {}
        self.discord = Presence()
        self.closed = False
        self.lock = threading.Lock()

    def close(self):
        self.closed = True
        self.discord.close()
        self.cache.clear()
        self.previews.clear()

    def check(self):
        if self.closed or self.service.owner != self.owner:
            raise ValueError("Player changed.")

    def keyring(self, k, cmd, fields=None):
        tool = shutil.which("secret-tool")
        if not tool:
            raise ValueError(
                "Install libsecret-tools and unlock your desktop keyring to remember this account."
            )
        args = [tool, cmd] + (["--label=VibeHub " + k] if cmd == "store" else [])
        args += ["application", "VibeHub", "profile", self.identity, "provider", k]
        try:
            r = subprocess.run(
                args,
                timeout=35,
                check=True,
                input=json.dumps(fields).encode() if fields else b"",
                stdout=subprocess.PIPE,
                stderr=subprocess.DEVNULL,
            )
            if cmd == "lookup":
                return json.loads(r.stdout)
        except Exception:
            raise ValueError("Unlock your desktop keyring and reconnect this service.") from None

    def credentials(self, k):
        self.check()
        if k not in SITES or not (self.root / k).exists():
            raise ValueError("Connect this service first.")
        if k not in self.cache:
            self.cache[k] = self.keyring(k, "lookup")
        self.check()
        return self.cache[k]

    def status(self):
        flags = [k for k in SITES if (self.root / k).is_file()]
        return dict(
            saved=flags,
            storage="Linux keyring" if shutil.which("secret-tool") else "Requires libsecret-tools",
            sharing="discord" in flags and self.consent.exists(),
            retroUser=self.cache.get("retro", [""])[0],
        )

    def change(self, k, cmd, d):
        if k not in SITES:
            raise ValueError("Unknown provider.")
        self.root.mkdir(parents=True, exist_ok=True, mode=0o700)
        path = self.root / k
        with self.lock:
            self.check()
            if cmd == "put":
                fields = d["fields"]
                n = {"retro": 2, "screen": 4}.get(k, 1)
                if (
                    len(fields) != n
                    or any(
                        not isinstance(f, str) or len(f) > 512 or any(ord(c) < 32 for c in f)
                        for f in fields
                    )
                    or not all(f.strip() for f in fields[: 2 if k == "screen" else n])
                    or k == "screen"
                    and bool(fields[2]) != bool(fields[3])
                    or k == "discord"
                    and not re.fullmatch("[0-9]{16,21}", fields[0])
                ):
                    raise ValueError("Check all required fields.")
                self.keyring(k, "store", fields)
                path.touch(mode=0o600)
                self.cache[k] = fields
            elif path.exists():
                self.keyring(k, "clear")
                path.unlink(missing_ok=True)
                self.cache.pop(k, None)
            if k == "discord":
                self.consent.unlink(missing_ok=True)
                self.discord.close()
        return self.status()

    def run(self, d):
        self.check()
        cmd, k = d["cmd"], d.get("provider")
        if cmd == "status":
            return self.status()
        if cmd in ("put", "forget"):
            return self.change(k, cmd, d)
        if cmd == "site":
            subprocess.Popen(["xdg-open", SITES[k]])
            return True
        if cmd == "share":
            if d.get("enabled") and (self.root / "discord").is_file():
                self.consent.touch(mode=0o600)
            else:
                self.consent.unlink(missing_ok=True)
                self.discord.close()
            return self.status()
        if cmd == "presence":
            if not d.get("title") or not self.status()["sharing"]:
                self.discord.close()
                return "Off"
            client = self.credentials("discord")[0]
            if not self.consent.exists():
                return "Off"
            return self.discord.show(client, d["title"], d["platform"])
        if cmd == "sync":
            user, token = self.credentials("retro")
            return dict(user=user, progress=_achievements(dict(user=user, token=token, raId=d["value"])))
        if cmd == "picture":
            raw = read_url(image_url(d, self.credentials))
            self.check()
            ext = picture_type(raw)
            if not ext:
                return False
            key = uuid.uuid4().hex
            while len(self.previews) >= 4:
                self.previews.pop(next(iter(self.previews)), None)
            self.previews[key] = (raw, ext)
            src = (
                (
                    "data:image/"
                    + ("jpeg" if ext == "jpg" else ext)
                    + ";base64,"
                    + base64.b64encode(raw).decode()
                )
                if d.get("preview")
                else ""
            )
            return dict(src=src, key=key)
        if cmd == "keep":
            entry = self.previews.pop(d["value"], None)
            if not entry:
                raise ValueError("Preview expired. Select the image again.")
            raw, ext = entry
            filename = hashlib.sha256(raw).hexdigest()[:32] + "." + ext
            dest = DATA / "Art" / filename
            allowed = self.service.allowed
            self.check()
            if not dest.exists():
                temp = dest.with_suffix("." + uuid.uuid4().hex + ".tmp")
                try:
                    with temp.open("xb") as out:
                        out.write(raw)
                    temp.replace(dest)
                finally:
                    temp.unlink(missing_ok=True)
            self.check()
            allowed.add(filename)
            return "/media/" + filename
        result = catalogue(cmd, d, self.credentials)
        self.check()
        return result
