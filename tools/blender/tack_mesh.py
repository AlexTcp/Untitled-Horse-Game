"""Racing tack, laid on the standing horse: number cloth, saddle with irons, girth, bridle with bit, reins to the jockey's hands, blinkers.
Numpy only. `tack()` returns the parts by mesh name; how they follow the horse is worked out from the skin under them."""
import functools
import numpy as np
import horse_data
import horse_gaits
import horse_rig as R
import horse_shape as S
import jockey_shape as K
import reins
from casting import cast
from horse_coat import on_head
from horse_shape import H, P
from jockey_mesh import SIDE, sheet, smooth_normals
from sdf import Clay, smooth, spline, through, unit, unit_rows

FLIP = np.array([-1., 1., 1.])


class Part:
    def __init__(self, mesh, material, v, f, n, uv=None, w=None):
        self.mesh, self.material, self.v, self.f, self.n = mesh, material, np.asarray(v, float), np.asarray(f, int), np.asarray(n, float)
        self.uv = np.zeros((len(self.f), 3, 2)) if uv is None else np.asarray(uv, float)
        self.w = w

    def flipped(self, uv=None):
        u = self.uv[:, ::-1].copy()
        return Part(self.mesh, self.material, self.v * FLIP, self.f[:, ::-1], self.n * FLIP, uv(u) if uv else u, None if self.w is None else self.w[:, SWAP])


SWAP = [R.NAMES.index(n[:-1] + ('R' if n.endswith('.L') else 'L')) if n[-2:] in ('.L', '.R') else i for i, n in enumerate(R.NAMES)]


@functools.lru_cache(None)
def coat():
    """The horse's coat on its own: points, faces, weights, and the faces about each point."""
    d = horse_data.horse()
    on = d['part'] == 0
    f = d['f'][d['part'][d['f'][:, 0]] == 0]
    return d['v'][on], f, d['w'][on], around(f, int(on.sum()))


def nearest(p, a, b, c):
    """The shares of the corners a, b, c in the point of each triangle that lies nearest to p, and how far away that is."""
    ab, ac, ap = b - a, c - a, p - a
    d1, d2, d3, d4, d5 = (ab * ab).sum(1), (ab * ac).sum(1), (ac * ac).sum(1), (ab * ap).sum(1), (ac * ap).sum(1)
    det = np.maximum(d1 * d3 - d2 * d2, 1e-18)
    s, t = (d3 * d4 - d2 * d5) / det, (d1 * d5 - d2 * d4) / det
    best = np.stack([1 - s - t, s, t], 1)
    far = np.where((best >= 0).all(1), ((ap - ab * s[:, None] - ac * t[:, None]) ** 2).sum(1), 1e9)
    for i, j, o, e in ((0, 1, a, ab), (0, 2, a, ac), (1, 2, b, c - b)):
        u = np.clip(((p - o) * e).sum(1) / np.maximum((e * e).sum(1), 1e-18), 0, 1)
        d = ((p - o - e * u[:, None]) ** 2).sum(1)
        less = d < far
        share = np.zeros((len(a), 3))
        share[:, i], share[:, j] = 1 - u, u
        best, far = np.where(less[:, None], share, best), np.minimum(far, d)
    return best, far


def around(f, count):
    """The faces about each point."""
    out = [[] for _ in range(count)]
    for i, t in enumerate(f):
        for k in t:
            out[k].append(i)
    return out


def rim(v, f):
    """The points along a sheet's open edges, but for those on the midline."""
    e = np.sort(np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]]), 1)
    e, count = np.unique(e, axis=0, return_counts=True)
    e = e[count == 1]
    return set(e[(np.abs(v[e][:, :, 0]) > 1e-9).any(1)].ravel().tolist())


def height(p, v, f, near, edge):
    """How far a point lies out of a sheet, and the corners of the face it is over; None beside the sheet."""
    ids = np.array(sorted({x for j in np.argpartition(((v - p) ** 2).sum(1), 6)[:6] for x in near[j]}))
    t = f[ids]
    a, b, c = v[t[:, 0]], v[t[:, 1]], v[t[:, 2]]
    share, far = nearest(p, a, b, c)
    j = far.argmin()
    if all(int(k) in edge for k, s in zip(t[j], share[j]) if s > 1e-6):
        return None, t[j]
    return float((p - share[j] @ v[t[j]]) @ unit(np.cross(b[j] - a[j], c[j] - a[j]))), t[j]


