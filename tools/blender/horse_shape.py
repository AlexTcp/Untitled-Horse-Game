"""The thoroughbred's form: where its joints are, and the clay laid over them. Numpy only, so it can be looked at without Blender.

Places are written as a side view is measured: `P(f, z, x)`, metres forward of the middle of the body, height, and distance to the left
of the midline. The model stands square, its nose to -Y in Blender (+Z in Godot).

Sizes are those of a 16 hand (1.63 m) thoroughbred: 1.62 m from point of shoulder to point of buttock, girth 0.74 m deep, head 0.62 m,
knee 0.46, hock 0.56, fetlocks 0.16.
"""
import numpy as np
from sdf import Clay, Egg, Limb, Loft, unit


def P(f, z, x=0.):
    return np.array([x, -f, z])


# ---- joints (rest pose, left side; the right is its mirror) --------------------------------------------------------------

J = {
    'body': P(-.02, 1.22),
    'pelvis': P(-.33, 1.44), 'spine': P(-.06, 1.40), 'chest': P(.30, 1.36),
    'neck1': P(.56, 1.40), 'neck2': P(.77, 1.545), 'neck3': P(.955, 1.715), 'head': P(1.105, 1.865), 'muzzle': P(1.545, 1.455),
    'jaw': P(1.135, 1.745), 'chin': P(1.485, 1.405),
    'ear': P(1.135, 1.945, .052), 'ear_tip': P(1.150, 2.105, .085),
    'scapula': P(.425, 1.475, .095), 'shoulder': P(.690, 1.135, .160), 'elbow': P(.510, .925, .152), 'knee': P(.530, .460, .130),
    'fetlock_f': P(.525, .158, .125), 'coffin_f': P(.604, .057, .125), 'toe_f': P(.688, .0, .125),
    'hip': P(-.595, 1.245, .125), 'stifle': P(-.490, .885, .160), 'hock': P(-.718, .560, .127),
    'fetlock_h': P(-.735, .163, .125), 'coffin_h': P(-.662, .058, .125), 'toe_h': P(-.584, .0, .125),
    'dock': P(-.745, 1.465),
}

# The head's own frame: `s` runs from the poll down the face to the lips, `u` out of the face.
POLL = P(1.150, 1.930)
FACE = unit(P(.655, -.756))
OUT = unit(P(.756, .655))


def H(s, u, x=0.):
    """A place on the head: `s` metres down the face from the poll, `u` out of it, `x` to the left."""
    return POLL + FACE * s + OUT * u + np.array([x, 0., 0.])


def trunk(c):
    #        f      top    bottom  width  widest  square: above, below
    rows = [(-.66, 1.514, 1.190, .100, 1.350, 1.8, 2.0),
            (-.58, 1.564, 1.150, .132, 1.340, 1.7, 2.0),
            (-.50, 1.598, 1.115, .158, 1.330, 1.65, 2.0),
            (-.40, 1.614, 1.085, .182, 1.315, 1.6, 2.0),
            (-.30, 1.600, 1.050, .204, 1.295, 1.7, 2.0),
            (-.20, 1.572, 1.010, .222, 1.268, 1.9, 2.0),
            (-.10, 1.545, .968, .237, 1.235, 2.0, 2.0),
            (.00, 1.534, .933, .245, 1.205, 1.9, 2.0),
            (.10, 1.550, .908, .243, 1.185, 1.7, 2.0),
            (.20, 1.592, .893, .231, 1.165, 1.5, 2.0),
            (.30, 1.622, .886, .212, 1.150, 1.36, 2.0),
            (.39, 1.630, .884, .196, 1.150, 1.32, 2.0),
            (.50, 1.610, .893, .184, 1.150, 1.4, 2.0),
            (.60, 1.545, .925, .170, 1.150, 1.6, 2.0),
            (.68, 1.430, .975, .150, 1.160, 1.9, 2.0)]
    a, b = -.66, .68
    c.add(Loft(P(a, 0), P(b, 0), (0, 0, 1), [(f - a, t, bo, w, m, n1, n2) for f, t, bo, w, m, n1, n2 in rows], caps=(.07, .10)), 0)
    c.add(Limb([P(-.58, 1.500), P(-.70, 1.484), P(-.760, 1.458), P(-.785, 1.430)], [(.060, .056), (.042, .040), (.029, .028), (.018, .018)]), .05)    # dock


