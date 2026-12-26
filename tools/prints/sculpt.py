"""Heads for the portraits, sculpted out of distances: every feature is a ball or a rod that melts into its neighbours.

Lengths are centimetres. A head looks along +z, x is to its left, y up; the eyes are at y = 0. Nobody is modelled after a real person.
"""
import numpy as np

F = np.float32


def smin(a, b, k):
    h = np.maximum(k - np.abs(a - b), 0) / k
    return np.minimum(a, b) - h * h * k * F(.25)


def smax(a, b, k):
    h = np.maximum(k - np.abs(a - b), 0) / k
    return np.maximum(a, b) + h * h * k * F(.25)


def ball(p, c, r):
    """An egg with its half axes. Near enough to a distance for a march."""
    q = [(p[i] - F(c[i])) / F(r[i]) for i in range(3)]
    k0 = np.sqrt(q[0] ** 2 + q[1] ** 2 + q[2] ** 2)
    k1 = np.sqrt((q[0] / F(r[0])) ** 2 + (q[1] / F(r[1])) ** 2 + (q[2] / F(r[2])) ** 2)
    return k0 * (k0 - 1) / np.maximum(k1, F(1e-6))


def rod(p, a, b, ra, rb=None, flat=(1, 1, 1)):
    """A rod from one point to another that may get thinner. `flat` squeezes it along the axes."""
    rb = ra if rb is None else rb
    s = [F(1 / f) for f in flat]
    a, b = [a[i] * s[i] for i in range(3)], [b[i] * s[i] for i in range(3)]
    d = [F(b[i] - a[i]) for i in range(3)]
    q = [p[i] * s[i] - F(a[i]) for i in range(3)]
    h = np.clip((q[0] * d[0] + q[1] * d[1] + q[2] * d[2]) / F(max(d[0] ** 2 + d[1] ** 2 + d[2] ** 2, 1e-9)), 0, 1)
    return (np.sqrt((q[0] - h * d[0]) ** 2 + (q[1] - h * d[1]) ** 2 + (q[2] - h * d[2]) ** 2) - (F(ra) + h * F(rb - ra))) * F(min(flat))


def turned(p, yaw=0., pitch=0., roll=0., pivot=(0, 0, 0)):
    """The points as somebody sees them who has turned to the left, looks down and leans the head to the left."""
    x, y, z = p[0] - F(pivot[0]), p[1] - F(pivot[1]), p[2] - F(pivot[2])
    c, s = F(np.cos(yaw)), F(np.sin(yaw))
    x, z = c * x - s * z, s * x + c * z
    c, s = F(np.cos(pitch)), F(np.sin(pitch))
    y, z = c * y + s * z, -s * y + c * z
    c, s = F(np.cos(roll)), F(np.sin(roll))
    x, y = c * x + s * y, -s * x + c * y
    return x + F(pivot[0]), y + F(pivot[1]), z + F(pivot[2])


def outline(points, u, v):
    """The signed distance to a flat outline, below zero inside."""
    points = np.asarray(points, F)
    d = np.full(u.shape, 1e9, F)
    s = np.ones(u.shape, F)
    for i in range(len(points)):
        (ax, ay), (bx, by) = points[i], points[i - 1]
        ex, ey, wx, wy = bx - ax, by - ay, u - ax, v - ay
        t = np.clip((wx * ex + wy * ey) / (ex * ex + ey * ey), 0, 1)
        d = np.minimum(d, (wx - ex * t) ** 2 + (wy - ey * t) ** 2)
        c1, c2, c3 = v >= ay, v < by, ex * wy > ey * wx
        s = np.where((c1 & c2 & c3) | (~c1 & ~c2 & ~c3), -s, s)
    return s * np.sqrt(d)


def lens(x, y, wide, up, down):
    """The opening of an eye: two arcs that meet at the corners. Below zero inside."""
    def arc(high):
        r = (wide * wide + high * high) / (2 * high)
        return r, r - high
    ru, ou = arc(max(up, .05))
    rd, od = arc(max(down, .05))
    return np.maximum(np.sqrt(x * x + (y + F(ou)) ** 2) - F(ru), np.sqrt(x * x + (y - F(od)) ** 2) - F(rd))


def mouth(f):
    """How far the corners are apart and how high they are."""
    return 2.75 + .5 * f.mouth + .45 * max(f.smile, 0), .75 * f.smile


