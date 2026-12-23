"""The bridge can choose a current offer. It cannot supply a URL, path or command."""

from dataclasses import dataclass
import hashlib
import json
from pathlib import Path
import platform
import re
import shlex
import subprocess
import tempfile
import time
import zipfile
from urllib.parse import urlsplit
from urllib.request import Request, HTTPRedirectHandler, build_opener

STABLE = "https://buildbot.libretro.com/stable/1.22.2/linux/x86_64/"
DOLPHIN = "https://dl.dolphin-emu.org/releases/2609b/dolphin-2609b-x64.AppImage"
RA = "RetroArch-Linux-x86_64"
MEMBER = RA + "/" + RA + ".AppImage.home/.config/retroarch/cores/"
TAR = "/usr/bin/bsdtar"


def app(root, dolphin):
    return (
        root / "Dolphin-2609b" / "dolphin.AppImage"
        if dolphin
        else root / "RetroArch-1.22.2" / (RA + ".AppImage")
    )


def core(root, name):
    return root / "Cores-1.22.2" / (name + "_libretro.so")


def cache(root):
    return root / "libretro-1.22.2.7z"


def x64(exe):
    try:
        with Path(exe).open("rb") as f:
            header = f.read(20)
        return header[:6] == b"\x7fELF\x02\x01" and header[18:] == b"\x3e\x00"
    except OSError:
        return False


def matches(path, sha):
    try:
        if not path.is_file() or path.is_symlink() or path.stat().st_size > 320_000_000:
            return False
        h = hashlib.sha256()
        with path.open("rb") as f:
            while data := f.read(262144):
                h.update(data)
        return h.hexdigest() == sha
    except OSError:
        return False


@dataclass(frozen=True)
class Offer:
    component: str
    reuse: str
    cached: bool
    local: bool
    release: str = ""
    args: str = ""

    @property
    def dolphin(self):
        return self.component == "Dolphin"

    def describe(self, builds):
        if self.release:
            pkg = builds["portable"][self.component]
            version = "Latest build" if pkg.get("rolling") else pkg["tag"]
            size = (pkg["size"] + 999999) // 1000000
            return (f"GitHub · {pkg['repo']} · {version}\nAbout {size} MB · SHA-256 checked before use"
                    f" · Requires AppImage support\n{pkg['note']}")
        if self.dolphin:
            size = (builds["dolphin"]["size"] + 999999) // 1000000
            return f"Dolphin 2609b · dolphin-emu.org\n{size} MB · SHA-256 checked before use · Requires AppImage support"
        size = 0 if self.reuse else builds["retroarch"]["size"]
        title = (
            "Reuse RetroArch · " + self.reuse
            if self.reuse
            else "RetroArch 1.22.2 · Requires AppImage support"
        )
        if not self.local and not self.cached:
            size += builds["bundle"]["size"]
        pack = (
            "Local core"
            if self.local
            else "Cached core pack 1.22.2"
            if self.cached
            else "Libretro 1.22.2 core pack · Cached after download"
        )
        amount = f"{(size + 999999) // 1000000} MB" if size else "Local"
        return f"{title}\n{pack}\n{amount} · SHA-256 checked before use"


def offer(root, preferred, ras, cfg, system, builds, programs=()):
    if platform.machine().lower() not in ("amd64", "x86_64"):
        return None
    if preferred == "Dolphin":
        return Offer(preferred, "", False, False)
    if preferred in builds.get("portable", {}):
        rule = next((r for r in programs if r["name"] == preferred and system in r["systems"]), None)
        if not rule:
            raise ValueError("Missing program rule for emulator package.")
        return Offer(preferred, "", False, False, builds["portable"][preferred]["sha256"], rule["args"])
    current = cfg["players"].get(system, {}).get("exe")
    used = {p["exe"] for p in cfg["players"].values()}
    candidates = [exe for exe, _ in ras if x64(exe)]
    reuse = min(candidates, key=lambda e: (e != current, e not in used), default="")
    bundle = cache(root)
    cached = bundle.is_file() and bundle.stat().st_size == builds["bundle"]["size"]
    return Offer(preferred, reuse, cached, core(root, preferred).is_file())


