"""Local library and portable folder maps. No GUI or shell dependencies."""

import copy
import emulator_install as emus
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
from console_scan import console_folder, inspect_console, modern, SERIES, PS5, PS4

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
UI = ROOT / "ui"
VERSION = (ROOT / "VERSION").read_text().strip()
DATA = Path(os.environ.get("XDG_DATA_HOME") or Path.home() / ".local/share") / "vibe-pc"
EMULATORS = DATA / "Emulators"
CONFIG = Path(os.environ.get("XDG_CONFIG_HOME") or Path.home() / ".config")
CAT = json.loads((UI / "emulators.json").read_bytes())
APPS = json.loads((HERE / "programs.json").read_bytes())
PROGRAM_RULES = {f.lower(): rule for rule in APPS for f in rule["files"]}


def program_rule(p):
    name = p.name.lower()
    if name in PROGRAM_RULES:
        return PROGRAM_RULES[name]
    if name.endswith(".appimage"):
        for rule in APPS:
            if any(
                re.match(re.escape(n.lower()) + r"([._-]|$)", name)
                for n in [rule["name"], *rule["files"]]
            ):
                return rule
    return None


FORMATS = CAT["formats"]
SYSTEMS = sorted(set(CAT["aliases"].values()) | {"PC", "Other"})
ALIASES = {**CAT["aliases"], **{s.lower(): s for s in SYSTEMS}}
IMAGES = (".png", ".jpg", ".jpeg", ".webp", ".bmp", ".gif")
AUDIO = (".mp3", ".wav", ".ogg", ".m4a")
DEFAULTS = dict(
    sources=[],
    launchers=[],
    manual=[],
    players={},
    labels={},
    programFolders=[],
    shortcuts=False,
    esde=False,
    steam=False,
    esHome="",
    esRoms="",
    esOrigin="",
    steamHome="",
    setupVersion=0,
    overrides={},
    thumbnails="",
    ludusavi="",
)


def read(name, default=None):
    for suffix in ("", ".bak"):
        try:
            return json.loads((DATA / (name + ".json" + suffix)).read_bytes())
        except (OSError, ValueError):
            pass
    return copy.deepcopy(default)


def write(name, obj):
    DATA.mkdir(mode=0o700, parents=True, exist_ok=True)
    file = DATA / (name + ".json")
    tmp = file.with_suffix(".tmp")
    tmp.write_text(json.dumps(obj, ensure_ascii=True), encoding="utf-8")
    if file.is_file():
        shutil.copyfile(file, str(file) + ".bak")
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
                return identity(Path(origin) / rel)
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
            if (
                not isinstance(p, str)
                or "\0" in p
                or len(p) > 4096
                or not (p.startswith("/") or re.match(r"^[a-zA-Z]:[\\/]", p))
            ):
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
    row = dict(
        path=path, platform=sys, deep=bool(source.get("deep", True)), origin=old if old != path else ""
    )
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
    for flag in ("-L", "--libretro"):
        if flag in args:
            i = args.index(flag) + 1
            return i < len(args) and (Path(player["exe"]).parent / args[i]).is_file()
    return True


def arguments(player, path):
    args = shlex.split(player["args"])
    if args == ["{none}"]:
        return [player["exe"]]
    if not any("{rom}" in a or "{folder}" in a for a in args):
        args.append("{rom}")
    return [player["exe"]] + [
        re.sub(r"\{(rom|folder)\}", lambda m: str(path if m[1] == "rom" else path.parent), a)
        for a in args
    ]


def locations(c):
    home = Path.home()
    es = Path(c["esHome"]) if c["esHome"] else home / "ES-DE"
    steam = (
        Path(c["steamHome"])
        if c["steamHome"]
        else next(
            (
                p
                for p in (
                    home / ".steam/steam",
                    DATA.parent / "Steam",
                    home / ".var/app/com.valvesoftware.Steam/data/Steam",
                )
                if (p / "steamapps").is_dir()
            ),
            DATA.parent / "Steam",
        )
    )
    return es, steam


