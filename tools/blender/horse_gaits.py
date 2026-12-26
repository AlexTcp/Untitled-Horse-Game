"""How the thoroughbred moves: every clip as a table of bone turns, 30 frames a second. Numpy only.

A foot on the ground runs back under the body at one speed: the leg above it is solved from the hoof up (hoof, pastern, then the rest of the
leg as a strut), so that it cannot slide. In the air a leg goes through poses set by hand (`FORE`, `HIND`), joined smoothly to
the ground at both ends. Trunk, neck, head, ears and tail follow curves shaped by hand.

Angles are degrees in the side view, above 0 lifting the nose or bringing a leg forward, counted from the standing pose.
"""
import numpy as np
from horse_rig import BONES, HEAD, NAMES, PARENT, rx, ry, rz, stand
from horse_shape import J, P
from sdf import smooth, spline

FPS = 30
STRIDE = 7.1                    # metres a stride of the gallop
CANTER, TROT, WALK = 3.4, 2.75, 1.7
BREAK = 4.0                     # out of the gate the horse has come BREAK t^2 metres after t seconds


def flat(p):
    return np.array([-p[1], p[2]])


def turn(v, a):
    a = np.radians(a)
    c, s = np.cos(a), np.sin(a)
    return np.array([v[0] * c - v[1] * s, v[0] * s + v[1] * c])


def slope(v):
    return np.degrees(np.arctan2(v[1], v[0]))


def wrap(a):
    return (a + 180.) % 360. - 180.


FORE_AT = [flat(J[k]) for k in ('scapula', 'shoulder', 'elbow', 'knee', 'fetlock_f', 'coffin_f', 'toe_f')]
HIND_AT = [flat(J[k]) for k in ('hip', 'stifle', 'hock', 'fetlock_h', 'coffin_h', 'toe_h')]
SCAP, HUM, RAD, CANF, PASF, HOOF_F = [b - a for a, b in zip(FORE_AT, FORE_AT[1:])]
FEM, TIB, CANH, PASH, HOOF_H = [b - a for a, b in zip(HIND_AT, HIND_AT[1:])]
SIDE_F = [J[k][0] for k in ('scapula', 'shoulder', 'elbow', 'knee', 'fetlock_f', 'coffin_f', 'toe_f')]
SIDE_H = [J[k][0] for k in ('hip', 'stifle', 'hock', 'fetlock_h', 'coffin_h', 'toe_h')]
FORE_BONES = ['Scapula', 'Humerus', 'Radius', 'CannonF', 'PasternF', 'HoofF']
HIND_BONES = ['Femur', 'Tibia', 'CannonH', 'PasternH', 'HoofH']


# ---- a leg standing on its hoof ---------------------------------------------------------------------------------------------

def fore_down(top, blade, toe, hoof, pastern):
    """The turns of the six bones of a foreleg standing with its toe at `toe`: `top` is where the blade hangs, `blade` its turn, `pastern`
    the pastern's angle to the ground. Also returns how far the leg is stretched (1: straight)."""
    p = 51.97 - pastern
    fetlock = toe - turn(HOOF_F, hoof) - turn(PASF, p)
    shoulder = top + turn(SCAP, blade)
    d = fetlock - shoulder
    strut = RAD + CANF
    a, b = np.linalg.norm(HUM), np.linalg.norm(strut)
    long = np.linalg.norm(d)
    full = np.sqrt(a * a + b * b + 2 * a * b * np.cos(np.radians(14)))          # the elbow never quite straightens
    r = min(long, full)
    k = np.degrees(np.arccos(np.clip((a * a + r * r - b * b) / (2 * a * r), -1, 1)))
    h = slope(d) - k
    elbow = shoulder + a * np.array([np.cos(np.radians(h)), np.sin(np.radians(h))])
    hum = wrap(h - slope(HUM))
    rad = wrap(slope(fetlock - elbow) - slope(strut)) if long <= full else wrap(slope(shoulder + d / long * r - elbow) - slope(strut))
    return np.array([blade, hum, rad, rad, p, hoof]), long / full


def bent(d):
    """The hock opens and closes with the stifle."""
    return d if d > 0 else .72 * d


def hind_chain(d):
    return FEM + turn(TIB + turn(CANH, bent(d)), -d)


def hind_down(hip, toe, hoof, pastern):
    p = 51.97 - pastern
    fetlock = toe - turn(HOOF_H, hoof) - turn(PASH, p)
    d = fetlock - hip
    long = np.linalg.norm(d)
    lo, hi = -34., 110.
    full = np.linalg.norm(hind_chain(lo))
    for _ in range(40):
        m = (lo + hi) / 2
        if np.linalg.norm(hind_chain(m)) > long:
            lo = m
        else:
            hi = m
    m = (lo + hi) / 2
    fem = wrap(slope(d) - slope(hind_chain(m)))
    return np.array([fem, fem - m, fem - m + bent(m), p, hoof]), long / full


# ---- the legs of a stride ---------------------------------------------------------------------------------------------------

