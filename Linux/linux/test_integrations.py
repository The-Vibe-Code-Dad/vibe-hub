"""Offline connection, catalogue and Discord protocol checks. Uses temporary data only."""

import json
from pathlib import Path
import struct
import sys
import tempfile
import unittest
from types import SimpleNamespace
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parent))
import integrations as m


class Integrations(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        data = Path(temp.name)
        (data / "Art").mkdir()
        change = patch.object(m, "DATA", data)
        change.start()
        self.addCleanup(change.stop)
        self.player = SimpleNamespace(owner="test", allowed=set())
        self.conn = m.Connections("test", self.player)

    def test_account(self):
        with (
            patch.object(m.shutil, "which", return_value="/usr/bin/secret-tool"),
            patch.object(m.subprocess, "run") as tool,
        ):
            fields = ["unit-fixture", "secret-value"]
            status = self.conn.run(dict(cmd="put", provider="retro", fields=fields))
            self.assertNotIn(fields[1], json.dumps(status))
            self.assertNotIn(fields[1], str(tool.call_args.args[0]))
            self.assertEqual(json.loads(tool.call_args.kwargs["input"]), fields)
            self.assertEqual(self.conn.credentials("retro"), fields)
            self.assertEqual(m.Connections("test2", self.player).status()["saved"], [])
            self.assertEqual(self.conn.run(dict(cmd="forget", provider="retro"))["saved"], [])
            with self.assertRaises(ValueError):
                self.conn.credentials("retro")

    def test_no_plaintext(self):
        with patch.object(m.shutil, "which", return_value=None), self.assertRaises(ValueError):
            self.conn.run(dict(cmd="put", provider="grid", fields=["unit-secret"]))
        self.assertFalse(list(self.conn.root.iterdir()))

    def test_routing(self):
        for url in (
            "https://cdn2.steamgriddb.com.other.invalid/",
            "https://example.invalid@cdn2.steamgriddb.com/a",
            "http://cdn.steamstatic.com/a",
        ):
            with self.assertRaises(ValueError):
                m.image_url(dict(url=url), None)
        with self.assertRaises(ValueError):
            m.image_url(dict(source="libretro", repo="x/../y", url="title"), None)
        with patch.object(
            m,
            "read_url",
            return_value=b'{"tree":[{"path":"Named_Boxarts/Test.png"},{"path":"Named_Snaps/Other.png"}]}',
        ):
            self.assertEqual(self.conn.run(dict(cmd="index", value="System_Name")), ["Test"])
        with patch.object(m, "read_url", return_value=b'{"data":[]}') as request:
            m.catalogue("grids", dict(value="678"), lambda k: ["fixture"])
            self.assertIn("grids/game/678?", request.call_args.args[0])
            self.assertNotIn("fixture", request.call_args.args[0])
            self.assertEqual(request.call_args.args[1], "fixture")

    def test_screen_redaction(self):
        j = {
            "response": {
                "jeux": [
                    dict(
                        id=42,
                        noms=[dict(region="us", text="Fixture")],
                        medias=[
                            dict(type="box-2D", region="us", url="https://example.invalid/?key=secret")
                        ],
                    )
                ]
            }
        }
        rows = m.screen_rows(j)
        self.assertNotIn("secret", json.dumps(rows))
        self.assertEqual(rows[0]["media"], [dict(type="box-2D", region="us")])

    def test_no_rejected_preview_files(self):
        with (
            patch.object(m, "read_url", return_value=b"preview"),
            patch.object(m, "picture_type", return_value="png"),
        ):
            result = self.conn.run(
                dict(cmd="picture", url="https://cdn2.steamgriddb.com/grid/test.png", preview=True)
            )
        self.assertFalse(list((m.DATA / "Art").iterdir()))
        self.assertTrue(result["src"].startswith("data:image/png;"))
        path = self.conn.run(dict(cmd="keep", value=result["key"]))
        self.assertIn(Path(path).name, self.player.allowed)
        self.player.owner = "other"
        with self.assertRaises(ValueError):
            self.conn.run(dict(cmd="status"))

    def test_discord_handshake_ping_activity(self):
        def packet(op, data):
            return struct.pack("<II", op, len(data)) + data

        class Fake:
            received = packet(3, b"hi") + packet(1, b'{"evt":"READY"}') + packet(1, b'{"nonce":"123"}')
            sent = []

            def recv(self, n):
                n = min(3, n)
                part, self.received = self.received[:n], self.received[n:]
                return part

            def sendall(self, data):
                self.sent.append(data)

            def close(self):
                self.closed = True

        status = m.Presence()
        status.sock = client = Fake()
        status.exchange(0, dict(v=1, client_id="fixture"))
        status.exchange(1, dict(cmd="SET_ACTIVITY"), "123")
        self.assertEqual(client.sent[1], packet(4, b"hi"))
        self.assertIn(b"SET_ACTIVITY", client.sent[2])
        status.close()
        self.assertTrue(client.closed)


if __name__ == "__main__":
    unittest.main()