def opening(x, y, f):
    """The slit between the lids of an eye, seen from in front. Below zero inside."""
    big = 1.12 + .14 * f.eyes + (.12 if f.woman else 0)
    ex, ey = x - F(3.2), y + F(.02) - F(.05) * (x - F(3.2))
    laugh = max(f.smile, 0)
    return lens(ex, ey, 1.66 * big, max(.12, (.86 * big - .50 * max(f.lids, 0)) * (1 - .14 * laugh)), .54 * big * (1 - .35 * laugh)), ex, ey, big


class Face:
    """What makes a face: each from -1 to 1, 0 is nothing special."""
    NAMES = "long wide jaw chin cheeks nose hook tip ears brow eyes lids mouth lips smile neck heavy brows".split()

    def __init__(self, woman=False, age=.3, **more):
        self.woman, self.age = woman, age
        for name in self.NAMES:
            setattr(self, name, float(more.pop(name, 0)))
        assert not more, more


def skin(p, f):
    """The bare head. Returns the distance to the skin and to the eyeballs."""
    w = 1 + .07 * f.wide - (.055 if f.woman else 0)
    l = 1 + .075 * f.long - (.03 if f.woman else 0)
    x, y, z = np.abs(p[0]) / F(w), p[1] / F(l), p[2]
    q = (x, y, z)
    soft = 1.12 if f.woman else 1
    d = ball(q, (0, 3.4, -1.3), (7.3, 8.5, 9.4))
    d = smin(d, ball(q, (0, 4.6, 3.4), (5.9, 5.0, 4.9)), 2.5)
    d = smin(d, ball(q, (0, -2.6, 2.4), (5.7, 7.6, 6.0)), 3.0)
    # The jaw runs from below the ear to the chin.
    corner = 5.35 + .75 * f.jaw + .5 * max(f.heavy, 0) - (1.05 if f.woman else 0)
    d = smin(d, rod(q, (corner, -4.6 - .5 * f.jaw, .2), (1.9 + .4 * f.jaw, -9.9, 6.0), 1.7 + .25 * f.jaw, 1.55), 2.6 * soft)
    d = smin(d, ball(q, (0, -10.0 - .75 * f.chin, 6.7 + .55 * f.chin), (2.35 + .5 * f.jaw - (.5 if f.woman else 0), 1.65 + .15 * f.chin, 1.75)), 2.0 * soft)
    if f.heavy > .3:
        d = smin(d, ball(q, (0, -10.6, 2.6), (4.6, 2.2 + f.heavy, 4.2)), 2.5)
    # Cheekbones, and what is on them.
    d = smin(d, ball(q, (4.15, -2.7, 5.2), (2.2, 1.5, 2.1)), 2.0)
    full = 2.0 + .75 * f.cheeks + .3 * (f.smile > 0) * f.smile
    d = smin(d, ball(q, (3.7, -5.0 + .5 * max(f.smile, 0), 5.4), (full, full, full)), 2.4)
    if f.cheeks < 0:
        d = smax(d, -ball(q, (6.9 + .5 * f.cheeks, -6.0, 5.6), (2.0, 3.0, 3.0)), 3.2)
    d = smin(d, ball(q, (0, -6.9, 6.3), (3.1, 2.7, 2.65)), 1.8)
    ridge = .72 + .35 * f.brow - (.32 if f.woman else 0)
    d = smin(d, rod(q, (.7, 1.95, 8.05 + .4 * f.brow), (4.9, 2.35, 5.9), ridge + .1, ridge), 1.7)
    d = smin(d, ball(q, (0, 2.6, 7.4), (1.9, 1.9, 1.35)), 1.5)
    # The sockets, then eyes with their lids in them.
    d = smax(d, -ball(q, (3.25, -.10, 9.6), (2.2, 1.45, 1.75 - (.12 if f.woman else 0))), 1.5)
    slit, ex, ey, big = opening(x, y, f)
    ez = z - F(6.35)
    round_ = np.sqrt(ex ** 2 + (y + F(.05)) ** 2 + ez ** 2)
    lid = smax(round_ - F(1.98), -slit, .10)
    d = smin(d, np.maximum(lid, -ez), .55)
    if f.age > .55:
        # Bags under them.
        d = smin(d, rod(q, (2.2, -1.75, 7.5), (4.3, -1.55, 6.6), .32 * f.age), .5)
    # The nose.
    s = 1 + .30 * f.nose - (.13 if f.woman else 0)
    out = 10.35 + 1.25 * f.nose - (.5 if f.woman else 0)
    low = -4.0 - .55 * f.nose + .7 * f.tip
    d = smin(d, rod(q, (0, .9, 7.75), (0, -1.7, 9.0 + .55 * f.hook + .45 * f.nose), .72 * s, .80 * s), .9)
    d = smin(d, rod(q, (0, -1.7, 9.0 + .55 * f.hook + .45 * f.nose), (0, low, out), .80 * s, 1.05 * s), .7)
    d = smin(d, ball(q, (1.12 * s, low - .35, out - 1.65), (.78 * s, .72 * s, .98 * s)), .55)
    # The mouth: two lips that press on each other.
    wide, up = mouth(f)
    full = .30 + .12 * f.lips + (.10 if f.woman else 0)
    corner = (wide, -7.05 + up, 7.45 - .2 * abs(f.smile))
    d = smin(d, rod(q, (.5, -6.62, 8.62), corner, full, .14), .6)
    d = smin(d, rod(q, (0, -7.62, 8.50), (wide - .45, -7.35 + up * .8, 7.55), full + .16, .16), .6)
    # A groove from the wing of the nose round the corner of the mouth.
    fold = .02 + .16 * f.age + .14 * max(f.smile, 0) + .05 * f.heavy
    d = smax(d, -rod(q, (2.0 * s, low - .1, 9.0), (wide + 1.0, -7.2 + up, 7.75), fold), .8)
    # The ears.
    big = 1 + .22 * f.ears - (.10 if f.woman else 0)
    e = (q[0] - F(.22) * (F(-1.0) - z) * F(.6), y, z)
    ear = ball(e, (7.35, -1.5, -.9), (.75, 2.75 * big, 1.75 * big))
    ear = smax(ear, -ball(e, (8.2, -1.15, -.45), (.85, 1.75 * big, .95 * big)), .5)
    d = smin(d, ear, .5)
    eye = round_ - F(1.78)
    return d * F(.9), eye