@functools.lru_cache(None)
def moments():
    """The horse's poses under a rider, all through its gaits."""
    out = []
    for name, long, _, pose in horse_gaits.clips():
        n = {'gallop_left-loop': 12, 'gallop_right-loop': 12, 'canter-loop': 8, 'break': 6, 'alert-loop': 2, 'walk-loop': 4}.get(name, 0)
        out += [R.stand(*pose(i * long / n)) for i in range(n)]
    return out


def rise(one, two, gap):
    """How much further out the points of sheet `one` must lie for sheet `two`, under it, to show at no moment."""
    v, extra = one.v.copy(), np.zeros(len(one.v))
    near, edge = (around(one.f, len(one.v)), around(two.f, len(two.v))), (rim(one.v, one.f), rim(two.v, two.f))
    for _ in range(4):
        more = np.zeros(len(v))
        for pose in moments():
            a, b = R.bend(v, one.w, pose), R.bend(two.v, two.w, pose)
            for p in np.concatenate([b, b[two.f].mean(1)]):
                high, t = height(p, a, one.f, near[0], edge[0])
                if high is not None and abs(high) < .04:
                    more[t] = np.maximum(more[t], high + gap)
            for i, p in enumerate(a):
                high, _ = height(p, b, two.f, near[1], edge[1])
                if high is not None and abs(high) < .04:
                    more[i] = max(more[i], gap - high)
        if more.max() < 3e-4:
            break
        v, extra = v + one.n * more[:, None], extra + more
    return extra


def under(v):
    """The weights of the horse's skin right under points, so that what lies there moves as the skin does."""
    cv, cf, cw, near = coat()
    out = np.zeros((len(v), cw.shape[1]))
    for i, p in enumerate(np.asarray(v, float)):
        k = np.argpartition(((cv - p) ** 2).sum(1), 8)[:8]
        t = cf[sorted({x for j in k for x in near[j]})]
        share, far = nearest(p, cv[t[:, 0]], cv[t[:, 1]], cv[t[:, 2]])
        j = far.argmin()
        out[i] = share[j] @ cw[t[j]]
    return R.four(out)


def rigid(v, bone):
    return R.one_bone(len(v), bone)


def facing(v, f, way):
    """Faces turned so that they look along `way` (one direction, or one per face)."""
    c = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    return f[:, ::-1] if (c * way).sum() < 0 else f


# ---- the barrel, unrolled: how far forward, and how far down from the spine along the skin -------------------------------------------

class Barrel:
    AXIS = 1.22

    def __init__(self, clay, n=90, ahead=(-.30, .521)):
        self.clay = clay
        self.f = np.arange(*ahead, .02)
        a = np.linspace(0, np.pi, n)
        ff, aa = np.meshgrid(self.f, a, indexing='ij')
        d = np.stack([np.sin(aa), 0 * aa, np.cos(aa)], -1).reshape(-1, 3)
        start = np.stack([0 * ff, -ff, 0 * ff + self.AXIS], -1).reshape(-1, 3)
        r = np.full(len(d), .46)
        for _ in range(60):
            r -= .7 * np.clip(clay.field(start + d * r[:, None], .3), -.1, .1)
        self.line = (start + d * r[:, None]).reshape(len(self.f), n, 3)
        self.line[:, [0, -1], 0] = 0
        self.run = np.concatenate([np.zeros((len(self.f), 1)), np.cumsum(np.linalg.norm(np.diff(self.line, axis=1), axis=2), 1)], 1)

    def at(self, f, s):
        """Points on the skin at forward places `f` and lengths `s` down from the spine."""
        f, s = np.broadcast_arrays(np.asarray(f, float), np.asarray(s, float))
        out = np.zeros(f.shape + (3,))
        for i in np.ndindex(f.shape):
            k = np.clip((f[i] - self.f[0]) / .02, 0, len(self.f) - 1.001)
            j, t = int(k), k - int(k)
            one, two = (np.array([np.interp(s[i], self.run[m], self.line[m, :, c]) for c in range(3)]) for m in (j, j + 1))
            out[i] = one * (1 - t) + two * t
        out[..., 1] = -f
        return out

    def off(self, f, s, lift):
        """The same, `lift` off the skin."""
        p = self.at(f, s)
        q = p.reshape(-1, 3)
        n = self.clay.broad_normal(q, .03)
        mid = np.abs(q[:, 0]) < 1e-9
        n[mid, 0] = 0
        n = unit_rows(n)
        return (q + n * np.broadcast_to(lift, p.shape[:-1]).reshape(-1, 1)).reshape(p.shape)

    def down_to(self, f, z):
        """How far down the skin a height lies."""
        j = int(round((f - self.f[0]) / .02))
        return float(np.interp(-z, -self.line[j, :, 2], self.run[j]))


