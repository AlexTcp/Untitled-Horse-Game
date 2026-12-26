"""The country of the map between two meets: where everything lies on it.

`country_map.py` paints the map from this and writes down what stands on it, and the game builds that and drives the vans along
the same roads (`game/Road`). What is placed by hand stands in data/country.json.
"""
import json, os, re
import numpy as np
from scipy.spatial import cKDTree

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
MEADOW, WHEAT, PLOUGHED, GREENS, ORCHARD, HAY, PASTURE = range(7)       # what grows on a field


def read(name):
    """A file of data/, which may hold comments."""
    text = open(os.path.join(ROOT, "data", name + ".json"), encoding="utf-8").read()
    return json.loads(re.sub(r"(^|\s)//.*$", "", text, flags=re.M))


def smooth(low, high, x):
    t = np.clip((np.asarray(x, float) - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


def noise(x, z, size, seed=0):
    """Soft hills from -1 to 1, about `size` metres apart. The same everywhere, for one place or many."""
    x, z = np.asarray(x, float) / size, np.asarray(z, float) / size
    i, j = np.floor(x).astype(np.int64), np.floor(z).astype(np.int64)
    u, v = x - i, z - j
    u, v = u * u * u * (u * (u * 6 - 15) + 10), v * v * v * (v * (v * 6 - 15) + 10)

    def at(a, b):
        h = (a * 374761393 + b * 668265263 + seed * 1442695041) & 0xFFFFFFFF
        h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
        return ((h ^ (h >> 16)) & 0xFFFF) / 32767.5 - 1
    return (at(i, j) * (1 - u) + at(i + 1, j) * u) * (1 - v) + (at(i, j + 1) * (1 - u) + at(i + 1, j + 1) * u) * v


def spline(points, step=0.04, closed=False):
    """A line through all the points, bent as Godot's CubicInterpolate bends it."""
    p = np.asarray(points, float)
    n = len(p)
    out = []
    for i in range(n if closed else n - 1):
        a, b = p[i], p[(i + 1) % n]
        before = p[i - 1] if closed or i > 0 else a
        after = p[(i + 2) % n] if closed or i + 2 < n else b
        t = np.arange(0, 1, step / max(step, np.linalg.norm((b - a)[:2])))[:, None]
        out.append(0.5 * (2 * a + (b - before) * t + (2 * before - 5 * a + 4 * b - after) * t ** 2 + (3 * a - before - 3 * b + after) * t ** 3))
    if not closed:
        out.append(p[-1:])
    return np.concatenate(out)


def lengths(line):
    return np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(line[:, :2], axis=0), axis=1))])


def nearest(x, z, line):
    """How far places are from a line of points, and the number of the point that is nearest."""
    x, z = np.asarray(x, float), np.asarray(z, float)
    far, which = cKDTree(line[:, :2]).query(np.stack([x.ravel(), z.ravel()], 1), workers=-1)
    return far.reshape(x.shape), which.reshape(x.shape)


def inside(x, z, ring):
    """Whether places lie inside a closed line."""
    x, z = np.asarray(x, float), np.asarray(z, float)
    count = np.zeros(x.shape, int)
    a, b = ring, np.roll(ring, -1, 0)
    for (ax, az), (bx, bz) in zip(a, b):
        if az != bz:
            count += ((az > z) != (bz > z)) & (x < (bx - ax) * (z - az) / (bz - az) + ax)
    return count % 2 == 1