def bumps(p, size, seed=0):
    """Round lumps all over, 0 between them and 1 on top."""
    q = [p[i] / F(size) + F(seed * (1.7 + i)) for i in range(3)]
    q[0] = q[0] + F(.5) * (np.floor(q[1]) % 2)
    q[2] = q[2] + F(.5) * (np.floor(q[1]) % 2)
    d = sum((v - np.floor(v) - F(.5)) ** 2 for v in q)
    return np.clip(1 - d * F(2.2), 0, 1)


def crown(q):
    """The skull that hair grows on and hats sit on."""
    return smin(ball(q, (0, 3.4, -1.3), (7.3, 8.5, 9.4)), ball(q, (0, 4.6, 3.4), (5.9, 5.0, 4.9)), 2.5)


# Where no hair grows, seen from the side: z and y of the hairline from the brow over the temple, round the ear to the nape.
BARE = [(16, 6.9), (7.2, 6.9), (5.4, 5.4), (4.7, 2.4), (3.0, -1.8), (1.4, -1.8), (.9, 1.5), (-2.4, 1.7), (-3.2, -2.6), (-5.2, -7.6), (-5.6, -40), (16, -40)]


def hair(p, f, style, part=1):
    """What grows on the head, or None. `part` says on which side it is parted."""
    if style in ("", "bald"):
        return None
    w = 1 + .07 * f.wide - (.055 if f.woman else 0)
    l = 1 + .075 * f.long - (.03 if f.woman else 0)
    q = (p[0] / F(w), p[1] / F(l), p[2])
    x, y, z = q
    s = x * F(part)                                   # above 0 on the side of the parting
    a = np.abs(x)
    high = y + F(.028) * a * a + F(.35) * np.exp(-a * a / F(1.2)) * F(-1)
    bare = outline(BARE, z, high)
    skull = crown(q)
    if style == "rim":
        return np.maximum(smax(skull - F(.55), -bare, .4), np.maximum(y - F(3.6) + F(.12) * z, z - F(3.0)))
    if style == "crop":
        return smax(skull - F(.55) - F(.10) * bumps(q, .8), -bare, .35)
    if style == "crew":
        return smax(smin(skull - F(.5), ball(q, (0, 7.6, 1.2), (5.9, 4.9, 6.8)), 1.2), np.maximum(-bare, y - F(12.4) + F(.05) * z), .7)
    if style == "side":
        # Combed over from the parting, with some height above the brow.
        d = smin(skull - F(.7), ball((s, y, z), (-1.6, 7.6, 3.4), (6.7, 4.7, 5.6)), 1.6)
        d = smin(d, ball((s, y, z), (-6.0, 5.2, 1.6), (2.6, 4.2, 4.6)), 1.4)
        d = smax(d, -rod((s, y, z), (3.1, 12.6, 7.5), (2.8, 13.0, -4.0), .35), .7)
        return smax(d, -bare, .5)
    if style == "back":
        d = smin(skull - F(.8), ball(q, (0, 9.2, 1.6), (5.6, 3.9, 6.4)), 1.8)
        return smax(smin(d, ball(q, (0, 0, -8.2), (6.0, 7.4, 4.0)), 2), -bare, .5)
    if style == "quiff":
        d = smin(skull - F(.7), ball((s, y, z), (-.9, 10.3, 5.0), (4.9, 3.3, 3.9)), 1.4)
        d = smin(d, ball((s, y, z), (-2.4, 9.6, 6.6), (2.9, 2.1, 2.6)), .9)
        return smax(d, -np.minimum(bare, F(9)), .5)
    if style == "wavy":
        d = skull - F(1.05)
        for i, (sx, sy, sz, r_) in enumerate([(-3.4, 9.4, 5.2, 2.5), (.4, 10.4, 5.4, 2.4), (3.6, 9.0, 4.6, 2.2), (-5.8, 6.4, 2.8, 2.2), (5.9, 6.0, 2.4, 2.0), (-2.0, 11.6, 1.0, 2.6), (2.6, 11.4, .6, 2.5), (-6.2, 7.6, -1.6, 2.4), (6.2, 7.2, -1.8, 2.3)]):
            d = smin(d, ball((s, y, z), (sx, sy, sz), (r_ * 1.25, r_ * .8, r_)), .8)
        return smax(d, -bare, .5)
    if style == "curls":
        lump = bumps(q, 2.6, 1)
        d = smin(skull - F(1.5), ball(q, (0, 8.6, 3.4), (6.0, 3.6, 4.8)), 1.5) - F(.75) * lump
        return smax(d, -(bare + F(.8)), .5)
    if style == "afro":
        d = ball(q, (0, 5.4, -2.0), (10.6, 10.4, 10.6)) - F(.45) * bumps(q, 1.7, 2)
        cut = outline([(16, 6.6), (7.4, 6.6), (5.0, 4.6), (3.6, 1.0), (2.2, -3.0), (-3.0, -7.0), (-3.4, -40), (16, -40)], z, high)
        return smax(d, -cut, .6)
    if style in ("bob", "fringe", "long"):
        end = -20. if style == "long" else -8.6
        d = smin(skull - F(1.1), ball(q, (0, 3.2, -1.8), (8.4, 9.9, 9.9)), 1.2)
        side = (a, y, z)
        d = smin(d, rod(side, (7.0, 1.5, -.6), (6.6 if style != "long" else 7.6, end, -.4 if style != "long" else 1.2), 2.5, 2.3 if style != "long" else 2.6, (.62, 1, 1)), 1.6)
        d = smin(d, rod(side, (5.2, 1.0, -6.4), (4.6, end + .6, -5.6), 3.6, 3.0), 2.2)
        line = 3.1 if style == "fringe" else 7.4
        cut = outline([(16, line), (7.6, line), (5.6, line - .6 if style == "fringe" else 5.2), (3.4, 1.2), (2.2, -3.4), (2.0, -9.5), (1.2, -40), (16, -40)], z, y + F(.012 if style == "fringe" else .03) * a * a)
        d = smax(d, -cut, .5)
        if style != "fringe":
            # The parting, and hair that falls away from it to both sides.
            d = smax(d, -rod((s, y, z), (2.0, 13.8, 7.0), (1.6, 13.6, -5.0), .45), .8)
            d = smin(d, smax(ball((s, y, z), (-3.6, 6.6, 4.6), (4.2, 4.4, 4.0)), -outline([(16, 5.6), (6.6, 6.4), (4.2, 1.8), (3.4, -40), (16, -40)], z, y - F(.42) * s - F(1.9)), .5), .6)
        return d
    # Drawn back tight, and what becomes of it behind.
    d = smax(skull - F(.72), -bare, .45)
    if style == "bun":
        return smin(d, ball(q, (0, 10.6, -7.6), (3.9, 3.5, 3.8)) - F(.2) * bumps(q, 1.9, 3), .5)
    if style == "knot":
        return smin(d, ball(q, (0, -2.4, -10.6), (4.4, 3.7, 3.3)), .7)
    if style == "pony":
        d = smin(d, rod((s, y, z), (0, 6.4, -10.4), (3.6, 1.6, -13.4), 1.3, 2.4), .5)
        return smin(d, rod((s, y, z), (3.6, 1.6, -13.4), (6.0, -10.5, -10.4), 2.4, .9), 1.2)
    if style == "braid":
        links = [(5.6, -6.2, -4.6), (7.0, -8.6, -2.4), (7.9, -11.2, -.2), (8.4, -13.9, 1.9), (8.5, -16.2, 3.4)]
        for i, c in enumerate(links):
            d = smin(d, ball((s, y, z), c, (1.75 - .07 * i, 1.85 - .05 * i, 1.6 - .06 * i)), .25 if i else 1.5)
        return d
    raise KeyError(style)


