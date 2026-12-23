"""Run python3 -B linux/test_pad.py. No desktop, account, files or input devices required."""

from pathlib import Path
import sys
from types import SimpleNamespace
import unittest
from unittest.mock import Mock, patch

if sys.platform == "win32":
    # The embedded Windows test interpreter has no GTK or project search path.
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    sys.modules["gi"] = Mock()
    sys.modules["gi.repository"] = Mock(Gtk=SimpleNamespace(Application=object))

import app
import controls
import test_release


def session(pid=99, begin=1000):
    proc = Mock(pid=pid, returncode=None) if pid else None
    if proc:
        proc.poll.return_value = None
    info = dict(
        id=str(pid),
        key="game-" + str(pid),
        owner="player",
        last=0,
        returned=0,
        begin=begin,
        seconds=0,
        detached=not proc,
        manualReturn=True,
    )
    return dict(
        info=info, proc=proc, parked=False, xid=0, capture=False, played=0, updated=begin, sent=begin
    )


class Host:
    input = app.Vibe.input
    release = app.Vibe.release
    set_paused = app.Vibe.set_paused
    action = app.Vibe.action
    focused = app.Vibe.focused
    text_target = app.Vibe.text_target
    watch_field = app.Vibe.watch_field
    after_click = app.Vibe.after_click
    type_key = app.Vibe.type_key
    board_closed = app.Vibe.board_closed
    open_board = app.Vibe.open_board
    monitor = app.Vibe.monitor
    poll_updates = app.Vibe.poll_updates
    save_notice = app.Vibe.save_notice

    def __init__(self):
        self.views = {"pad": Mock(role="pad"), "hub": Mock(role="hub")}
        for view in self.views.values():
            view.window.is_active.return_value = False
            view.window.get_visible.return_value = True
        self.service = Mock(owner="player")
        self.desktop = Mock(spec=controls.XDesktop, ready=True)
        self.desktop.active.return_value = (0, 0, False)
        self.pad = Mock(changed=False)
        self.pad.status.return_value = dict(connected=True, family="xbox", buttons=0, slot=1)
        self.board = test_release.TestBoard()
        self.board.on_hide = self.board_closed
        self.buttons = set()
        self.pad_on = True
        self.paused = self.rearm = self.media_focus = self.hub_active = self.enter_held = False
        self.last_status = self.last_tick = self.focus_time = self.combo = self.click_at = 0
        self.speed_x = self.speed_y = self.wheel = 0
        self.editor = self.last_focus = self.dialog = self.last_pad_status = self.click_target = None
        self.settings = {"auto": False}
        self.sessions = {}
        self.streaming = app.MediaPlayer(self)
        self.show, self.tap, self.capture, self.alert = Mock(), Mock(), Mock(), Mock()
        self.board.hide()