class Leg:
    """One leg's stride: it lands at `on` and leaves at `off` (parts of the stride), its toe `front` metres ahead of the body's middle when
    it lands. `load`: the pastern's angle at its lowest; `air`: poses of the swing, `(part of it, values)`."""

    def __init__(self, name, on, off, front, load, air, lift=(.60, 36.), out=.075, ride=(.0040, .0080), speed=STRIDE, blade=(9., -15.), slide=(.030, -.040), meet=50., leave=88.):
        self.name, self.on, self.off, self.front, self.load, self.air = name, on, off, front, load, air
        self.lift, self.out, self.ride, self.speed, self.blade, self.slide = lift, out, ride, speed, blade, slide
        self.meet, self.leave = meet, leave
        self.fore = name[1] == 'F'
        self.side = 1. if name[0] == 'L' else -1.
        self.first, self.last = np.floor(on * FPS + 1e-6) / FPS, np.ceil(off * FPS - 1e-6) / FPS

    def foot(self, t):
        """The toe (forward, up), the hoof's turn and the pastern's angle at time `t`, about the time on the ground."""
        u = (t - self.on) / (self.off - self.on)
        f = self.front - self.speed * (t - self.on)
        before, after = max(0., self.on - t) * FPS, max(0., t - self.off) * FPS
        # Between two frames the engine goes straight from angle to angle, which takes the hoof a little too low, most of all in the first
        # frame after landing: the frames themselves stand as much too high.
        z = self.ride[0] + self.ride[1] * max(0., 1 - (t - self.first) * FPS) + .010 * before ** 2 + .020 * after ** 2
        f += .020 * after ** 2 - .008 * before ** 2
        hoof = 0.
        if u > self.lift[0]:
            k = (u - self.lift[0]) / (1 - self.lift[0])
            hoof -= self.lift[1] * min(k, 1.6) ** 1.5
        way = spline(np.array([-.2, 0., .16, .48, .80, 1., 1.25]), np.array([self.meet + 1, self.meet, self.meet - (self.meet - self.load) * .62, self.load, 47., self.leave, self.leave + 24]),
                     np.array([np.clip(u, -.2, 1.25)]))[0]
        return np.array([f, z]), hoof, way

    def blade_at(self, t):
        """The shoulder blade's turn and slide along the ribs while the foot is down."""
        u = np.clip((t - self.on) / (self.off - self.on), -.2, 1.2)
        k = smooth(np.array((u + .15) / 1.3))
        return self.blade[0] + (self.blade[1] - self.blade[0]) * k, self.slide[0] + (self.slide[1] - self.slide[0]) * k


class Post(Leg):
    """A leg that stays where it is: its toe at `toe`, the heel lifted by `hoof` degrees and the pastern at `pastern` when it rests."""

    def __init__(self, name, toe=None, hoof=0., pastern=51.97, out=.125, blade=0.):
        rest = J['toe_f'] if name[1] == 'F' else J['toe_h']
        super().__init__(name, 0., 1., -rest[1] if toe is None else toe, 0, None, out=out)
        self.hoof, self.pastern, self.blade = hoof, pastern, blade
        self.first, self.last = 0., 1.

    def foot(self, t):
        return np.array([self.front, 0.]), self.hoof, self.pastern

    def blade_at(self, t):
        return self.blade, 0.


class Held(Post):
    """A leg that somebody has picked up: the pose of its joints, as in the tables of the legs in the air."""

    def __init__(self, name, pose, out=.125):
        super().__init__(name, out=out)
        self.held = np.array(pose, float)


def hermite(s, at, values, slope0, slope1):
    """Smooth curves through `values` (one row a key) at `at`, with given slopes at both ends."""
    at = np.asarray(at, float)
    m = np.zeros_like(values)
    d = (values[1:] - values[:-1]) / (at[1:] - at[:-1])[:, None]
    for i in range(1, len(at) - 1):
        a, b = at[i] - at[i - 1], at[i + 1] - at[i]
        m[i] = (d[i - 1] * b + d[i] * a) / (a + b)
    m[0], m[-1] = slope0, slope1
    i = int(np.clip(np.searchsorted(at, s, 'right') - 1, 0, len(at) - 2))
    h = at[i + 1] - at[i]
    u = (s - at[i]) / h
    return ((1 + 2 * u) * (1 - u) ** 2 * values[i] + u * (1 - u) ** 2 * h * m[i] + u * u * (3 - 2 * u) * values[i + 1] - u * u * (1 - u) * h * m[i + 1])


# Poses in the air. Foreleg: blade, slide of the blade, upper arm, forearm, bend of the knee, of the fetlock, of the hoof; hind leg: thigh, bend
# of the stifle, of the hock, of the fetlock, of the hoof.
FORE = [(.10, (-14, -.028, -30, -40, 22, 42, 18)),
        (.26, (-8, -.016, -20, -24, 86, 62, 24)),
        (.42, (0, 0, -4, 6, 112, 58, 20)),
        (.58, (7, .012, 12, 34, 86, 42, 12)),
        (.74, (11, .022, 24, 50, 36, 18, 4)),
        (.88, (12, .026, 26, 47, 6, -4, -2))]
HIND = [(.09, (-28, -5, -8, 44, 30)),
        (.21, (-8, 41, 6, 60, 30)),
        (.36, (13, 50, 40, 52, 18)),
        (.55, (35, 46, 61, 34, 10)),
        (.72, (46, 30, 44, 14, 2)),
        (.88, (44, 5, 13, 0, -2))]


FORE_CANTER = [(.10, (-11, -.022, -24, -30, 18, 34, 16)),
               (.28, (-5, -.012, -12, -14, 62, 52, 22)),
               (.46, (2, 0, 2, 12, 84, 46, 16)),
               (.64, (7, .010, 14, 34, 54, 26, 8)),
               (.80, (9, .018, 20, 38, 16, 8, 2)),
               (.91, (9, .020, 21, 32, 3, -3, -1))]
HIND_CANTER = [(.10, (-20, 0, -2, 34, 24)),
               (.25, (-6, 29, 12, 48, 24)),
               (.44, (14, 40, 44, 38, 14)),
               (.63, (29, 30, 42, 20, 6)),
               (.80, (33, 13, 22, 6, 0)),
               (.91, (30, 2, 8, 0, -1))]
FORE_TROT = [(.10, (-10, -.018, -20, -26, 24, 38, 18)),
             (.28, (-4, -.008, -8, -8, 72, 56, 22)),
             (.46, (3, .002, 6, 18, 88, 44, 14)),
             (.64, (8, .012, 17, 38, 52, 24, 6)),
             (.80, (9, .018, 20, 37, 14, 6, 0)),
             (.91, (9, .018, 20, 30, 3, -3, -1))]
