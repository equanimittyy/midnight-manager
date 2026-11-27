"""Writes MidnightManager/app.ico: the crescent-on-gradient mark that MoonGlyph.cs draws at run time.

The proportions below must match MoonGlyph.cs. Pure standard library, so it runs anywhere Python 3 does:

    python3 src/tools/make_icon.py
"""

import struct
import zlib
from pathlib import Path

CORNER = 0.26
MOON = (0.47, 0.53, 0.28)
BITE = (0.60, 0.40, 0.24)
INDIGO = (99, 102, 241)
VIOLET = (168, 85, 247)
SIZES = (16, 24, 32, 48, 256)
SAMPLES = 4


def inside_rounded(x, y, size):
    r = CORNER * size
    cx = min(max(x, r), size - r)
    cy = min(max(y, r), size - r)
    return (x - cx) ** 2 + (y - cy) ** 2 <= r * r


def inside_circle(x, y, size, circle):
    cx, cy, r = (v * size for v in circle)
    return (x - cx) ** 2 + (y - cy) ** 2 <= r * r


def render(size):
    """Returns rows of straight-alpha RGBA pixels, top row first."""
    rows = []
    step = 1 / SAMPLES
    for py in range(size):
        row = []
        for px in range(size):
            tile = moon = 0
            for sy in range(SAMPLES):
                for sx in range(SAMPLES):
                    x, y = px + (sx + 0.5) * step, py + (sy + 0.5) * step
                    if inside_rounded(x, y, size):
                        tile += 1
                        if inside_circle(x, y, size, MOON) and not inside_circle(x, y, size, BITE):
                            moon += 1
            total = SAMPLES * SAMPLES
            if tile == 0:
                row.append((0, 0, 0, 0))
                continue
            t = (px + py) / (2 * size)
            base = [a + (b - a) * t for a, b in zip(INDIGO, VIOLET)]
            white = moon / tile
            rgb = [round(c + (255 - c) * white) for c in base]
            row.append((*rgb, round(255 * tile / total)))
        rows.append(row)
    return rows


def png(rows):
    size = len(rows)
    raw = b"".join(b"\0" + bytes(v for pixel in row for v in pixel) for row in rows)

    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))

    header = struct.pack(">IIBBBBB", size, size, 8, 6, 0, 0, 0)
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header) + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b"")


def dib(rows):
    """Small icon frames as classic bitmaps: some older Windows icon readers reject PNG frames below 256 px."""
    size = len(rows)
    header = struct.pack("<IiiHHIIiiII", 40, size, size * 2, 1, 32, 0, 0, 0, 0, 0, 0)
    pixels = b"".join(bytes((b, g, r, a)) for row in reversed(rows) for (r, g, b, a) in row)
    mask_row = ((size + 31) // 32) * 4
    return header + pixels + b"\0" * (mask_row * size)


def main():
    frames = [(size, png(render(size)) if size >= 256 else dib(render(size))) for size in SIZES]
    out = struct.pack("<HHH", 0, 1, len(frames))
    offset = 6 + 16 * len(frames)
    for size, data in frames:
        dim = 0 if size >= 256 else size
        out += struct.pack("<BBBBHHII", dim, dim, 0, 0, 1, 32, len(data), offset)
        offset += len(data)
    out += b"".join(data for _, data in frames)
    target = Path(__file__).resolve().parent.parent / "MidnightManager" / "app.ico"
    target.write_bytes(out)
    print(f"wrote {target} ({len(out)} bytes)")


if __name__ == "__main__":
    main()
