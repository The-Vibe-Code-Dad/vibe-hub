"""Bridge operations shared by the Linux library, setup and test suite."""
import copy
import json
import os
from pathlib import Path
import re
import shutil
import shlex
import threading
from urllib.request import urlopen
from urllib.parse import quote
from uuid import uuid4
import zipfile

from engine import (DATA, DEFAULTS, AUDIO, IMAGES, SYSTEMS, Library, available, folder_map,
                    identity, link, read, retro_dirs, runnable, write)

ART = DATA/"Art"
RESUME = DATA/"Resume"


from extras import Cancelled, Extras
from statecheck import valid


def download(url, limit=12*1024*1024):
    with urlopen(url,timeout=12) as response:
        data = response.read(limit+1)
    if len(data)>limit:
        raise ValueError("File too large.")
    return data


def imported(path):
    return "/media/"+path.name


def app_file(path, desktop=False):
    if not ((desktop and path.suffix==".desktop" and path.is_file()) or runnable(path)):
        raise ValueError("Select a trusted executable. AppImages need execute permission.")
    return str(path)


class Service(Extras):
    def __init__(self, pick, confirm):
        ART.mkdir(parents=True,exist_ok=True)
        self.pick,self.confirm = pick,confirm
        self.lib = Library({**copy.deepcopy(DEFAULTS),**read("sources",{})})
        if not self.lib.cfg.get("ludusavi"):
            self.lib.cfg["ludusavi"]=shutil.which("ludusavi") or ""
        self.draft = None
        self.pending = []
        self.stop = threading.Event()
        self.links = read("saves",{})
        self.media = {}

    def media_file(self,key):
        if not re.fullmatch(r"[A-Za-z0-9.]+",key):
            return
        p = self.media.get(key) or self.lib.media.get(key) or ART/key
        if p.suffix.lower() in AUDIO+IMAGES and p.is_file():
            return p

    def choose_folders(self,c,d,programs=False):
        title="Choose trusted emulator folders" if programs else "Choose game folders or mounted drives"
        folders=self.pick(title,folder=True,multiple=True)
        known=set(c["programFolders"] if programs else (s["path"] for s in c["sources"]))
        for p in folders:
            path=Path(p).resolve(strict=True)
            if not path.is_dir():
                raise ValueError("Choose a folder.")
            if str(path) in known:
                continue
            if programs:
                c["programFolders"].append(str(path))
            else:
                link(c,path,dict(system=d.get("system",d.get("platform","")),deep=d.get("deep",True)))
            known.add(str(path))

    def setup(self,d):
        cmd = d["cmd"]
        idx = int(d["index"]) if str(d.get("index","")).isdigit() else -1
        sys = d.get("system","")
        if cmd=="start":
            self.draft = Library(copy.deepcopy(self.lib.cfg),self.stop)
            self.pending = []
        if self.draft is None:
            raise ValueError("Open Setup again.")
        draft = self.draft
        c = copy.deepcopy(draft.cfg)
        if cmd in ("skip","cancel","finish"):
            if cmd=="finish":
                if self.pending or not draft.suggestions:
                    raise ValueError("Scan and review your library first.")
                c["setupVersion"]=1
                write("sources",c)
                self.lib = draft
                self.lib.cfg=c
                self.lib.stop=threading.Event()
            elif cmd=="skip":
                self.lib.cfg["setupVersion"]=1
                write("sources",self.lib.cfg)
            self.draft = None
            return self.lib.state()
        if cmd=="map":
            self.pending = folder_map(self.pick("Import folder map"))
        elif cmd=="ignore":
            self.pending.pop(idx)
        elif cmd=="add":
            self.choose_folders(c,d)
        elif cmd in ("relink","mapRow"):
            source = self.pending[idx] if cmd=="mapRow" else c["sources"][idx]
            path = self.pick("Choose the folder for "+source.get("path","your games"),folder=True)
            link(c,path,source,idx if cmd=="relink" else -1)
        elif cmd=="edit":
            c["sources"][idx].update(platform=sys,deep=bool(d["deep"]))
        elif cmd=="remove":
            c["sources"].pop(idx)
        elif cmd in ("steam","esde","shortcuts"):
            c[cmd]=not c[cmd]
        elif cmd in ("steamHome","esHome","esRoms"):
            folder = self.pick("Choose library folder",folder=True)
            if cmd=="steamHome" and not (folder/"steamapps/libraryfolders.vdf").is_file():
                raise ValueError("Choose the Steam folder containing steamapps.")
            if cmd=="esHome":
                if not (folder/"settings/es_settings.xml").exists():
                    raise ValueError("Choose the ES-DE folder containing settings.")
                c.update(esOrigin="",esRoms="")
            if cmd=="esRoms" and not c["esOrigin"]:
                c["esOrigin"]=draft.wizard([])["esRoms"]
            c[cmd]=str(folder)
            c["steam" if cmd=="steamHome" else "esde"]=True
        elif cmd=="programs":
            self.choose_folders(c,d,True)
        elif cmd=="removePrograms":
            c["programFolders"].pop(idx)
        elif cmd=="launcher":
            for p in self.pick("Choose trusted programs or .desktop entries",multiple=True):
                if str(p) not in c["launchers"]:
                    c["launchers"].append(app_file(p,True))
        elif cmd=="pin":
            p = draft.apps[idx]["path"]
            if p in c["launchers"]:
                c["launchers"].remove(p)
            else:
                c["launchers"].append(p)
        elif cmd=="unpin":
            c["launchers"].pop(idx)
        elif cmd in ("select","clear","custom"):
            self.player(draft,c,sys,d,cmd)
            draft.cfg=c
            draft.recommend()
        if cmd in ("apps","programs","shortcuts","launcher","removePrograms","review","add","remove","edit","relink","mapRow","detect"):
            if self.pending and cmd in ("review","apps"):
                raise ValueError("Link or skip each imported folder.")
            fresh = Library(c,self.stop)
            if cmd=="review":
                fresh.scan()
            else:
                fresh.discover(None if cmd=="detect" else draft)
            if self.stop.is_set():
                raise Cancelled()
            self.draft=fresh
            if cmd=="mapRow":
                self.pending.pop(idx)
        elif cmd in ("steamHome","esHome","esRoms"):
            self.draft=Library(c,self.stop)
        else:
            draft.cfg=c
        return self.draft.wizard(self.pending)

    def player(self,lib,c,sys,d,cmd):
        if sys not in SYSTEMS:
            raise ValueError("Choose a platform.")
        if cmd in ("select","usePlayer"):
            p = next((o["player"] for o in lib.suggestions[sys] if o["key"]==d["key"]),None)
            if not available(p):
                raise ValueError("Program or core unavailable. Scan again.")
            c["players"][sys]=p
        elif cmd=="clear":
            c["players"].pop(sys,None)
        else:
            old=c["players"].get(sys)
            exe = old["exe"] if old and cmd=="player" and not d.get("browse") else app_file(self.pick("Choose a trusted Linux program"))
            shlex.split(d["args"])
            c["players"][sys]=dict(exe=exe,args=d["args"])

    def update(self,op,d):
        c = copy.deepcopy(self.lib.cfg)
        sys = d.get("system","")
        if op=="addFolder":
            self.choose_folders(c,d)
        elif op in ("add","addLauncher"):
            dest=c["launchers" if op=="addLauncher" else "manual"]
            for p in self.pick("Choose trusted programs" if op=="addLauncher" else "Choose games",multiple=True):
                if str(p) not in dest:
                    dest.append(app_file(p,True) if op=="addLauncher" else str(p))
        elif op=="unlink":
            c["sources"]=[s for s in c["sources"] if s["path"]!=d["path"]]
            for key in ("manual","launchers"):
                c[key]=[p for p in c[key] if p!=d["path"]]
        elif op=="source" and sys in ("steam","esde"):
            c[sys]=bool(d["v"])
        elif op=="classify" and d["game"] in self.lib.review and sys in SYSTEMS:
            c["labels"][d["game"]]=sys
        elif op in ("player","usePlayer"):
            self.player(self.lib,c,sys,d,op)
        lib=Library(c).scan()
        if op!="scan":
            write("sources",c)
        self.lib=lib
        return lib.state()

    def backup(self,restore):
        if not restore:
            dest=self.pick("Export players",save="Vibe players.zip")
            with zipfile.ZipFile(dest,"w",compression=zipfile.ZIP_DEFLATED) as z:
                z.write(DATA/"profiles.json","profiles.json")
                for f in ART.iterdir():
                    if f.is_file() and not f.is_symlink():
                        z.write(f,"Art/"+f.name)
            return True
        with zipfile.ZipFile(self.pick("Restore players")) as z:
            if z.getinfo("profiles.json").file_size>60000000 or sum(x.file_size for x in z.infolist())>512*1024**2:
                raise ValueError("Backup too large.")
            db=json.loads(z.read("profiles.json"))
            if not db.get("players") or not all(isinstance(p.get("id"),str) and isinstance(p.get("name"),str) for p in db["players"]):
                raise ValueError("Invalid profiles.")
            if not self.confirm("Replace all players with "+", ".join(p["name"] for p in db["players"])+"? Undo is available in Settings."):
                return None
            for item in z.infolist():
                p=Path(item.filename)
                if re.fullmatch(r"Art/[0-9a-f]{32}\.[a-z0-9]+",item.filename) and p.suffix in AUDIO+IMAGES and not (ART/p.name).exists():
                    (ART/p.name).write_bytes(z.read(item))
            previous=read("profiles")
            if previous:
                import time
                write("before-restore-"+str(time.time_ns()),previous)
            write("profiles",db)
            return db

    def assets(self,op,d):
        if op=="exportFolders":
            dest=self.pick("Export game folder map",save="Game folders.vibefolders")
            dest.write_text(json.dumps(dict(version=1,folders=self.lib.cfg["sources"]),indent=2))
            return True
        if op in ("backup","restore"):
            return self.backup(op=="restore")
        if op in ("art","music","shots"):
            files=self.pick("Choose audio" if op=="music" else "Choose artwork",multiple=op=="shots")
            out=[]
            for p in files if isinstance(files,list) else [files]:
                if p.suffix.lower() not in (AUDIO if op=="music" else IMAGES):
                    raise ValueError("Unsupported media format.")
                target=ART/(uuid4().hex+p.suffix.lower())
                shutil.copyfile(p,target)
                out.append(imported(target))
            return out
        if op=="searchArt":
            records=json.loads(download("https://store.steampowered.com/api/storesearch/?l=english&cc=US&term="+quote(d["title"])))
            return [dict(id=str(a["id"]),name=a["name"]) for a in records.get("items",[])[:8]]
        if op=="getArt" and str(d["game"]).isdigit():
            key=str(d["game"])
            info=json.loads(download("https://store.steampowered.com/api/appdetails?l=english&appids="+key))[key]["data"]
            url=info["header_image"]
            if not re.match(r"https://[\w.-]+\.(steamstatic|steamcontent)\.com/",url):
                raise ValueError("Artwork unavailable.")
            dest=ART/(uuid4().hex+".jpg")
            dest.write_bytes(download(url))
            return dict(art=imported(dest),desc=info.get("short_description",""))
        raise ValueError("Unsupported action.")

    def slot(self,owner,key):
        return RESUME/identity(owner)/identity(key)

    def save_link(self,d):
        k=identity((d["owner"],d["game"]))
        if d.get("clear"):
            self.links.pop(k,None)
        else:
            self.links[k]=str(self.pick("Link a game save or state"))
        write("saves",self.links)
        return True

    def metadata(self,owner,key,capture=True):
        game=self.lib.games[key]
        p=Path(game["path"])
        slot=self.slot(owner,key)
        linked=self.links.get(identity((owner,key)))
        info=dict(linked=bool(linked))
        player=self.lib.player_for(game) or {}
        app=Path(player.get("exe","")).name.lower()
        dirs=[p.parent,slot]
        if app.startswith("retroarch"):
            _,states,saves=retro_dirs(Path(player["exe"]))
            for root in states+saves:
                dirs.append(root)
                if root.is_dir():
                    dirs.extend(x for x in root.iterdir() if x.is_dir())
        private=slot/(p.stem+".state.auto")
        def usable(path):
            return path.is_file() and not path.is_symlink() and path.stat().st_size>0
        own=app.startswith("retroarch") and usable(private)
        if own:
            files=[private]
        elif linked:
            files=[Path(linked)] if Path(linked).is_file() else []
        else:
            files=[x for root in dirs if root.is_dir() for x in root.iterdir() if x.is_file()
                   and x.name.startswith(p.stem+".") and re.fullmatch(r"sav|save|srm|state(\.auto|\d*)|dsv|s\d\d|gci",x.name[len(p.stem)+1:],re.I)]
        files=[f for f in files if usable(f)]
        if files:
            newest=max(files,key=lambda f:f.stat().st_mtime)
            mode="retro" if app.startswith("retroarch") and re.search(r"\.state(\.auto|\d*)$",newest.name) else "dolphin" if app.startswith("dolphin") and re.search(r"\.s\d\d$",newest.name) else "game"
            stamp=slot/"core.id"
            info.update(shared=not own and mode!="game",incompatible=own and stamp.exists() and stamp.read_text()!=self.fingerprint(player))
            info.update(file=str(newest),save=int(newest.stat().st_mtime*1000),mode=mode)
            for pic in [Path(str(newest)+".png"),newest.with_suffix(".png"),Path(str(newest)+".jpg")]:
                if pic.is_file():
                    info["image"]=self.lib.asset(pic)
                    break
            if not info.get("image") and newest.stat().st_size<32*1024**2:
                raw=newest.read_bytes()
                if raw.startswith(b"PK") and zipfile.is_zipfile(newest):
                    with zipfile.ZipFile(newest) as archive:
                        thumb=next((x for x in archive.infolist() if x.filename.lower().endswith(".png") and x.file_size<5_000_000),None)
                        if thumb:
                            raw=archive.read(thumb)
                start=raw.find(b"\x89PNG\r\n\x1a\n")
                end=raw.find(b"IEND\xaeB\x60\x82",max(0,start))
                if 0 <= start < end and end-start<5_000_000:
                    slot.mkdir(parents=True,exist_ok=True)
                    pic=slot/"embedded.png"
                    pic.write_bytes(raw[start:end+8])
                    info["image"]=self.lib.asset(pic)
        pic=slot/"preview.jpg"
        if capture and not info.get("image") and pic.is_file():
            token=identity(str(pic)+str(pic.stat().st_mtime_ns))+".jpg"
            self.media[token]=pic
            info.update(image="/media/"+token,capture=True)
        return info

    @staticmethod
    def fingerprint(player):
        file=Path(player["exe"])
        args=shlex.split(player["args"])
        for flag in ("-L","--libretro"):
            if flag in args and args.index(flag)+1<len(args):
                file=file.parent/args[args.index(flag)+1]
        return identity((player["exe"],player["args"],file.stat().st_mtime_ns if file.is_file() else 0))

    def checkpoint_args(self,d):
        owner,key=d["owner"],d["game"]
        game=self.lib.games[key]
        player=self.lib.player_for(game)
        exe=Path(player["exe"]).name.lower()
        if d.get("hardcore"):
            return []
        save=self.metadata(owner,key) if d.get("resume") else {}
        if save.get("shared") and d.get("approved")!=save["save"] and (d.get("autoState",True) or exe.startswith("dolphin")):
            raise ValueError("Review this shared state first.")
        if exe.startswith("dolphin") and save.get("mode")=="dolphin":
            return ["--save_state="+save["file"]]
        if not exe.startswith("retroarch") or not d.get("autoState",True):
            return []
        slot=self.slot(owner,key)
        slot.mkdir(parents=True,exist_ok=True)
        dest=slot/(Path(game["path"]).stem+".state.auto")
        stamp=slot/"core.id"
        token=self.fingerprint(player)
        load=save.get("mode")=="retro"
        def copy_verified(src,target,approved=None):
            temp=target.with_name(uuid4().hex+".tmp")
            try:
                shutil.copyfile(src,temp)
                if not valid(temp):
                    raise ValueError("Unknown or damaged state. Use a recovery copy or disable Hub checkpoints.")
                if not temp.stat().st_size or (approved is not None and (int(src.stat().st_mtime*1000)!=approved or target.exists() and target.stat().st_size)):
                    raise ValueError("State changed. Refresh before importing.")
                temp.replace(target)
            finally:
                temp.unlink(missing_ok=True)
        if dest.is_symlink():
            raise ValueError("Invalid checkpoint path.")
        if dest.exists() and dest.stat().st_size:
            if stamp.exists() and stamp.read_text()!=token:
                raise ValueError("Core or version changed. Use the original core or disable checkpoints.")
            copy_verified(dest,Path(str(dest)+".previous"))
        elif load:
            copy_verified(Path(save["file"]),dest,save["save"])
        tmp=slot/"core.tmp"
        tmp.write_text(token)
        tmp.replace(stamp)
        override=slot/"vibe.cfg"
        override.write_text('stdin_cmd_enable = "true"\nstate_slot = "-1"\nsavestate_auto_index = "false"\ninput_save_state = "f2"\nconfig_save_on_exit = "false"\nsavestates_in_content_dir = "false"\nsavestate_directory = "'+str(slot)+'"\nsort_savestates_enable = "false"\nsort_savestates_by_content_enable = "false"\nsavestate_auto_save = "true"\nsavestate_auto_load = "'+str(load).lower()+'"\npause_nonactive = "true"\n')
        if d.get("privateSaves"):
            with override.open("a") as cfg:
                cfg.write('savefile_directory = "'+str(slot)+'"\nsort_savefiles_enable = "false"\nsort_savefiles_by_content_enable = "false"\nsavefiles_in_content_dir = "false"\n')
        return ["--appendconfig",str(override)]

