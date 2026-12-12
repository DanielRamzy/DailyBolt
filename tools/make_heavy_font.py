"""Generates src/Fonts/DotGothic16-Heavy.ttf from DotGothic16-Regular.ttf. Pure stdlib.

DotGothic16 has no bold cut, so Windows fakes one and strokes stay about one dot wide. This draws every
glyph twice, the copy shifted right, which is how pixel fonts are emboldened. Letter size and line
height don't change, and letters sit as far apart as with the faked bold. The result is a Modified Version under the same licence (SIL OFL 1.1, OFL.txt).
"""
import os
import struct

SHIFT = 62       # font units: one dot (1000 units per em / 16 dots)
DENSE = "mwMW@#%&"  # one-dot gaps that a whole dot would close: these get half
SPACING = 24     # extra room after each letter, about what the faked bold adds
FAMILY = "DotGothic16 Heavy"
FONTS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "src", "Fonts")


def u16(b, o): return struct.unpack_from(">H", b, o)[0]
def i16(b, o): return struct.unpack_from(">h", b, o)[0]


def points(g, n):
    """(contour end points, [(on curve, x, y)]) of a simple glyph with n contours."""
    ends = [u16(g, 10 + 2 * i) for i in range(n)]
    o = 10 + 2 * n
    o += 2 + u16(g, o)  # hinting instructions: dropped, they address the old point numbers
    count, flags = ends[-1] + 1, []
    while len(flags) < count:
        f = g[o]; o += 1
        flags.append(f)
        if f & 8:
            flags += [f] * g[o]; o += 1
    axes = []
    for short, same in ((2, 16), (4, 32)):
        v, out = 0, []
        for f in flags:
            if f & short:
                v += g[o] if f & same else -g[o]; o += 1
            elif not f & same:
                v += i16(g, o); o += 2
            out.append(v)
        axes.append(out)
    return ends, [(f & 1, x, y) for f, x, y in zip(flags, *axes)]


def embolden(g, shift):
    n = i16(g, 0) if g else 0
    if n <= 0:
        return g  # empty, or a composite: its parts are already heavier
    ends, pts = points(g, n)
    count = len(pts)
    ends += [e + count for e in ends]
    pts += [(f, x + shift, y) for f, x, y in pts]
    xs, ys = [p[1] for p in pts], [p[2] for p in pts]
    out = struct.pack(">5h", 2 * n, min(xs), min(ys), max(xs), max(ys))
    out += struct.pack(">%dH" % len(ends), *ends) + struct.pack(">H", 0)
    flags, data = [], [b"", b""]
    for i, (on, _, _) in enumerate(pts):
        f = on | (64 if i == 0 else 0)  # 64: contours overlap
        for axis, vals, short, same in ((0, xs, 2, 16), (1, ys, 4, 32)):
            d = vals[i] - (vals[i - 1] if i else 0)
            if d == 0:
                f |= same
            elif abs(d) < 256:
                f |= short | (same if d > 0 else 0)
                data[axis] += bytes([abs(d)])
            else:
                data[axis] += struct.pack(">h", d)
        flags.append(f)
    out += bytes(flags) + data[0] + data[1]
    return out + b"\0" * (-len(out) % 4)


def glyph_of(cmap, ch):
    """Glyph index of a character, from a format 4 (basic Unicode) subtable."""
    for i in range(u16(cmap, 2)):
        o = struct.unpack_from(">I", cmap, 8 + 8 * i)[0]
        if u16(cmap, o) != 4:
            continue
        n = u16(cmap, o + 6)  # segment count x 2
        for s in range(0, n, 2):
            end, start = u16(cmap, o + 14 + s), u16(cmap, o + 16 + n + s)
            if start <= ord(ch) <= end:
                at = o + 16 + 3 * n + s
                if u16(cmap, at) == 0:
                    return (ord(ch) + u16(cmap, o + 16 + 2 * n + s)) & 0xFFFF
                return u16(cmap, at + u16(cmap, at) + 2 * (ord(ch) - start))
    raise ValueError("no glyph for " + ch)


