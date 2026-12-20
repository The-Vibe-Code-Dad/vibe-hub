"""Run with python3 linux/test_streaming.py. No browser or account is needed."""

from types import SimpleNamespace
import unittest
from pathlib import Path
from tempfile import TemporaryDirectory
import json
from stream_extras import Features
from unittest.mock import Mock, patch
from streaming import Player, address, binding, external, folder, locate


class Streams(unittest.TestCase):
    def test_addresses(self):
        for raw in (
            "file:///secret",
            "javascript:x",
            "vibe://local/",
            "http://a:b@localhost",
            "https://u@example.com",
            "--app=https://site",
            "https://a\nb",
            "https://host:99999",
        ):
            with self.subTest(raw=raw), self.assertRaises(ValueError):
                address(raw)
        self.assertEqual(address("http://localhost:8096/web"), "localhost")
        self.assertTrue(external(address("https://www.netflix.com/browse")))
        self.assertFalse(external("netflix.com.example.org"))
        self.assertFalse(external("mynetflix.com"))

    def test_profile_and_browser(self):
        self.assertNotEqual(folder("a"), folder("b"))
        self.assertEqual(folder("../a").parent, folder("b").parent)
        with patch(
            "streaming.shutil.which", lambda name: "/usr/bin/chromium" if name == "chromium" else None
        ):
            self.assertEqual(locate("Any"), ("Chromium", "/usr/bin/chromium"))
            self.assertIsNone(locate("Chrome"))
            self.assertIsNone(locate("/tmp/program"))

    def test_toggle_scope_and_cache(self):
        with TemporaryDirectory() as tmp:
            root = Path(tmp)
            d = dict(url="https://www.twitch.tv/example", extras=dict(ads=True, bttv=True, sponsor=True))
            f = Features(root, d)
            js = "/* NightDev BetterTTV fixture */" + " " * 11000
            with patch("stream_extras.fetch", return_value=js) as fetch:
                f.prepare()
                f.prepare()
                fetch.assert_called_once()
            path = f.extension("Brave")
            state = json.loads((path / "manifest.json").read_text())
            self.assertNotIn("background", state)
            self.assertIn("declarative_net_request", state)
            self.assertEqual((path / "betterttv.js").read_text(), js)
            with self.assertRaises(ValueError):
                f.extension("Firefox")
            d.update(url="https://www.youtube.com/", extras={"sponsor": True})
            f = Features(root, d)
            state = json.loads((f.extension("Brave") / "manifest.json").read_text())
            self.assertIn("background", state)
            self.assertNotIn("declarative_net_request", state)
            self.assertEqual((path / "betterttv.js").read_text(), "")
            self.assertIsNone(Features(root, dict(url=d["url"])).extension("Brave"))
            self.assertEqual((path / "features.js").read_text(), "")

    def test_media_buttons(self):
        host = Mock()
        host.views = {"hub": Mock()}
        p = Player(host)
        p.scheme = "Video"
        p.site = "example.test"
        for time, (bit, expected) in enumerate(
            [
                (32768, "k"),
                (256, "j"),
                (512, "l"),
                (65536, "AudioLowerVolume"),
                (131072, "AudioRaiseVolume"),
                (32, "Return"),
            ]
        ):
            p.input(bit, bit, time)
            host.tap.assert_called_with(expected)
            host.tap.reset_mock()
        p.input(8192, 8192, 8)
        host.tap.assert_called_with("Left", "Alt_L")
        self.assertEqual(binding("System", "play"), ("AudioPlay",))
        self.assertEqual(binding("Standard", "play"), ("space",))
        p.input(16, 16, 9)
        host.show.assert_not_called()
        p.input(0, 0, 10)
        host.show.assert_called_once_with("hub")

    def test_focus_and_exit(self):
        h = SimpleNamespace(desktop=Mock(), show=Mock(), last_focus=None)
        p = Player(h)
        p.process = Mock(pid=42)
        p.process.poll.return_value = None
        h.desktop.active.return_value = 43, 88, True
        self.assertFalse(p.active(True))
        h.desktop.active.return_value = 42, 99, True
        self.assertTrue(p.active(True))
        p.stop()
        p.process.terminate.assert_called_once()
        h.show.assert_called_once_with("hub")


if __name__ == "__main__":
    unittest.main()
