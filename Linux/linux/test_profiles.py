"""Run with python3 -B linux/test_profiles.py. All profiles and archives are synthetic."""

from contextlib import ExitStack
import json
import os
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import Mock, patch
import zipfile

if sys.platform == "win32":
    sys.path.insert(0, str(Path(__file__).resolve().parent))

import engine
import extras
import service


class ProfileTests(unittest.TestCase):
    def setUp(self):
        stack = ExitStack()
        self.addCleanup(stack.close)
        self.root = Path(stack.enter_context(tempfile.TemporaryDirectory())).resolve()
        data = self.root / "data"
        stack.enter_context(
            patch.dict(
                os.environ,
                HOME=str(self.root),
                USERPROFILE=str(self.root),
                XDG_CONFIG_HOME=str(self.root),
                XDG_DATA_HOME=str(self.root),
            )
        )
        for module in engine, extras, service:
            stack.enter_context(patch.object(module, "DATA", data))
        stack.enter_context(patch.multiple(service, ART=data / "Art", RESUME=data / "Resume"))
        self.pick = Mock()
        self.confirm = Mock(return_value=True)
        self.svc = service.Service(self.pick, self.confirm)
        engine.write(
            "profiles", dict(current="", players=[dict(id="one", name="Ada"), dict(id="two", name="Bo")])
        )

    def drives(self, *names):
        result = []
        for name in names:
            folder = self.root / name
            folder.mkdir(parents=True, exist_ok=True)
            game = folder / "Orbit.gb"
            game.write_bytes(b"same")
            result.append(game)
        return result

    def add_drives(self, *files):
        self.pick.return_value = [p.parent for p in files]
        return self.svc.update("addFolder", {})

    def test_drive_change_is_private_and_offline_is_not_an_unlink(self):
        a, b = self.drives("old", "new")
        first, second = engine.identity(a), engine.identity(b)
        self.svc.activate("one")
        self.add_drives(a, b)
        self.svc.save_profile(dict(id="one", fav=[first], log=[dict(id=first, owner="one")]))
        slot = self.svc.slot("one", first)
        self.assertEqual(set(self.svc.lib.games), {first, second})
        a.parent.rename(self.root / "disconnected")
        self.svc.update("scan", {})
        self.assertFalse(self.svc.lib.games[first]["online"])
        self.assertTrue(self.svc.lib.games[second]["online"])
        for cmd in ("start", "remove", "review", "cancel"):
            self.svc.setup(dict(cmd=cmd, index="0"))
        self.assertFalse(engine.read("sources").get("driveLinks"))
        self.assertEqual(len(self.svc.lib.games), 2)
        with patch.object(self.svc, "save_sources", side_effect=OSError("disk full")):
            with self.assertRaises(OSError):
                self.svc.update("unlink", dict(path=str(a.parent)))
        self.assertEqual(len(self.svc.lib.games), 2)
        self.svc.running[second] = {}
        with self.assertRaisesRegex(ValueError, "Finish playing"):
            self.svc.update("unlink", dict(path=str(a.parent)))
        self.svc.running.clear()
        self.assertEqual(len(engine.read("sources")["sources"]), 2)
        state = self.svc.update("unlink", dict(path=str(a.parent)))
        self.assertNotIn("driveLinks", state["cfg"])
        self.assertEqual(state["driveAliases"], {second: first})
        self.assertEqual(self.svc.lib.games[first]["path"], str(b))
        self.assertEqual(set(engine.read("catalog")), {second})
        self.svc.activate("two")
        self.assertEqual(set(self.svc.lib.games), {second})
        self.svc.activate("one")
        self.assertEqual(self.svc.current()["fav"], [first])
        self.assertEqual(self.svc.slot("one", next(iter(self.svc.lib.games))), slot)
        b.parent.rename(self.root / "away")
        self.svc.update("scan", {})
        self.assertFalse(self.svc.lib.games[first]["online"])
        (self.root / "away").rename(b.parent)
        b.write_bytes(b"else")
        self.svc.update("scan", {})
        self.assertEqual(set(self.svc.lib.games), {second})
        b.write_bytes(b"same")
        self.svc.update("scan", {})
        (self.root / "disconnected").rename(a.parent)
        self.add_drives(a)
        self.assertEqual(set(self.svc.lib.games), {first, second})
        self.assertEqual(self.svc.lib.games[first]["path"], str(a))

    def test_removed_first_then_recovered_in_original_profile(self):
        a, b = self.drives("old", "replacement")
        self.svc.activate("one")
        self.add_drives(a)
        for cmd in ("start", "remove", "review", "finish"):
            self.svc.setup(dict(cmd=cmd, index="0"))
        self.assertEqual(self.svc.lib.games, {})
        self.assertTrue(a.exists())
        self.svc.activate("two")
        self.add_drives(b)
        self.assertEqual(set(self.svc.lib.games), {engine.identity(b)})
        self.svc.activate("one")
        self.assertEqual(self.svc.lib.games[engine.identity(a)]["path"], str(b))
        self.svc.update("scan", {})
        self.assertEqual(set(self.svc.lib.games), {engine.identity(a)})

    def test_moved_before_unlink(self):
        old, = self.drives("previous")
        self.svc.activate("one")
        self.add_drives(old)
        folder = self.root / "destination"
        folder.mkdir()
        new = old.rename(folder / old.name)
        self.add_drives(new)
        self.svc.update("scan", {})
        self.assertEqual(set(self.svc.lib.games), {engine.identity(new)})
        self.svc.update("unlink", dict(path=str(old.parent)))
        self.assertEqual(self.svc.lib.games[engine.identity(old)]["path"], str(new))

    def test_ambiguous_and_conflicting_files_and_retained_sources(self):
        old, first, second = self.drives("old", "first", "second")
        for folder, content in ((old.parent, b"one"), (first.parent, b"two")):
            (folder / "Version.gb").write_bytes(content)
        self.svc.activate("one")
        self.add_drives(old, first, second)
        self.svc.update("unlink", dict(path=str(old.parent)))
        self.assertFalse(self.svc.lib.drive_aliases)
        self.assertEqual(len(self.svc.lib.games), 3)
        child, = self.drives("parent/child")
        self.pick.return_value = [child.parent.parent, child.parent]
        self.svc.update("addFolder", {})
        self.svc.update("unlink", dict(path=str(child.parent.parent)))
        self.assertIn(engine.identity(child), self.svc.lib.games)
        self.assertFalse(any(x["path"] == str(child) for x in engine.read("sources")["driveLinks"]))

    def test_offline_manual_files_do_not_block_sign_in(self):
        missing = [str(self.root / ("example." + ext)) for ext in ("iso", "bin", "md", "zip")]
        sibling = self.root / "sibling.gb"
        sibling.touch()
        cached = dict(
            id="disc",
            kind="rom",
            name="Example",
            path=missing[0],
            platform="GameCube",
            online=True,
            art="expired",
            shots=["expired"],
        )
        engine.write("sources", {"manual": missing + [str(sibling)]})
        engine.write("catalog", {"disc": cached})
        self.svc.activate("one")
        lib = self.svc.lib
        self.assertTrue(all(any(path in warning for warning in lib.warnings) for path in missing))
        self.assertTrue(any(g["online"] and g["path"] == str(sibling) for g in lib.games.values()))
        self.assertFalse(lib.games["disc"]["online"])
        self.assertEqual((lib.games["disc"]["art"], lib.games["disc"]["shots"]), ("", []))
        lib.cfg["manual"] = []
        self.assertNotIn("disc", engine.Library(lib.cfg).scan().games)

    def test_failed_export_keeps_existing_backup(self):
        self.svc.activate("one")
        archive = self.root / "player.zip"
        self.pick.return_value = archive
        self.svc.backup(False)
        original = archive.read_bytes()
        before = set(self.root.iterdir())
        with patch.object(zipfile.ZipFile, "writestr", side_effect=OSError("disk full")):
            with self.assertRaises(OSError):
                self.svc.backup(False)
        self.assertEqual(archive.read_bytes(), original)
        self.assertEqual(set(self.root.iterdir()), before)
        self.svc.backup(False)
        with zipfile.ZipFile(archive) as result:
            self.assertEqual(json.loads(result.read("profiles.json"))["current"], "one")

    def edit(self, who="one", name="Ada", **fields):
        return self.svc.edit_profile(dict(player=who, name=name, color="#ffeecc", face=4, **fields))

    def unlock(self, intent="open", pin="0123", who="one"):
        return self.svc.unlock_profile(dict(player=who, intent=intent, pin=pin))

    def test_launch_choice_checks_target_and_preserves_other_players(self):
        self.svc.activate("one")
        lib = self.svc.lib
        title = self.root / "example.gb"
        title.touch()
        lib.games["g"] = dict(id="g", kind="rom", online=True, path=str(title), platform="Game Boy")
        player = dict(exe=sys.executable, args='"{rom}"')
        lib.suggestions["Game Boy"] = [dict(key="first", installed=True, player=player)]
        options = dict(game="g", system="Game Boy", key="first", overrideOnly=False)
        for changed in (dict(system="NES"), dict(key="removed"), dict(overrideOnly=True)):
            with self.assertRaises(ValueError):
                self.svc.update("usePlayer", {**options, **changed})
        self.assertNotIn("Game Boy", lib.cfg["players"])
        reply = self.svc.update("usePlayer", options)
        self.assertTrue(reply["checks"]["Game Boy"])
        self.assertEqual(
            engine.read("emulators-" + engine.identity("one"))["players"]["Game Boy"], player
        )
        self.assertNotIn("Game Boy", engine.read("sources")["players"])
        self.assertFalse(engine.read("emulators-" + engine.identity("two")))
        lib.cfg["overrides"]["g"] = dict(exe="missing", args="")
        reply = self.svc.update("usePlayer", {**options, "overrideOnly": True})
        self.assertTrue(reply["checks"]["g"])
        self.assertEqual(reply["cfg"]["overrides"]["g"], player)

    def test_new_pin_and_tickets_are_scoped_expiring_and_single_use(self):
        self.assertFalse(any(p["locked"] for p in self.svc.roster()))
        for invalid in ("１２３４", "12", "abc1", "00123", 1234, False):
            with self.assertRaises(ValueError):
                self.edit(newPin=invalid)
        self.edit(newPin="0123")
        self.edit("two", "Bo", newPin="0123")
        self.assertNotEqual(service.profile_lock("one")["salt"], service.profile_lock("two")["salt"])
        ticket = self.unlock()
        with self.assertRaises(ValueError):
            self.edit(name="Renamed", ticket=ticket)
        with self.assertRaises(ValueError):
            self.svc.enter_profile(dict(player="two", ticket=ticket))
        with (
            patch.object(service.time, "monotonic", return_value=self.svc.access[3]),
            self.assertRaises(ValueError),
        ):
            self.svc.enter_profile(dict(player="one", ticket=ticket))
        result = self.svc.enter_profile(dict(player="one", ticket=self.unlock()))
        self.assertEqual(result["players"]["current"], "one")
        self.assertIsNone(self.svc.access)
        self.svc.activate("")
        with self.assertRaises(ValueError):
            self.svc.enter_profile(dict(player="one", ticket=ticket))
        edit_ticket = self.unlock("edit")
        saved = self.edit(name="Renamed", ticket=edit_ticket, newPin="9876")
        self.assertEqual(saved["id"], "one")
        self.assertTrue(saved["roster"][0]["locked"])
        with self.assertRaises(ValueError):
            self.edit(ticket=edit_ticket, newPin="")
        with self.assertRaises(ValueError):
            self.unlock()
        self.edit(ticket=self.unlock("edit", "9876"), newPin="")
        self.assertFalse(self.svc.roster()[0]["locked"])
        self.svc.enter_profile(dict(player="one"))

    def test_pin_cooldown_survives_restarts_and_is_per_player(self):
        self.edit(newPin="0123")
        with patch.object(service.time, "time", return_value=1000) as clock:
            for _ in range(4):
                with self.assertRaisesRegex(ValueError, "Incorrect PIN"):
                    self.unlock(pin="0000")
            with self.assertRaisesRegex(ValueError, "30 seconds"):
                self.unlock(pin="0000")
            self.svc = service.Service(self.pick, self.confirm)
            with self.assertRaisesRegex(ValueError, "30 seconds"):
                self.unlock()
            self.svc.enter_profile(dict(player="two"))
            self.svc.activate("")
            clock.return_value += 30
            with self.assertRaisesRegex(ValueError, "60 seconds"):
                self.unlock(pin="0000")
            clock.return_value += 60
            self.unlock()
        self.assertEqual(service.profile_lock("one")["misses"], 0)

    def test_corrupt_lock_does_not_unlock_the_profile_or_block_other_players(self):
        self.edit(newPin="")
        self.edit(newPin="0123")
        (engine.DATA / ("lock-" + engine.identity("one") + ".json")).write_bytes(b"invalid")
        self.assertEqual([p["locked"] for p in self.svc.roster()], [True, False])
        with self.assertRaisesRegex(ValueError, "recovery"):
            self.svc.enter_profile(dict(player="one"))
        self.svc.enter_profile(dict(player="two"))

    def test_restore_into_disposable_player_preserves_id_pin_and_other_players(self):
        self.edit(newPin="0123")
        self.svc.activate("one")
        key = "a" * 32 + ".png"
        art = service.ART / key
        art.write_bytes(b"sample art")
        self.svc.allowed.add(key)
        self.svc.save_profile(
            dict(
                id="one",
                wall="/media/" + key,
                log=[dict(owner="one", id="g", seconds=30)],
                fav=["game"],
                pin="0123",
                ticket="secret",
                emulators={"path": "private"},
            )
        )
        archive = self.root / "player.zip"
        self.pick.return_value = archive
        self.svc.backup(False)
        with zipfile.ZipFile(archive) as z:
            self.assertEqual(set(z.namelist()), {"profiles.json", "Art/" + key})
            self.assertEqual(z.read("Art/" + key), b"sample art")
            for secret in (b"0123", b"secret", b"private", b'"hash"', b'"salt"'):
                self.assertNotIn(secret, z.read("profiles.json"))
        self.svc.activate("two")
        with self.assertRaises(ValueError):
            self.svc.backup(True)
        self.confirm.assert_not_called()
        self.svc.activate("")
        art.unlink()
        # Simulate importing onto another device with its own disposable player.
        other = dict(id="two", name="Bo")
        engine.write("profiles", dict(current="", players=[dict(id="new", name="Test"), other]))
        self.edit("new", "Test", newPin="4321")
        lock = service.profile_lock("new")
        self.svc.activate("new")
        before = self.svc.current()
        self.confirm.return_value = False
        self.assertIsNone(self.svc.backup(True))
        self.assertFalse(art.exists())
        self.confirm.return_value = True
        result = self.svc.backup(True)["players"][0]
        self.assertIn("from Ada into Test", self.confirm.call_args.args[0])
        self.assertEqual(result["name"], "Test")
        self.assertEqual(result["id"], "new")
        self.assertEqual(result["log"][0]["owner"], "new")
        self.assertEqual(result["fav"], ["game"])
        self.assertEqual(art.read_bytes(), b"sample art")
        self.assertEqual(service.profile_lock("new"), lock)
        self.assertEqual(self.svc.profiles()["players"][1], other)
        self.svc._undo_restore()
        self.assertEqual(self.svc.current().get("fav"), before.get("fav"))

    def test_manual_selection_excludes_other_players_and_redirected_files(self):
        self.svc.activate("one")
        mine = self.svc.slot("one", "g") / "own.srm"
        foreign = self.svc.slot("two", "g") / "other.srm"
        for p in (mine, foreign):
            p.parent.mkdir(parents=True)
            p.write_bytes(p.name.encode())
        manual = self.root / "extra.sav"
        manual.write_bytes(b"external")
        alias = self.root / "alias.sav"
        os.link(foreign, alias)
        picks = [mine, foreign, manual, alias, manual]
        if sys.platform != "win32":
            redirected = self.root / "via"
            redirected.symlink_to(foreign.parent, target_is_directory=True)
            picks.append(redirected / foreign.name)
        archive = self.root / "saves.zip"
        self.pick.side_effect = [picks, archive, archive, self.root, archive]
        notice = self.svc._export_saves()
        self.assertIn("Skipped", notice)
        with zipfile.ZipFile(archive) as z:
            self.assertEqual(json.loads(z.read("owner.json")), dict(id="one", name="Ada"))
            self.assertEqual(
                sorted(z.read(n) for n in z.namelist() if n != "owner.json"), [b"external", b"own.srm"]
            )
        mine.write_bytes(b"newer progress")
        self.svc._recover_saves()
        (restored,) = self.root.glob("Recovered-*")
        self.assertEqual(
            sorted(p.read_bytes() for p in restored.rglob("*") if p.is_file()), [b"external", b"own.srm"]
        )
        self.assertEqual(mine.read_bytes(), b"newer progress")
        self.assertEqual(foreign.read_bytes(), b"other.srm")
        self.svc.activate("two")
        with self.assertRaisesRegex(ValueError, "original player"):
            self.svc._recover_saves()

    def test_manual_save_swapped_after_preview_cancels_export(self):
        self.svc.activate("one")
        initial = self.root / "my.sav"
        initial.write_bytes(b"owned")
        replacement = self.root / "game.sav"
        replacement.write_bytes(b"changed")
        dest = self.root / "new.zip"
        self.pick.side_effect = [[initial], dest]

        def swap(_):
            replacement.replace(initial)
            return True

        self.confirm.side_effect = swap
        with self.assertRaisesRegex(ValueError, "changed"):
            self.svc._export_saves()
        self.assertFalse(dest.exists())

    def test_export_needs_no_hardlinks_and_preserves_existing_destination(self):
        self.svc.activate("one")
        manual = self.root / "game.sav"
        manual.write_bytes(b"progress")
        dest = self.root / "backup.zip"
        self.pick.side_effect = [[manual], dest, [manual], dest]
        with patch.object(os, "link", side_effect=OSError()):
            self.svc._export_saves()
            original = dest.read_bytes()
            manual.write_bytes(b"changed")
            with self.assertRaises(FileExistsError):
                self.svc._export_saves()
        self.assertEqual(dest.read_bytes(), original)

    def test_older_save_archive_recovery_warns_before_extracting(self):
        self.svc.activate("one")
        archive = self.root / "old.zip"
        with zipfile.ZipFile(archive, "w") as z:
            z.writestr("Manual/0/old.sav", b"old save")
        self.pick.return_value = archive
        self.confirm.return_value = False
        self.assertIsNone(self.svc._recover_saves())
        self.assertIn("older archive", self.confirm.call_args.args[0])
        self.assertFalse(list(self.root.glob("Recovered-*")))


if __name__ == "__main__":
    unittest.main(verbosity=2)
