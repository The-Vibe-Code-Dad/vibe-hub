#!/usr/bin/python3
import json
import os
from pathlib import Path
import queue
import re
import shutil
import subprocess
import sys
import threading
import time
import traceback
from urllib.parse import quote
from uuid import uuid4

import gi

gi.require_version("Gtk", "3.0")
gi.require_version("Gdk", "3.0")
gi.require_version("WebKit2", "4.1")
from gi.repository import Gtk, Gdk, Gio, GLib
from engine import (
    DATA,
    ROOT,
    CONFIG,
    VERSION,
    CAT,
    read,
    write,
    available,
    arguments,
    program_rule,
    dolphin_data,
)
from service import Service, Cancelled
from controls import Controller, XDesktop, Portal, Keyboard, WAYLAND, NAMES
from web import View, configure


from statecheck import valid
import updates
import session_flow as flow
from streaming import (
    Player as MediaPlayer,
    BROWSERS,
    locate,
    external,
    address,
    folder as media_folder,
    Features,
)


def signature(file):
    if file.is_file() and not file.is_symlink():
        st = file.stat()
        return (st.st_size, st.st_mtime_ns)
    return (0, 0)


def checkpoint_copy(file, snap, suffix):
    # A failed save may have damaged the current slot. Never replace the last
    # good recovery copy until the staged file is complete and valid.
    temp = file.with_name(uuid4().hex + ".tmp")
    try:
        shutil.copyfile(file, temp)
        with temp.open("r+b") as stream:
            os.fsync(stream.fileno())
        if signature(file) != snap or temp.stat().st_size != snap[0] or not valid(temp):
            return False
        temp.replace(str(file) + suffix)
        return True
    finally:
        temp.unlink(missing_ok=True)


def save_ready(file, before, attempts):
    for _ in range(attempts):
        time.sleep(0.15)
        snap = signature(file)
        if snap != before and snap[0] > 0:
            time.sleep(0.4)
            if signature(file) == snap and checkpoint_copy(file, snap, ".handoff"):
                return True
    return False


def current(d):
    return bool(d.get("owner")) and (read("profiles") or {}).get("current") == d["owner"]


def now():
    return int(time.time() * 1000)


def cancel_click(host):
    if host.click_at:
        host.click_at = 0
        host.click_target = None
        try:
            host.desktop.watch_click(False)
        except Exception:
            # Optional XInput support can disappear with the display.
            pass


def reset_input(host):
    """Discard the old input context before routing anything to the new one."""
    cancel_click(host)
    host.rearm = True
    host.enter_held = False
    host.speed_x = host.speed_y = host.wheel = host.combo = host.suppressed = 0
    host.pad.old = host.pad.repeat = host.board.erase_at = 0
    host.streaming.pressed = host.streaming.held = host.streaming.retry = 0
    host.release()


def owns_window(session, pid):
    return bool(pid and (session["proc"] and session["proc"].pid == pid or session.get("tracked") == pid))


def park_game(host, pid):
    # When the compositor hides the foreground PID we only know which session
    # Hub most recently launched or requested. Never credit all running games.
    candidates = [s for s in host.sessions.values() if not pid or owns_window(s, pid)]
    if not candidates:
        return
    s = max(candidates, key=lambda s: s.get("requested", s["info"].get("begin", 0)))
    if s["parked"] or s.get("busy") or (s["proc"] and s["proc"].poll() is not None):
        return
    host.capture(s)
    s["parked"] = True
    s["foreground"] = False
    info = s["info"]
    if not info.get("detached") and (s["proc"] or s.get("tracked")):
        info["returned"] = now()
    host.views["hub"].send(session=info, parked=True)


def desktop_entry(role, install, background=False):
    script = str(install / "linux/app.py")
    escaped = re.sub(r'(["\\$' + chr(96) + r"])", lambda m: "\\" + m[1], script).replace("%", "%%")
    arg = ("--tray" if role == "pad" else "--signin") if background else "--" + role
    name = "VibeHub" if role == "hub" else "Vibe Pad"
    return (
        "[Desktop Entry]\nType=Application\nName="
        + name
        + "\nCategories=Game;Utility;\n"
        + 'Exec=/usr/bin/python3 "'
        + escaped
        + '" '
        + arg
        + "\nIcon="
        + str(install / "linux" / (role + ".svg"))
        + "\nTerminal=false\nStartupNotify=false\n"
    )


def startup(role, value=None):
    dest = CONFIG / "autostart" / ("vibe-" + role + ".desktop")
    if value is not None:
        if value:
            dest.parent.mkdir(parents=True, exist_ok=True)
            dest.write_text(desktop_entry(role, ROOT, True))
        else:
            dest.unlink(missing_ok=True)
    return dest.exists()


