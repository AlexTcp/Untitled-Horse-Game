"""The thoroughbred's skeleton and skin: bones at the joints of `horse_shape`, and how far each point of the mesh follows each of them.
Numpy only.

A pose is told as turns: every bone's turn against its parent, written in the model's own axes, and a shift for the few that slide.
`stand(turns, shifts)` works out where all bones end up, `bend(v, w, ...)` carries points along.
"""
import numpy as np
from horse_shape import H, J, P, EYE
from horse_coat import LINING, LOWER, MOUTH, coronet, on_head
from sdf import smooth, unit

FLIP = np.array([-1., 1., 1.])
SEAT = P(.14, 1.600)
TAIL = [P(-.712, 1.488), P(-.812, 1.398), P(-.856, 1.200), P(-.860, .970), P(-.846, .730), P(-.826, .480)]


def _bones():
    """(name, parent, head, tail) from the ground up; the left side's are mirrored."""
    one = [('Root', None, P(0, 0), P(.20, 0)),
           ('Body', 'Root', J['body'], J['body'] + P(.20, 0)),
           ('Pelvis', 'Body', J['pelvis'], P(-.62, 1.40)),
           ('Spine', 'Body', J['spine'], J['pelvis']),
           ('Chest', 'Body', J['chest'], J['neck1']),
           ('Saddle', 'Body', SEAT, SEAT + np.array([0, 0, .1])),
           ('Neck1', 'Chest', J['neck1'], J['neck2']),
           ('Neck2', 'Neck1', J['neck2'], J['neck3']),
           ('Neck3', 'Neck2', J['neck3'], J['head']),
           ('Head', 'Neck3', J['head'], J['muzzle']),
           ('Jaw', 'Head', J['jaw'], J['chin'])]
    one += [('Tail%d' % (i + 1), 'Tail%d' % i if i else 'Pelvis', TAIL[i], TAIL[i + 1]) for i in range(5)]
    pair = [('Ear', 'Head', 'ear', 'ear_tip'),
            ('Scapula', 'Chest', 'scapula', 'shoulder'), ('Humerus', 'Scapula', 'shoulder', 'elbow'), ('Radius', 'Humerus', 'elbow', 'knee'),
            ('CannonF', 'Radius', 'knee', 'fetlock_f'), ('PasternF', 'CannonF', 'fetlock_f', 'coffin_f'), ('HoofF', 'PasternF', 'coffin_f', 'toe_f'),
            ('Femur', 'Pelvis', 'hip', 'stifle'), ('Tibia', 'Femur', 'stifle', 'hock'), ('CannonH', 'Tibia', 'hock', 'fetlock_h'),
            ('PasternH', 'CannonH', 'fetlock_h', 'coffin_h'), ('HoofH', 'PasternH', 'coffin_h', 'toe_h')]
    whole = {n for n, *_ in one}
    for side, k in (('.L', 1.), ('.R', -1.)):
        s = np.array([k, 1., 1.])
        one += [(n + side, p if p in whole else p + side, J[a] * s, J[b] * s) for n, p, a, b in pair]
    return one


BONES = _bones()
NAMES = [b[0] for b in BONES]
INDEX = {n: i for i, n in enumerate(NAMES)}
PARENT = {b[0]: b[1] for b in BONES}
HEAD = {b[0]: np.array(b[2], float) for b in BONES}


def rx(a):
    """A turn in the side view, in degrees: above 0 lifts the nose and brings a hanging leg forward."""
    a = np.radians(-a)
    c, s = np.cos(a), np.sin(a)
    return np.array([[1, 0, 0], [0, c, -s], [0, s, c]])


def ry(a):
    """A lean about the line of travel, in degrees: above 0 takes a hanging leg out to the left."""
    a = np.radians(-a)
    c, s = np.cos(a), np.sin(a)
    return np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])


def rz(a):
    """A turn on the spot, in degrees: above 0 takes the nose to the left."""
    a = np.radians(a)
    c, s = np.cos(a), np.sin(a)
    return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])


def stand(turns, shifts=None):
    """Where the bones are: {name: (turn against the rest pose, place of its head)}."""
    shifts = shifts or {}
    out = {}
    for n, p, h, _ in BONES:
        r, s = turns.get(n), shifts.get(n)
        if p is None:
            out[n] = (np.eye(3) if r is None else r, h if s is None else h + s)
            continue
        pr, ph = out[p]
        d = h - HEAD[p]
        out[n] = (pr if r is None else pr @ r, ph + pr @ (d if s is None else d + s))
    return out