class Country:
    def __init__(self):
        d = self.data = read("country")
        names = {t["id"]: t["name"] for t in read("tracks")}
        for t in d["tracks"]:
            t["name"] = names[t["id"]]
        self.wide, self.high = d["size"]
        self.tracks = {t["id"]: t for t in d["tracks"]}
        self.legs = [spline(r["by"]) for r in d["roads"]]
        self.road = np.concatenate(self.legs)
        self.lanes = [spline(p) for p in d["lanes"]]
        self.rivers = [(spline(r["by"]), r["wide"]) for r in d["rivers"]]
        self.sea, self.lake = spline(d["sea"], 0.08, closed=True), spline(d["lake"], 0.08, closed=True)
        self.railway = spline(d["railway"])
        self.towns, self.woods = d["towns"], d["woods"]
        self._fields()

    # ---- Water ----

    def river(self, x, z):
        """How far over the bank of the nearest river places are. Below 0 in the water."""
        far = np.full(np.shape(x), 99.0)
        for line, (low, high) in self.rivers:
            d, i = nearest(x, z, line)
            far = np.minimum(far, d - (low + (high - low) * i / (len(line) - 1)))
        return far

    def shore(self, x, z):
        """The same for the sea and the lake."""
        far = np.full(np.shape(x), 99.0)
        for ring in (self.sea, self.lake):
            d, _ = nearest(x, z, ring)
            far = np.minimum(far, np.where(inside(x, z, ring), -d, d))
        return far

    # ---- The lie of the land ----

    def track(self, x, z):
        """How far outside the nearest track places are, and which track that is."""
        best, which = np.full(np.shape(x), 99.0), np.zeros(np.shape(x), int)
        for number, t in enumerate(self.tracks.values()):
            along, across = self.seen_from(t, x, z)
            r = t["wide"] / 2
            d = np.hypot(np.maximum(np.abs(along) - (t["long"] / 2 - r), 0), across) - r
            which, best = np.where(d < best, number, which), np.minimum(best, d)
        return best, which

    @staticmethod
    def seen_from(track, x, z):
        turn = np.radians(track["turn"])
        dx, dz = np.asarray(x, float) - track["at"][0], np.asarray(z, float) - track["at"][1]
        return dx * np.cos(turn) - dz * np.sin(turn), dx * np.sin(turn) + dz * np.cos(turn)

    def town(self, x, z):
        """1 in the middle of a town, 0 where the fields begin."""
        most = np.zeros(np.shape(x))
        for t in self.towns:
            d = np.hypot((np.asarray(x, float) - t["at"][0]) / 1.35, np.asarray(z, float) - t["at"][1])
            most = np.maximum(most, 1 - smooth(t["reach"] * 0.45, t["reach"], d))
        return most

    def hills(self, x, z):
        x, z = np.asarray(x, float), np.asarray(z, float)
        high = np.zeros(x.shape)
        for h in self.data["hills"]:
            a, b = np.array(h["from"], float), np.array(h["to"], float)
            t = np.clip(((x - a[0]) * (b - a)[0] + (z - a[1]) * (b - a)[1]) / ((b - a) ** 2).sum(), 0, 1)
            d = np.hypot(x - a[0] - t * (b - a)[0], z - a[1] - t * (b - a)[1]) / h["broad"]
            crest = 0.78 + 0.34 * noise(x, z, 1.7, 5) + 0.16 * noise(x, z, 0.8, 6)
            high = high + h["high"] * crest * np.exp(-(d * 1.35) ** 2) * (1 - smooth(0.9, 1.5, d))
        return high + 0.035 * (1 + noise(x, z, 2.6, 7))

    def height(self, x, z):
        """Height over the table. Flat where there is a track, a town, a road or water."""
        x, z = np.asarray(x, float), np.asarray(z, float)
        high = self.hills(x, z)
        out, _ = self.track(x, z)
        high = high * smooth(0.15, 1.3, out) * (1 - 0.85 * self.town(x, z))
        high = high * smooth(0.0, 0.55, np.minimum(self.river(x, z), self.shore(x, z)))
        far, i = nearest(x, z, self.railway)
        high = high * (0.15 + 0.85 * smooth(0.08, 0.7, far))
        far, i = nearest(x, z, self.road)
        return np.maximum(0, high + (self.road[i, 2] - high) * (1 - smooth(0.13, 0.75, far)))

    def turn(self, x, z, leg):
        """When the vans on their way from one meet to the next have turned the season of a place: 0 as they leave, 1 as they
        arrive. Soon beside the road, later away from it."""
        line = self.legs[leg]
        far, i = nearest(x, z, line)
        return (lengths(line) / lengths(line)[-1])[i] + 0.055 * far

    # ---- Fields and woods ----

    def _fields(self):
        """The land is parted into parishes, each with its fields laid out its own way: strips, and across them hedges."""
        rng = np.random.default_rng(11)
        wide, at = 4.3, []
        for row in range(int(self.high / wide / 0.86) + 4):
            for column in range(int(self.wide / wide) + 4):
                at.append(((column + 0.5 * (row % 2) - 1.5 + rng.uniform(-0.34, 0.34)) * wide - self.wide / 2, (row - 1.5 + rng.uniform(-0.32, 0.32)) * wide * 0.86 - self.high / 2))
        self.parish_at = np.array(at)
        self.parish_turn = np.radians(rng.uniform(-42, 42, len(at)) + 90 * rng.integers(0, 2, len(at)))
        self.field_kinds = rng.choice(7, 4096, p=[0.14, 0.20, 0.16, 0.17, 0.10, 0.13, 0.10])
        self.field_tones = rng.uniform(-1, 1, 4096)

    @staticmethod
    def _cut(v, wide, key, play):
        """Which strip of a bent ruler `v` is in, and how far from its nearer edge."""
        def edge(n):
            h = (n * 374761393 + key * 668265263) & 0xFFFFFFFF
            h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
            return (n + play * (((h ^ (h >> 16)) & 0xFFFF) / 32767.5 - 1)) * wide
        n = np.floor(v / wide).astype(np.int64)
        n = n - (v < edge(n)) + (v >= edge(n + 1))
        return n, np.minimum(v - edge(n), edge(n + 1) - v)

    def bent(self, x, z):
        """Hedges are not laid out with a ruler."""
        return x + 0.15 * noise(x, z, 1.3, 21) + 0.025 * noise(x, z, 0.3, 22), z + 0.15 * noise(x, z, 1.3, 23) + 0.025 * noise(x, z, 0.3, 24)

    def field(self, x, z):
        """The number of the field places are in, how far they are from its hedge, and where in it: along the furrows and across them."""
        x, z = self.bent(np.asarray(x, float), np.asarray(z, float))
        flat = np.stack([np.ravel(x), np.ravel(z)], 1)
        near, two = cKDTree(self.parish_at).query(flat, k=2, workers=-1)
        first, second = two.T
        border = (near[:, 1] ** 2 - near[:, 0] ** 2) / (2 * np.linalg.norm(self.parish_at[first] - self.parish_at[second], axis=1))
        turn, off = self.parish_turn[first], flat - self.parish_at[first]
        u, v = off[:, 0] * np.cos(turn) + off[:, 1] * np.sin(turn), -off[:, 0] * np.sin(turn) + off[:, 1] * np.cos(turn)
        strip, a = self._cut(v + 0.05 * u, 1.02, first, 0.22)
        plot, b = self._cut(u, 1.62, first * 131 + strip, 0.30)
        key = (first * 7919 + strip * 104729 + plot * 1299709) & 4095
        shape = np.shape(x)
        return key.reshape(shape), np.minimum(np.minimum(a, b), border).reshape(shape), u.reshape(shape), v.reshape(shape)

    def wood(self, x, z):
        """Above 0 in a wood: 1 in its middle. On the hills woods grow where the noise is high."""
        x, z = np.asarray(x, float), np.asarray(z, float)
        most = np.full(x.shape, -1.0)
        for wx, wz, a, b, turn in self.woods:
            c, s = np.cos(np.radians(turn)), np.sin(np.radians(turn))
            dx, dz = x - wx, z - wz
            most = np.maximum(most, 1 - np.hypot((dx * c + dz * s) / a, (-dx * s + dz * c) / b))
        high = self.hills(x, z)
        most = np.maximum(most, np.minimum(smooth(0.30, 0.75, high) * 1.1 + 0.55 * noise(x, z, 1.5, 31) + 0.25 * noise(x, z, 0.6, 32) - 0.42, 1.55 - high * 0.95))
        return most + 0.16 * noise(x, z, 0.55, 33)

    def free(self, x, z, room=0.1):
        """How far places are from everything one cannot plant: water, roads, tracks and the railway."""
        far = np.minimum(self.river(x, z), self.shore(x, z)) - room
        for line, half in [(self.road, 0.10), (self.railway, 0.08), *((lane, 0.07) for lane in self.lanes)]:
            far = np.minimum(far, nearest(x, z, line)[0] - half - room)
        return np.minimum(far, self.track(x, z)[0] - room - 0.10)

    def written(self, x, z):
        """Whether something standing there would hide what is written on the map: whoever looks at it sits in front, so what
        stands a little before a word hides it, too."""
        x, z = np.asarray(x, float), np.asarray(z, float)
        hidden = np.zeros(x.shape, bool)
        words = [(t["sign"], 0.145 * len(t["name"]) + 0.62, -0.62, 1.28) for t in self.data["tracks"]] + [(t["sign"], 0.085 * len(t["name"]) + 0.10, -0.22, 0.52) for t in self.towns if "name" in t]
        words += [(at, (0.27 if high < 0.4 else 0.40) * high * len(name) + 0.15, -0.36, 0.72) for name, at, high, _, _ in self.data["names"]]
        for (wx, wz), half, back, front in words:
            hidden |= (np.abs(x - wx) < half) & (z > wz + back) & (z < wz + front)
        return hidden

    def on_map(self, x, z, edge=0.9):
        return (np.abs(x) < self.wide / 2 - edge) & (np.abs(z) < self.high / 2 - edge)


