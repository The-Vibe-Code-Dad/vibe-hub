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
import zlib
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
ROM_FOLDERS = json.loads((UI / "rom-folders.json").read_bytes())
FOLDER_KEYS = {
    name.casefold(): system for system, rule in ROM_FOLDERS.items()
    for name in [system, rule["name"], *rule["folders"]]
}
ALIASES = {**CAT["aliases"], **{s.lower(): s for s in CAT["aliases"].values()}, "pc": "PC", "other": "Other"}
SYSTEMS = sorted(set(ALIASES.values()) | {k for k, rule in ROM_FOLDERS.items() if rule["formats"]})


def layout_at(folder, path):
    def key(name):
        return FOLDER_KEYS.get(name.casefold()) or ALIASES.get(name.casefold())
    parts = path.relative_to(folder).parts
    return key(Path(folder).name) or (key(parts[0]) if len(parts) > 1 else None)


def rom_extension(path):
    return "p8.png" if path.name.lower().endswith(".p8.png") else path.suffix.lower()[1:]


def has_prefix(path, prefix, minimum):
    with path.open("rb") as stream:
        return os.fstat(stream.fileno()).st_size >= minimum and stream.read(len(prefix)) == prefix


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
    if path.name.lower() in {
        "fst.bin", "misc.bin", "nwc24dl.bin", "nwc24fl.bin", "nwc24fls.bin",
        "dsp_coef.bin", "dsp_rom.bin", "font_japanese.bin", "font_western.bin",
    }:
        return True
    if offline or not path.is_file():
        return False
    try:
        with path.open("rb") as f:
            header = f.read(32)
            if os.fstat(f.fileno()).st_size < 65536:
                return True
            if header[28:32] == bytes.fromhex("c2339f3d"):
                return platform != "GameCube"
            return platform != "Wii" or header[24:28] != bytes.fromhex("5d1c9ea3")
    except OSError:
        return True


ARCHIVES = {"zip", "7z", "7zip", "rar"}
DISC_SYSTEMS = {
    "PlayStation", "PlayStation 2", "PSP", "GameCube", "Wii", "Sega CD",
    "Saturn", "Dreamcast", "Xbox", "Xbox 360", "Arcade",
}


def archive_system(path, hint, stop=None):
    """Require a game inside the ZIP, even when a folder suggests a system."""
    rule = ROM_FOLDERS.get(hint)
    extensions = rule["formats"] if rule else []
    vita = hint == "PS Vita" and path.suffix.lower() in (".zip", ".vpk")
    if path.suffix.lower() != ".zip" and not vita:
        if "7z" not in extensions and hint not in CAT["cores"]:
            return None
        if path.suffix.lower() == ".rar":
            return hint if has_prefix(path, b"Rar!\x1a\x07", 8) else None
        return hint if has_prefix(path, b"7z\xbc\xaf\x27\x1c", 32) else None
    try:
        with zipfile.ZipFile(path) as z:
            if len(z.infolist()) > 20000:
                return None
            hits = set()
            vita_roots, metadata = set(), set()
            chips = disc = False
            for member in z.infolist():
                if stop and stop.is_set():
                    raise InterruptedError("Scan cancelled.")
                entry = Path(member.filename.replace("\\", "/"))
                if not member.file_size or "__MACOSX" in member.filename or entry.name.startswith("._"):
                    continue
                ext = rom_extension(entry)
                if ext in ("exe", "msi", "dll", "bat", "cmd", "lnk"):
                    return None
                if vita:
                    name = member.filename.replace("\\", "/").casefold()
                    if ("/" + name).endswith("/eboot.bin"):
                        vita_roots.add(name.removesuffix("eboot.bin"))
                    if ("/" + name).endswith("/sce_sys/param.sfo"):
                        metadata.add(name.removesuffix("sce_sys/param.sfo"))
                    continue
                if (hint in ("Arcade", "Neo Geo") or extensions and set(extensions) <= {"7z", "zip"}) and (
                    ext in ("bin", "rom") or re.fullmatch(r"[a-z]?\d+[a-z]?", ext)
                ):
                    chips = True
                if rule and ext not in extensions:
                    continue
                if ext in ("md", "bin"):
                    if ext == "bin" and rule:
                        hits.add(hint)
                    elif member.file_size >= 260:
                        with z.open(member) as game:
                            if game.read(260)[256:] == b"SEGA":
                                hits.add(hint or "Genesis")
                    continue
                if entry.name.lower() == "exefs.nsp":
                    continue
                if rule and ext not in ARCHIVES:
                    hits.add(hint)
                    continue
                if ext in ("iso", "img", "cue", "chd", "ccd", "cso", "ciso"):
                    disc = True
                    continue
                if ext in ARCHIVES or ext in (
                    "pkg", "m3u", "int", "tap", "bs", "col", "sg", "adf", "hdf", "toc", "dmg",
                ):
                    continue
                if FORMATS.get(ext) not in (None, "Other"):
                    hits.add(FORMATS[ext])
            if vita:
                return hint if vita_roots & metadata else None
            if chips or (disc and not hits and hint in DISC_SYSTEMS):
                return hint
            if len(hits) == 1:
                return hint or hits.pop()
    except InterruptedError:
        raise
    except (zipfile.BadZipFile, RuntimeError, OSError, ValueError, EOFError, zlib.error):
        pass
    return None