def bend(v, w, bones):
    """Points `v` carried by weights `w` (points, bones)."""
    out = np.zeros_like(v)
    for i, n in enumerate(NAMES):
        on = np.nonzero(w[:, i])[0]
        if len(on):
            r, h = bones[n]
            out[on] += w[on, i:i + 1] * ((v[on] - HEAD[n]) @ r.T + h)
    return out


def bend_normals(n, w, bones):
    out = np.zeros_like(n)
    for i, name in enumerate(NAMES):
        on = np.nonzero(w[:, i])[0]
        if len(on):
            out[on] += w[on, i:i + 1] * (n[on] @ bones[name][0].T)
    return out / np.maximum(np.linalg.norm(out, axis=1, keepdims=True), 1e-9)


# ---- weights ----------------------------------------------------------------------------------------------------------------

def inside(p, loop):
    """How deep points lie inside a loop drawn on the side view (forward, height), in metres; below 0 outside."""
    q = np.stack([-p[:, 1], p[:, 2]], 1)
    loop = np.array(loop, float)
    d, odd = np.full(len(q), 9.), np.zeros(len(q), bool)
    for a, b in zip(loop, np.roll(loop, -1, 0)):
        t = np.clip((q - a) @ (b - a) / ((b - a) @ (b - a)), 0, 1)
        d = np.minimum(d, np.linalg.norm(q - a - t[:, None] * (b - a), axis=1))
        up = (a[1] > q[:, 1]) != (b[1] > q[:, 1])
        with np.errstate(divide='ignore', invalid='ignore'):
            odd ^= up & (q[:, 0] < (b[0] - a[0]) * (q[:, 1] - a[1]) / (b[1] - a[1]) + a[0])
    return np.where(odd, d, -d)


def past(p, joint, way, width):
    """0 before a joint, 1 past it, softly over `width` either side; `way` points past it (forward, up)."""
    q = p - joint
    way = unit(np.array([0., -way[0], way[1]]))
    return smooth((q @ way + width) / (2 * width))


def chain(p, joints):
    """Weights along a chain: `joints` = [(place, way, width)] between its bones, from the top down. Returns (points, bones)."""
    left = np.ones(len(p))
    out = []
    for place, way, width in joints:
        k = past(p, place, way, width)
        out.append(left * (1 - k))
        left = left * k
    return np.stack(out + [left], 1)


ARM = [(.30, 1.52), (.44, 1.58), (.64, 1.46), (.80, 1.25), (.85, 1.08), (.76, .95), (.66, .84), (.60, .60), (.42, .60), (.40, .84), (.34, .98), (.26, 1.16), (.24, 1.38)]
THIGH = [(-.33, 1.30), (-.29, 1.12), (-.28, .98), (-.34, .84), (-.46, .70), (-.85, .70), (-.90, 1.10), (-.86, 1.34), (-.72, 1.44), (-.50, 1.42)]


