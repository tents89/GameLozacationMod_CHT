"""Rebuild the 1-bit Nightgazer subset without game assets or Windows."""
import argparse
import hashlib
import struct
from pathlib import Path

from fontTools.ttLib import TTFont

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "Nightgazer12.ttf"
TARGET = ROOT / "assets" / "Nightgazer12.bin"
SIZE = 12

# The original U+555F bitmap shows 啓 (口 underneath). In 啟, 口 belongs
# below 戶 on the left and 攵 extends down the entire right side.
OVERRIDES = {
    "啟": (
        "............",
        "....##.#....",
        ".###...#....",
        ".#.....####.",
        ".####.##.#..",
        ".#..#..#.#..",
        ".####..#.#..",
        ".#.....#.#..",
        "#.####.#.#..",
        "#.#..#..#...",
        "..#..#.#.#..",
        "..#####...#.",
    ),
}


def pack_override(rows):
    if len(rows) != SIZE or any(len(row) != SIZE or set(row) - {".", "#"} for row in rows):
        raise ValueError("Expected 12 rows of 12 pixels")
    bits = sum(1 << i for i, pixel in enumerate("".join(rows)) if pixel == "#")
    return bits.to_bytes(18, "little")


def include(code):
    return (0x3400 <= code <= 0x9FFF or 0xF900 <= code <= 0xFAFF
            or 0x3001 <= code <= 0x303F or 0xFF01 <= code <= 0xFF60
            or code == 0x2026)


def bitmap(glyf, name):
    # Two font units per pixel. Toggle pixels left of each vertical edge
    # to fill orthogonal contours, including holes, without antialiasing.
    glyph = glyf[name]
    coords, ends, flags = glyph.getCoordinates(glyf)
    if not coords or any(not flag & 1 for flag in flags):
        raise ValueError(f"{name}: expected straight outlines")
    if any(x % 2 or y % 2 for x, y in coords):
        raise ValueError(f"{name}: off the pixel grid")
    # 邲 and 骁 extend one pixel outside the em box. Shift without cropping.
    dx = max(0, -glyph.xMin // 2)
    dy = max(0, (-2 - glyph.yMin) // 2)
    points = [(x // 2 + dx, 11 - y // 2 - dy) for x, y in coords]
    if any(not (0 <= x <= SIZE and 0 <= y <= SIZE) for x, y in points):
        raise ValueError(f"{name}: outline exceeds 12x12")
    rows = [0] * SIZE
    start = 0
    for end in ends:
        contour = points[start:end + 1]
        start = end + 1
        for (x, y), (x2, y2) in zip(contour, contour[1:] + contour[:1]):
            if y == y2:
                continue
            if x != x2:
                raise ValueError(f"{name}: diagonal edge")
            for row in range(min(y, y2), max(y, y2)):
                rows[row] ^= (1 << x) - 1
    if not any(rows):
        raise ValueError(f"{name}: empty glyph")
    bits = sum(row << (i * SIZE) for i, row in enumerate(rows))
    return bits.to_bytes(18, "little")


def build():
    with TTFont(SOURCE) as font:
        if font["head"].unitsPerEm != 24:
            raise ValueError("Expected the 24-unit Nightgazer 12 font")
        cmap = font.getBestCmap()
        codes = sorted(c for c in cmap if include(c))
        data = bytearray(struct.pack("<4sHH", b"NG12", 1, len(codes)))
        for c in codes:
            data.extend(struct.pack("<H", c))
            rows = OVERRIDES.get(chr(c))
            data.extend(pack_override(rows) if rows else bitmap(font["glyf"], cmap[c]))
    print(f"{len(codes)} glyphs, {len(data)} bytes, SHA256 {hashlib.sha256(data).hexdigest()}")
    return data


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="Compare without writing")
    args = parser.parse_args()
    data = build()
    if args.check:
        if TARGET.read_bytes() != data:
            raise SystemExit("Bitmap differs from the source font and overrides")
    else:
        TARGET.parent.mkdir(parents=True, exist_ok=True)
        TARGET.write_bytes(data)