def beard(p, f, bare, much):
    """A beard on the bare skin `bare`: `much` from .3 (cut short) to 1.4 (it has not seen scissors for a while)."""
    if much < .45:
        return None
    x, y, z = np.abs(p[0]), p[1] / F(1 + .075 * f.long), p[2]
    # From the ear down the cheek to the corner of the mouth, and round the lips.
    wide, up = mouth(f)
    line = F(-5.2) + F(1.0) * np.clip((F(6.6) - z) / F(5), -.6, 1) * F(3.2)
    grown = np.clip((line - y) / F(3.2), 0, 1) * np.clip((z + F(.6)) / F(2.2), 0, 1)
    round_ = ball((x, y, z), (0, -7.05 + up * .7, 9.4), (wide * .92, 1.02, 3.6))
    grown = np.minimum(grown, np.clip(round_ / F(.9), 0, 1))
    d = np.maximum(bare - F(.03) - F(.19 + .75 * much) * grown ** F(.6), np.maximum(y - line, -round_))
    d = np.maximum(d, F(-.6) - z)
    if much > .9:
        d = smin(d, smax(ball((x, y, z), (0, -11.2 - 1.6 * (much - .9), 6.2), (3.4, 2.6 + 3.5 * (much - .9), 2.6)), y + F(8.4), .4), 1.0)
    return d


