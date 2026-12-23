"""Identify console packages and extracted games without running their executables."""

import json
import re
import xml.etree.ElementTree as ET

SERIES, PS5, PS4, PS3 = "Xbox Series X|S", "PlayStation 5", "PlayStation 4", "PlayStation 3"
SERIES_TAG = r"(?:xbox[ ._+-]*(?:series[ ._+-]*(?:x[ ._+&|-]*s|s[ ._+&|-]*x|[xs])?|s[ ._+&|-]*x|x[ ._+&|-]*s)|xb?s[xs]|scarlett)"
FIVE_TAG = r"(?:play[ ._-]*station[ ._-]*5|ps[ ._-]*5)"
SERIES_TOKEN = re.compile(r"(?<![a-z0-9])" + SERIES_TAG + r"(?![a-z0-9])", re.I)
FIVE_TOKEN = re.compile(r"(?<![a-z0-9])" + FIVE_TAG + r"(?![a-z0-9])", re.I)
EXE = re.compile(r"(?:^|[._-])scarlett(?:[._-]|$)", re.I)


def console_folder(name):
    if re.fullmatch(
        r"(?:microsoft[ ._-]+)?" + SERIES_TAG + r"(?:[ ._-]+(?:games|roms|isos))?", name, re.I
    ):
        return SERIES
    if re.fullmatch(r"(?:sony[ ._-]+)?" + FIVE_TAG + r"(?:[ ._-]+(?:games|roms|isos))?", name, re.I):
        return PS5


def regular(p):
    return not p.is_symlink() and p.is_file()


def metadata(path):
    if not regular(path):
        return ""
    with path.open("rb") as f:
        data = f.read(1048577)
    return data.decode("utf-8-sig") if len(data) <= 1048576 else ""


def display(value):
    s = value.strip() if isinstance(value, str) else ""
    if s and len(s) <= 256 and s.isprintable() and not s.lower().startswith("ms-resource:"):
        return s
    return ""


def xbox_manifest(path):
    try:
        data = metadata(path)
        if "<!DOCTYPE" in data or "\0" in data:
            return "", ""
        targets, files, title = [], [], ""
        for node in ET.fromstring(data).iter():
            tag = node.tag.split("}")[-1]
            if tag == "ShellVisuals":
                title = display(node.get("DefaultDisplayName"))
            elif tag == "Executable":
                targets.append(node.get("TargetDeviceFamily", ""))
                files.append(node.get("Name", ""))
            elif tag == "TargetDeviceFamily":
                targets.append(node.get("Name", ""))
        for tags in (targets, files):
            if any(SERIES_TOKEN.search(t) for t in tags):
                return SERIES, title
            if any(re.search(r"durango|xbox[ ._-]*one", t, re.I) for t in tags):
                return "Xbox One", title
            if any(t.lower() in ("pc", "windows.desktop") for t in tags):
                return "PC", title
        return "", title
    except (ValueError, ET.ParseError, OSError):
        return "", ""


def ps_title(path):
    try:
        data = json.loads(metadata(path))
        if isinstance(data, dict):
            local = data.get("localizedParameters")
            if isinstance(local, dict):
                lang = display(local.get("defaultLanguage")) or display(data.get("defaultLanguage"))
                for key in (lang, "en-US"):
                    row = local.get(key)
                    if isinstance(row, dict) and display(row.get("titleName")):
                        return display(row["titleName"])
            return display(data.get("titleName"))
    except (OSError, ValueError, RecursionError):
        pass
    return ""


def ps_label(name):
    for pattern, system in [
        (r"PPSA[ _-]?\d{5}", PS5),
        (r"CUSA[ _-]?\d{5}", PS4),
        (r"(?:BLUS|BLES|BCUS|BCES|NPUB|NPEB)\d{5}", PS3),
    ]:
        if re.search(pattern, name, re.I):
            return system
    return PS5 if FIVE_TOKEN.search(name) else ""


def modern(path):
    name = path.name.lower()
    return (
        name in ("microsoftgame.config", "eboot.bin")
        or path.suffix.lower() in (".xvc", ".msixvc", ".pkg")
        or (name.endswith(".exe") and EXE.search(name))
    )


def inspect_console(path, folder, preset, override):
    # Return None for ignored files and an empty system for Review files.
    directory, ext = path.parent, path.suffix.lower()
    system, title, art = "", "", None
    if ext in (".bin", ".pkg"):
        if ext == ".bin":
            title = directory.name
            meta = directory / "sce_sys"
            if not meta.is_symlink() and regular(meta / "param.json"):
                system, title = PS5, ps_title(meta / "param.json") or title
                art = next((p for p in (meta / "icon0.png", meta / "pic1.png") if regular(p)), None)
            elif not meta.is_symlink() and regular(meta / "param.sfo"):
                system = "PS Vita" if folder == "PS Vita" else PS4
            elif directory.name.upper() == "USRDIR" and directory.parent.name.upper() == "PS3_GAME":
                system, title = PS3, directory.parent.parent.name
        system = system or ps_label(path.name)
        for parent in path.parents:
            if system:
                break
            system = PS3 if parent.name.upper() == "PS3_GAME" else ps_label(parent.name)
        sony = (PS5, PS4, PS3, "PS Vita", "PSP")
        system = preset if preset in sony else system or (folder if folder in sony else "")
    elif ext == ".msixvc":
        system = "PC"
    else:
        if ext == ".exe":
            if any(p.name.lower() == "microsoftgame.config" and regular(p) for p in directory.iterdir()):
                return None, "", None
            system, title = SERIES, directory.name
        elif ext == ".config":
            system, title = xbox_manifest(path)
            title = title or directory.name
            if system == "PC" and not override:
                return None, "", None
            art = next(
                (
                    directory / n
                    for n in ("xbs_logo_480.png", "xbs_logo_150.png", "xbs_splash.png")
                    if regular(directory / n)
                ),
                None,
            )
        for hint in reversed(path.parts):
            if system:
                break
            if SERIES_TOKEN.search(hint):
                system = SERIES
            elif re.search(r"xbox[ ._-]*one|durango", hint, re.I):
                system = "Xbox One"
        xbox = (SERIES, "Xbox One")
        system = preset if preset in xbox else system or (folder if folder in xbox else "")
    return override or system, title, art
