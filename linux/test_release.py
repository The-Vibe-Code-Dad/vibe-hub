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
import unittest
from unittest.mock import Mock, patch
import zipfile
import zlib

import app
import engine
import extras
import service
from statecheck import valid


def checkpoint(payload):
    return (b"RASTATE\x01" + struct.pack("<4sI", b"MEM ", len(payload)) + payload
            + bytes(-len(payload) & 7) + struct.pack("<4sI", b"END ", 0))


def compressed(raw):
    # Split one block header across two compressed chunks.
    chunk = 43
    out = b"#RZIPv\x01#" + struct.pack("<IQ", chunk, len(raw))
    for start in range(0, len(raw), chunk):
        block = zlib.compress(raw[start:start+chunk])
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
            recovery = Path(str(self.slot)+".handoff")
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

    def __init__(self, svc):
        self.service = svc
        self.sessions = {}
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
        data, config = self.root/"data", self.root/"config"
        stack.enter_context(patch.dict(os.environ, HOME=str(self.root), USERPROFILE=str(self.root),
                                       XDG_DATA_HOME=str(data), XDG_CONFIG_HOME=str(config)))
        for module in (engine, service, extras, app):
            stack.enter_context(patch.object(module, "DATA", data))
        for module in (engine, app):
            stack.enter_context(patch.object(module, "CONFIG", config))
        stack.enter_context(patch.multiple(service, ART=data/"Art", RESUME=data/"Resume"))
        self.pick, self.confirm = Mock(), Mock(return_value=True)
        self.svc = service.Service(self.pick, self.confirm)
        self.hub = Hub(self.svc)
        self.folder = self.root/"library"
        self.folder.mkdir()
        self.rom = self.folder/"Sample.gb"
        self.rom.write_bytes(b"fixture")
        self.pick.return_value = [self.folder]
        state = self.svc.update("addFolder", dict(platform="Game Boy", deep=True))
        self.game = state["games"][0]
        self.key = self.game["id"]
        self.request = dict(game=self.key, owner="one")
        self.slot = self.svc.slot("one", self.key)/"Sample.state.auto"
        self.profiles = dict(current="one", players=[dict(id="one", name="One"), dict(id="two", name="Two")])
        engine.write("profiles", self.profiles)
        self.tool = self.root/"retroarch"
        self.tool.write_bytes(b"fake executable")
        self.tool.chmod(0o755)
        (self.root/"retroarch.cfg").write_text('libretro_directory = ":/cores"\n')
        self.pick.return_value = self.tool
        self.svc.update("player", dict(system="Game Boy", args='"{rom}"'))

    def extra(self, cmd, **fields):
        return self.hub.request("extras", cmd=cmd, game=self.key, **fields)

    def test_scan_overrides_and_thumbnails(self):
        alternate = self.root/"alternate"
        alternate.write_bytes(b"fixture")
        alternate.chmod(0o755)
        self.pick.return_value = alternate
        result = self.extra("override", key="browse", args='--fullscreen "{rom}"')
        self.assertTrue(result["checks"][self.key])
        self.assertEqual(result["cfg"]["players"]["Game Boy"]["exe"], str(self.tool))
        fresh = service.Service(self.pick, self.confirm)
        fresh.update("scan", {})
        self.assertEqual(fresh.lib.player_for(self.game)["exe"], str(alternate))
        self.assertEqual(fresh.lib.games[self.key]["added"], self.game["added"])
        with self.assertRaises(ValueError):
            self.extra("override", key="unavailable")
        self.assertEqual(self.svc.lib.player_for(self.game)["exe"], str(alternate))
        suggestion = next(o for o in result["suggestions"]["Game Boy"] if o["current"])
        self.extra("override", key=suggestion["key"])
        self.assertEqual(self.svc.lib.player_for(self.game), suggestion["player"])
        self.assertNotIn(self.key, self.extra("override", key="")["cfg"]["overrides"])
        art = self.root/"images"/"Game Boy"/"Named_Boxarts"/"Sample.png"
        art.parent.mkdir(parents=True)
        art.write_bytes(b"fixture")
        self.pick.return_value = self.root/"images"
        image = self.extra("thumbnail")["games"][0]["art"]
        self.assertEqual(self.svc.media_file(image.removeprefix("/media/")), art)
        self.assertFalse(self.extra("resetThumbnail")["games"][0]["art"])

    def test_catalog_retains_offline_but_forgets_unlinked(self):
        away = self.folder.rename(self.root/"disconnected")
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
        self.pick.return_value = self.root/"players.zip"
        self.svc.backup(False)
        second = dict(self.profiles, current="two")
        engine.write("profiles", second)
        self.assertEqual(self.svc.backup(True), self.profiles)
        self.hub.sessions[self.key] = {}
        for op in ("restore", "extras"):
            with self.assertRaises(ValueError):
                self.hub.request(op, cmd="undo")
        self.hub.sessions.clear()
        self.confirm.return_value = False
        self.assertIsNone(self.extra("undo"))
        self.assertEqual(engine.read("profiles"), self.profiles)
        self.confirm.return_value = True
        self.assertEqual(self.extra("undo"), second)
        self.assertEqual(engine.read("profiles"), second)
        self.assertEqual(self.extra("undo"), self.profiles)

    def test_portable_saves(self):
        self.slot.parent.mkdir(parents=True)
        for suffix in ("", ".previous", ".handoff", ".tmp"):
            Path(str(self.slot)+suffix).write_bytes(NEW)
        (self.slot.parent/"empty.srm").touch()
        manual = self.root/"manual.SaveGame"
        manual.write_bytes(b"manual")
        archive = self.root/"saves.zip"
        self.pick.side_effect = [[manual, self.rom], archive, archive, self.root,
                                 service.Cancelled(), self.root/"hub.zip"]
        self.extra("files")
        group = self.slot.parent.parent.name+"-"+self.slot.parent.name
        prefix = f"States/{group}/{self.slot.name}"
        with zipfile.ZipFile(archive) as z:
            self.assertEqual(set(z.namelist()), {prefix, prefix+".previous", prefix+".handoff", "Manual/3/manual.SaveGame"})
        self.slot.write_bytes(OLD)
        self.extra("recover")
        recovered, = self.root.glob("Recovered-*")
        self.assertEqual((recovered/prefix).read_bytes(), NEW)
        self.assertEqual((recovered/"Manual/3/manual.SaveGame").read_bytes(), b"manual")
        self.assertEqual(self.slot.read_bytes(), OLD)
        self.extra("files")
        with zipfile.ZipFile(self.root/"hub.zip") as z:
            self.assertEqual(len(z.namelist()), 3)

    def test_unsafe_saves_rejected_before_destination_prompt(self):
        archive = self.root/"unsafe.zip"
        self.pick.return_value = archive
        for name in ("Manual/../X.sav", r"Manual/key/..\X.sav", "Manual/key/program.exe",
                     "/States/a/X.sav", "States/a/C:X.sav", "States/a/dir/X.sav"):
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
        result = dict(overall=dict(processedGames=1, processedBytes=6), games={
            "Sample": dict(decision="Processed", change="New",
                           files={"/private/test.sav":dict(change="New", bytes=6)})})
        run.return_value = Mock(returncode=0, stdout=json.dumps(result), stderr="")
        self.hub.sessions[self.key] = {}
        self.assertEqual(self.extra("preview", backupTitle="  Sample $1  "), "Preview · 1 file (6 bytes)\ntest.sav")
        base = [str(tool), "--no-manifest-update", "backup", "--no-cloud-sync", "--api"]
        self.assertEqual(run.call_args.args[0], base+["--preview", "--", "Sample $1"])
        with self.assertRaises(ValueError):
            self.extra("saveNow")
        for name in ("-option", "x\ny", "x"*301):
            with self.assertRaises(ValueError):
                self.extra("preview", backupTitle=name)
        run.assert_called_once()
        self.hub.sessions.clear()
        self.assertEqual(self.extra("saveNow"), "Backed up 1 file (6 bytes).")
        self.assertEqual(run.call_args.args[0], base+["--force", "--", "Sample"])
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
        for result, notice in [("Backed up 1 file.", "Backed up 1 file."),
                               (ValueError("No saves."), "No saves."),
                               (OSError("Internal details"), "Automatic backup failed. Check Ludusavi.")]:
            with patch.object(app, "GLib", Mock(idle_add=lambda fn: fn())), \
                    patch.object(self.svc, "ludusavi", side_effect=[result]) as backup:
                self.hub.auto_backup(job, self.key, "one")
                backup.assert_called_once_with(*job, False)
                self.hub.views["hub"].send.assert_called_with(notice=notice, backupGame=self.key,
                    backupOwner="one", backupOK=isinstance(result, str))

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
                    self.assertEqual(send.call_count, 1)
                else:
                    send.assert_called_with(backupGame=self.key, backupOwner="one", backupPending=True)
                    worker.assert_called_once_with(target=self.hub.auto_backup, args=(job, self.key, "one"), daemon=True)
                    worker.return_value.start.assert_called_once()

    @patch("extras.HTTPSConnection")
    def test_progress_is_read_only_and_secrets_stay_out_of_errors(self, client):
        conn = client.return_value
        response = conn.getresponse.return_value.__enter__.return_value
        response.status = 200
        progress = dict(Title="Sample", NumAchievements="13", NumAwardedToUser=2, NumAwardedToUserHardcore=1)
        response.read.return_value = json.dumps(progress).encode()
        fields = dict(raId="12", user="x&g", token="fixture+key")
        self.assertEqual(self.extra("ra", **fields), dict(title="Sample", total=13, normal=2, hard=1, items=[]))
        client.assert_called_once_with("retroachievements.org", timeout=18)
        conn.request.assert_called_once_with("GET", "/API/API_GetGameInfoAndUserProgress.php?g=12&u=x%26g&y=fixture%2Bkey")
        progress["Achievements"] = {"1":dict(Title="Example", Points="5", DateEarned="date", DateEarnedHardcore="date")}
        response.read.return_value = json.dumps(progress).encode()
        self.assertEqual(self.extra("ra", **fields)["items"], [dict(title="Example", points=5, earned=True, hard=True)])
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
        external = self.root/"linked.state1"
        external.write_bytes(OLD)
        self.pick.return_value = external
        self.svc.save_link(self.request)
        info = self.svc.metadata("one", self.key)
        self.assertTrue(info["shared"] and info["linked"])
        self.assertFalse(self.svc.metadata("two", self.key)["linked"])
        launch = dict(self.request, resume=True)
        with self.assertRaises(ValueError):
            self.svc.checkpoint_args(launch)
        self.assertEqual(self.svc.checkpoint_args(dict(launch, hardcore=True)), [])
        self.assertFalse(self.slot.exists())
        external.write_bytes(NEW)
        changed = external.stat().st_mtime+10
        os.utime(external, (changed, changed))
        with self.assertRaises(ValueError):
            self.svc.checkpoint_args(dict(launch, approved=info["save"]))
        fresh = self.svc.metadata("one", self.key)
        args = self.svc.checkpoint_args(dict(launch, approved=fresh["save"]))
        self.assertIn('savestate_auto_load = "true"', Path(args[1]).read_text())
        self.assertEqual(self.slot.read_bytes(), NEW)
        self.slot.write_bytes(OLD)
        self.svc.checkpoint_args(launch)
        self.assertEqual(Path(str(self.slot)+".previous").read_bytes(), OLD)
        self.assertEqual(external.read_bytes(), NEW)
        (self.slot.parent/"core.id").write_text("other core")
        self.assertTrue(self.svc.metadata("one", self.key)["incompatible"])
        with self.assertRaises(ValueError):
            self.svc.checkpoint_args(launch)

    def test_damaged_import_and_private_state_keep_good_recovery(self):
        linked = self.root/"damaged.state2"
        linked.write_bytes(NEW[:-8])
        self.pick.return_value = linked
        self.svc.save_link(self.request)
        meta = self.svc.metadata("one", self.key)
        with self.assertRaises(ValueError):
            self.svc.checkpoint_args(dict(self.request, resume=True, approved=meta["save"]))
        self.assertFalse(self.slot.exists())
        self.assertEqual(linked.read_bytes(), NEW[:-8])
        self.slot.parent.mkdir(parents=True, exist_ok=True)
        previous = Path(str(self.slot)+".previous")
        previous.write_bytes(OLD)
        self.slot.write_bytes(b"damaged")
        with self.assertRaises(ValueError):
            self.svc.checkpoint_args(dict(self.request, resume=True))
        self.assertEqual(previous.read_bytes(), OLD)
        self.assertFalse(list(self.slot.parent.glob("*.tmp")))

    def test_private_saves_are_per_player_and_optional(self):
        for owner in ("one", "two"):
            args = self.svc.checkpoint_args(dict(self.request, owner=owner, privateSaves=True))
            folder = self.svc.slot(owner, self.key)
            self.assertEqual(Path(args[1]).parent, folder)
            self.assertIn(f'savefile_directory = "{folder}"', Path(args[1]).read_text())
        self.assertNotEqual(self.slot.parent, self.svc.slot("two", self.key))
        args = self.svc.checkpoint_args(self.request)
        self.assertNotIn("savefile_directory", Path(args[1]).read_text())

    def test_raw_and_compressed_checkpoint_integrity(self):
        raw = checkpoint(b"12345678901234567")
        packed = compressed(raw)
        path = self.root/"test.state"
        for data in (raw, packed):
            path.write_bytes(data)
            self.assertTrue(valid(path))
        for data in (b"", b"junk", raw[:-1], packed[:-1], packed+b"x", raw+b"trailing",
                     raw.replace(b"MEM ", b"END "), raw.replace(b"END ", b"JUNK"),
                     raw[:-9]+b"\x01"+raw[-8:], packed[:-1]+bytes([packed[-1]^1])):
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
        self.assertTrue(self.hub.request("handoff", **switch))
        self.assertEqual(child.commands, [b"SAVE_STATE\n", b"QUIT\n"])
        self.assertNotIn(self.key, self.hub.sessions)
        self.assertFalse(self.svc.slot("two", self.key).exists())
        self.assertEqual(Path(str(self.slot)+".previous").read_bytes(), OLD)
        self.assertEqual(Path(str(self.slot)+".handoff").read_bytes(), NEW)
        engine.write("profiles", self.profiles)
        self.hub.request("recoverState", previous=True, **request)
        self.assertEqual(self.slot.read_bytes(), OLD)
        self.assertEqual(Path(str(self.slot)+".before-recovery").read_bytes(), NEW)
        self.hub.request("recoverState", **request)
        self.assertEqual(self.slot.read_bytes(), NEW)
        Path(str(self.slot)+".handoff").write_bytes(b"damaged")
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
        self.assertTrue(valid(Path(str(self.slot)+".handoff")))

    @patch("app.time.sleep", return_value=None)
    def test_no_quit_for_stale_or_corrupt_state(self, sleep):
        child, request = self.launch_child()
        for data in (None, b"damaged", b"still damaged"):
            child.data = data
            with self.assertRaises(ValueError):
                self.hub.request("handoff", **request)
            self.assertIsNone(child.returncode)
            self.assertFalse(self.hub.sessions[self.key]["busy"])
            self.assertFalse(Path(str(self.slot)+".handoff").exists())
            self.assertEqual(Path(str(self.slot)+".previous").read_bytes(), OLD)
        self.assertEqual(child.commands, [b"SAVE_STATE\n"]*3)

    @patch("app.time.sleep", return_value=None)
    def test_failed_exit_retains_verified_checkpoint(self, sleep):
        child, request = self.launch_child()
        child.exit_status = 1
        with self.assertRaises(ValueError):
            self.hub.request("handoff", **request)
        self.assertEqual(child.commands, [b"SAVE_STATE\n", b"QUIT\n"])
        self.assertEqual(Path(str(self.slot)+".handoff").read_bytes(), NEW)


if __name__ == "__main__":
    unittest.main(verbosity=2)