def es_settings(es):
    settings = es / "settings/es_settings.xml"
    try:
        if settings.stat().st_size > 4194304:
            return {}
        content = re.sub(r"<\?xml[^>]*\?>", "", settings.read_text(encoding="utf-8-sig"))
        return {
            e.get("name"): e.get("value", "")
            for e in ET.fromstring("<root>" + content + "</root>").iter()
        }
    except (OSError, ET.ParseError):
        return {}


def entries(folder, deep, cancel):
    for base, dirs, files in os.walk(folder):
        if Path(base) != Path(folder) and ".vibehubignore" in files:
            dirs.clear()
            continue
        dirs[:] = sorted(
            d
            for d in dirs
            if not d.startswith(".")
            and d
            not in {
                "node_modules",
                "lost+found",
                "proc",
                "sys",
                "dev",
                "run",
                "System Volume Information",
                "$RECYCLE.BIN",
            }
        )
        for name in sorted(files):
            if cancel.is_set():
                raise InterruptedError("Scan cancelled.")
            f = Path(base, name)
            if not name.startswith(".") and not f.is_symlink() and f.is_file():
                yield f
        if not deep:
            break


def folder_system(path):
    for part in reversed(path.parts[:-1]):
        k = part.lower().strip()
        if k == "other":
            continue
        console = console_folder(k)
        if console:
            return console
        simple = re.sub(r"^(sony|nintendo|sega|microsoft)[ _-]+|[ _-]*(games|roms|isos)$", "", k).strip()
        if k in ALIASES or simple in ALIASES:
            return ALIASES.get(k) or ALIASES[simple]


def dolphin_data(path, platform, offline=False):
    # GC and Wii are also names of Dolphin system directories.
    if path.suffix.lower() != ".bin" or platform not in ("Wii", "GameCube"):
        return False
    if offline or not path.is_file():
        return path.name.lower() in {
            "fst.bin",
            "misc.bin",
            "nwc24dl.bin",
            "nwc24fl.bin",
            "nwc24fls.bin",
            "dsp_coef.bin",
            "dsp_rom.bin",
            "font_japanese.bin",
            "font_western.bin",
        }
    try:
        with path.open("rb") as f:
            header = f.read(32)
            return os.fstat(f.fileno()).st_size < 65536 or (
                header[28:32] != bytes.fromhex("c2339f3d") and header[24:28] != bytes.fromhex("5d1c9ea3")
            )
    except OSError:
        return True


def classify(path, preset):
    if modern(path):
        return inspect_console(path, folder_system(path), preset, "")[0]
    name = path.name.lower()
    ext = path.suffix.lower()[1:]
    if ext not in FORMATS and name != "microsoftgame.config":
        return None
    if (
        ext == "bin"
        and name != "eboot.bin"
        and (
            path.with_suffix(".cue").exists()
            or path.with_suffix(".gdi").exists()
            or re.match(r"^(bios|firmware|scph|dc_boot|dc_flash)", name)
        )
    ):
        return None
    if ext == "md" and path.stat().st_size < 32768:
        return None
    platform = preset or folder_system(path)
    if dolphin_data(path, platform):
        return None
    if ext == "bin" and platform in (SERIES, PS4, PS5, "Xbox One"):
        return None
    if not preset and platform in (SERIES, PS5) and ext not in ("iso", "zip", "7z", "7zip", "rar"):
        platform = None
    if platform:
        return platform
    if ext == "zip":
        try:
            with zipfile.ZipFile(path) as z:
                hits = {
                    FORMATS[x]
                    for x in (Path(n).suffix.lower()[1:] for n in z.namelist())
                    if x in FORMATS
                    and x not in ("md", "zip", "iso", "bin", "chd", "cue", "img", "7z", "int")
                }
                return hits.pop() if len(hits) == 1 else ""
        except zipfile.BadZipFile:
            return ""
    if ext in ("bin", "iso", "img", "ciso"):
        if ext == "bin" and path.stat().st_size < 1048576:
            return None
        with path.open("rb") as f:
            h = f.read(65536)
        if h[28:32] == bytes.fromhex("c2339f3d"):
            return "GameCube"
        if h[24:28] == bytes.fromhex("5d1c9ea3"):
            return "Wii"
        for signature, sys in [
            (b"PSP_GAME", "PSP"),
            (b"SEGA SEGASATURN", "Saturn"),
            (b"SEGA SEGAKATANA", "Dreamcast"),
            (b"BOOT2", "PlayStation 2"),
        ]:
            if signature in h:
                return sys
        return ""
    if ext in ("md", "int", "tap", "gen", "chd", "cue", "7z", "7zip", "rar", "m3u", "toc"):
        return ""
    return FORMATS.get(ext)