HIND_TROT = [(.10, (-16, 2, 0, 30, 22)),
             (.27, (-2, 32, 20, 44, 20)),
             (.46, (16, 38, 44, 32, 10)),
             (.64, (27, 26, 36, 16, 4)),
             (.80, (29, 10, 18, 4, 0)),
             (.91, (27, 2, 7, 0, -1))]
FORE_WALK = [(.12, (-7, -.012, -13, -17, 14, 26, 16)),
             (.34, (-2, -.004, -3, 1, 55, 40, 16)),
             (.58, (4, .006, 9, 20, 43, 22, 6)),
             (.80, (6, .012, 13, 21, 7, 2, 0)),
             (.92, (6, .013, 13, 18, 1, -2, 0))]
HIND_WALK = [(.12, (-10, 3, 2, 22, 18)),
             (.34, (3, 24, 25, 30, 12)),
             (.58, (16, 22, 28, 16, 4)),
             (.80, (20, 7, 12, 3, 0)),
             (.92, (18, 0, 4, 0, 0))]


def fore_state(turns, slide, tilt):
    b, h, r, c, p, f = turns
    return np.array([b - tilt, slide, h, r, r - c, c - p, p - f])


def fore_turns(s, tilt):
    b, _, h, r, k, p, f = s
    return np.array([b + tilt, h, r, r - k, r - k - p, r - k - p - f])


def hind_state(turns):
    f, t, c, p, h = turns
    return np.array([f, f - t, c - t, c - p, p - h])


def hind_turns(s):
    f, a, b, p, h = s
    return np.array([f, f - a, f - a + b, f - a + b - p, f - a + b - p - h])


class Stride:
    """Legs under a trunk. `trunk(t)` gives turns and shifts of the trunk's bones at time `t` of the stride."""

    def __init__(self, legs, trunk):
        self.legs, self.trunk = legs, trunk
        self.stretch = {}

    def top(self, leg, t, slide=0.):
        """Where the leg hangs, and the tilt of what it hangs on."""
        turns, shifts = self.trunk(t)
        at = stand(turns, shifts)
        name = ('Scapula' if leg.fore else 'Femur') + ('.L' if leg.side > 0 else '.R')
        r, h = at[PARENT[name]]
        p = h + r @ (HEAD[name] - HEAD[PARENT[name]] + P(slide, 0))
        ahead = r @ P(1, 0)
        return p, np.degrees(np.arctan2(ahead[2], -ahead[1])), r

    def down(self, leg, t):
        """The leg's turns (against the ground) at a time near its stance."""
        if isinstance(leg, Held):
            return leg.held
        toe, hoof, way = leg.foot(t)
        if leg.fore:
            blade, slide = leg.blade_at(t)
            p, tilt, _ = self.top(leg, t, slide)
            turns, s = fore_down(self.lean(leg, p, toe), blade + tilt, toe, hoof, way)
            self.stretch.setdefault(leg.name, {})[round(t, 4)] = s
            return fore_state(turns, slide, tilt)
        p, tilt, _ = self.top(leg, t)
        turns, s = hind_down(self.lean(leg, p, toe), toe, hoof, way)
        self.stretch.setdefault(leg.name, {})[round(t, 4)] = s
        return hind_state(turns)

    def lean(self, leg, p, toe):
        """The hanging point as seen square to the leaning leg: a little higher than it is."""
        far = SIDE_F[-1] - SIDE_F[0] if leg.fore else SIDE_H[-1] - SIDE_H[0]
        a = np.arctan2(leg.side * (leg.out * leg.side - p[0]) - far, p[2] - toe[1])
        return np.array([-p[1], toe[1] + (p[2] - toe[1]) / np.cos(a)])

    def down_at(self, leg, t, toe, hoof, way, blade=0., slide=0.):
        """The leg's state with its toe at a given place."""
        if leg.fore:
            p, tilt, _ = self.top(leg, t, slide)
            turns, s = fore_down(self.lean(leg, p, toe), blade + tilt, toe, hoof, way)
            state = fore_state(turns, slide, tilt)
        else:
            p, tilt, _ = self.top(leg, t)
            turns, s = hind_down(self.lean(leg, p, toe), toe, hoof, way)
            state = hind_state(turns)
        self.stretch.setdefault(leg.name, {})[round(t, 4)] = s
        return state

    def lowest(self, leg, t, state):
        """The hoof's lowest point, on the leg's own plane."""
        if leg.fore:
            p, tilt, _ = self.top(leg, t, state[1])
            world, segs, sole = fore_turns(state, tilt), [SCAP, HUM, RAD, CANF, PASF], (HOOF_F, HOOF_F - [.125, 0])
        else:
            p, tilt, _ = self.top(leg, t)
            world, segs, sole = hind_turns(state), [FEM, TIB, CANH, PASH], (HOOF_H, HOOF_H - [.122, 0])
        z = p[2] + sum(turn(v, a)[1] for v, a in zip(segs, world))
        return z + min(turn(v, world[-1])[1] for v in sole)

    def clear(self, leg, t, state, want):
        """Fold the leg a little more where its hoof would brush the ground: at least `want` metres above it."""
        if self.lowest(leg, t, state) >= want:
            return state
        fold = np.array([0, 0, 0, .25, 1., 0, 0]) if leg.fore else np.array([.35, 1., 1., 0, 0])
        lo, hi = 0., 60.
        for _ in range(24):
            m = (lo + hi) / 2
            if self.lowest(leg, t, state + fold * m) < want:
                lo = m
            else:
                hi = m
        return state + fold * hi

    def state(self, leg, t):
        if isinstance(leg, Post):
            return self.down(leg, t), leg.out
        t = leg.first + (t - leg.first) % 1.
        if t <= leg.last + 1e-9:
            return self.down(leg, t), leg.out
        e = 1e-3
        span = 1 - (leg.last - leg.first)
        a, b = self.down(leg, leg.last), self.down(leg, leg.first)
        sa = (a - self.down(leg, leg.last - e)) / e * span
        sb = (self.down(leg, leg.first + e) - b) / e * span
        s = (t - leg.last) / span
        keys = np.array([a] + [v for _, v in leg.air] + [b], float)
        now = hermite(s, [0] + [k for k, _ in leg.air] + [1], keys, sa, sb)
        rim = leg.foot(leg.last)[0][1] * (1 - s) ** 8 + leg.foot(leg.first)[0][1] * s ** 8
        return self.clear(leg, t, now, rim + .030 * np.sin(np.pi * s) ** .7), leg.out + .035 * np.sin(np.pi * s) ** 2

    def pose(self, t):
        """All turns and shifts at time `t`."""
        turns, shifts = self.trunk(t)
        turns, shifts = dict(turns), dict(shifts)
        for leg in self.legs:
            s, out = self.state(leg, t)
            side = '.L' if leg.side > 0 else '.R'
            if leg.fore:
                p, tilt, r = self.top(leg, t, s[1])
                world = fore_turns(s, tilt)
                shifts['Scapula' + side] = P(s[1], 0)
                bones, x = FORE_BONES, SIDE_F
            else:
                p, tilt, r = self.top(leg, t)
                world = hind_turns(s)
                bones, x = HIND_BONES, SIDE_H
            # The whole leg leans in under the body; the hoof stays level.
            segs = [SCAP, HUM, RAD, CANF, PASF, HOOF_F] if leg.fore else [FEM, TIB, CANH, PASH, HOOF_H]
            drop = -sum(turn(v, a)[1] for v, a in zip(segs, world))
            a = np.degrees(np.arctan2(out - leg.side * p[0] - (x[-1] - x[0]), max(drop, .3)))
            a = a * smooth(np.array((drop - .35) / .5))
            lean = ry(a * leg.side)
            above = r
            for i, (b, w) in enumerate(zip(bones, world)):
                here = (rx(w) if i == len(bones) - 1 else lean @ rx(w))
                turns[b + side] = above.T @ here
                above = here
        return turns, shifts


