"""The whole thoroughbred as parts ready to skin: the coat (`horse_coat`) mirrored and painted with its masks, ears, eyes, hooves, and
the hair as solid locks. Numpy only: `horse(half)` returns a list of `Part`s."""
import random
import numpy as np
import horse_shape as S
from horse_shape import H, J, P, FACE, OUT, POLL, EYE, EYE_R, LOOK, LID, SLANT
from horse_coat import CORONET, LINING, LOWER, coronet, eye_line, near_eye, on_head, size
from sdf import openness, smooth, spline, unit, unit_rows

X = np.array([1., 0., 0.])


class Part:
    """Triangles of one material with what the shader and the skeleton need: per point a normal, `shade` (1 open, 0 hidden), `points`
    (black on a bay) and `dapple`; per corner the two maps. `skin` tells the rig how to weigh it."""

    def __init__(self, name, material, v, f, n=None, skin='body', shade=None, points=None, dapple=None, tag=None, uv0=None, uv1=None):
        self.name, self.material, self.skin = name, material, skin
        self.v, self.f = np.asarray(v, float), np.asarray(f, int)
        self.n = face_normals(self.v, self.f) if n is None else n
        k, m = len(self.v), len(self.f)
        self.shade = np.ones(k) if shade is None else np.asarray(shade, float)
        self.points = np.zeros(k) if points is None else np.asarray(points, float)
        self.dapple = np.zeros(k) if dapple is None else np.asarray(dapple, float)
        self.tag = np.zeros(k, int) if tag is None else tag
        self.uv0 = np.full((m, 3, 2), 2.) if uv0 is None else uv0
        self.uv1 = np.zeros((m, 3, 2)) if uv1 is None else uv1

    def flipped(self):
        """The same on the other side."""
        return Part(self.name, self.material, self.v * [-1, 1, 1], self.f[:, ::-1], self.n * [-1, 1, 1], self.skin, self.shade, self.points, self.dapple,
                    self.tag, self.uv0[:, ::-1], self.uv1[:, ::-1])


def face_normals(v, f):
    c = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    n = np.zeros_like(v)
    for i in range(3):
        np.add.at(n, f[:, i], c)
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)


def loft(rings, cap_start=None, cap_end=None):
    """Triangles through rings of equally many points (each closed), wound outward when the rings run away from the viewer clockwise.
    `cap_*`: a point to close that end with."""
    k = len(rings[0])
    v = [p for r in rings for p in r]
    f = []
    for j in range(len(rings) - 1):
        for i in range(k):
            a, b = j * k + i, j * k + (i + 1) % k
            f += [(a, b, b + k), (a, b + k, a + k)]
    if cap_start is not None:
        v.append(cap_start)
        f += [((i + 1) % k, i, len(v) - 1) for i in range(k)]
    if cap_end is not None:
        v.append(cap_end)
        o = (len(rings) - 1) * k
        f += [(o + i, o + (i + 1) % k, len(v) - 1) for i in range(k)]
    return outward(np.array(v), np.array(f))


def outward(v, f):
    """Faces turned so that the closed shape's volume is positive."""
    a, b, c = v[f[:, 0]] - v.mean(0), v[f[:, 1]] - v.mean(0), v[f[:, 2]] - v.mean(0)
    return (v, f) if (np.cross(a, b) * c).sum() > 0 else (v, f[:, ::-1])


# ---- the coat and its masks ---------------------------------------------------------------------------------------------------

def leg_of(p):
    """0 none, 1 fore, 3 hind (of the left side) for points low enough to belong to a leg."""
    fore = (p[:, 2] < .70) & (-p[:, 1] > 0)
    hind = (p[:, 2] < .80) & (-p[:, 1] < -.45)
    return np.where(fore, 1, np.where(hind, 3, 0))


def up_leg(p, leg):
    """How far up the lower leg a point lies: 0 at the coronet, 1 at the middle of the knee or hock."""
    top = {1: J['knee'][2], 3: J['hock'][2]}[leg]
    rise = coronet('f' if leg == 1 else 'h')(p) / .93
    low = CORONET['f' if leg == 1 else 'h'][0][2] - .016
    z = p[:, 2] - low
    mix = smooth(z / .10)
    return (rise * (1 - mix) + z * mix) / (top - low)


