"""The form of a grown man or woman on their feet, dressed, as clay by garment. Numpy only.

`P(f, z, x)` is metres in front of the middle, above the ground and to the left. The arms are held out by `OUT` degrees, so that the sleeves come free
of the body; the poses let them down. The man is 1.77 m
tall, the woman 1.67. All of them are invented: nobody was measured or copied.
"""
import numpy as np
from sdf import Clay, Egg, Limb, spline, unit

SIDE = np.array([1., 0., 0.])
OUT = 40.


def P(f, z, x=0.):
    return np.array([x, -f, z], float)


class Body:
    def __init__(self, woman):
        self.woman = woman
        k = self.k = .945 if woman else 1.
        self.h = .955 if woman else 1.                       # size of the head
        shoulder = P(-.014, 1.414, .150 if woman else .176)
        s, c = np.sin(np.radians(OUT)), np.cos(np.radians(OUT))
        elbow = shoulder + P(-.012, -.284 * c, .284 * s)
        wrist = elbow + P(.040, -.248 * c, .248 * s)
        j = {'hips': P(0, .955), 'spine': P(-.004, 1.075), 'chest': P(-.010, 1.245), 'neck': P(-.014, 1.480), 'head': P(.004, 1.568), 'crown': P(.014, 1.772),
             'shoulder': shoulder, 'elbow': elbow, 'wrist': wrist, 'knuckle': wrist + P(.020, -.086 * c, .086 * s),
             'hip': P(0, .925, .088), 'knee': P(.014, .500, .096), 'ankle': P(-.020, .088, .100), 'ball': P(.110, .028, .114)}
        self.J = {n: p * k for n, p in j.items()}
        self.FACE = unit(P(1., -.02))
        self.CROWN = unit(P(.02, 1.))
        self.SKULL = P(.016, 1.654) * k
        self.torso = self._torso(0.)
        self.arm = self._arm(0.)
        self.leg = self._leg(0.)

    def p(self, f, z, x=0.):
        return P(f, z, x) * self.k

    def F(self, a, b, x=0.):
        """On the head: `a` metres out of the face from the middle of the skull, `b` up, `x` to the left."""
        return self.SKULL + (self.FACE * a + self.CROWN * b + SIDE * x) * self.h

    def between(self, a, b, t):
        return self.J[a] + (self.J[b] - self.J[a]) * t

    # ---- volumes, `out` metres off the body --------------------------------------------------------------------------------------

    def _torso(self, out, low=.915, flare=0.):
        if self.woman:
            rows = [(.915, .172, .104, .130), (1.03, .143, .096, .098), (1.12, .130, .095, .083), (1.255, .150, .124, .092), (1.375, .150, .094, .092), (1.445, .102, .068, .076), (1.480, .062, .056, .060)]
        else:
            rows = [(.915, .174, .112, .126), (1.03, .164, .114, .106), (1.14, .166, .118, .097), (1.275, .184, .124, .105), (1.390, .178, .104, .104), (1.452, .122, .076, .084), (1.486, .072, .063, .066)]
        if low < .915:
            rows = [(low, rows[0][1] + flare, rows[0][2] + flare, rows[0][3] + .012 + flare * .6), (rows[0][0], rows[0][1] + .004, rows[0][2] + .004, rows[0][3] + .012)] + rows[1:]
        pts = [self.p(-.004 - .006 * min(1, max(0, (z - .95) / .3)), z) for z, *_ in rows]
        return Limb(pts, [((w + out) * self.k, (w + out) * self.k, (a + out) * self.k, (b + out) * self.k) for _, w, a, b in rows], ahead=(0, -1, 0), steps=48, square=2.25, cap=.4)

    def _arm(self, out):
        s = (.82 if self.woman else 1.) * self.k
        J, o = self.J, out
        return Limb([J['shoulder'] + P(-.002, .010, -.045), J['shoulder'] + P(0, -.004, 0), self.between('shoulder', 'elbow', .5), J['elbow'], self.between('elbow', 'wrist', .5), self.between('elbow', 'wrist', .97)],
                    [r * s + o for r in (.058, .064, .057, .050, .047, .037)], ahead=P(1., .1), steps=44, cap=.5)

    def _leg(self, out):
        s = self.k
        w = .93 if self.woman else 1.
        J, b = self.J, self.between
        rows = [(.082, .076, .092, .098), (.078, .070, .086, .092), (.066, .062, .072, .072), (.056, .054, .062, .062), (.053, .051, .055, .062), (.050, .048, .055, .055)]
        return Limb([J['hip'] + P(0, .0, -.002), b('hip', 'knee', .30), b('hip', 'knee', .66), J['knee'], b('knee', 'ankle', .42), b('knee', 'ankle', .97)],
                    [tuple(r * s * w + out for r in row) for row in rows], ahead=P(1., .05), steps=44, cap=.6)

    # ---- garments -----------------------------------------------------------------------------------------------------------------

    def shirt(self, out=0.):
        c = Clay()
        c.add(self._torso(out), 0)
        J, p = self.J, self.p
        c.add(Limb([p(-.020, 1.470, .040), p(-.018, 1.452, .090), J['shoulder'] + P(-.004, .012, -.020)], [(.050 * self.k + out, .046 * self.k + out)] * 2 + [.044 * self.k + out], ahead=P(1., 0), cap=.8), .05)
        c.add(Egg(J['shoulder'] + P(-.004, -.004, -.012), np.array((.058, .060, .054)) * self.k * (.88 if self.woman else 1) + out), .055)
        c.add(self._arm(out), .045)
        if self.woman:
            c.add(Egg(p(.070, 1.262, .066), np.array((.058, .060, .064)) * self.k + out, None), .05)
        x = J['shoulder'][0] / self.k
        c.swell([p(.09, 1.36, x - .055), p(.115, 1.25, x - .070), p(.10, 1.12, x - .075)], .030, -.004)           # folds: from the armpit, over the belt, round the elbow
        c.swell([p(.118, 1.06, .02), p(.10, 1.045, .09), p(.03, 1.05, .150)], .026, .005)
        c.swell([p(-.10, 1.05, .03), p(-.08, 1.045, .10), p(-.02, 1.05, .150)], .026, .005)
        e = J['elbow']
        c.swell([e + P(.05, .03, 0), e + P(.035, .01, .04), e + P(-.02, -.01, .055)], .022, -.005)
        c.swell([e + P(.045, -.03, .01), e + P(.02, -.05, .05), e + P(-.03, -.045, .04)], .020, -.004)
        w = J['wrist']
        c.swell([w + P(.04, .055, 0), w + P(.0, .05, .045), w + P(-.04, .05, .0)], .016, .004)
        return c

    def coat(self, low, flare, out=.013, sleeves=True):
        """A jacket over the shirt, down to `low`, or a vest without sleeves."""
        c = Clay()
        c.add(self._torso(out, low, flare), 0)
        J, p = self.J, self.p
        c.add(Limb([p(-.020, 1.470, .040), p(-.018, 1.454, .092), J['shoulder'] + P(-.004, .014, -.016)], [(.050 * self.k + out, .046 * self.k + out)] * 2 + [.046 * self.k + out], ahead=P(1., 0), cap=.8), .05)
        c.add(Egg(J['shoulder'] + P(-.004, .000, -.010), np.array((.062, .064, .058)) * self.k * (.88 if self.woman else 1) + out * .7), .050)
        if sleeves:
            c.add(self._arm(out * .8), .045)
        if self.woman:
            c.add(Egg(p(.070, 1.262, .064), np.array((.058, .060, .064)) * self.k + out, None), .05)
        x = J['shoulder'][0] / self.k
        c.swell([p(.10, 1.36, x - .050), p(.13, 1.25, x - .070), p(.115, 1.12, x - .080)], .034, -.004)
        e = J['elbow']
        if sleeves:
            c.swell([e + P(.055, .03, 0), e + P(.04, .01, .045), e + P(-.02, -.01, .06)], .022, -.005)
        return c

    def trousers(self):
        c = Clay()
        p, k = self.p, self.k
        rows = ((.865, .152, .100, .116), (.945, .166, .106, .122), (1.050, .170, .120, .110)) if not self.woman else ((.865, .152, .096, .118), (.945, .163, .100, .124), (1.050, .146, .103, .098))
        c.add(Limb([p(-.004, z) for z, *_ in rows], [(w * k, w * k, a * k, b * k) for _, w, a, b in rows], ahead=(0, -1, 0), cap=.5, square=2.2), 0)
        c.add(Egg(p(-.058, .885, .072), np.array((.082, .074, .086)) * k), .05)
        c.add(self.leg, .045)
        n, a = self.J['knee'], self.J['ankle']
        c.swell([n + P(.075, .02, -.03), n + P(.080, .0, .0), n + P(.06, -.02, .045)], .030, .004)
        c.swell([n + P(-.075, .035, -.03), n + P(-.08, .02, .01), n + P(-.05, .0, .05)], .024, -.005)
        c.swell([a + P(.075, .075, -.03), a + P(.082, .06, .01), a + P(.04, .06, .06)], .024, .006)                   # the cloth breaks over the shoe
        c.swell([p(.085, .885, .035), p(.075, .855, .085), p(.03, .86, .150)], .026, -.006)
        return c

    def skirt(self):
        c = Clay()
        rows = [(1.060, .142, .101, .096), (.950, .176, .112, .136), (.800, .196, .138, .150), (.640, .214, .160, .164), (.480, .232, .180, .180)]
        c.add(Limb([self.p(-.002, z) for z, *_ in rows], [tuple(r * self.k for r in (w, w, a, b)) for _, w, a, b in rows], ahead=(0, -1, 0), steps=40, cap=.2), 0)
        for i in range(5):                                      # pleats that open toward the hem
            t = np.radians(18 + 36 * i)
            c.swell([self.p(np.cos(t) * a, z, np.sin(t) * w) for z, w, a in ((.88, .19, .125), (.70, .208, .150), (.47, .235, .180))], .034, [-.002, -.009, -.016], fade=0)
        return c

    def calves(self):
        """Bare legs under a skirt, and the ankles over any shoe."""
        c = Clay()
        J, b, k = self.J, self.between, self.k
        c.add(Limb([b('hip', 'knee', .6), J['knee'], b('knee', 'ankle', .28), b('knee', 'ankle', .70), J['ankle'], J['ankle'] + P(.004, -.03)],
                   [(.060 * k, .062 * k), (.047 * k, .049 * k), (.050 * k, (.056) * k), (.034 * k, .037 * k), (.030 * k, .034 * k), (.030 * k, .036 * k)], ahead=P(1., .0), steps=30), 0)
        return c

    def shoe(self):
        c = Clay()
        a, b, k = self.J['ankle'], self.J['ball'], self.k
        s = .86 if self.woman else 1.
        c.add(Limb([a + P(-.050, -.052) * k, a + P(-.005, -.044) * k, b + P(-.045, .020) * k, b + P(.020, .006) * k, b + P(.072, .000) * k],
                   [tuple(r * k * s for r in row) for row in ((.032, .031, .050, .030), (.036, .034, .052, .030), (.042, .037, .038, .034), (.044, .041, .029, .028), (.034, .033, .022, .024))], ahead=P(0, 1.), steps=36, square=2.4, cap=.8), 0)
        return c

    def hand(self):
        """A hand at rest: palm to the thigh, the fingers a little bent."""
        c = Clay()
        w, n = self.J['wrist'], self.J['knuckle']
        s = self.k * (.86 if self.woman else 1.)
        way = unit(n - w)
        front = unit(P(1., 0) - way * (way @ P(1., 0)))
        out = np.cross(way, front)
        out = out if out[0] > 0 else -out
        c.add(Limb([w - way * .045, w, w + way * .035, n], [(.021 * s, .024 * s), (.020 * s, .024 * s), (.017 * s, .036 * s), (.015 * s, .040 * s)], ahead=front, cap=.5), 0)
        tip = n + way * .070 * s - out * .026 * s
        c.add(Limb([n - way * .004, n + way * .036 * s - out * .005 * s, tip], [(.0135 * s, .038 * s), (.0120 * s, .035 * s), (.0095 * s, .026 * s)], ahead=front, square=2.5, cap=.8), .008)
        t = w + way * .020 * s + front * .026 * s
        c.add(Limb([t, t + way * .034 * s + front * .016 * s - out * .010 * s, t + way * .064 * s + front * .012 * s - out * .018 * s], [.0145 * s, .0125 * s, .0095 * s], ahead=front), .012)
        return c

    # ---- the head -----------------------------------------------------------------------------------------------------------------

    def head(self):
        c = Clay()
        F, h, w = self.F, self.h, self.woman
        ax = (self.FACE, SIDE, self.CROWN)

        def egg(a, b, x, ra, rx, rb, k):
            c.add(Egg(F(a, b, x), np.array((ra, rx, rb)) * h, ax), k)
        egg(-.010, .022, 0, .095, .076, .091, 0)
        egg(.034, -.034, 0, .056, .055, .070, .035)
        jaw = .88 if w else 1.
        egg(.052, -.092, 0, .029, .029 * jaw, .023, .035)
        c.add(Limb([F(-.010, -.056, .049 * jaw), F(.020, -.083, .041 * jaw), F(.052, -.096, .014)], [r * h * jaw for r in (.020, .018, .016)], ahead=self.CROWN), .03)
        n = .86 if w else 1.
        c.add(Limb([F(.085, .004), F(.085 + .019 * n, -.024), F(.085 + .021 * n, -.036)], [(.0085 * n * h, .010 * h), (.0110 * n * h, .012 * h), (.0100 * n * h, .009 * h)], ahead=self.FACE), .012)
        egg(.095, -.038, .010 * n, .010, .008 * n, .008, .008)
        egg(.062, -.018, .037, .024, .020, .018, .025)
        egg(.080, .019, .026, .011, .024, .009, .018)
        lip = 1.12 if w else .92
        c.add(Limb([F(.0835, -.0555), F(.0812, -.0560, .0140), F(.0745, -.0585, .0260)], [.0068 * lip * h, .0062 * lip * h, .0036 * h], ahead=self.FACE), .010)
        c.add(Limb([F(.0820, -.0690), F(.0798, -.0686, .0130), F(.0740, -.0660, .0240)], [.0072 * lip * h, .0064 * lip * h, .0038 * h], ahead=self.FACE), .010)
        c.swell([F(.0930, -.0620), F(.0890, -.0623, .0150), F(.0790, -.0628, .0280)], .0075 * h, -.0026)
        c.swell([F(.0930, -.0815), F(.0880, -.0810, .0140)], .0130 * h, -.0020)
        c.swell([F(.0905, .0030, .0180), F(.0880, .0035, .0300), F(.0800, .0030, .0420)], .0130 * h, -.0030)            # the eyes lie a little back
        egg(-.012, -.016, .075, .019, .008, .029, .008)
        c.swell(F(-.008, -.012, .083), .013 * h, -.004)
        r = (.047, .049) if w else (.058, .060)
        s = r[0] * self.k
        c.add(Limb([self.p(-.030, 1.415), self.p(-.020, 1.485), F(-.024, -.070), F(-.012, -.014)], [(s * 1.12, s * 1.10), (s, s * 1.02), (s * .96, s * 1.04), (s * .98, s * 1.10)], ahead=P(1., 0)), .022)
        return c

    def hair(self, kind):
        """`short`, `bob` (to the jaw) or `bun` (drawn back)."""
        c = Clay()
        F, h = self.F, self.h
        ax = (self.FACE, SIDE, self.CROWN)

        def egg(a, b, x, ra, rx, rb, k):
            c.add(Egg(F(a, b, x), np.array((ra, rx, rb)) * h, ax), k)
        egg(-.014, .027, 0, .104, .084, .099, 0)
        if kind == 'short':
            egg(-.040, -.012, 0, .072, .078, .070, .04)
            egg(.046, .072, .010, .046, .050, .028, .03)          # the tuft over the brow
        elif kind == 'bob':
            egg(-.034, -.020, 0, .080, .088, .092, .04)
            egg(-.006, -.052, .062, .046, .030, .060, .03)
            c.swell([F(.085, .070, .030), F(.050, .060, .078), F(.020, -.02, .092), F(.012, -.09, .090)], .020 * h, .005)
        else:
            egg(-.030, .000, 0, .078, .080, .082, .04)
            egg(-.106, .036, 0, .036, .040, .036, .012)
        for x in (.018, .048):                                    # strands combed back
            c.swell([F(.070, .092, x), F(.0, .128, x), F(-.080, .085, x * .8)], .012 * h, -.0028)
        return c

    HAIRLINES = {'short': ((-.12, -.050), (-.060, -.048), (-.036, -.026), (-.014, .012), (.010, .010), (.026, -.018), (.036, .012), (.050, .056), (.10, .068)),
                 'bob': ((-.12, -.128), (.0, -.122), (.020, -.108), (.034, -.040), (.044, .030), (.058, .062), (.10, .072)),
                 'bun': ((-.12, -.052), (-.060, -.050), (-.036, -.028), (-.014, .010), (.012, .010), (.024, -.006), (.036, .026), (.052, .060), (.10, .070))}

    def above_hairline(self, kind):
        line = np.array(self.HAIRLINES[kind]) * self.h

        def g(p):
            q = p - self.SKULL
            return q @ self.CROWN - spline(line[:, 0], line[:, 1], q @ self.FACE)
        return g