def slab(mesh, material, top, low, uv=None, edges='lrb'):
    """A sheet (rows down from the spine, columns from front to back) with its thickness shown along the open edges: `top` points, and `low`, the
    same a little deeper."""
    out = []
    v, f = sheet(top)
    n = smooth_normals(v, facing(v, f, np.array([.3, 0, 1.])))
    f = facing(v, f, np.array([.3, 0, 1.]))
    mid = np.abs(v[:, 0]) < 1e-9
    n[mid, 0] = 0
    n = unit_rows(n)
    r, c = top.shape[:2]
    corner = np.stack(np.meshgrid(np.arange(r), np.arange(c), indexing='ij'), -1).reshape(-1, 2)

    def of(i):
        return None if uv is None else uv[i[..., 0], i[..., 1]]
    out.append(Part(mesh, material, v, f, n, of(corner[f])))
    ring = [(i, 0) for i in range(r)] * ('l' in edges) + [(r - 1, j) for j in range(1, c)] * ('b' in edges) + [(i, c - 1) for i in range(r - 2, -1, -1)] * ('r' in edges)
    ring = np.array(ring)
    a, b = top[ring[:, 0], ring[:, 1]], low[ring[:, 0], ring[:, 1]]
    v, f = sheet([a, b])
    middle = top[r // 2, c // 2]
    k = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    if (k * (v[f].mean(1) - middle)).sum() < 0:
        f = f[:, ::-1]
    m = np.concatenate([ring, ring])
    out.append(Part(mesh, material, v, f, smooth_normals(v, f), of(m[f])))
    return out


# ---- cloth, girth, saddle --------------------------------------------------------------------------------------------------------

CLOTH_FRONT, CLOTH_BACK, CLOTH_DEEP = .405, -.220, .485
PANEL, BROW = .285, .060                         # the number's panel, 0.50 m by 0.42: from here back, and from this far below the spine


def cloth(b):
    """The number cloth. On each side u runs over the number's panel from its left to its right as one looks at it, and v down it; the strips in
    front of it (under the flap) and along the spine (under the seat) carry on the panel's edge."""
    s = np.array([0, BROW, .115, .17, .225, .28, .335, .39, .445, CLOTH_DEEP])
    f = np.array([CLOTH_FRONT, .345, PANEL, .20, .115, .03, -.055, -.14, -.19, CLOTH_BACK])
    ff, ss = np.meshgrid(f, s)
    # Round the lower corners.
    for col, way in ((0, -1), (-1, 1)):
        ff[-1, col] += way * .026
        ff[-2, col] += way * .006
        ss[-1, col] -= .014
    lift = .0085 + .0045 * smooth((ff - .16) / .16) * smooth((ss - .22) / .12)               # over the triceps, which swell as the foreleg goes back
    top, low = b.off(ff, ss, lift), b.off(ff, ss, .0012)
    uv = np.stack([np.clip((PANEL - ff) / (PANEL - CLOTH_BACK), 0, 1), np.clip((ss - BROW) / (CLOTH_DEEP - BROW), 0, 1)], -1)
    out = slab('Cloth', 'Cloth', top, low, uv)
    for p in out:
        p.w = under(p.v)

    def turn(u):
        u[..., 0] = 1 - u[..., 0]
        return u
    return out + [p.flipped(turn) for p in out]


GIRTH, STRAP = .320, .325


def girth(b):
    """Buckled to the saddle under the flap (it starts STRAP down the skin), over the cloth and round under the belly. It keeps its width: when a
    foreleg comes back, the muscle above the elbow passes over it, as it does on a horse."""
    whole = b.run[int(round((GIRTH - b.f[0]) / .02)), -1]
    f = GIRTH + np.array([.040, .0135, -.0135, -.040])
    ff, ss = np.meshgrid(f, np.linspace(STRAP, whole, 16))
    ends = np.array([[np.interp(x, b.f, b.run[:, -1]) for x in f]])
    ss = STRAP + (ss - STRAP) / (whole - STRAP) * (ends - STRAP)
    lift = .0177 + .0045 * smooth((ss - STRAP) / .04) - .006 * smooth((ss - .47) / .07)
    top, low = b.off(ff, ss, lift), b.off(ff, ss, lift - .012)
    top[-1, :, 0] = low[-1, :, 0] = 0
    v, fc = sheet(top)
    way = v[fc].mean(1) - np.array([0, -GIRTH, 1.22])
    fc = facing(v, fc, way)
    n = smooth_normals(v, fc)
    n[np.abs(v[:, 0]) < 1e-9, 0] = 0
    out = [Part('Girth', 'Girth', v, fc, unit_rows(n))]
    for col, sign in ((0, -1.), (-1, 1.)):
        v, fc = sheet([top[:, col], low[:, col]])
        fc = facing(v, fc, np.array([0, sign, 0]))
        out.append(Part('Girth', 'Girth', v, fc, np.repeat([[0, sign, 0]], len(v), 0)))
    # All across, it goes with the skin under its middle.
    middle = under((top[:, 1] + top[:, 2]) / 2)
    for p in out:
        p.w = np.repeat(middle, 4, 0) if len(p.v) == top.shape[0] * 4 else np.tile(middle, (2, 1))
    return out + [p.flipped() for p in out]


# The seat's height over the `Saddle` bone along the spine, and the outline of seat and flap down the side: (down the skin, back edge, front edge).
RIDGE = [(-.118, .020), (-.104, .037), (-.065, .029), (.000, .022), (.070, .022), (.130, .029), (.185, .043), (.212, .045), (.232, .033)]
OUTLINE = np.array([(0, -.118, .232), (.03, -.116, .230), (.06, -.108, .224), (.09, -.088, .216), (.12, -.050, .212), (.15, -.012, .218), (.19, .014, .238), (.24, .030, .256), (.29, .048, .262), (.33, .074, .252), (.355, .112, .222)])


def lies(v):
    """The saddle's weights: it keeps to the `Saddle` bone, but its flaps go with the skin."""
    down = smooth((R.SEAT[2] - .015 - v[:, 2]) / .16)[:, None] * .85
    return R.four(under(v) * down + rigid(v, 'Saddle') * (1 - down))


def saddle(b, below):
    """A racing saddle of a pound or two: seat, forward-cut flaps, irons on short leathers. It lies just high enough for the cloth `below` never to
    show through, wherever the shoulder blades push it."""
    s = np.array([0, .022, .048, .078, .108, .140, .180, .225, .275, .320, .355])
    t = np.array([0, .10, .24, .40, .56, .72, .86, .95, 1.])
    back, front = np.interp(s, OUTLINE[:, 0], OUTLINE[:, 1]), np.interp(s, OUTLINE[:, 0], OUTLINE[:, 2])
    ff = front[:, None] * (1 - t) + back[:, None] * t
    ss = np.repeat(s[:, None], len(t), 1)
    spine = b.at(ff + .14, 0 * ff)
    ridge = 1.600 + spline(*np.array(RIDGE).T, ff.ravel()).reshape(ff.shape) - spine[..., 2]
    fall = smooth(1 - ss / .150)
    lift = .0150 + (ridge - .0150) * fall + .0105 * smooth((ss - .19) / .13)               # the flap's lower end lies over the girth's buckles
    top = b.off(ff + .14, ss, lift)
    one = slab('Saddle', 'Saddle', top, top)[0]
    one.w = lies(one.v)
    extra = rise(one, below, .0025).reshape(lift.shape)
    for _ in range(4):                           # no bumps: what lies beside a raised place comes up with it
        wide = np.pad(extra, 1, 'edge')
        extra = np.maximum(extra, (wide[:-2, 1:-1] + wide[2:, 1:-1] + wide[1:-1, :-2] + wide[1:-1, 2:]) / 4)
    lift = lift + extra
    deep, thin = np.minimum(lift - .004, .0088), smooth((ss - .10) / .08)                     # the seat's panels reach down to the cloth, the flap is leather only
    top, low = b.off(ff + .14, ss, lift), b.off(ff + .14, ss, np.maximum(deep, deep * (1 - thin) + (lift - .013) * thin))
    out = slab('Saddle', 'Saddle', top, low)
    for p in out:
        p.w = lies(p.v)

    def flap(f, down):
        """The flap's height off the skin at a place of its own."""
        i = np.searchsorted(s, down) - 1
        k = (down - s[i]) / (s[i + 1] - s[i])
        return (1 - k) * np.interp(-f, -ff[i], lift[i]) + k * np.interp(-f, -ff[i + 1], lift[i + 1])
    out += leather(b, flap) + iron()
    return out + [p.flipped() for p in out]


TREAD = K.J['ball'] + np.array([0, 0, -.0315])          # under the ball of the jockey's foot, against the `Saddle` bone


def iron():
    """A racing iron: a light hoop about the foot, with a flat tread."""
    path = [(-.050, 0), (0, -.0015), (.050, 0), (.0565, .010), (.0545, .040), (.044, .074), (.022, .100), (0, .108), (-.022, .100), (-.044, .074), (-.0545, .040), (-.0565, .010)]
    p = R.SEAT + TREAD + np.array([(x, 0, z) for x, z in path])
    return [hoop('Saddle', 'Iron', p, R.SEAT + TREAD + np.array([0, 0, .045]), P(1, 0), np.array([.0135] * 3 + [.010] + [.0055] * 7 + [.010]), .0035)]


def hoop(mesh, material, p, mid, along, wide, thick):
    """A closed band through the points `p` around `mid`: half `wide` to either side along `along`, `thick` out and in."""
    out = unit_rows(p - mid)
    rows = [p + out * thick + along * wide[:, None], p + out * thick - along * wide[:, None], p - out * thick - along * wide[:, None], p - out * thick + along * wide[:, None]]
    v, f = sheet(np.array(rows + rows[:1]), closed=True)
    v, f = v[:4 * len(p)], f % (4 * len(p))
    c = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    ring = np.repeat(p[None], 4, 0).reshape(-1, 3)
    if (c * (v[f].mean(1) - ring[f].mean(1))).sum() < 0:
        f = f[:, ::-1]
    return Part(mesh, material, v, f, smooth_normals(v, f), None, rigid(v, 'Saddle'))


def band(line, across, face, wide, thick):
    """A flat strap about a line, closed all round: half `wide` to either side along `across`, half `thick` along `face`."""
    n = len(line)
    rows = [line + across * a * wide + face * b * thick for a, b in ((-1, -1), (-1, 1), (1, 1), (1, -1))]
    v, f = sheet(np.array(rows + rows[:1]))
    v, f = v[:4 * n], f % (4 * n)
    c = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    middle = np.tile(line, (4, 1))
    if (c * (v[f].mean(1) - middle[f].mean(1))).sum() < 0:
        f = f[:, ::-1]
    return v, f


def leather(b, flap):
    """The stirrup leather: down along the flap, going with it, then out to the iron."""
    top = R.SEAT + TREAD + np.array([-.004, 0, .106])
    a = [b.off(.14 + x, y, flap(x, y) + .0042) for x, y in ((.180, .100), (.186, .150), (.191, .195))]
    line, _ = through([np.array(p) for p in a] + [top * .5 + np.array(a[-1]) * .5 + np.array([-.006, 0, 0]), top], 9)
    t = np.gradient(line, axis=0)
    across = unit_rows(P(1, 0) - (t @ P(1, 0) / (t * t).sum(1))[:, None] * t)
    face = unit_rows(np.cross(across, t))
    face = face * np.sign(face[:, :1])
    v, f = band(line, across, face, .0105, .0018)
    w = lies(line)
    on = smooth((line[:, 2] - top[2]) / (a[-1][2] - top[2]))[:, None]
    w = R.four(w * on + rigid(line, 'Saddle') * (1 - on))
    return [Part('Saddle', 'Saddle', v, f, smooth_normals(v, f), None, np.tile(w, (4, 1)))]


# ---- bridle, reins, blinkers -----------------------------------------------------------------------------------------------------

def strap(clay, path, wide, count, high=.0075, mirror=False, lift=None):
    """A strap lying on the skin along a path; `mirror`: the path ends at the midline and goes on over the other side."""
    line, marks = through(path, count)
    if lift is not None:
        lift = np.interp(np.linspace(0, 1, count), marks, lift)
    else:
        lift = np.zeros(count)
    line = clay.drop(line, 8, flat=np.abs(line[:, 0]) < 1e-6)
    if mirror:
        line = np.concatenate([line, line[-2::-1] * FLIP])
        lift = np.concatenate([lift, lift[-2::-1]])
    for _ in range(2):                           # even it out, keeping its ends
        line[1:-1] = line[1:-1] * .5 + (line[:-2] + line[2:]) * .25
    n = clay.broad_normal(np.where(line[:, :1] < 0, line * FLIP, line), .012)
    n = np.where(line[:, :1] < 0, n * FLIP, n)
    t = np.gradient(line, axis=0)
    side = unit_rows(np.cross(n, t))
    edge = []
    for k, h in ((-.5, .0008), (-.40, high), (.40, high), (.5, .0008)):
        p = line + side * wide * k
        left = np.where(p[:, :1] < 0, p * FLIP, p)
        left = clay.drop(left, 4)
        p = np.where(p[:, :1] < 0, left * FLIP, left)
        edge.append(p + n * (h + lift)[:, None])
    v, f = sheet(edge)
    f = facing(v, f, n[(f % len(line))].mean(1))
    return Part('Bridle', 'Leather', v, f, smooth_normals(v, f), None, under(v))


JOIN = H(.050, -.082, .078)                      # where brow band, crown piece, cheek piece and throat lash meet, below the ear


def ring_of(centre, radius, thick, count=14, sides=4):
    """The bit's ring, flat against the cheek."""
    a = np.linspace(0, 2 * np.pi, count, endpoint=False)
    b = np.linspace(0, 2 * np.pi, sides, endpoint=False) + np.pi / 4
    d = np.cos(a)[:, None] * S.FACE + np.sin(a)[:, None] * S.OUT
    rows = [centre + d * (radius + thick * np.cos(x)) + SIDE * thick * np.sin(x) for x in b]
    v, f = sheet(np.array(rows + rows[:1]), closed=True)
    v, f = v[:sides * count], f % (sides * count)
    c = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    middle = np.tile(centre + d * radius, (sides, 1))
    if (c * (v[f].mean(1) - middle[f].mean(1))).sum() < 0:
        f = f[:, ::-1]
    return v, f


def bridle(clay):
    out = [strap(clay, [JOIN, H(.000, -.075, .070), H(-.046, -.055, .040), H(-.052, -.036, 0)], .021, 8, mirror=True, lift=[0, 0, .004, .007]),
           strap(clay, [JOIN, H(.052, -.030, .068), H(.058, -.002, .036), H(.060, .010, 0)], .019, 7, mirror=True),
           strap(clay, [H(.352, -.176, 0), H(.350, -.140, .040), H(.347, -.080, .055), H(.342, -.018, .042), H(.340, 0, 0)][::-1], .021, 10, mirror=True),
           strap(clay, [JOIN, H(.030, -.130, .076), H(.040, -.190, .074), H(.072, -.243, .062), H(.112, -.282, .030), H(.128, -.293, 0)], .013, 12, mirror=True)]
    out = [p for p in out]
    cheek = strap(clay, [JOIN, H(.130, -.108, .086), H(.230, -.104, .075), H(.340, -.096, .055), H(.420, -.100, .050), reins.BIT['.L'] - S.FACE * .024 + S.OUT * .004], .018, 14)
    v, f = ring_of(reins.BIT['.L'] + SIDE * .004, .030, .0042)
    ring = Part('Bridle', 'Steel', v, f, smooth_normals(v, f), None, rigid(v, 'Head'))
    return out + [cheek, cheek.flipped(), ring, ring.flipped()]


def posed_coat():
    """The coat on the mean of the gallop: averaged over the stride, left and right made even."""
    d = horse_data.horse()
    on = d['part'] == 0
    v, w = d['v'][on], d['w'][on]
    p = np.mean([R.bend(v, w, pose) for pose in reins.mean_pose()], 0)
    f = d['f'][(d['part'][d['f'][:, 0]] == 0)]
    return p, f, w


def side_of(v, f, q):
    """How far out (|x|) the skin lies at points' heights and places along, for the left side; 0 where there is none."""
    a, b, c = v[f[:, 0]], v[f[:, 1]], v[f[:, 2]]
    left = (a[:, 0] + b[:, 0] + c[:, 0]) > 0
    a, b, c = a[left], b[left], c[left]
    out = np.zeros(len(q))
    for i, p in enumerate(q):
        d1, d2, d = b[:, 1:] - a[:, 1:], c[:, 1:] - a[:, 1:], p[1:] - a[:, 1:]
        det = d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]
        with np.errstate(divide='ignore', invalid='ignore'):
            s = (d[:, 0] * d2[:, 1] - d[:, 1] * d2[:, 0]) / det
            t = (d1[:, 0] * d[:, 1] - d1[:, 1] * d[:, 0]) / det
        hit = (s >= -1e-6) & (t >= -1e-6) & (s + t <= 1 + 1e-6)
        if hit.any():
            out[i] = (a[hit, 0] + s[hit] * (b[hit, 0] - a[hit, 0]) + t[hit] * (c[hit, 0] - a[hit, 0])).max()
    return out


