"""Sculpting with signed distances, numpy only: rounded volumes melted into one another, then pressed and swelled by strokes.

A `Clay` is a list of steps run in order on a distance field: `add` melts a volume in, `cut` takes one away, `swell` raises (or, below
zero, presses) the surface along a line, as a thumb would. `Clay.field(P)` gives the distance of points to the finished surface, `normal`
its outward direction and `drop` puts points on it, so a mesh of any density can be laid on the same form.

Everything is symmetric across x = 0: volumes are placed on the +X side and their twins are added where they matter. Points are metres in
Blender's axes: X to the horse's left, -Y its front, Z up.
"""
import numpy as np


def smooth(t):
    t = np.clip(t, 0., 1.)
    return t * t * (3. - 2. * t)


def unit_rows(v):
    return v / np.maximum(np.linalg.norm(v, axis=1, keepdims=True), 1e-12)


def unit(v):
    v = np.asarray(v, float)
    return v / max(1e-12, float(np.linalg.norm(v)))


def spline(xs, ys, x):
    """A smooth curve through the points (xs, ys) read at x: cubic, its slopes held so it never overshoots a value between two
    neighbours (Fritsch-Carlson), flat past its ends. `ys` may hold several columns."""
    xs, ys, x = np.asarray(xs, float), np.asarray(ys, float), np.asarray(x, float)
    single = ys.ndim == 1
    if single:
        ys = ys[:, None]
    h = np.diff(xs)[:, None]
    d = np.diff(ys, axis=0) / h
    m = np.zeros_like(ys)
    m[0], m[-1] = d[0], d[-1]
    if len(xs) > 2:
        w1, w2 = 2 * h[1:] + h[:-1], h[1:] + 2 * h[:-1]
        same = d[1:] * d[:-1] > 0
        with np.errstate(divide='ignore', invalid='ignore'):
            mid = (w1 + w2) / (w1 / d[:-1] + w2 / d[1:])
        m[1:-1] = np.where(same, mid, 0.)
    q = np.clip(x, xs[0], xs[-1])
    i = np.clip(np.searchsorted(xs, q, side='right') - 1, 0, len(xs) - 2)
    t = ((q - xs[i]) / (xs[i + 1] - xs[i]))[..., None]
    hh = (xs[i + 1] - xs[i])[..., None]
    out = ((1 + 2 * t) * (1 - t) ** 2 * ys[i] + t * (1 - t) ** 2 * hh * m[i] + t * t * (3 - 2 * t) * ys[i + 1] + t * t * (t - 1) * hh * m[i + 1])
    return out[..., 0] if single else out


def through(points, n):
    """`n` points evenly spaced along a smooth curve through `points` (centripetal Catmull-Rom), and where each control point falls (0-1)."""
    p = np.asarray(points, float)
    if len(p) == 2:
        t = np.linspace(0, 1, n)[:, None]
        return p[0] * (1 - t) + p[1] * t, np.array([0., 1.])
    q = np.concatenate([[2 * p[0] - p[1]], p, [2 * p[-1] - p[-2]]])
    fine, marks = [], []
    for i in range(1, len(q) - 2):
        a, b, c, d = q[i - 1:i + 3]
        t0 = 0.
        t1 = t0 + max(1e-6, np.linalg.norm(b - a) ** .5)
        t2 = t1 + max(1e-6, np.linalg.norm(c - b) ** .5)
        t3 = t2 + max(1e-6, np.linalg.norm(d - c) ** .5)
        t = np.linspace(t1, t2, 24, endpoint=False)[:, None]
        a1 = (t1 - t) / (t1 - t0) * a + (t - t0) / (t1 - t0) * b
        a2 = (t2 - t) / (t2 - t1) * b + (t - t1) / (t2 - t1) * c
        a3 = (t3 - t) / (t3 - t2) * c + (t - t2) / (t3 - t2) * d
        b1 = (t2 - t) / (t2 - t0) * a1 + (t - t0) / (t2 - t0) * a2
        b2 = (t3 - t) / (t3 - t1) * a2 + (t - t1) / (t3 - t1) * a3
        marks.append(len(fine) * 24)
        fine.append((t2 - t) / (t2 - t1) * b1 + (t - t1) / (t2 - t1) * b2)
    fine = np.concatenate(fine + [p[-1:]])
    marks.append(len(fine) - 1)
    run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(fine, axis=0), axis=1))])
    want = np.linspace(0, run[-1], n)
    out = np.stack([np.interp(want, run, fine[:, k]) for k in range(3)], 1)
    return out, run[marks] / run[-1]


