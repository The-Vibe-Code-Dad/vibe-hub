"""Run with python3 -B linux/test_release.py on a system with the Hub dependencies.

Synthetic games and checkpoints only. No window, controller, network or emulator
is needed. Each case has its own temporary home, library and player database.
"""

from contextlib import ExitStack
import json
import os
from pathlib import Path
import struct
import tempfile
import traceback
from types import SimpleNamespace
import unittest
from unittest.mock import Mock, patch
import zipfile
import zlib

import app
import controls
import engine
import extras
import service
from statecheck import valid


def checkpoint(payload):
    return (
        b"RASTATE\x01"
        + struct.pack("<4sI", b"MEM ", len(payload))
        + payload
        + bytes(-len(payload) & 7)
        + struct.pack("<4sI", b"END ", 0)
    )


def compressed(raw):
    # Split one block header across two compressed chunks.
    chunk = 43
    out = b"#RZIPv\x01#" + struct.pack("<IQ", chunk, len(raw))
    for start in range(0, len(raw), chunk):
        block = zlib.compress(raw[start : start + chunk])
        out += struct.pack("<I", len(block)) + block
    return out


OLD = checkpoint(b"old")
NEW = checkpoint(b"next checkpoint")


class FakeChild:
    """Emulator stdin writes to the private state slot. Nothing gets launched."""

    pid = 123
    returncode = None
    data = NEW
    exit_status = 0
    quit_presses = 1

    def __init__(self, slot):
        self.slot = slot
        self.commands = []
        self.stdin = Mock(write=self.command)

    def command(self, line):
        self.commands.append(line)
        if line == b"SAVE_STATE\n":
            if self.data is not None:
                self.slot.write_bytes(self.data)
        elif line == b"QUIT\n":
            # The recovery copy must exist before the emulator is asked to quit.
            recovery = Path(str(self.slot) + ".handoff")
            if not valid(recovery) or recovery.read_bytes() != self.data:
                raise AssertionError("Quit requested without a verified recovery copy")
            if self.commands.count(line) >= self.quit_presses:
                self.returncode = self.exit_status
        else:
            raise AssertionError(line)
        return len(line)

    def wait(self, timeout):
        if self.returncode is None:
            raise app.subprocess.TimeoutExpired(["retroarch"], timeout)
        return self.returncode

    def poll(self):
        return self.returncode


class Hub:
    """Exercise the production bridge and session logic without starting GTK."""

    action = app.Vibe.action
    play = app.Vibe.play
    handoff = app.Vibe.handoff
    monitor = app.Vibe.monitor
    auto_backup = app.Vibe.auto_backup
    update_idle = app.Vibe.update_idle

    def __init__(self, svc):
        self.service = svc
        self.sessions = {}
        self.backups = 0
        self.offer = self.package = None
        self.views = {"hub": Mock(role="hub")}
        self.desktop = Mock()
        self.desktop.active.return_value = (0, 0, "")
        self.capture = Mock()
        self.show = Mock()

    def ui_call(self, fn):
        return fn()

    def request(self, op, **fields):
        return self.action(self.views["hub"], op, fields)