class PadTests(unittest.TestCase):
    def setUp(self):
        self.host = h = Host()
        self.hub, self.pad = h.views["hub"], h.views["pad"]
        self.t = 100
        for name in ("Gio", "GLib"):
            patcher = patch.object(app, name)
            patcher.start()
            self.addCleanup(patcher.stop)
        self.tick()

    def test_pad_requests_review_and_defers_notice(self):
        host = self.host
        host.notice_busy = host.busy = False
        host.notice_due = 123
        host.notice_state = {}
        host.pending_notice = "3.0.0"
        host.service.owner = ""
        self.hub.ready = True
        self.hub.send.reset_mock()
        host.action(self.pad, "openUpdates", {})
        host.show.assert_called_once_with("hub")
        host.poll_updates()
        self.assertTrue(host.review_update)
        self.hub.send.assert_not_called()
        host.service.owner = "player"
        host.sessions["game"] = session()
        self.hub.window.is_active.return_value = True
        host.poll_updates()
        self.hub.send.assert_called_once_with(openUpdates=True)
        self.assertEqual(host.pending_notice, "3.0.0")
        host.sessions.clear()
        with patch.object(app, "write") as save:
            host.poll_updates()
            self.hub.send.assert_called_with(updateAvailable="3.0.0")
            save.assert_called_once_with("update-notice", {"next": 123, "shown": "3.0.0"})
        self.assertEqual(host.pending_notice, "")

    def test_back_cancels_dialog_without_clicking_through(self):
        host = self.host
        for ready in (True, False):
            host.desktop.ready = ready
            host.dialog = Mock()
            self.tick()
            with patch.object(app.Gtk, "ResponseType", SimpleNamespace(CANCEL=-6), create=True):
                self.tick(8192)
            host.dialog.response.assert_called_once_with(-6)
            host.dialog = None
            self.tick(8192, edge=0)
            self.tick()
            host.desktop.mouse.assert_not_called()
        host.desktop.ready = True
        self.tick()
        self.tick(8192)
        host.desktop.mouse.assert_called_with(3, True)

    def tick(self, mask=0, edge=None, changed=False, axes=(0, 0, 0, 0), dt=0.1):
        self.t += dt
        pad = self.host.pad
        pad.changed = changed
        pad.status.return_value = dict(pad.status.return_value, buttons=mask)
        if changed:
            pad.status.return_value.update(family="switch", slot=2)
        pad.read.return_value = (mask, mask if edge is None else edge, mask, axes)
        with patch.object(app.time, "monotonic", return_value=self.t):
            self.host.input()

    def takeover(self, button):
        self.tick(button, changed=True)
        self.assertEqual(self.pad.send.call_args.kwargs["family"], "switch")
        self.tick(button, 0, dt=0.7)
        self.tick(button | 4096, 4096)
        self.tick(axes=(0, 0, 0, 0.7))
        self.tick(button)
        self.tick()

    def test_takeover_desktop(self):
        h = self.host
        self.tick(4096)
        self.takeover(131072)
        self.assertEqual([c.args for c in h.desktop.mouse.call_args_list], [(1, True), (1, False)])
        self.tick(131072)
        h.desktop.mouse.assert_called_with(1, True)

    def test_dolphin_pointer(self):
        for title, modal, tracked, fullscreen, desktop in (
            ("Dolphin 2506a", False, False, False, True),
            ("Update available", False, True, False, True),
            ("Dolphin 2609b", False, False, False, True),
            ("Settings", True, True, False, True),
            ("Dolphin 2506a", False, True, False, False),
            ("Dolphin 2506a", False, False, True, False),
            ("Dolphin 2506a | Example | 60 FPS", False, False, False, False),
            ("Dolphin", False, False, False, False),
            ("", False, False, False, False),
        ):
            with self.subTest(title=title):
                self.assertEqual(controls.dolphin_desktop(title, modal, tracked, fullscreen), desktop)

    def test_dolphin_window_reuse(self):
        host = self.host
        host.desktop.active.return_value = (4321, 6543, False)
        host.desktop.dolphin_pointer.return_value = True
        with patch.object(Path, "read_text", return_value="dolphin-emu"):
            self.tick()
            self.assertFalse(host.game_guard)
            host.desktop.dolphin_pointer.return_value = False
            self.tick(dt=0.2)
            self.assertTrue(host.game_guard)
            host.desktop.dolphin_pointer.return_value = True
            self.tick(4096, dt=0.2)
            self.assertFalse(host.game_guard)
            host.desktop.mouse.assert_not_called()
            self.tick()
            self.tick(4096)
            host.desktop.mouse.assert_called_with(1, True)

    def test_takeover_hub(self):
        self.hub.window.is_active.return_value = True
        self.host.sessions["game"] = session()
        self.takeover(4096)
        self.assertFalse(any("key" in c.kwargs for c in self.hub.send.call_args_list))
        self.assertEqual(self.host.sessions["game"]["info"]["owner"], "player")
        self.tick(4096)
        self.hub.send.assert_called_with(tilePress="down")
        self.tick()
        self.hub.send.assert_any_call(tilePress="up")

    def test_takeover_keyboard(self):
        board = self.host.board
        board.show(100)
        board.erase_at = 1
        self.takeover(16384)
        self.assertEqual(board.sent, [])
        self.assertEqual(board.family, "switch")
        self.tick(32768)
        self.assertEqual(board.sent, ["Space"])

    def test_takeover_media(self):
        h = self.host
        h.streaming.active = Mock(return_value=True)
        h.streaming.scheme = "Video"
        self.tick()
        h.streaming.held, h.streaming.pressed = 65536, 16
        self.takeover(65536)
        h.tap.assert_not_called()
        h.show.assert_not_called()
        self.tick(32768)
        h.tap.assert_called_with("k")

    def test_pause_button_cancels_pending_state_and_blocks_queued_text(self):
        h = self.host
        h.board.show(100)
        h.editor = self.hub
        h.board.shift = h.board.caps = True
        h.buttons = {1, 3}
        h.click_at = h.board.erase_at = h.pad.repeat = 1
        h.streaming.pressed = h.streaming.held = h.streaming.retry = 1
        h.action(self.pad, "pause", {})
        self.assertTrue(h.paused)
        self.assertFalse(h.buttons or h.click_at or h.board.window.is_visible() or h.editor)
        self.assertFalse(h.pad.repeat or h.board.erase_at or h.board.shift or h.board.caps)
        self.assertFalse(h.streaming.pressed or h.streaming.held or h.streaming.retry)
        self.assertEqual({c.args for c in h.desktop.mouse.call_args_list}, {(1, False), (3, False)})
        self.assertFalse(h.after_click(1))
        h.type_key("Space")
        h.tap.assert_not_called()
        self.hub.js.assert_not_called()
        with self.assertRaises(ValueError):
            h.action(self.hub, "keyboard", {})
        self.tick()
        self.hub.window.is_active.return_value = True
        self.tick(8)
        self.hub.send.assert_called_with(key="right")

    def test_pause_chord_then_space_then_resume(self):
        h = self.host
        h.board.show(100)
        self.tick(16)
        self.tick(48, 32)
        self.tick(48, 0, dt=0.7)
        self.assertTrue(h.paused)
        self.tick()
        self.tick(32768)
        self.assertEqual(h.board.sent, [])
        self.assertFalse(h.board.window.is_visible())
        h.tap.assert_not_called()
        self.tick(48)
        self.tick(48, 0, dt=0.7)
        self.assertFalse(h.paused)
        self.tick(4096)
        h.desktop.mouse.assert_not_called()
        self.tick()
        self.tick(16384)
        self.tick()
        self.tick(16)
        self.tick()
        self.assertEqual(h.board.sent, ["Enter"])

    def field_click(self):
        h = self.host
        h.listener = True
        h.atspi = Mock()
        h.settings["auto"] = True
        h.last_focus = Mock()
        h.last_focus.get_process_id.return_value = 33
        h.desktop.click_point.return_value = (33, 22, 11, 302, 404)
        h.desktop.watch_click.return_value = True
        self.tick(4096)
        self.assertTrue(h.click_at)
        self.tick()
        return h.click_at

    def test_click_needs_same_target_through_focus_and_delay(self):
        h = self.host
        when = self.field_click()
        first = h.last_focus
        h.focused(SimpleNamespace(source=Mock(), detail1=True))
        h.focused(SimpleNamespace(source=first, detail1=True))
        h.after_click(when)
        self.assertFalse(h.board.window.is_visible())
        when = self.field_click()
        h.desktop.click_point.return_value = (33, 22, 11, 302, 500)
        h.after_click(when)
        self.assertFalse(h.board.window.is_visible())
        when = self.field_click()
        h.desktop.watch_click.return_value = False  # physical re-click at the original point
        h.after_click(when)
        self.assertFalse(h.board.window.is_visible())
        when = self.field_click()
        self.tick(8)
        h.after_click(when)
        self.assertFalse(h.board.window.is_visible())
        when = self.field_click()
        h.after_click(when)
        self.assertTrue(h.board.window.is_visible())

    def test_wayland_manual_qwerty_and_unverified_game_do_not_block_desktop(self):
        h = self.host
        h.desktop = controls.Portal()
        h.desktop.ready = True
        h.desktop.emit = Mock()
        h.settings["auto"] = True
        h.sessions["game"] = session()
        self.tick(4096)
        self.assertFalse(h.click_at or self.pad.send.call_args.kwargs["game"])
        h.desktop.emit.assert_called_with("PointerButton", "iu", 272, 1)
        self.tick()
        self.tick(16384)
        self.assertTrue(h.board.window.is_visible())

    def test_return_without_pid_records_one_game_and_no_play_time(self):
        h = self.host
        older, newer = session(), session(55, 2000)
        h.sessions = {"older": older, "newer": newer}
        with patch.object(app, "now", return_value=13000):
            self.tick(192)
            self.hub.window.is_active.return_value = True
            self.tick()
            h.monitor()
        self.assertTrue(newer["parked"])
        self.assertEqual(newer["info"]["returned"], 13000)
        self.assertFalse(newer["info"]["last"] or newer["info"]["seconds"] or older["parked"])
        self.assertFalse(older["info"]["returned"])
        h.show.assert_called_once_with("hub")

    def test_only_matching_foreground_intervals_count(self):
        h = self.host
        s = session()
        h.sessions = {"game": s}
        for ms, pid in ((2000, 0), (3000, 99), (4000, 99), (5000, 11), (6000, 99), (7000, 0)):
            h.desktop.active.return_value = (pid, 1 if pid else 0, False)
            with patch.object(app, "now", return_value=ms):
                h.monitor()
        self.assertEqual(s["info"]["last"], 6000)
        self.assertEqual(s["info"]["seconds"], 1)
        self.assertFalse(s["info"]["manualReturn"])

    def test_detached_launcher_does_not_claim_a_game_or_suppress_desktop(self):
        h = self.host
        s = session(0)
        h.sessions = {"launcher": s}
        h.desktop.active.return_value = (app.os.getpid(), 1, False)
        self.tick(4096)
        h.desktop.mouse.assert_called_once_with(1, True)
        app.park_game(h, 0)
        self.assertTrue(s["parked"] and s["info"]["detached"])
        self.assertFalse(s["info"]["returned"] or s["info"]["seconds"])

    @patch.object(controls, "Gio")
    def test_portal_denial_retry_and_revocation(self, gio):
        h = self.host
        h.desktop = p = controls.Portal()
        bus = gio.bus_get_sync.return_value
        bus.is_closed.return_value = False
        bus.get_unique_name.return_value = ":1.42"

        def respond(code=0, **values):
            data = Mock()
            data.unpack.return_value = code, values
            p.response(bus, None, next(iter(p.waiting)), None, None, data, None)

        self.tick()
        gio.bus_get_sync.assert_not_called()
        self.pad.window.is_active.return_value = True
        self.tick(4096)
        self.tick()
        self.assertTrue(self.pad.send.call_args.kwargs["portalPending"])
        respond(1)
        self.pad.window.is_active.return_value = False
        self.hub.window.is_active.return_value = True
        self.tick(4096)
        self.hub.send.assert_called_with(tilePress="down")
        self.tick()
        self.hub.send.assert_any_call(tilePress="up")
        self.assertTrue(self.pad.send.call_args.kwargs["portalError"])
        self.assertFalse(p.pending or p.ready)
        for devices in (1, 3):
            h.action(self.pad, "portal", {})
            respond(session_handle="/session")
            respond()
            respond(devices=devices)
            self.assertEqual(p.ready, devices == 3)
            self.assertFalse(p.pending)
        self.tick()
        self.assertTrue(self.pad.send.call_args.kwargs["desktopReady"])
        p.closed(bus, None, "/session")
        self.tick()
        self.assertFalse(self.pad.send.call_args.kwargs["desktopReady"])
        self.assertTrue(p.error)


if __name__ == "__main__":
    unittest.main(verbosity=2)
