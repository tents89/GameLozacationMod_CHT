"""Extract 12x12 monochrome outlines for the NGUI font atlas."""
import argparse
import hashlib
import struct
from pathlib import Path

from fontTools.ttLib import TTFont

ROOT = Path(__file__).resolve().parents[1]
SIZE = 12

# The original U+555F bitmap shows 啓 (口 underneath). In 啟, 口 belongs
# below 戶 on the left and 攵 extends down the entire right side.
OVERRIDES = {
    # Nightgazer has 鳊 but lacks 鯿. Keep the 魚 radical in the fish names.
    "鯿": (
        "............",
        ".#......#...",
        ".###..######",
        "#..#..#....#",
        "#####.######",
        "#.#.#.#.....",
        "#####.######",
        "#.#.##.#.#.#",
        "#####.######",
        ".#.#.#.#.#.#",
        "#.#.##.#.#.#",
        "#.#.##....##",
    ),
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


def bitmap(glyf, name, step):
    # Toggle pixels left of each vertical edge
    # to fill orthogonal contours, including holes, without antialiasing.
    glyph = glyf[name]
    coords, ends, flags = glyph.getCoordinates(glyf)
    if not coords or any(not flag & 1 for flag in flags):
        raise ValueError(f"{name}: expected straight outlines")
    if any(x % step or y % step for x, y in coords):
        raise ValueError(f"{name}: off the pixel grid")
    # 邲 and 骁 extend one pixel outside the em box. Shift without cropping.
    dx = max(0, -glyph.xMin // step)
    dy = max(0, (-step - glyph.yMin) // step)
    points = [(x // step + dx, 11 - y // step - dy) for x, y in coords]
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


def build(wenquanyi=False):
    source = ROOT / ("WenQuanYi.Bitmap.Song.12px.ttf" if wenquanyi else "Nightgazer12.ttf")
    # WenQuanYi uses a 1500-unit em, but the 12-pixel CJK advance is 1200.
    step = 100 if wenquanyi else 2
    overrides = {} if wenquanyi else OVERRIDES
    with TTFont(source) as font:
        if font["head"].unitsPerEm != (1500 if wenquanyi else 24):
            raise ValueError(f"Unexpected em size for {source.name}")
        cmap = font.getBestCmap()
        codes = sorted({c for c in cmap if include(c)} | {ord(c) for c in overrides})
        data = bytearray(struct.pack("<4sHH", b"NG12", 1, len(codes)))
        for c in codes:
            data.extend(struct.pack("<H", c))
            if wenquanyi and font["hmtx"][cmap[c]][0] != SIZE * step:
                raise ValueError(f"Unexpected advance for U+{c:04X}")
            rows = overrides.get(chr(c))
            data.extend(pack_override(rows) if rows else bitmap(font["glyf"], cmap[c], step))
    print(f"{len(codes)} glyphs, {len(data)} bytes, SHA256 {hashlib.sha256(data).hexdigest()}")
    return data


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--wenquanyi", action="store_true", help="Use WenQuanYi Bitmap Song 12px")
    parser.add_argument("--check", action="store_true", help="Compare without writing")
    args = parser.parse_args()
    target = ROOT / "assets" / ("WenQuanYi12.bin" if args.wenquanyi else "Nightgazer12.bin")
    data = build(args.wenquanyi)
    if args.check:
        if target.read_bytes() != data:
            raise SystemExit("Bitmap differs from the source font and overrides")
    else:
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(data)