def along(line, p):
    """The place on a run of closely, evenly spaced points nearest each of `p`: the index of its segment and how far along that it lies."""
    d = (p * p).sum(1)[:, None] - 2 * (p @ line.T) + (line * line).sum(1)
    j = d.argmin(1)
    best = np.full(len(p), 1e18)
    seg, frac = np.zeros(len(p), int), np.zeros(len(p))
    for i in (np.maximum(j - 1, 0), np.minimum(j, len(line) - 2)):
        a, ab = line[i], line[i + 1] - line[i]
        q = p - a
        t = np.clip((q * ab).sum(1) / (ab * ab).sum(1), 0, 1)
        far = ((q - t[:, None] * ab) ** 2).sum(1)
        win = far < best
        best[win], seg[win], frac[win] = far[win], i[win], t[win]
    return seg, frac


# ---- volumes -------------------------------------------------------------------------------------------------------------

class Egg:
    """An ellipsoid. `axes`: three rows, the directions its radii lie along."""

    def __init__(self, centre, radii, axes=None):
        self.c = np.asarray(centre, float)
        self.r = np.asarray(radii if np.ndim(radii) else (radii,) * 3, float)
        self.m = np.eye(3) if axes is None else np.array([unit(a) for a in axes])
        reach = np.abs(self.m.T) @ self.r
        self.lo, self.hi = self.c - reach, self.c + reach

    def field(self, p):
        q = (p - self.c) @ self.m.T
        a = np.sqrt(((q / self.r) ** 2).sum(-1))
        b = np.sqrt(((q / self.r ** 2) ** 2).sum(-1))
        return np.where(b > 1e-9, a * (a - 1) / np.maximum(b, 1e-9), -self.r.min())


class Limb:
    """A run through `points` whose section at each is an oval: half widths out (away from the midline), in, front and back of the line,
    `front` being the side the vector `ahead` points to. Radii per point: a number, (across, along) or (out, in, front, back).
    `square` above 2 makes the sections boxier, one number or one per point."""

    def __init__(self, points, radii, ahead=(0, -1, 0), steps=0, square=2., cap=1.):
        pts = np.asarray(points, float)
        rr = []
        for r in radii:
            if np.ndim(r) == 0:
                rr.append((r, r, r, r))
            elif len(r) == 2:
                rr.append((r[0], r[0], r[1], r[1]))
            else:
                rr.append(tuple(r))
        steps = steps or max(10, 9 * (len(pts) - 1))
        self.p, marks = through(pts, steps + 1)
        at = np.linspace(0, 1, steps + 1)
        self.r = spline(marks, np.array(rr, float), at) if len(marks) > 1 else np.repeat(np.array(rr, float), steps + 1, 0)
        self.n = np.broadcast_to(np.asarray(square, float), (len(pts),)) if np.ndim(square) == 0 else np.asarray(square, float)
        self.n = spline(marks, self.n, at)
        t = np.gradient(self.p, axis=0)
        t /= np.linalg.norm(t, axis=1, keepdims=True)
        a = np.asarray(ahead, float)
        a = np.broadcast_to(a, t.shape) if a.ndim == 1 else spline(marks, a, at)
        f = a - (a * t).sum(1, keepdims=True) * t
        f /= np.linalg.norm(f, axis=1, keepdims=True)
        s = np.cross(t, f)
        s *= np.where(s[:, :1] < 0, -1., 1.)          # `out` is always away from the midline
        self.t, self.f, self.s, self.cap = t, f, s, cap
        reach = self.r.max(1, keepdims=True)
        self.lo, self.hi = (self.p - reach).min(0), (self.p + reach).max(0)

    def where(self, p):
        return along(self.p, p)

    def field(self, p):
        i, t = self.where(p)
        w = t[:, None]

        def mix(a):
            return a[i] * (1 - w) + a[i + 1] * w
        q = p - mix(self.p)
        ax, f, s, r = mix(self.t), mix(self.f), mix(self.s), mix(self.r)
        n = self.n[i] * (1 - t) + self.n[i + 1] * t
        x, y = (q * s).sum(1), (q * f).sum(1)
        z = (q * ax).sum(1)
        rx = np.where(x > 0, r[:, 0], r[:, 1])
        ry = np.where(y > 0, r[:, 2], r[:, 3])
        end = ((i == 0) & (t <= 0)) | ((i == len(self.p) - 2) & (t >= 1))
        z = np.where(end, z, 0.) / (self.cap * np.minimum(rx, ry))
        g = (np.abs(x / rx) ** n + np.abs(y / ry) ** n) ** (1 / n)
        g = np.sqrt(g * g + z * z)
        far = np.sqrt((q ** 2).sum(1))
        return np.where(g > 1e-6, far * (1 - 1 / np.maximum(g, 1e-6)), -np.minimum(rx, ry))