def retro_config(exe):
    portable = Path(str(exe) + ".home") / ".config/retroarch"
    return portable if portable.is_dir() else CONFIG / "retroarch"


def retro_settings(exe):
    settings = {}
    for root in (retro_config(exe), Path(exe).parent):
        try:
            file = root / "retroarch.cfg"
            if not file.is_file() or file.stat().st_size > 4 * 1024 * 1024:
                continue
            for line in file.read_text(errors="replace").splitlines():
                if "=" in line:
                    k, v = line.split("=", 1)
                    settings[k.strip()] = v.strip().strip('"')
        except OSError:
            pass
    return settings


def core_note(so, exe):
    # Core metadata is optional and may be supplied by the distribution.
    settings = retro_settings(exe)

    def location(key, default):
        value = settings.get(key)
        if not value or value == "default":
            return default
        return Path(exe).parent / Path(value.removeprefix(":/")).expanduser()

    info = location("libretro_info_path", retro_config(exe) / "info")
    system = location("system_directory", retro_config(exe) / "system")
    for root in (info, so.parent, Path(exe).parent / "info", Path("/usr/share/libretro/info")):
        try:
            data = (root / (so.stem + ".info")).read_text(errors="replace")
            fields = dict(re.findall(r'(?m)^\s*(\w+)\s*=\s*"([^"]*)"', data))
            formats = fields.get("supported_extensions", "")
            notes = ["Supported formats · " + formats.upper()] if formats else []
            for key, value in fields.items():
                if not re.fullmatch(r"firmware\d+_path", key) or not value:
                    continue
                if fields.get(key[:-4] + "opt", "false").lower() == "true":
                    continue
                rel = Path(value)
                if not rel.is_absolute() and ".." not in rel.parts and not (system / rel).is_file():
                    notes.append("Check required firmware · " + value)
            return "".join("\n" + n for n in notes)
        except OSError:
            continue
    return ""


def retro_dirs(exe):
    cfg = retro_config(exe)
    settings = retro_settings(exe)
    multi = sysconfig.get_config_var("MULTIARCH") or ""

    def roots(key, defaults):
        value = settings.get(key)
        if value and value != "default":
            p = Path(value.removeprefix(":/")).expanduser()
            return [p if p.is_absolute() else exe.parent / p]
        return defaults

    return (
        roots(
            "libretro_directory",
            [
                exe.parent / "cores",
                cfg / "cores",
                Path("/usr/lib", multi, "libretro"),
                Path("/usr/lib/libretro"),
                Path("/usr/lib64/libretro"),
            ],
        ),
        roots("savestate_directory", [cfg / "states"]),
        roots("savefile_directory", [cfg / "saves"]),
    )


