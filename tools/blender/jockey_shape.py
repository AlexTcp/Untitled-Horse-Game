"""The jockey's form, in his racing crouch, as clay by material. Numpy only.

His origin is the horse's `Saddle` bone: `P(f, z, x)` here is metres in front of the seat, above it and to the left. He is 1.60 m tall
standing and slight: thigh 0.41 m, shin 0.38, upper arm 0.275, forearm 0.24.
"""
import numpy as np
from sdf import Clay, Egg, Limb, smooth, unit


def P(f, z, x=0.):
    return np.array([x, -f, z])


def elbow_at(shoulder, wrist, upper, fore, way):
    """Where a joint between two bones of given length lies, on the side `way` points to."""
    d = wrist - shoulder
    long = np.linalg.norm(d)
    long = min(long, (upper + fore) * .999)
    a = (upper ** 2 - fore ** 2 + long ** 2) / (2 * long)
    h = np.sqrt(max(upper ** 2 - a ** 2, 0))
    u = d / np.linalg.norm(d)
    e = way - u * (way @ u)
    return shoulder + u * a + unit(e) * h


UPPER, FORE_ARM, THIGH, SHIN = .275, .240, .410, .380
HOLD = P(.655, .098, .070)                       # where the rein lies in the hand on the mean of the gallop
J = {'hips': P(-.100, .262), 'spine': P(-.030, .283), 'chest': P(.150, .318), 'neck': P(.352, .368), 'head': P(.408, .430), 'crown': P(.455, .620),
     'shoulder': P(.318, .338, .150), 'wrist': P(.588, .142, .088), 'knuckle': P(.650, .110, .074),
     'hip': P(-.088, .238, .082), 'ankle': P(.008, -.238, .243), 'ball': P(.112, -.292, .250)}
J['elbow'] = elbow_at(J['shoulder'], J['wrist'], UPPER, FORE_ARM, P(-.45, -.75, .55))
J['knee'] = elbow_at(J['hip'], J['ankle'], THIGH, SHIN, P(1., .25, -.20))
UP = np.array([0., -.17, 1.])                    # out of his back


def between(a, b, t):
    return J[a] + (J[b] - J[a]) * t


# The volumes the weights and the silks' map are read from, too.
TORSO = Limb([P(-.055, .270), P(.03, .292), P(.13, .322), P(.23, .342), P(.31, .356), P(.365, .378)],
             [(.120, .120, .083, .080), (.138, .138, .096, .090), (.150, .150, .102, .096), (.154, .154, .095, .096), (.128, .128, .074, .082), (.060, .060, .055, .060)], ahead=UP, steps=40,
             square=[2.2, 2.2, 2.3, 2.3, 2.1, 2.], cap=.5)
ARM = Limb([J['shoulder'] + P(-.02, .01, -.05), J['shoulder'], between('shoulder', 'elbow', .5) + P(-.01, -.012, .004), J['elbow'] + P(-.006, -.006, .004), between('elbow', 'wrist', .5) + P(0, -.008, .002),
            between('elbow', 'wrist', .93)], [.055, .062, .062, .056, .050, .030], ahead=P(.6, .6, .2), steps=44, cap=.5)
PELVIS = Limb([P(-.165, .235), P(-.105, .256), P(-.040, .276), P(-.012, .285)], [(.112, .112, .078, .070), (.136, .136, .092, .088), (.133, .133, .092, .088), (.138, .138, .099, .094)], ahead=UP, cap=.7)
SEAT = Egg(P(-.150, .225, .066), (.078, .090, .082))
LEG = Limb([J['hip'] + P(-.02, .0, -.004), between('hip', 'knee', .30), between('hip', 'knee', .65), J['knee'] + P(-.012, .004), between('knee', 'ankle', .16), between('knee', 'ankle', .30)],
           [(.074, .070, .088, .088), (.070, .066, .080, .078), (.060, .058, .064, .064), (.054, .050, .056, .054), (.049, .046, .052, .050), (.045, .043, .049, .048)],
           ahead=[P(.4, 1.), P(.4, 1.), P(.6, 1.), P(1., .35), P(1., -.5), P(1., -.6)], steps=44, cap=.6)


