"""Local library and portable folder maps. No GUI or shell dependencies."""
import copy
import hashlib
import json
import os
from pathlib import Path, PureWindowsPath
import re
import shlex
import shutil
import sysconfig
import threading
import xml.etree.ElementTree as ET
import zipfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
UI = ROOT / "ui"
VERSION = (ROOT / "VERSION").read_text().strip()
DATA = Path(os.environ.get("XDG_DATA_HOME") or Path.home()/".local/share") / "vibe-pc"
CONFIG = Path(os.environ.get("XDG_CONFIG_HOME") or Path.home()/".config")
CAT = json.loads((UI/"emulators.json").read_bytes())
APPS = json.loads((HERE/"programs.json").read_bytes())
PROGRAM_RULES = {f.lower(): rule for rule in APPS for f in rule["files"]}


def program_rule(p):
    name=p.name.lower()
    if name in PROGRAM_RULES:
        return PROGRAM_RULES[name]
    if name.endswith(".appimage"):
        for rule in APPS:
            if any(re.match(re.escape(n.lower())+r"([._-]|$)",name) for n in [rule["name"],*rule["files"]]):
                return rule
    return None


FORMATS = CAT["formats"]
SYSTEMS = sorted(set(CAT["aliases"].values()) | {"PC", "Other"})
ALIASES = {**CAT["aliases"], **{s.lower(): s for s in SYSTEMS}}
IMAGES = (".png", ".jpg", ".jpeg", ".webp", ".bmp", ".gif")
AUDIO = (".mp3", ".wav", ".ogg", ".m4a")
DEFAULTS = dict(sources=[], launchers=[], manual=[], players={}, labels={}, programFolders=[],
                shortcuts=False, esde=False, steam=False, esHome="", esRoms="", esOrigin="",
                steamHome="", setupVersion=0, overrides={}, thumbnails="", ludusavi="")


def read(name, default=None):
    for suffix in ("", ".bak"):
        try:
            return json.loads((DATA/(name+".json"+suffix)).read_bytes())
        except (OSError, ValueError):
            pass
    return copy.deepcopy(default)


def write(name, obj):
    DATA.mkdir(mode=0o700, parents=True, exist_ok=True)
    file = DATA/(name+".json")
    tmp = file.with_suffix(".tmp")
    tmp.write_text(json.dumps(obj, ensure_ascii=True), encoding="utf-8")
    if file.is_file():
        shutil.copyfile(file, str(file)+".bak")
    tmp.replace(file)


def identity(value):
    return hashlib.sha256(str(value).encode("utf-8")).hexdigest()[:20].upper()


def game_id(path, roots):
    for row in sorted(roots, key=lambda s: -len(s["path"])):
        if path.is_relative_to(row["path"]):
            origin = row.get("origin")
            if origin:
                rel = path.relative_to(row["path"])
                if re.match(r"^[a-zA-Z]:[\\/]", origin):
                    return identity(str(PureWindowsPath(origin, *rel.parts)).upper())
                return identity(Path(origin)/rel)
            break
    return identity(path)


def folder_map(file):
    if file.stat().st_size > 1048576:
        raise ValueError("Folder map exceeds 1 MB.")
    data = json.loads(file.read_bytes())
    rows = data.get("folders", [])
    if data.get("version") != 1 or not isinstance(rows, list) or not 1 <= len(rows) <= 512:
        raise ValueError("Select a VibeHub folder map.")
    result = []
    for row in rows:
        path = row["path"]
        origin = row.get("origin") or path
        for p in (path, origin):
            if not isinstance(p, str) or "\0" in p or len(p) > 4096 or not (
                    p.startswith("/") or re.match(r"^[a-zA-Z]:[\\/]", p)):
                raise ValueError("Invalid folder in map.")
        system = row.get("platform", "")
        if system and system not in SYSTEMS:
            raise ValueError("Unknown platform in map.")
        result.append(dict(path=path, origin=origin, platform=system, deep=row.get("deep") is not False))
    return result


