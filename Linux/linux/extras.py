"""Opt-in add-ons for the Linux Hub. All paths come from the native picker."""

from contextlib import closing
import copy
from http.client import HTTPSConnection
import json
import os
import re
import shlex
import shutil
import stat
import subprocess
import threading
import time
from urllib.parse import urlencode
from uuid import uuid4
import zipfile

from engine import DATA, identity, read, Library, available, runnable


class Cancelled(Exception):
    pass


_backup_gate = threading.Lock()
_save_type = re.compile(
    r"\.(?:sav[0-9]?|save|srm|dsv|gci|mem|mcr|rtc|SaveGame|s\d\d|state(?:\d+|\.auto(?:\.previous|\.handoff)?)?)\Z",
    re.I,
)
_save_path = re.compile(r"(?:States|Manual)/[a-zA-Z0-9_-]+/[^/\\:\0]+")
_max_files, _max_bytes = 10000, 8 * 1024**3


def _backup_name(d, game):
    title = (d.get("backupTitle") or "").strip() or game["name"]
    if (
        not title
        or len(title) > 300
        or title.startswith("-")
        or re.search(r"[\x00-\x1f\x7f-\x9f]", title)
    ):
        raise ValueError("Enter a Ludusavi game title.")
    return title


_tool_error = "Open Ludusavi, update its game list and check the backup folder. Then retry."
_no_files = "No non-empty saves found. Save in the game, then check the title and save paths in Ludusavi."


def _backup_report(raw, code, preview):
    # Never forward raw CLI text. It can contain usernames, full paths and diagnostics.
    try:
        if len(raw) > 8_000_000:
            return None, _tool_error
        report = json.loads(raw)
        errors = report.get("errors") or {}
        if errors.get("unknownGames"):
            return (
                None,
                "Game not found. Update Ludusavi's game list, then enter its exact title or add a custom game.",
            )
        if code or errors:
            return None, _tool_error
        summary, games = report["overall"], report["games"]
        if type(summary["processedGames"]) is not int or type(summary["processedBytes"]) is not int:
            return None, _tool_error
        if not games or not summary["processedGames"] or not summary["processedBytes"]:
            return None, _no_files
        if len(games) != 1 or summary["processedGames"] != 1:
            return None, _tool_error
        game = next(iter(games.values()))
        if game["decision"] != "Processed":
            return None, _no_files
        names, count, size = [], 0, 0
        for path, info in game["files"].items():
            if info.get("failed"):
                return None, _tool_error
            if info.get("ignored") or info.get("change") == "Removed" or not info.get("bytes"):
                continue
            if (
                info["change"] not in ("New", "Different", "Same")
                or type(info["bytes"]) is not int
                or info["bytes"] < 0
            ):
                return None, _tool_error
            count += 1
            size += info["bytes"]
            if preview and len(names) < 50:
                name = path.replace("\\", "/").split("/")[-1]
                names.append(re.sub(r"[\x00-\x1f\x7f-\x9f]", " ", name)[:160])
        if not count:
            return None, _no_files
        if size != summary["processedBytes"] or game["change"] not in ("New", "Different", "Same"):
            return None, _tool_error
        files = f"{count} file{'s' if count != 1 else ''} ({size} byte{'s' if size != 1 else ''})"
        if game["change"] == "Same":
            message = "Already backed up · " + files + "."
        elif preview:
            message = "Preview · " + files
        else:
            message = "Backed up " + files + "."
        if preview and count > len(names):
            names.append(f"… and {count - len(names)} more")
        return "\n".join([message, *names]), None
    except (ValueError, TypeError, KeyError, AttributeError, RecursionError):
        return None, _tool_error


def _progress(result, token):
    def awarded(date):
        return isinstance(date, str) and bool(date.strip())

    def title(row):
        value = row.get("Title")
        return value.replace(token, "[hidden]")[:200] if isinstance(value, str) else ""

    rows = result.get("Achievements") or {}
    items = []
    for row in rows.values() if isinstance(rows, dict) else rows:
        if not isinstance(row, dict) or not (label := title(row)):
            continue
        hard = awarded(row.get("DateEarnedHardcore"))
        items.append(
            dict(
                title=label,
                points=int(row.get("Points") or 0),
                earned=hard or awarded(row.get("DateEarned")),
                hard=hard,
            )
        )
        if len(items) == 500:
            break
    return dict(
        title=title(result),
        total=int(result["NumAchievements"]),
        normal=int(result["NumAwardedToUser"]),
        hard=int(result["NumAwardedToUserHardcore"]),
        items=items,
    )


def _achievements(d):
    game_id = str(d.get("raId", ""))
    user, token = d.get("user"), d.get("token")
    if not re.fullmatch(r"[1-9][0-9]{0,9}", game_id) or not user or not token:
        raise ValueError("Enter the game ID, username and Web API key.")
    try:
        # One HTTPS request only. Never follow redirects with the key or log the URL.
        query = urlencode({"g": game_id, "u": user, "y": token})
        with closing(HTTPSConnection("retroachievements.org", timeout=18)) as conn:
            conn.request("GET", "/API/API_GetGameInfoAndUserProgress.php?" + query)
            with conn.getresponse() as response:
                if response.status != 200:
                    raise ValueError()
                data = response.read(8_000_001)
        if len(data) > 8_000_000:
            raise ValueError()
        return _progress(json.loads(data), token)
    except Exception:
        raise ValueError(
            "Unable to retrieve RetroAchievements progress. Check connection, username, Web API key and game ID."
        ) from None


