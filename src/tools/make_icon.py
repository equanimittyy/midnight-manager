"""Writes MidnightManager/app.ico: the crescent-and-M mark that MoonGlyph.cs draws at run time.

The shapes and colours below must match MoonGlyph.cs. Pure standard library, so it runs anywhere Python 3 does:

    python3 src/tools/make_icon.py
"""

import math
import struct
import zlib
from pathlib import Path

CORNER = 0.26
MOON = (0.47, 0.53, 0.28)
BITE = (0.60, 0.40, 0.24)
GAP = 0.02
TILE = (27, 31, 34)
MOON_COLOUR = (222, 240, 251)
LETTER_COLOUR = (234, 196, 108)
SIZES = (16, 24, 32, 48, 256)
CURVE_STEPS = 8

# Cinzel Bold "M" (SIL Open Font License) in tile units: a start point, then (x, y) lines and (cx, cy, x, y) quadratic curves.
LETTER = [
    (0.3460, 0.3500), (0.3504, 0.3500), (0.5029, 0.6001), (0.6486, 0.3500),
    (0.6530, 0.3500), (0.6947, 0.6644), (0.6972, 0.6791, 0.7075, 0.6872), (0.7178, 0.6953, 0.7305, 0.6953),
    (0.7384, 0.6953), (0.7384, 0.7002), (0.5912, 0.7002), (0.5912, 0.6958),
    (0.5986, 0.6958), (0.6064, 0.6958, 0.6121, 0.6892), (0.6177, 0.6825, 0.6177, 0.6747), (0.6177, 0.6727),
    (0.5986, 0.4971), (0.5069, 0.6560), (0.5022, 0.6646), (0.4975, 0.6732, 0.4926, 0.6857),
    (0.4877, 0.6982, 0.4877, 0.7100), (0.4828, 0.7100), (0.3568, 0.4981), (0.3377, 0.6722),
    (0.3377, 0.6747), (0.3377, 0.6825, 0.3431, 0.6892), (0.3484, 0.6958, 0.3568, 0.6958), (0.3646, 0.6958),
    (0.3646, 0.7002), (0.2616, 0.7002), (0.2616, 0.6953), (0.2656, 0.6953),
    (0.2695, 0.6953), (0.2827, 0.6953, 0.2930, 0.6872), (0.3033, 0.6791, 0.3053, 0.6644), (0.3460, 0.3500),
]


def letter_edges():
    points = [LETTER[0]]
    for step in LETTER[1:]:
        if len(step) == 2:
            points.append(step)
            continue
        (ax, ay), (cx, cy, bx, by) = points[-1], step
        for k in range(1, CURVE_STEPS + 1):
            t = k / CURVE_STEPS
            points.append(((1 - t) ** 2 * ax + 2 * (1 - t) * t * cx + t * t * bx, (1 - t) ** 2 * ay + 2 * (1 - t) * t * cy + t * t * by))
    return list(zip(points, points[1:]))


def sd_tile(x, y):
    r = CORNER
    qx, qy = abs(x - 0.5) - (0.5 - r), abs(y - 0.5) - (0.5 - r)
    return math.hypot(max(qx, 0), max(qy, 0)) + min(max(qx, qy), 0) - r


def sd_crescent(x, y):
    moon = math.hypot(x - MOON[0], y - MOON[1]) - MOON[2]
    bite = math.hypot(x - BITE[0], y - BITE[1]) - BITE[2]
    return max(moon, -bite)


def sd_letter(x, y, edges):
    """Signed distance to the outline; the sign comes from the non-zero winding rule, as TrueType fills."""
    d, winding = math.inf, 0
    for (ax, ay), (bx, by) in edges:
        vx, vy, wx, wy = bx - ax, by - ay, x - ax, y - ay
        t = min(max((wx * vx + wy * vy) / (vx * vx + vy * vy), 0), 1)
        d = min(d, math.hypot(wx - vx * t, wy - vy * t))
        cross = vx * wy - vy * wx
        if ay <= y < by and cross > 0:
            winding += 1
        elif by <= y < ay and cross < 0:
            winding -= 1
    return -d if winding else d


def coverage(distance, pixel):
    return min(max(0.5 - distance / pixel, 0), 1)


def mix(a, b, t):
    return [x + (y - x) * t for x, y in zip(a, b)]


def render(size):
    """Returns rows of straight-alpha RGBA pixels, top row first."""
    edges = letter_edges()
    pixel = 1 / size
    rows = []
    for py in range(size):
        y = (py + 0.5) * pixel
        row = []
        for px in range(size):
            x = (px + 0.5) * pixel
            tile = coverage(sd_tile(x, y), pixel)
            if tile == 0:
                row.append((0, 0, 0, 0))
                continue
            letter = sd_letter(x, y, edges)
            moon = coverage(max(sd_crescent(x, y), GAP - letter), pixel)
            rgb = mix(mix(TILE, MOON_COLOUR, moon), LETTER_COLOUR, coverage(letter, pixel))
            row.append((*(round(c) for c in rgb), round(255 * tile)))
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