# ---- trunk, neck, tail ------------------------------------------------------------------------------------------------------

def wave(t, mean, *parts):
    """mean + sums of (height, time of the crest, how often a stride)."""
    out = mean
    for h, at, *n in parts:
        out = out + h * np.cos(2 * np.pi * (n[0] if n else 1) * (t - at))
    return out


def body(move=(0., 0., 0.), pitch=0., pelvis=0., spine=0., chest=0., neck=(0., 0., 0.), head=0., jaw=0., ears=((0., 0.), (0., 0.)), tail=(0.,) * 5, swing=(0.,) * 5,
         yaw=(0., 0., 0.), roll=(0., 0.), look=0., breath=0.):
    """The trunk's pose: `move` (forward, up, left), turns in degrees, `ears` (back, out) left and right, `tail` lift and `swing` a joint, `yaw`
    of the pelvis, chest and body, `roll` of pelvis and body, `look` the neck's turn to the left."""
    turns = {'Body': rz(yaw[2]) @ rx(pitch) @ ry(roll[1]), 'Pelvis': rz(yaw[0]) @ rx(pelvis) @ ry(roll[0]), 'Spine': rx(spine), 'Chest': rz(yaw[1]) @ rx(chest),
             'Neck1': rz(look * .30) @ rx(neck[0]), 'Neck2': rz(look * .28) @ rx(neck[1]), 'Neck3': rz(look * .22) @ rx(neck[2]), 'Head': rz(look * .20) @ rx(head), 'Jaw': rx(-jaw)}
    for side, (back, out), k in (('.L', ears[0], 1.), ('.R', ears[1], -1.)):
        turns['Ear' + side] = rz(k * out) @ rx(back)
    for i in range(5):
        turns['Tail%d' % (i + 1)] = ry(swing[i]) @ rx(-tail[i])
    shifts = {'Body': P(move[0], move[1], move[2]), 'Spine': np.array([0, 0, breath])}
    return turns, shifts


def gallop_trunk(t):
    pelvis = wave(t, 3.5, (11.5, .01), (2.0, .04, 2))
    chest = wave(t, -1.0, (2.2, .52))
    low = wave(t, -5.8, (2.8, .90), (.7, .95, 2))
    ripple = [wave(t, 0, (a, .62 + .15 * i)) for i, a in enumerate((4., 7., 10., 13., 15.))]
    return body(move=(wave(t, 0, (.012, .15)), wave(t, -.082, (.026, .87)), 0),
                pitch=wave(t, .2, (2.1, .05)), pelvis=pelvis, spine=wave(t, 1.0, (3.2, .98)), chest=chest,
                neck=(low * 1.1, low * .9, low * .7), head=wave(t, 16., (3.0, .46), (1., .5, 2)),
                ears=((52 + wave(t, 0, (4, .2)), 16), (52 + wave(t, 0, (4, .25)), 16)),
                tail=(34 + ripple[0], 20 + ripple[1], 8 + ripple[2], -3 + ripple[3], -10 + ripple[4]),
                swing=[wave(t, 0, (2.5, .3 + .15 * i)) for i in range(5)],
                yaw=(wave(t, 0, (2.5, .12)), wave(t, 0, (1.5, .58)), 0), roll=(wave(t, 0, (2., .2)), 0))


def gallop():
    """On the left lead."""
    return Stride([Leg('RH', .00, .21, .275, 24, HIND), Leg('LH', .11, .32, .262, 23, HIND),
                   Leg('RF', .31, .51, 1.320, 17, FORE), Leg('LF', .45, .65, 1.322, 15, FORE)], gallop_trunk)


