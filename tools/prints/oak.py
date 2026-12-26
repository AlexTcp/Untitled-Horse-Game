"""Engraves the oak a horse's family hangs in: ink on nothing, to be tinted by the game.

    python tools/prints/oak.py [--out assets/prints/ornaments/oak.webp]

The page of the album it stands on is drawn in the game, with a portrait in every place the tree keeps free: the horse on
the trunk, its sire on the left, its dam and her sire on the right (`PLACES`, in the points of the page the game uses).
Everything is made of curves and leaves in this file. No picture goes into it.
"""
import argparse, os, sys
import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from ornaments import bezier

WIDE, HIGH = 700, 742       # points of the page
SHARP = 2                   # points of the picture for each of the page
FINE = 3                    # points drawn for each point of the picture

# Middle and half size of the ovals, and what else has to stay readable: x0, y0, x1, y1.
PLACES = {"horse": (350, 566, 62, 76), "sire": (158, 222, 74, 91), "dam": (546, 356, 62, 76), "damsire": (532, 128, 58, 71)}
LIGHT = np.array([-.62, -.78])

# The crown, round upon round: middle and half size of each.
CROWN = ((70, 120, 60, 48), (150, 74, 74, 46), (246, 58, 70, 44), (342, 48, 78, 40), (436, 54, 68, 42), (596, 60, 62, 44), (654, 122, 42, 50), (44, 210, 38, 50), (36, 300, 36, 40), (92, 352, 62, 36),
         (254, 142, 56, 44), (340, 128, 62, 42), (426, 136, 48, 42), (268, 232, 40, 44), (352, 214, 58, 42), (434, 222, 44, 38), (250, 312, 40, 34), (610, 216, 58, 36), (662, 262, 34, 50), (656, 350, 40, 46), (470, 292, 34, 36),
         (616, 440, 58, 32), (56, 398, 44, 22), (500, 462, 34, 18), (392, 296, 36, 28))


class Copper:
    """A plate to cut lines into. All places are points of the page."""

    def __init__(self):
        self.k = SHARP * FINE
        self.image = Image.new("L", (WIDE * self.k, HIGH * self.k), 0)
        self.draw = ImageDraw.Draw(self.image)

    def fill(self, points, ink=255):
        self.draw.polygon([(x * self.k, y * self.k) for x, y in points], fill=ink)

    def line(self, points, widths, ink=255):
        points = np.asarray(points, float)
        widths = np.broadcast_to(np.asarray(widths, float), (len(points),))
        way = np.gradient(points, axis=0)
        way /= np.linalg.norm(way, axis=1, keepdims=True) + 1e-9
        side = np.stack([-way[:, 1], way[:, 0]], 1) * widths[:, None] / 2
        self.fill([*(points + side), *(points - side)[::-1]], ink)

    def save(self, path):
        a = np.asarray(self.image.resize((WIDE * SHARP, HIGH * SHARP), Image.LANCZOS))
        out = np.dstack([np.full(a.shape, 255, np.uint8)] * 3 + [a])
        Image.fromarray(out, "RGBA").save(path, lossless=True, method=6)
        print(path, (WIDE * SHARP, HIGH * SHARP))


def wobble(rng, n, rough):
    """A line that wanders: smooth noise of about unit size."""
    knots = rng.normal(size=max(3, int(n * rough) + 3))
    x = np.linspace(0, len(knots) - 2.001, n)
    i = x.astype(int)
    f = x - i
    f = f * f * (3 - 2 * f)
    return knots[i] * (1 - f) + knots[i + 1] * f


def spline(points, n):
    """A smooth line through all of these (Catmull-Rom), in even steps."""
    ends = np.vstack([2 * points[0] - points[1], points, 2 * points[-1] - points[-2]])
    t = np.linspace(0, 1, 40, endpoint=False)[:, None]
    path = [.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t ** 2 + (3 * b - a - 3 * c + d) * t ** 3) for a, b, c, d in zip(ends, ends[1:], ends[2:], ends[3:])]
    path = np.vstack([*path, points[-1:]])
    far = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))])
    even = np.linspace(0, far[-1], n)
    return np.stack([np.interp(even, far, path[:, 0]), np.interp(even, far, path[:, 1])], 1)