def _hash_dirs(folder):
    if folder.is_dir() and not folder.is_symlink():
        for child in folder.iterdir():
            if re.fullmatch(r"[A-F0-9]+", child.name) and not child.is_symlink() and child.is_dir():
                yield child


def _valid_save(name):
    return bool(_save_path.fullmatch(name) and _save_type.search(name))


def save_snapshot(path, owner, game=None, stream=None):
    """Accept plain local files. Under Hub data, only this player's slots qualify."""
    try:
        if not owner or not path.is_absolute() or path.resolve(strict=True) != path:
            return None
        managed = (DATA / "Resume").resolve()
        if path.is_relative_to(DATA.resolve()) or path.is_relative_to(managed):
            parts = path.relative_to(managed / identity(owner)).parts
            if len(parts) < 2 or (
                parts[0] != "Dolphin"
                and not (
                    re.fullmatch("[0-9A-F]{20}", parts[0])
                    and (game is None or parts[0] == identity(game))
                )
            ):
                return None
        info = path.stat()
        if stream:
            opened = os.fstat(stream.fileno())
            if not os.path.samestat(info, opened):
                return None
            info = opened
        if stat.S_ISREG(info.st_mode) and info.st_nlink == 1 and info.st_size:
            return info.st_dev, info.st_ino, info.st_size, info.st_mtime_ns
    except (OSError, ValueError, RuntimeError):
        return None