def moustache(p, f, much, curl=0.):
    wide, up = mouth(f)
    y = p[1] / F(1 + .075 * f.long)
    q = (np.abs(p[0]), y, p[2])
    low = -4.0 - .55 * f.nose + .7 * f.tip
    top = min(-5.55, low - 1.35)
    d = rod(q, (.35, top, 9.35), (wide * .72, top - .75, 8.75), .42 + .24 * much, .36 + .2 * much)
    return smin(d, rod(q, (wide * .72, top - .75, 8.75), (wide + .5 + .9 * curl, top - 1.35 + 1.5 * curl, 7.6), .36 + .2 * much, .10), .5)


def eyebrows(p, f):
    """Two strokes above the eyes. They rise with a smile and with surprise."""
    w, l = 1 + .07 * f.wide - (.055 if f.woman else 0), 1 + .075 * f.long - (.03 if f.woman else 0)
    q = (np.abs(p[0]) / F(w), p[1] / F(l), p[2])
    thick = (.30 if f.woman else .42) + .22 * f.brows
    rise = .25 * f.smile + (.35 if f.woman else 0)
    front = 9.02 + .45 * f.brow - (.18 if f.woman else 0)
    d = rod(q, (1.05, 1.95 + .1 * rise, front), (3.1, 2.75 + rise, front - .62), thick, thick * 1.05, (1, .8, 1))
    return smin(d, rod(q, (3.1, 2.75 + rise, front - .62), (5.3, 1.95 + rise * .6, 6.62), thick * 1.05, thick * .5, (1, .8, 1)), .3)


def spectacles(p, kind):
    x, y, z = np.abs(p[0]), p[1], p[2]
    r_, drop = (2.25, -.25) if kind == "round" else (1.85, -1.15)
    ring = np.sqrt((x - F(3.15)) ** 2 + ((y - F(drop)) / F(1 if kind == "round" else .82)) ** 2) - F(r_)
    if kind == "half":
        ring = np.maximum(ring, y - F(drop + .35))
    lens_z = z - F(9.35) + F(.075) * x * x
    d = np.sqrt(ring ** 2 + lens_z ** 2) - F(.17)
    d = np.minimum(d, rod((x, y, z), (0, drop + .75, 10.05), (1.15, drop + .55, 9.6), .16))
    return np.minimum(d, rod((x, y, z), (5.35, drop + .5, 7.6), (7.7, .4, -1.0), .16))