def skin(v, f, tag):
    """The coat's weights: what the leg takes of each point, how the leg shares it out along its length, and the trunk, neck and head the
    same; then worked soft over the net where the skin slides, and at most four bones to a point."""
    a = np.abs(v)
    p = np.stack([a[:, 0], v[:, 1], v[:, 2]], 1)
    fwd, z, x = -v[:, 1], v[:, 2], a[:, 0]
    w = np.zeros((len(v), len(NAMES)))

    # The trunk by length, the neck and the head.
    hind = 1 - smooth((fwd + .46) / .34)
    fore = smooth((fwd + .06) / .38)
    trunk = np.stack([hind, (1 - hind) * (1 - fore), (1 - hind) * fore], 1)
    way = (.76, .65)
    neck = chain(p, [(P(.585, 1.400), (.80, .60), .170), (J['neck2'], way, .095), (J['neck3'], way, .085), (P(1.062, 1.815), (.962, -.272), .050)])
    names = ['Neck1', 'Neck2', 'Neck3', 'Head']
    on_neck = 1 - neck[:, 0]
    for i, n in enumerate(names):
        w[:, INDEX[n]] = neck[:, i + 1]
    for i, n in enumerate(['Pelvis', 'Spine', 'Chest']):
        w[:, INDEX[n]] = neck[:, 0] * trunk[:, i]

    # The jaw takes the lower lip, the chin and the bars of the jaw.
    s, u = on_head(v)
    m = np.array(MOUTH)
    line = np.interp(s, [.10, .30, m[0, 0], *m[1:, 0]], [-.245, -.150, m[0, 1], *m[1:, 1]])
    jaw = smooth((line - u + .028) / .062) * smooth((s - .10) / .16)
    lip = s > m[0, 0]
    jaw = np.where(lip & ((tag & LOWER) > 0), 1., jaw)
    jaw = np.where(lip & ((tag & LOWER) == 0) & (u > line - .0045), 0., jaw)
    jaw = np.where(lip & (u < line - .0045), np.maximum(jaw, smooth((s - m[0, 0]) / .03)), jaw)
    jaw = np.where(((tag & LINING) > 0) & (np.linalg.norm(p - EYE, axis=1) < .06), 0., jaw)
    h = w[:, INDEX['Head']].copy()
    w[:, INDEX['Jaw']] = h * jaw
    w[:, INDEX['Head']] = h * (1 - jaw)

    # The root of the tail.
    t = past(p, P(-.735, 1.470), (-.55, -.84), .045) * smooth((.075 - x) / .035) * (fwd < -.66) * (z > 1.38)
    w *= (1 - t)[:, None]
    w[:, INDEX['Tail1']] += t

    # The legs. Close to the midline the skin stays with the trunk, but not on the leg itself.
    low = {'f': .90, 'h': .86}
    taken = np.zeros(len(v))
    share = np.zeros_like(w)
    near = smooth((x - .015) / .100)
    below = 1 - smooth((z - low['f']) / .10)
    arm = smooth((inside(p, ARM) + .055) / .130) * np.maximum(near, below)
    arm = np.where(z < .84, (fwd > 0) * 1., arm)
    arm = arm * (1 - .85 * smooth((on_neck - .35) / .5) * (z > 1.2))
    down = chain(p, [(J['shoulder'], (.10, -1.), .150), (J['elbow'] + P(.0, .005), (-.30, -.95), .100), (J['knee'] + P(-.004, 0), (0, -1.), .042),
                     (J['fetlock_f'], (.30, -.95), .030), (P(.604, .066, .125), (.373, -.928), .020)])
    foot = smooth((.024 - coronet('f')(p)) / .024) * (z < .16) * (fwd > 0)
    down = np.where(foot[:, None] > 0, down * (1 - foot[:, None]) + np.eye(6)[5] * foot[:, None], down)
    for side, one in (('.L', v[:, 0] > 0), ('.R', v[:, 0] < 0)):
        for i, n in enumerate(['Scapula', 'Humerus', 'Radius', 'CannonF', 'PasternF', 'HoofF']):
            share[:, INDEX[n + side]] += arm * down[:, i] * one
    taken += arm

    below = 1 - smooth((z - low['h']) / .12)
    thigh = smooth((inside(p, THIGH) + .060) / .150) * np.maximum(smooth((x - .010) / .090), below)
    thigh = np.where(z < .78, (fwd < 0) * 1., thigh)
    down = chain(p, [(P(-.60, 1.255), (-.10, -.99), .175), (J['stifle'] + P(-.02, .0), (-.16, -.98), .110), (J['hock'] + P(0, .022), (-.36, -.93), .046),
                     (J['fetlock_h'], (.30, -.95), .030), (P(-.662, .067, .125), (.373, -.928), .020)])
    foot = smooth((.024 - coronet('h')(p)) / .024) * (z < .16) * (fwd < 0)
    down = np.where(foot[:, None] > 0, down * (1 - foot[:, None]) + np.eye(6)[5] * foot[:, None], down)
    # The ham's muscles run from the pelvis to the gaskin, past the thigh bone: their skin spans the two.
    rear = .85 * smooth((-.585 - fwd) / .15) * smooth((z - .74) / .10)
    high = smooth((z - .84) / .44)
    span = np.zeros_like(down)
    span[:, 0], span[:, 2] = high, 1 - high
    down = down * (1 - rear)[:, None] + span * rear[:, None]
    for side, one in (('.L', v[:, 0] > 0), ('.R', v[:, 0] < 0)):
        for i, n in enumerate(['Femur', 'Tibia', 'CannonH', 'PasternH', 'HoofH']):
            share[:, INDEX[n + side]] += thigh * down[:, i + 1] * one
    share[:, INDEX['Pelvis']] += thigh * down[:, 0]
    taken = np.clip(taken + thigh, 0, 1)
    w = w * (1 - taken)[:, None] + share

    # The skin over shoulder, breast, flank and groin slides: its weights are worked soft over the net.
    loose = np.maximum(smooth((inside(p, ARM) + .20) / .12) * smooth((z - .74) / .10), smooth((inside(p, THIGH) + .20) / .12) * smooth((z - .80) / .12))
    loose = np.maximum(loose, smooth((on_neck - .02) / .1) * smooth((.98 - on_neck) / .1) * .6) * (s < .02 if False else 1)
    w = spread(w, f, loose * .55, 7)
    return four(w)