def limb(plate, rng, curve, widths, shade=0.0):
    """A branch or a part of the trunk: round, lit from the upper left, its bark in lines that run along it and break off."""
    n = len(curve)
    widths = np.asarray(widths, float)
    way = np.gradient(curve, axis=0)
    way /= np.linalg.norm(way, axis=1, keepdims=True)
    side = np.stack([-way[:, 1], way[:, 0]], 1)
    edge = 1 + .05 * np.stack([wobble(rng, n, .16), wobble(rng, n, .16)], 1) * np.clip(8 / widths, .25, 1)[:, None]
    left, right = curve + side * (widths / 2 * edge[:, 0])[:, None], curve - side * (widths / 2 * edge[:, 1])[:, None]
    plate.fill([*left, *right[::-1]], 0)
    # How dark it is at a place across it: -1 on its left as it grows, 1 on its right.
    shade = np.broadcast_to(np.asarray(shade, float), (n,))
    facing = lambda u, i: np.clip(1 + shade[i] - np.clip(((side[i] * -u[:, None]) @ LIGHT) * .80 + np.sqrt(np.clip(1 - u * u, 0, 1)) * .54, 0, 1), 0, 1.15)
    ridges = max(3, int(widths.max() / 3.1))
    index = np.arange(n)
    for k in range(ridges):
        base = -1 + 2 * (k + .5) / ridges
        u = np.clip(base + wobble(rng, n, .13) * .9 / ridges, -.985, .985)
        dark = facing(u, index)
        # Seen from the side the ridges draw together.
        path = curve - side * (np.sin(u * np.pi / 2) * widths / 2)[:, None]
        thick = np.clip(.18 + 1.75 * dark ** 1.6, 0, 2.1) * (.65 + .35 * np.abs(wobble(rng, n, .5))) * np.clip(widths / 26, .42, 1)
        gaps = wobble(rng, n, .30) + .55 * dark > -.10 + .45 * (1 - dark)
        start = None
        for i in range(n + 1):
            on = i < n and gaps[i]
            if on and start is None:
                start = i
            if not on and start is not None:
                if i - start > 3:
                    taper = np.minimum(1, np.minimum(np.arange(i - start) + .4, np.arange(i - start)[::-1] + .4) / 2.5)
                    plate.line(path[start:i], thick[start:i] * taper)
                start = None
    # Where it turns away from the light, strokes go round it.
    if widths.max() > 9:
        far = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(curve, axis=0), axis=1))])
        for at in np.arange(1.5, far[-1], 2.6):
            i = int(np.interp(at, far, index))
            u = np.linspace(-1, 1, 21)
            dark = facing(u, np.full(21, i))
            keep = dark > .60 + .10 * rng.random()
            if keep.sum() < 4:
                continue
            u, dark = u[keep], dark[keep]
            bulge = way[i][None, :] * (np.sqrt(np.clip(1 - u * u, 0, 1)) * widths[i] * .10)[:, None]
            plate.line(curve[i] - side[i] * (np.sin(u * np.pi / 2) * widths[i] / 2)[:, None] + bulge, np.clip((dark - .58) * 2.4, .15, .95) * np.clip(widths[i] / 40, .5, 1))
    for path, u in ((left, -1), (right, 1)):
        dark = facing(np.full(n, float(u)), index)
        plate.line(path, (.75 + 1.25 * dark) * np.clip(widths / 14, .55, 1.15))
    return curve


# Half the width of an oak leaf from its foot to its tip: rounded lobes with narrow bays between them, broadest beyond the middle.
T = np.linspace(0, 1, 41)
SPAN = np.sin(np.pi * T ** 1.12) ** .62 * (.52 + .48 * np.abs(np.sin(np.pi * (3.55 * T ** .92 + .10))) ** .55) * .5
SPAN[0] = SPAN[-1] = 0


def leaf(plate, at, angle, long_, dark, rng, fold=1.0):
    """An oak leaf. `dark` runs from 0, only its outline, to 1, where it is a black shape with light veins."""
    turn = np.array([[np.cos(angle), np.sin(angle)], [-np.sin(angle), np.cos(angle)]])
    bend = rng.uniform(-.16, .16)
    place = lambda p: p @ turn * long_ + at
    middle = np.stack([T, bend * np.sin(np.pi * T)], 1)
    wide = SPAN * .70 * fold
    upper, lower = middle + np.stack([0 * T, wide], 1), middle - np.stack([0 * T, wide], 1)
    outline = place(np.concatenate([upper, lower[::-1]]))
    solid = dark > .86
    plate.fill(outline, 255 if solid else 0)
    light = 0 if solid else 255
    if not solid:
        plate.line(np.concatenate([outline, outline[:2]]), .62 + .5 * dark)
    plate.line(place(middle[0:-3]), np.linspace(.78, .30, 38), light)
    # Hatching runs with the side veins, on the half away from the light first.
    normal = np.array([0, 1.0]) @ turn
    first = 1 if normal @ LIGHT < 0 else -1
    count = int(5 + long_ * .20)
    for half, amount in ((first, dark * 1.25 + .10), (-first, dark * 1.25 - .32)):
        if amount <= .05 and not solid:
            continue
        for k in np.linspace(.10, .88, count):
            i = int(k * 40)
            j = min(40, i + 6)
            a, b = middle[i], (upper if half > 0 else lower)[j]
            reach = .90 if solid else min(.96, .45 + .7 * amount)
            plate.line(place(np.stack([a + (b - a) * s for s in np.linspace(.04, reach, 4)])), (.34 if solid else .22 + .62 * min(1, amount)) * np.array([1, .9, .7, .35]), light)