def rein(clay):
    """From the bit along the neck to the hand and on over the withers to the other side. It is drawn on the mean of the gallop, where it runs
    straight but for the neck in its way, and taken back to the standing horse through the weights that carry it."""
    poses = reins.mean_pose()

    def mean(fn):
        return np.mean([fn(p) for p in poses], 0)
    skin_v, skin_f, skin_w = posed_coat()
    bit = mean(lambda p: p['Head'][0] @ (reins.BIT['.L'] + SIDE * .006 - R.HEAD['Head']) + p['Head'][1])
    grip = mean(lambda p: p['Saddle'][0] @ reins.GRIP['.L'] + p['Saddle'][1])
    way = unit(grip - bit)
    bit = bit + way * .030
    long = np.linalg.norm(grip - bit)
    t = np.linspace(0, 1, 17)
    line = bit + (grip - bit) * t[:, None]
    out = side_of(skin_v, skin_f, line)
    push = np.maximum(out + .0095, line[:, 0])
    push[0], push[-1] = line[0, 0], line[-1, 0]
    for _ in range(3):                           # it runs taut over what is in its way
        push[1:-1] = np.maximum(push[1:-1], (push[:-2] + push[2:]) / 2)
    line[:, 0] = push
    # Past the hand: the bight, over the neck before the withers.
    back = np.array([.085, .160])
    on = np.abs(skin_v[:, 0]) < .012
    top = [skin_v[on][np.argsort(np.abs(skin_v[on][:, 1] - (grip[1] + x)))[:6], 2].max() for x in back]
    bow = np.linspace(0, np.pi / 2, 7)
    turn = .100 + .062 * np.sin(bow)
    loop = np.stack([.060 * np.cos(bow), grip[1] + turn, np.interp(turn, back, top) + .008 + .010 * np.sin(bow)], 1)
    loop[-1, 0] = 0
    whole = np.concatenate([line, [(grip + loop[0]) / 2 + np.array([.004, 0, 0])], loop])
    lie = np.concatenate([np.zeros(len(line)), smooth(np.linspace(0, 1, 8) * 1.3)])        # from standing on edge beside the neck to lying flat over it
    d = np.gradient(whole, axis=0)
    d = unit_rows(d)
    up = unit_rows(np.array([[0, 0, 1.]]) - d[:, 2:3] * d)
    flat = unit_rows(P(1, .25) - (d @ P(1, .25))[:, None] * d)
    wide = unit_rows(up * (1 - lie)[:, None] + flat * lie[:, None])
    face = np.cross(wide, d)
    v, f = band(whole, wide, face, .0095, .0020)
    n0 = len(whole)
    # Weights: the head's at the bit, then those of the neck beside it, and at the hand exactly the ones the hands follow.
    w = np.zeros((n0, len(R.NAMES)))
    hand = reins.weights()
    for i, p in enumerate(whole):
        k = np.argsort(np.linalg.norm(skin_v - p, axis=1))[:24]
        near = skin_w[k].mean(0)
        a = t[i] if i < len(t) else 1.
        head = 1 - smooth(np.array(a / .55))
        close = smooth(np.array((a - .62) / .33)) if i < len(t) else 1 - smooth(np.array((i - len(t) + 1) / 4))
        row = near * (1 - close) + hand * close
        w[i] = row * (1 - head)
        w[i, R.NAMES.index('Head')] += head
    w = R.four(w)
    w = np.tile(w, (4, 1))
    # Back to the standing horse.
    rest = np.zeros_like(v)
    for i in range(len(v)):
        m = mean(lambda p: reins.carried(p, w[i]))
        rest[i] = np.linalg.solve(m[:, :3], v[i] - m[:, 3])
    mid = np.abs(v[:, 0]) < 1e-9
    rest[mid, 0] = 0
    one = Part('Reins', 'Leather', rest, f, smooth_normals(rest, f), None, w)
    return [one, one.flipped()], long