def link(cfg, path, source, index=-1):
    path = str(Path(path).resolve(strict=True))
    if not Path(path).is_dir():
        raise ValueError("Choose a folder.")
    old = source.get("origin") or source.get("path") or path
    for i, other in enumerate(cfg["sources"]):
        if i != index and (other["path"] == path or (other.get("origin") or other["path"]) == old):
            raise ValueError("Already linked. Use Relink to change the location.")
    sys = source.get("platform", source.get("system", ""))
    if sys and sys not in SYSTEMS:
        raise ValueError("Unknown platform.")
    row = dict(path=path, platform=sys, deep=bool(source.get("deep", True)), origin=old if old != path else "")
    if index < 0:
        cfg["sources"].append(row)
    else:
        cfg["sources"][index] = row


def runnable(p):
    return bool(p) and Path(p).is_absolute() and Path(p).is_file() and os.access(p, os.X_OK)


def available(player):
    if not player or not runnable(player["exe"]):
        return False
    args = shlex.split(player["args"])
    for flag in ("-L","--libretro"):
        if flag in args:
            i=args.index(flag)+1
            return i<len(args) and (Path(player["exe"]).parent/args[i]).is_file()
    return True


def arguments(player, path):
    args = shlex.split(player["args"])
    if args == ["{none}"]:
        return [player["exe"]]
    if not any("{rom}" in a or "{folder}" in a for a in args):
        args.append("{rom}")
    return [player["exe"]] + [re.sub(r"\{(rom|folder)\}", lambda m: str(path if m[1] == "rom" else path.parent), a) for a in args]


def locations(c):
    home = Path.home()
    es = Path(c["esHome"]) if c["esHome"] else home/"ES-DE"
    steam = Path(c["steamHome"]) if c["steamHome"] else next((p for p in (
        home/".steam/steam", DATA.parent/"Steam", home/".var/app/com.valvesoftware.Steam/data/Steam")
        if (p/"steamapps").is_dir()), DATA.parent/"Steam")
    return es, steam


def es_settings(es):
    settings = es/"settings/es_settings.xml"
    try:
        if settings.stat().st_size > 4194304:
            return {}
        content = re.sub(r"<\?xml[^>]*\?>", "", settings.read_text(encoding="utf-8-sig"))
        return {e.get("name"): e.get("value", "") for e in ET.fromstring("<root>"+content+"</root>").iter()}
    except (OSError, ET.ParseError):
        return {}


def entries(folder, deep, cancel):
    for base, dirs, files in os.walk(folder):
        dirs[:] = sorted(d for d in dirs if not d.startswith(".") and d not in {
            "node_modules", "lost+found", "proc", "sys", "dev", "run", "System Volume Information", "$RECYCLE.BIN"})
        for name in sorted(files):
            if cancel.is_set():
                raise InterruptedError("Scan cancelled.")
            f = Path(base, name)
            if not name.startswith(".") and f.is_file():
                yield f
        if not deep:
            break