# ---- What is worn on it ----

def hat(p, f, kind):
    """The hat, and the ribbon round it (or None). The head has to be under it: long hair is held back by it."""
    x, y, z = p[0], p[1], p[2]
    a = np.abs(x)
    if kind == "cap":
        q = turned(p, 0, -.05, .03)
        dome = smin(ball(q, (0, 5.0, -1.1), (8.35, 9.3, 9.9)), ball(q, (0, 8.4, 3.0), (6.6, 4.9, 6.0)), 1.8)
        dome = smax(dome, F(4.7) - q[1], .5)
        peak = np.maximum(np.abs(q[1] - F(5.6) + F(.050) * q[0] ** 2 + F(.17) * (q[2] - F(8.5))) - F(.36), ball(q, (0, 5.4, 9.4), (7.4, 6, 8.6)))
        dome = smin(dome, ball(q, (0, 14.35, -1.0), (.9, .5, .9)), .3)
        return smin(dome, np.maximum(peak * F(.85), F(6.0) - q[2]), .3), None
    if kind == "flat":
        q = turned(p, 0, .10, .05)
        d = smin(ball(q, (0, 7.6, -.9), (8.8, 5.0, 10.0)), ball(q, (0, 7.3, 4.6), (7.6, 3.5, 6.4)), 1.6)
        d = smax(d, F(4.6) - q[1] - F(.05) * q[2], .6)
        return smin(d, ball(q, (0, 5.2, 9.2), (6.0, .85, 4.1)), .4), None
    if kind in ("fedora", "straw", "bowler"):
        q = turned(p, 0, .04, .07)
        rho = np.sqrt((q[0] / F(.90)) ** 2 + (q[2] + F(.6)) ** 2)
        up = q[1] - F(5.3)
        if kind == "bowler":
            top = smax(ball(q, (0, 6.6, -.6), (8.4, 9.2, 9.4)), -up, .4)
        else:
            wall = rho - (F(9.0) - F(.13) * up)
            top = smax(wall, np.maximum(up - F(8.0) + F(.02) * q[2] ** 2 * (q[2] > 0), -up), .9)
            # The dent along the top and the two pinches in front.
            top = smax(top, -rod(q, (0, 14.8, 7.0), (0, 14.8, -7.0), 1.9, 1.7, (.9, 1, 1)), .9)
            top = smax(top, -ball((np.abs(q[0]), q[1], q[2]), (6.3, 11.6, 8.3), (2.3, 3.2, 3.0)), 1.1)
        rim = 14.8 if kind != "bowler" else 12.2
        roll = F(.0105 if kind != "bowler" else .02) * q[0] ** 2 - F(.0062) * np.clip(q[2], 0, None) ** 2
        brim = np.maximum(np.abs(up - roll) - F(.27), rho - F(rim))
        ribbon = np.maximum(np.abs(rho - (F(9.05) - F(.13) * up)) - F(.25), np.abs(up - F(1.35)) - F(1.15)) if kind != "bowler" else None
        return smin(top, brim, .5), ribbon
    if kind == "sun":
        q = turned(p, 0, -.05, .06)
        rho = np.sqrt((q[0] / F(.93)) ** 2 + (q[2] + F(.8)) ** 2)
        up = q[1] - F(5.0)
        top = smax(ball(q, (0, 6.0, -.8), (8.7, 7.2, 9.4)), -up, .5)
        droop = F(-.0085) * rho ** 2 + F(.75) + F(.25) * np.sin(np.arctan2(q[0], q[2]) * F(3))
        brim = np.maximum(np.abs(up - droop) - F(.27), rho - F(16.2)) * F(.85)
        ribbon = np.maximum(np.abs(ball(q, (0, 6.0, -.8), (8.7, 7.2, 9.4))) - F(.35), np.abs(up - F(1.5)) - F(1.0))
        return smin(top, brim, .4), ribbon
    if kind == "jockey":
        q = turned(p, 0, -.04, 0)
        dome = smax(ball(q, (0, 4.6, -.8), (8.5, 9.6, 10.1)), F(3.6) - q[1] + F(.10) * q[2], .5)
        peak = np.maximum(np.abs(q[1] - F(5.3) + F(.03) * q[0] ** 2 + F(.16) * (q[2] - F(9))) - F(.3), ball(q, (0, 5.2, 9.0), (6.4, 4, 5.4)))
        dome = smin(dome, np.maximum(peak * F(.9), F(6) - q[2]), .35)
        return smin(dome, ball(q, (0, 14.3, -.8), (.9, .6, .9)), .3), None
    raise KeyError(kind)