def neck(c):
    crest = [(.36, 1.590), (.50, 1.618), (.64, 1.674), (.78, 1.757), (.92, 1.848), (1.05, 1.920), (1.13, 1.945), (1.19, 1.900)]
    throat = [(.70, 1.060), (.780, 1.190), (.840, 1.320), (.905, 1.450), (.980, 1.570), (1.050, 1.665), (1.085, 1.715), (1.140, 1.790)]
    wide = [.140, .130, .106, .087, .076, .068, .064, .045]
    line, radii = [], []
    for (f1, z1), (f2, z2), w in zip(crest, throat, wide):
        a, b = np.array([f1, z1]), np.array([f2, z2])
        m = b + (a - b) * .42
        line.append(P(*m))
        radii.append((w, w, np.linalg.norm(b - m), np.linalg.norm(a - m)))
    c.add(Limb(line, radii, ahead=P(.80, -.60), steps=44, cap=.4), .07)
    c.swell([P(1.03, 1.700, .070), P(.93, 1.560, .085), P(.84, 1.420, .100), P(.77, 1.280, .130)], .080, .010)        # the long muscle down to the arm
    c.swell([P(1.02, 1.640, .055), P(.935, 1.490, .075), P(.86, 1.340, .095), P(.81, 1.220, .110)], .034, -.008)      # the vein's furrow
    c.swell([P(.98, 1.830, .055), P(.82, 1.730, .068), P(.66, 1.630, .078)], .065, -.006)                             # under the crest


def shoulder(c):
    c.add(Limb([P(.40, 1.50, .078), P(.53, 1.34, .120), P(.665, 1.150, .142)], [(.030, .125), (.056, .140), (.060, .110)], ahead=P(1, .5)), .09)
    c.add(Egg(P(.465, 1.085, .142), (.074, .140, .135)), .09)                                       # triceps
    c.add(Egg(P(.695, 1.110, .080), (.100, .102, .125)), .08)                                       # breast
    c.add(Limb([P(.690, 1.060, .060), P(.640, .980, .080), P(.570, .900, .110)], [.070, .062, .048], ahead=P(1, -1)), .07)    # its lower half, down to the arm
    c.swell([P(.50, 1.600, .045), P(.635, 1.440, .110), P(.745, 1.260, .150)], .085, -.013, .35)         # between neck and shoulder blade
    c.swell([P(.40, 1.500, .110), P(.50, 1.360, .165), P(.590, 1.230, .195)], .090, .008)           # the plate of the blade
    c.swell([P(.255, 1.530, .120), P(.290, 1.340, .200), P(.310, 1.150, .220), P(.370, .950, .190)], .115, -.011, .45)   # behind the shoulder
    c.swell([P(.390, 1.360, .180), P(.500, 1.220, .200), P(.580, 1.080, .205)], .066, -.009, .45)        # blade from arm
    c.swell([P(.350, 1.260, .200), P(.420, 1.120, .212), P(.470, .990, .200)], .115, .010, .45)                                                       # triceps, long head
    c.swell([P(.510, 1.070, .210), P(.480, .960, .200)], .070, .006, 0)                             # and side head
    c.swell(P(.425, .955, .175), .050, .010)                                                        # point of elbow
    c.swell(P(.765, 1.135, .150), .110, .009)                                                       # point of shoulder
    c.swell([P(.80, 1.170, 0), P(.80, 1.080, 0), P(.74, .960, 0)], .050, -.016)                     # between the breast muscles


def foreleg(c):
    line = [P(.545, 1.060, .150), P(.508, .925, .152), P(.508, .820, .148), P(.515, .720, .142), P(.522, .620, .136), P(.527, .540, .132),
            P(.530, .462, .130), P(.525, .400, .128), P(.522, .330, .127), P(.522, .240, .126), P(.525, .158, .125), P(.565, .107, .125),
            P(.604, .057, .125)]
    radii = [(.060, .050, .090, .090), (.058, .048, .082, .088), (.056, .050, .073, .076), (.050, .046, .061, .063), (.041, .039, .047, .047),
             (.039, .038, .040, .040), (.048, .046, .042, .046), (.034, .032, .033, .043), (.025, .024, .027, .040), (.025, .024, .027, .041),
             (.034, .033, .035, .047), (.029, .028, .026, .030), (.047, .046, .033, .044)]
    c.add(Limb(line, radii, ahead=P(1, 0), steps=70, square=[2, 2, 2, 2, 2, 2.2, 2.6, 2.3, 2, 2, 2, 2, 2]), .06)
    c.add(Egg(P(.492, .480, .129), (.018, .016, .028)), .030)                                      # the bone behind the knee
    c.swell([P(.550, .900, .185), P(.545, .800, .180), P(.540, .690, .165)], .050, .007)            # the forearm's muscles, before and behind
    c.swell([P(.455, .890, .175), P(.460, .790, .170), P(.475, .680, .160)], .050, .006)


