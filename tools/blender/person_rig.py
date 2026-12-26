"""The people's skeleton, skin and movements. Numpy only.

The bones have the names of the jockey's. A pose is told from the hips outward: turns of the trunk, arms that swing or reach for a place, feet that
stand where they are put. `clips(body)` lists them all; those that walk stay on the spot and cover `WALK` metres a second.
"""
import numpy as np
from casting import swap
from jockey_shape import elbow_at
from person_shape import OUT, P
from sdf import smooth, unit
from skeleton import Skeleton, rx, ry, rz

FLIP = np.array([-1., 1., 1.])
WALK, STEP = 1.30, 1.10                          # metres a second, and the seconds of one round of both feet
LONG, PALM = P(.23, -.80, .56), P(-.14, -.54, -.83)  # the left hand at rest: where its fingers point and where its palm looks
CAMERA = (.170, .088, 0.)                        # the middle of a camera at the eye, from the head's joint; HeldCamera in the game puts it there


def skeleton(b):
    J = b.J
    one = [('Root', None, P(0, 0), P(0, .10)), ('Hips', 'Root', J['hips'], J['spine']), ('Spine', 'Hips', J['spine'], J['chest']), ('Chest', 'Spine', J['chest'], J['neck']),
           ('Neck', 'Chest', J['neck'], J['head']), ('Head', 'Neck', J['head'], J['crown'])]
    pair = [('UpperArm', 'Chest', 'shoulder', 'elbow'), ('Forearm', 'UpperArm', 'elbow', 'wrist'), ('Hand', 'Forearm', 'wrist', 'knuckle'),
            ('Thigh', 'Hips', 'hip', 'knee'), ('Shin', 'Thigh', 'knee', 'ankle'), ('Foot', 'Shin', 'ankle', 'ball')]
    whole = {n for n, *_ in one}
    for side, s in (('.L', np.ones(3)), ('.R', FLIP)):
        one += [(n + side, p if p in whole else p + side, J[a] * s, J[c] * s) for n, p, a, c in pair]
    return Skeleton(one)


# ---- weights ------------------------------------------------------------------------------------------------------------------------

def past(p, place, way, width):
    return smooth(((p - place) @ unit(way) + width) / (2 * width))


UP = P(0, 1.)


def trunk(b, p):
    k = b.k
    s, c = past(p, b.J['spine'], UP, .060 * k), past(p, b.J['chest'], UP, .085 * k)
    return {'Hips': 1 - s, 'Spine': s * (1 - c), 'Chest': s * c}


def throat(b, p, w):
    k = b.k
    n, h = past(p, b.J['neck'] + P(0, .004), P(.15, 1.), .034 * k), past(p, b.J['head'] + P(0, .012), P(.55, .84), .034 * k)
    h = np.maximum(h, smooth(((p - b.SKULL) @ b.FACE + .010) / .032) * past(p, b.J['neck'] + P(0, .05), UP, .02))
    out = {m: x * (1 - n) for m, x in w.items()}
    out['Neck'], out['Head'] = n * (1 - h), n * h
    return out


def across(b, x, y, z):
    return unit(b.J[y] - b.J[x]) + unit(b.J[z] - b.J[y])


def sleeved(b, p, extra=0.):
    arm = smooth((b.torso.field(p) - b.arm.field(p) - .012) / .062 + .5)
    arm = arm * smooth((p[:, 0] - (b.J['shoulder'][0] - .060)) / .050)
    e, w = past(p, b.J['elbow'], across(b, 'shoulder', 'elbow', 'wrist'), .046), past(p, b.J['wrist'], b.J['wrist'] - b.J['elbow'], .016)
    out = {n: x * (1 - arm) for n, x in throat(b, p, trunk(b, p)).items()}
    out.update({'UpperArm.L': arm * (1 - e), 'Forearm.L': arm * e * (1 - w), 'Hand.L': arm * e * w})
    return out


