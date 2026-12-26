"""The jockey's mesh, piece by piece of material, from the clay of `jockey_shape`: nets with seams, the silks' map, cap, peak and goggles.
Numpy only. `jockey()` returns whole `Piece`s in his crouch, without weights."""
import numpy as np
import jockey_shape as K
from casting import Piece, before, box, cast, outside, sizes
from jockey_shape import BROW, CAP, CREST, F, J, P
from sdf import along, smooth, spline, through, unit, unit_rows

SIDE = np.array([1., 0, 0])


def normals(clay, v, r=.006):
    n = clay.broad_normal(v, r)
    mid = v[:, 0] == 0
    n[mid, 0] = 0
    return unit_rows(n)


def sheet(rows, closed=False):
    """Faces of a grid of points (rows, columns, 3), its front to the side from which rows run up and columns to the right."""
    rows = np.asarray(rows, float)
    r, c = rows.shape[:2]
    i = np.arange(r * c).reshape(r, c)
    if closed:
        i = np.concatenate([i, i[:, :1]], 1)
    a, b, d, e = i[:-1, :-1].ravel(), i[:-1, 1:].ravel(), i[1:, :-1].ravel(), i[1:, 1:].ravel()
    return rows.reshape(-1, 3), np.concatenate([np.stack([a, b, e], 1), np.stack([a, e, d], 1)])


def smooth_normals(v, f):
    c = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    n = np.zeros_like(v)
    for i in range(3):
        np.add.at(n, f[:, i], c)
    return unit_rows(n)


# ---- where a point lies on torso and sleeve ----------------------------------------------------------------------------------

SPINE = through([P(-.055, .270), P(.03, .292), P(.13, .322), P(.23, .342), P(.31, .356), P(.365, .378)], 61)[0]
SLEEVE = through([J['shoulder'] + P(-.030, .010, -.045), J['shoulder'] + P(0, .01, 0), K.between('shoulder', 'elbow', .5), J['elbow'], K.between('elbow', 'wrist', .5), J['wrist']], 81)[0]
WAIST = P(-.012, .285)


def on_sleeve(p):
    """Above 0 on the sleeve's side of the armhole."""
    return K.TORSO.field(p) - K.ARM.field(p) - .020


def round_line(line, p, ahead):
    """How far along a line (0-1) points lie, and their angle about it from the direction `ahead` toward `ahead` x the line's direction."""
    i, t = along(line, p)
    d = np.gradient(line, axis=0)
    d = unit_rows(d[i] * (1 - t)[:, None] + d[i + 1] * t[:, None])
    q = p - (line[i] * (1 - t)[:, None] + line[i + 1] * t[:, None])
    a = unit_rows(ahead - (d @ ahead)[:, None] * d)
    return (i + t) / (len(line) - 1), np.arctan2((q * np.cross(d, a)).sum(1), (q * a).sum(1))


def inner_seam(p):
    """Zero along the sleeve's seam, on the side that faces the body."""
    i, t = along(SLEEVE, p)
    q = p - (SLEEVE[i] * (1 - t)[:, None] + SLEEVE[i + 1] * t[:, None])
    s, a = round_line(SLEEVE, p, SIDE)
    return np.linalg.norm(q, axis=1) * np.sin(a)


def silk_map(v, f):
    """Per corner: the torso's u from 0 at the breast bone by the left side (.25) to .5 down the back, v from waist to collar; sleeves 2 to 3 around
    (2.5 on the outside) and shoulder to cuff."""
    middle = v[f].mean(1)
    arm = on_sleeve(middle) > 0
    s, a = round_line(SPINE, v, K.UP)
    waist = along(SPINE, WAIST[None])
    s0 = (waist[0][0] + waist[1][0]) / (len(SPINE) - 1)
    a = np.where(v[:, 0] == 0, np.where(np.abs(a) > np.pi / 2, np.pi, 0), np.abs(a))
    torso = np.stack([.5 - a / (2 * np.pi), np.clip((s - s0) / (.985 - s0), 0, 1)], 1)
    s, a = round_line(SLEEVE, v, SIDE)
    m = round_line(SLEEVE, middle, SIDE)[1][:, None]
    a = m + (a[f] - m + np.pi) % (2 * np.pi) - np.pi                 # each face's corners on its own side of the seam
    sleeve = np.stack([2.5 + np.clip(a, -np.pi, np.pi) / (2 * np.pi), np.clip((s - .10) / .87, 0, 1)[f]], 2)
    return np.where(arm[:, None, None], sleeve, torso[f]), arm


