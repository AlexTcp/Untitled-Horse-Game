"""Paints the map of the country between two meets: ink on paper, and three sets of watercolours, one for each meet.

    python tools/prints/country_map.py [--only lie,things,paint] [--look sheet.png [--fine 43]]

`ink.webp` holds the lines of the pen (red: black ink, green: burgundy ink, blue: how wet the paper is, for the glint on the water),
`spring.webp`, `summer.webp` and `fall.webp` the washes under them, and `lie.webp` the lie of the land: its height, and under that when the
vans have turned the season there on each of the two ways, in two bytes and quarters of 65535. The game lays them over each other (`game/Road/country.gdshader`). What
stands on the map goes into assets/models/country.json. Everything is drawn by this file from data/country.json; no picture
goes into it. Letters: Playfair Display (OFL, assets/fonts).
"""
import argparse, json, os, sys, time
from concurrent.futures import ThreadPoolExecutor
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage
from scipy.spatial import cKDTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from country import Country, Things, ROOT, MEADOW, WHEAT, PLOUGHED, GREENS, ORCHARD, HAY, PASTURE, noise, smooth, scatter, spline, lengths

FONTS = os.path.join(ROOT, "assets", "fonts")
PAPER = np.array([0xF6, 0xEC, 0xD4]) / 255


def colours(text):
    return np.array([[int(c[i:i + 2], 16) / 255 for i in (0, 2, 4)] for c in text.split()])


# What the paint box holds: for each kind of field its two colours, then meadow, floor of the woods, foot and top of the hills, sand, town, sea, lake.
BOX = {
    "spring": dict(fields=[colours("b6cc74 a4c065"), colours("a9c662 bcd27c"), colours("b98f68 a87c58"), colours("8fb65c 9fc46b"), colours("c5d68c f0c9cc"), colours("d8dc7e ecd968"), colours("a8c46c b9d07e")], meadow=colours("b4ca76 a2bd68"), wood=colours("90ac62 a4b86c"),
                   hill=colours("a9b878 b7a68a"), sand=colours("eed9a8 e2c78f"), town=colours("e6cfa8 dcb996"), sea=colours("8dbab8 a9cdc4"), lake=colours("7fb0bd a0c8cc")),
    "summer": dict(fields=[colours("8fae58 7f9f4e"), colours("e6c35c d6ab48"), colours("c9b06c b99a5a"), colours("6d9a48 7dab55"), colours("8caa58 7c9c4c"), colours("d2c468 bfb45c"), colours("88a854 9ab864")], meadow=colours("8aa956 7a9b4e"), wood=colours("5f8646 729650"),
                   hill=colours("86a05a a89c76"), sand=colours("efd79c e0c184"), town=colours("e5cba0 d9b28c"), sea=colours("5f9fae 82b8bd"), lake=colours("4f94ae 78b2c0")),
    "fall": dict(fields=[colours("b5a452 a08f46"), colours("deb968 cda354"), colours("93694a 7f583e"), colours("a89a48 8f8a42"), colours("c98a3c b5702f"), colours("c9b05a b8984c"), colours("a99c50 bcab5e")], meadow=colours("b2a350 a08e48"), wood=colours("b86e30 cf9238"),
                 hill=colours("ab8444 9c7a5c"), sand=colours("e8cf9c d9ba82"), town=colours("e0c39a d2a884"), sea=colours("6f979e 93b1b0"), lake=colours("6490a0 8fb0b4")),
}


def font(name, size, weight=None):
    f = ImageFont.truetype(os.path.join(FONTS, name), max(4, int(round(size))))
    if weight:
        f.set_variation_by_axes([weight])
    return f