def spread(w, f, how, rounds):
    e = np.unique(np.sort(np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]]), 1), axis=0)
    count = np.bincount(e.ravel(), minlength=len(w)).astype(float)
    how = how[:, None]
    for _ in range(rounds):
        total = np.zeros_like(w)
        np.add.at(total, e[:, 0], w[e[:, 1]])
        np.add.at(total, e[:, 1], w[e[:, 0]])
        w = w * (1 - how) + how * total / np.maximum(count, 1)[:, None]
    return w


def four(w):
    """At most four bones to a point, adding up to one."""
    w = np.where(w < .004, 0, w)
    if w.shape[1] > 4:
        cut = np.sort(w, 1)[:, -4][:, None]
        w = np.where(w >= np.maximum(cut, 1e-9), w, 0)
        # A tie can leave five.
        many = np.nonzero((w > 0).sum(1) > 4)[0]
        for i in many:
            keep = np.argsort(-w[i])[:4]
            row = np.zeros_like(w[i])
            row[keep] = w[i, keep]
            w[i] = row
    return w / w.sum(1, keepdims=True)


def one_bone(count, name):
    w = np.zeros((count, len(NAMES)))
    w[:, INDEX[name]] = 1
    return w


def tail_weights(v):
    joints = []
    for i in range(1, 5):
        way = unit(unit(TAIL[i] - TAIL[i - 1]) + unit(TAIL[i + 1] - TAIL[i]))
        joints.append((TAIL[i], (-way[1], way[2]), .060 if i == 1 else .095))
    c = chain(v * [0, 1, 1], joints)
    w = np.zeros((len(v), len(NAMES)))
    for i in range(5):
        w[:, INDEX['Tail%d' % (i + 1)]] = c[:, i]
    return four(w)


def near_weights(v, coat_v, coat_w, count=6):
    """The weights of the coat under a point."""
    out = np.zeros((len(v), coat_w.shape[1]))
    for i, p in enumerate(v):
        d = np.linalg.norm(coat_v - p, axis=1)
        k = np.argpartition(d, count)[:count]
        m = 1 / (d[k] + .006) ** 2
        out[i] = (coat_w[k] * m[:, None]).sum(0) / m.sum()
    return four(out)


def weigh(parts):
    """Weights for every part, in order."""
    coat = parts[0]
    body = skin(coat.v, coat.f, coat.tag)
    out = []
    for part in parts:
        n, side = len(part.v), '.L' if part.v[:, 0].mean() > 0 else '.R'
        if part.skin == 'body':
            out.append(body)
        elif part.skin == 'head':
            out.append(one_bone(n, 'Head'))
        elif part.skin == 'near':
            out.append(near_weights(part.v, coat.v, body))
        elif part.skin == 'tail':
            out.append(tail_weights(part.v))
        elif part.skin == 'ear':
            axis = J['ear_tip'] - J['ear']
            up = (np.abs(part.v) * [1, 0, 0] + part.v * [0, 1, 1] - J['ear']) @ axis / (axis @ axis)
            k = smooth((up + .02) / .16)[:, None]
            out.append(four(one_bone(n, 'Ear' + side) * k + one_bone(n, 'Head') * (1 - k)))
        else:
            out.append(one_bone(n, {'hoof_f': 'HoofF', 'hoof_h': 'HoofH'}[part.skin] + side))
    return out