def scale_arguments(player):
    name = (program_rule(Path(player["exe"])) or {}).get("name")
    args = shlex.split(player["args"])
    extra = []

    def option(name, value):
        if not any(name + "=" in a for a in args):
            extra.extend(["-C", name + "=" + value])

    if name == "Dolphin":
        option("Graphics.Settings.InternalResolution", "0")
        option("Dolphin.Display.Fullscreen", "True")
        option("Dolphin.Display.FullscreenDisplayRes", "Auto")
    elif name == "mGBA":
        if not any(
            a in ("-f", "--fullscreen") or re.fullmatch("-[1-8]", a) or "fullscreen=" in a for a in args
        ):
            extra.append("-f")
        option("lockAspectRatio", "1")
        option("lockIntegerScaling", "0")
    return extra


def scale_mupen(settings, config, slot, display, home):
    width, height = display
    if width < 960 or height < 720 or settings.get("core_options_path"):
        return ""
    # Generate launch options in the player's slot. Game/folder overrides still win.
    source = config / "Mupen64Plus-Next" / "Mupen64Plus-Next.opt"
    if settings.get("global_core_options") == "true" or not source.is_file():
        source = home / "retroarch-core-options.cfg"
    opts = {}
    if source.is_file():
        if source.stat().st_size > 4 * 1024 * 1024:
            return ""
        for line in source.read_text().splitlines():
            key, sep, value = line.partition("=")
            if sep and key.strip().startswith("mupen64plus-"):
                opts[key.strip()] = value.strip().strip('"')
    if (
        opts.get("mupen64plus-rdp-plugin", "gliden64") != "gliden64"
        or opts.get("mupen64plus-EnableNativeResFactor", "0") != "0"
    ):
        return ""

    def resolution(heights, w, h):
        y = max(v for v in heights if v <= height and v * w // h <= width)
        return f"{y * w // h}x{y}"

    opts["mupen64plus-43screensize"] = resolution([720, 960, 1080, 1200, 1440, 1680, 1920, 2160], 4, 3)
    opts["mupen64plus-169screensize"] = resolution([540, 720, 1080, 1440, 2160], 16, 9)
    dest = slot / "upscale.opt"
    from tempfile import NamedTemporaryFile

    with NamedTemporaryFile(mode="w", dir=slot, delete=False) as stream:
        tmp = Path(stream.name)
        for name, value in opts.items():
            stream.write(f'{name} = "{value}"\n')
    tmp.replace(dest)
    return f'global_core_options = "true"\ncore_options_path = "{dest}"\n'


def scale_retro(player, slot, display, stream):
    stream.write(
        'video_fullscreen_x = "0"\nvideo_fullscreen_y = "0"\nvideo_force_aspect = "true"\n'
        'aspect_ratio_index = "22"\nvideo_scale_integer = "false"\nvideo_smooth = "false"\n'
    )
    exe = Path(player["exe"])
    args = shlex.split(player["args"])
    if any(a in ("-c", "--config") or a.startswith("--config=") for a in args):
        return []
    settings = retro_settings(exe)

    def location(key, default):
        value = settings.get(key)
        if not value or value == "default":
            return default
        return exe.parent / Path(value.removeprefix(":/")).expanduser()

    core = next((args[i + 1] for i, a in enumerate(args[:-1]) if a in ("-L", "--libretro")), "")
    try:
        if Path(core).name == "mupen64plus_next_libretro.so":
            config = location("rgui_config_directory", retro_config(exe) / "config")
            stream.write(scale_mupen(settings, config, slot, display, retro_config(exe)))
            return []
        if (
            any(a.startswith("--set-shader") for a in args)
            or settings.get("video_shader_enable") != "false"
        ):
            return []
        fmt = {"gl": "glsl", "glcore": "slang", "vulkan": "slang"}.get(settings.get("video_driver"))
        if fmt:
            for category in ("pixel-art-scaling", "interpolation"):
                folder = (
                    location("video_shader_dir", retro_config(exe) / "shaders")
                    / ("shaders_" + fmt)
                    / category
                )
                preset = folder / ("sharp-bilinear." + fmt + "p")
                if preset.is_file() and (folder / "shaders" / ("sharp-bilinear." + fmt)).is_file():
                    stream.write('video_shader_enable = "true"\n')
                    return ["--set-shader", str(preset)]
    except (OSError, ValueError, RuntimeError):
        pass  # Optional enhancements must not prevent a normal launch.
    return []


class Library:
    def __init__(self, cfg, cancel=None):
        self.cfg = cfg
        self.stop = cancel or threading.Event()
        self.games, self.review, self.counts, self.suggestions = {}, {}, {}, {}
        self.apps, self.warnings, self.media = [], [], {}
        self.offline_manual = set()
        self.program_index = {}
        self.offers = {}
        self.roots = list(cfg["sources"])
        self.es, self.steam = locations(cfg)
        self.esPath = ""

    def asset(self, path):
        if path.is_file() and path.suffix.lower() in IMAGES + AUDIO:
            key = identity(path) + path.suffix.lower()
            self.media[key] = path
            return "/media/" + key
        return ""

    def art(self, path):
        return next(
            (self.asset(path.with_suffix(s)) for s in IMAGES if path.with_suffix(s).is_file()), ""
        )

    def add(self, p, system, kind="rom", name="", art="", summary="", steam=""):
        key = "steam" + steam if steam else game_id(p, self.roots) if kind == "rom" else identity(p)
        if key in self.games:
            if str(p) != self.games[key]["path"]:
                self.warnings.append("Conflicting game identity · " + str(p))
            return True
        if kind == "rom":
            label = self.cfg["labels"].get(key, "")
            if modern(p):
                system, display_name, cover = inspect_console(p, folder_system(p), system, label)
                name = name or display_name
                art = art or self.art(p) or (self.asset(cover) if cover else "")
            else:
                system = classify(p, label or system)
            if system is None:
                return False
            if not system:
                self.review[key] = str(p)
                return False
        self.review.pop(key, None)
        self.games[key] = dict(
            id=key,
            name=name or p.stem.replace("_", " "),
            platform=system,
            path=str(p),
            kind=kind,
            online=p.exists(),
            art=art or self.art(p),
            logo="",
            summary=summary,
            steam=steam,
            shots=[],
        )
        return True

    def scan(self):
        c = self.cfg
        for enabled, fn in [(c["esde"], self.es_games), (c["steam"], self.steam_games)]:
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
                self.warnings.append("Offline · " + path)
                continue
            count = 0
            for p in self.index_folder(path, row["deep"]):
                try:
                    count += self.add(p, row["platform"])
                except OSError as e:
                    self.warnings.append(str(e))
            self.counts[path] = count
        for file in c["launchers"]:
            self.add(Path(file), "Launchers", "app")
        self.offline_manual.clear()
        for file in c["manual"]:
            p = Path(file)
            try:
                if not p.is_file():
                    self.offline_manual.add(p)
                    self.warnings.append("Offline · " + str(p))
                elif p.suffix == ".desktop" or runnable(p) and p.suffix.lower()[1:] not in FORMATS:
                    self.add(p, "PC", "pc")
                else:
                    self.add(p, "")
            except InterruptedError:
                raise
            except OSError as exc:
                self.offline_manual.add(p)
                self.warnings.append(str(exc))
        self.catalog()
        self.discover()
        self.recommend()
        return self

    def player_for(self, game):
        return self.cfg.get("overrides", {}).get(game["id"]) or self.cfg["players"].get(game["platform"])

    def catalog(self):
        # Keep disconnected sources, never reintroduce explicitly removed folders.
        old = read("catalog", {})
        offline = {Path(s["path"]) for s in self.cfg["sources"] if not Path(s["path"]).is_dir()}
        for key, g in old.items():
            if key in self.games or g.get("kind") not in {"rom", "pc"}:
                continue
            path = Path(g["path"])
            missing = path in self.offline_manual or (
                g["kind"] == "rom" and any(path.is_relative_to(f) for f in offline)
            )
            if missing and not dolphin_data(path, g.get("platform"), offline=True):
                self.games[key] = dict(g, online=False, art="", shots=[])
        import time

        now = int(time.time() * 1000)
        thumb = self.cfg.get("thumbnails")
        roots = [Path(thumb)] if thumb else [CONFIG / "retroarch/thumbnails"]
        art = {}
        for root in roots:
            if not root.is_dir():
                continue
            for group in [root, *root.iterdir()]:
                if group.is_symlink() or not group.is_dir():
                    continue
                for category in ("Named_Boxarts", "Named_Titles", "Named_Snaps"):
                    path = group / category
                    if path.is_dir():
                        for file in path.iterdir():
                            if file.suffix.lower() in IMAGES and file.is_file() and not file.is_symlink():
                                art.setdefault(file.stem.casefold(), []).append(
                                    (group.name, category, file)
                                )
        for key, g in self.games.items():
            g["added"] = old.get(key, {}).get("added", now)
            if g["kind"] != "rom" or g["art"] or not g["online"]:
                continue
            for name in [Path(g["path"]).stem, g["name"]]:
                options = art.get(re.sub(r"[&*/:" + chr(34) + r"<>?\\|]", "_", name.casefold()), [])
                if not options:
                    continue
                matches = [x for x in options if g["platform"].casefold() in x[0].casefold()]
                if not matches and len({x[0] for x in options}) > 1:
                    continue
                g["art"] = self.asset((matches or options)[0][2])
                break

    def es_games(self):
        settings = es_settings(self.es)
        root = self.cfg["esRoms"] or settings.get("ROMDirectory", "")
        if not root:
            self.warnings.append("Choose your ES-DE data and games folders.")
            return
        base = Path(root).expanduser()
        self.esPath = str(base)
        if self.cfg["esOrigin"]:
            self.roots.append(dict(path=str(base), origin=self.cfg["esOrigin"]))
        media = Path(settings.get("MediaDirectory") or self.es / "downloaded_media").expanduser()
        if not base.is_dir():
            self.warnings.append("ES-DE offline · " + str(base))
        for listing in (self.es / "gamelists").glob("*/gamelist.xml"):
            sys = listing.parent.name
            if sys.lower() not in ALIASES:
                continue
            folder = base / sys
            for item in ET.parse(listing).iter("game"):
                if self.stop.is_set():
                    raise InterruptedError()
                rel = Path(item.findtext("path") or "")
                if rel.is_absolute() or ".." in rel.parts or not rel.name:
                    continue
                art = next(
                    (
                        a
                        for d in ("covers", "miximages", "screenshots", "fanart")
                        if (a := self.art(media / sys / d / rel.name))
                    ),
                    "",
                )
                self.add(
                    folder / rel,
                    ALIASES[sys.lower()],
                    name=item.findtext("name"),
                    art=art,
                    summary=item.findtext("desc") or "",
                )
        if base.is_dir():
            for p in entries(base, True, self.stop):
                self.add(p, "")

    def steam_games(self):
        root = self.steam / "steamapps"
        folders = (root / "libraryfolders.vdf").read_text(errors="replace")
        for folder in {
            self.steam,
            *(Path(p) for p in re.findall(r'"path"\s*"([^"]+)"', folders) if p.startswith("/")),
        }:
            for f in (folder / "steamapps").glob("appmanifest_*.acf"):
                fields = dict(re.findall(r'"(\w+)"\s*"([^"]+)"', f.read_text(errors="replace")))
                app = fields.get("appid", "")
                if not app.isdigit() or app == "228980" or "installdir" not in fields:
                    continue
                cache = self.steam / "appcache/librarycache"
                art = self.art(cache / (app + "_library_600x900.jpg")) or self.art(
                    cache / app / "library_600x900.jpg"
                )
                self.add(
                    f.parent / "common" / fields["installdir"],
                    "Steam",
                    "steam",
                    fields.get("name"),
                    art,
                    steam=app,
                )

    def index_folder(self, folder, deep):
        # Share the game walk. Only recognized candidate names need to be kept.
        candidates = []
        for p in entries(folder, deep, self.stop):
            if program_rule(p):
                candidates.append(p)
            yield p
        self.program_index[folder, deep] = candidates

    def discover(self, previous=None):
        c = self.cfg
        found = {}

        def check(p, include_apps=True):
            rule = program_rule(p)
            if not rule or not runnable(p):
                return
            emulator = bool(rule["systems"]) or rule["name"] == "RetroArch"
            if include_apps or emulator:
                found[str(p)] = dict(path=str(p), title=rule["name"], emulator=emulator)

        for dolphin in (False, True):
            check(emus.app(EMULATORS, dolphin))
        for p in c["launchers"] + [
            p["exe"] for p in [*c["players"].values(), *c.get("overrides", {}).values()]
        ]:
            check(Path(p))
        if c["shortcuts"]:
            for rule in APPS:
                for name in rule["files"]:
                    if path := shutil.which(name):
                        check(Path(path))
            filenames = {s for a in APPS for s in a["files"]}
            for folder in os.get_exec_path():
                if Path(folder).is_absolute() and Path(folder).is_dir():
                    for p in entries(folder, False, self.stop):
                        if p.name.lower() in filenames:
                            check(p)

        def inspect(folder, deep, include_apps):
            if self.stop.is_set():
                raise InterruptedError("Scan cancelled.")
            if not Path(folder).is_dir():
                warning = ("Emulator folder offline · " if include_apps else "Offline · ") + folder
                if warning not in self.warnings:
                    self.warnings.append(warning)
                return
            key = (folder, deep)
            if key not in self.program_index:
                if previous and key in previous.program_index:
                    self.program_index[key] = previous.program_index[key]
                else:
                    for _ in self.index_folder(folder, deep):
                        pass
            for p in self.program_index[key]:
                check(p, include_apps)

        for row in c["sources"]:
            inspect(row["path"], row["deep"], False)
        for folder in c["programFolders"]:
            inspect(folder, True, True)
        self.apps = sorted(found.values(), key=lambda a: (a["title"], a["path"]))

    def recommend(self):
        self.offers.clear()
        builds = CAT["packages"]
        checked = {}

        def exact(file, sha):
            if file not in checked:
                checked[file] = emus.matches(file, sha)
            return checked[file]

        ras = [
            (a["path"], retro_dirs(Path(a["path"]))[0]) for a in self.apps if a["title"] == "RetroArch"
        ]
        for sys in SYSTEMS:
            selected = self.cfg["players"].get(sys)
            options = []
            preferred = CAT["recommended"].get(sys)

            def add(title, note, player=None, recommended=False, verified=False):
                ok = available(player)
                options.append(
                    dict(
                        key=identity((title, note)),
                        title=title,
                        note=note,
                        installed=ok,
                        player=player if ok else None,
                        current=bool(player and player == selected),
                        recommended=recommended,
                        install=False,
                        status=(
                            "File verified · Linux launch untested"
                            if verified
                            else "Local · Version unverified"
                        )
                        if ok
                        else "",
                    )
                )

            for rule in APPS:
                if sys not in rule["systems"]:
                    continue
                found = [a["path"] for a in self.apps if rule["name"] == a["title"]]
                for exe in found:
                    add(
                        rule["name"],
                        exe,
                        dict(exe=exe, args=rule["args"]),
                        preferred == rule["name"],
                        preferred == rule["name"] and exact(Path(exe), builds["dolphin"]["exe"]),
                    )
                if not found:
                    add(rule["name"], "Not detected · Check your PATH or add its folder.")
            for core in CAT["cores"].get(sys, []):
                title = "RetroArch · " + builds["cores"].get(core, {}).get("name", core.replace("_", " "))
                if not ras:
                    add(title, "RetroArch not detected. Add the program folder or enable PATH lookup.")
                for exe, dirs in ras:
                    so = next(
                        (
                            d / (core + "_libretro.so")
                            for d in dirs
                            if (d / (core + "_libretro.so")).is_file()
                        ),
                        None,
                    )
                    managed = emus.core(EMULATORS, core)
                    if (
                        not so
                        and core in builds["cores"]
                        and managed.is_file()
                        and emus.x64(exe)
                        and exact(managed, builds["cores"][core]["sha256"])
                    ):
                        so = managed
                    if so:
                        add(
                            title,
                            str(so) + "\n" + exe + core_note(so, exe),
                            dict(exe=exe, args="-L " + shlex.quote(str(so)) + ' "{rom}"'),
                            core == preferred,
                            core == preferred
                            and exact(Path(exe), builds["retroarch"]["exe"])
                            and exact(so, builds["cores"][core]["sha256"]),
                        )
                    else:
                        add(
                            title,
                            "Missing core · Check RetroArch or your distribution’s libretro packages.\n"
                            + exe,
                        )
            if preferred and not any(o["recommended"] and o["installed"] for o in options):
                plan = emus.offer(EMULATORS, preferred, ras, self.cfg, sys, builds)
                if plan:
                    key = "install-" + identity((sys, plan))
                    self.offers[sys] = (key, plan)
                    title = (
                        "Dolphin" if plan.dolphin else "RetroArch · " + builds["cores"][preferred]["name"]
                    )
                    options = [o for o in options if not o["recommended"] and o["title"] != title]
                    options.append(
                        dict(
                            key=key,
                            title=title,
                            note=plan.describe(builds),
                            installed=False,
                            install=True,
                            player=None,
                            current=False,
                            recommended=True,
                            status="Linux x64 · Launch untested",
                        )
                    )
            if selected and not any(x["current"] for x in options):
                add(Path(selected["exe"]).name, selected["exe"], selected)
            if not options:
                add("Custom launcher", "Library entry only. Choose a compatible Linux launcher.")
            self.suggestions[sys] = sorted(
                options, key=lambda o: (not o["current"], not o["recommended"], not o["installed"])
            )

    def state(self):
        write("catalog", self.games)
        checks = {
            k: available(v) for k, v in {**self.cfg["players"], **self.cfg.get("overrides", {})}.items()
        }
        return dict(
            cfg=self.cfg,
            games=list(self.games.values()),
            apps=self.apps,
            checks=checks,
            suggestions=self.suggestions,
            systems=SYSTEMS,
            review=self.review,
            counts=self.counts,
            warnings=self.warnings,
            esPath=self.esPath,
        )

    def wizard(self, pending):
        groups = {}
        for game in self.games.values():
            if game["kind"] == "app":
                continue
            sys = game["platform"]
            row = groups.setdefault(
                sys, dict(system=sys, online=0, count=0, rom=False, choices=self.suggestions.get(sys, []))
            )
            row["count"] += 1
            row["online"] += int(game["online"])
            row["rom"] |= game["kind"] == "rom"
        return dict(
            cfg=self.cfg,
            pending=pending,
            apps=self.apps,
            previous=False,
            steam=str(self.steam),
            es=str(self.es),
            esRoms=self.cfg["esRoms"]
            or (es_settings(self.es).get("ROMDirectory", "") if self.cfg["esde"] else ""),
            hasSteam=(self.steam / "steamapps/libraryfolders.vdf").is_file(),
            hasEs=(self.es / "settings/es_settings.xml").is_file(),
            matches=list(groups.values()),
            warnings=self.warnings,
            review=len(self.review),
            counts=self.counts,
        )