def soften(a, f, own, rounds=2):
    """Values per point averaged with their neighbours', apart from the points marked `own`."""
    e = np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]])
    e = e[~own[e].any(1)]
    for _ in range(rounds):
        total, count = a.copy(), np.ones(len(a))
        for i, j in ((0, 1), (1, 0)):
            np.add.at(total, e[:, i], a[e[:, j]])
            np.add.at(count, e[:, i], 1)
        a = total / count
    return a


EYE_ARC = .1150


def face_map(p):
    """Across the face (0.5 the midline, 0 and 1 the eyes, measured round the face) and down it (0 the poll, 1 the lip)."""
    s, u = on_head(p)
    arc = np.abs(p[:, 0]) + .6 * np.maximum(0, -(u + .012))
    return np.stack([.5 + .5 * np.sign(p[:, 0]) * arc / EYE_ARC, s / .615], 1)


def paint(half, clay):
    """The left half's masks and maps."""
    v, f, n, tag = half['v'], half['f'], half['n'], half['tag']
    s, u = on_head(v)
    ahead = -v[:, 1]
    head = (ahead > 1.0) & (s > -.06)
    lining = (tag & LINING) > 0
    shade = soften(openness(clay, S.LO, S.HI, v, n), f, lining)
    curve = soften(clay.bend(v, n, np.clip(.75 * size(v), .016, .040)), f, lining)
    shade = np.clip(shade, 0, 1) ** 1.15 * np.clip(1 + np.where(curve < 0, 3.2, 1.2) * curve, .62, 1.12)
    shade = np.clip(shade * 1.06, .05, 1)
    lids = np.abs(np.where(near_eye(v), eye_line(v), 9.))
    shade = np.where(lids < .010, shade * (.62 + .38 * smooth(lids / .010)), shade)
    shade = np.where(lining, .16, shade)
    # Black on a bay: the legs to above knee and hock, the muzzle.
    leg = leg_of(v)
    points = np.where(leg == 1, 1 - smooth((v[:, 2] - .49) / .19), np.where(leg == 3, 1 - smooth((v[:, 2] - .59) / .19), 0.))
    muzzle = smooth((s - .435 + .25 * np.maximum(0, -(u + .11))) / .085) * head
    points = np.maximum(points, muzzle)
    points = np.maximum(points, .85 * (1 - smooth(lids / .0085)))
    points = np.where(lining, 1., points)
    dapple = smooth((v[:, 2] - .97) / .18) * (1 - smooth((ahead - .66) / .26)) * smooth((n[:, 2] + .80) / .40)
    dapple *= 1 - smooth((ahead - .50) / .3) * smooth((v[:, 2] - 1.45) / .2) * .6
    # The maps are per face, so their edges stay sharp.
    mid = v[f].mean(1)
    uv0 = np.full((len(f), 3, 2), 2.)
    fs, _ = on_head(mid)
    at = face_map(v)
    ok = (-mid[:, 1] > 1.05) & (fs > -.03) & (np.abs(face_map(mid)[:, 0] - .5) < .62) & ~lining[f].any(1) & ((tag[f] & LOWER) == 0).all(1) & (on_head(mid)[1] > -.105)
    uv0[ok] = at[f[ok]]
    uv1 = np.zeros((len(f), 3, 2))
    for k in (1, 3):
        rise = up_leg(v, k)
        mine = (leg_of(mid) == k) & (up_leg(mid, k) < 1.3)
        uv1[mine, :, 0] = k
        uv1[mine, :, 1] = np.maximum(0, rise[f[mine]])
    return Part('Coat', 'Coat', v, f, n, 'body', shade, points, dapple, tag, uv0, uv1)


