"""Run with python3 linux/test_linux.py. All test data is isolated."""
import os
import tempfile
from pathlib import Path
import hashlib
import subprocess
import json
import copy
import zipfile

def run():
    with tempfile.TemporaryDirectory() as temp:
        os.environ.update(XDG_DATA_HOME=temp,XDG_CONFIG_HOME=temp)
        from engine import DEFAULTS, Library, link, folder_map, arguments
        from service import Service
        base=Path(temp)
        choices=[]
        svc=Service(lambda *a,**kw: choices.pop(0),lambda q: True)
        assert not svc.lib.scan().games
        assert not svc.lib.cfg["setupVersion"]
        svc.setup({"cmd":"start"})
        lib=base/"My games"
        lib.mkdir()
        game=lib/"My 'game' $1.gb"
        game.write_bytes(b"Game")
        (lib/"Mystery.iso").write_bytes(b"sample")
        (lib/"CUSA00011-test.pkg").write_bytes(b"game")
        (lib/"Xbox Series X").mkdir()
        (lib/"Xbox Series X"/"demo.xvc").write_bytes(b"demo")
        with zipfile.ZipFile(lib/"sample.zip","w") as z:
            z.writestr("file.n64","test")
        fm=base/"map.vibefolders"
        fm.write_text(json.dumps(dict(version=1,folders=[dict(path=r"E:\My games",platform="",deep=True)])))
        choices.append(fm)
        result=svc.setup(dict(cmd="map"))
        assert len(result["pending"])==1 and not result["cfg"]["sources"]
        choices.append(lib)
        svc.setup(dict(cmd="mapRow",index="0"))
        programs=base/"My tools"
        (programs/"cores").mkdir(parents=True)
        ra=programs/"retroarch"
        ra.write_text('#!/bin/sh\nprintf "%s" "$3"\n')
        ra.chmod(0o755)
        (programs/"cores/gambatte_libretro.so").write_bytes(b"dummy")
        choices.append(programs)
        assert svc.setup(dict(cmd="programs"))["apps"][0]["title"]=="RetroArch"
        matches=svc.setup(dict(cmd="review"))
        assert matches["review"]==1
        assert {x["system"] for x in matches["matches"]}=={"Game Boy","PlayStation 4","Nintendo 64","Xbox Series X|S"}
        sys="Game Boy"
        opt=svc.draft.suggestions[sys][0]
        assert opt["installed"] and not opt["current"]
        svc.setup(dict(cmd="select",system=sys,key=opt["key"],index=opt["key"]))
        assert svc.setup(dict(cmd="finish"))["cfg"]["setupVersion"]==1
        player=svc.lib.cfg["players"][sys]
        assert subprocess.check_output(arguments(player,game),text=True)==str(game)
        ident=hashlib.sha256(("E:\\My games\\"+game.name).upper().encode()).hexdigest()[:20].upper()
        assert svc.lib.games[ident]["path"]==str(game)
        state=game.with_suffix(".state1")
        state.write_bytes(b"slot")
        assert svc.metadata("player",ident)["mode"]=="retro"
        svc2=Service(None,None)
        assert svc2.lib.cfg["players"]==svc.lib.cfg["players"]
        svc.setup(dict(cmd="start"))
        svc.setup(dict(cmd="remove",index="0"))
        assert svc.setup(dict(cmd="cancel"))["cfg"]["sources"]
        new=base/"moved"
        lib.rename(new)
        cfg=copy.deepcopy(svc.lib.cfg)
        link(cfg,new,cfg["sources"][0],0)
        assert Library(cfg).scan().games[ident]["path"]==str(new/game.name)
        print("PASS Linux setup, Windows map, cancel, relink, game IDs, ROMs, core, argv, saves, restart")


if __name__=="__main__":
    run()
