"""Run with python3 linux/test_linux.py. All test data is isolated."""

import os
import tempfile
from pathlib import Path
import hashlib
import subprocess
import json
import copy
import zipfile


def check_upscaling():
    from unittest.mock import patch

    with tempfile.TemporaryDirectory() as temp:
        import engine, service

        base = Path(temp)
        with patch.object(engine, "CONFIG", base), patch.object(service, "RESUME", base / "Resume"):
            svc = object.__new__(service.Service)
            svc.lib = engine.Library(copy.deepcopy(engine.DEFAULTS))
            svc.lib.games["sample"] = dict(
                id="sample", path=str(base / "sample.bin"), platform="Example", kind="rom"
            )
            player = dict(exe=str(base / "retroarch"), args='-L gambatte_libretro.so "{rom}"')
            svc.lib.cfg["players"]["Example"] = player
            request = dict(owner="test", game="sample", autoState=False)
            off = dict(request, emulatorUpscaling=False)
            config = base / "retroarch.cfg"
            config.write_text('video_driver = "vulkan"\nvideo_shader_enable = "false"\n')
            path = Path(svc.checkpoint_args(request)[1])
            assert (
                'aspect_ratio_index = "22"' in path.read_text()
                and 'video_fullscreen_x = "0"' in path.read_text()
            )
            assert "video_fullscreen =" not in path.read_text()
            preset = base / "retroarch/shaders/shaders_slang/pixel-art-scaling"
            (preset / "shaders").mkdir(parents=True)
            (preset / "sharp-bilinear.slangp").touch()
            assert "--set-shader" not in svc.checkpoint_args(request)
            (preset / "shaders/sharp-bilinear.slang").touch()
            assert "--set-shader" in svc.checkpoint_args(request)
            assert "--set-shader" not in svc.checkpoint_args(off)
            assert "video_" not in path.read_text() and "savefile_directory" in path.read_text()
            player["args"] = '-L "cores/mupen64plus_next_libretro.so" "{rom}"'
            source = base / "retroarch/config/Mupen64Plus-Next/Mupen64Plus-Next.opt"
            source.parent.mkdir(parents=True)
            defaults = 'mupen64plus-aspect = "4:3"\nmupen64plus-43screensize = "640x480"\n'
            source.write_text(defaults)
            for screen, expected in [
                ((1280, 720), "960x720"),
                ((1920, 1080), "1440x1080"),
                ((2560, 1440), "1920x1440"),
                ((3840, 2160), "2880x2160"),
            ]:
                svc.checkpoint_args(request, screen)
                scaled = (path.parent / "upscale.opt").read_text()
                assert expected in scaled and "4:3" in scaled and "core_options_path" in path.read_text()
            svc.checkpoint_args(off)
            assert "core_options_path" not in path.read_text() and source.read_text() == defaults
            player.update(exe=str(base / "dolphin-emu"), args='-b -e "{rom}"')
            assert "Graphics.Settings.InternalResolution=0" in svc.checkpoint_args(request)
            assert len(svc.checkpoint_args(off)) == 1 and svc.checkpoint_args(off)[0].startswith(
                "--user="
            )
            player["args"] = '-C Graphics.Settings.InternalResolution=2 "{rom}"'
            assert "Graphics.Settings.InternalResolution=0" not in svc.checkpoint_args(request)
            player.update(exe=str(base / "mgba-qt"), args='"{rom}"')
            assert {"-f", "lockAspectRatio=1", "lockIntegerScaling=0"} <= set(
                svc.checkpoint_args(request)
            )
            assert svc.checkpoint_args(off) == []
            player.update(exe=str(base / "mGBA-0.10.AppImage"))
            assert "lockAspectRatio=1" in svc.checkpoint_args(request)
            player.update(exe=str(base / "other"))
            assert svc.checkpoint_args(request) == []
            print(
                "PASS display fit, shaders, N64 render sizes, standalone options, opt-out and save paths"
            )