def goggles(p):
    """Pushed up on the cap."""
    q = turned((np.abs(p[0]), p[1], p[2]), 0, -.04, 0)
    d = ball(q, (2.9, 8.9, 8.0), (3.0, 2.0, 1.5))
    band = np.maximum(np.abs(ball(q, (0, 4.6, -.8), (8.5, 9.6, 10.1))) - F(.35), np.abs(q[1] - F(8.7)) - F(.75))
    return np.minimum(d, band)


# ---- Below the neck ----

def torso(p, f):
    """Neck and shoulders. Returns both."""
    k = (.86 if f.woman else 1) * (1 + .10 * f.heavy)
    x, y, z = np.abs(p[0]) / F(k), p[1], p[2]
    q = (x, y, z)
    n = (4.05 if f.woman else 4.95) + .55 * f.neck + .35 * f.heavy
    neck = rod(q, (0, -5, -2.5), (0, -16, -3.7), n, n + .45)
    neck = smin(neck, rod(q, (4.4, -5.4, -2.6), (1.1, -15.4, 1.5), .8, .75), 1.3)
    if not f.woman:
        neck = smin(neck, ball(q, (0, -11.9 - .4 * f.long, 2.1), (.8, 1.1, .9)), 1.0)
    d = rod(q, (0, -18.2, -4.6), (16.2, -21.4, -4.3), 4.1, 4.7)
    d = smin(d, rod(q, (0, -10.5, -6.4), (12.4, -18.9, -5.2), 3.0, 2.5), 2.5)
    d = smin(d, ball(q, (0, -31, -1.6), (17.2, 15.5, 10.2 + (1.2 if f.woman else 0) + 1.5 * max(f.heavy, 0))), 3.5)
    return neck, d * F(k if k < 1 else 1)


def round_the_neck(p, f):
    """The angle round the neck (0 in front) and how far it is from its middle."""
    k = .86 if f.woman else 1.
    z = p[2] + F(3.3)
    return np.arctan2(p[0], z), np.sqrt(p[0] ** 2 + z ** 2) / F(k)