def whole(part):
    """The left half and its mirror, sewn together along x = 0."""
    v, f = part.v, part.f
    mid = v[:, 0] == 0
    to = np.where(mid, np.arange(len(v)), 0)
    to[~mid] = len(v) + np.arange((~mid).sum())

    def both(a, sign=None):
        return np.concatenate([a, a[~mid] if sign is None else a[~mid] * sign])
    uv0, uv1 = part.uv0[:, ::-1].copy(), part.uv1[:, ::-1].copy()
    on = uv0[:, :, 0] < 1.9
    uv0[on, 0] = 1 - uv0[on, 0]
    uv1[:, :, 0] += uv1[:, :, 0] > 0
    return Part(part.name, part.material, both(v, [-1, 1, 1]), np.concatenate([f, to[f][:, ::-1]]), both(part.n, [-1, 1, 1]), part.skin, both(part.shade),
                both(part.points), both(part.dapple), both(part.tag), np.concatenate([part.uv0, uv0]), np.concatenate([part.uv1, uv1]))


# ---- ears, eyes, hooves -----------------------------------------------------------------------------------------------------

def ear(clay):
    """A cup growing out of the skull: round at its root, open to the front higher up, its edges drawing together to a tip that turns in."""
    a, b = J['ear'], J['ear_tip']
    axis = unit(b - a)
    long = np.linalg.norm(b - a)
    way = P(1., 0, .55)
    way = unit(way - axis * (way @ axis))
    side = np.cross(way, axis)
    side = side if side[0] > 0 else -side
    #        up   half width, back depth, hollow (the front's depth: above 0 bulges, below 0 is cupped)
    rows = [(-.05, .0245, .0255, 1.0), (.06, .0235, .0235, .85), (.16, .0245, .0225, .20), (.28, .0275, .0220, -.55), (.45, .0300, .0205, -.82), (.63, .0265, .0170, -.82),
            (.81, .0170, .0110, -.70), (.94, .0075, .0060, -.30)]
    back = [(-1., 0.), (-.86, -.55), (-.36, -.95), (.36, -.95), (.86, -.55), (1., 0.)]
    front = [(.55, .72), (0., 1.), (-.55, .72)]
    rings, shade, dark = [], [], []
    for t, w, d, h in rows:
        c = a + axis * (long * t) + X * .012 * np.sin(np.pi * np.clip(t, 0, 1)) - way * .006 * np.sin(np.pi * np.clip(t, 0, 1))
        ring = np.array([c + side * x * w + way * y * d for x, y in back] + [c + side * x * w + way * y * d * h for x, y in front])
        inside = .34 if h < 0 else 1 - .45 * smooth((t - .02) / .10)
        shade += [.95, 1, 1, 1, 1, .95] + [inside, inside * .8, inside]
        rim = smooth((t - .05) / .25)
        dark += [rim, .25 * rim, .1 * rim, .1 * rim, .25 * rim, rim] + [.35 * rim] * 3
        rings.append(ring)
    # Its root lies on the skull and turns into it.
    foot = clay.drop(rings[0] + (rings[0] - rings[0].mean(0)) * .16, 8)
    skin = clay.normal(foot, .006)
    rings.insert(0, foot - skin * .0015)
    v, f = loft(rings, cap_end=b)
    n = face_normals(v, f)
    k = len(back) + len(front)
    n[:k] = skin
    n[k:2 * k] = unit_rows(n[k:2 * k] + .5 * skin)
    return Part('Ear', 'Coat', v, f, n, 'ear', [.80] * k + [.92] * k + shade[k:] + [1.], [0.] * k + dark + [1.])


def eyeball():
    rings = [[EYE + EYE_R * (LOOK * np.cos(t) + (SLANT * np.cos(a) + LID * np.sin(a)) * np.sin(t)) for a in np.arange(12) * np.pi / 6] for t in np.radians((66, 44, 22))]
    v, f = loft(rings, cap_end=EYE + LOOK * EYE_R)
    f = f if np.cross(v[f[0, 1]] - v[f[0, 0]], v[f[0, 2]] - v[f[0, 0]]) @ (v[f[0, 0]] - EYE) > 0 else f[:, ::-1]
    n = (v - EYE) / EYE_R
    # The upper lid shades it.
    up = (v - EYE) @ LID
    return Part('Eye', 'Eye', v, f, n, 'head', 1 - .55 * smooth((up + .001) / .016))