def other_side(uv):
    """The map of the right half: the torso's runs on past .5, the sleeve's is the left one's."""
    uv[..., 0] = np.where(uv[..., 0] < 1.5, 1 - uv[..., 0], uv[..., 0])
    return uv


# ---- the pieces --------------------------------------------------------------------------------------------------------------

AXIS = unit(P(.94, .30))                         # up his back at the waist
SHIN = unit(J['ankle'] - J['knee'])
WRIST = unit(J['wrist'] - J['elbow'])


def silk(neck):
    c = K.silk()
    size = sizes(.047, ([J['shoulder'], J['elbow'], K.between('elbow', 'wrist', .6)], .07, .0330, .25), ([J['elbow']], .05, .0240, .2),
                 ([J['wrist']], .03, .0170, .16), ([P(.360, .372, .055), P(.360, .430, 0)], .02, .0210, .3))
    v, f = cast(c, *box(c), .012, size, cut=[before(WAIST - AXIS * .028, -AXIS), outside(neck, .022), before(J['wrist'] - WRIST * .004, WRIST)],
                lines=[(on_sleeve, None), (inner_seam, lambda p: (on_sleeve(p) > -1e-4) & (np.cos(round_line(SLEEVE, p, SIDE)[1]) < 0))])
    uv, arm = silk_map(v, f)
    return Piece('Silk', v, f, normals(c, v, .009), uv)


def collar(neck):
    """A band round the neck, over the jacket's opening."""
    place, way = P(.383, .381), unit(P(.90, .43))
    fore = unit(P(.43, -.90))
    a = np.linspace(0, 2 * np.pi, 16, endpoint=False)
    d = np.cos(a)[:, None] * -fore + np.sin(a)[:, None] * SIDE
    rows = []
    for up, off in ((-.020, .0060), (-.004, .0062), (.010, .0050), (.0105, -.002)):
        start = place + way * up
        s = np.full(len(a), .085)
        for _ in range(24):
            s -= .85 * neck.field(start + d * s[:, None], .05)
        rows.append(start + d * (s + off)[:, None])
    v, f = sheet(rows, closed=True)
    f, n = outward_from(v, f, place)
    u = np.linspace(.5, 1.5, 17)
    corner = np.stack(np.meshgrid(np.arange(4), np.arange(16), indexing='ij'), -1).reshape(-1, 2)
    col = corner[f][..., 1].astype(float)
    col = np.where((np.ptp(col, axis=1) > 8)[:, None] & (col < 8), col + 16, col)
    turn = (.5 - col / 16)                                            # by the left side round to the front, and on
    uv = np.stack([np.where(turn < 0, turn + 1, turn), np.ones_like(turn)], 2)
    wrap = np.ptp(uv[..., 0], axis=1) > .5
    uv[wrap, :, 0] = np.where(uv[wrap, :, 0] < .25, uv[wrap, :, 0] + 1, uv[wrap, :, 0])
    return Piece('Silk', v, f, n, uv)


def breeches():
    c = K.breeches()
    size = sizes(.040, ([J['knee']], .06, .0290, .25), ([P(-.012, .285, .06), P(-.012, .285, .12)], .04, .0330, .3))
    band = before(WAIST + AXIS * .004, AXIS)
    v, f = cast(c, *box(c), .012, size, cut=[lambda p: np.maximum(band(p), K.PELVIS.field(p) - K.LEG.field(p)), before(K.between('knee', 'ankle', .285), SHIN, .10)])
    return Piece('Breeches', v, f, normals(c, v, .009))


def boot():
    c = K.boot()
    size = sizes(.036, ([J['ankle'], J['ball'], J['ball'] + P(.05, 0)], .04, .0265, .3))
    v, f = cast(c, *box(c), .009, size, cut=[before(K.between('knee', 'ankle', .205), -SHIN)])
    return Piece('Boot', v, f, normals(c, v, .007))


def glove():
    c = K.glove()
    size = sizes(.0165, ([J['knuckle'] + P(.02, 0), J['knuckle'] + P(.02, -.03)], .02, .0145, .3))
    v, f = cast(c, *box(c, .01), .0045, size, cut=[before(J['wrist'] - WRIST * .022, -WRIST)])
    return Piece('Glove', v, f, normals(c, v, .005))


def face(collar, helmet):
    c = K.face()
    size = sizes(.026, ([F(.10, -.03)], .012, .0085, .18), ([F(.093, -.061), F(.080, -.062, .026)], .009, .0072, .18), ([F(-.012, -.016, .080)], .025, .0125, .25))
    v, f = cast(c, *box(c, .01), .005, size, cut=[outside(collar, .022), lambda p: .013 - K.above_rim(p)])
    return Piece('Skin', v, f, normals(c, v, .004))