def mirror(turns, shifts):
    """The other lead."""
    m = np.diag([-1., 1., 1.])

    def other(n):
        return n[:-1] + ('R' if n.endswith('.L') else 'L') if n[-2:] in ('.L', '.R') else n
    return {other(n): m @ r @ m for n, r in turns.items()}, {other(n): m @ s for n, s in shifts.items()}


# ---- the quieter gaits ------------------------------------------------------------------------------------------------------

def canter_trunk(t):
    ripple = [wave(t, 0, (a, .62 + .14 * i)) for i, a in enumerate((4., 6., 8., 9., 10.))]
    nod = wave(t, -.5, (4.2, .93), (.8, .9, 2))
    return body(move=(0, wave(t, -.050, (.030, .92)), 0), pitch=wave(t, .6, (3.6, .10)), pelvis=wave(t, 3.0, (8.5, .02), (1.2, .02, 2)), spine=wave(t, .5, (2.4, .0)),
                chest=wave(t, -.6, (1.6, .52)), neck=(nod * 1.0, nod * .8, nod * .6), head=wave(t, 2.5, (4.0, .48)),
                ears=((14 + wave(t, 0, (5, .2)), 8), (20 + wave(t, 0, (5, .3)), 10)), tail=(24 + ripple[0], 10 + ripple[1], 0 + ripple[2], -8 + ripple[3], -10 + ripple[4]),
                swing=[wave(t, 0, (2.5, .3 + .15 * i)) for i in range(5)], yaw=(wave(t, 0, (2.5, .10)), wave(t, 0, (1.2, .6)), 0), roll=(wave(t, 0, (2., .15)), 0))


def canter():
    """On the left lead: right hind; left hind and right fore together; left fore."""
    more = dict(speed=CANTER, out=.095, lift=(.66, 36.), ride=(.0022, .0022))
    return Stride([Leg('RH', .00, .34, -.015, 36, HIND_CANTER, **more), Leg('LH', .24, .58, .045, 34, HIND_CANTER, **more),
                   Leg('RF', .26, .60, 1.150, 31, FORE_CANTER, blade=(8., -11.), slide=(.02, -.025), **more), Leg('LF', .45, .79, 1.195, 28, FORE_CANTER, blade=(8., -11.), slide=(.02, -.025), **more)],
                  canter_trunk)


def trot_trunk(t):
    """Thrown up by each pair of feet in turn."""
    nod = wave(t, 1.6, (1.0, .42, 2))
    sway = [wave(t, 0, (a, .10 + .09 * i)) for i, a in enumerate((1.5, 2.4, 3., 3.4, 3.8))]
    bob = [wave(t, 0, (a, .50 + .06 * i, 2)) for i, a in enumerate((1.2, 2., 2.8, 3.4, 4.))]
    return body(move=(0, wave(t, -.052, (.026, .45, 2)), wave(t, 0, (.006, .30))), pitch=wave(t, .3, (.5, .38, 2)), pelvis=wave(t, 2.2, (1.5, .02, 2)), spine=wave(t, .3, (.6, .0, 2)),
                chest=wave(t, -.4, (.6, .26, 2)), neck=(nod * 1.2, nod, nod * .6), head=-4.5 + wave(t, 0, (1.4, .22, 2)), ears=((3 + wave(t, 0, (3, .1)), 3), (8 + wave(t, 0, (5, .6)), 7)),
                tail=(15 + bob[0], 7 + bob[1], -1 + bob[2], -5 + bob[3], -7 + bob[4]), swing=sway, yaw=(wave(t, 0, (2.2, .0)), wave(t, 0, (1.4, .52)), 0), roll=(wave(t, 0, (1.6, .26)), 0))


def trot():
    """Two beats: the feet go in pairs across the body, left hind with right fore, and between them all four are off the ground."""
    more = dict(speed=TROT, out=.102, lift=(.68, 34.), ride=(.0018, .0018), leave=84.)
    fore = dict(blade=(8., -11.), slide=(.018, -.022), **more)
    return Stride([Leg('LH', .00, .40, -.020, 37, HIND_TROT, **more), Leg('RF', .00, .40, 1.190, 33, FORE_TROT, **fore),
                   Leg('RH', .50, .90, -.020, 37, HIND_TROT, **more), Leg('LF', .50, .90, 1.190, 33, FORE_TROT, **fore)], trot_trunk)


def walk_trunk(t):
    nod = wave(t, -7.5, (3.4, .02, 2))
    sway = [wave(t, 0, (a, .05 + .10 * i)) for i, a in enumerate((2.5, 4., 5., 5., 5.))]
    return body(move=(0, wave(t, -.020, (.005, .19, 2)), wave(t, 0, (.012, .31))), pitch=wave(t, .2, (.55, .06, 2)), pelvis=wave(t, 1., (1.2, .0, 2)), spine=0, chest=wave(t, -.3, (.5, .30, 2)),
                neck=(nod * 1.05, nod * .85, nod * .6), head=5.5 + wave(t, 0, (2.2, .30, 2)), ears=((6 + wave(t, 0, (4, .1)), 4), (12 + wave(t, 0, (4, .6)), 14)),
                tail=(3, 1, 0, 0, 0), swing=sway, yaw=(wave(t, 0, (3.0, .0)), wave(t, 0, (2.0, .27)), 0), roll=(wave(t, 0, (2.2, .28)), wave(t, 0, (.6, .5))))


def walk():
    """Four even beats: left hind, left fore, right hind, right fore."""
    more = dict(speed=WALK, out=.112, lift=(.70, 32.), ride=(.0010, .0010), meet=52., leave=80.)
    fore = dict(blade=(7., -9.), slide=(.016, -.018), **more)
    return Stride([Leg('LH', .00, .62, -.035, 43, HIND_WALK, **more), Leg('LF', .25, .87, 1.175, 41, FORE_WALK, **fore),
                   Leg('RH', .50, 1.12, -.035, 43, HIND_WALK, **more), Leg('RF', .75, 1.37, 1.175, 41, FORE_WALK, **fore)], walk_trunk)


