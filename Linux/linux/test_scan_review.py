"""Only synthetic filenames and short test strings. No emulators or GUI required."""
import copy
from pathlib import Path
import tempfile
import threading
import unittest
import zipfile
import engine


class ScanReviewTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)

    def sample(self, name, content=b"fixture"):
        path = self.root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(content)
        return path

    def archive(self, name, *members):
        path = self.sample(name)
        with zipfile.ZipFile(path, "w") as z:
            for member in members:
                z.writestr(member, bytes(256) + b"SEGA" if member == "cart.md" else b"fixture")
        return path

    def test_disc_headers_in_system_folders(self):
        for system, other, offset, magic in [
            ("GameCube", "Wii", 28, "c2339f3d"),
            ("Wii", "GameCube", 24, "5d1c9ea3"),
        ]:
            data = bytes(offset) + bytes.fromhex(magic) + bytes(65536)
            disc = self.sample(system + "/Disc.BIN", data)
            self.assertEqual(engine.classify(disc, "", layout=system), system)
            self.assertIsNone(engine.classify(disc, "", layout=other))
            self.assertTrue(engine.dolphin_data(disc, other))
            self.assertIsNone(engine.classify(self.sample(system + "/FST.BIN", data), system))
            self.assertIsNone(engine.classify(self.sample(system + "/short.bin", data[:32]), system))
            self.assertIsNone(engine.classify(self.archive(system + "/data.zip", "data.bin"), system))

    def test_automatic_scan(self):
        self.archive("docs.zip", "notes.md", "nested.zip")
        self.archive("roms/mixed.zip", "one.nes", "two.gba")
        self.archive("switch/addon.zip", "contents/exefs.nsp")
        self.archive("n64/tools.zip", "setup.exe", "library.dll")
        self.archive("empty.zip")
        self.sample("broken.zip")
        self.sample("installer.exe")
        self.sample("switch/extras.7z")
        self.sample("roms/unrelated.rar")
        self.sample("roms/archive.7z")
        self.sample("shaders/overlay.cso", b"DXBC")
        with self.sample("cache/data.bin").open("wb") as cache:
            cache.truncate(100000001)
        keep = {
            self.archive("portable.ZIP", "nested/one.Z64", "readme.md"): "Nintendo 64",
            self.archive("classic.zip", "cart.md"): "Genesis",
            self.archive("megadrive/title.zip", "two.gen"): "Genesis",
            self.archive("mame/set.zip", "chip.01", "sound.02"): "Arcade",
            self.sample("psp/game.cso", b"CISO"): "PSP",
            self.sample("switch/title.nsp"): "Switch",
        }
        uncertain = self.sample("unknown.iso")
        library = engine.Library(copy.deepcopy(engine.DEFAULTS))
        for path in engine.entries(self.root, True, library.stop):
            library.add(path, "")
        self.assertEqual(list(library.review.values()), [str(uncertain)])
        self.assertEqual({Path(g["path"]): g["platform"] for g in library.games.values()}, keep)

    def test_single_track_ps2_disc(self):
        track = self.sample("drive/PS2/Title.bin", bytes(2352))
        sheet = b'FILE "Title.bin" BINARY\r\n  TRACK 01 MODE2/2352\r\n    INDEX 01 00:00:00\r\n'
        cue = self.sample("drive/PS2/Title.cue", sheet)
        self.assertEqual(engine.classify(track, "", layout="PlayStation 2"), "PlayStation 2")
        self.assertIsNone(engine.classify(cue, "", layout="PlayStation 2"))
        self.assertIsNone(engine.classify(cue, "PlayStation 2"))
        self.assertIsNone(engine.classify(track, "", layout="PlayStation"))
        for invalid in (sheet.replace(b"Title", b"Other"), sheet + b"TRACK 02 AUDIO\n", b""):
            cue.write_bytes(invalid)
            self.assertIsNone(engine.classify(track, "", layout="PlayStation 2"))
        cue.write_bytes(sheet)
        track.write_bytes(b"short")
        self.assertIsNone(engine.classify(track, "", layout="PlayStation 2"))

    def test_rom_layout_with_and_without_lists(self):
        cfg = copy.deepcopy(engine.DEFAULTS)
        drive = self.root / "drive"
        cfg.update(esde=True, esHome=str(self.root / "es"), esRoms=str(drive))
        keep = {
            self.sample("drive/Sega gen/sub/First.GEN"): "Genesis",
            self.sample("drive/megadrivejp/Second.gen"): "Genesis",
            self.sample("drive/megacdjp/Disc.chd"): "Sega CD",
            self.sample("drive/sega32xna/Cart.32x"): "32X",
            self.sample("drive/nds/Test.nds"): "Nintendo DS",
            self.sample("drive/snesna/Cart.sfc"): "SNES",
            self.sample("drive/atari800/Example.atr"): "Atari 800",
            self.archive("drive/famicom/Game.zip", "Cart.nes"): "NES",
            self.sample("drive/Switch 2/Title.nup", b"NUP\x01" + bytes(124)): "Switch 2",
            self.sample("drive/PSP/Portable.iso"): "PSP",
            self.sample("drive/PS1/Original.cue"): "PlayStation",
            self.archive("drive/PS Vita/Game.vpk", "eboot.bin", "sce_sys/param.sfo"): "PS Vita",
            self.archive("drive/psvita/Other.zip", "Folder/EBOOT.BIN", "Folder/sce_sys/param.sfo"): "PS Vita",
            self.sample("drive/Vita/Vita.pkg"): "PS Vita",
            self.sample("drive/PS Vita/Game/EBOOT.BIN"): "PS Vita",
            self.sample("drive/PS2/Test.iso"): "PlayStation 2",
            self.sample("drive/PS3/Test/PS3_GAME/USRDIR/EBOOT.BIN"): "PlayStation 3",
            self.sample("drive/PS3/Disc.iso"): "PlayStation 3",
            self.sample("drive/PS4/Folder/eboot.bin"): "PlayStation 4",
            self.sample("drive/PS5/Package.pkg"): "PlayStation 5",
            self.sample("drive/Original Xbox/Disc.xiso"): "Xbox",
            self.sample("drive/Xbox 360/Game/default.xex"): "Xbox 360",
            self.sample("drive/Xbox One/Package.xvc"): "Xbox One",
        }
        self.sample("drive/PS1/Original.bin")
        self.sample("drive/PS Vita/Game/sce_sys/param.sfo")
        self.sample("drive/PS Vita/PCData.vpk")
        self.archive("drive/PS Vita/Mixed.zip", "One/eboot.bin", "Two/sce_sys/param.sfo")
        self.archive("drive/PS Vita/Setup.zip", "setup.exe", "eboot.bin", "sce_sys/param.sfo")
        self.sample("drive/PS5/random.bin")
        self.sample("drive/Xbox One/setup.exe")
        self.sample("drive/Switch 2/Bad.nup")
        self.sample("drive/Sega gen/Notes.md", b"x" * 65536)
        self.sample("drive/Sega gen/Bad.7z")
        self.sample("drive/Sega gen/Other.nes")
        self.archive("drive/Sega gen/Wrong.zip", "Game.gba")
        self.sample("drive/nds/Save.sav")
        self.sample("drive/nds/Utility.exe")
        self.sample("drive/gb/.vibehubignore")
        self.sample("drive/gb/Skipped.gb")
        for _ in range(2):
            library = engine.Library(cfg)
            library.es_games()
            self.assertFalse(library.review)
            self.assertEqual({Path(g["path"]): g["platform"] for g in library.games.values()}, keep)
            self.sample("es/gamelists/nds/gamelist.xml", b"<gameList><game><path>./Test.nds</path><name>From list</name></game></gameList>")
        self.assertIn("From list", [g["name"] for g in library.games.values()])
        for ext in ("md", "gen"):
            cart = self.sample("drive/loose/Cart." + ext, bytes(256) + b"SEGA" + bytes(32768))
            keep[cart] = "Genesis"
        cfg.update(esde=False, sources=[dict(path=str(drive), platform="", deep=True)])
        library = engine.Library(cfg)
        for p in library.index_folder(drive, True):
            library.add(p, "", layout=engine.layout_at(drive, p))
        self.assertEqual({Path(g["path"]): g["platform"] for g in library.games.values()}, keep)
        self.assertFalse(library.review)

    def test_all_folder_names(self):
        library = engine.Library(copy.deepcopy(engine.DEFAULTS))
        expected = {}
        for system, rule in engine.ROM_FOLDERS.items():
            for alias in rule["folders"]:
                prefix = alias + "/nested/"
                self.sample(prefix + "Utility.exe")
                self.archive(prefix + "Manual.zip", "readme.txt")
                formats = rule["formats"]
                if not formats:
                    continue
                ext = next((x for x in formats if x not in {"zip", "7z", "bin", "md", "cso"}), "bin" if "bin" in formats else "zip")
                if ext == "zip":
                    path = self.archive(prefix + "Board.zip", "chip.01", "chip.02")
                else:
                    path = self.sample(prefix + "Example." + ext, b"NUP\x01" + bytes(124) if ext == "nup" else b"fixture")
                expected[path] = system
        for p in library.index_folder(self.root, True):
            library.add(p, "", layout=engine.layout_at(self.root, p))
        self.assertFalse(library.review)
        self.assertEqual({Path(g["path"]): g["platform"] for g in library.games.values()}, expected)

    def test_emulator_suggestions(self):
        library = engine.Library(copy.deepcopy(engine.DEFAULTS))
        library.recommend()
        for key, row in engine.ROM_FOLDERS.items():
            if row["formats"]:
                self.assertTrue(any(c["title"] != "Custom launcher" for c in library.suggestions[key]), key)
        manual, = library.suggestions["Switch 2"]
        self.assertTrue("experimental" in manual["title"])
        self.assertFalse(manual["installed"] or manual["install"] or manual["player"])
        self.assertFalse(library.cfg["players"])

    def test_manual_choice_and_cancellation(self):
        path = self.archive("extras.zip", "notes.txt")
        library = engine.Library(copy.deepcopy(engine.DEFAULTS))
        library.add(path, "")
        self.assertFalse(library.review)
        library.add(path, "", manual=True)
        self.assertEqual(list(library.review.values()), [str(path)])
        key = next(iter(library.review))
        library.cfg["labels"][key] = "Arcade"
        library.add(path, "")
        self.assertFalse(library.review)
        self.assertEqual(library.games[key]["platform"], "Arcade")
        stop = threading.Event()
        stop.set()
        with self.assertRaises(InterruptedError):
            engine.classify(path, "", stop=stop)


if __name__ == "__main__":
    unittest.main()