def check_game_upscaler():
    from unittest.mock import patch
    import engine, service

    with tempfile.TemporaryDirectory() as tmp:
        root = Path(tmp)
        with patch.multiple(engine, DATA=root, CONFIG=root), patch.multiple(
            service, DATA=root, RESUME=root / "Resume"
        ):
            svc = object.__new__(service.Service)
            svc.owner = "first"
            engine.write("profiles", dict(current="first", players=[
                dict(id="first", name="One"), dict(id="second", name="Two")
            ]))
            svc.save_profile(dict(id="first", meta={"game": {"upscaleTarget": "1440"}}))
            (root / "profiles.tmp").write_text("{")
            first, second = svc.profiles()["players"]
            assert first["meta"]["game"]["upscaleTarget"] == "1440" and "meta" not in second
            try:
                svc.save_profile(second)
                raise AssertionError("Unexpected change to second player")
            except ValueError:
                pass

            svc.lib = engine.Library(copy.deepcopy(engine.DEFAULTS))
            svc.lib.games["game"] = dict(
                id="game", platform="Game Boy Advance", kind="rom", path=str(root / "game.gba")
            )
            player = svc.lib.cfg["overrides"]["game"] = {}
            request = dict(owner="first", game="game", autoState=True)
            slot = svc.slot("first", "game")
            shaders = root / "retroarch/shaders/shaders_slang"
            shaders.mkdir(parents=True)
            (shaders / "stock.slang").touch()
            config = 'video_driver = "vulkan"\nvideo_shader_enable = "false"\n'
            (root / "retroarch.cfg").write_text(config)
            for target, dolphin, gba, psp in [
                (720, 2, 5, 3), (1080, 3, 7, 4), (1440, 4, 9, 5), (2160, 6, 14, 8)
            ]:
                d = dict(request, upscaleTarget=str(target))
                player.update(exe=str(root / "dolphin-emu"), args='-e "{rom}"')
                assert f"Graphics.Settings.InternalResolution={dolphin}" in svc.checkpoint_args(d)
                player.update(exe=str(root / "mgba-qt"), args='"{rom}"')
                assert f"videoScale={gba}" in svc.checkpoint_args(d)
                player.update(exe=str(root / "PPSSPP-2.0.1.AppImage"))
                assert svc.checkpoint_args(d) == [f"--resolution-scale={psp}"]
                player.update(exe=str(root / "retroarch"), args='-L mupen64plus_next_libretro.so "{rom}"')
                svc.checkpoint_args(d, (1280, 720))
                options = (slot / "upscale.opt").read_text()
                assert f"{target * 4 // 3}x{target}" in options
                assert f"{target * 16 // 9}x{target}" in options
                player["args"] = '-L mgba_libretro.so "{rom}"'
                extra = svc.checkpoint_args(d)
                assert extra[-2] == "--set-shader"
                preset = Path(extra[-1]).read_text()
                assert f"scale_x0 = {target * 16 // 9}" in preset and f"scale_y0 = {target}" in preset
                assert 'video_fullscreen_x = "0"' in (slot / "vibe.cfg").read_text()
            assert "--set-shader" not in svc.checkpoint_args(dict(d, emulatorUpscaling=False))
            assert "video_" not in (slot / "vibe.cfg").read_text()
            assert "--set-shader" not in svc.checkpoint_args(dict(d, upscaleTarget="9999"))
            player["args"] += " --set-shader=custom"
            assert "--set-shader" not in svc.checkpoint_args(d)
            assert (root / "retroarch.cfg").read_text() == config
            print("PASS four presets, custom options, inactive targets, owner isolation and interrupted save")


def check_dolphin_data():
    from engine import classify, dolphin_data

    with tempfile.TemporaryDirectory() as temp:
        root = Path(temp)
        for folder, name in [
            ("Sys/Wii/shared2/wc24", "misc.bin"),
            ("User/Wii", "fst.bin"),
            ("Sys/GC", "font_japanese.bin"),
            ("GameCube", "Other.BIN"),
        ]:
            p = root / folder / name
            p.parent.mkdir(parents=True)
            p.write_bytes(bytes(260000))
            assert classify(p, "") is None and classify(p, "Wii") is None
        for system, offset, magic in [("Wii", 24, "5d1c9ea3"), ("GameCube", 28, "c2339f3d")]:
            p = root / system / "Disc.bin"
            p.parent.mkdir(exist_ok=True)
            p.write_bytes(bytes(offset) + bytes.fromhex(magic) + bytes(65536))
            assert classify(p, "") == system
            p.write_bytes(b"replaced")
            assert dolphin_data(p, system) and classify(p, "Genesis") == "Genesis"
        assert dolphin_data(root / "missing/fst.bin", "Wii", offline=True)
        assert not dolphin_data(root / "missing/Disc.bin", "Wii", offline=True)
        print("PASS Dolphin system data, raw discs, stale files and other platforms")