def single_ps2_track(path):
    """PS2 launches a BIN only when this sheet describes one data track."""
    cue = path.with_suffix(".cue")
    try:
        if cue.is_symlink() or not cue.is_file() or cue.stat().st_size > 65536:
            return False
        size = path.stat().st_size
        if not size or size % 2352:
            return False
        lines = cue.read_text(encoding="utf-8-sig").splitlines()
        return [line.strip().casefold() for line in lines if line.strip()] == [
            f'file "{path.name.casefold()}" binary', "track 01 mode2/2352", "index 01 00:00:00"
        ]
    except (OSError, UnicodeError):
        return False


def classify(path, preset, *, manual=False, label="", stop=None, layout=None):
    preset = label or preset or layout
    if modern(path):
        return inspect_console(path, folder_system(path), preset, "")[0]
    name = path.name.lower()
    ext = rom_extension(path)
    platform = preset or folder_system(path)
    rule = ROM_FOLDERS.get(platform)
    # A loose disc can be checked by header. Keep the archive member rules unchanged.
    disc_bin = ext == "bin" and platform in ("Wii", "GameCube")
    if not manual and not label and layout and rule and ext not in rule["formats"] and not disc_bin:
        return None
    if ext not in FORMATS and not (rule and ext in rule["formats"]) and name != "microsoftgame.config":
        return None
    if (
        ext == "bin"
        and name != "eboot.bin"
        and (
            (path.with_suffix(".cue").exists() and not (platform == "PlayStation 2" and single_ps2_track(path)))
            or path.with_suffix(".gdi").exists()
            or re.match(r"^(bios|firmware|scph|dc_boot|dc_flash)", name)
        )
    ):
        return None
    if not label and ext == "nup" and path.is_file() and not has_prefix(path, b"NUP\x01", 128):
        return None
    if not label and ((ext == "gen" and not platform) or ext == "md") and path.is_file():
        # A Genesis cartridge can share its suffix with ordinary Markdown.
        if path.stat().st_size >= 32768:
            with path.open("rb") as f:
                if f.read(260)[256:] == b"SEGA":
                    return platform or "Genesis"
        if ext == "md" and not manual:
            return None
    if dolphin_data(path, platform):
        return None
    if ext == "bin" and platform in (SERIES, PS4, PS5, "Xbox One"):
        return None
    if not preset and platform in (SERIES, PS5) and ext not in ("iso", "zip", "7z", "7zip", "rar"):
        platform = None
    if ext in ARCHIVES or (ext == "vpk" and platform == "PS Vita"):
        if label or (platform and not path.exists()):
            return platform
        return archive_system(path, platform, stop) or ("" if manual else None)
    if not (manual or label):
        if ext == "cue" and platform == "PlayStation 2":
            return None
        if name == "exefs.nsp":
            return None
        if ext == "cso" and path.is_file():
            with path.open("rb") as f:
                if f.read(4) not in (b"CISO", b"ZISO"):
                    return None
    if platform:
        return platform
    rom_dir = any(re.fullmatch(r".*\broms?|isos?|retro games|emulation", s, re.I) for s in path.parts[:-1])
    if ext in ("bin", "iso", "img", "ciso"):
        if ext == "bin" and not (manual or rom_dir) and path.stat().st_size < 1048576:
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
        return "" if ext != "bin" or manual or rom_dir else None
    if ext in ("md", "int", "tap", "gen", "m3u", "toc"):
        return "" if manual or rom_dir else None
    if ext in ("chd", "cue"):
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