# ---- standing about ---------------------------------------------------------------------------------------------------------

def keyed(t, keys, period=None):
    """Smooth curve through `keys` = {time: value or row}; with a `period` it closes on itself."""
    at = sorted(keys)
    v = np.array([np.atleast_1d(np.asarray(keys[k], float)) for k in at])
    at = np.array(at, float)
    if period:
        at = np.concatenate([at[-2:] - period, at, at[:2] + period])
        v = np.concatenate([v[-2:], v, v[:2]])
        t = t % period
    zero = np.zeros(v.shape[1])
    out = hermite(t, at, v, zero, zero)
    return out if len(out) > 1 else float(out[0])


def flick(t, at, long=.45):
    """A quick there and back, 0 to 1, starting at `at`."""
    u = (t - at) / long
    return float(np.sin(np.pi * u) ** 2 * (1.25 - .5 * u)) if 0 < u < 1 else 0.


STAND, ALERT, STALL = 7., 4., 8.


def swish(t, at, wide, long=1.5):
    """A lazy cut of the tail to one side and back, running down its length."""
    out = []
    for i in range(5):
        u = (t - at - .10 * i) / long
        out.append(wide * (.5 + .22 * i) * np.sin(2 * np.pi * u) * np.sin(np.pi * u) if 0 < u < 1 else 0.)
    return out


def stand_trunk(t):
    breath = np.sin(2 * np.pi * t / 3.5)
    shift = keyed(t, {0: 0, 1.6: .012, 3.4: .014, 4.6: -.010, 6.0: -.012}, STAND)
    neck = keyed(t, {0: -1, 1.8: -2.6, 3.4: -1.6, 5.2: .6}, STAND)
    look = keyed(t, {0: 0, 1.5: 0, 2.4: 9, 3.6: 10, 4.8: -2, 6.0: -3}, STAND)
    left = keyed(t, {0: 4, 1.2: 6, 1.5: 30, 3.0: 28, 3.4: 4}, STAND) + 12 * flick(t, 5.1)
    right = keyed(t, {0: 6, 2.2: 4, 4.0: 8, 4.3: 34, 5.6: 30, 6.0: 6}, STAND)
    a, b = swish(t, 2.6, 13), swish(t, 5.2, -9)
    return body(move=(0, -.004 - abs(shift) * .15, shift), pitch=0, pelvis=.8 * shift / .012 * .3, spine=.25 * breath, chest=0, neck=(neck, neck * .8, neck * .5),
                head=-neck * .9 + .5 * breath, ears=((left, left * .5), (right, right * .5)), tail=(0,) * 5, swing=[x + y for x, y in zip(a, b)],
                roll=(-shift / .012 * 1.3, shift / .012 * .25), look=look, breath=.0018 * breath)


def still(trunk, legs, period):
    return Stride(legs, lambda u: trunk(u * period))


def stand_loop():
    return still(stand_trunk, [Post('LF', out=.122), Post('RF', .655, out=.122), Post('LH', -.560, out=.122), Post('RH', -.625, out=.122)], STAND)


def alert_trunk(t):
    """In the gate: gathered over the hocks, head up, shifting from foot to foot."""
    breath = np.sin(2 * np.pi * t / 1.0)
    shift = keyed(t, {0: 0, .7: .014, 1.5: .010, 2.3: -.014, 3.2: -.010}, ALERT)
    back = keyed(t, {0: 0, 1.0: 1, 1.8: .2, 2.9: .9}, ALERT)
    neck = keyed(t, {0: 5.0, .8: 7.0, 1.9: 5.5, 2.8: 7.5, 3.5: 5.2}, ALERT)
    look = keyed(t, {0: 0, .9: 4, 1.6: 3, 2.5: -4, 3.3: -2}, ALERT)
    left = 2 + 26 * flick(t, .5, .5) + 20 * flick(t, 2.7, .4)
    right = 2 + 28 * flick(t, 1.6, .5)
    return body(move=(-.035 - .012 * back, -.028 - .006 * back, shift), pitch=1.6 + .6 * back, pelvis=5.0 + 1.5 * back, spine=1.0 + .3 * breath, chest=.5, neck=(neck * 1.1, neck * .7, neck * .1),
                head=-14 + .4 * neck * 0 - 1.5 * back, ears=((left, 2), (right, 2)), tail=(7, 3, 0, 0, 0), swing=[wave(t / ALERT, 0, (2.5 + i, .1 * i, 2)) for i in range(5)],
                roll=(-shift / .014 * 1.2, shift / .014 * .4), look=look, breath=.0020 * breath)


GATE = [('LF', .700), ('RF', .660), ('LH', -.500), ('RH', -.560)]


def alert_loop():
    return still(alert_trunk, [Post(n, f, out=.120) for n, f in GATE], ALERT)


