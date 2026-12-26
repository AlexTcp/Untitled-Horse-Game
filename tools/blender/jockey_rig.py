"""The jockey's skeleton, skin and rides. Numpy only.

Everything is told in the space of the horse's `Saddle` bone, on which his origin sits. His feet stay on the irons and his hands where the reins
end on the horse's moving neck (`reins.py`), both by inverse kinematics; between them his trunk keeps quiet while the horse goes up and down
under it.
"""
import functools
import numpy as np
import horse_gaits
import horse_rig
import jockey_shape as K
import reins
from casting import swap
from jockey_shape import J, P
from sdf import smooth, unit
from skeleton import Skeleton, rx, ry, rz

FLIP = np.array([-1., 1., 1.])


def _bones():
    one = [('Root', None, P(0, 0), P(.10, 0)), ('Hips', 'Root', J['hips'], J['spine']), ('Spine', 'Hips', J['spine'], J['chest']), ('Chest', 'Spine', J['chest'], J['neck']),
           ('Neck', 'Chest', J['neck'], J['head']), ('Head', 'Neck', J['head'], J['crown'])]
    pair = [('UpperArm', 'Chest', 'shoulder', 'elbow'), ('Forearm', 'UpperArm', 'elbow', 'wrist'), ('Hand', 'Forearm', 'wrist', 'knuckle'),
            ('Thigh', 'Hips', 'hip', 'knee'), ('Shin', 'Thigh', 'knee', 'ankle'), ('Foot', 'Shin', 'ankle', 'ball')]
    whole = {n for n, *_ in one}
    for side, s in (('.L', np.ones(3)), ('.R', FLIP)):
        one += [(n + side, p if p in whole else p + side, J[a] * s, J[b] * s) for n, p, a, b in pair]
    return one


SKELETON = Skeleton(_bones())
NAMES, HEAD = SKELETON.names, SKELETON.head


# ---- weights: per piece, by bone name --------------------------------------------------------------------------------------------

def past(p, place, way, width):
    return smooth(((p - place) @ unit(way) + width) / (2 * width))


UPWARD = P(.94, .30)
NECK = P(.90, .43)


def trunk(p):
    a, b = past(p, J['spine'], UPWARD, .055), past(p, J['chest'], UPWARD, .080)
    return {'Hips': 1 - a, 'Spine': a * (1 - b), 'Chest': a * b}


def throat(p, w):
    """Lets the skin at the collar go over from chest to neck to head."""
    k, h = past(p, P(.383, .381), NECK, .036), past(p, J['head'] + P(.004, .008), P(.72, .70), .034)
    h = np.maximum(h, smooth(((p - K.SKULL) @ K.FACE + .012) / .032))              # the jaw goes with the head
    out = {n: x * (1 - k) for n, x in w.items()}
    out['Neck'], out['Head'] = k * (1 - h), k * h
    return out


def bisect(a, b, c):
    """The way across the joint `b` between a and c."""
    return unit(J[b] - J[a]) + unit(J[c] - J[b])


def silk(p):
    arm = smooth((K.TORSO.field(p) - K.ARM.field(p) - .016) / .062 + .5)
    a, b = past(p, J['elbow'], bisect('shoulder', 'elbow', 'wrist'), .046), past(p, J['wrist'], J['wrist'] - J['elbow'], .016)
    w = {n: x * (1 - arm) for n, x in throat(p, trunk(p)).items()}
    w.update({'UpperArm.L': arm * (1 - a), 'Forearm.L': arm * a * (1 - b), 'Hand.L': arm * a * b})
    return w


def breeches(p):
    leg = smooth((np.minimum(K.PELVIS.field(p), K.SEAT.field(p)) - K.LEG.field(p)) / .092 + .5)
    a = past(p, J['knee'], bisect('hip', 'knee', 'ankle'), .050)
    w = {n: x * (1 - leg) for n, x in trunk(p).items()}
    w.update({'Thigh.L': leg * (1 - a), 'Shin.L': leg * a})
    return w


def boot(p):
    a = past(p, J['ankle'], bisect('knee', 'ankle', 'ball'), .032)
    return {'Shin.L': 1 - a, 'Foot.L': a}


def glove(p):
    a = past(p, J['wrist'], J['wrist'] - J['elbow'], .016)
    return {'Forearm.L': 1 - a, 'Hand.L': a}


def skin(p):
    return throat(p, trunk(p))


def head(p):
    return {'Head': np.ones(len(p))}


WEIGHTS = {'Silk': silk, 'Breeches': breeches, 'Boot': boot, 'Glove': glove, 'Skin': skin, 'Cap': head, 'Goggle': head, 'GoggleUp': head, 'Chin': head}