def classify(path, preset):
    name = path.name.lower()
    ext = path.suffix.lower()[1:]
    if ext not in FORMATS and name != "microsoftgame.config":
        return None
    if ext == "bin" and name != "eboot.bin" and (
            path.with_suffix(".cue").exists() or path.with_suffix(".gdi").exists()
            or re.match(r"^(bios|firmware|scph|dc_boot|dc_flash)", name)):
        return None
    if preset:
        return preset
    if ext == "md" and path.stat().st_size < 32768:
        return None
    for part in reversed(path.parts[:-1]):
        k = part.lower().strip()
        simple = re.sub(r"^(sony|nintendo|sega|microsoft)[ _-]+|[ _-]*(games|roms|isos)$", "", k).strip()
        if k in ALIASES or simple in ALIASES:
            return ALIASES.get(k) or ALIASES[simple]
    if name == "eboot.bin" or ext == "pkg":
        if re.search(r"PPSA\d{5}", str(path), re.I) or (path.parent/"sce_sys/param.json").exists():
            return "PlayStation 5"
        if re.search(r"CUSA\d{5}", str(path), re.I) or (path.parent/"sce_sys/param.sfo").exists():
            return "PlayStation 4"
        return "PlayStation 3" if "PS3_GAME" in path.parts else ""
    if name == "microsoftgame.config" or ext == "xvc":
        hint = name
        if ext == "config" and path.stat().st_size <= 1048576:
            hint = path.read_text(errors="replace").lower()
        return "Xbox Series X|S" if re.search("scarlett|xbox series|xsx|xss", hint) else "Xbox One" if "durango" in hint else ""
    if ext == "zip":
        try:
            with zipfile.ZipFile(path) as z:
                hits = {FORMATS[x] for x in (Path(n).suffix.lower()[1:] for n in z.namelist())
                        if x in FORMATS and x not in ("md","zip","iso","bin","chd","cue","img","7z","int")}
                return hits.pop() if len(hits) == 1 else ""
        except zipfile.BadZipFile:
            return ""
    if ext in ("bin","iso","img","ciso"):
        if ext == "bin" and path.stat().st_size < 1048576:
            return None
        with path.open("rb") as f:
            h = f.read(65536)
        if h[28:32] == bytes.fromhex("c2339f3d"):
            return "GameCube"
        if h[24:28] == bytes.fromhex("5d1c9ea3"):
            return "Wii"
        for signature, sys in [(b"PSP_GAME","PSP"),(b"SEGA SEGASATURN","Saturn"),(b"SEGA SEGAKATANA","Dreamcast"),(b"BOOT2","PlayStation 2")]:
            if signature in h:
                return sys
        return ""
    if ext in ("md","int","tap","gen","chd","cue","7z","7zip","rar","m3u","toc"):
        return ""
    return FORMATS.get(ext)


def core_note(so,exe):
    # Core metadata is optional and may be supplied by the distribution.
    settings={}
    for root in (CONFIG/"retroarch",Path(exe).parent):
        try:
            for line in (root/"retroarch.cfg").read_text(errors="replace").splitlines():
                if "=" in line:
                    k,v=line.split("=",1)
                    settings[k.strip()]=v.strip().strip('"')
        except OSError:
            pass
    def location(key,default):
        value=settings.get(key)
        if not value or value=="default":
            return default
        return Path(exe).parent/Path(value.removeprefix(":/")).expanduser()
    info=location("libretro_info_path",CONFIG/"retroarch/info")
    system=location("system_directory",CONFIG/"retroarch/system")
    for root in (info,so.parent,Path(exe).parent/"info",Path("/usr/share/libretro/info")):
        try:
            data=(root/(so.stem+".info")).read_text(errors="replace")
            fields=dict(re.findall(r'(?m)^\s*(\w+)\s*=\s*"([^"]*)"',data))
            formats=fields.get("supported_extensions","")
            notes=["Supported formats · "+formats.upper()] if formats else []
            for key,value in fields.items():
                if not re.fullmatch(r"firmware\d+_path",key) or not value:
                    continue
                if fields.get(key[:-4]+"opt","false").lower()=="true":
                    continue
                rel=Path(value)
                if not rel.is_absolute() and ".." not in rel.parts and not (system/rel).is_file():
                    notes.append("Check required firmware · "+value)
            return "".join("\n"+n for n in notes)
        except OSError:
            continue
    return ""


def retro_dirs(exe):
    cfg = CONFIG/"retroarch"
    settings = {}
    for root in (cfg, exe.parent):
        try:
            for line in (root/"retroarch.cfg").read_text().splitlines():
                if "=" in line:
                    k, v = line.split("=", 1)
                    settings[k.strip()] = v.strip().strip('"')
        except (OSError, UnicodeError):
            pass
    multi = sysconfig.get_config_var("MULTIARCH") or ""
    def roots(key, defaults):
        value = settings.get(key)
        if value and value != "default":
            p = Path(value.removeprefix(":/")).expanduser()
            return [p if p.is_absolute() else exe.parent/p]
        return defaults
    return (roots("libretro_directory", [exe.parent/"cores",cfg/"cores",Path("/usr/lib",multi,"libretro"),Path("/usr/lib/libretro"),Path("/usr/lib64/libretro")]),
            roots("savestate_directory",[cfg/"states"]), roots("savefile_directory",[cfg/"saves"]))


