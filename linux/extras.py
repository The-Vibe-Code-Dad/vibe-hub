"""Opt-in add-ons for the Linux Hub. All paths come from the native picker."""
from contextlib import closing
import copy
from http.client import HTTPSConnection
import json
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

from engine import DATA, Library, available, runnable, write


class Cancelled(Exception):
    pass


_backup_gate = threading.Lock()
_save_type = re.compile(
    r"\.(?:sav[0-9]?|save|srm|dsv|gci|mem|mcr|rtc|SaveGame|s\d\d|state(?:\d+|\.auto(?:\.previous|\.handoff)?)?)\Z",
    re.I)
_save_path = re.compile(r"(?:States|Manual)/[a-zA-Z0-9_-]+/[^/\\:\0]+")
_max_files, _max_bytes = 10000, 8 * 1024**3


def _backup_name(d, game):
    title = (d.get("backupTitle") or "").strip() or game["name"]
    if not title or len(title)>300 or title.startswith("-") or re.search(r"[\x00-\x1f\x7f-\x9f]", title):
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
            return None, "Game not found. Update Ludusavi's game list, then enter its exact title or add a custom game."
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
            if info["change"] not in ("New", "Different", "Same") or type(info["bytes"]) is not int or info["bytes"] < 0:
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
            names.append(f"… and {count-len(names)} more")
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
    for row in (rows.values() if isinstance(rows, dict) else rows):
        if not isinstance(row, dict) or not (label := title(row)):
            continue
        hard = awarded(row.get("DateEarnedHardcore"))
        items.append(dict(title=label, points=int(row.get("Points") or 0),
                          earned=hard or awarded(row.get("DateEarned")), hard=hard))
        if len(items) == 500:
            break
    return dict(title=title(result), total=int(result["NumAchievements"]),
                normal=int(result["NumAwardedToUser"]), hard=int(result["NumAwardedToUserHardcore"]), items=items)


def _achievements(d):
    game_id = str(d.get("raId", ""))
    user, token = d.get("user"), d.get("token")
    if not re.fullmatch(r"[1-9][0-9]{0,9}", game_id) or not user or not token:
        raise ValueError("Enter the game ID, username and Web API key.")
    try:
        # One HTTPS request only. Never follow redirects with the key or log the URL.
        query = urlencode({"g":game_id, "u":user, "y":token})
        with closing(HTTPSConnection("retroachievements.org", timeout=18)) as conn:
            conn.request("GET", "/API/API_GetGameInfoAndUserProgress.php?"+query)
            with conn.getresponse() as response:
                if response.status != 200:
                    raise ValueError()
                data = response.read(8_000_001)
        if len(data)>8_000_000:
            raise ValueError()
        return _progress(json.loads(data), token)
    except Exception:
        raise ValueError("Unable to retrieve RetroAchievements progress. Check connection, username, Web API key and game ID.") from None


def _hash_dirs(folder):
    if folder.is_dir() and not folder.is_symlink():
        for child in folder.iterdir():
            if re.fullmatch(r"[A-F0-9]+", child.name) and not child.is_symlink() and child.is_dir():
                yield child


def _valid_save(name):
    return bool(_save_path.fullmatch(name) and _save_type.search(name))


