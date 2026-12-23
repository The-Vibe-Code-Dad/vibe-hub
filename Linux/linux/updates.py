"""Stable releases only. The web view can confirm a version, never a URL."""

import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import sys
import tarfile
import tempfile
import time
from urllib.error import HTTPError
from urllib.parse import urlsplit
from urllib.request import build_opener, HTTPRedirectHandler, Request

REPO = "The-Vibe-Code-Dad/vibe-hub"
PAGE = "https://github.com/" + REPO + "/releases"
LATEST = "https://api.github.com/repos/" + REPO + "/releases/latest"
SYSTEM = Path("/usr/share/vibe-pc")


class ReleaseRedirect(HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        target = urlsplit(newurl)
        if (
            req.full_url == LATEST
            or target.scheme != "https"
            or target.netloc
            not in {"release-assets.githubusercontent.com", "objects.githubusercontent.com"}
        ):
            raise ValueError("Unexpected GitHub download location.")
        return super().redirect_request(req, fp, code, msg, headers, newurl)


def fetch(url):
    req = Request(url, headers={"User-Agent": "VibeHub"})
    return build_opener(ReleaseRedirect).open(req, timeout=20)


def parse(data, installed, debian):
    tag = data.get("tag_name", "")
    if (
        data.get("draft") is not False
        or data.get("prerelease") is not False
        or not re.fullmatch(r"v?[0-9]{1,6}\.[0-9]{1,6}\.[0-9]{1,6}", tag)
    ):
        raise ValueError("GitHub did not return a stable VibeHub release.")
    version = tag.removeprefix("v")
    numbers = tuple(map(int, version.split(".")))
    if ".".join(map(str, numbers)) != version:
        raise ValueError("Invalid release version.")
    if numbers <= tuple(map(int, installed.split("."))):
        return dict(latest=version, available=False), None
    name = f"VibeHub-{version}-Linux" + ("-all.deb" if debian else ".tar.gz")
    assets = [a for a in data.get("assets", []) if a.get("name") == name and a.get("state") == "uploaded"]
    if len(assets) != 1:
        raise ValueError(f"Version {version} has no matching Linux package yet. Check again later.")
    asset = assets[0]
    url = f"{PAGE}/download/{tag}/{name}"
    digest, size = asset.get("digest") or "", asset.get("size", 0)
    if (
        asset.get("browser_download_url") != url
        or not isinstance(size, int)
        or not 0 < size <= 268435456
        or not re.fullmatch("sha256:[a-fA-F0-9]{64}", digest)
    ):
        raise ValueError("GitHub could not verify the Linux package details. Check again later.")
    info = dict(
        latest=version,
        available=True,
        size=size,
        debian=debian,
        platform="Debian package" if debian else "Linux portable",
    )
    return info, (url, size, digest[7:].lower(), version, name)


def check(installed, debian):
    try:
        with fetch(LATEST) as response:
            raw = response.read(2097153)
            if len(raw) > 2097152:
                raise ValueError("Release information is too large.")
            return parse(json.loads(raw), installed, debian)
    except HTTPError as error:
        if error.code == 404:
            return dict(latest="", available=False), None
        if error.code in (403, 429):
            raise ValueError("GitHub is limiting requests. Try again later.") from error
        raise ValueError("Couldn’t check GitHub. Please try again later.") from error
    except OSError as error:
        raise ValueError("Couldn’t reach GitHub. Check your connection and try again.") from error


def notice(state, now, installed, debian):
    """Return the next poll time and an optional notice, never an install offer."""
    due = state.get("next", 0)
    if isinstance(due, int) and now < due <= now + 86400:
        return due, ""
    try:
        info, _ = check(installed, debian)
    except (OSError, ValueError, TypeError, KeyError, AttributeError):
        return now + 3600, ""
    latest = info["latest"] if info["available"] else ""
    return now + 86400, latest if latest != state.get("shown") else ""


def download(offer, dest, progress):
    url, size, digest, _, _ = offer
    checksum = hashlib.sha256()
    deadline = time.monotonic() + 300
    received = percent = 0
    with fetch(url) as stream, dest.open("xb") as output:
        while chunk := stream.read(81920):
            received += len(chunk)
            if received > size or time.monotonic() > deadline:
                raise ValueError("Unexpected download size or timeout.")
            output.write(chunk)
            checksum.update(chunk)
            if 100 * received // size != percent:
                percent = 100 * received // size
                progress(percent)
    if received != size or checksum.hexdigest() != digest:
        raise ValueError("The download failed verification. Please try again.")


def unpack(package, staging, version):
    prefix = f"VibeHub-{version}-Linux/"
    required = {
        "VERSION",
        "vibehub",
        "vibepad",
        "linux/app.py",
        "linux/engine.py",
        "ui/hub.html",
        "ui/pad.html",
        "ui/hub.js",
        "ui/pad.js",
        "ui/system.js",
        "ui/emulators.json",
    }
    total = 0
    with tarfile.open(package, "r|gz") as archive:
        for i, item in enumerate(archive):
            if item.isdir():
                continue
            name = item.name.removeprefix(prefix)
            total += item.size
            if (
                name == item.name
                or not item.isfile()
                or i >= 2000
                or total > 512 * 1024 * 1024
                or item.size < 0
                or item.size > 128 * 1024 * 1024
                or not re.fullmatch(
                    r"VERSION|vibehub|vibepad|(?:CHANGELOG|README|GLOSSARY)\.md|"
                    r"linux/[\w.-]+\.(?:py|js|md|json|svg)|docs/(?:adr/)?[\w.-]+\.md|"
                    r"ui/(?:platforms/)?[\w.-]+\.(?:css|js|json|html|png|webp|woff2|txt|md|svg)",
                    name,
                )
            ):
                raise ValueError("Unexpected file in Linux package.")
            target = staging / name
            target.parent.mkdir(parents=True, exist_ok=True)
            with archive.extractfile(item) as source, target.open("xb") as output:
                shutil.copyfileobj(source, output)
            target.chmod(0o755 if name in ("vibehub", "vibepad", "linux/app.py") else 0o644)
            required.discard(name)
    if required or (staging / "VERSION").read_text().strip() != version:
        raise ValueError("The package is incomplete or has the wrong version.")


def replace_files(root, work, restart):
    changes = []
    staging = work / "new"
    try:
        for item in staging.rglob("*"):
            if item.is_dir():
                continue
            rel = item.relative_to(staging)
            dest = root / rel
            if any((root / part).is_symlink() for part in [rel, *rel.parents]):
                raise ValueError("A linked file or folder prevents this update.")
            dest.parent.mkdir(parents=True, exist_ok=True)
            previous = None
            if dest.exists():
                previous = work / "previous" / rel
                previous.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(dest, previous)
            item.replace(dest)
            changes.append((dest, previous))
        restart()
    except Exception:
        failures = []
        for dest, previous in reversed(changes):
            try:
                if previous is None:
                    dest.unlink()
                else:
                    previous.replace(dest)
            except OSError:
                failures.append(dest)
        if failures:
            raise OSError(f"Recovery needed. Previous files are in {work / 'previous'}.")
        raise


def install(offer, root, cache, progress, idle):
    version, name = offer[-2:]
    debian = root == SYSTEM
    base = cache if debian else root
    base.mkdir(parents=True, exist_ok=True)
    work = Path(tempfile.mkdtemp(dir=base, prefix=".vibe-update-"))
    package = work / name
    try:
        download(offer, package, progress)
        if debian:
            return package
        unpack(package, work / "new", version)
        package.unlink()
        idle()
        replace_files(
            root,
            work,
            lambda: os.execv(sys.executable, [sys.executable, str(root / "linux/app.py"), "--hub"]),
        )
    except Exception:
        if not (work / "previous").exists():
            shutil.rmtree(work, ignore_errors=True)
        raise
