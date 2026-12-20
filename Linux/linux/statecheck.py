"""Structural check on the staged handoff copy. Only the core can verify its MEM payload."""

import os
from pathlib import Path
import struct
import zlib


MAX_STATE = 256 * 1024 * 1024
MAX_CHUNK = 4 * 1024 * 1024


def _chunks(file, length):
    packed = file.read(8) == b"#RZIPv\x01#"
    if packed:
        chunk, total = struct.unpack("<IQ", file.read(12))
    else:
        file.seek(0)
        chunk, total = 128 * 1024, length
    if not (
        0 < chunk <= MAX_CHUNK and 32 <= total <= MAX_STATE and total % 8 == 0 and total <= chunk * 65536
    ):
        raise ValueError
    for offset in range(0, total, chunk):
        n = min(chunk, total - offset)
        if packed:
            (size,) = struct.unpack("<I", file.read(4))
            if not 0 < size <= 2 * chunk:
                raise ValueError
            data = file.read(size)
            if len(data) != size:
                raise ValueError
            z = zlib.decompressobj()
            raw = z.decompress(data, n + 1)
            if not z.eof or z.unused_data or z.unconsumed_tail:
                raise ValueError
        else:
            raw = file.read(n)
        if len(raw) != n:
            raise ValueError
        yield memoryview(raw)
    if file.read(1):
        raise ValueError


def _check(chunks):
    part = memoryview(b"")

    # A header may straddle chunks. Skip large core data without buffering it.
    def take(count, skip=False):
        nonlocal part
        out = bytearray()
        while count:
            if not part:
                part = next(chunks)
            n = min(count, len(part))
            if not skip:
                out.extend(part[:n])
            part = part[n:]
            count -= n
        return out

    if take(8) != b"RASTATE\x01":
        return False
    mem = False
    for _ in range(1024):
        tag, size = struct.unpack("<4sI", take(8))
        if tag == b"END ":
            return mem and size == 0 and not part and next(chunks, None) is None
        if not 0 < size <= MAX_STATE:
            return False
        if tag == b"MEM ":
            if mem:
                return False
            mem = True
        elif tag not in (b"RPLY", b"ACHV", b"CONS", b"LINK"):
            return False
        take(size, skip=True)
        if any(take(-size & 7)):
            return False
    return False


def valid(path) -> bool:
    try:
        path = Path(path)
        if path.is_symlink() or not path.is_file():
            return False
        with path.open("rb") as file:
            length = os.fstat(file.fileno()).st_size
            return 24 <= length <= MAX_STATE and _check(_chunks(file, length))
    except (OSError, ValueError, TypeError, StopIteration, struct.error, zlib.error):
        return False