class ReleaseTests(unittest.TestCase):
    def setUp(self):
        stack = ExitStack()
        self.addCleanup(stack.close)
        self.root = Path(stack.enter_context(tempfile.TemporaryDirectory())).resolve()
        data, config = self.root / "data", self.root / "config"
        stack.enter_context(
            patch.dict(
                os.environ,
                HOME=str(self.root),
                USERPROFILE=str(self.root),
                XDG_DATA_HOME=str(data),
                XDG_CONFIG_HOME=str(config),
            )
        )
        for module in (engine, service, extras, app):
            stack.enter_context(patch.object(module, "DATA", data))
        for module in (engine, app):
            stack.enter_context(patch.object(module, "CONFIG", config))
        stack.enter_context(patch.multiple(service, ART=data / "Art", RESUME=data / "Resume"))
        self.pick, self.confirm = Mock(), Mock(return_value=True)
        self.svc = service.Service(self.pick, self.confirm)
        self.hub = Hub(self.svc)
        self.folder = self.root / "library"
        self.folder.mkdir()
        self.rom = self.folder / "Sample.gb"
        self.rom.write_bytes(b"fixture")
        self.pick.return_value = [self.folder]
        state = self.svc.update("addFolder", dict(platform="Game Boy", deep=True))
        self.game = state["games"][0]
        self.key = self.game["id"]
        self.request = dict(game=self.key, owner="one")
        self.slot = self.svc.slot("one", self.key) / "Sample.state.auto"
        self.profiles = dict(
            current="one", players=[dict(id="one", name="One"), dict(id="two", name="Two")]
        )
        engine.write("profiles", self.profiles)
        self.svc.owner = "one"
        self.tool = self.root / "retroarch"
        self.tool.write_bytes(b"fake executable")
        self.tool.chmod(0o755)
        (self.root / "retroarch.cfg").write_text('libretro_directory = ":/cores"\n')
        self.pick.return_value = self.tool
        self.svc.update("player", dict(system="Game Boy", args='"{rom}"'))

    def extra(self, cmd, **fields):
        return self.hub.request("extras", cmd=cmd, game=self.key, **fields)

    def test_update_requires_confirmed_offer_and_idle_session(self):
        offer = ("url", 100, "hash", "3.0.0", "package.deb")
        info = dict(available=True, latest="3.0.0")
        with (
            patch.object(app.updates, "check", return_value=(info, offer)),
            patch.object(app.updates, "install", return_value=self.root / "package.deb") as install,
        ):
            with self.assertRaises(ValueError):
                self.hub.request("installUpdate", version="3.0.0")
            self.assertEqual(self.hub.request("checkUpdate"), info)
            with self.assertRaises(ValueError):
                self.hub.request("installUpdate", version="4.0.0")
            self.hub.sessions["test"] = {}
            with self.assertRaises(ValueError):
                self.hub.request("installUpdate", version="3.0.0")
            self.hub.sessions.clear()
            self.hub.backups = 1
            with self.assertRaises(ValueError):
                self.hub.request("installUpdate", version="3.0.0")
            install.assert_not_called()
            self.hub.backups = 0
            self.assertEqual(self.hub.request("installUpdate", version="3.0.0"), dict(deb="package.deb"))
            self.assertEqual(install.call_args.args[0], offer)

    def test_scan_overrides_and_thumbnails(self):
        alternate = self.root / "alternate"
        alternate.write_bytes(b"fixture")
        alternate.chmod(0o755)
        self.pick.return_value = alternate
        result = self.extra("override", key="browse", args='--fullscreen "{rom}"')
        self.assertTrue(result["checks"][self.key])
        self.assertEqual(result["cfg"]["players"]["Game Boy"]["exe"], str(self.tool))
        fresh = service.Service(self.pick, self.confirm)
        fresh.activate("two")
        self.assertNotIn(self.key, fresh.lib.cfg["overrides"])
        fresh.activate("one")
        self.assertEqual(fresh.lib.player_for(self.game)["exe"], str(alternate))
        self.assertEqual(fresh.lib.games[self.key]["added"], self.game["added"])
        with self.assertRaises(ValueError):
            self.extra("override", key="unavailable")
        self.assertEqual(self.svc.lib.player_for(self.game)["exe"], str(alternate))
        suggestion = next(o for o in result["suggestions"]["Game Boy"] if o["current"])
        self.extra("override", key=suggestion["key"])
        self.assertEqual(self.svc.lib.player_for(self.game), suggestion["player"])
        self.assertNotIn(self.key, self.extra("override", key="")["cfg"]["overrides"])
        art = self.root / "images" / "Game Boy" / "Named_Boxarts" / "Sample.png"
        art.parent.mkdir(parents=True)
        art.write_bytes(b"fixture")
        self.pick.return_value = self.root / "images"
        image = self.extra("thumbnail")["games"][0]["art"]
        self.assertEqual(self.svc.media_file(image.removeprefix("/media/")), art)
        self.assertFalse(self.extra("resetThumbnail")["games"][0]["art"])

    def test_catalog_retains_offline_but_forgets_unlinked(self):
        away = self.folder.rename(self.root / "disconnected")
        offline = self.svc.update("scan", {})["games"][0]
        self.assertFalse(offline["online"])
        self.assertEqual(offline["id"], self.key)
        away.rename(self.folder)
        online = self.svc.update("scan", {})["games"][0]
        self.assertTrue(online["online"])
        self.assertEqual(online["added"], self.game["added"])
        self.folder.rename(away)
        self.svc.update("unlink", dict(path=str(self.folder)))
        self.assertFalse(self.svc.update("scan", {})["games"])
        self.assertFalse(engine.read("catalog"))

    def test_player_restore_and_undo(self):
        self.pick.return_value = self.root / "players.zip"
        self.svc.backup(False)
        second = self.profiles["players"][1]
        with zipfile.ZipFile(self.pick.return_value) as z:
            self.assertEqual(len(json.loads(z.read("profiles.json"))["players"]), 1)
        self.svc.save_profile(dict(id="one", fav=[self.key]))
        recovered = self.svc.backup(True)
        self.assertFalse(recovered["players"][0].get("fav"))
        self.hub.sessions[self.key] = {}
        for op in ("restore", "extras"):
            with self.assertRaises(ValueError):
                self.hub.request(op, cmd="undo")
        self.hub.sessions.clear()
        self.confirm.return_value = False
        self.assertIsNone(self.extra("undo"))
        self.confirm.return_value = True
        self.assertEqual(self.extra("undo")["players"][0]["fav"], [self.key])
        self.assertEqual(engine.read("profiles")["players"][1], second)

    def test_portable_saves(self):
        self.slot.parent.mkdir(parents=True)
        for suffix in ("", ".previous", ".handoff", ".tmp"):
            Path(str(self.slot) + suffix).write_bytes(NEW)
        (self.slot.parent / "empty.srm").touch()
        manual = self.root / "manual.SaveGame"
        manual.write_bytes(b"manual")
        archive = self.root / "saves.zip"
        self.pick.side_effect = [
            [manual, self.rom],
            archive,
            archive,
            self.root,
            service.Cancelled(),
            self.root / "hub.zip",
        ]
        self.extra("files")
        group = self.slot.parent.parent.name + "-" + self.slot.parent.name
        prefix = f"States/{group}/{self.slot.name}"
        with zipfile.ZipFile(archive) as z:
            self.assertEqual(
                set(z.namelist()),
                {
                    "owner.json",
                    prefix,
                    prefix + ".previous",
                    prefix + ".handoff",
                    "Manual/3/manual.SaveGame",
                },
            )
        self.slot.write_bytes(OLD)
        self.extra("recover")
        (recovered,) = self.root.glob("Recovered-*")
        self.assertEqual((recovered / prefix).read_bytes(), NEW)
        self.assertEqual((recovered / "Manual/3/manual.SaveGame").read_bytes(), b"manual")
        self.assertEqual(self.slot.read_bytes(), OLD)
        self.extra("files")
        with zipfile.ZipFile(self.root / "hub.zip") as z:
            self.assertEqual(len(z.namelist()), 4)

    def test_unsafe_saves_rejected_before_destination_prompt(self):
        archive = self.root / "unsafe.zip"
        self.pick.return_value = archive
        for name in (
            "Manual/../X.sav",
            r"Manual/key/..\X.sav",
            "Manual/key/program.exe",
            "/States/a/X.sav",
            "States/a/C:X.sav",
            "States/a/dir/X.sav",
        ):
            with self.subTest(name=name):
                with zipfile.ZipFile(archive, "w") as z:
                    z.writestr(name, b"fixture")
                with self.assertRaises(ValueError):
                    self.extra("recover")
        with zipfile.ZipFile(archive, "w") as z:
            z.writestr("States/AA-BB/X.sav", b"fixture")
        with patch.object(extras, "_max_bytes", 2), self.assertRaises(ValueError):
            self.extra("recover")
        self.confirm.assert_not_called()
        self.assertFalse(list(self.root.glob("Recovered-*")))

    @patch("extras.subprocess.Popen")
    @patch("extras.subprocess.run")
    def test_ludusavi(self, run, gui):
        tool = self.tool.with_name("ludusavi")
        tool.write_bytes(b"fixture")
        tool.chmod(0o755)
        self.pick.return_value = tool
        self.extra("tool")
        result = dict(
            overall=dict(processedGames=1, processedBytes=6),
            games={
                "Sample": dict(
                    decision="Processed",
                    change="New",
                    files={"/private/test.sav": dict(change="New", bytes=6)},
                )
            },
        )
        run.return_value = Mock(returncode=0, stdout=json.dumps(result), stderr="")
        self.hub.sessions[self.key] = {}
        self.assertEqual(
            self.extra("preview", backupTitle="  Sample $1  "), "Preview · 1 file (6 bytes)\ntest.sav"
        )
        base = [str(tool), "--no-manifest-update", "backup", "--no-cloud-sync", "--api"]
        self.assertEqual(run.call_args.args[0], base + ["--preview", "--", "Sample $1"])
        with self.assertRaises(ValueError):
            self.extra("saveNow")
        for name in ("-option", "x\ny", "x" * 301):
            with self.assertRaises(ValueError):
                self.extra("preview", backupTitle=name)
        run.assert_called_once()
        self.hub.sessions.clear()
        self.assertEqual(self.extra("saveNow"), "Backed up 1 file (6 bytes).")
        self.assertEqual(run.call_args.args[0], base + ["--force", "--", "Sample"])
        self.assertFalse(run.call_args.kwargs.get("shell"))
        for raw in ("broken", json.dumps(dict(overall=dict(processedGames=0), games={}))):
            run.return_value.stdout = raw
            with self.assertRaises(ValueError):
                self.extra("saveNow")
        run.return_value.stdout = json.dumps(result)
        self.assertTrue(self.extra("openTool"))
        self.assertEqual(gui.call_args.args[0], [str(tool), "gui"])
        self.assertIsNone(self.svc.backup_job({}, self.game))
        self.assertIsNone(self.svc.backup_job(dict(automatic=True), dict(self.game, kind="app")))
        self.assertEqual(self.svc.backup_job(dict(automatic=True), self.game), (str(tool), "Sample"))
        run.return_value.returncode = 1
        with self.assertRaises(ValueError):
            self.extra("saveNow")

    def test_automatic_backup_reports_the_result(self):
        job = ("tool", "Sample")
        for result, notice in [
            ("Backed up 1 file.", "Backed up 1 file."),
            (ValueError("No saves."), "No saves."),
            (OSError("Internal details"), "Automatic backup failed. Check Ludusavi."),
        ]:
            with (
                patch.object(app, "GLib", Mock(idle_add=lambda fn: fn())),
                patch.object(self.svc, "ludusavi", side_effect=[result]) as backup,
            ):
                self.hub.backups = 1
                self.hub.auto_backup(job, self.key, "one")
                self.assertEqual(self.hub.backups, 0)
                backup.assert_called_once_with(*job, False)
                self.hub.views["hub"].send.assert_called_with(
                    notice=notice,
                    backupGame=self.key,
                    backupOwner="one",
                    backupOK=isinstance(result, str),
                )

    def test_automatic_backup_pending_only_on_clean_exit(self):
        for code in (1, 0):
            child, _ = self.launch_child()
            child.returncode = code
            job = ("tool", "Sample")
            self.hub.sessions[self.key]["backup"] = job
            send = self.hub.views["hub"].send
            send.reset_mock()
            with patch("app.threading.Thread") as worker:
                self.hub.monitor()
                if code:
                    worker.assert_not_called()
                    self.assertFalse(any(c.kwargs.get("backupPending") for c in send.call_args_list))
                    self.assertTrue(any(c.kwargs.get("end") for c in send.call_args_list))
                    send.assert_called_with(launchFailed=self.key, launchOwner="one", exitCode=code)
                else:
                    send.assert_called_with(backupGame=self.key, backupOwner="one", backupPending=True)
                    worker.assert_called_once_with(
                        target=self.hub.auto_backup, args=(job, self.key, "one"), daemon=True
                    )
                    worker.return_value.start.assert_called_once()

    @patch("extras.HTTPSConnection")
    def test_progress_is_read_only_and_secrets_stay_out_of_errors(self, client):
        conn = client.return_value
        response = conn.getresponse.return_value.__enter__.return_value
        response.status = 200
        progress = dict(
            Title="Sample", NumAchievements="13", NumAwardedToUser=2, NumAwardedToUserHardcore=1
        )
        response.read.return_value = json.dumps(progress).encode()
        fields = dict(raId="12", user="x&g", token="fixture+key")
        self.assertEqual(
            self.extra("ra", **fields), dict(title="Sample", total=13, normal=2, hard=1, items=[])
        )
        client.assert_called_once_with("retroachievements.org", timeout=18)
        conn.request.assert_called_once_with(
            "GET", "/API/API_GetGameInfoAndUserProgress.php?g=12&u=x%26g&y=fixture%2Bkey"
        )
        progress["Achievements"] = {
            "1": dict(Title="Example", Points="5", DateEarned="date", DateEarnedHardcore="date")
        }
        response.read.return_value = json.dumps(progress).encode()
        self.assertEqual(
            self.extra("ra", **fields)["items"], [dict(title="Example", points=5, earned=True, hard=True)]
        )
        with self.assertRaises(ValueError):
            self.extra("ra", **dict(fields, raId="-1"))
        response.status = 302
        with self.assertRaises(ValueError):
            self.extra("ra", **fields)
        self.assertEqual(conn.request.call_count, 3)
        conn.request.side_effect = OSError(fields["token"])
        try:
            self.extra("ra", **fields)
        except ValueError:
            self.assertNotIn(fields["token"], traceback.format_exc())
        else:
            self.fail("Network error was ignored")
        for file in engine.DATA.glob("*.json"):
            self.assertNotIn(fields["token"].encode(), file.read_bytes())

    def test_linked_state_needs_current_approval_and_preserves_original(self):
        external = self.root / "linked.state1"
        external.write_bytes(OLD)
        self.pick.return_value = external
        self.svc.save_link(self.request)
        info = self.svc.metadata("one", self.key)
        self.assertTrue(info["shared"] and info["linked"])
        self.assertFalse(self.svc.metadata("two", self.key)["linked"])
        launch = dict(self.request, resume=True)
        with self.assertRaises(ValueError):
            self.svc.checkpoint_args(launch)
        override = self.svc.checkpoint_args(dict(launch, hardcore=True))
        self.assertIn('savestate_auto_save = "false"', Path(override[1]).read_text())
        self.assertFalse(self.slot.exists())
        external.write_bytes(NEW)
        changed = external.stat().st_mtime + 10
        os.utime(external, (changed, changed))
        with self.assertRaises(ValueError):
            self.svc.checkpoint_args(dict(launch, approved=info["save"]))
        fresh = self.svc.metadata("one", self.key)
        args = self.svc.checkpoint_args(dict(launch, approved=fresh["save"]))
        self.assertIn('savestate_auto_load = "true"', Path(args[1]).read_text())
        self.assertEqual(self.slot.read_bytes(), NEW)
        self.slot.write_bytes(OLD)
        self.svc.checkpoint_args(launch)
        self.assertEqual(Path(str(self.slot) + ".previous").read_bytes(), OLD)
        self.assertEqual(external.read_bytes(), NEW)
        (self.slot.parent / "core.id").write_text("other core")
        self.assertTrue(self.svc.metadata("one", self.key)["incompatible"])
        with self.assertRaises(ValueError):
            self.svc.checkpoint_args(launch)

    def test_damaged_import_and_private_state_keep_good_recovery(self):
        linked = self.root / "damaged.state2"
        linked.write_bytes(NEW[:-8])
        self.pick.return_value = linked
        self.svc.save_link(self.request)
        meta = self.svc.metadata("one", self.key)
        with self.assertRaises(ValueError):
            self.svc.checkpoint_args(dict(self.request, resume=True, approved=meta["save"]))
        self.assertFalse(self.slot.exists())
        self.assertEqual(linked.read_bytes(), NEW[:-8])
        self.slot.parent.mkdir(parents=True, exist_ok=True)
        previous = Path(str(self.slot) + ".previous")
        previous.write_bytes(OLD)
        self.slot.write_bytes(b"damaged")
        with self.assertRaises(ValueError):
            self.svc.checkpoint_args(dict(self.request, resume=True))
        self.assertEqual(previous.read_bytes(), OLD)
        self.assertFalse(list(self.slot.parent.glob("*.tmp")))

    def test_private_saves_are_per_player_by_default(self):
        for owner in ("one", "two"):
            args = self.svc.checkpoint_args(dict(self.request, owner=owner, privateSaves=True))
            folder = self.svc.slot(owner, self.key)
            self.assertEqual(Path(args[1]).parent, folder)
            self.assertIn(f'savefile_directory = "{folder}"', Path(args[1]).read_text())
        self.assertNotEqual(self.slot.parent, self.svc.slot("two", self.key))
        args = self.svc.checkpoint_args(self.request)
        self.assertIn("savefile_directory", Path(args[1]).read_text())

    def test_raw_and_compressed_checkpoint_integrity(self):
        raw = checkpoint(b"12345678901234567")
        packed = compressed(raw)
        path = self.root / "test.state"
        for data in (raw, packed):
            path.write_bytes(data)
            self.assertTrue(valid(path))
        for data in (
            b"",
            b"junk",
            raw[:-1],
            packed[:-1],
            packed + b"x",
            raw + b"trailing",
            raw.replace(b"MEM ", b"END "),
            raw.replace(b"END ", b"JUNK"),
            raw[:-9] + b"\x01" + raw[-8:],
            packed[:-1] + bytes([packed[-1] ^ 1]),
        ):
            with self.subTest(data=data):
                path.write_bytes(data)
                self.assertFalse(valid(path))

    def launch_child(self):
        child = FakeChild(self.slot)
        with patch("app.subprocess.Popen", return_value=child) as spawn:
            self.hub.request("play", **self.request)
        self.assertIn("--appendconfig", spawn.call_args.args[0])
        self.assertEqual(spawn.call_args.kwargs["stdin"], app.subprocess.PIPE)
        info = self.hub.sessions[self.key]["info"]
        self.assertTrue(info["managed"])
        self.slot.write_bytes(OLD)
        return child, dict(self.request, session=info["key"])

    @patch("app.time.sleep", return_value=None)
    def test_handoff_across_players_and_recovery(self, sleep):
        child, request = self.launch_child()
        engine.write("profiles", dict(self.profiles, current="two"))
        switch = dict(request, owner="two")
        self.hub.sessions[self.key]["xid"] = 3
        with self.assertRaises(ValueError):
            self.hub.request("stop", **switch)
        self.hub.desktop.activate.assert_not_called()
        with self.assertRaises(ValueError):
            self.hub.request("handoff", **dict(switch, session="stale"))
        with self.assertRaises(ValueError):
            self.hub.request("recoverState", **switch)
        self.assertFalse(child.commands)
        with self.assertRaises(ValueError):
            self.hub.request("handoff", **switch)
        engine.write("profiles", self.profiles)
        with self.assertRaises(ValueError):
            self.hub.request("parkProfile", sessions=["old-session"])
        self.assertFalse(child.commands)
        self.assertTrue(self.hub.request("parkProfile", sessions=[switch["session"]]))
        self.assertEqual(child.commands, [b"SAVE_STATE\n", b"QUIT\n"])
        self.assertNotIn(self.key, self.hub.sessions)
        self.assertFalse(self.svc.slot("two", self.key).exists())
        self.assertEqual(Path(str(self.slot) + ".previous").read_bytes(), OLD)
        self.assertEqual(Path(str(self.slot) + ".handoff").read_bytes(), NEW)
        engine.write("profiles", self.profiles)
        self.hub.request("recoverState", previous=True, **request)
        self.assertEqual(self.slot.read_bytes(), OLD)
        self.assertEqual(Path(str(self.slot) + ".before-recovery").read_bytes(), NEW)
        self.hub.request("recoverState", **request)
        self.assertEqual(self.slot.read_bytes(), NEW)
        Path(str(self.slot) + ".handoff").write_bytes(b"damaged")
        with self.assertRaises(ValueError):
            self.hub.request("recoverState", **request)
        self.assertEqual(self.slot.read_bytes(), NEW)

    @patch("app.time.sleep", return_value=None)
    def test_handoff_honors_double_quit_confirmation(self, sleep):
        child, request = self.launch_child()
        child.quit_presses = 2
        self.assertTrue(self.hub.request("handoff", **request))
        self.assertEqual(child.commands, [b"SAVE_STATE\n", b"QUIT\n", b"QUIT\n"])
        self.assertNotIn(self.key, self.hub.sessions)

    @patch("app.time.sleep", return_value=None)
    def test_quit_confirmation_stops_when_player_changes(self, sleep):
        child, request = self.launch_child()
        child.quit_presses = 2

        def changed(timeout):
            engine.write("profiles", dict(self.profiles, current="two"))
            raise app.subprocess.TimeoutExpired(["retroarch"], timeout)

        child.wait = changed
        with self.assertRaises(ValueError):
            self.hub.request("handoff", **request)
        self.assertEqual(child.commands, [b"SAVE_STATE\n", b"QUIT\n"])
        self.assertIsNone(child.poll())
        self.assertFalse(self.hub.sessions[self.key]["busy"])
        self.assertTrue(valid(Path(str(self.slot) + ".handoff")))

    @patch("app.time.sleep", return_value=None)
    def test_no_quit_for_stale_or_corrupt_state(self, sleep):
        child, request = self.launch_child()
        for data in (None, b"damaged", b"still damaged"):
            child.data = data
            with self.assertRaises(ValueError):
                self.hub.request("handoff", **request)
            self.assertIsNone(child.returncode)
            self.assertFalse(self.hub.sessions[self.key]["busy"])
            self.assertFalse(Path(str(self.slot) + ".handoff").exists())
            self.assertEqual(Path(str(self.slot) + ".previous").read_bytes(), OLD)
        self.assertEqual(child.commands, [b"SAVE_STATE\n"] * 3)

    @patch("app.time.sleep", return_value=None)
    def test_failed_exit_retains_verified_checkpoint(self, sleep):
        child, request = self.launch_child()
        child.exit_status = 1
        with self.assertRaises(ValueError):
            self.hub.request("handoff", **request)
        self.assertEqual(child.commands, [b"SAVE_STATE\n", b"QUIT\n"])
        self.assertEqual(Path(str(self.slot) + ".handoff").read_bytes(), NEW)