def run():
    with tempfile.TemporaryDirectory() as temp:
        os.environ.update(XDG_DATA_HOME=temp, XDG_CONFIG_HOME=temp)
        from engine import Library, link, arguments
        from service import Service

        base = Path(temp)
        choices = []
        svc = Service(lambda *a, **kw: choices.pop(0), lambda q: True)
        assert not svc.lib.scan().games
        assert not svc.lib.cfg["setupVersion"]
        svc.setup({"cmd": "start"})
        lib = base / "My games"
        lib.mkdir()
        game = lib / "My 'game' $1.gb"
        game.write_bytes(b"Game")
        (lib / "Mystery.iso").write_bytes(b"sample")
        (lib / "CUSA00011-test.pkg").write_bytes(b"game")
        (lib / "Xbox Series X").mkdir()
        (lib / "Xbox Series X" / "demo.xvc").write_bytes(b"demo")
        with zipfile.ZipFile(lib / "sample.zip", "w") as z:
            z.writestr("file.n64", "test")
        fm = base / "map.vibefolders"
        fm.write_text(
            json.dumps(dict(version=1, folders=[dict(path=r"E:\My games", platform="", deep=True)]))
        )
        choices.append(fm)
        result = svc.setup(dict(cmd="map"))
        assert len(result["pending"]) == 1 and not result["cfg"]["sources"]
        choices.append(lib)
        svc.setup(dict(cmd="mapRow", index="0"))
        programs = base / "My tools"
        (programs / "cores").mkdir(parents=True)
        ra = programs / "retroarch"
        ra.write_text('#!/bin/sh\nprintf "%s" "$3"\n')
        ra.chmod(0o755)
        (programs / "cores/gambatte_libretro.so").write_bytes(b"dummy")
        choices.append([programs])
        assert svc.setup(dict(cmd="programs"))["apps"][0]["title"] == "RetroArch"
        matches = svc.setup(dict(cmd="review"))
        assert matches["review"] == 1
        assert {x["system"] for x in matches["matches"]} == {
            "Game Boy",
            "PlayStation 4",
            "Nintendo 64",
            "Xbox Series X|S",
        }
        sys = "Game Boy"
        opt = svc.draft.suggestions[sys][0]
        assert opt["installed"] and not opt["current"]
        svc.setup(dict(cmd="select", system=sys, key=opt["key"], index=opt["key"]))
        assert svc.setup(dict(cmd="finish"))["cfg"]["setupVersion"] == 1
        player = svc.lib.cfg["players"][sys]
        command = arguments(player, game)
        assert command[0] == str(ra) and command[3:] == [str(game)]
        if os.name == "posix":
            assert subprocess.check_output(command, text=True) == str(game)
        ident = hashlib.sha256(("E:\\My games\\" + game.name).upper().encode()).hexdigest()[:20].upper()
        assert svc.lib.games[ident]["path"] == str(game)
        state = game.with_suffix(".state1")
        state.write_bytes(b"slot")
        assert "mode" not in svc.metadata("player", ident)
        choices.append(state)
        svc.save_link(dict(owner="player", game=ident))
        assert svc.metadata("player", ident)["mode"] == "retro"
        svc2 = Service(None, None)
        assert svc2.lib.cfg["players"] == svc.lib.cfg["players"]
        svc.setup(dict(cmd="start"))
        svc.setup(dict(cmd="remove", index="0"))
        assert svc.setup(dict(cmd="cancel"))["cfg"]["sources"]
        new = base / "moved"
        lib.rename(new)
        cfg = copy.deepcopy(svc.lib.cfg)
        link(cfg, new, cfg["sources"][0], 0)
        assert Library(cfg).scan().games[ident]["path"] == str(new / game.name)
        print("PASS Linux setup, Windows map, cancel, relink, game IDs, ROMs, core, argv, saves, restart")
        a, b, tools = base / "Drive A", base / "Drive B", base / "More utilities"
        for f in (a, b / "tools", tools):
            f.mkdir(parents=True)
        (a / "new.gb").write_bytes(b"Test")
        (b / "other.gb").write_bytes(b"Test")
        for f in (
            a / "dolphin-emu",
            b / "tools/mGBA-0.10.AppImage",
            b / "tools/discord",
            tools / "pcsx2",
        ):
            f.write_text("#!/bin/sh\nexit 1\n")
            f.chmod(0o755)
        if os.name == "posix":
            (a / "rpcs3").write_text("no execute permission")
        else:
            # Windows treats every existing file as executable for os.access(X_OK).
            (a / "rpcs3").mkdir()
        svc.setup(dict(cmd="start"))
        choices.append([a, b, a])
        added = svc.setup(dict(cmd="add", deep=False))
        assert len(added["cfg"]["sources"]) == 3
        assert {x["title"] for x in added["apps"]} == {"RetroArch", "Dolphin"}
        choices.append([a])
        keep = svc.setup(dict(cmd="add", deep=True))
        assert not keep["cfg"]["sources"][1]["deep"]
        edited = svc.setup(dict(cmd="edit", index="2", system="", deep=True))
        assert {x["title"] for x in edited["apps"]} == {"RetroArch", "Dolphin", "mGBA"}
        choices.append([tools, b, tools])
        extra = svc.setup(dict(cmd="programs"))
        assert len(extra["cfg"]["programFolders"]) == 3 and len(extra["apps"]) == 5
        assert len([a for a in extra["apps"] if a["emulator"]]) == 4
        assert extra["cfg"]["players"] == svc.lib.cfg["players"] and not extra["cfg"]["launchers"]
        choices.append([base / "not there"])
        try:
            svc.setup(dict(cmd="add"))
            raise AssertionError("Missing folder accepted")
        except FileNotFoundError:
            pass
        svc.setup(dict(cmd="review"))
        svc.setup(dict(cmd="cancel"))
        assert len(svc.lib.cfg["sources"]) == 1
        choices.append([a, b, a])
        result = svc.update("addFolder", dict(deep=True))
        assert len(result["cfg"]["sources"]) == 3 and len(result["apps"]) == 3
        assert any(x["title"] == "mGBA" and x["installed"] for x in result["suggestions"]["Game Boy"])
        after = svc.update("unlink", dict(path=str(b)))
        assert all(x["title"] != "mGBA" for x in after["apps"])
        print(
            "PASS Linux multi-folder selection, AppImage discovery, deduplication, removal and draft cancellation"
        )


if __name__ == "__main__":
    run()
    check_upscaling()
    check_game_upscaler()
    check_dolphin_data()
