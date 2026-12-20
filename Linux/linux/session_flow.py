"""Player handoffs, including recovery when a game outlives the GTK process."""

from pathlib import Path
import threading
from uuid import uuid4
from engine import read, write


def process_stamp(pid):
    """Refuse a reused PID after logout, a reboot or a process restart."""
    if type(pid) is not int or pid <= 0:
        return None
    try:
        boot = Path("/proc/sys/kernel/random/boot_id").read_text().strip()
        fields = Path("/proc", str(pid), "stat").read_text().rsplit(")", 1)[1].split()
        if fields[0] != "Z":
            return boot + "/" + fields[19]
    except (OSError, IndexError, UnicodeError):
        pass
    return None


def remember(app):
    if not getattr(app, "track_processes", False):
        return
    saved = []
    for s in app.sessions.values():
        pid = s["proc"].pid if s["proc"] else s.get("tracked")
        stamp = process_stamp(pid)
        if stamp or s["info"].get("detached"):
            saved.append(dict(info=s["info"], pid=pid, stamp=stamp))
    write("running", saved)


def resume_records(app, now):
    if not getattr(app, "track_processes", False):
        return
    for item in read("running", []):
        if not isinstance(item, dict):
            continue
        pid = item.get("pid")
        info = item.get("info")
        if not isinstance(info, dict) or not all(
            isinstance(info.get(k), str) and info[k] for k in ("id", "owner", "key", "name")
        ):
            continue
        if not isinstance(info.get("begin"), int):
            continue
        if pid and (not item.get("stamp") or process_stamp(pid) != item["stamp"]):
            continue
        if not pid and not info.get("detached"):
            continue
        # Losing the original stdin pipe also loses the ability to verify a handoff.
        # An explicit manual check is the only safe recovery for an unknown launcher.
        info.update(managed=False, manualReturn=bool(pid), needsCheck=not pid, detached=not pid)
        app.sessions[info["id"]] = dict(
            proc=None,
            tracked=pid,
            stamp=item.get("stamp"),
            info=info,
            slot=None,
            backup=None,
            parked=True,
            xid=0,
            capture=False,
            played=int(info.get("seconds", 0)) * 1000,
            updated=now,
            sent=now,
            frame=0,
        )


def pending(app):
    if not hasattr(app, "backup_results"):
        app.backup_results = read("backup-review", {}) if getattr(app, "track_processes", False) else {}
        for job in app.backup_results.values():
            if job["backupPending"]:
                job.update(
                    backupPending=False,
                    backupOK=False,
                    notice="Backup was interrupted. Check the save before switching.",
                )
    return app.backup_results


def flush(app):
    if getattr(app, "track_processes", False):
        write("backup-review", pending(app))


def results(app, owner):
    return [
        {k: v for k, v in job.items() if k != "title"}
        for job in pending(app).values()
        if job["backupOwner"] == owner
    ]


def start_backup(app, job, game, owner, name):
    key = uuid4().hex
    pending(app)[key] = dict(
        key=key,
        backupGame=game,
        backupOwner=owner,
        backupPending=True,
        name=name,
        title=job[1],
        notice="Waiting for backup",
    )
    app.backups += 1
    flush(app)
    app.views["hub"].send(backupGame=game, backupOwner=owner, backupPending=True)
    threading.Thread(target=app.auto_backup, args=(job, game, owner), daemon=True).start()


def finish_backup(app, game, owner, ok, notice):
    for item in pending(app).values():
        if item["backupGame"] == game and item["backupOwner"] == owner and item["backupPending"]:
            item.update(backupPending=False, backupOK=ok, notice=notice)
            flush(app)
            break


def review(app, d):
    failed = [
        j
        for j in pending(app).values()
        if j["backupOwner"] == app.service.owner and j.get("backupOK") is False
    ]
    if not failed or sorted(j["key"] for j in failed) != sorted(d["keys"]):
        raise ValueError("The backup results changed. Review them again.")
    tool = app.service.lib.cfg.get("ludusavi")
    if d.get("retry") and not tool:
        raise ValueError("Choose Ludusavi in Add-ons before retrying.")
    for j in failed:
        if d.get("retry"):
            start_backup(app, (tool, j["title"]), j["backupGame"], j["backupOwner"], j["name"])
        del pending(app)[j["key"]]
    flush(app)
    return True


def park(app, d):
    games = list(app.sessions.values())
    if games and (
        len(d.get("sessions", [])) != len(games)
        or any(
            s["info"]["owner"] != app.service.owner or s["info"]["key"] not in d.get("sessions", [])
            for s in games
        )
    ):
        raise ValueError("The running games changed. Check them and confirm again.")
    if any(not s.get("slot") or s.get("busy") for s in games):
        raise ValueError("Please save and quit in the game before switching.")
    done = []
    keys = []
    for i, s in enumerate(games, 1):
        info = s["info"]
        if app.sessions.get(info["id"]) is not s:
            continue

        def progress(label):
            app.ui_call(
                lambda: app.views["hub"].send(
                    switchStep=label,
                    index=i,
                    total=len(games),
                    title=info["name"],
                    session=info["key"],
                    finished=list(done),
                    finishedKeys=list(keys),
                )
            )

        progress("Saving")
        try:
            app.handoff(dict(owner=app.service.owner, session=info["key"], game=info["id"]), progress)
        except Exception as exc:
            raise ValueError(info["name"] + " needs attention. " + str(exc)) from exc
        done.append(info["name"])
        keys.append(info["key"])
        progress("Saved and closed")
    if app.sessions:
        raise ValueError("A game is still open. Save and quit before switching.")
    return True