def hindleg(c):
    line = [P(-.500, 1.380, .105), P(-.555, 1.240, .128), P(-.565, 1.100, .138), P(-.565, .975, .148), P(-.580, .870, .150), P(-.615, .760, .143),
            P(-.677, .650, .132), P(-.720, .570, .127), P(-.733, .490, .126), P(-.737, .400, .125), P(-.738, .300, .125), P(-.738, .225, .125),
            P(-.735, .163, .125), P(-.698, .110, .125), P(-.662, .058, .125)]
    radii = [(.090, .095, .190, .200), (.122, .118, .230, .245), (.115, .106, .198, .222), (.088, .082, .180, .193), (.068, .062, .148, .146),
             (.055, .049, .094, .102), (.036, .034, .050, .080), (.038, .040, .054, .076), (.034, .033, .044, .046), (.026, .025, .033, .037),
             (.025, .024, .032, .037), (.026, .025, .032, .040), (.035, .034, .037, .049), (.029, .028, .027, .030), (.045, .044, .033, .043)]
    c.add(Limb(line, radii, ahead=P(1, 0), steps=84), .06)
    c.add(Egg(P(-.46, 1.355, .115), (.112, .250, .175)), .09)                                       # quarter
    c.add(Limb([P(-.20, 1.200, .165), P(-.31, 1.110, .168), P(-.42, 1.000, .165)], [(.040, .070), (.046, .070), (.060, .080)]), .10)    # flank fold
    c.swell([P(-.225, 1.462, .200), P(-.290, 1.428, .230), P(-.360, 1.400, .245)], .140, .019, .5)    # point of hip
    c.swell([P(-.300, 1.440, .230), P(-.350, 1.270, .250), P(-.400, 1.100, .240), P(-.420, .960, .200)], .100, .010, .35)     # the muscle from it down to the stifle
    c.swell([P(-.140, 1.460, .200), P(-.185, 1.330, .235), P(-.225, 1.200, .235), P(-.270, 1.080, .200)], .125, -.017, .5)    # the hollow of the flank
    c.swell([P(-.590, 1.470, .110), P(-.665, 1.320, .185), P(-.680, 1.130, .215), P(-.660, .930, .205)], .075, -.009)    # parts the ham's two muscles
    c.swell([P(-.400, 1.400, .230), P(-.455, 1.230, .255), P(-.490, 1.060, .250)], .080, -.006, .5)      # behind that muscle
    c.swell([P(-.500, 1.450, .180), P(-.560, 1.270, .250), P(-.560, 1.100, .255), P(-.520, .930, .230)], .130, .010, .4)       # the great muscle of the thigh
    c.swell(P(-.400, .950, .175), .085, .009)                                                       # kneecap
    c.swell([P(-.520, .860, .205), P(-.590, .760, .195), P(-.650, .670, .165)], .055, .007)          # gaskin
    c.add(Egg(P(-.776, .602, .127), (.022, .022, .032)), .035)                                      # point of hock
    for x in (.172, .098):
        c.swell([P(-.640, .810, x), P(-.718, .690, x - .006), P(-.752, .605, x - .010)], .042, -.013)    # in front of the Achilles tendon


