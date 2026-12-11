"""Generates src/Dailybolt.ico: the dot as pixel art (dark coin, white rim, gold bolt). Pure stdlib, no Pillow.

Two hand-made art grids, scaled up by whole numbers with hard edges, like every sprite in the app:
16 art pixels for 16/32/64/128/256 px, and 24 for 24/48 px.
"""
import os
import struct
import zlib

INK = (0x0A, 0x0B, 0x0E)     # outline (window N0)
BODY = (0x1E, 0x20, 0x28)    # coin body (slate N2)
RIM = (0xF4, 0xF4, 0xFF)     # White0
PAL = {"H": (0xFF, 0xF6, 0xB0), "Y": (0xFF, 0xC0, 0x20), "D": (0xD8, 0x90, 0x00)}

# The app's "bolt" sprite (Pixel.cs) for the 24 grid; its outline (O) gives way to the hard shade.
BOLT24 = [".....OOOOOO.", "....OHYYYYO.", "....OHYYYO..", "...OHYYYO...", "...OHYYO....", "..OHYYYOOOOO", "..OHYYYYYYYO",
          ".OOOOOYYYYO.", ".....OYYYO..", "....OYYDO...", "....OYDO....", "...OYDO.....", "...ODO......", "...OO......."]
# A cleaner cut of the same bolt for the 16 grid.
BOLT16 = ["...HYYY", "..HYYY.", ".HYYY..", "HYYYYYY", "...YYD.", "..YYD..", "..YD...", ".YD....", ".D....."]


def grid(n, bolt):
    """n x n art pixels: None = transparent, else an RGB tuple."""
    c = n / 2.0
    px = [[None] * n for _ in range(n)]
    for y in range(n):
        for x in range(n):
            d = (x + 0.5 - c) ** 2 + (y + 0.5 - c) ** 2
            for inset, col in ((0, INK), (1, RIM), (2, BODY)):  # same circle test as the dot's CircleMask
                if d <= (c - inset) ** 2 + 0.5:
                    px[y][x] = col
    h, w = len(bolt), len(bolt[0])
    oy, ox = (n - h) // 2, (n - w) // 2
    lit = [(oy + j, ox + i, PAL[ch]) for j, row in enumerate(bolt) for i, ch in enumerate(row) if ch not in ".O"]
    for y, x, _ in lit:  # the app's hard shade: one art pixel down-right, on the coin only
        if px[y + 1][x + 1] == BODY:
            px[y + 1][x + 1] = INK
    for y, x, col in lit:
        px[y][x] = col
    return px


def png(art, scale):
    size = len(art) * scale
    rows = []
    for y in range(size):
        row = bytearray([0])  # PNG filter: none
        for x in range(size):
            col = art[y // scale][x // scale]
            row += bytes((0, 0, 0, 0)) if col is None else bytes(col + (255,))
        rows.append(bytes(row))

    def chunk(tag, data):
        body = tag + data
        return struct.pack(">I", len(data)) + body + struct.pack(">I", zlib.crc32(body) & 0xFFFFFFFF)

    return size, (b"\x89PNG\r\n\x1a\n"
                  + chunk(b"IHDR", struct.pack(">IIBBBBB", size, size, 8, 6, 0, 0, 0))
                  + chunk(b"IDAT", zlib.compress(b"".join(rows), 9))
                  + chunk(b"IEND", b""))


def main():
    a16, a24 = grid(16, BOLT16), grid(24, BOLT24)
    images = [png(a16, 1), png(a24, 1), png(a16, 2), png(a24, 2), png(a16, 4), png(a16, 8), png(a16, 16)]
    header = struct.pack("<HHH", 0, 1, len(images))
    offset = 6 + 16 * len(images)
    entries = b""
    for s, data in images:
        dim = 0 if s >= 256 else s
        entries += struct.pack("<BBBBHHII", dim, dim, 0, 0, 1, 32, len(data), offset)
        offset += len(data)
    out = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "src", "Dailybolt.ico")
    with open(out, "wb") as f:
        f.write(header + entries + b"".join(d for _, d in images))
    preview = os.environ.get("ICON_PREVIEW")  # a folder: also save each size as a PNG to look at
    for s, d in images if preview else []:
        with open(os.path.join(preview, "icon-%d.png" % s), "wb") as f:
            f.write(d)
    print("wrote", os.path.normpath(out))


if __name__ == "__main__":
    main()