def clump(leaves, rng, x, y, wide, high, long_=27, dense=1.0, dark=0.0, layer=1):
    """A round of leaves at the end of a branch. They are only collected here: the order they are drawn in comes later."""
    count = int(dense * wide * high * 3.4 / (long_ * long_ * .30))
    for _ in range(count):
        r, a = np.sqrt(rng.random()), rng.uniform(0, 2 * np.pi)
        d = np.array([np.cos(a), np.sin(a)]) * r
        at = np.array([x + d[0] * wide, y + d[1] * high])
        out = np.arctan2(d[1] + .25, d[0]) + rng.normal(0, .55)
        # Up and to the left it is in the sun; low, and deep inside, it is not.
        shade = np.clip(.36 - .74 * (d @ LIGHT) + rng.normal(0, .10) + dark, 0, 1)
        leaves.append((layer, r * -1 + rng.normal(0, .25) + .25 * d[1] * -1, at, -out, long_ * rng.uniform(.78, 1.12), shade, rng.uniform(.72, 1)))


def frame(plate, x, y, a, b):
    """An oval frame with a beaded edge, round like a rope, free of ink inside."""
    turn = np.linspace(0, 2 * np.pi, 240)
    ring = lambda grow: np.stack([x + (a + grow) * np.cos(turn), y + (b + grow) * np.sin(turn)], 1)
    plate.fill(ring(9.5), 0)
    way = np.stack([np.cos(turn), np.sin(turn)], 1)
    dark = np.clip(.5 - .5 * (way @ LIGHT), 0, 1)
    plate.line(ring(8.6), .9 + 1.3 * dark)
    plate.line(ring(1.6), .9 + .9 * (1 - dark))
    plate.line(ring(-.6), .45)
    # The moulding between the lines: short strokes, heavier away from the light.
    count = int((a + b) * 2.1)
    for k in range(count):
        t = 2 * np.pi * k / count
        d = np.array([np.cos(t), np.sin(t)])
        shade = np.clip(.5 - .5 * (d @ LIGHT), 0, 1)
        inner, outer = np.array([x + (a + 2.4) * d[0], y + (b + 2.4) * d[1]]), np.array([x + (a + 7.8) * np.cos(t + .035), y + (b + 7.8) * np.sin(t + .035)])
        plate.line(np.stack([inner + (outer - inner) * s for s in (0, .35, .7, 1)]), np.array([.5, 1, 1, .5]) * (.35 + 1.15 * shade))


def ovals(grow):
    return [(x, y, a + grow, b + grow) for x, y, a, b in PLACES.values()]