def clothes(p, f, body, wear):
    """Everything on the shoulders: a list of (name, distance)."""
    x, y, z = p
    a = np.abs(x)
    front = z > -3
    turn, rho = round_the_neck(p, f)
    at = np.abs(turn)
    n = 5.75 + (.55 * f.neck + .35 * f.heavy)
    out = []
    # The neck comes out of a round opening that is lower in front.
    front_ = np.clip(np.cos(turn), 0, 1) ** 2
    opening = lambda low: np.where(rho < 14, F(n + .7) - rho + F(low) * front_ - F(.25) * np.clip(-(y + F(15.5)), 0, 9), F(-9))
    if "stock" in wear:
        # A white stock, wound twice, under silks that close high.
        out.append(("stock", smax(rho - F(n + .30) - F(.12) * np.cos((y + F(12)) * F(2.6)), np.abs(y + F(13.2) + F(.5) * np.cos(turn)) - F(2.7), .5)))
        out.append(("silks", smin(smax(body - F(.75), opening(1.2), .8), np.sqrt((rho - F(n + .95)) ** 2 + ((y + F(15.6) + F(.9) * np.cos(turn))) ** 2) - F(.72), .5)))
        return out
    if "polo" in wear or "shirt" in wear:
        out.append(("shirt", smax(body - F(.55), opening(1.0), .6)))
        r_ = n + .55 + F(.30) * np.clip(-(y + F(12.4)), 0, 4)
        points = F(3.0) * np.exp(-((at - F(.50)) / F(.26)) ** 2)
        gap = F(.95) * np.clip(-(y + F(12.2)), 0, 5) * F(.42)
        flap = np.maximum(np.abs(rho - r_) - F(.24), np.maximum(y + F(12.2) + F(.9) * np.cos(turn), -(y + F(14.7) + F(.9) * np.cos(turn) + points)))
        flap = np.maximum(flap, np.where(front, gap - a, -9))
        out.append(("collar", flap * F(.85)))
    if "tee" in wear or "sweater" in wear:
        thick = .75 if "sweater" in wear else .45
        out.append(("shirt", smax(body - F(.6), opening(1.5), .6)))
        out.append(("collar", np.sqrt((rho - F(n + .9)) ** 2 + (y + F(14.9) + F(1.5) * np.clip(np.cos(turn), 0, 1) ** 2) ** 2) - F(thick)))
    if "blouse" in wear:
        out.append(("shirt", smax(body - F(.45), np.maximum(opening(1.2), np.where(front, (y + F(21.5)) * F(.55) - a, F(-9))), .6)))
    if "roll" in wear:
        out.append(("shirt", smax(body - F(.7), opening(.6), .6)))
        out.append(("collar", smax(rho - F(n + 1.0) + F(.25) * np.cos((y + F(12)) * F(1.7)), np.abs(y + F(12.9) + F(.4) * np.cos(turn)) - F(2.5), .9)))
    if "tie" in wear:
        q = (x, y, z)
        knot = ball(q, (0, -15.5, 4.55), (1.25, 1.25, 1.0))
        out.append(("tie", smin(knot, rod(q, (0, -16.6, 4.9), (.2, -27, 9.4), 1.15, 2.3, (1, 1, .36)), .3)))
    if "bow" in wear:
        q = (a, y, z)
        out.append(("tie", smin(ball(q, (0, -15.0, 4.6), (.8, .85, .8)), ball(q, (2.1, -15.0, 4.3), (1.9, 1.45, .8)), .2)))
    if "kerchief" in wear:
        ring = np.sqrt(((rho - F(n + 1.0)) / F(1.0)) ** 2 + ((y + F(14.0) + F(1.6) * np.cos(turn)) / F(1.35)) ** 2) - F(1)
        d = smin(ring * F(.8), ball((x, y, z), (.6, -16.2, 4.5), (1.0, .95, .9)), .4)
        d = smin(d, rod((x, y, z), (.8, -16.8, 4.8), (2.6, -19.6, 5.6), .5, 1.0, (1, 1, .45)), .3)
        out.append(("tie", smin(d, rod((x, y, z), (.5, -16.8, 4.8), (-.9, -20.0, 5.9), .5, .95, (1, 1, .45)), .3)))
    if "pearls" in wear:
        step = np.pi / 17
        along = (turn / F(step) - np.round(turn / F(step))) * F(step) * F(n + 1.1)
        out.append(("pearls", np.sqrt(along ** 2 + (rho - F(n + 1.2)) ** 2 + (y + F(14.6) + F(2.2) * np.clip(np.cos(turn), 0, 1) ** 2) ** 2) - F(.52)))
    for name, over, low, broad in (("vest", 1.0, -33., 0.), ("jacket", 1.55, -34., 1.)):
        if name not in wear:
            continue
        v = np.clip((y - F(low)) * F(.42), 0, None)
        cut = np.where(front, (v - a) * F(.92), F(-9))
        d = smax(smax(body - F(over), opening(-1.2), .6), cut, .35)
        if broad:
            # Lapels lie on it, with a notch below the collar.
            shape = outline([(.2, low), (6.9, -16.2), (7.6, -14.2), (9.0, -15.4), (10.6, -18.2), (9.2, -19.3), (11.6, -20.6), (6.2, -27.5)], a, y)
            d = np.minimum(d, np.where(front, smax(body - F(over + .55), shape, .25), F(9)))
            back = np.maximum(np.abs(rho - F(n + 1.75)) - F(.42), np.maximum(y + F(11.6) + F(.6) * np.cos(turn), F(1.05) - at))
            d = np.minimum(d, np.maximum(back, -(y + F(16.5))))
        out.append((name, d))
    return out


def march(field, eye, rays, near, far, steps=70, live=None):
    """How far along each ray something is met. 1e9 where nothing is. `near` may be a number for each ray, `live` the rays worth following."""
    t = np.full(rays.shape[0], near, F) if np.isscalar(near) else near.copy()
    live = np.arange(rays.shape[0]) if live is None else live
    met = np.full(rays.shape[0], F(1e9))
    for _ in range(steps):
        r = rays[live]
        s = t[live]
        d = field((eye[0] + r[:, 0] * s, eye[1] + r[:, 1] * s, eye[2] + r[:, 2] * s))
        hit = d < .015
        met[live[hit]] = s[hit]
        s = s + d * F(.92)
        t[live] = s
        live = live[~hit & (s < far)]
        if not live.size:
            break
    return met
