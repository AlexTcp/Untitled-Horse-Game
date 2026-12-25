"""From clay to an even net for the smaller pieces (jockey, tack): `cast` lays the left half, `Piece` keeps what the builds need."""
import numpy as np
from remesh import Net
from sdf import net, smooth


def cast(clay, lo, hi, cell, size, rounds=5, cut=(), lines=()):
    """Net over the clay's left half between two corners. `size(p)`: edge length wanted at points; `cut`: functions whose negative side is
    taken away along a clean line; `lines`: (function, where) of seams, kept as edges where the function is zero."""
    v, o = clay.grid(np.minimum(lo, hi), np.maximum(lo, hi), cell)
    n = Net(*net(v, o, cell))

    def on(rounds):
        return lambda p, flat: clay.drop(p, rounds, flat=flat)
    n.relax(size, on(1), rounds)
    for i, g in enumerate(cut):
        n.score(g, 'cut%d' % i, on(2))
        n.remove(lambda p, g=g: g(p) < 0)
    for i, (g, where) in enumerate(lines):
        n.score(g, 'line%d' % i, on(2), within=where)
    n.relax(size, on(2), 2)
    n.slide(on(3), .3)
    v, f, _ = n.done()
    v[np.abs(v[:, 0]) < 1e-9, 0] = 0
    return v, f


def box(clay, pad=.02):
    """The corners a clay lies between."""
    lo = np.min([s[3] for s in clay.steps if s[0] == 'add'], 0) - pad
    hi = np.max([s[4] for s in clay.steps if s[0] == 'add'], 0) + pad
    return lo, hi


def before(place, way, reach=None):
    """For `cut`: keeps what lies before a plane through `place`, across `way`; with `reach`, also all that is further than that from `place`."""
    way = np.asarray(way, float) / np.linalg.norm(way)
    if reach is None:
        return lambda p: (np.asarray(place) - p) @ way
    return lambda p: np.maximum((np.asarray(place) - p) @ way, np.linalg.norm(p - place, axis=1) - reach)


def outside(clay, depth=.006):
    """For `cut`: takes away what lies deeper than `depth` inside another clay."""
    return lambda p: clay.field(p) + depth


def sizes(coarse, *runs):
    """Edge length by place: `runs` = (points of a line, radius, finest, growth)."""
    def size(p):
        out = np.full(len(p), coarse)
        for line, r, s, g in runs:
            line = np.array(line, float).reshape(-1, 3)
            d = np.linalg.norm(p - line[0], axis=1)
            for a, b in zip(line, line[1:]):
                t = np.clip((p - a) @ (b - a) / ((b - a) @ (b - a)), 0, 1)
                d = np.minimum(d, np.linalg.norm(p - a - t[:, None] * (b - a), axis=1))
            out = np.minimum(out, s + g * np.maximum(0, d - r))
        return out
    return size


class Piece:
    """Triangles of one material: points, faces, normals, one uv map per corner, weights by bone name."""

    def __init__(self, material, v, f, n, uv=None, w=None, name=None, uv1=None):
        self.material, self.v, self.f, self.n = material, np.asarray(v, float), np.asarray(f, int), np.asarray(n, float)
        self.uv = np.zeros((len(self.f), 3, 2)) if uv is None else np.asarray(uv, float)
        self.w, self.name = w, name or material

    def flipped(self, uv=None):
        """The same on the other side; `uv(uv)` turns its map."""
        u = self.uv[:, ::-1].copy()
        if uv:
            u = uv(u)
        w = None if self.w is None else {swap(k): x for k, x in self.w.items()}
        return Piece(self.material, self.v * [-1, 1, 1], self.f[:, ::-1], self.n * [-1, 1, 1], u, w, self.name)

    def both(self, uv=None):
        """The left half and its mirror, sewn together where they meet at x = 0."""
        o = self.flipped(uv)
        mid = np.abs(self.v[:, 0]) < 1e-9
        to = np.where(mid, np.arange(len(self.v)), 0)
        to[~mid] = len(self.v) + np.arange((~mid).sum())
        n = self.n.copy()
        n[mid, 0] = 0
        n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
        w = None
        if self.w is not None:
            w = {}
            for k in set(self.w) | set(o.w):
                a, b = self.w.get(k), o.w.get(k)
                zero = np.zeros(len(self.v))
                a, b = zero if a is None else a, zero if b is None else b
                w[k] = np.concatenate([np.where(mid, (a + b) / 2, a), b[~mid]])
        return Piece(self.material, np.concatenate([self.v, o.v[~mid]]), np.concatenate([self.f, to[o.f]]), np.concatenate([n, o.n[~mid]]), np.concatenate([self.uv, o.uv]), w, self.name)


def swap(name):
    return name[:-1] + ('R' if name.endswith('.L') else 'L') if name[-2:] in ('.L', '.R') else name


def table(pieces, names):
    """Weights of all pieces as one array (points, bones), at most four to a point."""
    rows = []
    for p in pieces:
        w = np.zeros((len(p.v), len(names)))
        for k, x in p.w.items():
            w[:, names.index(k)] = x
        rows.append(w)
    w = np.concatenate(rows)
    w[w < .005] = 0
    for i in np.nonzero((w > 0).sum(1) > 4)[0]:
        keep = np.argsort(-w[i])[:4]
        row = np.zeros_like(w[i])
        row[keep] = w[i, keep]
        w[i] = row
    return w / w.sum(1, keepdims=True)


def join(pieces):
    """One set of arrays: v, f, n, uv, start of each piece's points."""
    start = np.cumsum([0] + [len(p.v) for p in pieces])
    return (np.concatenate([p.v for p in pieces]), np.concatenate([p.f + s for p, s in zip(pieces, start)]), np.concatenate([p.n for p in pieces]),
            np.concatenate([p.uv for p in pieces]))
