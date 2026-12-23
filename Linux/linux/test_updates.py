"""Run with python3 linux/test_updates.py. No network or desktop required."""

from hashlib import sha256
import io
from pathlib import Path
import tarfile
import tempfile
import unittest
from unittest.mock import patch
from urllib.error import HTTPError
import updates


class Updates(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.body = b"1234"
        self.assets = []
        for suffix in ("-all.deb", ".tar.gz"):
            name = "VibeHub-2.10.0-Linux" + suffix
            self.assets.append(
                dict(
                    name=name,
                    state="uploaded",
                    size=len(self.body),
                    browser_download_url=updates.PAGE + "/download/v2.10.0/" + name,
                    digest="sha256:" + sha256(self.body).hexdigest(),
                )
            )
        self.release = dict(tag_name="v2.10.0", draft=False, prerelease=False, assets=self.assets)

    def test_selection(self):
        for index, debian in enumerate([True, False]):
            status, offer = updates.parse(self.release, "2.9.9", debian)
            self.assertTrue(status["available"])
            self.assertEqual(offer[0], self.assets[index]["browser_download_url"])
            for local in ["2.10.0", "3.0.0"]:
                self.assertIsNone(updates.parse(self.release, local, debian)[1])
        for bad in (
            dict(prerelease=True),
            dict(draft=True),
            dict(tag_name="2.10.0-beta"),
            dict(assets=[]),
        ):
            with self.assertRaises(ValueError):
                updates.parse({**self.release, **bad}, "2.9.9", False)
        for key, value in [
            ("browser_download_url", "https://example.org/file"),
            ("digest", None),
            ("size", 0),
        ]:
            with patch.dict(self.assets[0], {key: value}), self.assertRaises(ValueError):
                updates.parse(self.release, "2.9.9", True)

    def test_notice(self):
        with patch.object(updates, "check", return_value=updates.parse(self.release, "2.9.9", False)) as check:
            self.assertEqual(updates.notice({"next": 103}, 99, "2.9.9", False), (103, ""))
            check.assert_not_called()
            self.assertEqual(updates.notice({}, 100, "2.9.9", False), (86500, "2.10.0"))
            self.assertEqual(updates.notice({"shown": "2.10.0"}, 101, "2.9.9", False), (86501, ""))
        with patch.object(updates, "check", side_effect=ValueError("offline")):
            self.assertEqual(updates.notice({}, 100, "2.9.9", False), (3700, ""))

    def test_no_release(self):
        with patch.object(updates, "fetch", side_effect=HTTPError("url", 404, "missing", None, None)):
            self.assertEqual(updates.check("2.9.9", False), (dict(available=False, latest=""), None))

    def test_integrity(self):
        _, offer = updates.parse(self.release, "2.9.9", True)
        for i, data in enumerate([b"123", b"12345", b"123X"]):
            with (
                patch.object(updates, "fetch", return_value=io.BytesIO(data)),
                self.assertRaises(ValueError),
            ):
                updates.download(offer, self.root / str(i), lambda n: None)
        with patch.object(updates, "fetch", return_value=io.BytesIO(self.body)):
            dest = updates.install(offer, updates.SYSTEM, self.root, lambda n: None, lambda: None)
            self.assertEqual(dest.read_bytes(), self.body)
            self.assertEqual(dest.name, offer[-1])

    def test_boundaries(self):
        for i, name in enumerate(
            ["../escape", "ui/../../escape", "/absolute", "unrelated", "ui/hub.html"]
        ):
            package = self.root / str(i)
            with tarfile.open(package, "w:gz") as tar:
                info = tarfile.TarInfo("VibeHub-2.10.0-Linux/" + name)
                if i == 4:
                    info.type = tarfile.SYMTYPE
                    info.linkname = "../escape"
                tar.addfile(info)
            with self.assertRaises(ValueError):
                updates.unpack(package, self.root / "stage", "2.10.0")
            self.assertFalse((self.root / "escape").exists())

    def test_install_rollback(self):
        (self.root / "VERSION").write_text("old")
        (self.root / "game.sav").write_text("unchanged")
        for attempt in range(2):
            work = self.root / f"check-{attempt}"
            (work / "new").mkdir(parents=True)
            (work / "new" / "VERSION").write_text("new")
            (work / "new" / "vibehub").write_text("added")
            if attempt == 0:

                def fail():
                    raise OSError("restart failed")

                with self.assertRaisesRegex(OSError, "restart failed"):
                    updates.replace_files(self.root, work, fail)
                self.assertEqual((self.root / "VERSION").read_text(), "old")
                self.assertFalse((self.root / "vibehub").exists())
            else:
                updates.replace_files(self.root, work, lambda: None)
                self.assertEqual((self.root / "VERSION").read_text(), "new")
                self.assertEqual((work / "previous" / "VERSION").read_text(), "old")
            self.assertEqual((self.root / "game.sav").read_text(), "unchanged")


if __name__ == "__main__":
    unittest.main()