def stall_trunk(t):
    """Leaning a little over the door, neck lowered, looking about and chewing slowly."""
    breath = np.sin(2 * np.pi * t / 4.0)
    neck = keyed(t, {0: -11, 1.6: -13, 3.0: -9, 4.6: -7, 6.2: -12, 7.2: -12.5}, STALL)
    look = keyed(t, {0: 0, 1.0: 2, 2.2: 20, 3.6: 22, 4.8: -6, 5.8: -20, 6.9: -14}, STALL)
    head = keyed(t, {0: 4, 1.6: 7, 3.0: 1, 4.6: 2, 6.2: 6}, STALL)
    chew = sum(max(0., np.sin(2 * np.pi * (t - a) / .8)) * float(smooth(np.array(min(t - a, b - t) / .5))) for a, b in ((.4, 3.6), (5.2, 7.6)) if a < t < b)
    left = keyed(t, {0: 10, 1.8: 4, 2.4: 2, 3.8: 4, 4.4: 38, 6.0: 34, 6.6: 10}, STALL) + 16 * flick(t, 1.1)
    right = keyed(t, {0: 14, 1.4: 14, 1.9: 38, 3.4: 34, 4.4: 8, 5.0: 2, 6.4: 4}, STALL) + 16 * flick(t, 7.0)
    a, b = swish(t, 1.4, 10), swish(t, 5.6, -12)
    return body(move=(.02, -.010, -.016 + .004 * breath * 0), pitch=-.5, pelvis=1.5, spine=.3 * breath, chest=-.5, neck=(neck, neck * .7, neck * .3), head=head, jaw=5.5 * chew,
                ears=((left, left * .5), (right, right * .5)), tail=(-1, 0, 0, 0, 0), swing=[x + y for x, y in zip(a, b)], roll=(3.6, .4), look=look, breath=.0018 * breath)


def stall_loop():
    """The right hind rests on its toe."""
    return still(stall_trunk, [Post('LF', out=.120), Post('RF', .640, out=.120), Post('LH', -.600, out=.112), Post('RH', -.470, hoof=-26., pastern=74., out=.135)], STALL)


def shod_trunk(t):
    """Patient on three legs, leaning a little away from the one that is held."""
    turns, shifts = stand_trunk(t)
    a, b = body(move=(-.012, -.010, -.034), roll=(.8, -1.0))
    return {n: turns[n] @ r for n, r in a.items()}, {n: shifts[n] + s for n, s in b.items()}


def shod_loop():
    """The left forefoot is up, its sole to the sky, for whoever is at work on it."""
    return still(shod_trunk, [Held('LF', (2, 0, 4, 10, 98, 46, 12)), Post('RF', .675, out=.120), Post('LH', -.560, out=.122), Post('RH', -.610, out=.122)], STAND)


# ---- out of the gate --------------------------------------------------------------------------------------------------------

JUMP = .8                        # seconds
RATE = 2.                        # strides a second of the gallop it runs into