def silk():
    """Jacket: torso and sleeves, loose, tucked in at the waist."""
    c = Clay()
    c.add(TORSO, 0)
    s, e = J['shoulder'], J['elbow']
    c.add(Egg(s + P(-.005, .000, -.012), (.062, .064, .058)), .055)
    c.add(ARM, .045)
    # Folds of loose cloth: out from the armpit, across the back, round the elbow.
    c.swell([P(.30, .27, .135), P(.20, .30, .150), P(.09, .31, .140)], .030, -.007)
    c.swell([P(.27, .25, .125), P(.16, .255, .140), P(.05, .26, .130)], .028, -.007)
    c.swell([P(.25, .43, .02), P(.24, .41, .09), P(.27, .37, .14)], .040, -.004)
    c.swell([P(.075, .39, 0), P(.07, .37, .08), P(.075, .31, .140)], .030, -.004)
    c.swell([P(.035, .375, 0), P(.030, .355, .08), P(.035, .30, .135)], .024, .004)
    c.swell([e + P(.03, .035, 0), e + P(.0, .02, .05), e + P(-.03, -.03, .04)], .024, -.005)
    c.swell([s + P(.02, -.04, .04), between('shoulder', 'elbow', .45) + P(.03, 0, .05), between('shoulder', 'elbow', .75) + P(.02, .03, .03)], .024, -.005)
    return c


def breeches():
    c = Clay()
    c.add(PELVIS, 0)
    c.add(SEAT, .05)
    h, k = J['hip'], J['knee']
    c.add(LEG, .045)
    c.swell([k + P(.045, .02, .01), k + P(.05, -.01, .02), k + P(.03, -.04, .02)], .035, .005)
    c.swell([h + P(.05, -.06, .02), h + P(.02, -.05, .06), h + P(-.02, .02, .075)], .030, -.006)      # folds in the groin
    c.swell([h + P(.10, -.07, .03), h + P(.07, -.05, .075), h + P(.04, .02, .080)], .026, -.004)
    return c


def boot():
    c = Clay()
    k, a, b = J['knee'], J['ankle'], J['ball']
    c.add(Limb([k + (a - k) * .20, k + (a - k) * .42, k + (a - k) * .68, k + (a - k) * .92, a + P(-.004, -.028)],
               [(.055, .052, .061, .059), (.048, .045, .052, .057), (.038, .037, .040, .045), (.033, .032, .036, .036), (.031, .031, .036, .034)], ahead=P(1., -.6), steps=36, cap=.12), 0)
    c.add(Limb([a + P(-.042, -.040), a + P(.010, -.040), b + P(-.030, .012), b + P(.020, .000), b + P(.052, -.002)],
               [(.029, .028, .036, .030), (.032, .030, .040, .030), (.036, .033, .032, .024), (.036, .034, .026, .022), (.027, .026, .020, .019)], ahead=P(0, 1.), steps=36, square=2.4, cap=.8), .022)
    return c


def glove():
    """A closed hand, thumb on top, the rein running through it."""
    c = Clay()
    w, k = J['wrist'], J['knuckle']
    way = unit(k - w)
    side = np.array([1., 0., 0.])
    down = np.cross(way, side)
    down = down if down[2] < 0 else -down
    c.add(Limb([w - way * .030, w, w + way * .030, k - way * .004], [(.026, .026, .030, .030), (.023, .023, .027, .027), (.022, .020, .036, .038), (.021, .020, .038, .040)], ahead=-down, cap=.5), 0)
    f = k + way * .008 - side * .006                                 # the fingers, curled under toward the neck
    c.add(Limb([f - down * .024, f + down * .004, f + down * .026], [(.018, .024, .020, .020), (.019, .026, .021, .021), (.016, .022, .018, .018)], ahead=way, square=2.5, cap=.7), .010)
    c.add(Limb([w + way * .018 - down * .024 - side * .004, k - way * .012 - down * .038 - side * .010, k + way * .014 - down * .038 - side * .014], [.0135, .0120, .0100], ahead=down), .010)
    return c


