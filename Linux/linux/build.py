"""Build a Debian package and an unpack-and-run archive, without root."""

import gzip
import hashlib
import io
from pathlib import Path
import sys
import tarfile

ROOT = Path(__file__).resolve().parents[1]
version = (ROOT / "VERSION").read_text().strip()
out = Path(sys.argv[1] if len(sys.argv) > 1 else ROOT / "Release" / version)
out.mkdir(parents=True, exist_ok=True)
prefix = "VibeHub-" + version + "-Linux"
dependencies = "python3 (>= 3.10), python3-gi, gir1.2-gtk-3.0, gir1.2-webkit2-4.1, gir1.2-atspi-2.0, libsdl2-2.0-0, python3-xlib, xdg-utils, libarchive-tools, libsecret-tools"


def bundle(files, mode):
    buf = io.BytesIO()
    # A gzip stream otherwise stores its creation time, changing release hashes.
    tar_mode = "w" if mode == "gz" else "w:" + mode
    with tarfile.open(fileobj=buf, mode=tar_mode, format=tarfile.GNU_FORMAT) as tar:
        directories = {name[:i] for name in files for i, c in enumerate(name) if c == "/" and i > 0}
        for name in sorted(directories):
            info = tarfile.TarInfo(name + "/")
            info.type = tarfile.DIRTYPE
            info.mode = 0o755
            tar.addfile(info)
        for name, (raw, perm) in sorted(files.items()):
            info = tarfile.TarInfo(name)
            info.size = len(raw)
            info.mode = perm
            info.mtime = 0
            tar.addfile(info, io.BytesIO(raw))
    return gzip.compress(buf.getvalue(), mtime=0) if mode == "gz" else buf.getvalue()


def ar(name, data):
    header = f"{name + '/':<16}{0:<12}{0:<6}{0:<6}{'100644':<8}{len(data):<10}" + chr(96) + "\n"
    return header.encode() + data + (b"\n" if len(data) % 2 else b"")


def files():
    keep = {"VERSION", "README.md", "GLOSSARY.md", "CHANGELOG.md"}
    allowed = {
        "docs": {".md"},
        "ui": {".css", ".html", ".js", ".json", ".md", ".png", ".svg", ".txt", ".webp", ".woff2"},
        "linux": {".py", ".md", ".js", ".svg", ".json"},
    }
    for p in sorted(ROOT.rglob("*")):
        rel = p.relative_to(ROOT)
        if not p.is_file() or p.is_symlink() or "__pycache__" in rel.parts:
            continue
        if rel.as_posix() not in keep and p.suffix not in allowed.get(rel.parts[0], set()):
            continue
        if (
            p.name in {"sunrise.png", "horizon.png", "icons.js", "build.py"}
            or p.suffix in (".ico", ".pyc")
            or p.name.startswith("WebView2-")
        ):
            continue
        raw = p.read_bytes()
        if p.suffix in {".py", ".sh", ".js", ".md", ".html", ".css"}:
            raw = raw.replace(b"\r\n", b"\n")
        yield rel.as_posix(), (raw, 0o755 if p.name == "app.py" else 0o644)


def main():
    common = dict(files())
    base = "usr/share/vibe-pc/"
    deb = {"./" + base + key: value for key, value in common.items()}
    for role, cmd, title in [("hub", "vibehub", "VibeHub"), ("pad", "vibepad", "Vibe Pad")]:
        entry = f"[Desktop Entry]\nType=Application\nName={title}\nExec={cmd}\nIcon={cmd}\nCategories=Game;Utility;\nTerminal=false\n"
        deb["./usr/share/applications/" + cmd + ".desktop"] = (entry.encode(), 0o644)
        deb["./usr/share/icons/hicolor/scalable/apps/" + cmd + ".svg"] = common["linux/" + role + ".svg"]
        deb["./usr/bin/" + cmd] = (
            (f'#!/bin/sh\nexec /usr/bin/python3 /{base}linux/app.py --{role} "$@"\n').encode(),
            0o755,
        )
        common[cmd] = (
            (f'#!/bin/sh\nexec /usr/bin/python3 "$(dirname "$0")/linux/app.py" --{role} "$@"\n').encode(),
            0o755,
        )
    size = sum(len(raw) for raw, _ in deb.values()) // 1024 + 1
    control = f"""Package: vibe-pc
Version: {version}
Section: games
Priority: optional
Architecture: all
Maintainer: The Vibe Code Dad <noreply@users.noreply.github.com>
Installed-Size: {size}
Depends: {dependencies}
Recommends: xdg-desktop-portal, at-spi2-core, gstreamer1.0-plugins-good, gstreamer1.0-libav
Description: VibeHub and Vibe Pad for Linux
 Full-screen game library, streaming shortcuts and gamepad controls.
"""
    package = (
        b"!<arch>\n"
        + ar("debian-binary", b"2.0\n")
        + ar("control.tar.gz", bundle({"./control": (control.encode(), 0o644)}, "gz"))
        + ar("data.tar.xz", bundle(deb, "xz"))
    )
    (out / (prefix + "-all.deb")).write_bytes(package)
    (out / (prefix + ".tar.gz")).write_bytes(
        bundle({prefix + "/" + k: v for k, v in common.items()}, "gz")
    )
    for name in (prefix + "-all.deb", prefix + ".tar.gz"):
        print(hashlib.sha256((out / name).read_bytes()).hexdigest(), name)


if __name__ == "__main__":
    main()