def cap(fine=False):
    """The helmet's silk cover: shell, its underside, a peak and the bobble on top, which is rounder for somebody seen close."""
    c = K.cap()
    size = sizes(.030)
    v, f = cast(c, *box(c, .01), .009, size, cut=[K.above_rim])
    shell = Piece('Cap', v, f, normals(c, v, .002)).both()
    out = [shell]
    # Its rim, turned in to the head.
    rim = open_edge(shell.v, shell.f)
    centre = CAP + CREST * (rim - CAP).dot(CREST).mean()
    inner = centre + (rim - centre) * .72 + CREST * .006
    v, f = sheet([rim, inner], closed=True)
    out.append(Piece('Cap', v, turned(v, f, -CREST), np.repeat([-CREST], len(v), 0)))
    a = np.arctan2((rim - CAP) @ SIDE / K.SHELL[1], (rim - CAP) @ BROW / K.SHELL[0]) % (2 * np.pi)
    rim, a = rim[np.argsort(a)], np.sort(a)
    rim, a = np.concatenate([rim[-1:], rim, rim[:1]]), np.concatenate([a[-1:] - 2 * np.pi, a, a[:1] + 2 * np.pi])
    # The peak: out from the brow and a little down, thin, rounded.
    t = np.linspace(-1.02, 1.02, 13)
    long = .052 * np.cos(t / 1.02 * np.pi / 2) ** .62
    root = np.array([np.interp(x % (2 * np.pi), a, rim[:, k]) for x in t for k in range(3)]).reshape(-1, 3)
    way = unit_rows(np.cos(t)[:, None] * BROW + .75 * np.sin(t)[:, None] * SIDE - .30 * CREST)
    rows = [root + CREST * .010 - way * .004, root + CREST * .0065 + way * (long * .45)[:, None], root + CREST * .003 + way * long[:, None], root - CREST * .002 + way * (long * .97)[:, None],
            root - CREST * .001 + way * (long * .40)[:, None], root + CREST * .000 - way * .010]
    v, f = sheet(rows)
    out.append(Piece('Cap', v, *outward_from(v, f, root.mean(0) + BROW * .02)))
    # The bobble.
    top = K.on_shell(-.05, 0, 1, .010)
    n, rows = (14, ((.0110, -.012), (.0165, -.005), (.0195, .003), (.0180, .0105), (.0115, .0180))) if fine else (9, ((.0135, -.010), (.0195, .003), (.0130, .0165)))
    ring = [top + r * (np.cos(b) * BROW + np.sin(b) * SIDE) + h * CREST for r, h in rows for b in np.linspace(0, 2 * np.pi, n, endpoint=False)]
    v, f = sheet(np.array(ring).reshape(len(rows), n, 3), closed=True)
    v = np.concatenate([v, [top + CREST * .0215]])
    f = np.concatenate([f, [(len(ring) - n + i, len(ring) - n + (i + 1) % n, len(ring)) for i in range(n)]])
    out.append(Piece('Cap', v, *outward_from(v, f, top + CREST * .003)))
    return out


def open_edge(v, f):
    """The points round a net's one open edge, in order."""
    e = np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]])
    have = set(map(tuple, e))
    follow = {a: b for a, b in have if (b, a) not in have}
    run = [min(follow)]
    while follow[run[-1]] != run[0]:
        run.append(follow[run[-1]])
    return v[run]


def turned(v, f, way):
    """Faces turned so that they look the way `way` points."""
    c = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    return f[:, ::-1] if (c @ way).sum() < 0 else f


def outward_from(v, f, middle):
    """Faces turned away from a middle point, with their smooth normals."""
    c = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    if ((v[f].mean(1) - middle) * c).sum() < 0:
        f = f[:, ::-1]
    return f, smooth_normals(v, f)