def legs(b, p, soft=.085, reach=1.):
    """Share of a leg in what hangs from the hips. `reach`: how much of the way it follows."""
    down = smooth((b.J['hip'][2] - p[:, 2] + .045) / soft)
    side = smooth(p[:, 0] / .030 * .5 + .5)
    n = past(p, b.J['knee'], P(0, -1.), .055)
    w = {m: x * (1 - down * reach) for m, x in trunk(b, p).items()}
    t = down * reach
    w.update({'Thigh.L': t * side * (1 - n), 'Shin.L': t * side * n, 'Thigh.R': t * (1 - side) * (1 - n), 'Shin.R': t * (1 - side) * n})
    return w


def foot(b, p):
    a = past(p, b.J['ankle'], P(.5, -1.), .030)
    return {'Shin.L': 1 - a, 'Foot.L': a}


def fist(b, p):
    a = past(p, b.J['wrist'], b.J['wrist'] - b.J['elbow'], .016)
    return {'Forearm.L': 1 - a, 'Hand.L': a}


def coat(b, p):
    """A jacket: over the shirt as the shirt, its tails half with the legs."""
    top, low = sleeved(b, p), legs(b, p, .10, .55)
    arm = top['UpperArm.L'] + top['Forearm.L'] + top['Hand.L']
    t = smooth((b.J['hip'][2] + .02 - p[:, 2]) / .06) * (1 - arm)
    return {n: top.get(n, 0) * (1 - t) + low.get(n, 0) * t for n in set(top) | set(low)}


def on_head(b, p):
    return {'Head': np.ones(len(p))}


WEIGHTS = {'Skin': lambda b, p: throat(b, p, trunk(b, p)), 'Shirt': sleeved, 'Trousers': legs, 'Skirt': lambda b, p: legs(b, p, .30, .72), 'Calves': legs, 'Shoe': foot, 'Hand': fist,
           'Vest': lambda b, p: throat(b, p, trunk(b, p)), 'Jacket': coat, 'Tie': lambda b, p: trunk(b, p)}


def weigh(b, p, material):
    """Weights of points anywhere on the body: worked out on the left and handed to the bones of the side they are on."""
    q = p.copy()
    q[:, 0] = np.abs(q[:, 0])
    left, mid = p[:, 0] > 0, np.abs(p[:, 0]) < 1e-9
    w = WEIGHTS.get(material, on_head)(b, q)
    out = {}
    for n in set(w) | {swap(m) for m in w}:
        a, c = w.get(n, 0), w.get(swap(n), 0)
        out[n] = a if swap(n) == n else np.where(mid, (np.asarray(a) + c) / 2, np.where(left, a, c))
    return {n: np.broadcast_to(x, len(p)).astype(float) for n, x in out.items()}


# ---- poses --------------------------------------------------------------------------------------------------------------------------

def frame(along, side):
    a = unit(along)
    c = unit(side - (side @ a) * a)
    return np.stack([a, c, np.cross(a, c)], 1)