class Vibe(Gtk.Application):
    def __init__(self):
        super().__init__(
            application_id="io.github.thevibecodedad.VibePC",
            flags=Gio.ApplicationFlags.HANDLES_COMMAND_LINE,
        )
        self.main = threading.current_thread()
        self.views = {}
        self.streaming = MediaPlayer(self)
        self.media_focus = False
        self.sessions = {}
        self.track_processes = True
        self.reconnected = False
        self.backups = 0
        self.offer = self.package = None
        self.installing = False
        self.dialog = None
        self.busy = self.paused = self.enter_held = False
        self.full = self.launch_full = read("launch", {}).get("full", True)
        self.pad_on = True
        self.settings = read("pad", {})
        self.settings.setdefault("family", "auto")
        self.last_pad_status = None
        self.speed_x = self.speed_y = self.wheel = self.last_tick = self.last_status = self.combo = 0
        self.rearm = True
        self.click_at = 0
        self.click_target = None
        self.buttons = set()
        self.editor = None
        self.last_focus = None
        self.hub_active = False
        self.focus_time = 0

    def do_startup(self):
        Gtk.Application.do_startup(self)
        self.hold()
        self.service = Service(self.pick, self.confirm)
        self.service.running = self.sessions
        self.web_ready = False
        self.pad = Controller()
        try:
            self.desktop = Portal() if WAYLAND else XDesktop()
        except Exception:
            self.desktop = Portal()
        self.board = Keyboard(self.type_key, self.board_closed)
        try:
            gi.require_version("Atspi", "2.0")
            from gi.repository import Atspi

            Atspi.init()
            self.atspi = Atspi
            self.listener = Atspi.EventListener.new(self.focused, None)
            self.listener.register("object:state-changed:focused")
        except Exception:
            self.listener = None
        GLib.timeout_add(16, self.tick)
        GLib.timeout_add(650, self.monitor)
        self.review_update = False
        self.pending_notice = ""
        self.notice_busy = False
        self.notice_due = time.time() + 10
        self.notice_state = read("update-notice", {})
        if not isinstance(self.notice_state, dict):
            self.notice_state = {}
        GLib.timeout_add(650, self.review_updates)

    def review_updates(self):
        self.poll_updates()
        return True

    def poll_updates(self):
        hub = self.views.get("hub")
        if self.review_update and hub and hub.ready and self.service.owner and not self.busy:
            self.review_update = False
            if hub.window.get_visible():
                hub.send(openUpdates=True)
        if self.notice_busy or self.busy or self.sessions or self.streaming.opened:
            return
        if not self.pending_notice and time.time() < self.notice_due:
            return
        view = next((v for v in self.views.values() if v.ready and v.window.is_active()), None)
        if not view:
            return
        if self.pending_notice:
            view.send(updateAvailable=self.pending_notice)
            self.notice_state["shown"] = self.pending_notice
            self.pending_notice = ""
            self.save_notice()
            return

        def finish(due, version):
            self.notice_busy = False
            self.notice_due, self.pending_notice = due, version
            if not version:
                self.save_notice()
            return False

        def poll():
            result = updates.notice(self.notice_state, int(time.time()), VERSION, ROOT == updates.SYSTEM)
            GLib.idle_add(finish, *result)

        self.notice_busy = True
        threading.Thread(target=poll, daemon=True).start()

    def save_notice(self):
        self.notice_state["next"] = self.notice_due
        try:
            write("update-notice", self.notice_state)
        except OSError:
            pass

    def do_command_line(self, cmd):
        args = cmd.get_arguments()
        if "--quit" in args:
            reset_input(self)
            self.board.hide()
            if isinstance(self.desktop, Portal):
                self.desktop.close()
            if self.streaming.opened:
                self.streaming.stop()
            self.quit()
        elif "--tray" in args:
            self.pad_on = True
        else:
            if "--signin" in args and "pad" not in self.views:
                self.pad_on = startup("pad")
            self.show("pad" if "--pad" in args else "hub")
        return 0

    def show(self, role):
        if role == "pad":
            self.pad_on = True
        # A tray-only session needs no WebKit context or Python URI callbacks.
        if not self.web_ready:
            configure(self.service)
            self.web_ready = True
        if role not in self.views:
            self.views[role] = View(self, role)
        elif role == "hub" and self.service.owner and not self.views[role].window.get_visible():
            self.views[role].send(reopened=True)
        self.views[role].open(role == "hub" and self.full)

    def close_view(self, role):
        if role == "hub" and self.streaming.opened:
            self.streaming.menu()
            return
        self.board.hide()
        self.views[role].window.hide()
        if not self.pad_on and not any(v.window.get_visible() for v in self.views.values()):
            self.quit()

    def alert(self, text):
        if "pad" in self.views:
            self.views["pad"].js("toast(" + json.dumps(text) + ")")

    def ui_call(self, fn):
        if threading.current_thread() is self.main:
            return fn()
        answer = queue.Queue()

        def invoke():
            try:
                answer.put(fn())
            except Exception as exc:
                answer.put(exc)
            return False

        GLib.idle_add(invoke)
        value = answer.get()
        if isinstance(value, Exception):
            raise value
        return value

    def pick(self, title, folder=False, save=None, multiple=False):
        def choose():
            action = (
                Gtk.FileChooserAction.SELECT_FOLDER
                if folder
                else Gtk.FileChooserAction.SAVE
                if save
                else Gtk.FileChooserAction.OPEN
            )
            box = Gtk.FileChooserDialog(
                title=title, transient_for=self.views["hub"].window, action=action
            )
            self.dialog = box
            box.add_buttons(
                "Cancel", Gtk.ResponseType.CANCEL, "Save" if save else "Choose", Gtk.ResponseType.OK
            )
            box.set_default_response(Gtk.ResponseType.OK)
            box.set_local_only(True)
            box.set_select_multiple(multiple)
            if save:
                box.set_current_name(save)
                box.set_do_overwrite_confirmation(True)
            try:
                if box.run() != Gtk.ResponseType.OK or not box.get_filenames():
                    raise Cancelled()
                files = [Path(p) for p in box.get_filenames()]
                return files if multiple else files[0]
            finally:
                self.dialog = None
                box.destroy()

        return self.ui_call(choose)

    def confirm(self, message):
        def ask():
            box = Gtk.MessageDialog(
                transient_for=self.views["hub"].window,
                modal=True,
                message_type=Gtk.MessageType.QUESTION,
                buttons=Gtk.ButtonsType.YES_NO,
                text=message,
            )
            self.dialog = box
            try:
                return box.run() == Gtk.ResponseType.YES
            finally:
                self.dialog = None
                box.destroy()

        return self.ui_call(ask)

    def request(self, view, d):
        op = d["op"]
        # Request IDs restart when a different player reloads the Hub.
        document = view.document

        def done(response=None, error=None):
            if document == view.document:
                view.send(id=d["id"], response=response, error=error)
            return False

        if op == "setup" and d.get("cmd") == "stopScan":
            self.service.stop.set()
            return done()
        if self.installing and op not in ("save", "dismiss"):
            return done(error="Wait for the update to finish.")
        if view.role == "hub" and op not in {
            "init",
            "dismiss",
            "full",
            "min",
            "close",
            "keyboard",
            "board",
            "enterProfile",
            "editProfile",
            "unlockProfile",
        }:
            owner = self.service.owner
            if not owner or d.get("profile") != owner or d.get("owner", owner) != owner:
                return done(error="Select your player first.")
        if self.streaming.opened and op in (
            "parkProfile",
            "leaveProfile",
            "installUpdate",
            "restore",
            "play",
        ):
            self.streaming.menu()
            return done(error="Close the active media service first.")
        # A slow provider must never block normal UI, scans, or game launches.
        if op == "integrate":
            conn = self.service.connections
            if view.role != "hub" or not conn:
                return done(error="Select your player first.")

            def integrate():
                value = error = None
                try:
                    value = conn.run(d)
                except ValueError as exc:
                    error = str(exc) if type(exc) is ValueError else "Check provider settings."
                except Exception:
                    error = "Check provider settings and try again."

                def publish():
                    if conn is self.service.connections:
                        done(value, error)
                    else:
                        done(error="Player changed.")
                    return False

                GLib.idle_add(publish)

            threading.Thread(target=integrate, daemon=True).start()
            return
        if self.busy and op == "openMedia":
            return done(error="Finish the current library operation first.")
        heavy = (
            op
            in {
                "openMedia",
                "unlockProfile",
                "enterProfile",
                "parkProfile",
                "leaveProfile",
                "editProfile",
                "checkUpdate",
                "installUpdate",
                "extras",
                "handoff",
                "setup",
                "installPlayer",
                "scan",
                "add",
                "addLauncher",
                "addFolder",
                "unlink",
                "source",
                "classify",
                "player",
                "usePlayer",
                "backup",
                "restore",
                "exportFolders",
                "art",
                "music",
                "shots",
                "getArt",
                "searchArt",
            }
            or view.role == "hub"
            and op == "init"
        )
        if heavy and self.busy:
            return done(error="A library operation is already running.")
        if heavy:
            self.busy = True
            self.installing = op == "installUpdate"
            self.service.stop.clear()

        def run():
            value = error = None
            try:
                value = self.action(view, op, d)
            except (Cancelled, InterruptedError):
                pass
            except Exception as exc:
                traceback.print_exc()
                error = str(exc) or "Please try again."

            def finish():
                if heavy:
                    self.busy = False
                    self.installing = False
                return done(value, error)

            if heavy:
                GLib.idle_add(finish)
            else:
                finish()

        if heavy:
            threading.Thread(target=run, daemon=True).start()
        else:
            run()

    def action(self, view, op, d):
        role = view.role
        v = d.get("v")
        lib = self.service.lib
        if op == "startup":
            return startup(role, v)
        if op == "companion":
            self.show("pad" if role == "hub" else "hub")
            return True
        if op in ("keyboard", "board"):
            if self.paused:
                raise ValueError("Resume Vibe Pad to use the keyboard.")
            return self.open_board(view)
        if op == "dismiss":
            self.board.hide()
            return True
        if role == "pad":
            if op == "openUpdates":
                self.show("hub")
                self.review_update = True
                return True
            if op == "init":
                return dict(settings=self.settings, startup=startup("pad"), version=VERSION)
            if op == "save":
                self.settings = v
                self.settings.setdefault("family", "auto")
                write("pad", v)
            elif op == "pause":
                self.set_paused(not self.paused)
            elif op == "portal" and isinstance(self.desktop, Portal):
                self.desktop.connect(self.alert)
            elif op == "exit":
                reset_input(self)
                self.pad_on = False
                if isinstance(self.desktop, Portal):
                    self.desktop.close()
                self.close_view("pad")
            return True
        if op == "mediaBrowsers":
            return dict(
                installed=[name for name in BROWSERS if locate(name)],
                external=bool(d.get("url") and external(address(d["url"]))),
            )
        if op == "openMedia":
            if self.streaming.opened:
                self.ui_call(self.streaming.menu)
                raise ValueError("Close the active service first.")
            f = Features(media_folder(self.service.owner), d)
            f.prepare()
            return self.ui_call(lambda: self.streaming.launch(d, f))
        if op == "mediaCommand":
            return self.streaming.command(d["command"])
        if op == "checkUpdate":
            self.offer = None
            info, self.offer = updates.check(VERSION, ROOT == updates.SYSTEM)
            return info
        if op == "installUpdate":
            if not self.offer or d.get("version") != self.offer[3]:
                raise ValueError("Check for updates again before installing.")
            self.update_idle()

            def progress(n):
                GLib.idle_add(lambda: view.send(updateProgress=n))

            cache = Path(os.environ.get("XDG_CACHE_HOME") or Path.home() / ".cache") / "vibe-pc"
            self.package = updates.install(self.offer, ROOT, cache, progress, self.update_idle)
            return dict(deb=self.package.name)
        if op == "openPackage" and self.package:
            self.update_idle()
            if not self.package.is_file():
                raise ValueError("Package missing. Download the update again.")
            Gio.AppInfo.launch_default_for_uri(self.package.as_uri(), None)
            self.quit()
            return True
        if op == "extras":
            return self.service.extras(d, set(self.sessions))
        if op == "recoverState":
            game = d["game"]
            if game in self.sessions or not current(d):
                raise ValueError("Exit the game before recovering.")
            dest = self.service.slot(d["owner"], game) / (
                Path(lib.games[game]["path"]).stem + ".state.auto"
            )
            state = Path(str(dest) + (".previous" if d.get("previous") else ".handoff"))
            if not valid(state):
                raise ValueError("No valid recovery state found.")
            tmp = Path(str(dest) + ".restore")
            shutil.copyfile(state, tmp)
            if not valid(tmp):
                raise ValueError("Recovery file changed.")
            if dest.exists():
                shutil.copyfile(dest, str(dest) + ".before-recovery")
            tmp.replace(dest)
            return True
        if op == "handoff":
            return self.handoff(d)
        if op == "init":
            if not self.sessions:
                self.service.activate("")
            if not getattr(self, "reconnected", False):
                self.reconnected = True
                self.ui_call(lambda: flow.resume_records(self, now()))
            return dict(
                version=VERSION,
                roster=self.service.roster(),
                startup=startup("hub"),
                profilePins=True,
                backupChecks=True,
                padStart=startup("pad"),
                launchFull=self.launch_full,
                full=self.full,
            )
        if op == "unlockProfile" and not self.service.owner:
            return self.service.unlock_profile(d)
        if op == "editProfile" and not self.service.owner:
            return self.service.edit_profile(d)
        if op == "enterProfile":
            who = d["player"]
            if self.service.owner and self.service.owner != who or self.backups:
                raise ValueError("Return to the previous player and finish their session first.")
            if any(s["info"]["owner"] != who for s in self.sessions.values()):
                raise ValueError(
                    "A previous game needs attention. Open its player, then save and quit in the game."
                )
            if any(
                j["backupOwner"] != who and not j.get("backupOK") for j in flow.pending(self).values()
            ):
                raise ValueError("Open the previous player to review the unfinished backup.")
            result = self.service.enter_profile(d)
            result["backups"] = flow.results(self, who)
            result["running"] = [s["info"] for s in self.sessions.values() if s["info"]["owner"] == who]
            return result
        if op == "parkProfile":
            return flow.park(self, d)
        if op == "backupStatus":
            return flow.results(self, self.service.owner)
        if op == "reviewBackups":
            return flow.review(self, d)
        if op == "confirmExited":
            game = d["game"]
            s = self.sessions.get(game)
            if (
                not s
                or not d.get("confirmed")
                or s["info"]["owner"] != self.service.owner
                or not s["info"].get("needsCheck")
                or s.get("tracked")
                or s["proc"]
                or s["info"]["key"] != d.get("session")
            ):
                raise ValueError("The launcher status changed. Check it again.")
            self.sessions.pop(game)
            flow.remember(self)
            view.send(session=s["info"], end=True)
            return True
        if op == "leaveProfile":
            self.update_idle()
            if any(not j.get("backupOK") for j in flow.results(self, self.service.owner)):
                raise ValueError("Review this player’s backups before switching.")
            self.backup_results = {
                k: j for k, j in flow.pending(self).items() if j["backupOwner"] != self.service.owner
            }
            flow.flush(self)
            return self.service.activate("")
        if op == "full":
            self.full = not self.full
            (view.window.fullscreen if self.full else view.window.unfullscreen)()
            return self.full
        if op == "close":
            self.close_view("hub")
        elif op == "min":
            view.window.iconify()
        elif op == "launchFull":
            self.launch_full = bool(v)
            write("launch", {"full": self.launch_full})
            return self.launch_full
        elif op == "padStart":
            return startup("pad", v)
        elif op == "save":
            self.service.save_profile(v)
        elif op == "installPlayer" or op == "setup" and d.get("cmd") == "install":
            if role != "hub" or any(
                lib.games.get(k, {}).get("platform") == d.get("system") for k in self.sessions
            ):
                raise ValueError("Close games for this system before changing its emulator.")

            def progress(message):
                GLib.idle_add(lambda: view.send(emulatorProgress=message))

            return self.service.install_player(d, op == "setup", progress)
        elif op == "setup":
            return self.service.setup(d)
        elif op in (
            "scan",
            "add",
            "addFolder",
            "addLauncher",
            "classify",
            "source",
            "unlink",
            "player",
            "usePlayer",
        ):
            if op == "usePlayer" and d.get("game") in self.sessions:
                raise ValueError("Close this game before changing its emulator.")
            return self.service.update(op, d)
        elif op == "restore" and self.sessions:
            raise ValueError("Finish running games first.")
        elif op == "linkSave":
            return self.service.save_link(d)
        elif op == "resumeMeta":
            return {
                key: self.service.metadata(d["owner"], key, d.get("capture", True))
                for key in d["ids"][:4]
                if key in lib.games
            }
        elif op == "previewSetting":
            for session in self.sessions.values():
                if session["info"]["owner"] == d["owner"]:
                    session["capture"] = d["capture"]
        elif op == "play":
            self.play(d)
        elif op == "stop":
            s = self.sessions.get(d["game"])
            if (
                not s
                or s.get("busy")
                or not current(d)
                or s["info"]["owner"] != d["owner"]
                or s["info"]["key"] != d.get("session")
            ):
                raise ValueError("Only the active player who started a game can close it.")
            if not s["xid"] or not hasattr(self.desktop, "activate"):
                raise ValueError("Use the desktop switcher to save and quit in game.")
            self.desktop.activate(s["xid"])
            s["parked"] = False
            s["requested"] = now()
            self.views["hub"].window.iconify()
            return "manual"
        elif op == "transport":
            self.tap(
                {
                    "prev": "XF86AudioPrev",
                    "play": "XF86AudioPlay",
                    "next": "XF86AudioNext",
                    "up": "XF86AudioRaiseVolume",
                    "down": "XF86AudioLowerVolume",
                    "mute": "XF86AudioMute",
                }[d["key"]]
            )
        elif op == "link":
            self.open_link(d)
        else:
            return self.service.assets(op, d)
        return True

    def update_idle(self):
        if self.sessions or self.backups or self.service.draft is not None:
            raise ValueError("Finish running games, setup and backups before updating.")

    def open_link(self, d):
        key = d["key"]
        if key == "updateFolder" and self.package:
            return Gio.AppInfo.launch_default_for_uri(self.package.parent.as_uri(), None)
        panel = {
            "wifi": "wifi",
            "bt": "bluetooth",
            "display": "display",
            "audio": "sound",
            "quiet": "notifications",
            "power": "power",
        }
        if key in panel:
            for program in ("gnome-control-center", "systemsettings", "xfce4-settings-manager"):
                if shutil.which(program):
                    subprocess.Popen(
                        [program] + ([panel[key]] if program == "gnome-control-center" else [])
                    )
                    return
            raise ValueError("Open your desktop’s settings to change this option.")
        title = quote(d.get("title", ""))
        url = {
            "releases": updates.PAGE,
            "ludusavi": "https://github.com/mtkennerly/ludusavi/releases/latest",
            "data": DATA.as_uri(),
            "cores": "https://docs.libretro.com/guides/download-cores/",
            "friends": "steam://open/friends",
            "big": "steam://open/bigpicture",
            "discord": "https://discord.com/channels/@me",
            "retro": "https://retroachievements.org/",
            "steam": "https://steamcommunity.com/my/games/",
            "achievements": "https://steamcommunity.com/my/stats/" + quote(str(d.get("game", ""))),
            "time": "https://howlongtobeat.com/?q=" + title,
            "trailer": "https://www.youtube.com/results?search_query=" + title + "+game+trailer",
        }[key]
        Gio.AppInfo.launch_default_for_uri(url, None)

    def play(self, d):
        if not current(d):
            raise ValueError("Switch to the current player first.")
        if getattr(self, "busy", False) or any(s.get("busy") for s in self.sessions.values()):
            raise ValueError("Wait for Save & switch to finish.")
        key = d["game"]
        lib = self.service.lib
        g = lib.games[key]
        hub = self.views["hub"].window
        if any(j["backupGame"] == key and j["backupPending"] for j in flow.results(self, d["owner"])):
            raise ValueError("Wait for this game’s backup to finish first.")
        if key in self.sessions:
            s = self.sessions[key]
            if s.get("busy") or d["owner"] != s["info"]["owner"]:
                raise ValueError("Switch to the player who opened this game.")
            if s["xid"] and hasattr(self.desktop, "activate"):
                self.desktop.activate(s["xid"])
            elif not s.get("proc") and not s.get("tracked"):
                raise ValueError("Open the launcher to return to this title.")
            s["parked"] = False
            s["requested"] = now()
            hub.iconify()
            return
        p = Path(g["path"])
        job = self.service.backup_job(d, g)
        proc = slot = None
        if g["kind"] == "steam":
            Gio.AppInfo.launch_default_for_uri("steam://rungameid/" + str(int(g["steam"])), None)
        elif not p.exists():
            raise ValueError("Reconnect the game drive and rescan.")
        elif g["kind"] == "rom":
            if dolphin_data(p, g["platform"]):
                raise ValueError(
                    "This file is not a Wii or GameCube disc. Rescan the library and select a game image."
                )
            player = lib.player_for(g)
            if not available(player):
                raise ValueError("Choose a compatible emulator in Settings.")
            launch = arguments(player, p)
            if (
                d.get("retroFullscreen", True)
                and (program_rule(Path(launch[0])) or {}).get("name") == "RetroArch"
                and not {"-f", "--fullscreen", "--windowed"}.intersection(launch[1:])
            ):
                launch.insert(1, "-f")
            if any(a.startswith(("--appendconfig", "--savestate")) for a in launch):
                raise ValueError("Remove custom checkpoint paths to keep saves separate.")

            def display_size():
                window = hub.get_window()
                monitor = hub.get_display().get_monitor_at_window(window) if window else None
                if not monitor:
                    return (0, 0)
                bounds = monitor.get_geometry()
                scale = monitor.get_scale_factor()
                return (bounds.width * scale, bounds.height * scale)

            size = (0, 0)
            if d.get("emulatorUpscaling", True) and "mupen64plus_next_libretro.so" in player["args"]:
                size = self.ui_call(display_size)
            extra = self.service.checkpoint_args(d, size)
            args = launch + extra
            if "--appendconfig" in extra and not d.get("hardcore") and d.get("autoState", True):
                slot = self.service.slot(d["owner"], key) / (p.stem + ".state.auto")
            proc = subprocess.Popen(
                args,
                cwd=Path(args[0]).parent,
                start_new_session=True,
                stdin=subprocess.PIPE if slot else None,
            )
        elif p.suffix == ".desktop":
            entry = Gio.DesktopAppInfo.new_from_filename(str(p))
            if not entry:
                raise ValueError("Invalid desktop entry.")
            entry.launch([], None)
        else:
            proc = subprocess.Popen([str(p)], cwd=p.parent, start_new_session=True)
        if g["kind"] == "app":
            return
        begin = now()
        info = dict(
            key=uuid4().hex,
            id=key,
            owner=d["owner"],
            name=g["name"],
            begin=begin,
            last=0,
            returned=0,
            seconds=0,
            managed=bool(slot),
            detached=not proc,
            manualReturn=bool(proc),
        )
        self.sessions[key] = dict(
            proc=proc,
            info=info,
            slot=slot,
            backup=job,
            parked=False,
            xid=0,
            capture=d.get("capture", True),
            played=0,
            updated=begin,
            sent=begin,
            frame=0,
        )
        flow.remember(self)
        self.views["hub"].send(session=info, end=False)
        hub.iconify()

    def auto_backup(self, job, game, owner):
        ok = False
        try:
            message = self.service.ludusavi(*job, False)
            ok = True
        except ValueError as exc:
            message = str(exc)
        except Exception:
            message = "Automatic backup failed. Check Ludusavi."

        def finished():
            self.backups -= 1
            flow.finish_backup(self, game, owner, ok, message)
            self.views["hub"].send(notice=message, backupGame=game, backupOwner=owner, backupOK=ok)

        GLib.idle_add(finished)

    def handoff(self, d, progress=None):
        s = self.sessions.get(d["game"])
        if (
            not s
            or s["info"]["owner"] != d.get("owner")
            or s["info"]["key"] != d.get("session")
            or not current(d)
            or not s.get("slot")
            or s.get("busy")
        ):
            raise ValueError("Leave this game running until it can be saved manually.")
        proc = s["proc"]

        def command(value):
            proc.stdin.write((value + "\n").encode())
            proc.stdin.flush()

        s["busy"] = True
        try:
            self.ui_call(lambda: self.capture(s))
            slot = s["slot"]
            before = signature(slot)
            if before[0]:
                checkpoint_copy(slot, before, ".previous")
            command("SAVE_STATE")
            if not save_ready(slot, before, 12):
                if not s["xid"] or not hasattr(self.desktop, "activate"):
                    raise ValueError("No new checkpoint. Game left open.")
                self.ui_call(lambda: self.desktop.activate(s["xid"]))
                time.sleep(0.45)

                def hotkey():
                    if self.desktop.active()[:2] != (proc.pid, s["xid"]) or not current(d):
                        raise ValueError("Game window unavailable. Game left open.")
                    code = Gdk.keyval_from_name("F2")
                    self.desktop.key(code, True)
                    GLib.timeout_add(125, lambda: self.desktop.key(code, False) and False)

                before = signature(slot)
                self.ui_call(hotkey)
                if not save_ready(slot, before, 28):
                    raise ValueError("No new checkpoint. Game left open.")
            if not current(d):
                raise ValueError("Player changed. Game left open.")
            if progress:
                progress("Waiting for exit")
            command("QUIT")
            try:
                try:
                    code = proc.wait(timeout=0.45)
                except subprocess.TimeoutExpired:
                    # RetroArch may require a second quit press. Keep the user's
                    # setting and send it only to this verified session's pipe.
                    if proc.poll() is None and current(d) and self.sessions.get(d["game"]) is s:
                        try:
                            command("QUIT")
                        except BrokenPipeError:
                            pass  # The first request may have closed the pipe.
                    code = proc.wait(timeout=8)
                if code != 0:
                    raise ValueError("Exit could not be verified. A recovery copy was kept.")
            except subprocess.TimeoutExpired:
                raise ValueError("Checkpoint saved. Quit in game to finish switching.")
            return True
        finally:

            def finish():
                s["busy"] = False
                self.monitor()
                self.show("hub")

            self.ui_call(finish)

    def monitor(self):
        pid, xid, _ = self.desktop.active()
        time_ms = now()
        for key, s in list(self.sessions.items()):
            info = s["info"]
            proc = s["proc"]
            if s.get("busy"):
                continue
            if not proc and not s.get("tracked") and pid and xid:
                try:
                    root = Path(self.service.lib.games[key]["path"]).resolve()
                    exe = Path("/proc", str(pid), "exe").resolve(strict=True)
                    if root.is_dir() and exe.is_relative_to(root):
                        s["tracked"] = pid
                        s["stamp"] = flow.process_stamp(pid)
                        info["detached"] = False
                        info["needsCheck"] = False
                        flow.remember(self)
                except (OSError, KeyError):
                    pass
            watched = s.get("tracked")
            end = (
                proc.poll() is not None
                if proc
                else bool(
                    watched
                    and (
                        not Path("/proc", str(watched)).exists()
                        or s.get("stamp")
                        and flow.process_stamp(watched) != s["stamp"]
                    )
                )
            )
            if (
                not proc
                and not watched
                and time_ms - info["begin"] > 90000
                and not info.get("needsCheck")
            ):
                info["needsCheck"] = True
                s["sent"] = 0
                flow.remember(self)
            active = bool(xid and not end and owns_window(s, pid))
            if active:
                s["xid"] = xid
                s["parked"] = False
                info["manualReturn"] = not hasattr(self.desktop, "activate")
                if s["capture"] and time_ms - s["frame"] > 8000:
                    s["frame"] = time_ms
                    self.capture(s)
                # Count only intervals bounded by matching foreground samples.
                if s.get("foreground"):
                    s["played"] += max(0, min(1500, time_ms - s["updated"]))
                info.update(last=time_ms, seconds=s["played"] // 1000)
            elif end and proc and proc.returncode == 0 and not s["parked"] and not info.get("last"):
                info["returned"] = time_ms
            s["foreground"] = active
            s["updated"] = time_ms
            if end or time_ms - s["sent"] > 4000:
                if self.service.owner == info["owner"]:
                    self.views["hub"].send(session=info, end=end)
                s["sent"] = time_ms
            if end:
                self.sessions.pop(key)
                flow.remember(self)
                if proc and proc.returncode == 0 and s.get("backup"):
                    flow.start_backup(self, s["backup"], info["id"], info["owner"], info.get("name", key))
                if not self.sessions and (proc or watched):
                    self.show("hub")
                if (
                    proc
                    and proc.returncode
                    and not s.get("busy")
                    and self.service.owner == info["owner"]
                    and time_ms - info["begin"] < 15000
                    and self.service.lib.games.get(key, {}).get("kind") == "rom"
                ):
                    self.views["hub"].send(
                        launchFailed=key, launchOwner=info["owner"], exitCode=proc.returncode
                    )
        return True

    def capture(self, s):
        if WAYLAND or not s["xid"] or not s["capture"] or not s["proc"]:
            return
        try:
            from gi.repository import GdkX11, GdkPixbuf

            if self.desktop.active()[:2] != (s["proc"].pid, s["xid"]):
                return
            window = GdkX11.X11Window.foreign_new_for_display(Gdk.Display.get_default(), s["xid"])
            w, h = window.get_width(), window.get_height()
            if w < 100 or h < 100 or w * h > 18000000:
                return
            pix = Gdk.pixbuf_get_from_window(window, 0, 0, w, h)
            if pix and self.desktop.active()[:2] == (s["proc"].pid, s["xid"]):
                slot = self.service.slot(s["info"]["owner"], s["info"]["id"])
                slot.mkdir(parents=True, exist_ok=True)
                tmp = slot / "latest.tmp"
                pix.scale_simple(600, max(1, int(600 * h / w)), 2).savev(
                    str(tmp), "jpeg", ["quality"], ["85"]
                )
                if tmp.stat().st_size and GdkPixbuf.Pixbuf.get_file_info(str(tmp))[0]:
                    tmp.replace(slot / "preview.jpg")
                for old in sorted(
                    slot.parent.glob("*/preview.jpg"), key=lambda p: p.stat().st_mtime, reverse=True
                )[4:]:
                    old.unlink(missing_ok=True)
        except Exception:
            traceback.print_exc()

    def tap(self, key, *modifiers):
        symbols = [Gdk.keyval_from_name(m) for m in modifiers]
        sym = Gdk.unicode_to_keyval(ord(key)) if len(key) == 1 else Gdk.keyval_from_name(key)
        for mod in symbols:
            self.desktop.key(mod, True)
        self.desktop.key(sym, True)
        self.desktop.key(sym, False)
        for mod in reversed(symbols):
            self.desktop.key(mod, False)

    def focused(self, event, *args):
        if self.click_at:
            target = self.click_target[1]
            if (event.detail1 and event.source != target) or (
                not event.detail1 and event.source == target
            ):
                cancel_click(self)
        if not event.detail1:
            if event.source == self.last_focus:
                self.last_focus = None
            return
        self.last_focus = event.source

    def text_target(self):
        # Resolve the actual accessible under the pointer *before* injection.
        # A later focus event on its own is never evidence of a controller click.
        if not isinstance(self.desktop, XDesktop) or not self.listener or not self.last_focus:
            return
        try:
            point = self.desktop.click_point()
            if not point or self.last_focus.get_process_id() != point[0]:
                return
            coords = (*point[-2:], self.atspi.CoordType.SCREEN)
            node = self.last_focus
            # Walk up to a container covering this point, then hit-test to
            # find the editable. Bound traversal for non-standard app trees.
            for _ in range(24):
                if node.contains(*coords):
                    break
                node = node.get_parent()
            else:
                return
            for _ in range(24):
                if node.get_state_set().contains(self.atspi.StateType.EDITABLE):
                    if node.get_process_id() == point[0] and node.contains(*coords):
                        return point, node
                    return
                child = node.get_accessible_at_point(*coords)
                if not child or child == node:
                    return
                node = child
        except Exception:
            # Apps and compositors without reliable hit testing use manual X.
            return

    def watch_field(self, target, when):
        if not target:
            return
        self.click_at = when
        self.click_target = target
        try:
            if self.desktop.watch_click(True) and self.desktop.click_point() == target[0]:
                GLib.timeout_add(240, self.after_click, when)
                return
        except Exception:
            pass
        cancel_click(self)

    def after_click(self, when):
        if not self.click_at or self.click_at != when:
            return False
        pending = self.click_target
        self.click_at = 0
        self.click_target = None
        try:
            if (
                not self.desktop.watch_click(False)
                or not pending
                or self.paused
                or not self.pad_on
                or self.board.window.is_visible()
                or not self.settings.get("auto", True)
                or self.last_focus != pending[1]
                or self.text_target() != pending
            ):
                return False
            if self.last_focus.get_state_set().contains(self.atspi.StateType.FOCUSED):
                pad = self.views.get("pad")
                self.open_board(pad if pad and pad.window.is_active() else None)
        except Exception:
            pass
        return False

    def open_board(self, editor):
        if self.paused or (not editor and (not self.desktop.ready or not self.pad_on)):
            return False
        reset_input(self)
        self.editor = editor
        self.board.set_family(self.pad.status(self.settings.get("family"))["family"])
        self.board.show(self.settings.get("size", 100))
        return True

    def board_closed(self):
        # A held face button must not turn into a click when returning to the desktop.
        cancel_click(self)
        self.rearm = True
        self.editor = None

    def type_key(self, key):
        if self.paused or not self.board.window.is_visible():
            return
        if self.editor:
            self.editor.js("vibeType(" + json.dumps(key) + ")")
            return
        if key in ("Space", "Backspace", "Enter"):
            self.tap({"Space": "space", "Backspace": "BackSpace", "Enter": "Return"}[key])
            return
        shifted = "!@#$%^&*()?_:"
        if key.isupper() or key in shifted:
            char = key.lower() if key.isupper() else "1234567890/-;"[shifted.index(key)]
            self.tap(char, "Shift_L")
        else:
            self.tap(key)

    def release(self):
        cancel_click(self)
        for b in self.buttons:
            self.desktop.mouse(b, False)
        self.buttons.clear()

    def set_paused(self, value):
        self.paused = value
        self.board.hide()
        self.editor = None
        reset_input(self)
        self.focus_time = self.last_status = 0

    def tick(self):
        try:
            self.input()
        except Exception:
            traceback.print_exc()
            self.set_paused(True)
        return True

    def input(self):
        t = time.monotonic()
        dt = min(0.04, t - self.last_tick)
        self.last_tick = t
        mask, edge, nav, (x, y, rx, ry) = self.pad.read()
        status = self.pad.status(self.settings.get("family", "auto"))
        access_changed = getattr(self, "desktop_ready", self.desktop.ready) != self.desktop.ready
        self.desktop_ready = self.desktop.ready
        changed = status != self.last_pad_status or access_changed
        self.last_pad_status = status
        if self.pad.changed or access_changed:
            # Publish the new family immediately. Hold every route, including
            # Hub, media and QWERTY, until this controller has gone neutral.
            reset_input(self)
            if access_changed and not self.desktop_ready and not self.editor:
                self.board.hide()
        if changed:
            self.board.set_family(status["family"])
        hub = self.views.get("hub")
        pad = self.views.get("pad")
        in_hub = bool(hub and hub.window.is_active() and hub.window.get_visible() and not self.dialog)
        if getattr(self, "tile_pressed", False):
            cancel = (
                not in_hub
                or self.pad.changed
                or not status["connected"]
                or self.rearm
                or (not self.paused and self.board.window.is_visible())
                or mask & 192 == 192
                or mask & 48 == 48
                or edge & ~4096
            )
            if cancel or not mask & 4096:
                self.tile_pressed = False
                if hub:
                    hub.send(tilePress="cancel" if cancel else "up")
        refresh_window = changed or t >= self.last_status or t >= getattr(self, "pointer_check", 0)
        if refresh_window:
            self.active = self.desktop.active()
            self.pointer_check = t + 0.12
            pid, xid, fullscreen = self.active
            self.pointer_process = ""
            if pid and pid != os.getpid():
                try:
                    self.pointer_process = Path("/proc", str(pid), "comm").read_text().strip().lower()
                except OSError:
                    pass
        if changed or t >= self.last_status:
            self.last_status = t + (0.09 if pad and pad.window.get_visible() else 1.5)
            if hub:
                hub.send(
                    status=True,
                    desktop=self.desktop.ready and self.pad_on and not self.paused,
                    charge="",
                    pc=-1,
                    desktopState="off"
                    if not self.pad_on
                    else "paused"
                    if self.paused
                    else "permission"
                    if not self.desktop.ready
                    else "ready",
                    network=Gio.NetworkMonitor.get_default().get_network_available(),
                    **status,
                )
        pid, _, fullscreen = self.active
        if in_hub and not pid and not getattr(self, "hub_active", False):
            park_game(self, pid)
        self.hub_active = in_hub
        tracked = any(not s["parked"] and owns_window(s, pid) for s in self.sessions.values())
        current = self.pointer_process
        playing = tracked or any(current.startswith(p.lower()) for p in CAT["gameProcesses"])
        if current in ("dolphin-emu", "dolphin-emu-qt2", "dolphinqt2", "dolphin") and isinstance(
            self.desktop, XDesktop
        ):
            stamp = (pid, self.active[1], tracked, fullscreen)
            if refresh_window or getattr(self, "pointer_stamp", None) != stamp:
                self.pointer_stamp = stamp
                self.dolphin_ui = self.desktop.dolphin_pointer(*stamp)
            if self.dolphin_ui is True:
                playing = False
        game = bool(
            (playing and self.settings.get("guard", True))
            or (pid and fullscreen and self.settings.get("fullscreen", True) and pid != os.getpid())
        )
        media = bool(
            not in_hub
            and not self.dialog
            and not (pad and pad.window.is_active())
            and self.streaming.active(bool(mask or self.buttons))
        )
        if media != self.media_focus:
            reset_input(self)
            self.media_focus = media
        if media:
            game = False
        if getattr(self, "game_guard", game) != game:
            reset_input(self)
        self.game_guard = game
        if pad and pad.window.get_visible() and (changed or t >= self.focus_time):
            self.focus_time = t + 0.09
            portal = self.desktop if isinstance(self.desktop, Portal) else None
            pad.send(
                status=True,
                paused=self.paused,
                game=game,
                media=media,
                typing=self.board.window.is_visible(),
                desktopReady=self.desktop.ready,
                portal=bool(portal),
                portalPending=bool(portal and portal.pending),
                portalError=portal.error if portal else "",
                battery="",
                x=x,
                y=-y,
                rx=rx,
                ry=-ry,
                **status,
            )
        if not status["connected"]:
            if self.pad.changed and self.board.window.is_visible():
                self.board.hide()
            self.rearm = True
            self.release()
            return
        if getattr(self, "rearm", False):
            self.rearm = bool(mask or nav or max(abs(x), abs(y), abs(rx), abs(ry)) >= 0.45)
            self.release()
            return
        if mask & 192 == 192 and self.streaming.opened and (media or in_hub or not pid):
            self.release()
            self.board.hide()
            self.rearm = True
            self.streaming.stop()
            return
        if mask & 192 == 192:
            reset_input(self)
            self.board.hide()
            if not in_hub:
                park_game(self, pid)
            self.show("hub")
            return
        if mask & 48 == 48:
            cancel_click(self)
            self.enter_held = False
            if not self.combo:
                self.combo = t
            if self.combo > 0 and t - self.combo > 0.62:
                self.set_paused(not self.paused)
            return
        self.combo = 0
        if not self.paused and self.board.window.is_visible():
            self.release()
            # If Menu arrives a frame before View, don't send Enter while the
            # user is forming the pause chord. A lone Menu commits on release.
            if edge & 16:
                self.enter_held = True
                edge &= ~16
            elif self.enter_held and not mask & 16:
                self.enter_held = False
                edge |= 16
            self.board.input(edge, mask, t)
            return
        if in_hub:
            self.release()
            for bit, key in NAMES.items():
                if edge & bit:
                    if bit == 4096:
                        self.tile_pressed = True
                        hub.send(tilePress="down")
                    else:
                        hub.send(key=key)
            return
        if self.dialog and edge & 8192:
            # Back belongs to the dialog even when desktop mouse input is available.
            reset_input(self)
            self.dialog.response(Gtk.ResponseType.CANCEL)
            return
        if self.dialog and (not self.desktop.ready or self.paused or not self.pad_on):
            if edge & 16 and isinstance(self.dialog, Gtk.FileChooserDialog):
                self.dialog.response(Gtk.ResponseType.OK)
            else:
                for bit, key in [
                    (1, "Up"),
                    (2, "Down"),
                    (4, "Left"),
                    (8, "Right"),
                    (4096, "Return"),
                    (512, "Tab"),
                    (256, "ISO_Left_Tab"),
                ]:
                    if edge & bit:
                        ev = Gdk.Event.new(Gdk.EventType.KEY_PRESS)
                        ev.keyval = Gdk.keyval_from_name(key)
                        ev.window = self.dialog.get_window()
                        ev.state = Gdk.ModifierType.SHIFT_MASK if bit == 256 else Gdk.ModifierType(0)
                        self.dialog.propagate_key_event(ev)
            return
        if edge & 16384 and self.pad_on and not self.paused and pad and pad.window.is_active():
            cancel_click(self)
            pad.js("if(!document.querySelector('main').hidden)document.querySelector('#kbd').click()")
            return
        if (
            pad
            and pad.window.is_active()
            and isinstance(self.desktop, Portal)
            and not self.desktop.ready
            and edge & 4096
        ):
            self.desktop.connect(self.alert)
            return
        if media and not self.desktop.ready and edge & 16:
            self.streaming.menu()
            return
        if not self.pad_on or self.paused or game or not self.desktop.ready:
            self.suppressed = mask
            self.release()
            return
        if getattr(self, "suppressed", 0) & mask:
            self.release()
            return
        self.suppressed = 0
        if edge:
            cancel_click(self)
        if edge & 16384:
            self.open_board(pad if pad and pad.window.is_active() else None)
            return
        dead = min(0.85, max(0.05, self.settings.get("dead", 21) * 0.01))

        def axis(value):
            return (1 if value >= 0 else -1) * max(0, (abs(value) - dead) / (1 - dead)) ** 1.65

        speed = self.settings.get("speed", 1150) * dt * (0.26 if not media and mask & 65536 else 1)
        self.speed_x += axis(x) * speed
        self.speed_y += axis(y) * speed
        dx, dy = int(self.speed_x), int(self.speed_y)
        self.speed_x -= dx
        self.speed_y -= dy
        if dx or dy:
            cancel_click(self)
            self.desktop.move(dx, dy)
        self.wheel += axis(ry) * dt * self.settings.get("scroll", 14)
        if abs(self.wheel) >= 1:
            cancel_click(self)
            direction = 1 if self.wheel > 0 else -1
            self.desktop.scroll(direction)
            self.wheel -= direction
        clicks = ((1, 4096),) if media else ((1, 4096 | 131072), (3, 8192))
        for b, bit in clicks:
            down = bool(mask & bit)
            if down != (b in self.buttons):
                target = (
                    self.text_target() if down and b == 1 and self.settings.get("auto", True) else None
                )
                self.desktop.mouse(b, down)
                if down:
                    self.buttons.add(b)
                    if target:
                        self.watch_field(target, t)
                else:
                    self.buttons.discard(b)
        if media:
            self.streaming.input(edge, mask, t)
            return
        for bit, key in [
            (1, "Up"),
            (2, "Down"),
            (4, "Left"),
            (8, "Right"),
            (16, "Return"),
            (32, "Tab"),
            (256, "Tab"),
            (512, "Tab"),
            (32768, "Super_L"),
        ]:
            if edge & bit and (bit > 8 or mask & bit):
                self.tap(key, *(["Shift_L"] if bit == 256 else ["Alt_L"] if bit == 32 else []))


if __name__ == "__main__":
    os.umask(0o077)
    raise SystemExit(Vibe().run(sys.argv))
