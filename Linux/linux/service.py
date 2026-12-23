"""Bridge operations shared by the Linux library, setup and test suite."""

import base64
import emulator_install as emus
from engine import EMULATORS, CAT
import copy
import hashlib
import json
import os
from pathlib import Path
import re
import secrets
import shutil
import shlex
import tempfile
import threading
import time
from urllib.request import urlopen
from urllib.parse import quote
from uuid import uuid4
import zipfile

from engine import (
    DATA,
    DEFAULTS,
    AUDIO,
    IMAGES,
    SYSTEMS,
    Library,
    available,
    folder_map,
    identity,
    link,
    program_rule,
    read,
    runnable,
    scale_arguments,
    scale_retro,
    write,
)

ART = DATA / "Art"
RESUME = DATA / "Resume"


from extras import Cancelled, Extras, save_snapshot
from statecheck import valid


def download(url, limit=12 * 1024 * 1024):
    with urlopen(url, timeout=12) as response:
        data = response.read(limit + 1)
    if len(data) > limit:
        raise ValueError("File too large.")
    return data


def imported(path):
    return "/media/" + path.name


def app_file(path, desktop=False):
    if not ((desktop and path.suffix == ".desktop" and path.is_file()) or runnable(path)):
        raise ValueError("Select a trusted executable. AppImages need execute permission.")
    return str(path)


def pin_digest(value, salt):
    if not isinstance(value, str) or not re.fullmatch("[0-9]{4}", value):
        raise ValueError("Enter a four-digit PIN.")
    digest = hashlib.pbkdf2_hmac("sha256", value.encode("ascii"), salt, 600000, 32)
    return base64.b64encode(digest).decode("ascii")


def profile_lock(player):
    # Authentication data is local to this installation. Never fall back to
    # an older PIN or a previously unlocked copy after a damaged write.
    path = DATA / ("lock-" + identity(player) + ".json")
    if not path.exists() and not path.is_symlink() and not Path(str(path) + ".bak").exists():
        return None
    try:
        lock = json.loads(path.read_bytes())
        if lock["hash"] == "" and lock["salt"] == "":
            return None
        if (
            len(base64.b64decode(lock["hash"], validate=True)) != 32
            or len(base64.b64decode(lock["salt"], validate=True)) != 16
            or any(type(lock[key]) is not int or lock[key] < 0 for key in ("misses", "retryAt"))
        ):
            raise ValueError()
        return lock
    except (OSError, KeyError, TypeError, ValueError):
        raise ValueError("The profile lock needs recovery.") from None


def locked(player):
    try:
        return profile_lock(player) is not None
    except ValueError:
        return True  # Keep other players available at the picker.