# The head's frame: he looks level, his chin a little tucked.
FACE = unit(P(1., -.05))
CROWN = unit(np.cross(np.array([1., 0, 0]), FACE))
CROWN = CROWN if CROWN[2] > 0 else -CROWN
SKULL = P(.458, .505)


def F(a, b, x=0.):
    """On his head: `a` metres out of the face from the middle of the skull, `b` up, `x` to his left."""
    return SKULL + FACE * a + CROWN * b + np.array([x, 0, 0])


def face():
    c = Clay()
    side = np.array([1., 0, 0])
    c.add(Egg(F(-.008, .020), (.092, .074, .090), (FACE, side, CROWN)), 0)                         # skull
    c.add(Egg(F(.034, -.034), (.056, .056, .070), (FACE, side, CROWN)), .035)                      # face
    c.add(Egg(F(.052, -.092), (.030, .030, .024), (FACE, side, CROWN)), .035)                      # chin
    c.add(Limb([F(-.010, -.058, .048), F(.020, -.084, .040), F(.052, -.096, .014)], [.020, .018, .016], ahead=CROWN), .03)      # jaw
    c.add(Limb([F(.084, .004), F(.104, -.024), F(.106, -.036)], [(.0085, .010), (.0110, .012), (.0100, .009)], ahead=FACE), .012)     # nose
    c.add(Egg(F(.096, -.038, .011), (.010, .008, .008), (FACE, side, CROWN)), .008)
    c.add(Egg(F(.062, -.018, .036), (.024, .020, .018), (FACE, side, CROWN)), .025)                # cheek bone
    c.add(Egg(F(.080, .018, .026), (.012, .024, .010), (FACE, side, CROWN)), .018)                 # brow
    c.add(Egg(F(.083, -.0535, 0), (.0150, .0235, .0085), (FACE, side, CROWN)), .012)               # lips
    c.add(Egg(F(.080, -.0680, 0), (.0150, .0205, .0090), (FACE, side, CROWN)), .012)
    c.swell([F(.100, -.0605, 0), F(.092, -.0610, .013), F(.079, -.0620, .026)], .0080, -.0030)     # between them
    c.swell([F(.095, -.0800, 0), F(.088, -.0800, .012)], .0120, -.0030)                            # over the chin
    c.add(Egg(F(-.012, -.016, .074), (.019, .008, .029), (unit(FACE + CROWN * .2), side, unit(CROWN - FACE * .2))), .008)     # ear
    c.swell(F(-.008, -.012, .082), .013, -.004)
    c.add(Limb([P(.330, .360), J['neck'] + P(.012, .020), F(-.030, -.060), F(-.015, -.020)], [(.054, .050), (.048, .050), (.046, .052), (.050, .055)], ahead=P(1, 0)), .025)       # neck
    c.swell([F(-.045, -.060, .035), F(-.02, -.085, .030), P(.385, .395, .012)], .016, .003)        # its cord
    return c


# The helmet: its middle, the way its brow and its crown point, and its half widths along them and across.
CAP = F(-.008, .030)
BROW, CREST = unit(FACE + CROWN * .10), unit(CROWN - FACE * .10)
SHELL = (.122, .098, .104)


def cap():
    """The helmet under its silk cover."""
    return Clay().add(Egg(CAP, SHELL, (BROW, np.array([1., 0, 0]), CREST)), 0)


def above_rim(p):
    """Above 0 over the helmet's rim, which dips behind the ears and rises over the brow."""
    q = p - CAP
    a = q @ BROW
    return q @ CREST + .012 + .020 * smooth(-(a + .02) / .08) - .012 * smooth((a - .02) / .08)


def on_shell(brow, side, crest, out=0.):
    """The point of the helmet's shell in a direction, `out` metres off it."""
    d = np.stack(np.broadcast_arrays(np.asarray(brow, float), side, crest), -1)
    r = np.array(SHELL) + out
    q = d / np.sqrt(((d / r) ** 2).sum(-1, keepdims=True))
    return CAP + q[..., :1] * BROW + q[..., 1:2] * np.array([1., 0, 0]) + q[..., 2:] * CREST