class Loft:
    """A body along a straight line from `start` to `end`, drawn by its outlines: at each station (0 to the line's length) how far its
    top and its bottom lie from the line (along `up`), its half width, where between the two it is widest, and how square its section is
    above and below that. The ends are rounded over `caps`."""

    def __init__(self, start, end, up, stations, caps=(.05, .05), smooth_n=None):
        self.a, b = np.asarray(start, float), np.asarray(end, float)
        self.len = float(np.linalg.norm(b - self.a))
        self.t = unit(b - self.a)
        self.u = unit(np.asarray(up, float) - (np.asarray(up, float) @ self.t) * self.t)
        s = np.cross(self.t, self.u)
        self.s = s if s[0] > 0 else -s
        self.table = np.array(stations, float)
        self.caps = caps
        k = self.table
        ends = [self.a + self.t * x + self.u * z + self.s * y for x, z1, z2, w in k[:, :4] for z in (z1, z2) for y in (-w, w)]
        self.lo = np.min(ends, 0) - max(caps)
        self.hi = np.max(ends, 0) + max(caps)

    def field(self, p):
        q = p - self.a
        x, y, z = q @ self.t, q @ self.s, q @ self.u
        lo, hi = self.table[0, 0], self.table[-1, 0]
        top, bot, w, c, nt, nb = np.moveaxis(spline(self.table[:, 0], self.table[:, 1:7], np.clip(x, lo, hi)), -1, 0)
        dz = z - c
        up = dz > 0
        h = np.where(up, top - c, c - bot)
        n = np.where(up, nt, nb)
        g = (np.abs(y / w) ** n + np.abs(dz / h) ** n) ** (1 / n)
        over = np.where(x < lo, (lo - x) / self.caps[0], np.where(x > hi, (x - hi) / self.caps[1], 0.))
        past = np.where(x < lo, lo - x, np.where(x > hi, x - hi, 0.))
        g = np.sqrt(g * g + over * over)
        far = np.sqrt(y * y + dz * dz + past * past)
        return np.where(g > 1e-6, far * (1 - 1 / np.maximum(g, 1e-6)), -np.minimum(w, h))