class Figure:
    """Poses for one body."""

    def __init__(self, b):
        self.b, self.s = b, skeleton(b)
        self.H = self.s.head
        k = b.k
        self.floor = b.J['ankle'][2]
        self.k = k

    def reach(self, names, start, target, way):
        a, b, c = (self.H[n] for n in names)
        one, two = np.linalg.norm(b - a), np.linalg.norm(c - b)
        far = np.linalg.norm(target - start)
        if far > .995 * (one + two):
            target = start + (target - start) * (.995 * (one + two) / far)
        mid = elbow_at(start, target, one, two, way)
        n0, n1 = np.cross(b - a, c - b), np.cross(mid - start, target - mid)
        if np.linalg.norm(n1) < 1e-6:
            n1 = n0
        return frame(mid - start, n1) @ frame(b - a, n0).T, frame(target - mid, n1) @ frame(c - b, n0).T, mid

    def pose(self, hips=(0., 0., 0.), tilt=(0., 0., 0.), spine=(0., 0., 0.), chest=(0., 0., 0.), neck=(0., 0., 0.), head=(0., 0., 0.), arms=None, feet=None):
        """`hips`: shift forward, up, left. Every turn: nose up, lean to the left, round to the left, in degrees, against the bone below. `arms`, per side:
        ('swing', forward, out, bend, twist), ('reach', wrist place, elbow's way, hand turn) or ('hold', wrist place, elbow's way, where the fingers point,
        where the palm looks). `feet`, per side: (forward, up, out, toes up, toes out)."""
        def turn(t):
            return rz(t[2]) @ ry(-t[1]) @ rx(t[0])
        H = self.H
        out = {'Root': (np.eye(3), H['Root'])}
        r, h = turn(tilt), H['Hips'] + P(*hips) * self.k
        out['Hips'] = (r, h)
        for n, parent, t in (('Spine', 'Hips', spine), ('Chest', 'Spine', chest), ('Neck', 'Chest', neck), ('Head', 'Neck', head)):
            pr, ph = out[parent]
            out[n] = (pr @ turn(t), ph + pr @ (H[n] - H[parent]))
        cr, ch = out['Chest']
        for side, s in (('.L', np.ones(3)), ('.R', FLIP)):
            sign = s[0]
            kind, *arm = (arms or {}).get(side, ('swing', 4., 3., 12., 0.))
            start = ch + cr @ (H['UpperArm' + side] - H['Chest'])
            if kind == 'swing':
                fore, wide, bend, twist = arm
                hang = cr @ rx(fore) @ ry(sign * wide) @ rz(sign * twist)
                u, f = hang @ ry(-sign * OUT), hang @ rx(bend) @ ry(-sign * OUT)
                e = start + u @ (H['Forearm' + side] - H['UpperArm' + side])
                w = e + f @ (H['Hand' + side] - H['Forearm' + side])
                hand = hang @ rx(bend * 1.12) @ ry(-sign * OUT)
                # The shoulder comes down with a hanging arm.
                low = max(0., -float((u @ unit(H['Forearm' + side] - H['UpperArm' + side]))[2])) ** 2
                drop = cr @ (P(0, -.020, -.014) * s * self.k * low)
                start, e, w = start + drop, e + drop, w + drop
            else:
                place, way, *hand = arm
                u, f, e = self.reach(['UpperArm' + side, 'Forearm' + side, 'Hand' + side], start, place, way * s)
                w = e + f @ (H['Hand' + side] - H['Forearm' + side])
                if kind == 'hold':
                    hand = frame(*hand) @ frame(LONG * s, PALM * s).T
                else:
                    hand = f if hand[0] is None else f @ ry(sign * OUT) @ hand[0] @ ry(-sign * OUT)
            out['UpperArm' + side], out['Forearm' + side], out['Hand' + side] = (u, start), (f, e), (hand, w)
            go, up, wide, toes, outward = (feet or {}).get(side, (0., 0., 0., 0., 6.))
            t = rz(sign * outward) @ rx(toes)
            ankle = H['Foot' + side] + P(go, up, sign * wide) * self.k
            # The foot turns about its ball when the heel comes up, about its heel when the toes do.
            pivot = H['Foot' + side] + (P(.128, -.080) if toes < 0 else P(-.045, -.080)) * self.k * 1.
            ankle = ankle + (pivot - H['Foot' + side]) + t @ (H['Foot' + side] - pivot)
            hip = h + r @ (H['Thigh' + side] - H['Hips'])
            way = rz(sign * (outward + 4)) @ P(1., .15)
            one, two, mid = self.reach(['Thigh' + side, 'Shin' + side, 'Foot' + side], hip, ankle, way)
            out['Thigh' + side], out['Shin' + side], out['Foot' + side] = (one, hip), (two, mid), (t, ankle)
        return out

    # ---- movements -------------------------------------------------------------------------------------------------------------

    def rest(self, t, period=4., side=1.):
        """What every standing person does: the weight on one leg, breath, a slow sway."""
        a = 2 * np.pi * t / period
        breath = np.sin(a * 1.) * .5
        sway = np.sin(a)
        hips = (.004 * sway, -.014 - .002 * breath, side * (.030 + .006 * sway))
        return dict(hips=hips, tilt=(0., -side * 2.4, side * 3.), spine=(1.2 + .5 * breath, side * 2.8, -side * 2.), chest=(-1. + 1.0 * breath, side * 1.6, -side * 2.),
                    neck=(0., -side * 1., 0.), head=(-.8 * breath, 0., 0.), feet={'.L': (0., 0., .015 if side > 0 else .035, 0., 8.), '.R': (.03, 0., .035 if side > 0 else .015, 0., 14.)})

    def glance(self, t, on, off, most):
        return float(most * smooth((t - on) / .5) * (1 - smooth((t - off) / .6)))

    def stand(self, t):
        q = self.rest(t)
        a = 2 * np.pi * t / 4
        look = self.glance(t, .9, 2.5, 26.)
        q['head'] = (q['head'][0], 0., look * .65)
        q['neck'] = (0., -1., look * .35)
        q['arms'] = {'.L': ('swing', 3. + 1.2 * np.sin(a), 5., 16., 8.), '.R': ('swing', -2. - 1. * np.sin(a), 4., 12., 6.)}
        return self.pose(**q)

    def pockets(self, t):
        """Hands on the hips, watching."""
        q = self.rest(t, side=-1.)
        q['head'] = (q['head'][0] - 2., 0., self.glance(t, 1.6, 3.0, -20.))
        hip = {s: self.H['Hips'] + P(*q['hips']) * self.k + P(-.015, .085, .175) * self.k * (np.ones(3) if s == '.L' else FLIP) for s in ('.L', '.R')}
        q['arms'] = {s: ('reach', hip[s], P(-.55, .0, 1.), rx(40.) @ ry(-30. if s == '.L' else 30.)) for s in ('.L', '.R')}
        return self.pose(**q)

    def folded(self, t):
        """Arms folded."""
        q = self.rest(t)
        q['head'] = (q['head'][0], 0., self.glance(t, 1.2, 2.6, 18.))
        q['chest'] = (q['chest'][0] - 2., *q['chest'][1:])
        c = self.H['Chest'] + P(*q['hips']) * self.k
        q['arms'] = {'.L': ('reach', c + P(.200, -.025, -.030) * self.k, P(-.2, -1., .9), rx(6.)), '.R': ('reach', c + P(.225, .015, .020) * self.k, P(-.2, -1., .9), rx(6.))}
        return self.pose(**q)

    def walk(self, t, arms=None, head=(0., 0., 0.)):
        """A round of both feet in STEP seconds."""
        u = t / STEP
        a = 2 * np.pi * u
        feet = {}
        for side, off in (('.L', 0.), ('.R', .5)):
            v = (u + off) % 1.
            down = .62
            stride = WALK * STEP / self.k
            if v < down:
                w = v / down
                go = stride * down * (.46 - w)
                toes = 20. * (1 - smooth(np.array(w / .16))) - 34. * float(smooth(np.array((w - .62) / .38))) ** 1.3
                up = 0.
            else:
                w = (v - down) / (1 - down)
                e = float(smooth(np.array(w)))
                go = stride * down * (-.54 + e)
                up = .075 * np.sin(np.pi * min(1., w * 1.08)) ** 1.2 if w < .926 else 0.
                toes = -34. * (1 - float(smooth(np.array(w / .45)))) + 20. * float(smooth(np.array((w - .45) / .55)))
            feet[side] = (go, up, -.030, toes, 5.)
        bob = np.cos(2 * a - .75)
        sway = np.sin(a - .30)
        twist = 7. * np.cos(a - .25)
        q = dict(hips=(.010, -.028 + .014 * bob * -1, .020 * sway), tilt=(1., 2.0 * sway, -twist), spine=(2.5, -1.5 * sway, twist * .9), chest=(1., -1. * sway, twist * .7), neck=(-1.5, 0., -twist * .3), head=(-1. + .8 * bob, 0., -twist * .3), feet=feet)
        s = np.cos(a - .15)
        q['arms'] = {'.L': ('swing', 2. - 24. * s, 5., 20. - 12. * s, 4.), '.R': ('swing', 2. + 24. * s, 5., 20. + 12. * s, 4.)}
        q['head'] = tuple(x + y for x, y in zip(q['head'], head))
        if arms:
            for side, arm in arms(t, q).items():
                q['arms'][side] = arm
        return self.pose(**q)

    def lead(self, t):
        """Walking beside a horse's head, on its left: the right hand up at the bridle, the left holds the end of the lead."""
        def arms(t, q):
            a = 2 * np.pi * t / STEP
            hold = P(.30, 1.36 + .012 * np.sin(2 * a), -.42 / self.k) * self.k
            low = self.H['Hips'] + P(.20 + .02 * np.sin(a), .10, .16) * self.k
            return {'.R': ('reach', hold, P(-.4, -1., .5), rx(-30.)), '.L': ('reach', low, P(-.8, -.3, .5), rx(20.))}
        return self.walk(t, arms, (0., 0., -6.))

    def hold(self, t):
        """Standing with a horse in hand."""
        q = self.rest(t)
        a = 2 * np.pi * t / 4
        q['head'] = (4. + q['head'][0], 0., -10. + self.glance(t, 1.4, 3.0, 24.))
        q['arms'] = {'.R': ('reach', P(.33, 1.34 + .010 * np.sin(a), -.40 / self.k) * self.k, P(-.4, -1., .5), rx(-30.)),
                     '.L': ('reach', self.H['Hips'] + P(.21, .09, .15) * self.k, P(-.8, -.3, .5), rx(20.))}
        return self.pose(**q)

    def clap(self, t):
        q = self.rest(t % 2, 2.)
        a = 2 * np.pi * t / .5
        gap = .030 + .105 * (.5 - .5 * np.cos(a)) ** .8
        c = self.H['Chest'] + P(.300, .055, 0) * self.k
        q['head'] = (3., 0., 0.)
        q['chest'] = (1. + .6 * np.cos(a), *q['chest'][1:])
        q['arms'] = {s: ('reach', c + P(-.020, 0, gap * z) * self.k, P(-.45, -1., .75) if s == '.L' else P(-.45, -1., .75), rx(30.)) for s, z in (('.L', 1.), ('.R', -1.))}
        return self.pose(**q)

    def cheer(self, t):
        """Both arms up, on the balls of the feet."""
        a = 2 * np.pi * t / .8
        j = max(0., np.sin(a))
        q = dict(hips=(0., -.020 + .050 * j, 0.), tilt=(0., 0., 0.), spine=(2. + 2. * j, 0., 0.), chest=(3., 0., 4. * np.sin(a / 2)), head=(8., 0., 0.),
                 feet={'.L': (0., .030 * j, .03, -16. * j, 10.), '.R': (.02, .030 * j, .03, -16. * j, 12.)})
        c = self.H['Chest'] + P(*q['hips']) * self.k
        q['arms'] = {'.L': ('reach', c + P(.10, .50 + .06 * j, .30) * self.k, P(-.2, -.6, 1.), None), '.R': ('reach', c + P(.14, .56 - .05 * j, -.24) * self.k, P(-.2, -.6, 1.), None)}
        return self.pose(**q)

    def cup(self, t):
        """Holding something fine before the chest with both hands. The place for it is midway between them."""
        q = self.rest(t)
        a = 2 * np.pi * t / 4
        q['chest'] = (2. + q['chest'][0], *q['chest'][1:])
        q['head'] = (1. + q['head'][0], 0., self.glance(t, 1.8, 3.1, 14.))
        c = self.H['Chest'] + P(*q['hips']) * self.k + P(.285, -.075 + .006 * np.sin(a), 0) * self.k
        q['arms'] = {s: ('reach', c + P(0, 0, .115 * z) * self.k, P(-.35, -1., .75), rx(52.) @ ry(18. * z)) for s, z in (('.L', 1.), ('.R', -1.))}
        return self.pose(**q)

    def wave(self, t):
        """One arm up to somebody on the other side of the track."""
        q = self.rest(t % 4)
        a = 2 * np.pi * t / 4
        side = np.sin(3 * a)
        c = self.H['Chest'] + P(*q['hips']) * self.k
        q['chest'] = (3., -3., 0.)
        q['head'] = (5., 0., 0.)
        q['arms'] = {'.R': ('reach', c + P(.13, .50 - .03 * side ** 2, -.27 + .10 * side) * self.k, P(-.2, -.5, 1.), None), '.L': ('swing', 4., 6., 18., 6.)}
        return self.pose(**q)

    def shelter(self, t):
        """Under an umbrella: its handle stands in the right hand, a forearm's length before the shoulder."""
        q = self.rest(t)
        a = 2 * np.pi * t / 4
        c = self.H['Chest'] + P(*q['hips']) * self.k
        q['head'] = (q['head'][0], 0., self.glance(t, 1.2, 2.7, 16.))
        q['arms'] = {'.R': ('reach', c + P(.215, .010 + .004 * np.sin(a), -.135) * self.k, P(-.5, -1., .35), rx(4.)), '.L': ('swing', 3., 4., 16., 6.)}
        return self.pose(**q)

    def photo(self, t):
        """A camera at the eye: one hand at its side, the other under the lens."""
        q = self.rest(t)
        a = 2 * np.pi * t / 4
        q['spine'] = (-4., 1., 0.)
        q['chest'] = (-4. + .4 * np.sin(a), 1., 0.)
        q['neck'], q['head'] = (2., 0., 0.), (4., 3., 0.)
        q['feet'] = {'.L': (.13, 0., .05, 0., 8.), '.R': (-.10, 0., .05, 0., 22.)}
        q['hips'] = (.01, -.030, .0)
        turned, joint = self.pose(**q)['Head']

        def of(*p):
            return turned @ P(*p)
        camera = joint + of(*CAMERA)
        q['arms'] = {'.L': ('hold', camera + of(.034, -.088, .052), P(.05, -1., .30), of(.88, .16, -.45), of(-.15, 1., .12)),
                     '.R': ('hold', camera + of(-.040, -.078, -.096), P(.05, -1., .50), of(.66, .74, .10), of(-.05, 0., 1.))}
        return self.pose(**q)

    def talk(self, t):
        """Telling somebody something, one hand helping."""
        q = self.rest(t)
        a = 2 * np.pi * t / 4
        beat = .5 + .5 * np.sin(3 * a)
        q['head'] = (1.5 * np.sin(2 * a), 0., 5. * np.sin(a))
        c = self.H['Chest'] + P(*q['hips']) * self.k
        q['arms'] = {'.R': ('reach', c + P(.27 + .05 * beat, -.10 + .10 * beat, -.20 - .05 * np.sin(a)) * self.k, P(-.5, -1., .4), rx(18. - 22. * beat) @ ry(35.)), '.L': ('swing', 2., 5., 18., 6.)}
        return self.pose(**q)

    def point(self, t):
        q = self.rest(t)
        a = 2 * np.pi * t / 4
        q['head'] = (2., 0., 10.)
        c = self.H['Chest'] + P(*q['hips']) * self.k
        q['arms'] = {'.L': ('reach', c + P(.50, .13 + .015 * np.sin(2 * a), .30) * self.k, P(-.1, -1., .5), rx(8.)), '.R': ('swing', -2., 5., 14., 6.)}
        return self.pose(**q)

    def brush(self, t):
        """Grooming: long strokes with the right hand on a flank before them."""
        a = 2 * np.pi * t / 1.4
        go, lift = np.sin(a), max(0., np.cos(a))
        q = self.rest(0.)
        q['tilt'] = (-3., 0., -4. + 3. * go)
        q['spine'] = (-5., 0., 5. * go)
        q['chest'] = (-4., 0., 6. * go)
        q['head'] = (-6., 0., -6.)
        q['hips'] = (.02, -.02, .015 * go)
        q['feet'] = {'.L': (.10, 0., .05, 0., 8.), '.R': (-.12, 0., .06, 0., 18.)}
        c = self.H['Chest']
        q['arms'] = {'.R': ('reach', c + P(.42 - .05 * lift, .08 - .16 * go * .6, -.10 + .20 * go) * self.k, P(-.2, -1., .7), rx(60.)), '.L': ('reach', c + P(.40, .02, .24) * self.k, P(-.2, -1., .7), rx(60.))}
        return self.pose(**q)

    def rub(self, t):
        """Both hands flat on a horse's back or shoulder, the weight behind them, in slow circles."""
        a = 2 * np.pi * t / 2
        push = .5 + .5 * np.sin(a)
        q = self.rest(0.)
        q.update(hips=(-.03 + .03 * push, -.03, .01 * np.sin(a)), tilt=(-6. - 2. * push, 0., 0.), spine=(-6. - 2. * push, 0., 3. * np.sin(a)), chest=(-4., 0., 3. * np.sin(a)), head=(-14., 0., 4.),
                 feet={'.L': (.14, 0., .05, 0., 6.), '.R': (-.20, 0., .05, -8. * push, 14.)})
        q['arms'] = {s: ('reach', P(.43 + .03 * push, 1.36 + .045 * np.cos(a + h), .13 * z + .045 * np.sin(a + h)) * self.k, P(-.3, -.8, .7), rx(48.)) for s, z, h in (('.L', 1., 0.), ('.R', -1., np.pi))}
        return self.pose(**q)

    def kneel(self, t):
        """Down on the right knee, winding or feeling at something low before them: a horse's leg."""
        a = 2 * np.pi * t / 4
        go = 3 * a
        q = dict(hips=(-.06, -.455 + .004 * np.sin(a), 0.), tilt=(-10., 0., 2. * np.sin(a)), spine=(-15., 0., 2. * np.sin(a)), chest=(-12. + .8 * np.sin(2 * a), 0., 3. * np.sin(go)), neck=(-4., 0., 0.), head=(-12., 0., 3. * np.sin(a)),
                 feet={'.L': (.25, 0., .05, 0., 10.), '.R': (-.26, .0, .02, -56., 4.)})
        up = .40 + .055 * np.sin(a)
        q['arms'] = {'.R': ('reach', P(.47 + .045 * np.cos(go), up, -.075 + .060 * np.sin(go)) * self.k, P(-.3, -.7, .8), rx(20.)), '.L': ('reach', P(.47 - .030 * np.cos(go), up - .03, .075 + .030 * np.sin(go)) * self.k, P(-.3, -.7, .8), rx(20.))}
        return self.pose(**q)

    def shoe(self, t):
        """A farrier with a hoof between the knees, bent double over it, rasping."""
        a = 2 * np.pi * t / 4
        go = np.sin(5 * a) * float(smooth(np.array((np.sin(a) + .55) / .4)))
        q = dict(hips=(-.20, -.150, 0.), tilt=(-44., 0., 0.), spine=(-16., 0., 0.), chest=(-12. + 1.2 * go, 0., 1.5 * go), neck=(2., 0., 0.), head=(-4., 0., 0.),
                 feet={'.L': (.05, 0., .075, 0., -8.), '.R': (-.05, 0., .075, 0., -8.)})
        q['arms'] = {'.L': ('reach', P(.27, .60, .085) * self.k, P(.1, -.3, 1.), rx(-20.)), '.R': ('reach', P(.23 + .085 * go, .665, -.075) * self.k, P(-.2, .1, 1.), rx(-10.))}
        return self.pose(**q)

    def carry(self, t):
        """Walking with something heavy in the right hand."""
        def arms(t, q):
            a = 2 * np.pi * t / STEP
            s = np.cos(a - .15)
            q['spine'] = (q['spine'][0], q['spine'][1] + 4.5, q['spine'][2] * .6)
            return {'.R': ('swing', 1. + 5. * s, 9., 3., 0.), '.L': ('swing', 2. - 17. * s, 17., 16. - 6. * s, 0.)}
        return self.walk(t, arms)

    def hose(self, t):
        """Water from the right hand, up and down something large before them."""
        a = 2 * np.pi * t / 4
        q = self.rest(t)
        q['head'] = (-3. + 3. * np.sin(a), 0., -4.)
        q['feet'] = {'.L': (.12, 0., .05, 0., 8.), '.R': (-.10, 0., .06, 0., 22.)}
        c = self.H['Chest'] + P(*q['hips']) * self.k
        q['arms'] = {'.R': ('reach', c + P(.40, -.10 + .07 * np.sin(a), -.14 + .05 * np.sin(2 * a)) * self.k, P(-.3, -1., .5), rx(10. + 12. * np.sin(a))), '.L': ('swing', 2., 6., 24., 8.)}
        return self.pose(**q)

    def phone(self, t):
        """A telephone at the ear, the other hand making the point to nobody."""
        q = self.rest(t)
        a = 2 * np.pi * t / 4
        beat = .5 + .5 * np.sin(3 * a)
        q['head'] = (-2. + 2. * np.sin(2 * a), -5., 6. * np.sin(a))
        h = self.H['Head'] + P(*q['hips']) * self.k
        c = self.H['Chest'] + P(*q['hips']) * self.k
        q['arms'] = {'.R': ('reach', h + P(.030, .012, -.125) * self.k, P(.05, -1., .45), rx(30.) @ ry(20.)), '.L': ('reach', c + P(.26 + .05 * beat, -.14 + .08 * beat, .20) * self.k, P(-.5, -1., .4), rx(10. - 18. * beat) @ ry(-30.))}
        return self.pose(**q)

    def lean(self, t):
        """Forearms on a rail 1.06 m high, 0.42 m before the feet."""
        a = 2 * np.pi * t / 4
        look = self.glance(t, 1.0, 2.7, -28.)
        q = dict(hips=(-.10, -.05, .02), tilt=(-14., -1., 3.), spine=(-12., 0., 0.), chest=(-8. + .5 * np.sin(a), 0., 0.), neck=(12., 0., look * .3), head=(18., 0., look * .7),
                 feet={'.L': (.0, 0., .02, 0., 6.), '.R': (-.22, .0, .03, -14., 10.)})
        rail = P(.46, 1.115, 0)
        q['arms'] = {'.L': ('reach', rail + P(.04, 0, -.02), P(-.6, -.5, 1.), None), '.R': ('reach', rail + P(.02, .03, .03), P(-.6, -.5, 1.), None)}
        return self.pose(**q)

    def mount(self, t):
        """In a deep saddle on a pony: the origin lies on the seat, the legs hang down its sides."""
        a = 2 * np.pi * t / 4
        breath = np.sin(a)
        k = self.k
        q = dict(hips=(0., .10 / k - self.H['Hips'][2] / k + .002 * breath, 0.), tilt=(3., 0., 0.), spine=(1., 0., 0.), chest=(1. + .8 * breath, 0., 0.), head=(0., 0., self.glance(t, 1., 2.6, 24.)))
        q['feet'] = {s: ((.13 - self.H['Foot.L'][1] * -1) / k, (-.72 - self.H['Foot.L'][2]) / k, (.36 - self.H['Foot.L'][0]) / k, 10., 12.) for s in ('.L', '.R')}
        q['arms'] = {'.L': ('reach', P(.34, .34, .05), P(-.8, -.6, .6), rx(20.)), '.R': ('swing', 6., 6., 40., -6.)}
        return self.pose(**q)

    def sit(self, t):
        """On a bench 0.46 m high whose edge is at the origin."""
        a = 2 * np.pi * t / 4
        k = self.k
        q = dict(hips=(-.10, (.575 - .955 * k) / k, 0.), tilt=(6., 0., 0.), spine=(-4., 0., 0.), chest=(-4. + .8 * np.sin(a), 0., 0.), head=(4., 0., self.glance(t, .8, 2.4, 20.)),
                 feet={'.L': (.36, 0., .02, 0., 6.), '.R': (.30, 0., .04, 0., 10.)})
        q['arms'] = {s: ('reach', P(.22, .60 * k + .03, .12 * z), P(-.5, -.2, .8), rx(15.)) for s, z in (('.L', 1.), ('.R', -1.))}
        return self.pose(**q)

    def clips(self):
        """(name, seconds, pose at a time); all of them loop."""
        return [('stand', 4., self.stand), ('hips', 4., self.pockets), ('folded', 4., self.folded), ('walk', STEP, self.walk), ('lead', STEP, self.lead), ('hold', 4., self.hold), ('clap', 2., self.clap),
                ('cheer', 1.6, self.cheer), ('photo', 4., self.photo), ('talk', 4., self.talk), ('point', 4., self.point), ('brush', 1.4, self.brush), ('lean', 4., self.lean), ('mount', 4., self.mount), ('sit', 4., self.sit),
                ('cup', 4., self.cup), ('wave', 4., self.wave), ('shelter', 4., self.shelter), ('rub', 2., self.rub), ('kneel', 4., self.kneel), ('shoe', 4., self.shoe), ('carry', STEP, self.carry), ('hose', 4., self.hose),
                ('phone', 4., self.phone)]