def scale_arguments(player, height=0, platform=""):
    name = (program_rule(Path(player["exe"])) or {}).get("name")
    args = shlex.split(player["args"])
    extra = []

    def option(name, value):
        if not any(name + "=" in a for a in args):
            extra.extend(["-C", name + "=" + value])

    if name == "Dolphin":
        # Dolphin's 2x, 3x, 4x and 6x presets. Zero follows the display.
        option("Graphics.Settings.InternalResolution", str(height // 360))
        option("Dolphin.Display.Fullscreen", "True")
        option("Dolphin.Display.FullscreenDisplayRes", "Auto")
    elif name == "mGBA":
        if not any(
            a in ("-f", "--fullscreen") or re.fullmatch("-[1-8]", a) or "fullscreen=" in a for a in args
        ):
            extra.append("-f")
        option("lockAspectRatio", "1")
        option("lockIntegerScaling", "0")
        if height and platform == "Game Boy Advance" and not any(
            "videoScale=" in a or "hwaccelVideo=0" in a for a in args
        ):
            option("hwaccelVideo", "1")
            option("videoScale", str((height + 159) // 160))
    elif name == "PPSSPP" and height and not any(a.startswith("--resolution-scale") for a in args):
        extra.append(f"--resolution-scale={(height + 136) // 272}")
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


def scale_retro(player, slot, display, stream, height=0):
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
            target = (height * 16 // 9, height) if height else display
            stream.write(scale_mupen(settings, config, slot, target, retro_config(exe)))
            return []
        if (
            any(a.startswith("--set-shader") for a in args)
            or settings.get("video_shader_enable") != "false"
        ):
            return []
        fmt = {"gl": "glsl", "glcore": "slang", "vulkan": "slang"}.get(settings.get("video_driver"))
        if fmt:
            shaders = location("video_shader_dir", retro_config(exe) / "shaders") / ("shaders_" + fmt)
            stock = shaders / ("stock." + fmt)
            first, chosen = stock, None
            for category in ("pixel-art-scaling", "interpolation"):
                folder = shaders / category
                preset = folder / ("sharp-bilinear." + fmt + "p")
                if preset.is_file() and (folder / "shaders" / ("sharp-bilinear." + fmt)).is_file():
                    first, chosen = folder / "shaders" / ("sharp-bilinear." + fmt), preset
                    break
            # Scale off-screen first. The final pass follows the core's viewport.
            if height and stock.is_file() and not any(c in str(shaders) for c in '"\n\r'):
                from tempfile import NamedTemporaryFile

                path = slot / ("upscale." + fmt + "p")
                with NamedTemporaryFile(mode="w", dir=slot, delete=False) as tmp:
                    tmp.write(
                        f'shaders = 2\nshader0 = "{first}"\nfilter_linear0 = {str(first != stock).lower()}\n'
                        f'scale_type0 = absolute\nscale_x0 = {height * 16 // 9}\nscale_y0 = {height}\n'
                        f'shader1 = "{stock}"\nfilter_linear1 = true\nscale_type1 = viewport\n'
                    )
                Path(tmp.name).replace(path)
                chosen = path
            if chosen:
                stream.write('video_shader_enable = "true"\n')
                return ["--set-shader", str(chosen)]
    except (OSError, ValueError, RuntimeError):
        pass  # Optional enhancements must not prevent a normal launch.
    return []


def covers(row, path):
    root = Path(row["path"])
    return path.is_relative_to(root) and (row.get("deep", True) or path.parent == root)


def listed(cfg, path, es_path):
    return (
        any(covers(row, path) for row in cfg["sources"])
        or str(path) in cfg["manual"]
        or (cfg["esde"] and es_path and path.is_relative_to(es_path))
    )


def fingerprint(game):
    """Use the full filename and bounded content samples, never the display title alone."""
    if not game["online"]:
        return game.get("fingerprint", "")
    path = Path(game["path"])
    name = path.name
    if name.lower() in ("eboot.bin", "microsoftgame.config") or path.suffix.lower() in (
        ".cue", ".m3u", ".gdi", ".ccd"
    ):
        name = game["name"] + "\0" + name
    try:
        block = 16384
        with path.open("rb") as stream:
            size = os.fstat(stream.fileno()).st_size
            if size <= 0:
                return ""
            digest = hashlib.sha256(f"{game['platform']}\0{name}\0{size}\0".encode())
            for i in range(3):
                stream.seek(i * max(0, size - block) // 2)
                sample = stream.read(block)
                if len(sample) != min(size, block):
                    return ""
                digest.update(sample)
                if size <= block:
                    break
            return digest.hexdigest()
    except (OSError, UnicodeError):
        return ""


class Library:
    def __init__(self, cfg, cancel=None):
        self.cfg = cfg
        self.stop = cancel or threading.Event()
        self.games, self.review, self.counts, self.suggestions = {}, {}, {}, {}
        self.apps, self.warnings, self.media = [], [], {}
        self.missing_games = {}
        self.shared_games = None
        self.drive_aliases = {}
        self.drive_owner = ""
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

    def add(self, p, system, kind="rom", name="", art="", summary="", steam="", manual=False, layout=None):
        key = "steam" + steam if steam else game_id(p, self.roots) if kind == "rom" else identity(p)
        if key in self.games:
            if str(p) != self.games[key]["path"]:
                self.warnings.append("Conflicting game identity · " + str(p))
            return True
        if kind == "rom":
            label = self.cfg["labels"].get(key, "")
            if modern(p):
                system, display_name, cover = inspect_console(p, layout or folder_system(p), system, label)
                name = name or display_name
                art = art or self.art(p) or (self.asset(cover) if cover else "")
            else:
                system = classify(p, system, label=label, manual=manual, stop=self.stop, layout=layout)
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
                    count += self.add(p, row["platform"], layout=row["platform"] or layout_at(path, p))
                except InterruptedError:
                    raise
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
                    self.add(p, "", manual=True)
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
        offline = [s for s in self.cfg["sources"] if not Path(s["path"]).is_dir()]
        for key, g in old.items():
            if key in self.games or g.get("kind") not in {"rom", "pc"}:
                continue
            path = Path(g["path"])
            missing = path in self.offline_manual or (
                g["kind"] == "rom" and any(covers(source, path) for source in offline)
            )
            if missing and not dolphin_data(path, g.get("platform"), offline=True):
                self.games[key] = dict(g, online=False, art="", shots=[])
        import time

        # A file can move before the old drive is unlinked. Keep its identity
        # across empty scans, without showing it or merging while still listed.
        for records in (self.cfg.get("missingGames", {}), old):
            for key, game in records.items():
                if key in self.games or not game.get("fingerprint"):
                    continue
                if any(covers(s, Path(game["path"])) for s in self.cfg["sources"]):
                    self.missing_games[key] = {
                        k: game[k] for k in ("id", "path", "added", "fingerprint")
                    }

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
            if self.stop.is_set():
                raise InterruptedError()
            if g["kind"] == "rom" and any(covers(s, Path(g["path"])) for s in self.cfg["sources"]):
                g["fingerprint"] = fingerprint(g)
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
            system = FOLDER_KEYS.get(sys.casefold()) or ALIASES.get(sys.lower())
            if not system:
                continue
            folder = base / sys
            if folder.is_symlink() or (folder / ".vibehubignore").exists():
                continue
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
                    system,
                    layout=system,
                    name=item.findtext("name"),
                    art=art,
                    summary=item.findtext("desc") or "",
                )
        if base.is_dir():
            for p in entries(base, True, self.stop):
                self.add(p, "", layout=layout_at(base, p))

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
        for name, pkg in CAT["packages"]["portable"].items():
            check(emus.program(EMULATORS, name, pkg))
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
                        preferred == rule["name"] and exact(
                            Path(exe), builds["portable"].get(preferred, builds["dolphin"])["exe"]
                        ),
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
                            and core in builds["cores"]
                            and exact(so, builds["cores"][core]["sha256"]),
                        )
                    else:
                        add(
                            title,
                            "Missing core · Check RetroArch or your distribution’s libretro packages.\n"
                            + exe,
                        )
            if preferred and not any(o["recommended"] and o["installed"] for o in options):
                plan = emus.offer(EMULATORS, preferred, ras, self.cfg, sys, builds, APPS)
                if plan:
                    key = "install-" + identity((sys, plan))
                    self.offers[sys] = (key, plan)
                    title = (
                        preferred if plan.dolphin or plan.release else "RetroArch · " + builds["cores"][preferred]["name"]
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
            example = ROM_FOLDERS.get(sys, {}).get("example")
            if not options and example:
                add(example, "Manual setup · Check the file format and any firmware requirements before choosing a program.")
            if selected and not any(x["current"] for x in options):
                add(Path(selected["exe"]).name, selected["exe"], selected)
            if not options:
                add("Custom launcher", "Library entry only. Choose a compatible Linux launcher.")
            self.suggestions[sys] = sorted(
                options, key=lambda o: (not o["installed"], not o["current"], not o["recommended"])
            )

    def unlink(self, cfg, index, owner):
        source = cfg["sources"].pop(index)
        links = {(x["owner"], x["id"]): x for x in cfg.get("driveLinks", [])}
        bound = {
            (x["target"], x["fingerprint"]): x
            for x in links.values() if x["owner"] == owner and "target" in x
        }
        for game in (*cfg.get("missingGames", {}).values(), *self.games.values()):
            path = Path(game["path"])
            if game.get("kind", "rom") != "rom" or not covers(source, path) or listed(cfg, path, self.esPath):
                continue
            prior = bound.get((game["id"], game.get("fingerprint")), game)
            key = owner, prior["id"]
            links.pop(key, None)
            if owner and game.get("fingerprint"):
                links[key] = dict(
                    owner=owner, source=source["path"], id=prior["id"], path=str(path),
                    fingerprint=game["fingerprint"], added=prior["added"],
                )
        cfg["driveLinks"] = list(links.values())

    def match_drives(self, owner):
        # Keep physical IDs for the shared catalog and expose aliases only to their owner.
        self.drive_owner = owner
        old = self.cfg.get("driveLinks", [])
        if not owner:
            return False
        changed = self.cfg.get("missingGames", {}) != self.missing_games
        if changed:
            self.cfg["missingGames"] = self.missing_games
        if not old:
            return changed
        roots = {s["path"] for s in self.cfg["sources"]}
        links = [
            x for x in old
            if x["source"] not in roots and not listed(self.cfg, Path(x["path"]), self.esPath)
        ]
        self.cfg["driveLinks"] = links
        changed = changed or len(links) != len(old)
        removed, candidates = {}, {}
        for link in links:
            if link["owner"] == owner and link["id"] not in self.games:
                removed.setdefault(link["fingerprint"], []).append(link)
        for game in self.games.values():
            key = game.get("fingerprint")
            if key in removed and any(covers(s, Path(game["path"])) for s in self.cfg["sources"]):
                candidates.setdefault(key, {})[game["id"]] = game
        for key, copies in candidates.items():
            for link in removed[key]:
                if "target" not in link:
                    if len(copies) != 1 or len(removed[key]) != 1:
                        continue
                    game = next(iter(copies.values()))
                    if not game["online"]:
                        continue
                    link["target"] = game["id"]
                    changed = True
                target, original = link["target"], link["id"]
                if target not in copies or target not in self.games or original in self.games:
                    continue
                if self.shared_games is None:
                    self.shared_games = self.games
                    self.games = self.games.copy()
                game = self.games.pop(target)
                self.games[original] = dict(game, id=original, added=link["added"])
                self.drive_aliases[target] = original
        return changed

    def state(self):
        write("catalog", self.shared_games if self.shared_games is not None else self.games)
        checks = {
            k: available(v) for k, v in {**self.cfg["players"], **self.cfg.get("overrides", {})}.items()
        }
        return dict(
            cfg={k: v for k, v in self.cfg.items() if k not in {"driveLinks", "missingGames"}},
            driveAliases=self.drive_aliases,
            driveOwner=self.drive_owner,
            games=list(self.games.values()),
            apps=self.apps,
            checks=checks,
            suggestions=self.suggestions,
            systems=SYSTEMS,
            romFolders=ROM_FOLDERS,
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
            cfg={k: v for k, v in self.cfg.items() if k not in {"driveLinks", "missingGames"}},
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