def weigh(p, material):
    """Weights of points anywhere on him: worked out on his left and handed to the bones of the side they are on."""
    q = p * [1, 1, 1]
    q[:, 0] = np.abs(q[:, 0])
    left, mid = p[:, 0] > 0, np.abs(p[:, 0]) < 1e-9
    out = {}
    for n, x in WEIGHTS[material](q).items():
        if swap(n) == n:
            out[n] = out.get(n, 0) + x
        else:
            out[n] = np.where(mid, x / 2, np.where(left, x, 0))
            out[swap(n)] = np.where(mid, x / 2, np.where(left, 0, x))
    return out


# ---- poses --------------------------------------------------------------------------------------------------------------------

def frame(along, across):
    a = unit(along)
    b = unit(across - (across @ a) * a)
    return np.stack([a, b, np.cross(a, b)], 1)


def reach(names, start, target, way):
    """Two bones from `start` to `target`, bent toward `way`: their turns against the rest pose, and the joint between them."""
    a, b, c = (HEAD[n] for n in names)
    one, two = np.linalg.norm(b - a), np.linalg.norm(c - b)
    far = np.linalg.norm(target - start)
    if far > .995 * (one + two):
        target = start + (target - start) * (.995 * (one + two) / far)
    mid = K.elbow_at(start, target, one, two, way)
    n0, n1 = np.cross(b - a, c - b), np.cross(mid - start, target - mid)
    return frame(mid - start, n1) @ frame(b - a, n0).T, frame(target - mid, n1) @ frame(c - b, n0).T, mid, far / (one + two)


ELBOW, KNEE = P(-.45, -.75, .55), P(1., .25, -.04)
ACROSS = {'.L': np.ones(3), '.R': FLIP}
reached = [0.]                                   # how straight the arms of the last pose are (1: all they have)


def ride(hips, lean, back=(0., 0.), look=0., nod=.5, neck=0., hands=None, tilt=None, heel=0., elbow=ELBOW, knee=KNEE, turn=0., roll=0., free=None):
    """A pose. `hips`: where the hip bone lies (forward, up), against the crouch; `lean`: its pitch, and `back` what spine and chest add, in degrees
    above the crouch; `look`: the face's pitch (0 level); `neck`: what the neck adds to its share of chest and face; `hands`: where each hand holds
    the rein; `tilt`: the hands' pitch above the crouch's; `heel`: how far the foot rocks about the iron, below 0 heel down. `free`, per side: a hand off
    the rein, as the place of its wrist (from the shoulder, or in the saddle's space) and the way of its elbow."""
    out = {'Root': (np.eye(3), HEAD['Root'])}
    r = ry(roll) @ rx(lean)
    h = HEAD['Hips'] + P(*hips)
    out['Hips'] = (r, h)
    for n, parent, a in (('Spine', 'Hips', back[0]), ('Chest', 'Spine', back[1])):
        pr, ph = out[parent]
        out[n] = (pr @ rx(a), ph + pr @ (HEAD[n] - HEAD[parent]))
    cr, ch = out['Chest']
    whole = lean + sum(back)
    out['Neck'] = (rz(turn * .4) @ rx(whole * (1 - nod) + look * nod + neck), ch + cr @ (HEAD['Neck'] - HEAD['Chest']))
    nr, nh = out['Neck']
    out['Head'] = (rz(turn) @ rx(look), nh + nr @ (HEAD['Head'] - HEAD['Neck']))
    for side in ('.L', '.R'):
        s = ACROSS[side]
        t = rx(tilt[side])
        wrist = hands[side] + t @ (HEAD['Hand' + side] - reins.GRIP[side])
        start = ch + cr @ (HEAD['UpperArm' + side] - HEAD['Chest'])
        way = elbow
        if free and side in free:
            kind, place, way = free[side]
            wrist = start + place * s if kind == 'shoulder' else place
        one, two, mid, far = reach(['UpperArm' + side, 'Forearm' + side, 'Hand' + side], start, wrist, way * s)
        if free and side in free:
            t = two
        reached[0] = max(reached[0], far)
        out['UpperArm' + side], out['Forearm' + side] = (one, start), (two, mid)
        out['Hand' + side] = (t, mid + two @ (HEAD['Hand' + side] - HEAD['Forearm' + side]))
        t = rx(-heel)
        ball = J['ball'] * s
        ankle = ball + t @ (HEAD['Foot' + side] - ball) + [.006 * s[0], 0, 0]      # a little out on the tread, clear of the flap
        start = h + r @ (HEAD['Thigh' + side] - HEAD['Hips'])
        one, two, mid, _ = reach(['Thigh' + side, 'Shin' + side, 'Foot' + side], start, ankle, knee * s)
        out['Thigh' + side], out['Shin' + side], out['Foot' + side] = (one, start), (two, mid), (t, ankle)
    return out