def hoof(leg, ring, sides=14):
    """The wall runs straight from the coronet's ring to the ground, and a flat sole closes it."""
    toe = J['toe_' + leg]
    x = J['coffin_' + leg][0]
    length, wide = (.0620, .0610) if leg == 'f' else (.0605, .0565)
    c = ring.mean(0)
    angle = np.arctan2(ring[:, 0] - c[0], -(ring[:, 1] - c[1]))
    order = np.argsort(angle)
    a, r = angle[order], ring[order]
    a, r = np.concatenate([a - 2 * np.pi, a, a + 2 * np.pi]), np.concatenate([r, r, r])
    turn = np.arange(sides) * 2 * np.pi / sides
    turn = np.where(turn > np.pi, turn - 2 * np.pi, turn)
    top = np.stack([np.interp(turn, a, r[:, k]) for k in range(3)], 1)
    up = unit(S.J['fetlock_' + leg] - S.J['coffin_' + leg])
    mid = np.array([x, toe[1] + length, 0.])
    pinch = 1 - .26 * smooth((-np.cos(turn) - .25) / .75)
    ground = np.stack([mid[0] + wide * pinch * np.sign(np.sin(turn)) * np.abs(np.sin(turn)) ** .88, mid[1] - length * np.cos(turn), np.zeros(sides)], 1)
    rings = [c + (top - c) * .93 + up * .008, c + (top - c) * .995, ground]
    v, f = loft(rings)
    f = f if np.cross(v[f[0, 1]] - v[f[0, 0]], v[f[0, 2]] - v[f[0, 0]]) @ (v[f[0, 0]] - c) > 0 else f[:, ::-1]
    n = face_normals(v, f)
    k = len(v)
    v = np.concatenate([v, ground, [mid + [0, 0, .006]]])
    sole = np.array([(k + i, k + (i + 1) % sides, k + sides) for i in range(sides)])
    if np.cross(v[sole[0, 1]] - v[sole[0, 0]], v[sole[0, 2]] - v[sole[0, 0]])[2] > 0:
        sole = sole[:, ::-1]
    n = np.concatenate([n, np.repeat([[0, 0, -1.]], sides + 1, 0)])
    shade = np.concatenate([np.full(sides, .55), np.full(sides, .80), np.full(sides, .92), np.full(sides + 1, .5)])
    return Part('Hoof', 'Hoof', v, np.concatenate([f, sole]), n, 'hoof_' + leg, shade)


# ---- hair -------------------------------------------------------------------------------------------------------------------

def lock(path, outs, widths, thick, name, skin, point=None, shade=(.62, 1.), sides=6):
    """One solid lock along `path`, flat against what it lies on (`outs`: the way its broad face looks), drawn out to a point."""
    path = np.asarray(path, float)
    rings, dark = [], []
    m = len(path)
    shape = [(-1., 0.), (-.62, .72), (.05, 1.), (.66, .66), (1., 0.), (0., -.55)] if sides == 6 else [(-1., 0.), (-.4, .9), (.5, .85), (1., 0.), (0., -.6)]
    for i in range(m):
        t = unit(path[min(i + 1, m - 1)] - path[max(i - 1, 0)])
        o = unit(outs[i] - t * (outs[i] @ t))
        s = np.cross(t, o)
        rings.append([path[i] + s * x * widths[i] + o * y * thick[i] for x, y in shape])
        k = shade[0] + (shade[1] - shade[0]) * smooth(i / max(1, m - 1) * 1.6)
        dark += [k * .80, k * .95, k, k * .95, k * .80, k * .55] if sides == 6 else [k * .8, k, k, k * .8, k * .55]
    tip = path[-1] + (path[-1] - path[-2]) * .8 if point is None else point
    v, f = loft(rings, cap_start=path[0] - (path[1] - path[0]) * .25, cap_end=tip)
    return Part(name, 'Hair', v, f, None, skin, dark + [shade[0] * .8, shade[1]])


