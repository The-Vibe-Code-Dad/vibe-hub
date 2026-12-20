"""Exercise player handoff without launching or closing any real games."""

from types import SimpleNamespace
import unittest
from unittest.mock import Mock, patch
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import session_flow as flow


class SwitchTests(unittest.TestCase):
    def setUp(self):
        self.host = SimpleNamespace(
            service=SimpleNamespace(owner="a", lib=SimpleNamespace(cfg={})),
            sessions={},
            ui_call=lambda work: work(),
            views={"hub": Mock()},
            backups=0,
            auto_backup=Mock(),
            backup_results={},
        )
        for k in ("a1", "a2"):
            self.host.sessions[k] = dict(info=dict(id=k, key=k, name="Game", owner="a"), slot=object())
        self.h = self.host
        self.h.handoff = Mock(side_effect=self.save)

    def save(self, d, progress):
        progress("Waiting for exit")
        self.h.sessions.pop(d["game"])

    def test_exact_authorization(self):
        for keys in [[], ["a1"], ["a1", "a1"], ["a1", "a2", "a3"]]:
            with self.assertRaises(ValueError):
                flow.park(self.h, dict(sessions=keys))
        self.h.sessions["a2"]["info"]["owner"] = "b"
        with self.assertRaises(ValueError):
            flow.park(self.h, dict(sessions=["a1", "a2"]))
        self.h.handoff.assert_not_called()

    def test_manual_game_prevents_any_close(self):
        self.h.sessions["a2"]["slot"] = None
        with self.assertRaisesRegex(ValueError, "save and quit"):
            flow.park(self.h, dict(sessions=["a1", "a2"]))
        self.h.handoff.assert_not_called()

    def test_partial_retry_duplicate_titles(self):
        def fail_second(d, progress):
            if d["game"] == "a2":
                raise OSError("Disk unavailable")
            self.save(d, progress)

        self.h.handoff.side_effect = fail_second
        with self.assertRaisesRegex(ValueError, "Disk unavailable"):
            flow.park(self.h, dict(sessions=["a1", "a2"]))
        self.assertEqual(self.h.views["hub"].send.call_args.kwargs["finishedKeys"], ["a1"])
        self.assertEqual(list(self.h.sessions), ["a2"])
        self.h.handoff.side_effect = self.save
        self.assertTrue(flow.park(self.h, dict(sessions=["a2"])))
        self.assertEqual([c.args[0]["game"] for c in self.h.handoff.call_args_list], ["a1", "a2", "a2"])

    def test_backup_review_and_retry(self):
        self.h.service.lib.cfg["ludusavi"] = "backup"
        with patch.object(flow.threading, "Thread"):
            flow.start_backup(self.h, ("backup", "Game"), "a1", "a", "Game")
            flow.finish_backup(self.h, "a1", "a", False, "Disk full")
            key = flow.results(self.h, "a")[0]["key"]
            self.assertFalse(flow.results(self.h, "b"))
            with self.assertRaises(ValueError):
                flow.review(self.h, dict(keys=["old"], retry=True))
            flow.review(self.h, dict(keys=[key], retry=True))
        self.assertNotIn(key, self.h.backup_results)
        self.assertTrue(flow.results(self.h, "a")[0]["backupPending"])
        flow.finish_backup(self.h, "a1", "a", True, "Done")
        self.assertTrue(flow.results(self.h, "a")[0]["backupOK"])

    def test_reconnected_game_requires_manual_exit_and_rejects_reused_pid(self):
        self.h.track_processes = True
        row = dict(pid=42, stamp="boot/7", info=self.h.sessions["a1"]["info"])
        row["info"].update(begin=1, managed=True)
        self.h.sessions.clear()
        with (
            patch.object(flow, "read", return_value=[row]),
            patch.object(flow, "process_stamp", side_effect=["boot/8", "boot/7"]),
        ):
            flow.resume_records(self.h, 10)
            self.assertFalse(self.h.sessions)
            flow.resume_records(self.h, 12)
        self.assertFalse(self.h.sessions["a1"]["info"]["managed"])
        with self.assertRaisesRegex(ValueError, "save and quit"):
            flow.park(self.h, dict(sessions=["a1"]))
        self.h.handoff.assert_not_called()


if __name__ == "__main__":
    unittest.main()