class Map:
    def __init__(self, fine):
        self.land = Country()
        self.fine = fine                                            # points of the picture for a metre of the map
        self.w, self.h = int(round(self.land.wide * fine / 4)) * 4, int(round(self.land.high * fine / 4)) * 4
        self.x = ((np.arange(self.w) + 0.5) / fine - self.land.wide / 2).astype(np.float32)
        self.z = ((np.arange(self.h) + 0.5) / fine - self.land.high / 2).astype(np.float32)
        self.ink, self.red = np.ones((self.h, self.w), np.float32), np.ones((self.h, self.w), np.float32)

    # ---- Helpers ----

    def at(self, points):
        """Places of the map as points of the picture."""
        p = np.asarray(points, float)
        return np.stack([(p[..., 0] + self.land.wide / 2) * self.fine - 0.5, (p[..., 1] + self.land.high / 2) * self.fine - 0.5], -1)

    def soft(self, size, seed):
        """Soft noise over the whole map."""
        step = max(1, int(size * self.fine / 7))
        xs, zs = np.arange(0, self.w + step, step), np.arange(0, self.h + step, step)
        x, z = np.meshgrid(xs / self.fine, zs / self.fine)
        return self.grown(noise(x, z, size, seed), step)

    def grown(self, small, step):
        grid = np.meshgrid(np.arange(self.h) / step, np.arange(self.w) / step, indexing="ij")
        return ndimage.map_coordinates(small.astype(np.float32), grid, order=1, mode="nearest").astype(np.float32)

    def coarse(self, what, step=8):
        """Something of the country, asked for at every eighth point."""
        x, z = np.meshgrid(np.arange(0, self.w + step, step) / self.fine - self.land.wide / 2, np.arange(0, self.h + step, step) / self.fine - self.land.high / 2)
        return self.grown(what(x, z), step)

    def far_from(self, mask):
        """Metres to the edge of a shape, below 0 inside it."""
        return ((ndimage.distance_transform_edt(~mask) - ndimage.distance_transform_edt(mask)) / self.fine).astype(np.float32)

    def shape(self, draw):
        image = Image.new("L", (self.w, self.h), 0)
        draw(ImageDraw.Draw(image))
        return np.asarray(image) > 127

    def ring(self, points):
        return lambda d: d.polygon([tuple(p) for p in self.at(points)], fill=255)

    def rope(self, line, half):
        """A line with a width of its own at every point."""
        def draw(d):
            for (x, y), r in zip(self.at(line), np.broadcast_to(np.asarray(half) * self.fine, len(line))):
                d.ellipse((x - r, y - r, x + r, y + r), fill=255)
        return draw

    def line(self, far, half, dark=1.0, on=None):
        """The pen along the edge of a shape: `half` its width in points of the picture."""
        press = np.clip(half - np.abs(far) * self.fine + 0.5, 0, 1) * dark
        if on is not None:
            press = press * on
        self.ink *= 1 - np.clip(press, 0, 1)

    # ---- The country ----

    def survey(self):
        c = self.land
        self.rough = [self.soft(1.4, 41), self.soft(0.45, 42), self.soft(0.13, 43), self.soft(3.4, 44)]
        self.high = self.coarse(c.hills)
        self.town = self.coarse(c.town)
        self.trees = self.coarse(c.wood)
        shake = 0.018 * self.rough[1] + 0.010 * self.rough[2]
        self.sea = self.far_from(self.shape(self.ring(c.sea))) + shake
        self.lake = self.far_from(self.shape(self.ring(c.lake))) + shake
        def rivers(d):
            for line, (low, high) in c.rivers:
                self.rope(line, np.linspace(low, high, len(line)))(d)
        self.river = self.far_from(self.shape(rivers)) + 0.5 * shake
        self.water = np.minimum(np.minimum(self.sea, self.lake), self.river)
        x, z = np.meshgrid(self.x[::4], self.z[::4])
        d, _ = cKDTree(c.road[:, :2]).query(np.stack([x.ravel(), z.ravel()], 1), workers=-1)
        self.road = self.grown(d.reshape(x.shape).astype(np.float32), 4) + 0.004 * self.rough[2]
        self.lane = self.far_from(self.shape(lambda d: [d.line([tuple(p) for p in self.at(l)], fill=255) for l in c.lanes]))
        self.rail = self.far_from(self.shape(lambda d: d.line([tuple(p) for p in self.at(c.railway)], fill=255)))
        x, z = np.meshgrid(self.x, self.z)
        self.track, self.which = [a.astype(np.float32) for a in c.track(x, z)]
        # Fields.
        self.field = np.empty(x.shape, np.int32)
        self.hedge, self.u, self.v = (np.empty(x.shape, np.float32) for _ in range(3))
        def rows(a):
            self.field[a:a + 128], self.hedge[a:a + 128], self.u[a:a + 128], self.v[a:a + 128] = c.field(x[a:a + 128], z[a:a + 128])
        with ThreadPoolExecutor(8) as pool:
            list(pool.map(rows, range(0, self.h, 128)))
        # Farmed is what is neither water nor wood, town, track nor steep.
        free = np.minimum.reduce([self.water - 0.09, self.road - 0.13, self.lane - 0.10, self.rail - 0.12, self.track - 0.28])
        self.farmed = np.minimum(np.minimum(free, self.hedge), np.minimum(-self.trees * 0.5 - 0.02, np.minimum((0.42 - self.high) * 0.6, (0.30 - self.town) * 0.7)))

    # ---- Colour ----

    def washes(self, year):
        box = BOX[year]
        paint = np.ones((self.h, self.w, 3), np.float32)
        slow, mid, fine, broad = self.rough
        grain = np.random.default_rng(5).normal(0, 1, (self.h, self.w)).astype(np.float32)
        grain = ndimage.gaussian_filter(grain, 0.9) * 1.9

        def lay(two, mix, inside, strength=1.0, rim=0.045, wet=0.34):
            """One wash: two colours that run into each other, darker where the paint dried last."""
            edge = np.clip(inside * self.fine / 1.6, 0, 1)
            tone = np.clip(0.80 + 0.15 * slow + 0.07 * mid + 0.035 * grain + wet * np.exp(-np.square(np.maximum(inside, 0) / rim)), 0.25, 1.25) * strength
            colour = two[0] + (two[1] - two[0]) * np.clip(0.5 + 0.5 * mix, 0, 1)[..., None]
            layer = 1 - (1 - colour) * tone[..., None]
            return edge[..., None], layer.astype(np.float32)

        def over(edge, layer):
            nonlocal paint
            paint = paint * (1 - edge) + layer * edge

        # Open meadow everywhere, then field for field.
        over(*lay(box["meadow"], 0.7 * broad + 0.5 * slow, np.full_like(slow, 9), 0.86))
        c = self.land
        tone = c.field_tones[self.field].astype(np.float32)
        for kind in range(7):
            on = np.where(c.field_kinds[self.field] == kind, self.farmed, -1)
            over(*lay(box["fields"][kind], 0.75 * tone + 0.35 * slow, on - 0.016, 1.0 + 0.10 * tone))
        # Hills: brown at the top, cold in their shade.
        dz, dx = np.gradient(ndimage.gaussian_filter(self.high, self.fine * 0.10), 1 / self.fine)
        rise = smooth(0.24, 1.15, self.high + 0.12 * mid)
        layer = lay(box["hill"], np.clip(self.high * 1.5 - 1.4, -1, 1) + 0.4 * mid, np.full_like(slow, 9))[1]
        over(np.clip(rise, 0, 1)[..., None].astype(np.float32), layer)
        shade = np.clip((dx * 0.75 + dz * 0.35) * -0.55, 0, 0.55)[..., None]
        paint *= 1 - shade * (1 - np.array([0.56, 0.58, 0.74], np.float32))
        light = np.clip((dx * 0.75 + dz * 0.35) * 0.30, 0, 0.35)[..., None]
        paint = paint + (1 - paint) * light * 0.55
        over(*lay(box["wood"], 0.9 * mid + 0.5 * slow, np.where(self.high < 9, self.trees * 0.55, -1), 1.06))
        over(*lay(box["town"], 0.6 * mid, np.minimum(self.town - 0.62 + 0.18 * slow + 0.06 * mid, self.water - 0.02), 0.62, 0.03))
        # Sand along the sea, then the water: strongest at its edge, as old maps have it.
        over(*lay(box["sand"], mid, np.minimum(0.34 + 0.12 * slow - self.sea, self.sea + 0.05), 0.9))
        for far, two in ((self.sea, box["sea"]), (self.lake, box["lake"]), (self.river, box["lake"])):
            deep = np.exp(-np.maximum(-far, 0) / 0.50)
            edge, layer = lay(two, 1 - 2.2 * deep + 0.3 * slow, -far, 1.0, 0.05, 0.20)
            over(edge, 1 - (1 - layer) * (0.66 + 0.44 * deep)[..., None])
        # The ways are left out in the paint, nearly.
        for far, half, two in ((self.lane, 0.040, colours("efe0bb e8d5a8")), (self.road, 0.092, colours("f6e6bd efd9a6")), (self.rail, 0.052, colours("cdbb9a bfaa88"))):
            over(np.clip((half - far) * self.fine + 0.5, 0, 1)[..., None], lay(two, slow, half - far, 0.95, 0.018, 0.22)[1])
        self.courses(over, lay, box, year)
        return paint

    def courses(self, over, lay, box, year):
        """The tracks: a ring of dirt round a green infield, inside or outside it the grass course, a pond, and a mown apron round it all."""
        turf = colours({"spring": "8fbe52 9cc860", "summer": "6fa244 7cae50", "fall": "8fa246 9cac50"}[year])
        slow, mid = self.rough[0], self.rough[1]
        over(np.clip((0.26 - self.track) * self.fine, 0, 1)[..., None], lay(turf, mid, 0.26 - self.track, 0.80)[1])
        over(np.clip((0.02 - self.track) * self.fine, 0, 1)[..., None], lay(colours("d3a071 c48d5c"), mid, 0.02 - self.track, 1.0, 0.03)[1])
        inner = -self.track - 0.20
        over(np.clip(inner * self.fine, 0, 1)[..., None], lay(turf, 0.5 * mid + 0.5, inner, 1.0, 0.03)[1])
        for number, track in enumerate(self.land.tracks.values()):
            along, across = self.land.seen_from(track, *np.meshgrid(self.x, self.z))
            pond = (0.13 - np.hypot(along + 0.35, (across + 0.02) * 2.4) * 0.42 + 0.03 * mid).astype(np.float32)
            pond = np.where(self.which == number, pond, -1)
            over(np.clip(pond * self.fine, 0, 1)[..., None], lay(box["lake"], mid, pond, 1.0, 0.03)[1])

    # ---- The pen ----

    def draw(self):
        slow, mid, fine, broad = self.rough
        c, k = self.land, self.fine / 85
        x, z = np.meshgrid(self.x, self.z)
        press = 1 + 0.35 * mid + 0.25 * fine
        dry = np.minimum(self.water - 0.03, 9)
        # What stands on the fields: furrows, stooks, dots, tufts. The pen follows the lie of the field.
        u, v = self.u, self.v
        kind = c.field_kinds[self.field]
        inside = smooth(0.045, 0.075, self.farmed)
        def rows(apart, half, across=v):
            wave = np.abs((across / apart) % 1 - 0.5) * apart * self.fine
            return np.clip(half * k * press + 0.5 - wave, 0, 1)
        def dashes(apart, share, along=u, across=v, wide=0.11):
            shift = np.floor(across / wide) * 0.37
            return (np.abs((along / apart + shift) % 1 - 0.5) < share / 2).astype(np.float32)
        worn = smooth(-0.75, -0.1, slow + 0.6 * mid)
        for what, strokes, dark in (
            (PLOUGHED, rows(0.085, 0.62), 0.62), (WHEAT, rows(0.11, 0.62, v) * dashes(0.10, 0.45, wide=0.11), 0.52), (GREENS, rows(0.12, 0.75) * dashes(0.075, 0.55, wide=0.12), 0.46),
            (HAY, rows(0.20, 0.55), 0.34), (MEADOW, rows(0.16, 0.7, z + 0.03 * mid) * dashes(0.23, 0.16, x, z, 0.16), 0.50), (PASTURE, rows(0.24, 0.7, z + 0.03 * mid) * dashes(0.31, 0.12, x, z, 0.24), 0.50)):
            self.ink *= 1 - np.where(kind == what, strokes * inside * worn * dark, 0)
        # Hedges, with gates and gaps.
        on = smooth(0.03, 0.07, np.minimum.reduce([dry - 0.05, self.road - 0.13, self.lane - 0.09, self.track - 0.28, -self.trees * 0.5 + 0.02, (0.46 - self.high) * 0.6, (0.34 - self.town) * 0.7]))
        self.line(self.hedge, 0.85 * k * press, 0.66, on * smooth(-0.62, -0.42, mid + 0.4 * slow))
        # Water: its bank, and the lines that follow it outward, fainter and fainter.
        for far, reach in ((self.sea, 9), (self.lake, 7), (self.river, 0)):
            self.line(far, 1.25 * k * press, 0.95)
            at = 0.0
            for n in range(reach):
                at += 0.060 + 0.026 * n
                self.line(far + at + 0.010 * mid * n, (0.72 - 0.035 * n) * k, 0.62 - 0.055 * n, smooth(-0.95 + 0.13 * n, -0.70 + 0.13 * n, slow * 0.7 + mid * 0.5))
        # Short waves out at sea, ripples on the lake.
        wave = np.abs(((z + 0.018 * np.sin(x * 21)) / 0.33) % 1 - 0.5) * 0.33 * self.fine
        self.ink *= 1 - np.clip(0.75 * k + 0.5 - wave, 0, 1) * dashes(1.05, 0.17, x, z, 0.33) * smooth(0.95, 1.1, -self.sea) * 0.55
        self.ink *= 1 - np.clip(0.65 * k + 0.5 - wave, 0, 1) * dashes(0.9, 0.12, x, z, 0.33) * smooth(0.85, 1.0, -self.lake) * 0.45
        # Sand, stippled.
        rng = np.random.default_rng(3)
        dots = ndimage.maximum_filter((rng.random((self.h // 2, self.w // 2)) < 0.012).astype(np.float32), size=2 if k > 0.8 else 1)
        dots = np.kron(dots, np.ones((2, 2), np.float32))
        self.ink *= 1 - 0.5 * dots * smooth(0.36, 0.05, self.sea) * smooth(0.02, 0.05, self.sea)
        # Ways: two lines with the light road between them. Where they cross the water there are bridges.
        clear = np.minimum.reduce([(self.road - 0.092), (self.lane - 0.040)])
        for far, half, thick in ((self.lane, 0.040, 0.72), (self.road, 0.092, 1.25)):
            wipe = np.clip((half - far) * self.fine + 0.5, 0, 1)
            self.ink = self.ink * (1 - wipe) + wipe
        self.line(clear, 0.85 * k * press, 0.85, None)
        self.line(self.road - 0.092, 1.05 * k * press, 0.9)
        # Wheel tracks on the high road.
        self.line(self.road - 0.034, 0.5 * k, 0.28, smooth(-0.1, 0.3, mid + 0.5 * slow))
        # The railway: one line with sleepers.
        along, _ = cKDTree(c.railway[:, :2]).query(np.stack([x[::2, ::2].ravel(), z[::2, ::2].ravel()], 1), k=1, distance_upper_bound=0.2, workers=-1), None
        run = lengths(c.railway)
        number = np.minimum(along[1], len(run) - 1).reshape(x[::2, ::2].shape)
        run = np.kron(run[number], np.ones((2, 2)))[:self.h, :self.w]
        self.line(self.rail - 0.022, 0.8 * k, 0.9)
        self.ink *= 1 - np.clip((0.062 - self.rail) * self.fine, 0, 1) * (np.abs((run / 0.085) % 1 - 0.5) < 0.17) * 0.75
        self.hachures()
        # Rails of the tracks.
        for off, thick, dark in ((0.02, 1.3, 0.95), (-0.20, 1.1, 0.9), (0.26, 0.7, 0.45)):
            self.line(self.track - off, thick * k * press if thick < 1 else thick * k, dark)
        self.line(self.track + 0.09, 0.5 * k, 0.30, smooth(-0.2, 0.2, mid))
        self.wet = np.clip(-self.water * self.fine + 0.5, 0, 1)

    def hachures(self):
        """Strokes down the slopes: long and close where it is steep, and heavier on the side away from the light."""
        rng = np.random.default_rng(9)
        c, over = self.land, 2
        image = Image.new("L", (self.w * over, self.h * over), 0)
        d = ImageDraw.Draw(image)
        high = ndimage.gaussian_filter(self.high, self.fine * 0.06)
        dz, dx = np.gradient(high, 1 / self.fine)
        x, z = scatter(rng, -c.wide / 2, -c.high / 2, c.wide / 2, c.high / 2, 0.082)
        def seen(field, px, pz):
            i = np.clip(((pz + c.high / 2) * self.fine).astype(int), 0, self.h - 1), np.clip(((px + c.wide / 2) * self.fine).astype(int), 0, self.w - 1)
            return field[i]
        steep = np.hypot(seen(dx, x, z), seen(dz, x, z))
        keep = (steep > 0.30) & (seen(high, x, z) > 0.16) & (seen(self.road, x, z) > 0.16) & (seen(self.water, x, z) > 0.1) & (rng.random(len(x)) < np.clip(steep * 1.1, 0.25, 1))
        for px, pz, s in zip(x[keep], z[keep], steep[keep]):
            line, long_ = [], min(0.36, 0.10 + 0.16 * s) * rng.uniform(0.7, 1.2)
            qx, qz = px, pz
            for _ in range(7):
                line.append((qx, qz))
                gx, gz = float(seen(dx, np.array([qx]), np.array([qz]))[0]), float(seen(dz, np.array([qx]), np.array([qz]))[0])
                n = max(1e-4, np.hypot(gx, gz))
                qx, qz = qx - gx / n * long_ / 6, qz - gz / n * long_ / 6
            gx, gz = float(seen(dx, np.array([px]), np.array([pz]))[0]), float(seen(dz, np.array([px]), np.array([pz]))[0])
            away = np.clip(-(gx * 0.8 + gz * 0.45) / max(1e-4, np.hypot(gx, gz)) * -1, -1, 1)
            thick = (0.9 + 1.0 * max(0, -away)) * self.fine / 85 * over
            p = self.at(np.array(line)) * over
            way = np.gradient(p, axis=0)
            way /= np.linalg.norm(way, axis=1, keepdims=True) + 1e-6
            side = np.stack([-way[:, 1], way[:, 0]], 1) * (thick * np.array([0.5, 1, 0.95, 0.8, 0.6, 0.4, 0.15]) / 1.1)[:, None]
            d.polygon([tuple(q) for q in np.concatenate([p + side, (p - side)[::-1]])], fill=int(150 + 60 * max(0, -away)))
        self.ink *= 1 - np.asarray(image.resize((self.w, self.h), Image.BOX), np.float32) / 255 * 0.85

    # ---- Letters, frame and the rest of the ornaments ----

    def letters(self):
        c, f, over = self.land, self.fine, 2
        size = (self.w * over, self.h * over)
        # One picture for the paper laid over the map, one for each ink.
        blank, black, red = (Image.new("L", size, 0) for _ in range(3))
        db, dk, dr = (ImageDraw.Draw(i) for i in (blank, black, red))
        P = lambda pts: [tuple(p) for p in (self.at(np.asarray(pts, float)) * over)]
        px = lambda metres: metres * f * over

        def word(text, at, high, name="PlayfairDisplay.ttf", weight=700, spread=0.0, arch=0.0, ink=dk, turn=0.0, halo=0.0, tone=255):
            """Letter for letter, wider apart than set, on an arch if need be. `high` is the size of the letters in metres."""
            fnt = font(name, px(high), weight)
            widths = [fnt.getlength(text[:i + 1]) - fnt.getlength(text[:i]) + px(spread) for i in range(len(text))]
            total = sum(widths) - px(spread)
            run = -total / 2
            for letter, wide in zip(text, widths):
                mid = run + (wide - px(spread)) / 2
                run += wide
                angle = turn + (np.degrees(arch * mid / total) if arch else 0)
                a = np.radians(turn)
                lift = (arch * mid * mid / total / 2) if arch else 0
                pos = np.array(P([at])[0]) + np.array([mid * np.cos(a) - lift * np.sin(a), mid * np.sin(a) + lift * np.cos(a)])
                tile = Image.new("L", (int(px(high) * 2.4), int(px(high) * 2.4)), 0)
                ImageDraw.Draw(tile).text((tile.width / 2, tile.height / 2), letter, font=fnt, fill=tone, anchor="mm" if False else "ls")
                # Set on the base line in the middle of the tile, then turned about that point.
                box = tile.width / 2
                tile = Image.new("L", tile.size, 0)
                ImageDraw.Draw(tile).text((box - fnt.getlength(letter) / 2, box + px(high) * 0.35), letter, font=fnt, fill=tone, anchor="ls")
                tile = tile.rotate(-angle, Image.BICUBIC)
                where = (int(pos[0] - box), int(pos[1] - box))
                if halo:
                    wide_ = tile.point(lambda v: 255 if v > 60 else 0)
                    arr = ndimage.distance_transform_edt(np.asarray(wide_) == 0) < px(halo)
                    glow = Image.fromarray((arr * 235).astype(np.uint8))
                    blank.paste(Image.new("L", tile.size, 235), where, glow)
                (ink is dk and black or red).paste(Image.new("L", tile.size, 255), where, tile)
            return total

        def ribbon(text, at, high, under=""):
            """A track's name on a band with folded ends."""
            fnt = font("PlayfairDisplay.ttf", px(high), 750)
            half = sum(fnt.getlength(t) for t in text) / 2 / over / f + 0.34
            x, z = at
            bend = lambda u, v: (x + u, z + v + 0.10 * (u / half) ** 2)
            tall = high * 0.82
            for side in (-1, 1):
                tail = [bend(side * (half - 0.26), -tall + 0.15), bend(side * (half + 0.42), -tall + 0.18), bend(side * (half + 0.22), 0.18), bend(side * (half + 0.42), tall + 0.18), bend(side * (half - 0.26), tall + 0.15)]
                db.polygon(P(tail), fill=255)
                dk.line(P(tail + tail[:1]), fill=255, width=int(px(0.018)), joint="curve")
                fold = [bend(side * half, tall), bend(side * (half - 0.26), tall + 0.15), bend(side * (half - 0.26), tall)]
                dk.polygon(P(fold), fill=255)
                for i in range(5):
                    dk.line(P([bend(side * (half + 0.03 + i * 0.05), -tall + 0.20), bend(side * (half + 0.03 + i * 0.05), tall * (0.9 - i * 0.28) + 0.14)]), fill=170, width=int(px(0.010)))
            us = np.linspace(-half, half, 40)
            band = [bend(u, -tall) for u in us] + [bend(u, tall) for u in us[::-1]]
            db.polygon(P(band), fill=255)
            dk.polygon(P(band), fill=0)
            dr.polygon(P(band), fill=0)
            dk.line(P(band + band[:1]), fill=255, width=int(px(0.022)), joint="curve")
            word(text, (x, z + 0.01), high, weight=750, arch=0.20 / half * 1.0, ink=dr)
            if under:
                word(under, (x, z + tall + 0.30), high * 0.50, "PlayfairDisplay-Italic.ttf", 500, 0.02, 0.10, dk, halo=0.06)

        for t in c.data["tracks"]:
            ribbon(t["name"], t["sign"], 0.54, t["under"])
        italic = "PlayfairDisplay-Italic.ttf"
        for name, at, high, turn, arch in c.data["names"]:
            word(name, at, high, italic, 600, 0.02 if high < 0.4 else 0.14, arch, dk, turn, halo=0.06)
        for t in c.towns:
            if "name" in t:
                word(t["name"], t["sign"], 0.32, italic, 600, 0.015, 0, dk, halo=0.07)

        self.compass(dk, dr, db, P, px)
        self.cartouche(dk, dr, db, P, px, word)
        self.frame(dk, dr, db, P, px)
        shrink = lambda image: np.asarray(image.resize((self.w, self.h), Image.BOX), np.float32) / 255
        cover, black, red = shrink(blank), shrink(black), shrink(red)
        self.cover = cover
        self.ink = self.ink * (1 - cover) + cover
        self.ink *= 1 - black * 0.96
        self.red = 1 - red * 0.97

    @staticmethod
    def compass(dk, dr, db, P, px):
        x, z, r = -22.0, 11.75, 1.12
        ring = lambda rad: [(x + rad * np.sin(a), z - rad * np.cos(a)) for a in np.linspace(0, 2 * np.pi, 73)]
        dk.line(P(ring(r * 0.60)), fill=255, width=int(px(0.016)))
        dk.line(P(ring(r * 0.66)), fill=255, width=int(px(0.010)))
        for n in range(16):
            a = n * np.pi / 8
            far = r * (1.0 if n % 4 == 0 else 0.74 if n % 2 == 0 else 0.56)
            near = r * (0.17 if n % 4 == 0 else 0.15 if n % 2 == 0 else 0.13)
            tip = (x + far * np.sin(a), z - far * np.cos(a))
            for side, ink in ((-1, 0), (1, 255)):
                b = a + side * np.pi / (8 if n % 2 == 0 else 16)
                foot = (x + near * 1.25 * np.sin(b), z - near * 1.25 * np.cos(b))
                db.polygon(P([tip, foot, (x, z)]), fill=255)
                dk.polygon(P([tip, foot, (x, z)]), fill=ink)
                if ink and n == 0:
                    dk.polygon(P([tip, foot, (x, z)]), fill=0)
                    dr.polygon(P([tip, foot, (x, z)]), fill=255)
                dk.line(P([tip, foot, (x, z), tip]), fill=255, width=int(px(0.012)))

    @staticmethod
    def cartouche(dk, dr, db, P, px, word):
        x, z = 19.0, 10.05
        half, tall = 3.7, 1.75
        def round_(grow):
            a = np.linspace(0, 2 * np.pi, 121)
            return [(x + (half + grow) * np.sign(np.cos(t)) * abs(np.cos(t)) ** 0.55, z + (tall + grow) * np.sign(np.sin(t)) * abs(np.sin(t)) ** 0.55) for t in a]
        db.polygon(P(round_(0.10)), fill=255)
        for ink in (dk, dr):
            ink.polygon(P(round_(0.10)), fill=0)
        dk.line(P(round_(0.10)), fill=255, width=int(px(0.040)))
        dk.line(P(round_(0.0)), fill=255, width=int(px(0.014)))
        dr.line(P(round_(-0.09)), fill=255, width=int(px(0.022)))
        word("The Circuit", (x, z - 0.52), 1.02, "PlayfairDisplay.ttf", 850, 0.02, 0.16, dr)
        word("four tracks and the roads between them", (x, z + 0.42), 0.34, "PlayfairDisplay-Italic.ttf", 500, 0.015, 0, dk)
        # Miles, in black and white.
        n, long_ = 6, 3.6
        for i in range(n):
            a, b = x - long_ / 2 + long_ * i / n, x - long_ / 2 + long_ * (i + 1) / n
            box = [(a, z + 0.86), (b, z + 0.86), (b, z + 0.97), (a, z + 0.97)]
            if i % 2 == 0:
                dk.polygon(P(box), fill=255)
            dk.line(P(box + box[:1]), fill=255, width=int(px(0.014)))
        for i, name in ((0, "0"), (3, "15"), (6, "30 miles")):
            word(name, (x - long_ / 2 + long_ * i / n + (0.26 if i == 6 else 0), z + 1.24), 0.24, "PlayfairDisplay.ttf", 500, 0.01, 0, dk)

    def frame(self, dk, dr, db, P, px):
        w, h = self.land.wide / 2, self.land.high / 2
        def box(off):
            return [(-w + off, -h + off), (w - off, -h + off), (w - off, h - off), (-w + off, h - off), (-w + off, -h + off)]
        # The margin of the sheet stays bare.
        for ink in (dk, dr):
            ink.line(P(box(0.23)), fill=0, width=int(px(0.50)))
        db.line(P(box(0.23)), fill=255, width=int(px(0.50)))
        db.line(P(box(0.60)), fill=255, width=int(px(0.26)))
        dk.line(P(box(0.45)), fill=255, width=int(px(0.045)))
        dk.line(P(box(0.52)), fill=255, width=int(px(0.012)))
        dk.line(P(box(0.68)), fill=255, width=int(px(0.012)))
        dk.line(P(box(0.73)), fill=255, width=int(px(0.022)))
        for i in range(-24, 24):
            if i % 2 == 0:
                for side in (-1, 1):
                    a, b = max(-w + 0.52, i), min(w - 0.52, i + 1)
                    dk.polygon(P([(a, side * (h - 0.52)), (b, side * (h - 0.52)), (b, side * (h - 0.68)), (a, side * (h - 0.68))]), fill=255)
        for i in range(-14, 14):
            if i % 2 == 0:
                for side in (-1, 1):
                    a, b = max(-h + 0.52, i), min(h - 0.52, i + 1)
                    if b > a:
                        dk.polygon(P([(side * (w - 0.52), a), (side * (w - 0.52), b), (side * (w - 0.68), b), (side * (w - 0.68), a)]), fill=255)

    # ---- What comes out ----

    def lie(self, path, step=0.125):
        """Height and turn of the season at every eighth of a metre, from the left at the back to the right in front."""
        c = self.land
        x, z = np.meshgrid(np.arange(0, c.wide + step / 2, step) - c.wide / 2, np.arange(0, c.high + step / 2, step) - c.high / 2)
        high = c.height(x, z)
        turns = [ndimage.gaussian_filter(c.turn(x, z, leg), 0.35 / step) for leg in (1, 2)]
        all_ = np.concatenate([high, *(turn + 1 for turn in turns)])
        assert all_.min() >= 0 and all_.max() < 4
        all_ = np.round(all_ / 4 * 65535).astype(np.uint16)
        Image.fromarray(np.dstack([all_ >> 8, all_ & 255, np.zeros_like(all_)]).astype(np.uint8)).save(path, lossless=True, exact=True, method=6)
        print("highest", round(float(high.max()), 2), "last turned", [round(float(turn.max()), 2) for turn in turns])

    def things(self, path):
        """What stands on the map: for each kind its places, one after the other: x, z, and what else there is to say about them."""
        c, t = self.land, Things(self.land)
        def kinds(rows):
            out = {}
            for kind, *rest in rows:
                out.setdefault(str(kind), []).extend(round(float(v), 2) for v in rest)
            return out
        short = lambda line, every, digits: [round(float(v), digits) for row in list(line[::every]) + [line[-1]] for v in row]
        whole = {"size": [c.wide, c.high], "tracks": [{"id": k, "at": v["at"], "sign": v["sign"], "turn": v["turn"], "long": v["long"], "wide": v["wide"]} for k, v in c.tracks.items()], "trees": kinds(t.trees), "houses": kinds(t.houses), "beasts": kinds(t.beasts),
                 "bridges": [round(float(v), 3) for b in t.bridges for v in b], "legs": [short(leg[:, :2], 2, 3) for leg in c.legs], "railway": short(c.railway[:, :2], 3, 3), "lake": short(c.lake, 6, 2), "sea": short(c.sea, 6, 2)}
        with open(path, "w", encoding="utf-8", newline="\n") as file:
            json.dump(whole, file, separators=(",", ":"))
            file.write("\n")
        print({k: {n: len(v) // (3 if k == "trees" else 4 if k == "houses" else 3) for n, v in whole[k].items()} for k in ("trees", "houses", "beasts")}, len(t.bridges), "bridges")


def picture(array):
    return Image.fromarray((np.clip(array, 0, 1) * 255 + 0.5).astype(np.uint8))


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--out", default=os.path.join(ROOT, "assets", "prints", "map"))
    parser.add_argument("--fine", type=float, default=4096 / 48)
    parser.add_argument("--only", default="lie,things,paint")
    parser.add_argument("--look", help="only join the washes and the ink on one sheet, to look at")
    parser.add_argument("--years", default="spring,summer,fall")
    args = parser.parse_args()
    start = time.time()
    m = Map(args.fine)
    os.makedirs(args.out, exist_ok=True)
    if not args.look and "lie" in args.only:
        m.lie(os.path.join(args.out, "lie.webp"))
    if not args.look and "things" in args.only:
        m.things(os.path.join(ROOT, "assets", "models", "country.json"))
        print(f"placed after {time.time() - start:.0f} s")
    if not args.look and "paint" not in args.only:
        sys.exit()
    m.survey()
    print(f"surveyed {m.w}x{m.h} in {time.time() - start:.0f} s")
    m.draw()
    m.letters()
    print(f"drawn after {time.time() - start:.0f} s")
    years = args.years.split(",")
    if not args.look:
        picture(np.dstack([m.ink, m.red, m.wet * (1 - m.cover)])).save(os.path.join(args.out, "ink.webp"), quality=90, method=6)
    for year in years:
        paint = m.washes(year)
        paint = paint * (1 - m.cover[..., None]) + m.cover[..., None]
        if args.look:
            black = np.array([0x2C, 0x20, 0x18]) / 255
            burgundy = np.array([0x7E, 0x1F, 0x2C]) / 255
            sheet = paint * PAPER
            sheet = black + (sheet - black) * m.ink[..., None]
            sheet = burgundy + (sheet - burgundy) * m.red[..., None]
            name, end = os.path.splitext(args.look)
            picture(sheet).save(f"{name}_{year}{end}")
        else:
            picture(paint).resize((m.w // 2, m.h // 2), Image.BOX).save(os.path.join(args.out, year + ".webp"), quality=90, method=6)
        print(f"{year} after {time.time() - start:.0f} s")
