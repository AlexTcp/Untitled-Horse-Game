"""The thoroughbred's skin as triangles: an even net laid over the clay of `horse_shape`, finer where it bends or where one looks, with
the eyes, nostrils and lips cut open along clean lines. Numpy only; the left half, its open edge on the midline.
"""
import numpy as np
import horse_shape as S
from horse_shape import H, P, FACE, OUT, POLL, EYE, EYE_R, LOOK, LID, SLANT
from remesh import Net
from sdf import net, smooth, unit

X = np.array([1., 0., 0.])


# ---- how fine the net is, place by place ----------------------------------------------------------------------------------

MOUTH = [(.497, -.1105), (.53, -.1135), (.57, -.1085), (.60, -.1015), (.65, -.095)]       # the line between the lips: (s, u)
NOSTRIL = H(.549, -.055, .047)

# A run of points, how far around it the finest size holds, that size, and how fast it grows beyond.
FINE = [([H(.06, -.10), H(.58, -.08)], .085, .0205, .22),
        ([EYE + X * .02], .038, .0082, .30),
        ([NOSTRIL], .026, .0068, .32),
        ([H(s, u, w) for (s, u), w in zip(MOUTH, (.048, .048, .044, .030, 0))], .012, .0100, .30),
        ([P(1.07, 1.70, .05)], .060, .026, .20),
        ([P(.72, 1.42, .08), P(1.0, 1.75, .05)], .130, .042, .2),
        ([P(.55, 1.22, .18)], .200, .041, .2),
        ([P(.48, .97, .13)], .070, .031, .2),
        ([P(.51, .86, .15), P(.525, .58, .135)], .080, .031, .2),
        ([P(.53, .46, .13)], .055, .0205, .2),
        ([P(.525, .40, .127), P(.522, .23, .126)], .050, .0235, .2),
        ([P(.525, .160, .125), P(.600, .060, .125)], .050, .0180, .2),
        ([P(-.50, 1.22, .20)], .250, .044, .2),
        ([P(-.42, .97, .17)], .080, .033, .2),
        ([P(-.30, 1.08, .17)], .060, .035, .2),
        ([P(-.56, .87, .15), P(-.65, .69, .14)], .090, .033, .2),
        ([P(-.70, .72, .135), P(-.745, .62, .130)], .045, .0225, .2),
        ([P(-.72, .58, .127)], .070, .0225, .2),
        ([P(.81, 1.16, 0), P(.72, .96, 0)], .060, .038, .2),
        ([P(-.735, .48, .125), P(-.738, .23, .125)], .050, .0240, .2),
        ([P(-.735, .163, .125), P(-.662, .060, .125)], .050, .0180, .2),
        ([P(-.74, 1.47), P(-.815, 1.37)], .040, .0220, .25)]
COARSE = .056


def size(p, scale=1.):
    out = np.full(len(p), COARSE)
    for line, r, s, g in FINE:
        line = np.array(line)
        if len(line) == 1:
            d = np.linalg.norm(p - line[0], axis=1)
        else:
            d = np.full(len(p), 9.)
            for a, b in zip(line, line[1:]):
                t = np.clip((p - a) @ (b - a) / ((b - a) @ (b - a)), 0, 1)
                d = np.minimum(d, np.linalg.norm(p - a - t[:, None] * (b - a), axis=1))
        out = np.minimum(out, s + g * np.maximum(0, d - r))
    return out * scale


# ---- lines cut into it ------------------------------------------------------------------------------------------------------

def on_head(p):
    q = p - POLL
    return q @ FACE, q @ OUT


EYE_LONG, EYE_UP, EYE_DOWN = .0285, .0180, .0145


def eye_line(p):
    q = p - EYE
    a, b = q @ SLANT, q @ LID
    arch = 1 - np.abs(a / EYE_LONG) ** 2.5
    return np.where(b > 0, b - EYE_UP * arch, -b - EYE_DOWN * arch)


def fold_line(p):
    """The crease of the upper lid, a finger's breadth over its edge."""
    q = p - EYE
    a, b = q @ SLANT, q @ LID
    return b - .0105 - EYE_UP * (1 - np.abs(a / (EYE_LONG * 1.45)) ** 2.5)


def near_fold(p):
    q = p - EYE
    return near_eye(p) & (q @ LID > .004) & (np.abs(q @ SLANT) < .032)


def near_eye(p):
    q = p - EYE
    return (np.linalg.norm(q, axis=1) < .055) & (q @ LOOK > 0)