def flow(clay, start, way, length, n, first=None, turn=.05):
    """A path of `n` points running over the skin from `start` along the direction `way` (at the start along `first`)."""
    p = clay.drop([start], 6)[0]
    steps = 28
    pts, outs = [p], [clay.normal([p], .004)[0]]
    way = unit(way)
    for i in range(steps):
        d = way
        if first is not None:
            k = smooth(np.array(i * length / steps / turn))
            d = unit(unit(first) * (1 - k) + way * k)
        o = outs[-1]
        d = unit(d - o * (d @ o))
        p = clay.drop([p + d * length / steps], 3)[0]
        pts.append(p)
        outs.append(clay.normal([p], .004)[0])
    pick = np.round(np.linspace(0, steps, n)).astype(int)
    return np.array(pts)[pick], np.array(outs)[pick]


def curtain(clay, name, skin, roots, ways, lengths, locks, rng, high=.012, rise=.010, back=None, first=None, notch=.36, rows=(0, .10, .30, .55, .80, 1.)):
    """Hair lying on the skin as one sheet with the relief of its locks: from each of `roots` along `ways`, `lengths` long. Its edges all
    come down to the skin, and the roots go into it, so nothing shows underneath. `back`: how far behind the root (against the way) the sheet starts."""
    m = 4 * locks + 1
    t = np.linspace(0, 1, m)
    root, way, length = roots(t), ways(t), lengths(t)
    lean = np.repeat([rng.uniform(-1, 1) for _ in range(locks)], 4)
    lean = np.append(lean, lean[-1])
    stretch = np.repeat([rng.uniform(1 - .5 * notch, 1 + .4 * notch) for _ in range(locks)], 4)
    stretch = np.append(stretch, stretch[-1])
    v, shade = [], []
    for i in range(m):
        w = (i % 4) / 4                                                  # across the lock: 0 the furrow between two
        full = np.sin(np.pi * w) ** .7 if w else 0.
        reach = length[i] * (stretch[i] if w else .5 * (stretch[max(i - 1, 0)] + stretch[i])) * (1 - notch * (1 - full))
        path, outs = flow(clay, root[i], way[i] + np.array([0, lean[i] * .10, 0]), reach, 9, first=None if first is None else first)
        end = smooth(np.array(min(t[i], 1 - t[i]) / .06))
        for j, r in enumerate(rows):
            p = spline(np.linspace(0, 1, 9), path, np.array([r]))[0]
            o = unit(spline(np.linspace(0, 1, 9), outs, np.array([r]))[0])
            up = np.interp(r, [0, .12, .45, .8, 1.], [0, 1., 1., .75, 0.])
            v.append(p + o * (up * end * (high + rise * (full - .5) * smooth(np.array((r - .08) / .4))) - (.001 if j else .009)))
            shade.append((.70 + .30 * full) * (.85 + .15 * smooth(np.array(r / .5))) * (1 if 0 < j < len(rows) - 1 else .7))
    k = len(rows)
    f = []
    for i in range(m - 1):
        for j in range(k - 1):
            a = i * k + j
            f += [(a, a + 1, a + k + 1), (a, a + k + 1, a + k)] if (i + j) % 2 else [(a, a + 1, a + k), (a + 1, a + k + 1, a + k)]
    v, f = np.array(v), np.array(f)
    n = face_normals(v, f)
    if (n * clay.normal(v, .01)).sum() < 0:
        f, n = f[:, ::-1], -n
    return Part(name, 'Hair', v, f, n, skin, shade)


CREST = [(1.100, 1.938), (1.05, 1.920), (.92, 1.848), (.78, 1.757), (.64, 1.674), (.54, 1.628), (.495, 1.618)]


def mane(clay, rng):
    """Pulled short, lying to the right."""
    line = np.array([P(f, z) for f, z in CREST])
    run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))])

    def roots(t):
        p = clay.drop(spline(run, line, t * run[-1]) + [0, 0, .02], 8, flat=np.ones(len(t), bool))
        return p + X * .016

    def ways(t):
        return np.array([[-.10, .22 - .10 * k, -1.] for k in t])

    def lengths(t):
        return .035 + (.125 + .020 * np.sin(np.pi * t)) * smooth(t / .08) * (1 - .97 * smooth((t - .78) / .22))
    return [curtain(clay, 'Mane', 'near', roots, ways, lengths, 17, rng, high=.012, rise=.010, first=(-1, .05, 0), notch=.20)]