class Jump(Stride):
    """From the gate into the gallop: back on the hocks, the forehand up, one drive from both hind legs, a short step on the forefeet, and the
    hind legs swinging under to land on the first beat. The ground goes by as if the horse had come `BREAK` t^2 metres."""

    # Until when each leg stands in the gate; then the step of the forefeet: lands, leaves, toe at landing.
    PLAN = {'RF': (.1000, (.3667, .5667, 1.06)), 'LF': (.1333, (.4333, .6333, 1.12)), 'LH': (.3333, None), 'RH': (.3667, None)}
    UP = [(.32, (1, 0, 8, 18, 66, 48, 16)), (.62, (8, .014, 24, 46, 44, 20, 6)), (.86, (11, .022, 27, 45, 7, -3, -2))]
    AWAY = [(.50, (-7, -.012, -15, -16, 66, 56, 22))]
    UNDER = [(.10, (-26, -5, -8, 42, 28)), (.24, (-10, 27, 14, 56, 28)), (.42, (15, 43, 48, 46, 16)), (.62, (37, 42, 57, 28, 8)), (.80, (45, 20, 32, 6, 0))]

    def __init__(self):
        self.gate, self.run = alert_loop(), gallop()
        super().__init__([Leg(n, 0, 1, 0, 0, None) for n in self.PLAN], self.body_at)

    def standing(self, leg, t):
        """In the gate, pushing off at the end."""
        off = self.PLAN[leg.name][0]
        toe = dict(GATE)[leg.name] - BREAK * t * t
        u = t / off
        k = max(0., (u - .55) / .45)
        return self.down_at(leg, t, np.array([toe, .02 * max(0., t - off) * FPS]), -42 * min(k, 1.3) ** 1.7, keyed(min(u, 1.2), {0: 51.97, .55: 38. if not leg.fore else 46., 1: 84., 1.2: 100.}),
                            keyed(min(u, 1.), {0: 0., 1.: -4.}), 0.)

    def stepping(self, leg, t):
        on, off, front = self.PLAN[leg.name][1]
        u = (t - on) / (off - on)
        k = max(0., (u - .70) / .30)
        blade = 9 - 17 * float(smooth(np.array(u)))
        way = keyed(np.clip(u, -.1, 1.2), {-.1: 52., 0: 50., .45: 24., .8: 47., 1: 86., 1.2: 104.})
        toe = np.array([front - BREAK * (t * t - on * on), .02 * (max(0., t - off) + max(0., on - t)) * FPS])
        return self.down_at(leg, t, toe, -44 * min(k, 1.4) ** 1.7, way, blade, .02 - .04 * float(smooth(np.array(u))))

    def flight(self, leg, t, a, b, before, keys, after, slope1):
        span = b - a
        e = 1e-3
        first = before(leg, a)
        slope0 = (first - before(leg, a - e)) / e * span
        rows = np.array([first] + [v for _, v in keys] + [after], float)
        s = (t - a) / span
        return self.clear(leg, t, hermite(s, [0] + [k for k, _ in keys] + [1], rows, slope0, slope1 * span), .05 * np.sin(np.pi * s))

    def state(self, leg, t):
        off, step = self.PLAN[leg.name]
        there = [g for g in self.run.legs if g.name == leg.name][0]
        out = leg.side * 0 + .120 + (there.out - .120) * float(smooth(np.array(t / JUMP)))
        if t <= off + 1e-6:
            return self.standing(leg, t), out
        e = 1e-3
        end = self.run.state(there, 0.)[0]
        rate = (end - self.run.state(there, -e)[0]) / e * RATE
        if not step:
            return self.flight(leg, t, off, JUMP, self.standing, self.UNDER, end, rate), out
        on, up, _ = step
        if t < on - 1e-6:
            land = self.stepping(leg, on)
            return self.flight(leg, t, off, on, self.standing, self.UP, land, (self.stepping(leg, on + e) - land) / e), out
        if t <= up + 1e-6:
            return self.stepping(leg, t), out
        return self.flight(leg, t, up, JUMP, self.stepping, self.AWAY, end, rate), out

    KEYS = None                      # trunk poses, filled in below

    def body_at(self, t):
        """Trunk poses, set by hand between the gate's and the gallop's own."""
        if Jump.KEYS is None:
            Jump.KEYS = {.10: dict(move=(-.075, -.085, 0), pitch=3.5, pelvis=13, spine=3, chest=1, neck=(5, 2, -2), head=-9, ears=(20, 8), tail=(14, 4, 0, 0, 0)),
                         .20: dict(move=(-.015, -.060, 0), pitch=10, pelvis=8, spine=1, chest=3, neck=(-1, -3, -3), head=2, ears=(38, 14), tail=(26, 10, 2, -2, -4)),
                         .30: dict(move=(.045, -.030, 0), pitch=7.5, pelvis=-6, spine=-3, chest=1, neck=(-8, -6, -4), head=13, ears=(48, 16), tail=(38, 18, 4, -4, -8)),
                         .40: dict(move=(.030, -.055, 0), pitch=1.5, pelvis=-5, spine=-2, chest=-2, neck=(-10, -8, -5), head=18, ears=(52, 16), tail=(40, 24, 10, 0, -6)),
                         .52: dict(move=(.010, -.090, 0), pitch=-2.4, pelvis=3, spine=1, chest=-1.5, neck=(-7, -6, -4), head=16, ears=(52, 16), tail=(38, 24, 14, 4, -4)),
                         .66: dict(move=(0, -.078, 0), pitch=-.6, pelvis=12, spine=3, chest=-2, neck=(-4, -3, -3), head=13, ears=(52, 16), tail=(35, 22, 12, 4, -4))}

        def row(k):
            return np.array([*k['move'], k['pitch'], k['pelvis'], k['spine'], k['chest'], *k['neck'], k['head'], *k['ears'], *k['tail']], float)
        first, last = row(self.gate_row()), row(self.run_row(0.))
        e = 1e-3
        end = (row(self.run_row(e)) - last) / e * RATE
        at = [0.] + sorted(Jump.KEYS) + [JUMP]
        v = np.array([first] + [row(Jump.KEYS[k]) for k in sorted(Jump.KEYS)] + [last])
        r = hermite(min(t, JUMP), at, v, np.zeros(len(first)), end)
        if t > JUMP:
            r = last + end * (t - JUMP)
        k = float(smooth(np.array((t - .5) / .3)))
        side = [wave(0., 0, (2.5, .3 + .15 * i)) * k for i in range(5)]
        return body(move=r[0:3], pitch=r[3], pelvis=r[4], spine=r[5], chest=r[6], neck=r[7:10], head=r[10], ears=((r[11], r[12]), (r[11], r[12])), tail=r[13:18], swing=side,
                    yaw=(wave(0., 0, (2.5, .12)) * k, wave(0., 0, (1.5, .58)) * k, 0), roll=(wave(0., 0, (2., .2)) * k, 0))

    @staticmethod
    def gate_row():
        neck = 5.0
        return dict(move=(-.035, -.028, 0), pitch=1.6, pelvis=5.0, spine=1.0, chest=.5, neck=(neck * 1.1, neck * .7, neck * .1), head=-14., ears=(2, 2), tail=(7, 3, 0, 0, 0))

    @staticmethod
    def run_row(t):
        """`gallop_trunk` as a row of numbers."""
        low = wave(t, -5.8, (2.8, .90), (.7, .95, 2))
        ripple = [wave(t, 0, (a, .62 + .15 * i)) for i, a in enumerate((4., 7., 10., 13., 15.))]
        return dict(move=(wave(t, 0, (.012, .15)), wave(t, -.082, (.026, .87)), 0), pitch=wave(t, .2, (2.1, .05)), pelvis=wave(t, 3.5, (11.5, .01), (2.0, .04, 2)), spine=wave(t, 1.0, (3.2, .98)),
                    chest=wave(t, -1.0, (2.2, .52)), neck=(low * 1.1, low * .9, low * .7), head=wave(t, 16., (3.0, .46), (1., .5, 2)), ears=(52 + wave(t, 0, (4, .2)), 16),
                    tail=(34 + ripple[0], 20 + ripple[1], 8 + ripple[2], -3 + ripple[3], -10 + ripple[4]))


def frames(stride, count=30):
    return [stride.pose(i / count) for i in range(count)] + [stride.pose(0.)]


def clips():
    """Every clip: name, seconds, whether it loops, and the pose at a time in seconds."""
    left, slow, jog, step = gallop(), canter(), trot(), walk()
    stand_, alert_, stall_, jump = stand_loop(), alert_loop(), stall_loop(), Jump()

    def loop(stride, long):
        return lambda t: stride.pose((t / long) % 1.)
    return [('gallop_left-loop', 1., True, loop(left, 1.)), ('gallop_right-loop', 1., True, lambda t: mirror(*left.pose(t % 1.))), ('canter-loop', 1., True, loop(slow, 1.)),
            ('trot-loop', 1., True, loop(jog, 1.)), ('walk-loop', 1., True, loop(step, 1.)), ('shod-loop', STAND, True, loop(shod_loop(), STAND)), ('stand-loop', STAND, True, loop(stand_, STAND)), ('alert-loop', ALERT, True, loop(alert_, ALERT)),
            ('break', JUMP, False, jump.pose), ('stall-loop', STALL, True, loop(stall_, STALL))]