def name_table(old):
    """The old names, with the family and style renamed."""
    n, so = u16(old, 2), u16(old, 4)
    new = {1: FAMILY, 2: "Bold", 3: FAMILY + " 1.0", 4: FAMILY, 6: "DotGothic16-Heavy"}
    recs, data = b"", b""
    for i in range(n):
        p, e, lang, nid, l, o = struct.unpack_from(">6H", old, 6 + 12 * i)
        if nid in (16, 17, 21, 22):
            continue
        s = old[so + o:so + o + l]
        if nid in new:
            s = new[nid].encode("utf-16-be" if p != 1 else "latin-1")
        recs += struct.pack(">6H", p, e, lang, nid, len(s), len(data))
        data += s
    return struct.pack(">3H", 0, len(recs) // 12, 6 + len(recs)) + recs + data


def checksum(b):
    b += b"\0" * (-len(b) % 4)
    return sum(struct.unpack(">%dI" % (len(b) // 4), b)) & 0xFFFFFFFF


def main():
    src = open(os.path.join(FONTS, "DotGothic16-Regular.ttf"), "rb").read()
    t = {}
    for i in range(u16(src, 4)):
        tag, _, off, ln = struct.unpack_from(">4s3I", src, 12 + 16 * i)
        t[tag] = src[off:off + ln]

    count, wide = u16(t[b"maxp"], 4), i16(t[b"head"], 50)
    loca = struct.unpack(">%d%s" % (count + 1, "I" if wide else "H"), t[b"loca"])
    if not wide:
        loca = [2 * v for v in loca]
    dense = {glyph_of(t[b"cmap"], ch) for ch in DENSE}
    glyphs = [embolden(t[b"glyf"][a:b], SHIFT // 2 if i in dense else SHIFT) for i, (a, b) in enumerate(zip(loca, loca[1:]))]
    offs = [0]
    for g in glyphs:
        offs.append(offs[-1] + len(g))
    t[b"glyf"] = b"".join(glyphs)
    t[b"loca"] = struct.pack(">%dI" % len(offs), *offs)

    hmtx, metrics = bytearray(t[b"hmtx"]), u16(t[b"hhea"], 34)
    for i in range(metrics):
        if u16(hmtx, 4 * i):
            struct.pack_into(">H", hmtx, 4 * i, u16(hmtx, 4 * i) + SPACING)
    hhea = bytearray(t[b"hhea"])
    struct.pack_into(">H", hhea, 10, u16(hhea, 10) + SPACING)  # widest advance

    head = bytearray(t[b"head"])
    struct.pack_into(">I", head, 8, 0)                       # checksum, filled in below
    struct.pack_into(">h", head, 40, i16(head, 40) + SHIFT)  # xMax
    struct.pack_into(">H", head, 44, 1)                      # macStyle: bold
    struct.pack_into(">h", head, 50, 1)                      # long loca
    maxp = bytearray(t[b"maxp"])
    for o in (6, 8, 10, 12):                                 # most points and contours, plain and composite
        struct.pack_into(">H", maxp, o, 2 * u16(maxp, o))
    os2 = bytearray(t[b"OS/2"])
    struct.pack_into(">H", os2, 4, 700)                      # weight class
    struct.pack_into(">H", os2, 62, (u16(os2, 62) & ~0x40) | 0x20)
    t.update({b"head": head, b"hhea": hhea, b"hmtx": hmtx, b"maxp": maxp, b"OS/2": os2, b"name": name_table(t[b"name"])})

    tags = sorted(t)
    power = len(bin(len(tags))) - 3
    out = struct.pack(">I4H", 0x00010000, len(tags), 16 << power, power, 16 * len(tags) - (16 << power))
    off, body = 12 + 16 * len(tags), b""
    for tag in tags:
        data = bytes(t[tag])
        out += struct.pack(">4s3I", tag, checksum(data), off + len(body), len(data))
        if tag == b"head":
            at = off + len(body) + 8
        body += data + b"\0" * (-len(data) % 4)
    font = bytearray(out + body)
    struct.pack_into(">I", font, at, (0xB1B0AFBA - checksum(bytes(font))) & 0xFFFFFFFF)
    path = os.path.join(FONTS, "DotGothic16-Heavy.ttf")
    open(path, "wb").write(font)
    print("wrote", os.path.normpath(path), len(font), "bytes,", count, "glyphs")


if __name__ == "__main__":
    main()