def draw(seed=5):
    rng = np.random.default_rng(seed)
    p = Copper()

    # The skeleton. Every great limb comes up from the root: together they are the trunk, and part where it opens.
    way = lambda *points: spline(np.array(points, float), 130)
    great = [
        (way((196, 727), (252, 712), (290, 670), (303, 600), (302, 520), (282, 446), (226, 392), (158, 352)), (5, 40, 78, 76, 70, 60, 42, 22)),
        (way((522, 729), (462, 714), (418, 674), (403, 604), (404, 524), (420, 464), (468, 440), (530, 446)), (5, 38, 76, 74, 66, 54, 38, 20)),
        (way((400, 736), (382, 690), (374, 610), (376, 520), (392, 420), (424, 312), (476, 210)), (78, 74, 70, 68, 56, 36, 16)),
        (way((314, 734), (332, 690), (340, 610), (340, 520), (342, 420), (334, 300), (330, 190)), (84, 84, 84, 82, 70, 46, 20)),
    ]
    small = [
        (bezier((170, 358), (118, 334), (62, 322), (28, 270), 40), (24, 8)),
        (bezier((206, 380), (150, 394), (98, 398), (50, 380), 40), (22, 7)),
        (bezier((518, 446), (580, 452), (630, 430), (668, 384), 40), (22, 8)),
        (bezier((338, 270), (300, 210), (268, 140), (262, 84), 40), (26, 8)),
        (bezier((332, 206), (346, 132), (372, 92), (408, 62), 40), (20, 7)),
        (bezier((466, 224), (520, 226), (600, 218), (654, 176), 40), (18, 7)),
        (bezier((340, 322), (300, 316), (262, 312), (236, 280), 30), (18, 6)),
        (bezier((264, 424), (238, 372), (232, 330), (244, 292), 30), (16, 6)),
        (bezier((404, 380), (444, 346), (456, 326), (478, 296), 30), (16, 6)),
    ]

    leaves = []
    # Behind everything, in the shade.
    for x, y, w, h in ((190, 150, 150, 96), (350, 130, 150, 92), (520, 170, 140, 110), (330, 270, 130, 90), (120, 330, 96, 56), (580, 290, 96, 100), (440, 330, 80, 70)):
        clump(leaves, rng, x, y, w, h, long_=22, dense=.62, dark=.46, layer=0)
    # The crown itself, round upon round.
    for x, y, w, h in CROWN:
        clump(leaves, rng, x, y, w, h)
    leaves.sort(key=lambda l: (l[0], l[1]))

    # Behind the leaves there is dusk: level lines, closer and heavier where the crown is deep.
    yy, xx = np.mgrid[0:HIGH, 0:WIDE].astype(float)
    mass = np.zeros((HIGH, WIDE))
    for x, y, w, h in CROWN:
        mass += np.exp(-1.6 * (((xx - x) / w) ** 2 + ((yy - y) / h) ** 2))
    for y in np.arange(6, 470, 2.05):
        x = np.arange(2, WIDE - 2, 2.0)
        wave = y + 1.1 * np.sin(x / 31 + y / 17) + .5 * wobble(rng, len(x), .1)
        deep = np.clip((mass[np.clip(wave.astype(int), 0, HIGH - 1), x.astype(int)] - .52) * 1.6, 0, 1)
        start = None
        for i in range(len(x) + 1):
            on = i < len(x) and deep[i] > .06
            if on and start is None:
                start = i
            if not on and start is not None:
                if i - start > 3:
                    p.line(np.stack([x[start:i], wave[start:i]], 1), .25 + 1.05 * deep[start:i])
                start = None

    free = ovals(-10)
    clear = lambda at: all(((at[0] - x) / a) ** 2 + ((at[1] - y) / b) ** 2 > 1 for x, y, a, b in free)
    for layer, _, at, angle, long_, dark, fold in leaves:
        if layer == 0 and clear(at):
            leaf(p, at, angle, long_, max(dark, .55), rng, fold)

    for curve, (w0, w1) in small:
        limb(p, rng, curve, np.linspace(w0, w1, len(curve)))
    for curve, widths in great:
        widths = np.interp(np.linspace(0, 1, len(curve)), np.linspace(0, 1, len(widths)), widths)
        # The trunk is round as a whole: its right side lies in the shade, and so does what stands behind another.
        limb(p, rng, curve, widths, shade=np.clip((curve[:, 0] - 330) / 210, -.12, .34) * np.clip((curve[:, 1] - 380) / 120, 0, 1))

    for layer, _, at, angle, long_, dark, fold in leaves:
        if layer == 1 and clear(at):
            leaf(p, at, angle, long_, dark, rng, fold)

    for x, y, a, b in PLACES.values():
        frame(p, x, y, a, b)

    # The ground: grass in tufts, and long strokes that run out to both sides.
    for _ in range(1300):
        x = 350 + rng.normal(0, 150)
        y = 716 + abs(rng.normal(0, 9)) - 5 * np.exp(-((x - 350) / 90) ** 2)
        high = rng.uniform(4, 13) * np.exp(-((x - 350) / 260) ** 2)
        lean = rng.normal(0, 3)
        p.line(bezier((x, y), (x + lean * .2, y - high * .5), (x + lean * .6, y - high * .8), (x + lean, y - high), 6), np.array([1, .95, .8, .6, .4, .15]) * rng.uniform(.6, 1.15))
    for k in range(26):
        y = 718 + k * .9
        half = rng.uniform(70, 290) * (1 - k / 40)
        x = 350 + rng.normal(0, 50)
        n = 30
        p.line(np.stack([np.linspace(x - half, x + half, n), y + wobble(rng, n, .3) * .8], 1), .95 * np.sin(np.linspace(0.02, np.pi - .02, n)) ** .6)
    return p


def main():
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    a.add_argument("--out", default="assets/prints/ornaments/oak.webp")
    a.add_argument("--seed", type=int, default=5)
    args = a.parse_args()
    draw(args.seed).save(args.out)


if __name__ == "__main__":
    main()