class Under:
    """What the horse does under him in one of its clips."""

    def __init__(self, pose, long):
        self.pose, self.long = pose, long
        n = 40
        self.mean = np.mean([self.saddle(i * long / n)[1] for i in range(n)], 0)
        self.pitch = np.mean([self.saddle(i * long / n)[0] for i in range(n)])

    @functools.lru_cache(None)
    def at(self, t):
        return horse_rig.stand(*self.pose(t % self.long))

    def saddle(self, t):
        """Its pitch in degrees and its place."""
        r, h = self.at(t)['Saddle']
        return float(np.degrees(np.arctan2(-r[2, 1], r[1, 1]))), h

    def quiet(self, t, still, level):
        """The shift (forward, up) and pitch that keep a trunk `still` (0-1) against the bounce and `level` (0-1) against the pitch."""
        a, h = self.saddle(t)
        r, r0 = rx(a), rx(self.pitch)
        p = HEAD['Hips']
        want = self.mean + r0 @ p
        have = h + r @ p
        d = r.T @ (want - have) * still
        return np.array([-d[1], d[2]]), -(a - self.pitch) * level

    def hands(self, t, both=True):
        """Where the reins end, and how they point, for both hands; `both`: made even between left and right, so that it fits either lead."""
        pose = self.at(t)
        g = {s: reins.held(pose, s) for s in ('.L', '.R')}
        b = {s: reins.bit(pose, s) for s in ('.L', '.R')}
        if both:
            g['.L'] = (g['.L'] + g['.R'] * FLIP) / 2
            b['.L'] = (b['.L'] + b['.R'] * FLIP) / 2
            g['.R'], b['.R'] = g['.L'] * FLIP, b['.L'] * FLIP
        return g, b


def pitch(d):
    return float(np.degrees(np.arctan2(d[2], -d[1])))


@functools.lru_cache(None)
def level():
    """The rein's pitch on the mean of the gallop: the hands of the crouch lie along it."""
    u = under('gallop_left')
    a = []
    for i in range(10):
        g, b = u.hands(i / 10)
        a.append(pitch(b['.L'] - g['.L']))
    return float(np.mean(a))


@functools.lru_cache(None)
def under(name):
    for n, long, _, pose in horse_gaits.clips():
        if n.replace('-loop', '') == name:
            return Under(pose, long)


def wave(t, top, sharp=1.):
    """A swell once a round, 0 to 1, highest at `top`; `sharp` above 1 makes it shorter."""
    return (.5 + .5 * np.cos(2 * np.pi * (t - top))) ** sharp


def grips(u, t, push=0., follow=.6):
    """Hands on the reins: `push` metres further along them toward the bit; they turn with the rein by `follow`."""
    g, b = u.hands(t)
    hands, tilt = {}, {}
    for s in ('.L', '.R'):
        way = unit(b[s] - g[s])
        hands[s] = g[s] + way * push
        tilt[s] = (pitch(way) - level()) * follow
    return hands, tilt


def ride_loop(t):
    """The race: seat off the saddle, back flat and quiet, knees and hips taking the bounce."""
    u = under('gallop_left')
    d, a = u.quiet(t, .62, .70)
    hands, tilt = grips(u, t)
    over = wave(t, .50)                          # the horse's weight on its forelegs: he goes a little forward and down over it
    return ride(d + [.012 * over - .024, -.008 * over - .033], a - 5.2 - 1.5 * over, (-.5, -.5 + .5 * over), look=-u.saddle(t)[0] * .8 - 1.5, neck=-9.,
                hands=hands, tilt=tilt, heel=2.5 * wave(t, .42) - 11.)


def drive_loop(t):
    """The finish: lower, the arms and shoulders pushing out along the neck with each stride as the head goes out."""
    u = under('gallop_left')
    d, a = u.quiet(t, .55, .60)
    push = wave(t, .47, 1.25)
    hands, tilt = grips(u, t, push=-.030 + .200 * push)
    return ride(d + [-.030 + .046 * push, -.040 - .014 * push], a - 7.5 - 3.5 * push, (-1.5 - 1. * push, -2. - 1.5 * push), look=-u.saddle(t)[0] * .8 + 1. - 3. * push, nod=.6, neck=-5.,
                hands=hands, tilt=tilt, heel=4. * push - 11.)


def sit_loop(t):
    """In the gate: down in the saddle, upright, a hand's breadth of rein, watching the doors."""
    u = under('alert')
    turn = 2 * np.pi * t / 4
    breath = np.sin(2 * turn)
    glance = smooth(np.array((t - 1.1) / .35)) * (1 - smooth(np.array((t - 2.0) / .4)))
    hands, tilt = grips(u, t)
    return ride([.040 + .003 * np.sin(turn), -.0935 + .0015 * breath], 37. + .5 * np.sin(turn), (6 + .8 * breath, 5 + .9 * breath), look=-2. - 2. * glance, nod=.2, turn=9. * float(glance),
                hands=hands, tilt=tilt, heel=-7.)