def head(c):
    #        s     front    back   width  widest  square: front, back
    rows = [(.03, -.004, -.150, .058, -.062, 2.1, 2.1),
            (.07, .009, -.195, .070, -.064, 2.3, 2.1),
            (.11, .016, -.225, .079, -.066, 2.6, 2.2),
            (.16, .018, -.236, .083, -.066, 2.9, 2.2),
            (.21, .016, -.228, .080, -.068, 2.9, 2.2),
            (.27, .006, -.206, .069, -.070, 2.8, 2.2),
            (.33, -.002, -.184, .058, -.072, 2.7, 2.2),
            (.40, -.009, -.163, .050, -.074, 2.6, 2.2),
            (.47, -.014, -.151, .047, -.074, 2.5, 2.3),
            (.53, -.021, -.148, .049, -.076, 2.4, 2.4),
            (.57, -.032, -.142, .047, -.080, 2.3, 2.4),
            (.60, -.050, -.128, .040, -.086, 2.1, 2.1)]
    c.add(Loft(H(0, 0), H(.60, 0), OUT, rows, caps=(.06, .020)), .06)
    along, out, side = FACE, OUT, np.array([1., 0, 0])
    c.add(Egg(H(.142, -.160, .050), (.105, .100, .034), (along, out, side)), .040)                  # jowl
    c.add(Egg(H(.180, -.050, .068), (.056, .046, .034), (along, out, side)), .035)                  # orbit
    c.add(Limb([H(.165, -.092, .072), H(.255, -.082, .063), H(.340, -.076, .048), H(.400, -.072, .038)], [.018, .017, .014, .010]), .055)   # cheek ridge
    c.swell(H(.105, -.040, .078), .055, -.007)                                                      # hollow over the eye
    c.swell([H(.235, -.016, .062), H(.350, -.028, .054), H(.480, -.038, .048)], .038, -.006)        # beside the nose bone
    c.swell([H(.250, -.140, .072), H(.340, -.126, .054), H(.440, -.112, .047)], .045, -.004)        # below the cheek ridge
    c.swell([H(.060, -.250, 0), H(.190, -.250, 0), H(.300, -.205, 0), H(.450, -.150, 0)], .046, -.018)    # between the jaw bones
    c.swell([H(.022, -.070, .072), H(.030, -.130, .076), H(.040, -.190, .074), H(.070, -.240, .064), H(.110, -.280, .030)], .055, -.008)    # behind the jaw
    # Nostril, lips and chin.
    c.add(Egg(H(.540, -.056, .034), (.042, .028, .0235), (unit(along + out * .30), unit(out - along * .30), side)), .030)
    c.swell(H(.553, -.052, .060), .024, .0035)
    c.add(Egg(H(.590, -.078, 0), (.026, .026, .036), (along, out, side)), .030)                      # upper lip
    c.add(Egg(H(.548, -.134, 0), (.036, .024, .032), (along, out, side)), .025)                      # chin
    eye(c)


EYE = H(.190, -.050, .074)          # the middle of the eyeball
EYE_R = .031
LOOK = unit(np.array([1., 0, 0]) + OUT * .25 + FACE * .05)          # where it looks, along the lids, and up across them
LID = unit(np.cross(unit(FACE + OUT * .06), LOOK))
LID = LID if LID @ OUT > 0 else -LID
SLANT = unit(np.cross(LOOK, LID))
SLANT = SLANT if SLANT @ FACE > 0 else -SLANT


def eye(c):
    c.add(Egg(EYE + LOOK * .002, (.042, .035, .0335), (SLANT, LID, LOOK)), .016)                      # the lids over the ball


def ear_clay():
    """The ear, as clay (for looking; the model's own is a cup drawn by hand)."""
    c = Clay()
    a, b = J['ear'], J['ear_tip']
    way = P(1, .1, .55)
    c.add(Limb([a - (b - a) * .15, a + (b - a) * .15, a + (b - a) * .45, a + (b - a) * .78, b], [(.020, .020), (.027, .024), (.031, .018), (.021, .010), (.003, .003)], ahead=way), 0)
    c.cut(Limb([a + (b - a) * .10 + unit(way) * .024, a + (b - a) * .45 + unit(way) * .020, a + (b - a) * .85 + unit(way) * .012], [(.017, .018), (.022, .016), (.010, .010)], ahead=way), .006)
    return c


def horse():
    c = Clay()
    trunk(c)
    neck(c)
    shoulder(c)
    foreleg(c)
    hindleg(c)
    head(c)
    return c


BOX = (P(1.75, -.02), P(-.98, 2.16, .36))          # the clay's reach: lowest and highest corner
LO, HI = np.minimum(*BOX), np.maximum(*BOX)