def forelock(clay, rng):
    """From between the ears down the forehead."""
    def roots(t):
        return clay.drop([H(-.055 + .03 * abs(2 * k - 1), .06, .044 - .088 * k) for k in t], 8)

    def ways(t):
        return np.array([FACE + X * (.10 - .26 * k) for k in t])

    def lengths(t):
        return .205 - .075 * np.abs(2 * t - .9) ** 1.5
    return [curtain(clay, 'Forelock', 'head', roots, ways, lengths, 5, rng, high=.013, rise=.009, notch=.34)]


TAIL = [(-.712, 1.486), (-.768, 1.458), (-.818, 1.392), (-.850, 1.270), (-.862, 1.110), (-.858, .940), (-.846, .770), (-.834, .620), (-.826, .520)]


def tail(rng):
    """The dock's hair: one full body narrow at the root, breaking into locks at the end."""
    line = np.array([P(f, z) for f, z in TAIL])
    run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))])
    long = run[-1]
    at = np.array([0, .045, .11, .20, .33, .47, .62, .76, .88]) * long
    p = spline(run, line, at)
    #        half width, half depth
    wide = np.array([.030, .036, .043, .053, .066, .074, .073, .062, .040])
    deep = np.array([.030, .034, .037, .042, .050, .055, .053, .044, .028])
    rings, shade = [], []
    k = 10
    for i in range(len(p)):
        t = unit(p[min(i + 1, len(p) - 1)] - p[max(i - 1, 0)])
        back = unit(np.cross(X, t))
        back = back if back[1] > 0 else -back
        ring = []
        for j in range(k):
            a = j * 2 * np.pi / k
            # Shallow flutes between the strands, turning a little down its length.
            r = 1 + (.13 * np.cos(3 * a + i * .45) if 1 < i else 0)
            # The hair begins further up on top of the dock than under it.
            ring.append(p[i] + X * np.cos(a) * wide[i] * r + back * np.sin(a) * deep[i] * r - t * np.sin(a) * (.036, .022, .008, 0, 0, 0, 0, 0, 0)[i])
            shade.append((.86 + .14 * np.cos(3 * a + i * .45)) * (.9 if np.sin(a) > -.3 else .62))
        rings.append(ring)
    v, f = loft(rings, cap_start=p[0] - (p[1] - p[0]) * .3, cap_end=spline(run, line, np.array([long * .95]))[0])
    out = [Part('Tail', 'Hair', v, f, None, 'tail', shade + [.9, .7])]
    for x, y, a, b, w in ((-.034, .006, .40, 1.00, .030), (.036, .000, .44, 1.03, .030), (.004, .026, .36, 1.07, .034), (-.012, -.022, .48, 1.02, .030),
                          (.020, -.018, .52, .98, .026), (-.030, .024, .54, 1.04, .024), (.030, .022, .50, .97, .026)):
        d = np.linspace(a, b, 5) * long
        path = spline(run, line, np.minimum(d, long)) + np.outer(np.maximum(0, d - long), [0, .15, -1.])
        spread = np.array([.95, 1.15, 1.1, .85, .55])[:, None]
        path = path + np.array([[x, y, 0]]) * spread
        o = unit(np.array([x, y * 1.4, 0]))
        out.append(lock(path, [o] * 5, w * np.array([.55, 1., 1.05, .8, .45]), .55 * w * np.array([.55, 1., 1., .8, .5]), 'Tail', 'tail', shade=(.85, 1.), sides=5))
    return out


# ---- all of it --------------------------------------------------------------------------------------------------------------

def horse(half, clay=None, say=print):
    clay = clay or S.horse()
    rng = random.Random(7)
    coat = whole(paint(half, clay))
    parts = [coat]
    for one in (ear(clay), eyeball(), hoof('f', half['rings']['f']), hoof('h', half['rings']['h'])):
        one.name += '.L'
        two = one.flipped()
        two.name = one.name[:-1] + 'R'
        parts += [one, two]
    parts += mane(clay, rng) + forelock(clay, rng) + tail(rng)
    count = {}
    for p in parts:
        count[p.material] = count.get(p.material, 0) + len(p.f)
    say('  triangles:', count, 'in all', sum(count.values()))
    return parts