NOSE_OUT = unit(X * 1. + FACE * .35 + OUT * .35)
NOSE_LONG = FACE * .95 - OUT * .22
NOSE_LONG = unit(NOSE_LONG - NOSE_OUT * (NOSE_LONG @ NOSE_OUT))
NOSE_UP = np.cross(NOSE_OUT, NOSE_LONG)
NOSE_UP = NOSE_UP if NOSE_UP @ OUT > 0 else -NOSE_UP


def nostril_line(p):
    """A comma: broad toward the lip, its upper end curling back."""
    q = p - NOSTRIL
    a, b = q @ NOSE_LONG, q @ NOSE_UP
    b = b + 11. * a * a + .10 * a
    w = .0112 + .12 * a
    return (np.sqrt((a / .0235) ** 2 + (b / np.maximum(w, .004)) ** 2) - 1) * .010


def near_nostril(p):
    q = p - NOSTRIL
    return (np.linalg.norm(q, axis=1) < .045) & (q @ NOSE_OUT > -.030)


def mouth_line(p):
    s, u = on_head(p)
    m = np.array(MOUTH)
    return u - np.interp(s, m[:, 0], m[:, 1])


def near_mouth(p):
    return on_head(p)[0] > MOUTH[0][0] - .001


CORONET = {'f': (P(.637, .065, .125), P(-.373, .928)), 'h': (P(-.632, .066, .125), P(-.373, .928))}      # a place on it, and its way up


def coronet(leg):
    c, n = CORONET[leg]
    return lambda p: (p - c) @ n


def near_foot(at):
    return lambda p: (np.linalg.norm(p - at, axis=1) < .11)


# ---- the coat ---------------------------------------------------------------------------------------------------------------

def coat(scale=1., cell=.016, say=print):
    clay = S.horse()
    v, o = clay.grid(S.LO, S.HI, cell)
    n = Net(*net(v, o, cell))
    say('  laid a net of', len(n.f))

    def quick(p, flat):
        return clay.drop(p, 1, flat=flat)

    def fine(p, flat):
        return clay.drop(p, 2, flat=flat)

    def dense(p):
        return size(p, scale)
    n.relax(dense, quick, 5)
    say('  evened to', len(n.f))
    lines = [('eye', eye_line, near_eye), ('fold', fold_line, near_fold), ('nostril', nostril_line, near_nostril), ('mouth', mouth_line, near_mouth),
             ('coronet_f', coronet('f'), near_foot(S.J['coffin_f'])), ('coronet_h', coronet('h'), near_foot(S.J['coffin_h']))]
    for name, g, near in lines:
        n.score(g, name, fine, within=near)
    # The eye keeps its two corners, the mouth its own.
    v = np.array(n.v)
    ends = []
    on = sorted({i for k, m in n.line.items() if m == 'eye' for i in k})
    for a in (EYE_LONG, -EYE_LONG):
        c = EYE + SLANT * a + LOOK * .02
        ends.append(min(on, key=lambda i: np.linalg.norm(v[i] - c)))
        n.v[ends[-1]] = clay.drop([c], 6)[0]
    mouth = n.line_run('mouth')
    ends += [mouth[0], mouth[-1]]
    n.remove(lambda p: (coronet('f')(p) < 0) & near_foot(S.J['coffin_f'])(p) | (coronet('h')(p) < 0) & near_foot(S.J['coffin_h'])(p))
    n.relax(dense, fine, 4, still=ends)
    n.slide(lambda p, flat: clay.drop(p, 4, flat=flat), .3, ends)
    say('  with its lines', len(n.f))
    return n, clay


LOWER, LINING = 1, 2            # tags of a point: on the lower lip, inside an eyelid, a nostril or the mouth (both add up)