def clear(v, f, n, gap=.0012):
    """Lifts a sheet along its normals where the skin under it would show through."""
    skin = coat()[0]
    skin = skin[((skin > v.min(0) - .01) & (skin < v.max(0) + .01)).all(1)]
    near, edge = around(f, len(v)), rim(v, f)
    for _ in range(5):
        up = np.zeros(len(v))
        for p in skin:
            high, t = height(p, v, f, near, edge)
            if high is not None and abs(high) < .015:
                up[t] = np.maximum(up[t], high + gap)
        if up.max() < 1e-4:
            break
        v = v + n * up[:, None]
    return v


def hood(clay):
    """Blinkers: a cloth hood from behind the ears to half way down the face, open at eyes and ears, a cup behind each eye."""
    ear = S.J['ear'] + (S.J['ear'] - S.J['ear_tip']) * .10
    way = unit(S.J['ear_tip'] - S.J['ear'])

    def back(p):
        s, u = on_head(p)
        return s + .046 - .55 * smooth(-(u + .05) / .24) * .30

    def front(p):
        s, u = on_head(p)
        return .324 + .06 * np.minimum(0, u + .05) - s

    def eyes(p):
        q = p - S.EYE
        return np.sqrt((q @ S.SLANT / 1.30) ** 2 + (q @ S.LID) ** 2 + (q @ S.LOOK * .5) ** 2) - .0315

    def ears(p):
        q = p - ear
        return np.linalg.norm(q - (q @ way)[:, None] * way, axis=1) - .037
    corners = np.array([H(s, u) for s in (-.09, .40) for u in (-.32, .06)])
    lo, hi = corners.min(0) - .03, corners.max(0) + .03
    lo[0], hi[0] = -.02, .14

    def size(p):
        return np.minimum(.040, .018 + .34 * np.maximum(0, np.minimum(np.abs(eyes(p)), np.abs(ears(p)) + .004)))
    v, f = cast(clay, lo, hi, .011, size, cut=[front, back, lambda p: on_head(p)[1] + .268, lambda p: np.maximum(eyes(p), .05 - p[:, 0]), lambda p: np.where(p[:, 2] > ear[2] - .05, ears(p), 1.)])
    n = clay.broad_normal(v, .008)
    n[v[:, 0] == 0, 0] = 0
    n = unit_rows(n)
    outer = clear(v + n * .0042, f, n)
    out = [Part('Blinkers', 'Blinkers', outer, f, n, None, under(v))]
    # The hem, so that the cloth has an edge.
    e = np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]])
    have = set(map(tuple, e))
    rim = np.array([(a, b) for a, b in map(tuple, e) if (b, a) not in have and not (v[a, 0] == 0 and v[b, 0] == 0)])
    a, b = rim[:, 0], rim[:, 1]
    k = np.arange(len(rim))
    hv = np.concatenate([outer[a], outer[b], v[a] - n[a] * .001, v[b] - n[b] * .001])
    m = len(rim)
    hf = np.concatenate([np.stack([k + m, k, k + 2 * m], 1), np.stack([k + m, k + 2 * m, k + 3 * m], 1)])
    out.append(Part('Blinkers', 'Blinkers', hv, hf, np.concatenate([n[a], n[b], n[a], n[b]]), None, under(hv)))
    # The cup: half a bowl behind the eye, open to the front.
    centre = S.EYE + S.LOOK * .002
    turn = np.linspace(-np.pi * .52, np.pi * .52, 11)
    rows = []
    for h, r in ((0., .040), (.018, .047), (.036, .0475), (.049, .042)):
        ring = centre - np.cos(turn)[:, None] * S.SLANT * r * 1.08 + np.sin(turn)[:, None] * S.LID * r
        rows.append(ring + S.LOOK * h - S.SLANT * h * .10)
    base = clay.drop(rows[0], 8)
    rows[0] = base + clay.normal(base, .004) * .003
    rows = np.array(rows)
    v, f = sheet(rows)
    f = facing(v, f, (v[f].mean(1) - centre))
    n = smooth_normals(v, f)
    w = rigid(v, 'Head')
    out += [Part('Blinkers', 'Blinkers', v + n * .0012, f, n, None, w), Part('Blinkers', 'Blinkers', v - n * .0012, f[:, ::-1], -n, None, w)]
    return out


def welded(parts):
    """Left halves with their mirrors, for parts that stop at the midline."""
    return parts + [p.flipped() for p in parts]


def tack(say=print):
    import tack_gear
    import tack_stock
    clay = S.horse()
    head = Clay()
    S.neck(head)
    S.head(head)
    b = Barrel(clay)
    towel = cloth(b)
    out = saddle(b, towel[0]) + towel + girth(b) + bridle(head)
    lines, long = rein(clay)
    out += lines + welded(hood(head)) + tack_stock.stock(b) + tack_gear.gear(clay, head)
    total = {}
    for p in out:
        total[p.mesh] = total.get(p.mesh, 0) + len(p.f)
    say('  triangles:', total, 'in all', sum(total.values()), '| rein from bit to hand %.2f m' % long)
    return out