def salute_loop(t):
    """Home again: down in the saddle, one hand on the reins, the other up to the people."""
    u = under('alert')
    turn = 2 * np.pi * t / 4
    hands, tilt = grips(u, t)
    side = np.sin(3 * turn)
    up = P(.05 + .02 * np.cos(turn), .470 - .035 * side ** 2, .115 + .105 * side)
    return ride([.036 + .004 * np.sin(turn), -.0935], 41. + 1. * np.sin(turn), (8. + .8 * np.sin(2 * turn), 7. + .8 * np.sin(2 * turn)), look=7. + 2. * np.sin(turn), nod=.35, turn=-6.,
                hands=hands, tilt=tilt, heel=-7., free={'.R': ('shoulder', up, P(-.35, -.30, 1.))})


@functools.lru_cache(None)
def neck_place(ahead=.735, down=.095):
    """Where he pats it: a place on the right side of the neck, on the standing horse, its normal and the bones that carry it."""
    import horse_data
    d = horse_data.horse()
    on = d['part'] == 0
    v, n, w = d['v'][on], d['n'][on], d['w'][on]
    want = horse_rig.SEAT + np.array([-.10, -ahead, .10 - down])
    side = n[:, 0] < -.45
    i = np.nonzero(side)[0][((v[side] - want) ** 2).sum(1).argmin()]
    return v[i], n[i], w[i]


def pat_loop(t):
    """Bent over the neck, patting it."""
    u = under('alert')
    pose = u.at(t)
    p, n, w = neck_place()
    m = reins.carried(pose, w)
    r, _ = pose['Saddle']
    beat = 2 * np.pi * t / 1.2
    lift = .5 - .5 * np.cos(2 * beat)
    out = r.T @ (m[:, :3] @ n)
    palm = reins.to_saddle(pose, m[:, :3] @ p + m[:, 3]) + unit(out) * (.030 + .060 * lift) + P(-.045 + .030 * np.sin(beat), .035, 0)
    hands, tilt = grips(u, t)

    def at(lean):
        reached[0] = 0
        return ride([.052, -.088], lean, (2., 1.), look=-16., nod=.5, turn=-7., roll=-3., hands=hands, tilt=tilt, heel=-7., free={'.R': ('saddle', palm, P(-.35, .10, 1.))})
    # He bends as far as his arm asks for, and not less than looks like an embrace.
    lo, hi = -6., 22.
    for _ in range(20):
        lean = (lo + hi) / 2
        at(lean)
        lo, hi = (lo, lean) if reached[0] > .93 else (lean, hi)
    return at(lo)


def easy_loop(t):
    """After the wire: up in the irons on long legs, arms straight, letting the horse ease."""
    u = under('canter')
    d, _ = u.quiet(t, .50, .60)
    hands, tilt = grips(u, t)
    rise = wave(t, .92)

    def at(lean):
        reached[0] = 0
        return ride(d + [.030 + .008 * rise, .100 + .012 * rise], lean, (2., 1.), look=1. - u.saddle(t)[0] * .7, nod=.25, hands=hands, tilt=tilt, heel=-9. - 3. * rise)
    # His trunk swings with the reins at the length of his arms.
    lo, hi = -10., 45.
    for _ in range(24):
        lean = (lo + hi) / 2
        at(lean)
        lo, hi = (lo, lean) if reached[0] > .955 else (lean, hi)
    return at(lo)


def post_loop(t):
    """At a jog: up out of the saddle over one pair of feet, down into it with the other."""
    u = under('trot')
    rise = wave(t, .74)
    d, a = u.quiet(t, .10 + .40 * rise, .50)
    hands, tilt = grips(u, t)

    def at(lean):
        reached[0] = 0
        return ride(d + [.034 + .062 * rise, -.0935 + .150 * rise], lean, (3., 2.), look=-1., nod=.3, hands=hands, tilt=tilt, heel=-8. - 2. * rise)
    lo, hi = -10., 33. - 5. * float(rise)
    for _ in range(24):
        lean = (lo + hi) / 2
        at(lean)
        lo, hi = (lo, lean) if reached[0] > .95 else (lean, hi)
    return at(lo)


def clips():
    """(name, seconds, loops, pose at a time)."""
    return [('ride-loop', 1., True, ride_loop), ('drive-loop', 1., True, drive_loop), ('sit-loop', 4., True, sit_loop), ('easy-loop', 1., True, easy_loop), ('salute-loop', 4., True, salute_loop),
            ('pat-loop', 1.2, True, pat_loop), ('post-loop', 1., True, post_loop)]
