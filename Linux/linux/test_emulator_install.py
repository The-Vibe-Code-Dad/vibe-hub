"""Offline installer checks with synthetic settings and a temporary data root."""

import copy
import io
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch
import emulator_install as emus
import engine
import service


class Installer(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.base = Path(tmp.name)
        data = self.base / "Data"
        for mod, fields in [
            (engine, dict(CONFIG=self.base, DATA=data, EMULATORS=data / "Emulators")),
            (service, dict(DATA=data, ART=data / "Art", EMULATORS=data / "Emulators")),
        ]:
            change = patch.multiple(mod, **fields)
            change.start()
            self.addCleanup(change.stop)
        machine = patch.object(emus.platform, "machine", return_value="x86_64")
        machine.start()
        self.addCleanup(machine.stop)
        self.s = service.Service(None, None)
        self.s.owner = "player-1"
        self.s.lib.scan()
        self.cmd = {"system": "Game Boy", "key": self.s.lib.offers["Game Boy"][0]}
        self.game = self.base / "demo.gb"
        self.game.touch()
        self.s.lib.games["id"] = dict(
            kind="rom", platform="Game Boy", online=True, path=str(self.game), art="", name="Demo"
        )
        self.player = dict(exe=str(self.base / "retroarch"), args='-L demo.so "{rom}"')
        Path(self.player["exe"]).touch(mode=0o755)
        (self.base / "demo.so").touch()

    def install(self, **kw):
        return self.s.install_player({**self.cmd, **kw}, False, lambda _: None)

    def test_scoped(self):
        sentinel = dict(exe="unrelated", args="untouched")
        c = self.s.lib.cfg
        c["players"]["GameCube"] = sentinel
        c["overrides"]["other"] = sentinel
        with patch.object(emus, "install", return_value=self.player):
            data = self.install()
        self.assertEqual(data["cfg"]["players"], {"Game Boy": self.player, "GameCube": sentinel})
        self.assertEqual(data["cfg"]["overrides"], {"other": sentinel})
        self.assertIsNone(engine.read("sources"))
        self.assertIsNone(engine.read("emulators-" + engine.identity("player-2")))
        self.assertEqual(
            engine.read("emulators-" + engine.identity(self.s.owner))["players"], data["cfg"]["players"]
        )

    def test_override(self):
        self.s.lib.cfg["overrides"]["id"] = {"exe": "missing", "args": ""}
        with patch.object(emus, "install", return_value=self.player) as run:
            with self.assertRaises(ValueError):
                self.install(game="id")
            run.assert_not_called()
            data = self.install(game="id", overrideOnly=True)
        self.assertFalse(data["cfg"]["players"])
        self.assertEqual(data["cfg"]["overrides"]["id"], self.player)

    def test_draft_cancel(self):
        self.s.draft = engine.Library(copy.deepcopy(self.s.lib.cfg))
        self.s.draft.games = self.s.lib.games
        self.s.draft.recommend()
        with patch.object(emus, "install", return_value=self.player):
            data = self.s.install_player(self.cmd, True, lambda _: None)
        self.assertIn("Game Boy", data["cfg"]["players"])
        self.assertFalse(self.s.setup({"cmd": "cancel"})["cfg"]["players"])
        self.assertIsNone(engine.read("emulators-" + engine.identity(self.s.owner)))

    def test_failure(self):
        with patch.object(emus, "install", side_effect=ValueError("failed")) as run:
            for change in [dict(key="../escape"), dict(system="NES"), dict(game="missing")]:
                with self.assertRaises(ValueError):
                    self.install(**change)
            run.assert_not_called()
            with self.assertRaisesRegex(ValueError, "failed"):
                self.install()
            self.s.stop.set()
            with self.assertRaises(InterruptedError):
                self.install()
        self.assertFalse(self.s.lib.cfg["players"])

    def test_hash(self):
        data = io.BytesIO(b"bad")
        data.status = 200
        data.headers = {}
        with patch.object(emus, "build_opener") as builder:
            builder.return_value.open.return_value = data
            with self.assertRaisesRegex(ValueError, "SHA-256"):
                emus.fetch(
                    emus.DOLPHIN,
                    dict(sha256="0" * 64, size=3),
                    self.base / "download",
                    lambda: None,
                    lambda _: None,
                )

    def test_existing(self):
        folder = self.base / "custom"
        folder.mkdir()
        (folder / "gambatte_libretro.so").touch()
        (self.base / "retroarch.cfg").write_text('libretro_directory = ":/custom"')
        self.s.lib.cfg["programFolders"] = [str(self.base)]
        self.s.lib.scan()
        self.assertNotIn("Game Boy", self.s.lib.offers)
        first = self.s.lib.suggestions["Game Boy"][0]
        self.assertTrue(first["recommended"] and first["installed"])
        self.assertIn("unverified", first["status"])
        self.assertFalse(self.s.lib.cfg["players"])


if __name__ == "__main__":
    unittest.main()