def scatter(rng, x0, z0, x1, z1, apart):
    """Places about so far apart, in no order."""
    nx, nz = max(1, int((x1 - x0) / apart)), max(1, int((z1 - z0) / apart / 0.87))
    j, i = np.mgrid[0:nz, 0:nx]
    x = x0 + (i + 0.5 * (j % 2) + 0.5 + rng.uniform(-0.36, 0.36, i.shape)) * (x1 - x0) / nx
    z = z0 + (j + 0.5 + rng.uniform(-0.36, 0.36, i.shape)) * (z1 - z0) / nz
    return x.ravel(), z.ravel()


# ---- What stands on the map ----

ROUND, POPLAR, FIR, FRUIT, BUSH = range(5)
HOUSE, LONG, BARN, CHURCH, MILL, CITY, HOTEL, TOWER = range(8)


class Things:
    """Trees, houses and beasts, each with its place: x, z, how it is turned (degrees) and its size."""

    def __init__(self, land):
        self.land, self.rng = land, np.random.default_rng(29)
        self.houses, self.trees, self.beasts, self.bridges = [], [], [], []
        self._towns()
        self._farms()
        self._bridges()
        self._trees()
        self._beasts()

    def _clear(self, x, z, room):
        """Whether nothing has been built within so many metres."""
        return all((x - h[1]) ** 2 + (z - h[2]) ** 2 > (room * (h[4] if h[0] != CHURCH else 1.2)) ** 2 for h in self.houses)

    def _towns(self):
        c, rng = self.land, self.rng
        for t in c.towns:
            (x0, z0), reach, kind, turn = t["at"], t["reach"], t["kind"], rng.uniform(-14, 14)
            first = {"church": [(CHURCH, 0, 0, 1)], "mills": [(MILL, -0.75, 0.05, 1), (MILL, 0.45, -0.25, 0.9), (MILL, 1.35, 0.12, 0.8)], "city": [(TOWER, 0.1, -0.35, 1), (CHURCH, 1.45, -0.55, 1.2), (CITY, -1.1, -0.2, 1.15), (CITY, -0.55, 0.30, 1), (CITY, 0.75, 0.12, 1.05)],
                     "resort": [(HOTEL, 0.35, -0.10, 1)], "harbour": [(CHURCH, 0.1, -0.35, 0.8)]}.get(kind, [])
            for what, dx, dz, size in first:
                self.houses.append((what, x0 + dx, z0 + dz, turn * 0.4, size))
            placed, tries = 0, 0
            while placed < t["houses"] and tries < 4000:
                tries += 1
                r, a = reach * 0.80 * np.sqrt(rng.random()), rng.uniform(0, 2 * np.pi)
                x, z = x0 + 1.30 * r * np.cos(a), z0 + 0.92 * r * np.sin(a)
                if c.free(x, z, 0.12) < 0 or c.written(x, z) or not self._clear(x, z, 0.33):
                    continue
                inner = 1 - r / (reach * 0.8)
                what = CITY if kind == "city" and rng.random() < 0.25 + 0.6 * inner else LONG if rng.random() < 0.22 else HOUSE
                self.houses.append((what, x, z, turn + 90 * rng.integers(0, 2) + rng.normal(0, 7), rng.uniform(0.85, 1.15)))
                placed += 1

    def _farms(self):
        c, rng = self.land, self.rng
        x, z = scatter(rng, -c.wide / 2, -c.high / 2, c.wide / 2, c.high / 2, 2.9)
        keep = c.on_map(x, z, 1.3) & ~c.written(x, z) & (c.free(x, z, 0.30) > 0) & (c.hills(x, z) < 0.35) & (c.wood(x, z) < -0.15) & (c.town(x, z) < 0.02)
        for fx, fz in zip(x[keep], z[keep]):
            if self._clear(fx, fz, 0.8) and rng.random() < 0.72:
                turn = rng.uniform(-35, 35)
                self.houses += [(HOUSE, fx, fz, turn, 0.95), (BARN, fx + 0.34, fz - 0.06, turn + 90 * rng.integers(0, 2), rng.uniform(0.95, 1.15))]

    def _bridges(self):
        """Where the road and the lanes cross water: the middle, the direction, how long, how wide."""
        c = self.land
        for line, wide in [(c.road, 0.092), *((lane, 0.040) for lane in c.lanes)]:
            over = c.river(line[:, 0], line[:, 1]) < 0
            for start in np.flatnonzero(over & ~np.roll(over, 1)):
                end = start
                while end + 1 < len(line) and over[end + 1]:
                    end += 1
                a, b = line[max(0, start - 1), :2], line[min(len(line) - 1, end + 1), :2]
                if end - start > 1 and c.on_map(*a, 1.0):
                    mid = (a + b) / 2
                    self.bridges.append((mid[0], mid[1], np.degrees(np.arctan2(-(b - a)[1], (b - a)[0])), float(np.linalg.norm(b - a)), wide))

    def _trees(self):
        c, rng = self.land, self.rng
        put = []
        w, h = c.wide / 2 - 0.85, c.high / 2 - 0.85
        # Woods, and firs where they climb.
        x, z = scatter(rng, -w, -h, w, h, 0.27)
        wood = c.wood(x, z)
        keep = (wood > 0.02) & (c.free(x, z, 0.06) > 0) & (c.town(x, z) < 0.25)
        for tx, tz, thick in zip(x[keep], z[keep], wood[keep]):
            high = float(c.hills(tx, tz))
            fir = rng.random() < 0.10 + 0.95 * float(smooth(0.35, 1.0, high))
            put.append((FIR if fir else ROUND, tx, tz, rng.uniform(0.85, 1.25) * (0.88 + 0.22 * min(1, thick * 2))))
        # Single ones along the hedges.
        x, z = scatter(rng, -w, -h, w, h, 0.115)
        keep = rng.random(len(x)) < 0.42
        x, z = x[keep], z[keep]
        _, hedge, _, _ = c.field(x, z)
        keep = (hedge < 0.032) & (c.free(x, z, 0.09) > 0) & (c.wood(x, z) < 0) & (c.hills(x, z) < 0.5) & (c.town(x, z) < 0.1) & (rng.random(len(x)) < 0.62)
        for tx, tz in zip(x[keep], z[keep]):
            put.append((BUSH if rng.random() < 0.66 else ROUND, tx, tz, rng.uniform(0.7, 1.05)))
        # Orchards in rows.
        x, z = scatter(rng, -w, -h, w, h, 0.09)
        key, hedge, u, v = c.field(x, z)
        near = (np.abs((u / 0.27) % 1 - 0.5) < 0.17) & (np.abs((v / 0.27) % 1 - 0.5) < 0.17)
        keep = near & (c.field_kinds[key] == 4) & (hedge > 0.10) & (c.free(x, z, 0.10) > 0) & (c.wood(x, z) < 0) & (c.hills(x, z) < 0.35) & (c.town(x, z) < 0.05)
        taken = set()
        for tx, tz, kk, uu, vv in zip(x[keep], z[keep], key[keep], u[keep], v[keep]):
            spot = (int(kk), int(np.floor(uu / 0.27)), int(np.floor(vv / 0.27)))
            if spot not in taken:
                taken.add(spot)
                put.append((FRUIT, tx, tz, rng.uniform(0.85, 1.1)))
        # Poplars beside the road, on its far side, so that they never stand before the vans.
        run = lengths(c.road)
        for start, end in ((2.2, 5.0), (7.0, 8.6), (12.0, 14.6), (17.2, 19.4), (22.4, 24.6), (28.4, 30.6), (35.0, 37.6)):
            for at in np.arange(start, end, 0.30):
                i = min(int(np.searchsorted(run, at)), len(run) - 2)
                way = c.road[i + 1, :2] - c.road[i, :2]
                side = np.array([way[1], -way[0]]) / np.linalg.norm(way)
                side = side if side[1] < 0 else -side
                p = c.road[i, :2] + side * 0.20
                if min(c.river(*p), c.shore(*p)) > 0.12 and c.town(*p) < 0.2 and c.track(*p)[0] > 0.45:
                    put.append((POPLAR, p[0], p[1], rng.uniform(0.85, 1.1)))
        # In the towns.
        x, z = scatter(rng, -w, -h, w, h, 0.42)
        keep = (c.town(x, z) > 0.05) & (c.free(x, z, 0.06) > 0)
        for tx, tz in zip(x[keep], z[keep]):
            put.append((ROUND, tx, tz, rng.uniform(0.6, 0.85)))
        built = np.array([(h_[1], h_[2], 0.42 if h_[0] in (CHURCH, MILL, HOTEL, TOWER) else 0.21) for h_ in self.houses])
        # Nothing tall stands on the near side of the road, before the vans.
        far, i = nearest([p[1] for p in put], [p[2] for p in put], c.road)
        before = (far < 0.62) & (np.array([p[2] for p in put]) > c.road[i, 1])
        for (what, tx, tz, size), hides in zip(put, before):
            if hides and what != BUSH:
                continue
            if not c.written(tx, tz) and ((built[:, 0] - tx) ** 2 + (built[:, 1] - tz) ** 2 > built[:, 2] ** 2).all():
                self.trees.append((what, tx, tz, size))

    def _beasts(self):
        """Sheep and cattle on the pastures."""
        c, rng = self.land, self.rng
        w, h = c.wide / 2 - 1.1, c.high / 2 - 1.1
        x, z = scatter(rng, -w, -h, w, h, 0.17)
        key, hedge, _, _ = c.field(x, z)
        keep = (c.field_kinds[key] == PASTURE) & (hedge > 0.12) & (c.free(x, z, 0.12) > 0) & (c.wood(x, z) < -0.05) & (c.hills(x, z) < 0.5) & (c.town(x, z) < 0.05) & ~c.written(x, z) & (rng.random(len(x)) < 0.42) & (key % 4 != 0)
        for bx, bz, kk in zip(x[keep], z[keep], key[keep]):
            self.beasts.append((int(kk) % 3 - 1, bx, bz, rng.uniform(0, 360)))