class Stroke:
    """A line drawn on the clay, `r` wide either side and `h` high (or deep, below zero), each a number or one per point. It dies away over
    the first and last `fade` of its length, so that it leaves no thumb print where it ends."""

    def __init__(self, points, r, h, fade=.3):
        pts = np.asarray(points, float)
        if pts.ndim == 1:
            pts = pts[None]
        n = len(pts)
        rr = np.broadcast_to(np.asarray(r, float) * 1.19, (n,))           # its foot runs out flat, so half its height lies at .54 of `r`
        hh = np.broadcast_to(np.asarray(h, float), (n,))
        if n == 1:
            self.p, self.r, self.h = pts, rr, hh
        else:
            steps = max(8, 7 * (n - 1))
            self.p, marks = through(pts, steps + 1)
            at = np.linspace(0, 1, steps + 1)
            self.r, self.h = spline(marks, rr, at), spline(marks, hh, at)
            if fade:
                self.h = self.h * smooth(at / fade) * smooth((1 - at) / fade)
        self.lo, self.hi = (self.p - self.r.max()).min(0), (self.p + self.r.max()).max(0)

    def lift(self, p):
        if len(self.p) == 1:
            t = ((p - self.p[0]) ** 2).sum(1) / self.r[0] ** 2
            return self.h[0] * np.clip(1 - t, 0, 1) ** 3
        i, t = along(self.p, p)
        near = self.p[i] + (self.p[i + 1] - self.p[i]) * t[:, None]
        r = self.r[i] + (self.r[i + 1] - self.r[i]) * t
        h = self.h[i] + (self.h[i + 1] - self.h[i]) * t
        return h * np.clip(1 - ((p - near) ** 2).sum(1) / (r * r), 0, 1) ** 3


# ---- the clay ------------------------------------------------------------------------------------------------------------

FAR = 9.
TWIN = np.array([-1., 1., 1.])


def melt(a, b, k):
    """The union of two distances, its seam filled over `k`."""
    if k <= 0:
        return np.minimum(a, b)
    h = np.maximum(k - np.abs(a - b), 0) / k
    return np.minimum(a, b) - h * h * k * .25