class Library:
    def __init__(self, cfg, cancel=None):
        self.cfg = cfg
        self.stop = cancel or threading.Event()
        self.games, self.review, self.counts, self.suggestions = {}, {}, {}, {}
        self.apps, self.warnings, self.media = [], [], {}
        self.program_index = {}
        self.roots = list(cfg["sources"])
        self.es, self.steam = locations(cfg)
        self.esPath = ""

    def asset(self, path):
        if path.is_file() and path.suffix.lower() in IMAGES + AUDIO:
            key = identity(path)+path.suffix.lower()
            self.media[key] = path
            return "/media/"+key
        return ""

    def art(self, path):
        return next((self.asset(path.with_suffix(s)) for s in IMAGES if path.with_suffix(s).is_file()), "")

    def add(self, p, system, kind="rom", name="", art="", summary="", steam=""):
        key = "steam"+steam if steam else game_id(p, self.roots) if kind == "rom" else identity(p)
        if key in self.games:
            if str(p)!=self.games[key]["path"]:
                self.warnings.append("Conflicting game identity · "+str(p))
            return True
        if kind == "rom":
            system = classify(p, self.cfg["labels"].get(key,system))
            if system is None:
                return False
            if not system:
                self.review[key] = str(p)
                return False
            if p.name.lower() in ("eboot.bin","microsoftgame.config"):
                name = p.parent.name
        self.review.pop(key, None)
        self.games[key] = dict(id=key,name=name or p.stem.replace("_"," "),platform=system,path=str(p),
                               kind=kind,online=p.exists(),art=art or self.art(p),logo="",summary=summary,steam=steam,shots=[])
        return True

    def scan(self):
        c = self.cfg
        for enabled, fn in [(c["esde"],self.es_games),(c["steam"],self.steam_games)]:
            if enabled:
                try:
                    fn()
                except (OSError, ET.ParseError, ValueError) as e:
                    if self.stop.is_set():
                        raise
                    self.warnings.append(str(e))
        for row in c["sources"]:
            path = row["path"]
            if not Path(path).is_dir():
                self.warnings.append("Offline · "+path)
                continue
            count = 0
            for p in self.index_folder(path, row["deep"]):
                try:
                    count += self.add(p,row["platform"])
                except OSError as e:
                    self.warnings.append(str(e))
            self.counts[path] = count
        for file in c["launchers"]:
            self.add(Path(file),"Launchers","app")
        for file in c["manual"]:
            p = Path(file)
            if p.suffix == ".desktop" or runnable(p) and p.suffix.lower()[1:] not in FORMATS:
                self.add(p,"PC","pc")
            else:
                self.add(p,"")
        self.catalog()
        self.discover()
        self.recommend()
        return self

    def player_for(self,game):
        return self.cfg.get("overrides",{}).get(game["id"]) or self.cfg["players"].get(game["platform"])

    def catalog(self):
        # Keep disconnected sources, never reintroduce explicitly removed folders.
        old=read("catalog",{})
        offline={Path(s["path"]) for s in self.cfg["sources"] if not Path(s["path"]).is_dir()}
        for key,g in old.items():
            if key not in self.games and g.get("kind")=="rom" and any(Path(g["path"]).is_relative_to(f) for f in offline):
                self.games[key]=dict(g,online=False,art="",shots=[])
        import time
        now=int(time.time()*1000)
        thumb=self.cfg.get("thumbnails")
        roots=[Path(thumb)] if thumb else [CONFIG/"retroarch/thumbnails"]
        art={}
        for root in roots:
            if not root.is_dir():
                continue
            for group in [root,*root.iterdir()]:
                if group.is_symlink() or not group.is_dir():
                    continue
                for category in ("Named_Boxarts","Named_Titles","Named_Snaps"):
                    path=group/category
                    if path.is_dir():
                        for file in path.iterdir():
                            if file.suffix.lower() in IMAGES and file.is_file() and not file.is_symlink():
                                art.setdefault(file.stem.casefold(),[]).append((group.name,category,file))
        for key,g in self.games.items():
            g["added"]=old.get(key,{}).get("added",now)
            if g["kind"]!="rom" or g["art"] or not g["online"]:
                continue
            for name in [Path(g["path"]).stem,g["name"]]:
                options=art.get(re.sub(r'[&*/:' + chr(34) + r'<>?\\|]',"_",name.casefold()),[])
                if not options:
                    continue
                matches=[x for x in options if g["platform"].casefold() in x[0].casefold()]
                if not matches and len({x[0] for x in options})>1:
                    continue
                g["art"]=self.asset((matches or options)[0][2])
                break

    def es_games(self):
        settings = es_settings(self.es)
        root = self.cfg["esRoms"] or settings.get("ROMDirectory","")
        if not root:
            self.warnings.append("Choose your ES-DE data and games folders.")
            return
        base = Path(root).expanduser()
        self.esPath = str(base)
        if self.cfg["esOrigin"]:
            self.roots.append(dict(path=str(base),origin=self.cfg["esOrigin"]))
        media = Path(settings.get("MediaDirectory") or self.es/"downloaded_media").expanduser()
        if not base.is_dir():
            self.warnings.append("ES-DE offline · "+str(base))
        for listing in (self.es/"gamelists").glob("*/gamelist.xml"):
            sys = listing.parent.name
            if sys.lower() not in ALIASES:
                continue
            folder = base/sys
            for item in ET.parse(listing).iter("game"):
                if self.stop.is_set():
                    raise InterruptedError()
                rel = Path(item.findtext("path") or "")
                if rel.is_absolute() or ".." in rel.parts or not rel.name:
                    continue
                art = next((a for d in ("covers","miximages","screenshots","fanart")
                            if (a:=self.art(media/sys/d/rel.name))), "")
                self.add(folder/rel, ALIASES[sys.lower()], name=item.findtext("name"),art=art,summary=item.findtext("desc") or "")
        if base.is_dir():
            for p in entries(base,True,self.stop):
                self.add(p,"")

    def steam_games(self):
        root = self.steam/"steamapps"
        folders = (root/"libraryfolders.vdf").read_text(errors="replace")
        for folder in {self.steam, *(Path(p) for p in re.findall(r'"path"\s*"([^"]+)"',folders) if p.startswith("/"))}:
            for f in (folder/"steamapps").glob("appmanifest_*.acf"):
                fields = dict(re.findall(r'"(\w+)"\s*"([^"]+)"',f.read_text(errors="replace")))
                app = fields.get("appid","")
                if not app.isdigit() or app=="228980" or "installdir" not in fields:
                    continue
                cache = self.steam/"appcache/librarycache"
                art = self.art(cache/(app+"_library_600x900.jpg")) or self.art(cache/app/"library_600x900.jpg")
                self.add(f.parent/"common"/fields["installdir"],"Steam","steam",fields.get("name"),art,steam=app)

    def index_folder(self,folder,deep):
        # Share the game walk. Only recognized candidate names need to be kept.
        candidates = []
        for p in entries(folder,deep,self.stop):
            if program_rule(p):
                candidates.append(p)
            yield p
        self.program_index[folder,deep] = candidates

    def discover(self,previous=None):
        c = self.cfg
        found = {}
        def check(p,include_apps=True):
            rule=program_rule(p)
            if not rule or not runnable(p):
                return
            emulator=bool(rule["systems"]) or rule["name"]=="RetroArch"
            if include_apps or emulator:
                found[str(p)] = dict(path=str(p),title=rule["name"],emulator=emulator)
        for p in c["launchers"]+[p["exe"] for p in c["players"].values()]:
            check(Path(p))
        if c["shortcuts"]:
            for rule in APPS:
                for name in rule["files"]:
                    if path:=shutil.which(name):
                        check(Path(path))
            filenames={s for a in APPS for s in a["files"]}
            for folder in os.get_exec_path():
                if Path(folder).is_absolute() and Path(folder).is_dir():
                    for p in entries(folder, False, self.stop):
                        if p.name.lower() in filenames:
                            check(p)
        def inspect(folder,deep,include_apps):
            if self.stop.is_set():
                raise InterruptedError("Scan cancelled.")
            if not Path(folder).is_dir():
                warning=("Emulator folder offline · " if include_apps else "Offline · ")+folder
                if warning not in self.warnings:
                    self.warnings.append(warning)
                return
            key=(folder,deep)
            if key not in self.program_index:
                if previous and key in previous.program_index:
                    self.program_index[key]=previous.program_index[key]
                else:
                    for _ in self.index_folder(folder,deep):
                        pass
            for p in self.program_index[key]:
                check(p,include_apps)
        for row in c["sources"]:
            inspect(row["path"],row["deep"],False)
        for folder in c["programFolders"]:
            inspect(folder,True,True)
        self.apps = sorted(found.values(),key=lambda a:(a["title"],a["path"]))

    def recommend(self):
        ras = [(a["path"],retro_dirs(Path(a["path"]))[0]) for a in self.apps if a["title"]=="RetroArch"]
        for sys in SYSTEMS:
            selected = self.cfg["players"].get(sys)
            options = []
            def add(title,note,player=None):
                ok = available(player)
                options.append(dict(key=identity((title,note)),title=title,note=note,installed=ok,
                                    player=player if ok else None,current=bool(player and player==selected)))
            for rule in APPS:
                if sys not in rule["systems"]:
                    continue
                found = [a["path"] for a in self.apps if rule["name"]==a["title"]]
                for exe in found:
                    add(rule["name"],exe,dict(exe=exe,args=rule["args"]))
                if not found:
                    add(rule["name"],"Not detected · Check your PATH or add its folder.")
            for core in CAT["cores"].get(sys,[]):
                title = "RetroArch · "+core.replace("_"," ")
                if not ras:
                    add(title,"RetroArch not detected. Add the program folder or enable PATH lookup.")
                for exe, dirs in ras:
                    so = next((d/(core+"_libretro.so") for d in dirs if (d/(core+"_libretro.so")).is_file()),None)
                    if so:
                        add(title,str(so)+"\n"+exe+core_note(so,exe),dict(exe=exe,args="-L "+shlex.quote(str(so))+' "{rom}"'))
                    else:
                        add(title,"Missing core · Check RetroArch or your distribution’s libretro packages.\n"+exe)
            if selected and not any(x["current"] for x in options):
                add(Path(selected["exe"]).name,selected["exe"],selected)
            if not options:
                add("Custom launcher","Library entry only. Choose a compatible Linux launcher.")
            self.suggestions[sys] = sorted(options,key=lambda o:(not o["installed"],not o["current"]))

    def state(self):
        write("catalog",self.games)
        checks={k:available(v) for k,v in {**self.cfg["players"],**self.cfg.get("overrides",{})}.items()}
        return dict(cfg=self.cfg,games=list(self.games.values()),apps=self.apps,checks=checks,suggestions=self.suggestions,
                    systems=SYSTEMS,review=self.review,counts=self.counts,warnings=self.warnings,esPath=self.esPath)

    def wizard(self,pending):
        groups = {}
        for game in self.games.values():
            if game["kind"]=="app":
                continue
            sys = game["platform"]
            row = groups.setdefault(sys,dict(system=sys,online=0,count=0,rom=False,choices=self.suggestions.get(sys,[])))
            row["count"] += 1
            row["online"] += int(game["online"])
            row["rom"] |= game["kind"]=="rom"
        return dict(cfg=self.cfg,pending=pending,apps=self.apps,previous=False,steam=str(self.steam),es=str(self.es),
                    esRoms=self.cfg["esRoms"] or (es_settings(self.es).get("ROMDirectory","") if self.cfg["esde"] else ""),
                    hasSteam=(self.steam/"steamapps/libraryfolders.vdf").is_file(),
                    hasEs=(self.es/"settings/es_settings.xml").is_file(),matches=list(groups.values()),
                    warnings=self.warnings,review=len(self.review),counts=self.counts)