class Extras:
    def backup_job(self, d, g):
        tool = self.lib.cfg.get("ludusavi")
        if d.get("automatic") is True and tool and g["kind"] != "app":
            return tool, _backup_name(d, g)
        return None

    def ludusavi(self, tool, title, preview):
        if not runnable(tool):
            raise ValueError("Choose Ludusavi in Add-ons first.")
        args = [
            tool,
            "--no-manifest-update",
            "backup",
            "--no-cloud-sync",
            "--api",
            "--preview" if preview else "--force",
            "--",
            title,
        ]
        try:
            with _backup_gate:
                proc = subprocess.run(
                    args,
                    stdout=subprocess.PIPE,
                    stderr=subprocess.DEVNULL,
                    stdin=subprocess.DEVNULL,
                    encoding="utf-8",
                    errors="replace",
                )
        except OSError:
            raise ValueError("Could not start Ludusavi. Check the executable in Add-ons.") from None
        message, error = _backup_report(proc.stdout, proc.returncode, preview)
        if error:
            raise ValueError(error)
        return message

    def _export_saves(self):
        player = self.current()["name"]
        files, skipped, seen = [], [], set()

        def include(path, prefix):
            if path in seen:
                return
            seen.add(path)
            name = prefix + "/" + path.name
            snap = save_snapshot(path, self.owner) if _valid_save(name) else None
            if snap:
                files.append((path, name, snap))
            else:
                skipped.append(path.name)

        folder = DATA / "Resume" / identity(self.owner)
        for game in _hash_dirs(folder):
            for path in game.iterdir():
                if _save_type.search(path.name):
                    include(path, "States/" + folder.name + "-" + game.name)
        try:
            manual = self.pick("Include additional saves or Cancel for Hub states only", multiple=True)
        except Cancelled:
            manual = []
        for path in manual:
            include(path, "Manual/" + str(len(files)))

        omitted = (
            (
                "\nSkipped "
                + str(len(skipped))
                + " unavailable, unsupported or unverified files.\n"
                + "\n".join(skipped[:10])
                + ("\n…" if len(skipped) > 10 else "")
            )
            if skipped
            else ""
        )
        if not files:
            raise ValueError("No eligible saves selected." + omitted)
        if len(files) > _max_files or sum(snap[2] for _, _, snap in files) > _max_bytes:
            raise ValueError("Choose a smaller backup.")
        preview = "\n".join(path.name for path, _, _ in files[:8]) + ("\n…" if len(files) > 8 else "")
        if not self.confirm(
            f"Back up {len(files)} files for {player}? Only select external saves you own.\n"
            + preview
            + omitted
        ):
            return None
        dest = self.pick("Back up saves", save=time.strftime("Vibe saves %Y-%m-%d %H%M%S.zip"))
        # Exclusive creation works on removable drives without hard links.
        archive = zipfile.ZipFile(dest, "x", compression=zipfile.ZIP_DEFLATED)
        try:
            with archive:
                archive.writestr("owner.json", json.dumps(dict(id=self.owner, name=player)))
                for path, name, snap in files:
                    with path.open("rb") as src:
                        if save_snapshot(path, self.owner, stream=src) != snap:
                            raise ValueError(
                                "A selected save changed. Choose your own local saves again."
                            )
                        with archive.open(
                            name, "w", force_zip64=snap[2] >= zipfile.ZIP64_LIMIT
                        ) as output:
                            shutil.copyfileobj(src, output)
                        if save_snapshot(path, self.owner, stream=src) != snap:
                            raise ValueError("A selected save changed. Finish saving and try again.")
        except Exception:
            dest.unlink(missing_ok=True)
            raise
        return f"Backed up {len(files)} files for {player} to {dest}" + omitted

    def _recover_saves(self):
        player = self.current()["name"]
        with zipfile.ZipFile(self.pick("Choose a Vibe saves archive")) as archive:
            entries = archive.infolist()
            items = [x for x in entries if x.orig_filename != "owner.json"]
            if (
                not 1 <= len(items) <= _max_files
                or sum(x.file_size for x in items) > _max_bytes
                or len({x.filename for x in entries}) != len(entries)
                or any(stat.S_ISLNK(x.external_attr >> 16) for x in entries)
                or any(not _valid_save(x.orig_filename) for x in items)
            ):
                raise ValueError("Invalid or oversized save archive.")
            source = "an older archive with no player name"
            if len(entries) > len(items):
                if archive.getinfo("owner.json").file_size > 4096:
                    raise ValueError("Invalid archive details.")
                owner = json.loads(archive.read("owner.json"))
                if not isinstance(owner, dict) or not all(
                    isinstance(owner.get(k), str) and owner[k] and owner[k].isprintable()
                    for k in ("id", "name")
                ):
                    raise ValueError("Invalid archive details.")
                if owner["id"] != self.owner and any(
                    p["id"] == owner["id"] for p in self.profiles()["players"]
                ):
                    raise ValueError("Open the original player to recover this archive.")
                source = owner["name"]
            if not self.confirm(
                f"Recover {len(items)} saves from {source} for {player} into a new folder? "
                "Existing saves stay untouched."
            ):
                return None
            root = self.pick("Choose a recovery location", folder=True) / ("Recovered-" + uuid4().hex)
            if root.resolve().is_relative_to((DATA / "Resume").resolve()):
                raise ValueError("Choose a recovery folder outside managed saves.")
            root.mkdir(mode=0o700)
            for item in items:
                path = root / item.filename
                path.parent.mkdir(parents=True, exist_ok=True)
                with archive.open(item) as src, path.open("xb") as dest:
                    shutil.copyfileobj(src, dest)
        return f"Recovered to {root}. Use Link save or your emulator to import."

    def _undo_restore(self):
        earlier = read("before-restore-" + identity(self.owner))
        if not earlier:
            raise ValueError("No earlier player restore.")
        if not self.confirm("Bring back your previous profile?"):
            return None
        self.allowed = self.art_keys(earlier)
        return self.save_profile(earlier, True)

    def extras(self, d, busy):
        cmd, game_id = d.get("cmd"), d.get("game")
        if cmd == "ra":
            return _achievements(d)
        if cmd == "files":
            return self._export_saves()
        if cmd == "recover":
            return self._recover_saves()
        if cmd == "undo":
            if busy:
                raise ValueError("Finish running games first.")
            return self._undo_restore()
        tool = self.lib.cfg.get("ludusavi")
        if cmd == "openTool":
            if not runnable(tool):
                raise ValueError("Select Ludusavi first.")
            subprocess.Popen([tool, "gui"], start_new_session=True)
            return True
        if cmd in ("preview", "saveNow"):
            if cmd == "saveNow" and busy and (busy is True or game_id in busy):
                raise ValueError("Exit the game first.")
            return self.ludusavi(tool, _backup_name(d, self.lib.games[game_id]), cmd == "preview")

        cfg = copy.deepcopy(self.lib.cfg)
        if cmd == "thumbnail":
            cfg["thumbnails"] = str(self.pick("Choose the RetroArch thumbnails folder", folder=True))
        elif cmd == "resetThumbnail":
            cfg["thumbnails"] = ""
        elif cmd == "tool":
            path = self.pick("Select a trusted Ludusavi executable")
            if not runnable(path):
                raise ValueError("Select a trusted executable. AppImages need execute permission.")
            cfg["ludusavi"] = str(path)
        elif cmd == "override":
            game = self.lib.games[game_id]
            if game["kind"] != "rom":
                raise ValueError("Select a ROM.")
            key = d.get("key")
            if not key:
                cfg["overrides"].pop(game_id, None)
            elif key == "browse":
                path = self.pick("Select a trusted emulator")
                if not runnable(path):
                    raise ValueError("Select a trusted executable. AppImages need execute permission.")
                args = d.get("args", "")
                shlex.split(args)
                cfg["overrides"][game_id] = dict(exe=str(path), args=args)
            else:
                choices = self.lib.suggestions[game["platform"]]
                player = next((o["player"] for o in choices if o["key"] == key), None)
                if not available(player):
                    raise ValueError("Program or core missing.")
                cfg["overrides"][game_id] = player
        else:
            raise ValueError("Unknown add-on.")
        lib = Library(cfg).scan()
        self.match_drives(lib)
        self.save_sources(cfg)
        self.lib = lib
        return lib.state()