class Clay:
    def __init__(self):
        self.steps = []

    def _push(self, kind, shape, k, reach):
        self.steps.append((kind, shape, k, shape.lo - reach, shape.hi + reach))

    def add(self, shape, k=.03):
        self._push('add', shape, k, k + .03)
        return self

    def cut(self, shape, k=.01):
        self._push('cut', shape, k, k + .03)
        return self

    def swell(self, points, r, h, fade=.3):
        self._push('swell', Stroke(points, r, h, fade), 0., 0.)
        return self

    @staticmethod
    def _apply(kind, shape, k, d, p):
        if kind == 'swell':
            return d - shape.lift(p)
        if kind == 'add':
            return melt(d, shape.field(p), k)
        return -melt(-d, shape.field(p), k)

    def field(self, p, reach=0.):
        """Distances of points (n, 3); the clay is symmetric, so only |x| counts. True within 3 cm of the surface (or `reach`)."""
        p = np.array(p, float)
        p[:, 0] = np.abs(p[:, 0])
        d = np.full(len(p), FAR)
        for kind, shape, k, lo, hi in self.steps:
            if kind != 'swell' and reach:
                lo, hi = lo - reach, hi + reach
            for twin in (False, True):
                if twin and (lo[0] > 0 or self._central(shape)):
                    continue
                q = p * TWIN if twin else p
                inside = np.nonzero(((q > lo) & (q < hi)).all(1))[0]
                if len(inside):
                    d[inside] = self._apply(kind, shape, k, d[inside], q[inside])
        return d

    @staticmethod
    def _central(shape):
        if isinstance(shape, Loft):
            return True
        c = getattr(shape, 'p', None)
        if c is None:
            return abs(shape.c[0]) < 1e-6
        return float(np.abs(c[:, 0]).max()) < 1e-6

    def grid(self, lo, hi, cell, coarse=4):
        """The field on a grid over the +X half: x from -cell/2 up. Returns the values and the grid's origin. Worked out on a net `coarse`
        times wider first, and exactly only where the surface can be."""
        lo, hi = np.asarray(lo, float), np.asarray(hi, float)
        m = [int(np.ceil((hi[0] + cell) / cell / coarse)) + 1] + [int(np.ceil((hi[i] - lo[i]) / cell / coarse)) + 1 for i in (1, 2)]
        n = [(k - 1) * coarse + 1 for k in m]
        o = np.array([-.5 * cell, lo[1], lo[2]])
        wide = np.stack(np.meshgrid(*(o[i] + cell * coarse * np.arange(m[i]) for i in range(3)), indexing='ij'), -1).reshape(-1, 3)
        d = np.minimum(self.field(wide, .25), .25).reshape(m)
        t = np.arange(coarse) / coarse
        for ax in range(3):
            a = np.moveaxis(d, ax, 0)
            fine = np.empty((n[ax],) + a.shape[1:])
            for i, f in enumerate(t):
                fine[i:-1:coarse] = a[:-1] * (1 - f) + a[1:] * f
            fine[-1] = a[-1]
            d = np.moveaxis(fine, 0, ax)
        near = np.nonzero(np.abs(d) < 1.8 * coarse * cell)
        p = np.stack([o[i] + cell * near[i] for i in range(3)], 1)
        parts = [self.field(q) for q in np.array_split(p, 1 + len(p) // 200000)]
        exact = np.concatenate(parts)
        d[near] = np.where(exact < FAR / 2, exact, d[near])
        return d, o

    def slope(self, p, e=.0015):
        """The field's gradient at points."""
        p = np.asarray(p, float)
        n = len(p)
        q = np.concatenate([p + d for d in np.concatenate([np.eye(3), -np.eye(3)]) * e])
        f = self.field(q).reshape(6, n)
        return ((f[:3] - f[3:]) / (2 * e)).T

    def normal(self, p, e=.0015):
        g = self.slope(p, e)
        return g / np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-9)

    def ring(self, p, n, r, count=6):
        """`count` points around each point, `r` away along the surface: (count, len(p), 3)."""
        a = np.where(np.abs(n[:, :1]) > .8, [[0., 1., 0.]], [[1., 0., 0.]])
        t = np.cross(n, a)
        t /= np.linalg.norm(t, axis=1, keepdims=True)
        b = np.cross(n, t)
        r = np.broadcast_to(r, len(p))[:, None]
        return np.array([p + r * (t * np.cos(w) + b * np.sin(w)) for w in np.arange(count) * 2 * np.pi / count])

    def broad_normal(self, p, r):
        """Normals averaged over a disc of radius `r` (one per point), so that a net wider than the detail does not catch it at random."""
        n = self.normal(p, .004)
        around = self.ring(p, n, r)
        return unit_rows(1.5 * n + self.normal(around.reshape(-1, 3), .004).reshape(around.shape).sum(0))

    def bend(self, p, n, r):
        """How the surface bends within `r` of each point: above 0 on a ridge, below 0 in a furrow."""
        around = self.ring(p, n, r)
        return (self.field(around.reshape(-1, 3), .06).reshape(around.shape[:2]).mean(0) - self.field(p, .06)) / r

    def drop(self, p, rounds=4, most=.02, flat=None):
        """Points carried onto the surface along its slope; those marked `flat` keep x = 0."""
        p = np.array(p, float)
        for _ in range(rounds):
            f, g = self.field(p), self.slope(p)
            if flat is not None:
                g[flat, 0] = 0.
            step = (f / np.maximum((g * g).sum(1), .05))[:, None] * g
            size = np.linalg.norm(step, axis=1, keepdims=True)
            p -= step * np.minimum(1, most / np.maximum(size, 1e-9))
            if flat is not None:
                p[flat, 0] = 0.
        return p


def net(values, origin, cell):
    """Surface nets over a half grid from `Clay.grid`: points and quads of the +X half, the cut edge exactly on x = 0."""
    f = values
    shape = f.shape
    n = tuple(s - 1 for s in shape)
    total, count = np.zeros(n + (3,), np.float32), np.zeros(n, np.float32)
    corners = [(i, j, k) for i in (0, 1) for j in (0, 1) for k in (0, 1)]

    def at(c):
        return f[c[0]:shape[0] - 1 + c[0], c[1]:shape[1] - 1 + c[1], c[2]:shape[2] - 1 + c[2]]
    for c in corners:
        for ax in range(3):
            if c[ax]:
                continue
            e = tuple(1 if i == ax else x for i, x in enumerate(c))
            fa, fb = at(c), at(e)
            hit = (fa < 0) != (fb < 0)
            t = np.where(hit, fa / np.where(hit, fa - fb, 1), 0)
            for i in range(3):
                total[..., i] += (c[i] + (t if i == ax else 0)) * hit
            count += hit
    live = count > 0
    index = np.full(n, -1)
    index[live] = np.arange(int(live.sum()))
    where = np.argwhere(live)
    verts = origin + (where + total[live] / count[live][:, None]) * cell
    verts[where[:, 0] == 0, 0] = 0.
    quads = []
    for ax in range(3):
        b, c = (ax + 1) % 3, (ax + 2) % 3
        sl = [slice(1, s - 1) for s in shape]
        sl[ax] = slice(0, shape[ax] - 1)
        up = list(sl)
        up[ax] = slice(1, shape[ax])
        fa, fb = f[tuple(sl)], f[tuple(up)]
        hit = np.nonzero((fa < 0) != (fb < 0))
        flip = fa[hit] >= 0
        base = [w + (0 if i == ax else 1) for i, w in enumerate(hit)]

        def cell_at(db, dc):
            i = list(base)
            i[b], i[c] = i[b] - db, i[c] - dc
            return index[tuple(i)]
        q = np.stack([cell_at(1, 1), cell_at(0, 1), cell_at(0, 0), cell_at(1, 0)], axis=1)
        q[flip] = q[flip][:, ::-1]
        quads.append(q)
    quads = np.concatenate(quads)
    quads = quads[(quads >= 0).all(1)]
    # A quad lying flat in the midplane would double there.
    return verts, quads[~(verts[quads][:, :, 0] == 0).all(1)]


def block_at(values, origin, cell, p):
    """The field read off a grid from `Clay.grid`, between its points."""
    q = np.array(p, float)
    q[:, 0] = np.abs(q[:, 0])
    q = (q - origin) / cell
    top = np.array(values.shape) - 1.001
    q = np.clip(q, 0, top)
    i = q.astype(int)
    f = q - i
    out = np.zeros(len(q))
    for a in (0, 1):
        for b in (0, 1):
            for c in (0, 1):
                w = np.abs(1 - a - f[:, 0]) * np.abs(1 - b - f[:, 1]) * np.abs(1 - c - f[:, 2])
                out += w * values[i[:, 0] + a, i[:, 1] + b, i[:, 2] + c]
    return out


def openness(clay, lo, hi, v, n, cell=.016, reach=.45, rays=64):
    """How much of the sky over each point the clay itself leaves open (1: all of it)."""
    grid, origin = clay.grid(lo, hi, cell)
    k = np.arange(rays) + .5
    up = np.sqrt(1 - k / rays)                                  # more rays where more light falls
    side = np.sqrt(1 - up * up)
    turn = np.pi * (1 + 5 ** .5) * k
    a = np.where(np.abs(n[:, :1]) > .8, [[0., 1., 0.]], [[1., 0., 0.]])
    t = np.cross(n, a)
    t /= np.linalg.norm(t, axis=1, keepdims=True)
    b = np.cross(n, t)
    shut = np.zeros(len(v))
    steps = [.022]
    while steps[-1] < reach:
        steps.append(steps[-1] * 1.25 + .004)
    for i in range(rays):
        d = n * up[i] + (t * np.cos(turn[i]) + b * np.sin(turn[i])) * side[i]
        hit = np.zeros(len(v))
        for s in steps:
            inside = block_at(grid, origin, cell, v + n * .010 + d * s) < 0
            hit = np.maximum(hit, inside * (1 - s / reach))
        shut += np.clip(hit * 1.35, 0, 1)
    return 1 - shut / rays