class Extras:
    def backup_job(self, d, g):
        tool = self.lib.cfg.get("ludusavi")
        if d.get("automatic") is True and tool and g["kind"]!="app":
            return tool, _backup_name(d, g)
        return None

    def ludusavi(self, tool, title, preview):
        if not runnable(tool):
            raise ValueError("Choose Ludusavi in Add-ons first.")
        args = [tool, "--no-manifest-update", "backup", "--no-cloud-sync", "--api",
                "--preview" if preview else "--force", "--", title]
        try:
            with _backup_gate:
                proc = subprocess.run(args, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL,
                                      stdin=subprocess.DEVNULL, encoding="utf-8", errors="replace")
        except OSError:
            raise ValueError("Could not start Ludusavi. Check the executable in Add-ons.") from None
        message, error = _backup_report(proc.stdout, proc.returncode, preview)
        if error:
            raise ValueError(error)
        return message

    def _export_saves(self):
        files = []
        def include(path, prefix):
            name = prefix+"/"+path.name
            if _valid_save(name) and not path.is_symlink() and path.is_file() and path.stat().st_size:
                files.append((path, name))

        for player in _hash_dirs(DATA/"Resume"):
            for game in _hash_dirs(player):
                for path in game.iterdir():
                    include(path, "States/"+player.name+"-"+game.name)
        try:
            manual = self.pick("Include additional saves or Cancel for Hub states only", multiple=True)
        except Cancelled:
            manual = []
        for path in manual:
            include(path, "Manual/"+str(len(files)))

        if not files:
            raise ValueError("No non-empty saves selected.")
        if len(files)>_max_files or sum(p.stat().st_size for p,_ in files)>_max_bytes:
            raise ValueError("Choose a smaller backup.")
        preview = "\n".join(name for _,name in files[:8])+("\n…" if len(files)>8 else "")
        if not self.confirm(f"Back up {len(files)} files across all players?\n"+preview):
            return None
        dest = self.pick("Back up saves", save=time.strftime("Vibe saves %Y-%m-%d %H%M%S.zip"))
        with zipfile.ZipFile(dest, "x", compression=zipfile.ZIP_DEFLATED, strict_timestamps=False) as archive:
            for path, name in files:
                archive.write(path, name)
        return f"Backed up {len(files)} files to {dest}"

    def _recover_saves(self):
        with zipfile.ZipFile(self.pick("Choose a Vibe saves archive")) as archive:
            items = archive.infolist()
            if (not 1 <= len(items) <= _max_files or sum(x.file_size for x in items)>_max_bytes
                    or len({x.filename for x in items})!=len(items)
                    or any(not _valid_save(x.orig_filename) or stat.S_ISLNK(x.external_attr >> 16) for x in items)):
                raise ValueError("Invalid or oversized save archive.")
            if not self.confirm(f"Recover {len(items)} saves into a new folder? Existing saves stay untouched."):
                return None
            root = self.pick("Choose a recovery location", folder=True)/("Recovered-"+uuid4().hex)
            root.mkdir(mode=0o700)
            for item in items:
                path = root/item.filename
                path.parent.mkdir(parents=True, exist_ok=True)
                with archive.open(item) as src, path.open("xb") as dest:
                    shutil.copyfileobj(src, dest)
        return f"Recovered to {root}. Use Link save or your emulator to import."

    def _undo_restore(self):
        file = max(DATA.glob("before-restore-*.json"), default=None)
        if not file:
            raise ValueError("No earlier player restore.")
        earlier = json.loads(file.read_bytes())
        if not self.confirm("Bring back the previous players? A copy of your current profiles will be kept."):
            return None
        shutil.copyfile(DATA/"profiles.json", DATA/f"before-restore-{time.time_ns()}.json")
        write("profiles", earlier)
        return earlier

    def extras(self, d, busy):
        cmd, game_id = d.get("cmd"), d.get("game")
        if cmd=="ra":
            return _achievements(d)
        if cmd=="files":
            return self._export_saves()
        if cmd=="recover":
            return self._recover_saves()
        if cmd=="undo":
            if busy:
                raise ValueError("Finish running games first.")
            return self._undo_restore()
        tool = self.lib.cfg.get("ludusavi")
        if cmd=="openTool":
            if not runnable(tool):
                raise ValueError("Select Ludusavi first.")
            subprocess.Popen([tool, "gui"], start_new_session=True)
            return True
        if cmd in ("preview", "saveNow"):
            if cmd=="saveNow" and busy and (busy is True or game_id in busy):
                raise ValueError("Exit the game first.")
            return self.ludusavi(tool, _backup_name(d, self.lib.games[game_id]), cmd=="preview")

        cfg = copy.deepcopy(self.lib.cfg)
        if cmd=="thumbnail":
            cfg["thumbnails"] = str(self.pick("Choose the RetroArch thumbnails folder", folder=True))
        elif cmd=="resetThumbnail":
            cfg["thumbnails"] = ""
        elif cmd=="tool":
            path = self.pick("Select a trusted Ludusavi executable")
            if not runnable(path):
                raise ValueError("Select a trusted executable. AppImages need execute permission.")
            cfg["ludusavi"] = str(path)
        elif cmd=="override":
            game = self.lib.games[game_id]
            if game["kind"]!="rom":
                raise ValueError("Select a ROM.")
            key = d.get("key")
            if not key:
                cfg["overrides"].pop(game_id, None)
            elif key=="browse":
                path = self.pick("Select a trusted emulator")
                if not runnable(path):
                    raise ValueError("Select a trusted executable. AppImages need execute permission.")
                args = d.get("args", "")
                shlex.split(args)
                cfg["overrides"][game_id] = dict(exe=str(path), args=args)
            else:
                choices = self.lib.suggestions[game["platform"]]
                player = next((o["player"] for o in choices if o["key"]==key), None)
                if not available(player):
                    raise ValueError("Program or core missing.")
                cfg["overrides"][game_id] = player
        else:
            raise ValueError("Unknown add-on.")
        lib = Library(cfg).scan()
        write("sources", cfg)
        self.lib = lib
        return lib.state()
