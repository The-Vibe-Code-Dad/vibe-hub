#!/usr/bin/python3
"""Install the unpacked archive for the current user. Does not change system settings."""

from pathlib import Path
import os
import shutil
import subprocess
import sys


def main():
    if os.getuid() == 0:
        raise SystemExit("Run as your normal desktop user.")
    from app import desktop_entry

    src = Path(__file__).resolve().parent.parent
    dest = Path.home() / ".local/opt/vibe-pc"
    apps = Path(os.environ.get("XDG_DATA_HOME") or Path.home() / ".local/share") / "applications"
    apps.mkdir(parents=True, exist_ok=True)
    if "--desktop-only" in sys.argv:
        dest = src
    elif dest != src:
        if not (src / "vibehub").is_file() or dest.is_relative_to(src):
            raise SystemExit("Use the unpacked Linux archive.")
        shutil.copytree(src, dest, dirs_exist_ok=True, ignore=shutil.ignore_patterns("__pycache__"))
    desktop = None
    if "--desktop" in sys.argv or "--desktop-only" in sys.argv:
        if shutil.which("xdg-user-dir"):
            name = subprocess.check_output(["xdg-user-dir", "DESKTOP"], text=True).strip()
            if name and Path(name) != Path.home():
                desktop = Path(name)
        if desktop is None:
            desktop = Path.home() / "Desktop"
        desktop.mkdir(parents=True, exist_ok=True)
    for role in ("hub", "pad"):
        entry = desktop_entry(role, dest)
        if "--desktop-only" not in sys.argv:
            (apps / ("vibe" + role + ".desktop")).write_text(entry)
        if desktop:
            target = desktop / ("vibe" + role + ".desktop")
            target.write_text(entry)
            target.chmod(0o755)
    print("VibeHub and Vibe Pad are available from", dest)


if __name__ == "__main__":
    main()