def goggle(head, helmet):
    """Goggles over the eyes and their strap round the cap."""
    out = []
    t = np.linspace(-1.12, 1.12, 13)
    d = np.cos(t)[:, None] * K.FACE + np.sin(t)[:, None] * SIDE
    high = np.array([-.0205, -.0150, .0, .0150, .0205])
    lift = np.array([-.004, .0085, .0125, .0085, -.004])
    nose = np.exp(-(t / .20) ** 2) * .011
    rows = []
    for h, up in zip(high, lift):
        start = F(-.004, .0135 + h) + (nose * max(0, -h / .0205))[:, None] * K.CROWN
        # Out along `d` to the face's skin, then off it.
        s = np.full(len(t), .12)
        for _ in range(24):
            s -= .85 * head.field(start + d * s[:, None], .05)
        taper = 1 - .55 * smooth((np.abs(t) - .75) / .37)
        rows.append(start + d * (s + up + .002)[:, None] + K.CROWN * (h * (taper - 1))[:, None])
    v, f = sheet(rows)
    out.append(Piece('Goggle', v, *outward_from(v, f, F(0, .0135))))
    # The strap: over the cap's side and round its back.
    a = np.linspace(1.02, 2 * np.pi - 1.02, 21)
    z = spline([1.02, 1.55, 2.3, np.pi], [-.001, .012, .011, .006], np.minimum(a, 2 * np.pi - a))
    rows = []
    for h in (-.0065, .0065):
        k = np.sqrt(1 - ((z + h) / (K.SHELL[2] + .0025)) ** 2)[:, None]
        rows.append(CAP + (K.on_shell(np.cos(a), np.sin(a), 0 * a, .0025) - CAP) * k + CREST * (z + h)[:, None])
    v, f = sheet(rows)
    out.append(Piece('Goggle', v, *outward_from(v, f, CAP)))
    out += pushed_up()
    # The chin strap, before the ear and under the jaw.
    line, _ = through([F(.012, .020, .086), F(.022, -.030, .080), F(.030, -.078, .058), F(.034, -.112, .026), F(.034, -.120, 0)], 9)
    line = np.concatenate([line, line[-2::-1] * [-1, 1, 1]])
    ahead = unit_rows(K.FACE + .25 * K.CROWN - np.gradient(line, axis=0) * ((np.gradient(line, axis=0) @ (K.FACE + .25 * K.CROWN)) / (np.gradient(line, axis=0) ** 2).sum(1))[:, None])
    rows = []
    for h in (-.0055, .0055):
        p = head.drop(line + ahead * h, 8)
        rows.append(p + head.normal(p, .004) * .0028)
    v, f = sheet(rows)
    out.append(Piece('Chin', v, *outward_from(v, f, F(.02, -.05))))
    return out


def pushed_up(rise=.80):
    """The same goggles when the race is over: on the cap above its peak, the strap still round the back."""
    out = []

    def on(way, off):
        return K.on_shell(way @ BROW, way @ SIDE, way @ CREST, off)
    ahead, over = np.cos(rise) * BROW + np.sin(rise) * CREST, np.cos(rise) * CREST - np.sin(rise) * BROW
    t = np.linspace(-.92, .92, 13)
    taper = 1 - .55 * smooth((np.abs(t) - .62) / .30)
    rows = []
    for h, lift in zip((-.0205, -.0150, .0, .0150, .0205), (-.001, .0095, .0135, .0095, -.001)):
        e = h * taper / .112
        rows.append(on(np.cos(e)[:, None] * (np.cos(t)[:, None] * ahead + np.sin(t)[:, None] * SIDE) + np.sin(e)[:, None] * over, lift + .002))
    v, f = sheet(rows)
    out.append(Piece('GoggleUp', v, *outward_from(v, f, CAP)))
    ends = np.cos(.90) * ahead + np.sin(.90) * SIDE
    first, high = np.arctan2(ends @ SIDE, ends @ BROW), np.arcsin(ends @ CREST)
    a = np.linspace(first, 2 * np.pi - first, 21)
    e = spline([first, 1.65, 2.35, np.pi], [high, high * .55, .13, .06], np.minimum(a, 2 * np.pi - a))
    rows = [on(np.cos(e + s)[:, None] * (np.cos(a)[:, None] * BROW + np.sin(a)[:, None] * SIDE) + np.sin(e + s)[:, None] * CREST, .0028) for s in (-.058, .058)]
    v, f = sheet(rows)
    out.append(Piece('GoggleUp', v, *outward_from(v, f, CAP)))
    return out


def jockey(say=print):
    c = {n: getattr(K, n)() for n in ('silk', 'breeches', 'boot', 'glove', 'face', 'cap')}
    out = [silk(c['face']).both(other_side), collar(c['face']), breeches().both()]
    for p in (boot(), glove()):
        out += [p, p.flipped()]
    out.append(face(c['silk'], c['cap']).both())
    out += cap() + goggle(c['face'], c['cap'])
    total = {}
    for p in out:
        total[p.material] = total.get(p.material, 0) + len(p.f)
    say('  triangles:', total, 'in all', sum(total.values()))
    return out
