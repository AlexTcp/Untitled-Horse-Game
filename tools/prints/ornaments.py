"""Draws the ornaments of the program and the condition book: ink on nothing, to be tinted by the game.

    python tools/prints/ornaments.py [--out assets/prints/ornaments]

head   a horseshoe between two branches of laurel that end in scrolls, for the top of a page
tail   the same, small, for the end of one
block  the ground for an initial: a vine in a double frame, with room in its middle for a number
corner a scroll for the corner of a frame
damask what is woven into the cloth on the wall of the trophy room: a tile that goes on at every edge
Everything is made of curves in this file. No picture goes into it.
"""
import argparse, os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

FINE = 6            # points drawn for each point kept


class Plate:
    """A copper plate: what is cut into it prints as ink. White takes ink away again."""

    def __init__(self, wide, high):
        self.size = (wide, high)
        self.image = Image.new("L", (wide * FINE, high * FINE), 0)
        self.draw = ImageDraw.Draw(self.image)

    def fill(self, points, ink=255):
        self.draw.polygon([(x * FINE, y * FINE) for x, y in points], fill=ink)

    def line(self, points, widths, ink=255):
        """A line that swells and thins: a width for each point, or one for all."""
        widths = np.broadcast_to(np.asarray(widths, float), (len(points),))
        points = np.asarray(points, float)
        way = np.gradient(points, axis=0)
        way /= np.linalg.norm(way, axis=1, keepdims=True) + 1e-9
        side = np.stack([-way[:, 1], way[:, 0]], 1) * widths[:, None] / 2
        self.fill([*(points + side), *(points - side)[::-1]], ink)
        for end in (0, -1):
            self.dot(points[end], widths[end] / 2, ink)

    def dot(self, at, radius, ink=255):
        x, y, r = at[0] * FINE, at[1] * FINE, radius * FINE
        self.draw.ellipse((x - r, y - r, x + r, y + r), fill=ink)

    def save(self, path, tiled=False):
        """Ink with soft edges, a little uneven like a print that was wiped by hand."""
        image, (w, h), rim = self.image, self.size, 8 if tiled else 0
        if tiled:
            image = Image.fromarray(np.pad(np.asarray(image), rim * FINE, mode="wrap"))
        a = np.asarray(image.resize((w + 2 * rim, h + 2 * rim), Image.LANCZOS).crop((rim, rim, w + rim, h + rim))).astype(np.float32) / 255
        rng = np.random.default_rng(7)
        rough = np.asarray(Image.fromarray((rng.random((self.size[1] // 2 + 1, self.size[0] // 2 + 1)) * 255).astype(np.uint8)).resize(self.size, Image.BICUBIC).filter(ImageFilter.GaussianBlur(.6))).astype(np.float32) / 255
        a = np.clip(a * (.93 + .16 * (rough - .3)), 0, 1)
        out = np.dstack([np.full(a.shape, 255, np.uint8)] * 3 + [(a * 255 + .5).astype(np.uint8)])
        Image.fromarray(out, "RGBA").save(path, lossless=True, method=6)
        print(os.path.basename(path), self.size, end="  ")


def bezier(a, b, c, d, n=60):
    t = np.linspace(0, 1, n)[:, None]
    a, b, c, d = (np.asarray(p, float) for p in (a, b, c, d))
    return (1 - t) ** 3 * a + 3 * (1 - t) ** 2 * t * b + 3 * (1 - t) * t ** 2 * c + t ** 3 * d


def leaf(plate, foot, angle, long_, wide, bend=.18, vein=True):
    """A laurel leaf with a light half and a vein."""
    t = np.linspace(0, 1, 26)
    broad = np.sin(np.pi * t ** .80) ** .85 * wide / 2 * (1 - .25 * t)
    middle = np.stack([t * long_, bend * long_ * np.sin(np.pi * t * .9) * .5], 1)
    turn = np.array([[np.cos(angle), np.sin(angle)], [-np.sin(angle), np.cos(angle)]])
    place = lambda p: p @ turn + np.asarray(foot)
    upper, lower = middle + np.stack([0 * t, broad], 1), middle - np.stack([0 * t, broad], 1)
    plate.fill([*place(upper), *place(lower)[::-1]])
    if not vein:
        return
    plate.line(place(middle[2:-4]), np.linspace(.12, .05, 20) * wide, 0)
    # The side in the light is cut in short strokes instead of being solid.
    for k in range(4, 21, 3):
        a, b = middle[k], upper[min(25, k + 2)]
        plate.line(place(np.linspace(a + (b - a) * .15, a + (b - a) * .92, 5)), .055 * wide, 0)


def scroll(plate, start, angle, size, turns, way=1, thick=.12, leaves=True):
    """A vine that rolls itself up: it leaves in the direction `angle` and turns to one side."""
    n = int(60 * turns)
    t = np.linspace(0, 1, n)
    radius = size * (1 - .90 * t ** .75)
    heading = angle + way * 2 * np.pi * turns * t
    step = radius * 2 * np.pi * turns / n
    points = np.asarray(start, float) + np.cumsum(np.stack([np.cos(heading), np.sin(heading)], 1) * step[:, None], 0)
    plate.line(points, size * thick * (1 - .55 * t))
    plate.dot(points[-1], size * .13)
    if leaves:
        for k, much in ((.10, .85), (.24, .75), (.40, .55)):
            i = int(k * n)
            leaf(plate, points[i], heading[i] - way * .75, size * much, size * .26 * much, bend=-.25 * way, vein=size > 24)
    return points


def roll(plate, middle, size, start, turns, way=1, thick=.14):
    """A vine that rolls up around a place, from its outermost point inward. Returns where and in which direction it begins."""
    t = np.linspace(0, 1, int(70 * turns))
    turn = start + way * 2 * np.pi * turns * t
    points = np.asarray(middle, float) + np.stack([np.cos(turn), np.sin(turn)], 1) * (size * (1 - .84 * t ** .85))[:, None]
    plate.line(points, size * thick * (1 - .45 * t))
    plate.dot(points[-1], size * .15)
    for k in (.16, .33):
        i = int(k * len(t))
        leaf(plate, points[i], turn[i] + way * .8, size * .62, size * .24, bend=-.25 * way, vein=False)
    return points[0], start - way * np.pi / 2


def horseshoe(plate, middle, size, open_up=True):
    """The shoe, toe down, with its nails."""
    cx, cy = middle
    a = np.linspace(-.24 * np.pi, 1.24 * np.pi, 90)
    shape = lambda r: np.stack([cx + r * .86 * np.cos(a), cy + r * np.sin(a)], 1)
    outer, inner = shape(size), shape(size * .56)
    plate.fill([*outer, *inner[::-1]])
    # The crease the nails sit in, and a light edge.
    crease = shape(size * .78)
    plate.line(crease[7:-7], size * .085, 0)
    for k in (12, 22, 32, 57, 67, 77):
        x, y = crease[k]
        plate.dot((x, y), size * .062)
    light = shape(size * .945)
    plate.line(light[4:-4], size * .022, 0)
    for end in (0, -1):
        p, q = outer[end], inner[end]
        plate.line([p + (p - q) * .05, q - (p - q) * .05], size * .11)


def branch(plate, start, control, end, count, long_, wide, first=.08):
    """A branch of laurel along a curve, its leaves in pairs and smaller toward the tip."""
    curve = bezier(start, *control, end, 160)
    plate.line(curve, np.linspace(.13, .05, 160) * wide)
    way = np.gradient(curve, axis=0)
    for i in range(count):
        t = first + (.985 - first) * i / (count - 1)
        k = min(159, int(t * 159))
        angle, small = np.arctan2(way[k, 1], way[k, 0]), 1 - .42 * t
        for side in (-1, 1):
            leaf(plate, curve[k], angle + side * .62, long_ * small, wide * small, bend=-.3 * side)
        if i % 3 == 1:
            for side in (-1, 1):
                at = curve[k] + small * wide * .8 * np.array([np.cos(angle + side * 1.9), np.sin(angle + side * 1.9)])
                plate.dot(at, wide * .16 * small)
    leaf(plate, curve[-1], np.arctan2(way[-1, 1], way[-1, 0]), long_ * .58, wide * .55)


def mirrored(plate):
    """The left half once more, turned over, on the right."""
    w, h = plate.image.size
    half = plate.image.crop((0, 0, w // 2, h))
    plate.image.paste(half.transpose(Image.FLIP_LEFT_RIGHT), (w - w // 2, 0))
    plate.draw = ImageDraw.Draw(plate.image)


def head():
    p = Plate(1440, 168)
    # From the shoe outward: laurel, then a scroll, then a line that runs out.
    branch(p, (668, 92), ((600, 150), (500, 116)), (392, 78), 11, 54, 21)
    s = scroll(p, (400, 84), np.pi * .98, 36, 1.75, way=1)
    scroll(p, (352, 98), np.pi * 1.06, 25, 1.7, way=-1)
    tail_ = bezier((318, 84), (250, 60), (170, 104), (40, 84), 90)
    p.line(tail_, 6.4 * np.sin(np.pi * np.linspace(.10, 1, 90)) ** .8 + .6)
    for x, r in ((288, 4.4), (22, 3.4), (6, 2)):
        p.dot((x, 84 if x < 100 else 110), r)
    for x, y, turn in ((246, 82, -2.5), (214, 84, 2.5), (176, 87, -2.5), (140, 89, 2.5)):
        leaf(p, (x, y), turn, 25, 9, bend=.2, vein=False)
    mirrored(p)
    horseshoe(p, (720, 80), 60)
    return p


def tail():
    p = Plate(720, 150)
    branch(p, (312, 88), ((262, 138), (182, 112)), (96, 58), 9, 47, 19)
    line = bezier((104, 74), (76, 92), (52, 82), (12, 80), 50)
    p.line(line, np.linspace(3.2, .8, 50))
    p.dot((5, 80), 2.6)
    mirrored(p)
    horseshoe(p, (360, 70), 52)
    return p


def block():
    """A square of 256. The ground is hatched, the vine is left light on it."""
    n = 256
    p = Plate(n, n)
    p.fill([(6, 6), (n - 6, 6), (n - 6, n - 6), (6, n - 6)])
    p.fill([(15, 15), (n - 15, 15), (n - 15, n - 15), (15, n - 15)], 0)
    p.fill([(20, 20), (n - 20, 20), (n - 20, n - 20), (20, n - 20)])
    # Everything below is cut out of the solid.
    ground = Plate(n, n)
    for y in np.arange(24, n - 20, 4.4):
        ground.line([(21, y), (n - 21, y)], 1.35)
    vine = Plate(n, n)
    for sx, sy in ((0, 0), (1, 0), (0, 1), (1, 1)):
        q = Plate(n, n)
        first, _ = roll(q, (55, 55), 25, -np.pi * .5, 1.7, way=-1, thick=.18)
        # From the roll in the corner a stem runs along each side, with leaves, to meet its twin.
        for turned in (False, True):
            stem = bezier(first if not turned else (30, 60), (78, 26) if not turned else (26, 82), (96, 44) if not turned else (44, 100), (128, 36) if not turned else (36, 128), 60)
            q.line(stem, np.linspace(4.4, 2.6, 60))
            for i, side in ((22, 1), (34, -1), (46, 1)):
                way_ = np.arctan2(*(stem[i + 1] - stem[i])[::-1])
                leaf(q, stem[i], way_ + side * .7, 21, 9, bend=-.3 * side, vein=False)
        q.dot((128, 36), 4)
        q.dot((36, 128), 4)
        part = q.image
        if sx:
            part = part.transpose(Image.FLIP_LEFT_RIGHT)
        if sy:
            part = part.transpose(Image.FLIP_TOP_BOTTOM)
        vine.image.paste(255, (0, 0), part)
    # The middle stays calm for the number.
    yy, xx = np.mgrid[0:n * FINE, 0:n * FINE] / FINE
    away = np.hypot((xx - n / 2) / 74, (yy - n / 2) / 80)
    calm = np.clip((away - .92) / .16, 0, 1)
    solid = np.asarray(p.image).astype(np.float32) / 255
    cut = np.maximum(np.asarray(vine.image).astype(np.float32) / 255 * .92, np.asarray(ground.image).astype(np.float32) / 255 * .55) * calm
    inside = (xx > 20) & (xx < n - 20) & (yy > 20) & (yy < n - 20)
    p.image = Image.fromarray((np.where(inside, solid * (1 - cut), solid) * 255).astype(np.uint8), "L")
    return p


def corner():
    p = Plate(200, 200)
    p.line([(8, 8), (8, 196)], 5)
    p.line([(8, 8), (196, 8)], 5)
    p.line([(19, 19), (19, 196)], 1.8)
    p.line([(19, 19), (196, 19)], 1.8)
    q = Plate(200, 200)
    scroll(q, (26, 128), -np.pi * .46, 30, 1.7, way=1, thick=.14)
    leaf(q, (27, 124), np.pi * .5, 40, 13)
    p.image.paste(255, (0, 0), q.image)
    p.image.paste(255, (0, 0), q.image.transpose(Image.TRANSPOSE))
    p.dot((34, 34), 7)
    return p


def damask():
    """A net of laurel, and in every mesh of it a shoe between two branches. Each row is moved by half a mesh."""
    w, h, over = 384, 512, 64
    p = Plate(w + 2 * over, h + 2 * over)
    at = lambda x, y: (x + over, y + over)
    # The left half: the net from one knot down to the next, and what fills the mesh.
    branch(p, at(192, 4), (at(192, 104), at(0, 150)), at(0, 250), 10, 40, 16, first=.05)
    branch(p, at(0, 260), (at(0, 360), at(192, 406)), at(192, 506), 10, 40, 16, first=.05)
    branch(p, at(186, 366), (at(128, 372), at(88, 318)), at(96, 214), 7, 38, 15)
    leaf(p, at(190, 184), -np.pi * .72, 50, 19, bend=.3)
    mirrored(p)
    leaf(p, at(192, 190), -np.pi * .5, 74, 26, bend=0)
    horseshoe(p, at(192, 268), 50)
    for y in (92, 398):
        p.dot(at(192, y), 6)
    # What reaches over an edge comes in again on the other side, and the next row lies half a mesh further.
    a, (W, H, o) = np.asarray(p.image), (w * FINE, h * FINE, over * FINE)
    tile = np.zeros((H, W), np.uint8)
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            ys, xs = slice(max(0, o + dy * H), min(a.shape[0], o + dy * H + H)), slice(max(0, o + dx * W), min(a.shape[1], o + dx * W + W))
            part = a[ys, xs]
            y, x = ys.start - (o + dy * H), xs.start - (o + dx * W)
            tile[y:y + part.shape[0], x:x + part.shape[1]] = np.maximum(tile[y:y + part.shape[0], x:x + part.shape[1]], part)
    p.size, p.image = (w, h), Image.fromarray(np.maximum(tile, np.roll(tile, (H // 2, W // 2), (0, 1))))
    return p


def main():
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    a.add_argument("--out", default="assets/prints/ornaments")
    out = a.parse_args().out
    os.makedirs(out, exist_ok=True)
    for make in (head, tail, block, corner):
        make().save(f"{out}/{make.__name__}.webp")
    damask().save(f"{out}/damask.webp", tiled=True)
    print()


if __name__ == "__main__":
    main()