def open_face(n, clay):
    """Cut the eye, the nostril and the mouth open and turn their edges in. Returns the tag of each new point."""
    tags = {}
    # The eye: the lids' edge rolls in to the ball and on behind it.
    n.remove(lambda p: near_eye(p) & (eye_line(p) < 0))
    rim = n.rim_of('eye')
    at = np.array([n.v[i] for i in rim[:-1]])
    crease = sorted({i for k, m in n.line.items() if m == 'fold' for i in k})
    q = np.array([n.v[i] for i in crease])
    depth = .0030 * smooth((.034 - np.abs((q - EYE) @ SLANT)) / .012)
    for i, p in zip(crease, q - clay.normal(q) * depth[:, None]):
        n.v[i] = p

    def ball(p, r, push):
        q = p - EYE
        flat = q - (q @ LOOK)[:, None] * LOOK
        flat = flat * push
        far = (flat ** 2).sum(1)
        return EYE + flat + LOOK * np.sqrt(np.maximum(r * r - far, 1e-6))[:, None]
    made = n.extrude(rim, [ball(at, EYE_R + .0006, .955), ball(at, EYE_R - .005, 1.06)])
    tags.update({i: LINING for ring in made for i in ring})
    # The nostril: a hollow running up and in.
    n.remove(lambda p: near_nostril(p) & (nostril_line(p) < 0))
    rim = n.rim_of('nostril')
    at = np.array([n.v[i] for i in rim[:-1]])
    mid = at.mean(0)
    into = unit(-NOSE_OUT - FACE * .55)
    rings = [mid + (at - mid) * k + into * d for k, d in ((.90, .006), (.72, .018), (.40, .030))]
    made = n.extrude(rim, rings, cap=True)
    tags.update({i: LINING for ring in made for i in ring})
    # The mouth: the line comes apart into an upper and a lower lip, each rolled in.
    run = n.line_run('mouth')
    if n.v[run[0]][0] == 0:
        run = run[::-1]                    # from the corner to the front
    lower = {}
    faces = {k for i in run for k in n.at[i]}
    for k in sorted(faces):
        t = n.f[k]
        mid = np.mean([n.v[i] for i in t], 0)
        if mouth_line(mid[None])[0] < 0:
            for i in t:
                if i in run[1:] and i not in lower:
                    lower[i] = n.new(n.v[i])
            n.drop_face(k)
            n.add(tuple(lower.get(i, i) for i in t))
    for a, b in zip(run, run[1:]):
        n.line.pop((min(a, b), max(a, b)), None)
    under = [run[0]] + [lower[i] for i in run[1:]]
    tags.update({i: LOWER for i in under[1:]})
    back = []
    out = clay.normal(np.array([n.v[i] for i in run]))
    out[-1, 0] = 0
    for way, lips in ((1, run), (-1, under)):
        at = np.array([n.v[i] for i in lips])
        # Lips are full: the line lies a little in from the skin.
        for i, p in zip(lips[1:], at[1:] - out[1:] * .0025 + OUT * way * .0010):
            n.v[i] = p
        a, b = lips[0], lips[1]
        forward = any((n.f[k][j], n.f[k][(j + 1) % 3]) == (a, b) for k in n.shared(a, b) for j in range(3))
        line = lips if forward else lips[::-1]
        o = out if forward else out[::-1]
        p = np.array([n.v[i] for i in line])
        fade = np.ones(len(p))
        fade[0 if forward else -1] = .55
        rings = [p - o * (.008 * fade)[:, None] + OUT * way * .0025, p - o * (.026 * fade)[:, None] + OUT * way * .004]
        for ring in rings:
            ring[p[:, 0] == 0, 0] = 0
        made = n.extrude(line, rings)
        tags.update({i: LINING + (LOWER if way < 0 else 0) for ring in made for i in ring})
        back.append(made[-1] if forward else made[-1][::-1])
    a, b = back
    way = np.cross(n.v[a[1]] - n.v[a[0]], n.v[b[0]] - n.v[a[0]]) @ out[0]
    for i in range(len(a) - 1):
        q = (a[i], a[i + 1], b[i + 1], b[i])
        q = q if way > 0 else q[::-1]
        n.add((q[0], q[1], q[2]))
        n.add((q[0], q[2], q[3]))
    return tags


def half_coat(say=print):
    """The left half's points and faces, the tag of each point, its normals, and the open ring at each coronet (in order)."""
    n, clay = coat(1.04, say=say)
    rings = {leg: np.array([n.v[i] for i in n.rim_of('coronet_' + leg)[:-1]]) for leg in 'fh'}
    tags = open_face(n, clay)
    v, f, old = n.done()
    tag = np.array([tags.get(i, 0) for i in old])
    crease = {i for k, m in n.line.items() if m in ('fold', 'mouth', 'eye', 'nostril') for i in k}
    own = np.array([i in crease for i in old]) | (tag > 0)
    normal = clay.broad_normal(v, .42 * size(v))
    c = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    mesh = np.zeros_like(v)
    for i in range(3):
        np.add.at(mesh, f[:, i], c)
    mesh[v[:, 0] == 0, 0] = 0
    mesh /= np.maximum(np.linalg.norm(mesh, axis=1, keepdims=True), 1e-12)
    normal[own] = mesh[own]
    normal[v[:, 0] == 0, 0] = 0
    normal /= np.linalg.norm(normal, axis=1, keepdims=True)
    say('  half a coat:', len(f), 'faces')
    return dict(v=v, f=f, n=normal, tag=tag, rings=rings)