class TestBoard(controls.Keyboard):
    """Use the production QWERTY layout and actions without creating a window."""

    def __init__(self):
        self.sent = []
        self.send = self.sent.append
        self.on_hide = None
        self.window = Mock()
        self.window.hide.side_effect = lambda: setattr(self.window.is_visible, "return_value", False)
        self.family = "generic"
        self.hints = Mock()
        self.show(100)

    def draw(self):
        self.window.is_visible.return_value = True
        self.buttons = [[SimpleNamespace(get_label=lambda k=k: k) for k in row] for row in self.rows()]

    def highlight(self):
        pass


class ControllerTests(unittest.TestCase):
    def setUp(self):
        self.sdl = s = Mock()
        self.connected = [101, 202]
        self.pressed = {101: set(), 202: set()}
        self.axes = {}
        s.SDL_InitSubSystem.return_value = 0
        s.SDL_NumJoysticks.side_effect = lambda: len(self.connected)
        s.SDL_JoystickGetDeviceInstanceID.side_effect = self.connected.__getitem__
        s.SDL_IsGameController.return_value = 1
        s.SDL_GameControllerOpen.side_effect = self.connected.__getitem__
        s.SDL_GameControllerGetType.side_effect = {101: 7, 202: 5}.__getitem__
        s.SDL_GameControllerGetVendor.return_value = 0
        s.SDL_GameControllerName.side_effect = {101: b"DualSense\x00", 202: b"Switch\nPro"}.__getitem__
        s.SDL_GameControllerGetAttached.side_effect = self.connected.__contains__
        s.SDL_GameControllerGetAxis.side_effect = lambda ptr, index: self.axes.get((ptr, index), 0)
        s.SDL_GameControllerGetButton.side_effect = lambda ptr, index: index in self.pressed[ptr]
        with patch.object(controls.ct, "CDLL", return_value=s):
            self.pad = controls.Controller()

    def test_background_session_opens_web_ui_only_on_demand(self):
        session = SimpleNamespace(views={}, service=Mock(), web_ready=False, pad_on=False, full=True)
        cmd = Mock()
        cmd.get_arguments.return_value = ["vibepad", "--tray"]
        with patch.object(app, "configure") as setup, patch.object(app, "View") as view:
            self.assertEqual(app.Vibe.do_command_line(session, cmd), 0)
            self.assertTrue(session.pad_on)
            setup.assert_not_called()
            view.assert_not_called()
            app.Vibe.show(session, "pad")
            app.Vibe.show(session, "pad")
            app.Vibe.show(session, "hub")
            setup.assert_called_once_with(session.service)
            self.assertEqual(view.call_count, 2)

    def test_background_startup_and_reconnect_without_hub(self):
        self.connected.clear()
        self.sdl.SDL_InitSubSystem.side_effect = [-1, 0]
        with (
            patch.object(controls.ct, "CDLL", return_value=self.sdl),
            patch.object(controls.time, "monotonic") as clock,
        ):
            clock.return_value = 100
            pad = controls.Controller()
            self.assertFalse(pad.ready)
            self.assertEqual(pad.read()[0], 0)
            clock.return_value = 103
            pad.read()
            self.assertTrue(pad.ready)
            self.assertFalse(pad.status("auto")["connected"])
            for ident in (101, 202, 101):
                self.connected.append(ident)
                self.pressed[ident] = {0}
                clock.return_value += 1
                self.assertEqual(pad.read()[:2], (0, 0))
                self.assertTrue(pad.status("auto")["connected"])
                self.pressed[ident].clear()
                pad.read()
                self.pressed[ident] = {0}
                self.assertEqual(pad.read()[:2], (4096, 4096))
                self.connected.clear()
                self.assertEqual(pad.read()[:2], (0, 0))
                self.assertFalse(pad.status("auto")["connected"])

    def test_controller_families_and_safe_names(self):
        for family, kinds, vid, name in (
            ("xbox", (1, 2), 0x045E, "Xbox Series"),
            ("ps", (3, 4, 7), 0x054C, "DualShock 4"),
            ("switch", (5, 11, 12, 13), 0x057E, "Joy-Con (R)"),
        ):
            for kind in kinds:
                self.assertEqual(controls.family_for(kind, 0, ""), family)
            self.assertEqual(controls.family_for(0, vid, ""), family)
            self.assertEqual(controls.family_for(0, 0, name), family)
        self.assertEqual(controls.family_for(0, 0, "USB Pad"), "generic")
        self.assertEqual(controls.display_name(None), "Controller")
        self.assertNotIn("<", controls.display_name(b"<test>\x00\xff"))
        self.assertLessEqual(len(controls.display_name(b"x" * 180)), 80)
        self.sdl.SDL_SetHint.assert_any_call(b"SDL_GAMECONTROLLER_USE_BUTTON_LABELS", b"0")
        calls = [c[0] for c in self.sdl.method_calls]
        self.assertLess(calls.index("SDL_SetHint"), calls.index("SDL_InitSubSystem"))

    def test_active_pad_switch_and_unplug(self):
        self.pressed[101] = {0}
        self.assertEqual(self.pad.read()[:2], (0, 0))
        self.pressed[101].clear()
        self.pad.read()
        self.assertEqual(self.pad.status("auto")["family"], "ps")
        self.axes[202, 0] = 24000
        self.pad.read()
        self.assertFalse(self.pad.changed)
        self.axes.clear()
        self.pressed[202] = {0}
        self.assertEqual(self.pad.read()[:2], (4096, 4096))
        self.assertTrue(self.pad.changed)
        self.assertEqual(
            self.pad.status("xbox"),
            dict(
                family="xbox",
                detected="switch",
                slot=2,
                device="Switch Pro",
                buttons=4096,
                connected=True,
            ),
        )
        self.assertEqual(self.pad.read()[:2], (4096, 0))
        self.pressed[101] = {2}
        self.assertEqual(self.pad.read()[:2], (16384, 16384))
        self.connected.remove(101)
        self.assertEqual(self.pad.read()[:2], (0, 0))
        self.sdl.SDL_GameControllerClose.assert_called_once_with(101)
        self.assertEqual(self.pad.status("auto")["slot"], 2)
        self.pressed[202].clear()
        self.pad.read()
        self.axes[202, 4] = 26000
        self.assertEqual(self.pad.read()[:2], (65536, 65536))
        self.connected.clear()
        self.assertEqual(self.pad.read()[:2], (0, 0))
        self.assertFalse(self.pad.status("auto")["connected"])

    def test_shortcuts_follow_position_and_hide_resets(self):
        board = TestBoard()
        for family, hint in (
            ("xbox", "X Backspace"),
            ("ps", "Square Backspace"),
            ("switch", "Y Backspace"),
        ):
            board.show(100)
            board.sent.clear()
            board.set_family(family)
            self.assertIn(hint, board.shortcuts())
            board.input(2, 2, 0)
            for key in (256, 4096, 4096, 65536, 4096, 256, 4096, 4096, 32768, 512, 16):
                board.input(key, key, 1)
            self.assertEqual(board.sent, ["Q", "q", "Q", "q", "Q", "Space", "Enter", "Enter"])
            self.assertTrue(board.caps)
            self.assertEqual(board.rows()[0], "1234567890")
            board.input(256, 256, 2)
            self.assertEqual(board.rows()[0], "!@#$%^&*()")
            board.input(8192, 8192, 3)
            self.assertFalse(board.window.is_visible() or board.shift or board.caps)

    def test_backspace_repeats_only_after_a_fresh_press(self):
        board = TestBoard()
        board.input(0, 16384, 0)
        board.input(0, 16384, 1)
        self.assertEqual(board.sent, [])
        board.input(16384, 16384, 2)
        board.input(0, 16384, 2.2)
        board.input(0, 16384, 2.5)
        board.input(0, 16384, 2.6)
        board.input(0, 0, 2.7)
        board.input(0, 16384, 4)
        self.assertEqual(board.sent, ["Backspace"] * 3)
        board.input(16384, 16384, 5)
        board.hide()
        board.show(100)
        board.input(0, 16384, 7)
        self.assertEqual(len(board.sent), 4)

    @patch("app.Gio")
    def test_status_and_safe_desktop_transition(self, gio):
        hub, pad = Mock(), Mock()
        hub.window.is_active.return_value = pad.window.is_active.return_value = False
        desktop = Mock(ready=True)
        desktop.active.return_value = (0, 0, False)
        board = TestBoard()
        board.hide()
        obj = SimpleNamespace(
            views=dict(hub=hub, pad=pad),
            desktop=desktop,
            pad=self.pad,
            board=board,
            settings=dict(family="switch", auto=False),
            sessions={},
            buttons=set(),
            last_tick=0,
            last_status=0,
            last_pad_status=None,
            focus_time=0,
            dialog=None,
            pad_on=True,
            paused=False,
            rearm=False,
            click_at=0,
            editor=None,
        )
        obj.streaming = app.MediaPlayer(obj)
        obj.media_focus = False
        obj.release = lambda: app.Vibe.release(obj)
        obj.open_board = lambda editor: app.Vibe.open_board(obj, editor)
        board.on_hide = lambda: app.Vibe.board_closed(obj)
        tick = lambda: app.Vibe.input(obj)
        tick()
        for view in (hub, pad):
            fields = view.send.call_args.kwargs
            self.assertEqual({k: fields[k] for k in self.pad.status("auto")}, self.pad.status("switch"))
        self.pressed[101] = {0}
        tick()
        desktop.mouse.assert_called_once_with(1, True)
        self.pressed[202] = {1}
        tick()
        desktop.mouse.assert_called_with(1, False)
        self.pressed[202].clear()
        tick()
        self.pressed[202] = {2}
        tick()
        tick()
        self.assertTrue(board.window.is_visible())
        self.assertFalse(board.sent)
        self.pressed[202].clear()
        tick()
        self.pressed[202] = {1}
        tick()
        tick()
        self.assertFalse(board.window.is_visible())
        self.assertEqual(desktop.mouse.call_count, 2)
        # A service takes precedence over full-screen game detection. Its trigger
        # changes volume and must never become the desktop left mouse button.
        self.pressed[202].clear()
        tick()
        obj.tap = Mock()
        obj.show = Mock()
        obj.streaming.scheme = "Video"
        obj.streaming.site = "example.test"
        obj.streaming.active = Mock(return_value=True)
        tick()
        self.pressed[202] = {3}
        tick()
        obj.tap.assert_called_once_with("k")
        self.pressed[202].clear()
        tick()
        self.axes[202, 5] = 30000
        tick()
        obj.tap.assert_called_with("AudioRaiseVolume")
        self.assertFalse(obj.buttons)
        self.axes.clear()
        tick()
        self.pressed[202] = {6}
        tick()
        self.pressed[202].clear()
        tick()
        obj.show.assert_called_once_with("hub")
        # A real mouse focus event alone cannot open the board.
        app.Vibe.focused(obj, SimpleNamespace(detail1=True, source=Mock()))
        self.assertFalse(app.Vibe.after_click(obj, 123))
        self.assertFalse(board.window.is_visible())


if __name__ == "__main__":
    unittest.main(verbosity=2)