class Service(Extras):
    def __init__(self, pick, confirm):
        ART.mkdir(parents=True, exist_ok=True)
        self.pick, self.confirm = pick, confirm
        self.lib = Library({**copy.deepcopy(DEFAULTS), **read("sources", {})})
        if not self.lib.cfg.get("ludusavi"):
            self.lib.cfg["ludusavi"] = shutil.which("ludusavi") or ""
        self.draft = None
        self.pending = []
        self.stop = threading.Event()
        self.links = read("saves", {})
        self.media = {}
        self.connections = None
        self.owner = ""
        self.running = {}
        self.allowed = set()
        self.access = None

    def media_file(self, key):
        if not re.fullmatch(r"[A-Za-z0-9.]+", key):
            return
        p = self.media.get(key) or self.lib.media.get(key) or (ART / key if key in self.allowed else None)
        if p and p.suffix.lower() in AUDIO + IMAGES and p.is_file():
            return p

    def choose_folders(self, c, d, programs=False):
        title = "Choose trusted emulator folders" if programs else "Choose game folders or mounted drives"
        folders = self.pick(title, folder=True, multiple=True)
        known = set(c["programFolders"] if programs else (s["path"] for s in c["sources"]))
        for p in folders:
            path = Path(p).resolve(strict=True)
            if not path.is_dir():
                raise ValueError("Choose a folder.")
            if str(path) in known:
                continue
            if programs:
                c["programFolders"].append(str(path))
            else:
                link(
                    c, path, dict(system=d.get("system", d.get("platform", "")), deep=d.get("deep", True))
                )
            known.add(str(path))

    def install_player(self, d, wizard, progress):
        owner = self.owner
        lib = self.draft if wizard else self.lib
        sys = d.get("system")
        ident = d.get("game")
        only = bool(d.get("overrideOnly"))
        if (
            not owner
            or not lib
            or bool(self.draft) != wizard
            or sys not in lib.offers
            or lib.offers[sys][0] != d.get("key")
        ):
            raise ValueError("Recommendation changed. Scan again.")
        if wizard and not any(g["kind"] == "rom" and g["platform"] == sys for g in lib.games.values()):
            raise ValueError("Review your library first.")
        c = copy.deepcopy(lib.cfg)

        def check():
            if owner != self.owner or self.stop.is_set():
                raise InterruptedError()
            game = lib.games.get(ident)
            if (
                ident
                and (
                    wizard
                    or not game
                    or game["kind"] != "rom"
                    or game["platform"] != sys
                    or not game["online"]
                    or not Path(game["path"]).is_file()
                    or (ident in c["overrides"]) != only
                )
                or only
                and not ident
            ):
                raise ValueError("The game or its settings changed. Try again.")

        check()
        picked = emus.install(EMULATORS, lib.offers[sys][1], CAT["packages"], self.stop, progress)
        if not available(picked):
            raise ValueError("Emulator or core unavailable. Scan again.")
        if only:
            c["overrides"][ident] = picked
        else:
            c["players"][sys] = picked
        updated = copy.copy(lib)
        updated.cfg = c
        updated.apps = list(lib.apps)
        updated.suggestions, updated.offers = {}, {}
        if not any(a["path"] == picked["exe"] for a in updated.apps):
            updated.apps.append(
                dict(path=picked["exe"], title=program_rule(Path(picked["exe"]))["name"], emulator=True)
            )
        updated.recommend()
        check()
        if wizard:
            self.draft = updated
            return updated.wizard(self.pending)
        write(
            "emulators-" + identity(owner),
            {k: c[k] for k in ("players", "overrides", "ludusavi", "thumbnails")},
        )
        self.lib = updated
        return updated.state()

    def match_drives(self, library):
        changed = library.match_drives(self.owner)
        for key in list(self.running):
            before, after = self.lib.games.get(key), library.games.get(key)
            if key in library.drive_aliases or (before and after and before["path"] != after["path"]):
                raise ValueError("Finish playing before changing the game's location.")
        return changed

    def setup(self, d):
        cmd = d["cmd"]
        idx = int(d["index"]) if str(d.get("index", "")).isdigit() else -1
        sys = d.get("system", "")
        if cmd == "start":
            self.draft = Library(copy.deepcopy(self.lib.cfg), self.stop)
            self.pending = []
        if self.draft is None:
            raise ValueError("Open Setup again.")
        draft = self.draft
        c = copy.deepcopy(draft.cfg)
        if cmd in ("skip", "cancel", "finish"):
            if cmd == "finish":
                if self.pending or not draft.suggestions:
                    raise ValueError("Scan and review your library first.")
                c["setupVersion"] = 1
                ready = copy.copy(draft)
                ready.cfg = c
                ready.drive_aliases = {}
                self.match_drives(ready)
                self.save_sources(c)
                self.lib = ready
                self.lib.stop = threading.Event()
            elif cmd == "skip":
                self.lib.cfg["setupVersion"] = 1
                self.save_sources(self.lib.cfg)
            self.draft = None
            return self.lib.state()
        if cmd == "map":
            self.pending = folder_map(self.pick("Import folder map"))
        elif cmd == "ignore":
            self.pending.pop(idx)
        elif cmd == "add":
            self.choose_folders(c, d)
        elif cmd in ("relink", "mapRow"):
            source = self.pending[idx] if cmd == "mapRow" else c["sources"][idx]
            path = self.pick("Choose the folder for " + source.get("path", "your games"), folder=True)
            link(c, path, source, idx if cmd == "relink" else -1)
        elif cmd == "edit":
            c["sources"][idx].update(platform=sys, deep=bool(d["deep"]))
        elif cmd == "remove":
            self.lib.unlink(c, idx, self.owner)
        elif cmd in ("steam", "esde", "shortcuts"):
            c[cmd] = not c[cmd]
        elif cmd in ("steamHome", "esHome", "esRoms"):
            folder = self.pick("Choose library folder", folder=True)
            if cmd == "steamHome" and not (folder / "steamapps/libraryfolders.vdf").is_file():
                raise ValueError("Choose the Steam folder containing steamapps.")
            if cmd == "esHome":
                if not (folder / "settings/es_settings.xml").exists():
                    raise ValueError("Choose the ES-DE folder containing settings.")
                c.update(esOrigin="", esRoms="")
            if cmd == "esRoms" and not c["esOrigin"]:
                c["esOrigin"] = draft.wizard([])["esRoms"]
            c[cmd] = str(folder)
            c["steam" if cmd == "steamHome" else "esde"] = True
        elif cmd == "programs":
            self.choose_folders(c, d, True)
        elif cmd == "removePrograms":
            c["programFolders"].pop(idx)
        elif cmd == "launcher":
            for p in self.pick("Choose trusted programs or .desktop entries", multiple=True):
                if str(p) not in c["launchers"]:
                    c["launchers"].append(app_file(p, True))
        elif cmd == "pin":
            p = draft.apps[idx]["path"]
            if p in c["launchers"]:
                c["launchers"].remove(p)
            else:
                c["launchers"].append(p)
        elif cmd == "unpin":
            c["launchers"].pop(idx)
        elif cmd in ("select", "clear", "custom"):
            self.player(draft, c, sys, d, cmd)
            draft.cfg = c
            draft.recommend()
        if cmd in (
            "apps",
            "programs",
            "shortcuts",
            "launcher",
            "removePrograms",
            "review",
            "add",
            "remove",
            "edit",
            "relink",
            "mapRow",
            "detect",
        ):
            if self.pending and cmd in ("review", "apps"):
                raise ValueError("Link or skip each imported folder.")
            fresh = Library(c, self.stop)
            if cmd == "review":
                fresh.scan()
            else:
                fresh.discover(None if cmd == "detect" else draft)
            if self.stop.is_set():
                raise Cancelled()
            self.draft = fresh
            if cmd == "mapRow":
                self.pending.pop(idx)
        elif cmd in ("steamHome", "esHome", "esRoms"):
            self.draft = Library(c, self.stop)
        else:
            draft.cfg = c
        return self.draft.wizard(self.pending)

    def player(self, lib, c, sys, d, cmd):
        if sys not in SYSTEMS:
            raise ValueError("Choose a platform.")
        if cmd in ("select", "usePlayer"):
            p = next((o["player"] for o in lib.suggestions[sys] if o["key"] == d["key"]), None)
            if not available(p):
                raise ValueError("Program or core unavailable. Scan again.")
            c["players"][sys] = p
        elif cmd == "clear":
            c["players"].pop(sys, None)
        else:
            old = c["players"].get(sys)
            exe = (
                old["exe"]
                if old and cmd == "player" and not d.get("browse")
                else app_file(self.pick("Choose a trusted Linux program"))
            )
            shlex.split(d["args"])
            c["players"][sys] = dict(exe=exe, args=d["args"])

    def update(self, op, d):
        c = copy.deepcopy(self.lib.cfg)
        sys = d.get("system", "")
        if op == "addFolder":
            self.choose_folders(c, d)
        elif op in ("add", "addLauncher"):
            dest = c["launchers" if op == "addLauncher" else "manual"]
            for p in self.pick(
                "Choose trusted programs" if op == "addLauncher" else "Choose games", multiple=True
            ):
                if str(p) not in dest:
                    dest.append(app_file(p, True) if op == "addLauncher" else str(p))
        elif op == "unlink":
            for index, source in enumerate(c["sources"]):
                if source["path"] == d["path"]:
                    self.lib.unlink(c, index, self.owner)
                    break
            for key in ("manual", "launchers"):
                c[key] = [p for p in c[key] if p != d["path"]]
        elif op == "source" and sys in ("steam", "esde"):
            c[sys] = bool(d["v"])
        elif op == "classify" and d["game"] in self.lib.review and sys in SYSTEMS:
            c["labels"][d["game"]] = sys
        elif op in ("player", "usePlayer"):
            if op == "usePlayer" and d.get("game"):
                key = d["game"]
                game = self.lib.games.get(key)
                if (
                    not game
                    or game["kind"] != "rom"
                    or game["platform"] != sys
                    or not game["online"]
                    or not Path(game["path"]).is_file()
                    or (key in c["overrides"]) != bool(d.get("overrideOnly"))
                ):
                    raise ValueError("The game or its settings changed. Check the title and try again.")
                choice = next(
                    (o for o in self.lib.suggestions.get(sys, []) if o["key"] == d["key"]), None
                )
                if not choice or not choice["installed"] or not available(choice["player"]):
                    raise ValueError("Rescan to check for available emulators.")
                if d.get("overrideOnly"):
                    c["overrides"][key] = choice["player"]
                else:
                    c["players"][sys] = choice["player"]
                self.save_sources(c)
                self.lib.cfg = c
                for o in self.lib.suggestions[sys]:
                    o["current"] = bool(o.get("player") and o["player"] == c["players"].get(sys))
                return self.lib.state()
            self.player(self.lib, c, sys, d, op)
        lib = Library(c).scan()
        changed = self.match_drives(lib)
        if op != "scan" or changed:
            self.save_sources(c)
        self.lib = lib
        return lib.state()

    def profiles(self):
        data = read("profiles")
        if not data and not any(
            (DATA / name).exists() for name in ("profiles.json", "profiles.json.bak")
        ):
            data = dict(
                current="", players=[dict(id=str(uuid4()), name="Player 1", color="#c3a0ff", face=0)]
            )
            write("profiles", data)
        if (
            not data
            or not data.get("players")
            or len(set(x["id"] for x in data["players"])) != len(data["players"])
        ):
            raise ValueError("Recover the player list before continuing.")
        return data

    def roster(self):
        return [
            dict(
                id=p["id"],
                name=p["name"],
                color=p.get("color"),
                face=p.get("face", i % 8),
                locked=locked(p["id"]),
            )
            for i, p in enumerate(self.profiles()["players"])
        ]

    def unlock_profile(self, d):
        self.access = None
        key, intent = d.get("player"), d.get("intent")
        if intent not in ("open", "edit") or not any(p["id"] == key for p in self.profiles()["players"]):
            raise ValueError("Choose a player.")
        lock = profile_lock(key)
        if lock:
            now = int(time.time())
            if lock["retryAt"] > now:
                raise ValueError(f"Try again in {lock['retryAt'] - now} seconds.")
            digest = pin_digest(d.get("pin"), base64.b64decode(lock["salt"]))
            if not secrets.compare_digest(digest, lock["hash"]):
                misses = lock["misses"] + 1
                delay = min(300, max(0, 30 * (misses - 4)))
                write(
                    "lock-" + identity(key),
                    dict(lock, misses=misses, retryAt=now + delay if delay else 0),
                )
                if delay:
                    raise ValueError(f"Too many attempts. Try again in {delay} seconds.")
                raise ValueError("Incorrect PIN. Try again.")
            if lock["misses"]:
                write("lock-" + identity(key), dict(lock, misses=0, retryAt=0))
        token = secrets.token_hex(16)
        self.access = (key, intent, token, time.monotonic() + 300)
        return token

    def authorize(self, d, intent):
        key = d.get("player")
        if key == "" and intent == "edit":
            return
        if not any(p["id"] == key for p in self.profiles()["players"]):
            raise ValueError("Choose a player.")
        if profile_lock(key):
            grant = self.access
            if not grant or grant[:3] != (key, intent, d.get("ticket")) or time.monotonic() >= grant[3]:
                raise ValueError("Unlock this player again from the picker.")

    def enter_profile(self, d):
        self.authorize(d, "open")
        return self.activate(d["player"])

    def edit_profile(self, d):
        self.authorize(d, "edit")
        data = self.profiles()
        rows = data["players"]
        key = d["player"]
        name = d["name"].strip()
        if (
            not 1 <= len(name) <= 26
            or not name.isprintable()
            or type(d["face"]) is not int
            or d["face"] not in range(8)
            or not re.fullmatch("#[0-9a-fA-F]{6}", d["color"])
            or any(p["name"].casefold() == name.casefold() and p["id"] != key for p in rows)
        ):
            raise ValueError("Choose a unique name and avatar.")
        if key:
            row = next(p for p in rows if p["id"] == key)
        else:
            row = dict(id=str(uuid4()))
            rows.append(row)
        if d.get("newPin") is not None:
            value = d["newPin"]
            salt = b"" if value == "" else secrets.token_bytes(16)
            digest = pin_digest(value, salt) if salt else ""
            write(
                "lock-" + identity(row["id"]),
                dict(salt=base64.b64encode(salt).decode("ascii"), hash=digest, misses=0, retryAt=0),
            )
        self.access = None
        row.update(name=name, color=d["color"], face=d["face"])
        write("profiles", data)
        return dict(id=row["id"], roster=self.roster())

    def current(self):
        book = self.profiles()
        return next(p for p in book["players"] if p["id"] == self.owner == book["current"])

    def activate(self, who):
        self.access = None
        book = self.profiles()
        if who:
            row = next(p for p in book["players"] if p["id"] == who)
            cfg = {
                **copy.deepcopy(DEFAULTS),
                **read("sources", {}),
                **read("emulators-" + identity(who), {}),
            }
            if not cfg["ludusavi"]:
                cfg["ludusavi"] = shutil.which("ludusavi") or ""
            self.lib = Library(cfg).scan()
            if self.lib.match_drives(who):
                # Sign-in must not publish this player's emulator preferences.
                shared = read("sources", {})
                for key in ("driveLinks", "missingGames"):
                    if key in cfg:
                        shared[key] = cfg[key]
                write("sources", shared)
            result = dict(
                players=dict(current=who, players=[row]),
                library=self.lib.state(),
                launcherLabels=read("launcher-labels-" + identity(who), {}),
            )
        else:
            self.lib = Library(copy.deepcopy(DEFAULTS))
            result = True
        book["current"] = who
        write("profiles", book)
        from integrations import Connections

        if getattr(self, "connections", None):
            self.connections.close()
        self.connections = Connections(who, self) if who else None
        self.owner = who
        self.media.clear()
        self.allowed = self.art_keys(row) if who else set()
        return result

    def save_sources(self, cfg):
        saved = copy.deepcopy(cfg)
        if self.owner:
            old = {**DEFAULTS, **read("sources", {})}
            keys = ("players", "overrides", "ludusavi", "thumbnails")
            write("emulators-" + identity(self.owner), {k: cfg[k] for k in keys})
            saved.update({k: old[k] for k in keys})
        write("sources", saved)

    def save_profile(self, row, undo=False):
        book = self.profiles()
        if not self.owner or book["current"] != self.owner or row["id"] != self.owner:
            raise ValueError("Select your player first.")
        old = next(p for p in book["players"] if p["id"] == self.owner)
        if undo:
            write("before-restore-" + identity(self.owner), old)
        updated = dict(row, name=old["name"], face=old.get("face", row.get("face", 0)))
        for key in ("pin", "newPin", "locked", "ticket", "lock", "linkedPaths", "emulators"):
            updated.pop(key, None)
        updated["log"] = [x for x in updated.get("log", []) if x.get("owner", self.owner) == self.owner]
        book["players"][book["players"].index(old)] = updated
        write("profiles", book)
        return dict(current=self.owner, players=[updated])

    @staticmethod
    def art_keys(p):
        return set(re.findall(r"/media/([a-f0-9]{32}\.[a-z0-9]{2,4})\b", json.dumps(p)))

    def backup(self, restore):
        player = self.current()
        if not restore:
            dest = Path(self.pick("Export this player", save="Vibe player.zip"))
            # Replace only after closing the archive on the destination filesystem.
            with tempfile.TemporaryDirectory(dir=dest.parent) as staging:
                pending = Path(staging) / "player.zip"
                with zipfile.ZipFile(pending, "x", compression=zipfile.ZIP_DEFLATED) as archive:
                    archive.writestr(
                        "profiles.json", json.dumps(dict(current=self.owner, players=[player]))
                    )
                    for key in self.art_keys(player):
                        f = ART / key
                        if key in self.allowed and f.is_file() and not f.is_symlink():
                            archive.write(f, "Art/" + key)
                os.replace(pending, dest)
            return True
        with zipfile.ZipFile(self.pick("Restore this player")) as z:
            names = z.namelist()
            if "profiles.json" not in names or len(set(names)) != len(names):
                raise ValueError("Invalid player backup.")
            if (
                z.getinfo("profiles.json").file_size > 60000000
                or sum(x.file_size for x in z.infolist()) > 512 * 1024**2
            ):
                raise ValueError("Backup too large.")
            book = json.loads(z.read("profiles.json"))
            rows = book.get("players") if isinstance(book, dict) else None
            if (
                not isinstance(rows, list)
                or not rows
                or any(
                    not isinstance(p, dict) or not isinstance(p.get("id"), str) or not p["id"]
                    for p in rows
                )
                or len({p["id"] for p in rows}) != len(rows)
            ):
                raise ValueError("Invalid player backup.")
            row = next((p for p in rows if p["id"] == self.owner), None)
            if (
                not row
                and len(rows) == 1
                and not any(p["id"] == rows[0]["id"] for p in self.profiles()["players"])
            ):
                row = rows[0]
            if (
                not row
                or not isinstance(row.get("name"), str)
                or not row["name"]
                or not row["name"].isprintable()
            ):
                raise ValueError("Choose a backup for this player.")
            log = row.get("log", [])
            if not isinstance(log, list) or not all(isinstance(record, dict) for record in log):
                raise ValueError("Invalid player history.")
            if not self.confirm(
                f"Restore activity, preferences and media from {row['name']} into {player['name']}? "
                "Saves, links, emulator settings and PIN stay unchanged. "
                "You can undo this in Add-ons & recovery."
            ):
                return None
            row["log"] = [
                dict(record, owner=self.owner)
                for record in log
                if record.get("owner", row["id"]) == row["id"]
            ]
            row["id"] = self.owner
            media = self.art_keys(row)
            for item in z.infolist():
                p = Path(item.filename)
                if (
                    item.filename == "Art/" + p.name
                    and p.name in media
                    and p.suffix in AUDIO + IMAGES
                    and not (ART / p.name).exists()
                ):
                    content = z.read(item)
                    with (ART / p.name).open("xb") as output:
                        output.write(content)
            result = self.save_profile(row, True)
            self.allowed = media
            return result

    def assets(self, op, d):
        if op == "exportFolders":
            dest = self.pick("Export game folder map", save="Game folders.vibefolders")
            dest.write_text(json.dumps(dict(version=1, folders=self.lib.cfg["sources"]), indent=2))
            return True
        if op in ("backup", "restore"):
            return self.backup(op == "restore")
        if op in ("art", "music", "shots"):
            files = self.pick(
                "Choose audio" if op == "music" else "Choose artwork", multiple=op == "shots"
            )
            out = []
            for p in files if isinstance(files, list) else [files]:
                if p.suffix.lower() not in (AUDIO if op == "music" else IMAGES):
                    raise ValueError("Unsupported media format.")
                target = ART / (uuid4().hex + p.suffix.lower())
                shutil.copyfile(p, target)
                self.allowed.add(target.name)
                out.append(imported(target))
            return out
        if op == "searchArt":
            records = json.loads(
                download(
                    "https://store.steampowered.com/api/storesearch/?l=english&cc=US&term="
                    + quote(d["title"])
                )
            )
            return [dict(id=str(a["id"]), name=a["name"]) for a in records.get("items", [])[:8]]
        if op == "getArt" and str(d["game"]).isdigit():
            key = str(d["game"])
            info = json.loads(
                download("https://store.steampowered.com/api/appdetails?l=english&appids=" + key)
            )[key]["data"]
            url = info["header_image"]
            if not re.match(r"https://[\w.-]+\.(steamstatic|steamcontent)\.com/", url):
                raise ValueError("Artwork unavailable.")
            dest = ART / (uuid4().hex + ".jpg")
            dest.write_bytes(download(url))
            self.allowed.add(dest.name)
            return dict(art=imported(dest), desc=info.get("short_description", ""))
        raise ValueError("Unsupported action.")

    def slot(self, owner, key):
        return RESUME / identity(owner) / identity(key)

    def save_link(self, d):
        k = identity((d["owner"], d["game"]))
        if d.get("clear"):
            self.links.pop(k, None)
        else:
            path = self.pick("Link a game save or state")
            if not save_snapshot(path, d["owner"], d["game"]):
                raise ValueError("Select your own save.")
            self.links[k] = str(path)
        write("saves", self.links)
        return True

    def metadata(self, owner, key, capture=True):
        game = self.lib.games[key]
        p = Path(game["path"])
        slot = self.slot(owner, key)
        linked = self.links.get(identity((owner, key)))
        if linked and not save_snapshot(Path(linked), owner, key):
            linked = None
        info = dict(linked=bool(linked))
        player = self.lib.player_for(game) or {}
        app = Path(player.get("exe", "")).name.lower()
        dirs = [slot]
        private = slot / (p.stem + ".state.auto")

        def usable(path):
            return path.is_file() and not path.is_symlink() and path.stat().st_size > 0

        own = app.startswith("retroarch") and usable(private)
        if own:
            files = [private]
        elif linked:
            files = [Path(linked)] if Path(linked).is_file() else []
        else:
            files = [
                x
                for root in dirs
                if root.is_dir()
                for x in root.iterdir()
                if x.is_file()
                and x.name.startswith(p.stem + ".")
                and re.fullmatch(
                    r"sav|save|srm|state(\.auto|\d*)|dsv|s\d\d|gci", x.name[len(p.stem) + 1 :], re.I
                )
            ]
        files = [f for f in files if usable(f)]
        if files:
            newest = max(files, key=lambda f: f.stat().st_mtime)
            mode = (
                "retro"
                if app.startswith("retroarch") and re.search(r"\.state(\.auto|\d*)$", newest.name)
                else "dolphin"
                if app.startswith("dolphin") and re.search(r"\.s\d\d$", newest.name)
                else "game"
            )
            stamp = slot / "core.id"
            info.update(
                shared=not own and mode != "game",
                incompatible=own and stamp.exists() and stamp.read_text() != self.fingerprint(player),
            )
            info.update(file=str(newest), save=int(newest.stat().st_mtime * 1000), mode=mode)
            for pic in [
                Path(str(newest) + ".png"),
                newest.with_suffix(".png"),
                Path(str(newest) + ".jpg"),
            ]:
                if pic.is_file():
                    info["image"] = self.lib.asset(pic)
                    break
            if not info.get("image") and newest.stat().st_size < 32 * 1024**2:
                raw = newest.read_bytes()
                if raw.startswith(b"PK") and zipfile.is_zipfile(newest):
                    with zipfile.ZipFile(newest) as archive:
                        thumb = next(
                            (
                                x
                                for x in archive.infolist()
                                if x.filename.lower().endswith(".png") and x.file_size < 5_000_000
                            ),
                            None,
                        )
                        if thumb:
                            raw = archive.read(thumb)
                start = raw.find(b"\x89PNG\r\n\x1a\n")
                end = raw.find(b"IEND\xaeB\x60\x82", max(0, start))
                if 0 <= start < end and end - start < 5_000_000:
                    slot.mkdir(parents=True, exist_ok=True)
                    pic = slot / "embedded.png"
                    pic.write_bytes(raw[start : end + 8])
                    info["image"] = self.lib.asset(pic)
        pic = slot / "preview.jpg"
        if capture and not info.get("image") and pic.is_file():
            token = identity(str(pic) + str(pic.stat().st_mtime_ns)) + ".jpg"
            self.media[token] = pic
            info.update(image="/media/" + token, capture=True)
        return info

    @staticmethod
    def fingerprint(player):
        file = Path(player["exe"])
        args = shlex.split(player["args"])
        for flag in ("-L", "--libretro"):
            if flag in args and args.index(flag) + 1 < len(args):
                file = file.parent / args[args.index(flag) + 1]
        return identity((player["exe"], player["args"], file.stat().st_mtime_ns if file.is_file() else 0))

    def checkpoint_args(self, d, display=(0, 0)):
        owner, key = d["owner"], d["game"]
        game = self.lib.games[key]
        player = self.lib.player_for(game)
        exe = Path(player["exe"]).name.lower()
        enabled = not d.get("hardcore") and d.get("autoState", True)
        save = self.metadata(owner, key) if enabled and d.get("resume") else {}
        if save.get("shared") and d.get("approved") != save["save"]:
            raise ValueError("Review the linked state first.")
        upscale = d.get("emulatorUpscaling", True)
        target = d.get("upscaleTarget")
        height = int(target) if upscale and target in ("720", "1080", "1440", "2160") else 0
        if exe.startswith("dolphin"):
            home = RESUME / identity(owner) / "Dolphin"
            home.mkdir(parents=True, exist_ok=True)
            extra = scale_arguments(player, height) if upscale else []
            return (
                ["--user=" + str(home)]
                + (["--save_state=" + save["file"]] if save.get("mode") == "dolphin" else [])
                + extra
            )
        if not exe.startswith("retroarch"):
            return scale_arguments(player, height, game["platform"]) if upscale else []
        slot = self.slot(owner, key)
        slot.mkdir(parents=True, exist_ok=True)
        dest = slot / (Path(game["path"]).stem + ".state.auto")
        stamp = slot / "core.id"
        token = self.fingerprint(player)
        load = save.get("mode") == "retro"

        def copy_verified(src, target, approved=None):
            temp = target.with_name(uuid4().hex + ".tmp")
            try:
                shutil.copyfile(src, temp)
                if not valid(temp):
                    raise ValueError(
                        "Unknown or damaged state. Use a recovery copy or disable Hub checkpoints."
                    )
                if not temp.stat().st_size or (
                    approved is not None
                    and (
                        int(src.stat().st_mtime * 1000) != approved
                        or target.exists()
                        and target.stat().st_size
                    )
                ):
                    raise ValueError("State changed. Refresh before importing.")
                temp.replace(target)
            finally:
                temp.unlink(missing_ok=True)

        if dest.is_symlink():
            raise ValueError("Invalid checkpoint path.")
        if enabled and dest.exists() and dest.stat().st_size:
            if stamp.exists() and stamp.read_text() != token:
                raise ValueError("Core or version changed. Use the original core or disable checkpoints.")
            copy_verified(dest, Path(str(dest) + ".previous"))
        elif load:
            copy_verified(Path(save["file"]), dest, save["save"])
        if enabled:
            tmp = slot / "core.tmp"
            tmp.write_text(token)
            tmp.replace(stamp)
        override = slot / "vibe.cfg"
        override.write_text(
            'stdin_cmd_enable = "true"\nstate_slot = "-1"\nsavestate_auto_index = "false"\ninput_save_state = "f2"\nconfig_save_on_exit = "false"\nsavestates_in_content_dir = "false"\nsavestate_directory = "'
            + str(slot)
            + '"\nsort_savestates_enable = "false"\nsort_savestates_by_content_enable = "false"\nhistory_list_enable = "false"\nsavestate_auto_save = "'
            + str(enabled).lower()
            + '"\nsavestate_auto_load = "'
            + str(load).lower()
            + '"\npause_nonactive = "true"\n'
        )
        with override.open("a") as cfg:
            cfg.write(
                'savefile_directory = "'
                + str(slot)
                + '"\nsort_savefiles_enable = "false"\nsort_savefiles_by_content_enable = "false"\nsavefiles_in_content_dir = "false"\n'
            )
            supported = (program_rule(Path(player["exe"])) or {}).get("name") == "RetroArch"
            shader = scale_retro(player, slot, display, cfg, height) if upscale and supported else []
        return ["--appendconfig", str(override)] + shader