class ReleaseRedirect(HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        target = urlsplit(newurl)
        if not (code in (302, 307) and req.full_url.startswith("https://github.com/")
                and target.scheme == "https" and target.netloc == "release-assets.githubusercontent.com"
                and target.path.startswith("/github-production-release-asset/")):
            raise ValueError("Unexpected emulator download location.")
        return super().redirect_request(req, fp, code, msg, headers, newurl)


def fetch(url, pkg, path, check, progress):
    h = hashlib.sha256()
    size = pkg["size"]
    count = 0
    last = -1
    req = Request(url, headers={"User-Agent": "VibeHub"})
    with build_opener(ReleaseRedirect).open(req, timeout=25) as response, path.open("xb") as out:
        if response.status != 200 or int(response.headers.get("Content-Length", size)) != size:
            raise ValueError("Download changed. Check for a VibeHub update.")
        while data := response.read(131072):
            check()
            count += len(data)
            if count > size:
                raise ValueError("Unexpected emulator download size.")
            h.update(data)
            out.write(data)
            if count * 100 // size != last:
                last = count * 100 // size
                progress(f"Downloading {url.split('/')[-1]} · {last}%")
    if count != size or h.hexdigest() != pkg["sha256"]:
        raise ValueError("Download failed SHA-256 verification. Retry or update VibeHub.")


def extract(archive, dest, check, member=None):
    args = [TAR, "-xf", str(archive), "-C", str(dest)]
    if member:
        args.append(member)
    with subprocess.Popen(args) as proc:
        try:
            while proc.poll() is None:
                check()
                time.sleep(0.15)
        finally:
            if proc.poll() is None:
                proc.kill()
        if proc.returncode:
            raise ValueError("Could not unpack the verified archive. Check free disk space.")


def directory(path):
    path.mkdir(mode=0o700, parents=True, exist_ok=True)
    if path.is_symlink():
        raise ValueError("Linked emulator folders are not supported.")


def program(root, name, pkg):
    parts = [name, pkg["tag"], pkg["asset"], *pkg["repo"].split("/")]
    if len(parts) != 5 or not all(re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9._-]*", s) for s in parts):
        raise ValueError("Invalid emulator package.")
    return root / (name + "-" + pkg["tag"]) / (name + ".AppImage")


def release(pkg, url):
    if not pkg.get("rolling"):
        return pkg
    # Only upstreams that replace the same AppImage need a fresh digest at selection time.
    if (pkg["repo"], pkg["tag"], pkg["asset"]) not in {
        ("Vita3K/Vita3K", "continuous", "Vita3K-x86_64.AppImage"),
        ("stenzek/duckstation", "latest", "DuckStation-x64.AppImage"),
    }:
        raise ValueError("Unknown continuous build.")
    api = f"https://api.github.com/repos/{pkg['repo']}/releases/tags/{pkg['tag']}"
    with build_opener(ReleaseRedirect).open(Request(api, headers={"User-Agent": "VibeHub"}), timeout=25) as r:
        data = json.loads(r.read(2_000_001))
    if data.get("tag_name") == pkg["tag"] and data.get("draft") is False:
        for item in data.get("assets", []):
            digest = item.get("digest") or ""
            if (item.get("browser_download_url") == url and item.get("name") == pkg["asset"]
                    and 0 < item.get("size", 0) <= 220_000_000 and re.fullmatch("sha256:[0-9a-f]{64}", digest)):
                return dict(pkg, size=item["size"], sha256=digest[7:], exe=digest[7:])
    raise ValueError("Missing or invalid release checksum.")


def install_program(root, plan, pkg, stage, check, progress):
    exe = program(root, plan.component, pkg)
    if plan.release != pkg["sha256"] or plan.reuse or not plan.args:
        raise ValueError("Emulator offer changed. Scan again.")
    if exe.parent.exists() or exe.parent.is_symlink():
        raise ValueError("Emulator folder already exists. Rescan or choose a program manually.")
    url = f"https://github.com/{pkg['repo']}/releases/download/{pkg['tag']}/{pkg['asset']}"
    pkg = release(pkg, url)
    check()
    src = stage / "program"
    src.mkdir()
    appfile = src / exe.name
    if "member" in pkg:
        archive = stage / "release.zip"
        fetch(url, pkg, archive, check, progress)
        with zipfile.ZipFile(archive) as z, z.open(pkg["member"]) as member, appfile.open("xb") as out:
            while data := member.read(131072):
                check()
                out.write(data)
    else:
        fetch(url, pkg, appfile, check, progress)
    if not x64(appfile) or not matches(appfile, pkg["exe"]):
        raise ValueError("Emulator failed verification.")
    appfile.chmod(0o700)
    check()
    src.rename(exe.parent)
    return dict(exe=str(exe), args=plan.args)


def install(root, plan, builds, stop, progress):
    deadline = time.monotonic() + 900

    def check():
        if stop.is_set():
            raise InterruptedError()
        if time.monotonic() > deadline:
            raise ValueError("Emulator setup timed out. Retry the download.")

    check()
    name = plan.component
    portable = builds.get("portable", {}).get(name)
    if not plan.dolphin and not portable and (name not in builds["cores"] or not re.fullmatch("[a-z0-9_]+", name)):
        raise ValueError("Unknown core.")
    if not plan.dolphin and not portable and not Path(TAR).is_file():
        raise ValueError("Install libarchive-tools for RetroArch downloads, then retry.")
    if plan.reuse and not x64(plan.reuse):
        raise ValueError("RetroArch changed. Scan again.")
    directory(root)
    marker = root / ".vibehubignore"
    if not marker.exists():
        marker.touch(exist_ok=False)
    exe = Path(plan.reuse) if plan.reuse else app(root, plan.dolphin)
    target = core(root, name)
    extracted = None
    with tempfile.TemporaryDirectory(dir=root, prefix=".stage-") as tmp:
        stage = Path(tmp)
        if portable:
            return install_program(root, plan, portable, stage, check, progress)
        if not plan.dolphin:
            directory(target.parent)
            wanted = builds["cores"][name]["sha256"]
            if plan.local or target.exists():
                if not matches(target, wanted):
                    raise ValueError("The local core changed. Scan again.")
            else:
                bundle = cache(root)
                if not matches(bundle, builds["bundle"]["sha256"]):
                    if plan.cached:
                        bundle.unlink(missing_ok=True)
                        raise ValueError("Cached core pack failed verification. Rescan and retry.")
                    archive = stage / "cores.7z"
                    fetch(STABLE + "RetroArch_cores.7z", builds["bundle"], archive, check, progress)
                    archive.replace(bundle)
                progress("Extracting " + builds["cores"][name]["name"] + "…")
                scratch = stage / "selected"
                scratch.mkdir()
                extract(bundle, scratch, check, MEMBER + target.name)
                extracted = scratch / MEMBER / target.name
                if not matches(extracted, wanted):
                    raise ValueError("Extracted core failed verification.")
        pkg = builds["dolphin" if plan.dolphin else "retroarch"]
        if not plan.reuse and not matches(exe, pkg["exe"]):
            if exe.parent.exists():
                raise ValueError("Emulator folder already exists. Rescan or choose a program manually.")
            if plan.dolphin:
                src = stage / "standalone"
                src.mkdir()
                fetch(DOLPHIN, pkg, src / exe.name, check, progress)
            else:
                archive = stage / "app.7z"
                fetch(STABLE + "RetroArch.7z", pkg, archive, check, progress)
                progress("Unpacking RetroArch…")
                extract(archive, stage, check)
                src = stage / RA
            if not matches(src / exe.name, pkg["exe"]):
                raise ValueError("Emulator failed verification.")
            (src / exe.name).chmod(0o700)
            check()
            src.rename(exe.parent)
        check()
        if extracted:
            target.hardlink_to(extracted)
        if not x64(exe) or not plan.dolphin and not matches(target, wanted):
            raise ValueError("Emulator changed. Scan again.")
        args = '-b -e "{rom}"' if plan.dolphin else "-L " + shlex.quote(str(target)) + ' "{rom}"'
        return dict(exe=str(exe), args=args)
