"""A wooden shedrow in stalls of 3.6 m, its end, and the things that stand about in it (Blender 4.0).

blender --background --factory-startup --python tools/blender/env/build_barn.py [-- barn_stall hay_bale ...]
Axes and shapes: see envkit.py. z = 0 is the wall with the doors, the covered dirt aisle lies in front of it (+z) and the
horse stands behind it. x = 0 is the middle of the stall and of its door.

`barn_end` closes a row on the right (+x); its x = 0 is the outer edge of the last stall. The left end is the same piece
mirrored, scale x -1. Each stall holds half of the posts and pilasters on its edges.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import envkit as k
from envkit import Part, Vector, courses, lean

HALF = 1.8
DOOR = 0.60                            # half the width of the opening
SILL, HEAD = 1.30, 2.50                # the open upper half of the door, where the horse looks out
HEADER = (2.74, 2.96)                  # the long beam over the doors
AISLE = 3.0                            # the line of posts
BEAM = (2.42, 2.64)                    # the beam on the posts
LANTERN = 0.62                         # x of the lantern hook under that beam
PITCH = 0.36
RIDGE = -3.6
EAVE = 3.52                            # where the roof ends in front
BACK_WALL, BACK_EAVE = -7.2, -7.9
DEPTH = -3.55                          # the back of the stall


def deck(z):
    """Height of the underside of the roof boards."""
    slope = z if z > RIDGE else 2 * RIDGE - z
    return BEAM[1] + 0.13 + (AISLE - slope) * PITCH


# ---------------------------------------------------------------------------------------------------- walls and roof

def siding(part, rng, x0, x1, y0, y1, z=0.0, board=0.2, joint=True, tone=1.0, mat="Siding"):
    """Lapped boards: each leans out at its foot and leaves a line of shade under it."""
    n = max(1, round((y1 - y0) / board))
    for i in range(n):
        a, b = k.lerp(y0, y1, i / n), k.lerp(y0, y1, (i + 1) / n)
        cuts = [x0, x1]
        if joint and x1 - x0 > 0.8:
            cuts.insert(1, k.lerp(x0, x1, rng.uniform(0.25, 0.75)))
        for u, v in zip(cuts, cuts[1:]):
            shade = k.times(k.vary(rng, 0.20, 0.035), tone)
            part.face([(u, a, z + 0.024), (v, a, z + 0.024), (v, b, z + 0.004), (u, b, z + 0.004)], mat,
                      tone=[k.times(shade, 0.90), k.times(shade, 0.90), k.times(shade, 0.97), k.times(shade, 0.97)])
        part.face([(x0, a, z), (x1, a, z), (x1, a, z + 0.024), (x0, a, z + 0.024)], mat, tone=0.45 * (tone if isinstance(tone, float) else 1))


def roof(part, rng, x0, x1, ends=""):
    """Rafters excepted: the boards, slates and edges of the roof between x0 and x1."""
    for a, b, n in ((EAVE, 0.0, 6), (RIDGE, BACK_EAVE, 1)):
        for i in range(n):
            za, zb = k.lerp(a, b, i / n), k.lerp(a, b, (i + 1) / n)
            part.face([(x0, deck(za), za), (x0, deck(zb), zb), (x1, deck(zb), zb), (x1, deck(za), za)], "Wood",
                      tone=k.vary(rng, 0.14, 0.03, (1.10, 1.06, 0.98)))
    thick = 0.05
    length = math.hypot(EAVE - RIDGE, (EAVE - RIDGE) * PITCH)
    with part.at((0, deck(EAVE) + thick, EAVE + 0.04), (lean(PITCH), 0, 0)):
        courses(part, rng, length + 0.04, lambda v: x0, lambda v: x1, 13, 0.9, 0.032)
    length = math.hypot(RIDGE - BACK_EAVE, (RIDGE - BACK_EAVE) * PITCH)
    with part.at((0, deck(BACK_EAVE) + thick, BACK_EAVE), (lean(PITCH), 180, 0)):
        courses(part, rng, length, lambda v: -x1, lambda v: -x0, 5, 1.8, 0.032)
    hidden = "".join(c for c in "xX" if c not in ends)
    part.box((x0, x1), (deck(EAVE) - 0.015, deck(EAVE) + 0.055), (EAVE - 0.02, EAVE + 0.03), "Trim", 0.0, hidden)
    part.box((x0, x1), (deck(BACK_EAVE) - 0.10, deck(BACK_EAVE) + 0.055), (BACK_EAVE - 0.025, BACK_EAVE + 0.01), "Trim", 0.0, hidden)
    y = deck(RIDGE) + thick
    part.box((x0, x1), (y - 0.02, y + 0.075), (RIDGE - 0.09, RIDGE + 0.09), "Trim", 0.03, hidden + "y", along="x")


def rafter(part, x, tone=0.95):
    """One rafter from the wall over the beam to a shaped tail under the eave."""
    drop = 0.15 / math.cos(math.atan(PITCH))
    tail = EAVE - 0.03
    a, b = x - 0.035, x + 0.035
    side = [(0.0, deck(0.0)), (0.0, deck(0.0) - drop), (tail - 0.20, deck(tail - 0.20) - drop), (tail - 0.06, deck(tail - 0.06) - drop * 0.86),
            (tail, deck(tail) - drop * 0.45), (tail, deck(tail))]
    part.face([(b, y, z) for z, y in side[::-1]], "Wood", tone=tone)
    part.face([(a, y, z) for z, y in side], "Wood", tone=tone)
    for (z0, y0), (z1, y1) in zip(side[1:], side[2:]):
        part._facing([(a, y0, z0), (b, y0, z0), (b, y1, z1), (a, y1, z1)], "Wood", None, Vector((0, -1, 0.8)), tone)


def post(part, x, half, braces=True):
    """A chamfered post on a stone foot, green below and cream above. half: which side of it to build."""
    a, b, hide = {0: (-1, 1, ""), 1: (0, 1, "x"), -1: (-1, 0, "X")}[half]
    w = 0.085
    part.box((x + a * 0.15, x + b * 0.15), (0, 0.16), (AISLE - 0.15, AISLE + 0.15), "Stone", 0.025, hide + "y")
    part.box((x + a * w, x + b * w), (0.16, 1.12), (AISLE - w, AISLE + w), "Door", 0.022, hide + "yY", along="y")
    part.box((x + a * w, x + b * w), (1.12, BEAM[0]), (AISLE - w, AISLE + w), "Trim", 0.022, hide + "yY", along="y")
    for side in (1, -1):
        if braces and half in (0, side):  # a curved brace on each side of the post
            reach = 0.66
            inner = [(x + side * (w + reach - c), BEAM[0] - reach + s) for c, s in (k.polar(reach, t) for t in (0, 30, 60, 90))]
            outer = [(x + side * (w + reach - c), BEAM[0] - reach + s) for c, s in (k.polar(reach - 0.10, t) for t in (0, 30, 60, 90))]
            part.ribbon(outer, inner, (AISLE - 0.035, AISLE + 0.035), "Trim", crease=80, ends="ab")


# ------------------------------------------------------------------------------------------------------------ doors

def leaf(part, rng, y0, y1, back):
    """A boarded door leaf, closed: x from the hinge, z from its back. back: also model the inner side, which shows
    when the upper leaf is folded away."""
    w, thick = 2 * DOOR - 0.02, 0.042
    n = 7
    for face in (1, -1) if back else (1,):
        z = thick if face > 0 else 0.0
        for i in range(n):
            a, b = w * i / n + (0.004 if i else 0), w * (i + 1) / n - (0.004 if i < n - 1 else 0)
            pts = [(a, y0, z), (b, y0, z), (b, y1, z), (a, y1, z)]
            part.face(pts if face > 0 else pts[::-1], "Door", tone=k.vary(rng, 0.12, 0.02))
        pts = [(u, v, z - 0.007 * face) for u, v in ((0.002, y0), (w - 0.002, y0), (w - 0.002, y1), (0.002, y1))]
        part.face(pts if face > 0 else pts[::-1], "Door", tone=0.35)
    part.box((0, w), (y0, y1), (0.0, thick), "Door", 0.0, "zZ", 0.85)


def lower_leaf():
    rng = k.seeded("door low")
    part = Part("DoorLow", (-DOOR, 0, 0.05))
    y0, y1, w = 0.07, 1.285, 2 * DOOR - 0.02
    with part.at((-DOOR + 0.01, 0, 0.0)):
        leaf(part, rng, y0, y1, False)
        z = (0.042, 0.066)
        part.box((0.0, w), (y1 - 0.15, y1), z, "Trim", 0.008, "z", along="x")
        part.box((0.0, w), (y0, y0 + 0.17), z, "Trim", 0.008, "z", along="x")
        part.box((0.0, 0.11), (y0 + 0.17, y1 - 0.15), z, "Trim", 0.008, "zyY", along="y")
        part.box((w - 0.11, w), (y0 + 0.17, y1 - 0.15), z, "Trim", 0.008, "zyY", along="y")
        lo, hi = (0.10, y0 + 0.16), (w - 0.10, y1 - 0.14)
        for a, b, deep in (((lo[0], lo[1]), (hi[0], hi[1]), 0.0), ((lo[0], hi[1]), (hi[0], lo[1]), 0.003)):
            part.beam((a[0], a[1], 0.053 - deep), (b[0], b[1], 0.053 - deep), 0.022, 0.10, "Trim", 0.0, skip="X")
        part.box((-0.004, w + 0.004), (y1 - 0.004, y1 + 0.012), (-0.006, 0.072), "Steel", 0.004, "", along="x")  # against chewing
        for y in (0.30, 1.02):
            strap_hinge(part, y)
        # A sliding bolt, and a kick latch at the foot
        part.box((w - 0.21, w - 0.02), (0.90, 0.98), (0.066, 0.074), "Iron", 0.0, "z")
        part.tube([(w - 0.20, 0.94, 0.085), (w + 0.075, 0.94, 0.085)], 0.011, "Steel", 5, "ab")
        part.tube([(w - 0.12, 0.94, 0.09), (w - 0.12, 0.915, 0.115)], 0.009, "Steel", 4, "b")
        part.box((w - 0.05, w + 0.06), (0.17, 0.215), (0.066, 0.082), "Iron", 0.0, "z")
    return part


def strap_hinge(part, y, z=0.066):
    part.plate([(0.0, y - 0.028), (0.30, y - 0.016), (0.355, y), (0.30, y + 0.016), (0.0, y + 0.028)], (z, z + 0.010), "Iron", back=False)
    with part.at((-0.012, y - 0.05, z + 0.004)):
        part.lathe([(0.0, 0.0), (0.017, 0.0), (0.017, 0.10), (0.0, 0.10)], "Iron", 6, 40)


def upper_leaf(turn=-171.0):
    rng = k.seeded("door top")
    part = Part("DoorTop", (-DOOR, 0, 0.066))
    y0, y1, w = SILL + 0.015, HEAD - 0.012, 2 * DOOR - 0.02
    with part.at((-DOOR, 0, 0.066), (0, turn, 0)):
        with part.at((0.01, 0, -0.066)):
            leaf(part, rng, y0, y1, True)
            for y in (y0 + 0.10, y1 - 0.20):  # ledges inside
                part.box((0.05, w - 0.05), (y, y + 0.11), (-0.024, 0.0), "Trim", 0.007, "Z", along="x")
            part.beam((0.10, y0 + 0.21, -0.011), (w - 0.10, y1 - 0.20, -0.011), 0.022, 0.09, "Trim", 0.0, skip="x")
            z = (0.042, 0.066)
            part.box((0.0, w), (y1 - 0.12, y1), z, "Trim", 0.0, "z")
            part.box((0.0, w), (y0, y0 + 0.12), z, "Trim", 0.0, "z")
            part.box((0.0, 0.11), (y0 + 0.12, y1 - 0.12), z, "Trim", 0.0, "zyY")
            part.box((w - 0.11, w), (y0 + 0.12, y1 - 0.12), z, "Trim", 0.0, "zyY")
            for y in (y0 + 0.20, y1 - 0.22):
                strap_hinge(part, y)
    return part


# ----------------------------------------------------------------------------------------------------------- tack

def halter(part, x, y, z):
    """A leather halter with brass fittings, hanging by its crown piece from an iron hook at (x, y, z)."""
    with part.at((x, y, z)):
        with part.at((0, 0, -0.045), (90, 0, 0)):
            part.lathe([(0.042, 0.0), (0.038, 0.012), (0.0, 0.012)], "Iron", 9, 40)
        part.tube([(0, 0.0, -0.04), (0, -0.012, 0.02), (0, 0.006, 0.055), (0, 0.040, 0.062)], 0.0085, "Iron", 5, "b")
        lead = "Leather"
        for s in (1, -1):
            ring = (s * 0.112, -0.405, 0.018)
            # crown piece and cheek
            part.strap([(0, 0.010, 0.030), (s * 0.030, 0.000, 0.028), (s * 0.058, -0.050, 0.020), (s * 0.088, -0.170, 0.012),
                        (s * 0.108, -0.300, 0.014), (ring[0], ring[1] + 0.018, ring[2])], 0.026, 0.006, lead, up=(s, 0.25, 0.0), ends="b",
                       tone=1.0 if s > 0 else 0.88)
            # throat latch
            part.tube([(s * 0.082, -0.145, 0.016), (s * 0.066, -0.235, 0.040), (0, -0.290, 0.052)], 0.0065, lead, 4, "")
            # nose band, front and back
            part.strap([(ring[0] - s * 0.012, ring[1] - 0.008, ring[2]), (s * 0.082, -0.475, 0.050), (0, -0.505, 0.064)], 0.026, 0.006, lead,
                       up=(0, 0.3, 1), ends="", tone=1.0)
            part.strap([(ring[0] - s * 0.014, ring[1] + 0.004, ring[2] - 0.004), (0, -0.420, -0.004)], 0.024, 0.006, lead, up=(0, 0.2, 1), ends="", tone=0.75)
            circle = [(ring[0] + c, ring[1] + d, ring[2] + 0.004) for c, d in (k.polar(0.021, 60 * i) for i in range(6))]
            part.tube(circle, 0.0045, "Brass", 4, closed=True, up=(0, 0, 1))
            part.box((s * 0.076 - 0.017, s * 0.076 + 0.017), (-0.125, -0.092), (0.012, 0.026), "Brass", 0.0, "z")
        # chin piece with its ring
        part.strap([(0, -0.290, 0.050), (0, -0.400, 0.050), (0, -0.500, 0.058)], 0.022, 0.006, lead, up=(0, 0, 1), ends="", tone=0.92)
        circle = [(c, -0.528 + d, 0.060) for c, d in (k.polar(0.022, 60 * i + 30) for i in range(6))]
        part.tube(circle, 0.0045, "Brass", 4, closed=True, up=(0, 0, 1))
        # lead shank: a leather loop with a length of chain
        part.strap([(0.012, 0.004, 0.040), (0.040, -0.10, 0.050), (0.045, -0.36, 0.060), (0.018, -0.62, 0.060), (-0.030, -0.70, 0.056),
                    (-0.060, -0.62, 0.052), (-0.050, -0.36, 0.046), (-0.020, -0.08, 0.044), (-0.006, 0.006, 0.038)], 0.017, 0.005, lead,
                   up=(0.3, 0, 1), ends="ab", tone=0.80)


def name_plate(stall):
    """The board for the horse's name: brass on walnut. Returns the blank brass as its own node."""
    x, y = 1.255, 2.02
    w, h, c = 0.385, 0.150, 0.035
    outline = [(x - w + c, y - h), (x + w - c, y - h), (x + w, y - h + c), (x + w, y + h - c), (x + w - c, y + h), (x - w + c, y + h),
               (x - w, y + h - c), (x - w, y - h + c)]
    stall.plate(outline, (0.015, 0.050), "Wood", back=False, tone=(0.62, 0.52, 0.46))
    a, b = 0.335, 0.104
    stall.box((x - a, x + a), (y - b, y + b), (0.050, 0.056), "Brass", 0.0, "z")
    for s in (1, -1):
        for t in (1, -1):
            with stall.at((x + s * (a - 0.022), y + t * (b - 0.022), 0.056), (90, 0, 0)):
                stall.lathe([(0.009, 0.0), (0.0, 0.005)], "Iron", 5, 40)
    plate = Part("Plate", (x, y, 0.058))
    plate.quad([(x - a + 0.035, y - b + 0.004, 0.058), (x + a - 0.035, y - b + 0.004, 0.058), (x + a - 0.035, y + b - 0.004, 0.058),
                (x - a + 0.035, y + b - 0.004, 0.058)], "Brass", uv=True)
    return plate


# --------------------------------------------------------------------------------------------------------- the stall

def aisle(part, x0, x1):
    """The dirt of the shedrow, raked in a herringbone that runs on from stall to stall."""
    step, bend, top = 0.24, 0.42, 0.018
    lines = [(0.05, 0.0), (AISLE / 2, bend), (AISLE + 0.30, -0.05)]
    n = round((x1 - x0) / step)
    for i in range(n):
        for half in range(2):
            a, b = x0 + step * (i + half * 0.5), x0 + step * (i + 0.5 + half * 0.5)
            tilt = 0.055 if half else -0.055
            for (za, sa), (zb, sb) in zip(lines, lines[1:]):
                n1 = Vector((tilt, 1, 0)).normalized()
                part.face([(a + sb, top, zb), (b + sb, top, zb), (b + sa, top, za), (a + sa, top, za)], "Dirt", [n1] * 4,
                          [t * (1.0 if half else 0.945) for t in (1.0, 1.0, 0.97, 0.97)])
    z = lines[-1][0]
    part.face([(x0 - 0.05, 0, z + 0.25), (x1 - 0.05, 0, z + 0.25), (x1 - 0.05, top, z), (x0 - 0.05, top, z)], "Dirt")


def barn_stall():
    rng = k.seeded("barn_stall")
    stall = Part("BarnStall")
    edge = DOOR + 0.12
    # The front wall
    for x0, x1 in ((-HALF + 0.08, -edge), (edge, HALF - 0.08)):
        stall.box((x0, x1), (0, 0.24), (0, 0.05), "Stone", 0.012, "xXyz", k.vary(rng, 0.08, 0.02), along="x")
        siding(stall, rng, x0, x1, 0.24, HEADER[0])
    for s, skip in ((-1, "x"), (1, "X")):
        a, b = sorted((s * HALF, s * (HALF - 0.08)))
        stall.box((a, b), (0, HEADER[0]), (0, 0.06), "Trim", 0.0, skip + "zyY")
        a, b = sorted((s * DOOR, s * edge))
        stall.box((a, b), (0, HEAD), (0, 0.055), "Trim", 0.010, "zyY", along="y")
        stall._facing([(s * DOOR, 0, 0.0), (s * DOOR, 0, -0.14), (s * DOOR, HEAD, -0.14), (s * DOOR, HEAD, 0.0)], "Trim", None, Vector((-s, 0, 0)), 0.8)
    stall.box((-edge - 0.04, edge + 0.04), (HEAD, HEAD + 0.13), (0, 0.065), "Trim", 0.010, "z", along="x")
    stall.box((-edge - 0.07, edge + 0.07), (HEAD + 0.13, HEAD + 0.165), (0, 0.105), "Trim", 0.0, "z")
    stall.face([(-DOOR, HEAD, 0.0), (-DOOR, HEAD, -0.14), (DOOR, HEAD, -0.14), (DOOR, HEAD, 0.0)], "Trim", tone=0.7)
    siding(stall, rng, -edge - 0.05, edge + 0.05, HEAD + 0.165, HEADER[0], board=0.1, joint=False)
    stall.box((-HALF, HALF), HEADER, (-0.02, 0.09), "Trim", 0.018, "xXz", along="x")
    for i in range(12):  # upright boards from the beam to the roof
        a, b = -HALF + 0.3 * i, -HALF + 0.3 * (i + 1)
        stall.face([(a, HEADER[1], 0.0), (b, HEADER[1], 0.0), (b, deck(0), 0.0), (a, deck(0), 0.0)], "Siding", tone=k.vary(rng, 0.16, 0.03, 0.92))
    # Roof, rafters, the outer beam and its posts
    roof(stall, rng, -HALF, HALF)
    for i in range(6):
        rafter(stall, -1.5 + 0.6 * i, rng.uniform(0.86, 1.0))
    stall.box((-HALF, HALF), BEAM, (AISLE - 0.075, AISLE + 0.075), "Trim", 0.018, "xX", along="x")
    hook = [(LANTERN + a, BEAM[0] + b, AISLE) for a, b in ((0.0, 0.01), (0.0, -0.045), (0.018, -0.068), (0.044, -0.062), (0.050, -0.035))]
    stall.tube(hook, 0.007, "Iron", 4)
    post(stall, -HALF, 1)
    post(stall, HALF, -1)
    aisle(stall, -HALF, HALF)
    # Inside
    for i in range(7):
        a, b = 2.96 * i / 7, 2.96 * (i + 1) / 7
        for s in (1, -1):
            x = s * (HALF - 0.05)
            stall._facing([(x, a, -0.14), (x, a, DEPTH), (x, b, DEPTH), (x, b, -0.14)], "Siding", None, Vector((-s, 0, 0)),
                          k.vary(rng, 0.16, 0.03, 0.72))
        stall.face([(-HALF, a, DEPTH), (HALF, a, DEPTH), (HALF, b, DEPTH), (-HALF, b, DEPTH)], "Siding", tone=k.vary(rng, 0.16, 0.03, 0.62))
    stall.face([(-HALF, 2.96, -0.14), (-HALF, 2.96, DEPTH), (HALF, 2.96, DEPTH), (HALF, 2.96, -0.14)], "Wood", tone=0.45)
    bump = [[rng.uniform(0.02, 0.10) for _ in range(6)] for _ in range(6)]
    stall.grid(lambda u, v: (-1.75 + 3.5 * u, bump[round(u * 5)][round(v * 5)], -0.14 + (DEPTH + 0.14) * v), 5, 5, "Straw",
               tone=lambda u, v: 0.62 + 2.6 * bump[round(u * 5)][round(v * 5)])
    # The back of the building, seen only from behind
    for i in range(6):
        a, b = HALF - 0.6 * i, HALF - 0.6 * (i + 1)
        stall.face([(a, 0, BACK_WALL), (b, 0, BACK_WALL), (b, deck(BACK_WALL), BACK_WALL), (a, deck(BACK_WALL), BACK_WALL)], "Siding",
                   tone=k.vary(rng, 0.18, 0.03))
    plate = name_plate(stall)
    halter(stall, 1.255, 1.70, 0.045)
    low, top = lower_leaf(), upper_leaf()
    parts = [stall, low, top, plate]
    k.shade_by_occlusion(parts, 0.9, tile=2 * HALF, reach=1.5)
    k.write("barn_stall", parts, 3000)


# ----------------------------------------------------------------------------------------------------------- the end

def weathervane(part, x, y, z):
    """A trotting horse over an arrow, cut from sheet iron, on a rod with a brass ball. Returns the vane, a node of its
    own that turns on the rod."""
    horse = [(-0.50, 0.02), (-0.42, 0.00), (-0.34, 0.19), (-0.23, 0.29), (-0.17, 0.17), (-0.25, 0.04), (-0.16, 0.02), (-0.07, 0.19),
             (-0.03, 0.32), (0.10, 0.30), (0.19, 0.28), (0.17, 0.12), (0.12, 0.01), (0.21, 0.00), (0.25, 0.14), (0.28, 0.27),
             (0.43, 0.25), (0.40, 0.11), (0.48, 0.10), (0.54, 0.29), (0.40, 0.38), (0.38, 0.47), (0.45, 0.62), (0.54, 0.60),
             (0.65, 0.52), (0.71, 0.56), (0.68, 0.65), (0.58, 0.80), (0.55, 0.90), (0.50, 0.83), (0.37, 0.76), (0.20, 0.62),
             (0.00, 0.58), (-0.20, 0.62), (-0.34, 0.57), (-0.46, 0.61), (-0.61, 0.48), (-0.67, 0.28), (-0.55, 0.41), (-0.42, 0.45),
             (-0.39, 0.38), (-0.42, 0.27), (-0.48, 0.21)]
    with part.at((x, y, z)):
        part.lathe([(0.018, 0.0), (0.014, 0.46)], "Iron", 5, 60)
        part.ball((0, 0.22, 0), 0.05, "Brass", 7, 4)
    vane = Part("Vane", (x, y + 0.42, z))
    with vane.at((x, y + 0.42, z), scale=(0.95, 0.95, 0.95)):
        vane.box((-0.62, 0.66), (-0.012, 0.012), (-0.008, 0.008), "Iron", 0.0, "")
        vane.plate([(0.64, -0.075), (0.86, 0.0), (0.64, 0.075)], (-0.008, 0.008), "Iron")
        vane.plate([(-0.80, -0.085), (-0.56, -0.02), (-0.56, 0.02), (-0.80, 0.085), (-0.72, 0.0)], (-0.008, 0.008), "Iron")
        vane.plate(horse, (-0.009, 0.009), "Iron")
    return vane


def barn_end():
    rng = k.seeded("barn_end")
    end = Part("BarnEnd")
    x, over = 0.10, 0.62

    def front(h):  # where the roof comes down to height h, before and behind the ridge
        return min(0.0, AISLE - (h - BEAM[1] - 0.13) / PITCH)

    def back(h):
        return max(BACK_WALL, 2 * RIDGE - (AISLE - (h - BEAM[1] - 0.13) / PITCH))

    # Boards across the gable end. Seen from +x, -z is to the right.
    top = deck(RIDGE)
    n = round((top - 0.24) / 0.2)
    with end.at((x, 0, 0), (0, 90, 0)):  # local x runs towards -z, local z outwards
        end.box((-0.06, -BACK_WALL + 0.06), (0, 0.24), (0, 0.05), "Stone", 0.012, "yz", along="x")
        for i in range(n):
            a, b = k.lerp(0.24, top, i / n), k.lerp(0.24, top, (i + 1) / n)
            l0, l1, r0, r1 = -front(a), -front(b), -back(a), -back(b)
            cuts = [0.0, 1.0] if r0 - l0 < 2 else [0.0, rng.uniform(0.2, 0.45), rng.uniform(0.6, 0.85), 1.0]
            for u, v in zip(cuts, cuts[1:]):
                shade = k.vary(rng, 0.20, 0.035)
                end.face([(k.lerp(l0, r0, u), a, 0.024), (k.lerp(l0, r0, v), a, 0.024), (k.lerp(l1, r1, v), b, 0.004), (k.lerp(l1, r1, u), b, 0.004)],
                         "Siding", tone=[k.times(shade, 0.90)] * 2 + [k.times(shade, 0.97)] * 2)
            end.face([(l0, a, 0), (r0, a, 0), (r0, a, 0.024), (l0, a, 0.024)], "Siding", tone=0.45)
        for a, b in ((-0.02, 0.12), (-BACK_WALL - 0.12, -BACK_WALL + 0.02)):  # corner boards
            end.box((a, b), (0.24, deck(0) - 0.05), (0.0, 0.05), "Trim", 0.0, "zyY")
        # A fan-shaped louvre in the gable, and two shuttered windows of the end stalls
        m, y = -RIDGE, 3.86
        end.plate(k.arc(m, y, 0.62, 0.62, 0, 180, 10), (0.0, 0.035), "Seat", back=False, tone=0.8)
        end.ribbon(k.arc(m, y, 0.60, 0.60, 0, 180, 10), k.arc(m, y, 0.72, 0.72, 0, 180, 10), (0.0, 0.07), "Trim", back=False)
        end.box((m - 0.78, m + 0.78), (y - 0.10, y), (0.0, 0.09), "Trim", 0.0, "z")
        for t in range(1, 6):
            c, d = k.polar(1.0, 30 * t)
            end.beam((m + 0.16 * c, y + 0.16 * d, 0.045), (m + 0.62 * c, y + 0.62 * d, 0.045), 0.02, 0.035, "Trim", 0.0)
        end.plate(k.arc(m, y, 0.17, 0.17, 0, 180, 6), (0.035, 0.06), "Trim", back=False)
        for m in (1.8, 5.4):
            y0, y1, w = 1.45, 2.25, 0.42
            end.face([(m - w, y0, 0.026), (m + w, y0, 0.026), (m + w, y1, 0.026), (m - w, y1, 0.026)], "Iron", tone=0.45)
            for u, v, p, q in ((m - w - 0.09, m + w + 0.09, y1, y1 + 0.10), (m - w - 0.12, m + w + 0.12, y0 - 0.08, y0),
                               (m - w - 0.09, m - w, y0, y1), (m + w, m + w + 0.09, y0, y1)):
                end.box((u, v), (p, q), (0.0, 0.065), "Trim", 0.0, "z")
            for t in range(1, 5):  # bars
                u = m - w + 2 * w * t / 5
                end.box((u - 0.012, u + 0.012), (y0, y1), (0.028, 0.052), "Steel", 0.0, "yYz")
            for s in (1, -1):  # shutters, hooked back
                a, b = sorted((m + s * (w + 0.11), m + s * (w + 0.11 + 0.42)))
                end.box((a, b), (y0 - 0.02, y1 + 0.04), (0.03, 0.062), "Door", 0.0, "z")
                for q in (y0 + 0.04, y1 - 0.12):
                    end.box((a + 0.02, b - 0.02), (q, q + 0.09), (0.062, 0.080), "Trim", 0.0, "z")
    end.face([(0.0, HEADER[1], 0.0), (x, HEADER[1], 0.0), (x, deck(0), 0.0), (0.0, deck(0), 0.0)], "Siding", tone=0.9)
    end.box((0.0, x + 0.05), (0, HEADER[0]), (-0.02, 0.06), "Trim", 0.0, "xyY")
    end.box((0.0, x + 0.06), HEADER, (-0.02, 0.09), "Trim", 0.0, "x")
    end.box((0.0, x + 0.05), (0.24, deck(0) - 0.05), (BACK_WALL - 0.05, BACK_WALL + 0.02), "Trim", 0.0, "xyYZ")     # rear corner board
    end.box((0.0, x + 0.05), (0, 0.24), (BACK_WALL - 0.05, BACK_WALL + 0.02), "Stone", 0.0, "xyZ")
    # Over the aisle: the last post, a tie beam to the wall, and boards from there to the roof
    post(end, 0, 1, braces=False)
    end.box((0.0, 0.16), BEAM, (AISLE - 0.075, AISLE + 0.075), "Trim", 0.018, "x", along="x")
    end.box((0.0, 0.10), BEAM, (0.06, AISLE - 0.07), "Trim", 0.0, "zZ")
    reach = 0.66
    with end.at((0.05, 0, AISLE - 0.085), (0, 90, 0)):
        inner = [(reach - c, BEAM[0] - reach + s) for c, s in (k.polar(reach, t) for t in (0, 30, 60, 90))]
        outer = [(reach - c, BEAM[0] - reach + s) for c, s in (k.polar(reach - 0.10, t) for t in (0, 30, 60, 90))]
        end.ribbon(outer, inner, (-0.035, 0.035), "Trim", crease=80, ends="ab")
    m = 10
    for i in range(m):
        a, b = AISLE * i / m, AISLE * (i + 1) / m
        shade = k.vary(rng, 0.16, 0.03)
        end.face([(0.055, BEAM[1], b), (0.055, BEAM[1], a), (0.055, deck(a), a), (0.055, deck(b), b)], "Siding", tone=shade)
        end.face([(0.045, BEAM[1], a), (0.045, BEAM[1], b), (0.045, deck(b), b), (0.045, deck(a), a)], "Siding", tone=k.times(shade, 0.8))
    end.face([(0.045, BEAM[1], AISLE), (0.055, BEAM[1], AISLE), (0.055, deck(AISLE), AISLE), (0.045, deck(AISLE), AISLE)], "Siding", tone=0.8)
    aisle(end, 0.0, 0.48)
    # The roof runs out over the gable, on short outriggers, to a barge board
    roof(end, rng, 0.0, over, ends="X")
    end.face([(x - 0.02, deck(0), 0.0), (x - 0.02, top, RIDGE), (over, top, RIDGE), (over, deck(0), 0.0)], "Wood", tone=(1.05, 1.01, 0.94))
    for z in (EAVE - 0.55, 1.0, -1.3, RIDGE, -5.6, BACK_EAVE + 0.4):
        y = deck(z) - 0.005
        end.box((0.05, over), (y - 0.13, y), (z - 0.05, z + 0.05), "Wood", 0.0, "xXY")
    for a, b in (((EAVE + 0.05), RIDGE - 0.03), ((BACK_EAVE - 0.05), RIDGE + 0.03)):
        end.beam((over + 0.02, deck(a) - 0.015, a), (over + 0.02, deck(b if b <= RIDGE else 2 * RIDGE - b) - 0.015, b), 0.05, 0.275, "Trim", 0.0, "a")
    with end.at((over + 0.02, top - 0.42, RIDGE), (0, 90, 0)):
        end.lathe([(0.0, -0.10), (0.035, 0.0), (0.05, 0.12), (0.035, 0.24), (0.035, 0.62), (0.075, 0.70), (0.075, 0.78), (0.0, 0.98)], "Trim", 7, 50)
    # A ventilator on the ridge over the last stall
    tip = k.cupola(end, rng, (-HALF, top + 0.05, RIDGE), 0.44, 0.24, along="x")
    vane = weathervane(end, -HALF, tip - 0.02, RIDGE)
    k.shade_by_occlusion([end, vane], 0.9, reach=1.5)
    k.write("barn_end", [end, vane], 2600)


# ------------------------------------------------------------------------------------------------------------ props

def hay_bale():
    """A small square bale: a row of flakes held by two lengths of twine."""
    rng = k.seeded("hay_bale")
    bale = Part("HayBale")
    length, high, deep, flakes = 0.95, 0.37, 0.46, 10
    outline = [(-0.47, 0.0), (0.47, 0.0), (0.505, 0.07), (0.515, 0.5), (0.50, 0.93), (0.45, 1.0), (0.0, 1.02), (-0.45, 1.0),
               (-0.50, 0.93), (-0.515, 0.5), (-0.505, 0.07)]
    m = len(outline)
    cuts = [0.0]
    for i in range(flakes):
        cuts.append(cuts[-1] + rng.uniform(0.7, 1.35))
    cuts = [length * (c / cuts[-1] - 0.5) for c in cuts]
    rows = []
    for i, (a, b) in enumerate(zip(cuts, cuts[1:])):
        shade = k.vary(rng, 0.11, 0.018)
        for x, s, t in ((a, 0.975 if i else 0.93, 0.66), (k.lerp(a, b, 0.22), rng.uniform(0.99, 1.02), 1.0), (k.lerp(a, b, 0.85), rng.uniform(0.985, 1.015), 0.95)):
            rows.append(([Vector((x + rng.uniform(-0.006, 0.006), high / 2 + (v - 0.5) * high * s * (1 if v else 1.0), u * deep * s + rng.uniform(-0.005, 0.005)))
                          for u, v in outline], [k.times(shade, t * rng.uniform(0.82, 1.04)) for _ in outline]))
    rows.append(([Vector((length / 2, high / 2 + (v - 0.5) * high * 0.93, u * deep * 0.93)) for u, v in outline], [(0.66, 0.66, 0.66)] * m))
    for row, _ in rows:
        for q in row[:2]:
            q.y = 0.0
    last = len(rows) - 1
    bale.grid(lambda u, v: rows[round(u * last)][0][round(v * m) % m], last, m, "Straw", tone=lambda u, v: rows[round(u * last)][1][round(v * m) % m])
    for row, way in ((rows[0][0], -1), (rows[-1][0], 1)):  # the cut ends
        heart = sum(row, Vector((0, 0, 0))) / m + Vector((0.015 * way, 0, 0))
        for j in range(m):
            bale._facing([row[j], row[(j + 1) % m], heart], "Straw", None, Vector((way, 0, 0)), k.vary(rng, 0.24, 0.04, 0.90))
    for z in (-0.115, 0.115):
        a, y = length / 2 + 0.004, high + 0.004
        loop = [(-a, 0.012, z), (-a, y - 0.035, z), (-a + 0.035, y, z), (0, y + 0.006, z), (a - 0.035, y, z), (a, y - 0.035, z), (a, 0.012, z)]
        bale.tube(loop, 0.0055, "Leather", 3, spin=90)
    for i in range(21):  # loose stalks, thin blades seen from both sides
        way = rng.choice((-1, 1))
        y = rng.choice((high, high, rng.uniform(0.03, high)))
        a = Vector((rng.uniform(-0.46, 0.46), y - 0.012, way * deep * 0.49))
        d = Vector((rng.uniform(-0.8, 0.8), rng.uniform(-0.25, 0.45), way * rng.uniform(0.25, 0.9))).normalized() * rng.uniform(0.06, 0.12)
        side = d.cross(Vector((0, 1, 0.3))).normalized() * 0.0045
        tone = k.vary(rng, 0.16, 0.03, 0.95)
        n = Vector((0, 0.7, way)).normalized()
        for face in (n, -n):
            bale._facing([a - side, a + side, a + d], "Straw", [n] * 3, face, tone)
    k.shade_by_occlusion([bale], 0.7, reach=0.5)
    k.write("hay_bale", [bale], 800)


def bucket():
    """A painted wooden stable bucket with brass hoops, its handle lying to one side."""
    rng = k.seeded("bucket")
    b = Part("Bucket")
    n = 14

    def radius(y):
        return k.lerp(0.130, 0.165, y / 0.30)

    for i in range(n):  # staves
        a0, a1 = 360 * i / n, 360 * (i + 1) / n
        tone = k.vary(rng, 0.14, 0.02)
        (c0, s0), (c1, s1) = k.polar(1, a0), k.polar(1, a1)
        r0, r1 = radius(0.0), radius(0.30)
        b.face([(c1 * r0, 0, s1 * r0), (c0 * r0, 0, s0 * r0), (c0 * r1, 0.30, s0 * r1), (c1 * r1, 0.30, s1 * r1)], "Door", tone=tone)
        q0, q1 = r0 - 0.012, r1 - 0.016
        b.face([(c0 * r1, 0.30, s0 * r1), (c0 * q1, 0.30, s0 * q1), (c1 * q1, 0.30, s1 * q1), (c1 * r1, 0.30, s1 * r1)], "Door", tone=1.0)
        b.face([(c0 * q0, 0.03, s0 * q0), (c1 * q0, 0.03, s1 * q0), (c1 * q1, 0.30, s1 * q1), (c0 * q1, 0.30, s0 * q1)], "Trim", tone=[0.5, 0.5, 0.85, 0.85])
    b.lathe([(0.121, 0.03), (0.0, 0.03)], "Trim", n, tone=0.45)
    for y in (0.055, 0.235):
        b.lathe([(radius(y) + 0.001, y), (radius(y) + 0.005, y + 0.003), (radius(y + 0.028) + 0.005, y + 0.025), (radius(y + 0.028) + 0.001, y + 0.028)], "Brass", n, 60)
    for s in (1, -1):
        b.box((s * 0.168 - 0.010, s * 0.168 + 0.010), (0.255, 0.325), (-0.020, 0.020), "Steel", 0.0, "y")
    lean_back = 62
    path = []
    for i in range(9):
        c, s = k.polar(0.170, 180 * i / 8)
        t = math.radians(lean_back)
        path.append((c, 0.305 + s * math.cos(t), s * math.sin(t)))
    b.tube(path, 0.0055, "Steel", 5, "ab")
    b.tube(path[3:6], 0.013, "Wood", 6, "ab")
    k.shade_by_occlusion([b], 0.8, reach=0.35)
    k.write("bucket", [b], 800)


def lantern():
    """A hurricane lantern. It stands on its base; the top of its raised handle, 0.46 m up, goes on a hook."""
    l = Part("Lantern")
    l.lathe([(0.080, 0.0), (0.088, 0.008), (0.088, 0.045), (0.076, 0.060), (0.040, 0.072), (0.036, 0.092), (0.048, 0.100), (0.044, 0.110), (0.0, 0.110)], "Brass", 11, 40)
    l.lathe([(0.040, 0.108), (0.060, 0.150), (0.063, 0.180), (0.054, 0.225), (0.040, 0.255)], "Glass", 10, 60)
    l.lathe([(0.0, 0.118), (0.013, 0.132), (0.015, 0.150), (0.007, 0.178), (0.0, 0.200)], "Flame", 6, 80)
    l.lathe([(0.048, 0.250), (0.050, 0.262), (0.034, 0.275), (0.034, 0.300), (0.060, 0.306), (0.062, 0.314), (0.030, 0.338), (0.012, 0.350), (0.0, 0.352)], "Brass", 10, 40)
    for s in (1, -1):  # the air tubes at the sides, which are also the frame
        l.tube([(s * 0.070, 0.050, 0), (s * 0.096, 0.080, 0), (s * 0.098, 0.180, 0), (s * 0.094, 0.270, 0), (s * 0.066, 0.312, 0), (s * 0.030, 0.318, 0)], 0.0085, "Brass", 6)
        ring = [(c * 0.070, 0.155 + (0.045 if s > 0 else 0.0), d * 0.070) for c, d in (k.polar(1, 45 * i) for i in range(8))]
        l.tube(ring, 0.003, "Brass", 3, closed=True)
        l.box((s * 0.097 - 0.006, s * 0.097 + 0.006), (0.262, 0.286), (-0.010, 0.010), "Brass", 0.0, "")
    bail = [(0.100 * c, 0.275 + 0.185 * max(0.0, s) ** 0.8, 0.0) for c, s in (k.polar(1, 180 * i / 10) for i in range(11))]
    l.tube(bail, 0.004, "Steel", 5, "ab")
    k.shade_by_occlusion([l], 0.6, reach=0.15)
    k.write("lantern", [l], 800)


def saddle_rack():
    """A trestle with a folded cloth and a light exercise saddle, its front towards +x."""
    rng = k.seeded("saddle_rack")
    rack = Part("SaddleRack")
    top = 0.96
    for x in (-0.38, 0.38):
        for s in (1, -1):
            rack.beam((x, 0.0, s * 0.30), (x, top - 0.02, s * 0.045), 0.045, 0.075, "Wood", 0.0, up=(1, 0, 0), tone=k.vary(rng, 0.12, 0.02))
        rack.box((x - 0.018, x + 0.018), (0.30, 0.37), (-0.225, 0.225), "Wood", 0.0, "zZ", 0.9)
    rack.box((-0.36, 0.36), (0.31, 0.36), (-0.03, 0.03), "Wood", 0.0, "xX", 0.85)
    rack.tube([(-0.50, top, 0), (0.50, top, 0)], 0.062, "Wood", 8, "ab", spin=22.5)

    def drape(x0, x1, drop, lift, cells, mat, tone, corner=0.05, flare=0.30, swell=0.0):
        """Something that hangs over the rail to both sides."""
        half = 0.5 * math.pi * (0.062 + lift)

        def spot(u, v):
            w = (v - 0.5) * 2 * (half + drop)
            side = 1 if w >= 0 else -1
            down = max(0.0, abs(w) - half)
            pull = corner * k.smooth((down / drop - 0.72) / 0.28)
            x = k.lerp(x0 + pull, x1 - pull, u)
            r = 0.062 + lift
            if abs(w) < half:
                a = w / half * math.pi / 2
                return x, top + r * math.cos(a), r * math.sin(a)
            return x, top - down * math.cos(flare), side * (r + down * math.sin(flare) + swell * math.sin(math.pi * u) * down)

        rack.grid(lambda u, v: spot(u, 1 - v), cells[0], cells[1], mat, tone=tone)
        rack.grid(lambda u, v: Vector(spot(u, 1 - v)) * 1.0 + Vector((0, -0.004, 0)), 1, 8, mat, tone=0.6, flip=True, sheet=rack.new_sheet())

    drape(-0.36, 0.34, 0.33, 0.012, (4, 10), "Cloth", lambda u, v: k.times((1, 1, 1), 1.0 if 0.09 < v < 0.91 and 0.1 < u < 0.9 else 0.80))
    # Seat and panels in one skin: (x, height over the rail, half width) from the back of the cantle to the pommel
    line = [(-0.205, 0.022, 0.092), (-0.258, 0.108, 0.104), (-0.236, 0.130, 0.140), (-0.165, 0.103, 0.148), (-0.070, 0.080, 0.112),
            (0.030, 0.078, 0.078), (0.110, 0.094, 0.070), (0.168, 0.122, 0.072), (0.204, 0.108, 0.062), (0.196, 0.022, 0.060)]
    last = len(line) - 1

    def seat(u, v):
        x, h, w = line[round(u * last)]
        j = round((v - 0.5) * 8)
        side, j = (1 if j < 0 else -1), abs(j)
        across, down = ((0.0, 0.0), (0.62 * w, 0.014), (w, 0.050), (w * 0.93, 0.074), (0.080, 9))[j]
        return x, max(0.004, h - down) + top, side * across

    rack.grid(seat, last, 8, "Leather", tone=lambda u, v: (1.18, 1.10, 1.0, 0.60, 0.42)[abs(round((v - 0.5) * 8))])
    for s in (1, -1):
        def flap(u, v, lift=0.0):
            """A forward-cut flap hanging from under the seat; v goes down."""
            x0, x1 = [(-0.075, 0.150), (-0.085, 0.196), (-0.066, 0.238), (-0.026, 0.262), (0.022, 0.252), (0.066, 0.212)][round(v * 5)]
            drop = 0.41 * v
            return k.lerp(x0, x1, u), top + 0.036 - drop * 0.95, s * (0.080 + drop * 0.345 + lift + 0.016 * math.sin(math.pi * u))
        rack.grid(lambda u, v: flap(u, 1 - v), 3, 5, "Leather", flip=s < 0, tone=lambda u, v: k.lerp(1.0, 0.74, k.smooth((v - 0.6) / 0.4)))
        rim = [flap(0, j / 5, 0.003) for j in range(1, 6)] + [flap(q / 3, 1, 0.003) for q in (1, 2)] + [flap(1, 1 - j / 5, 0.003) for j in range(5)]
        rack.tube(rim, 0.0065, "Leather", 3, tone=0.55)
        rack.tube([flap(0.88, v, 0.010) for v in (0.2, 0.4, 0.6, 0.8)], 0.017, "Leather", 4, "ab", tone=1.12, scales=(0.6, 1.0, 1.0, 0.6))   # knee roll

        def out(y, lift=0.020):
            return s * (0.080 + (top + 0.036 - y) / 0.95 * 0.345 + lift)
        x = 0.052   # the stirrup iron run up its leather
        rack.strap([(x, y, out(y, 0.022)) for y in (top + 0.02, top - 0.10, top - 0.215)], 0.024, 0.006, "Leather", up=(0, 0.35, s), tone=1.2)
        iron = [(x + a, top - 0.090 + b, out(top - 0.090 + b, 0.034)) for a, b in ((-0.052, -0.058), (0.052, -0.058), (0.055, -0.018), (0.032, 0.034), (0.0, 0.052), (-0.032, 0.034), (-0.055, -0.018))]
        rack.tube(iron, 0.0065, "Steel", 4, closed=True, up=(0, 0, 1))
    k.shade_by_occlusion([rack], 0.8, reach=0.5)
    k.write("saddle_rack", [rack], 800)


def wheelbarrow():
    """A wooden stable barrow, its wheel towards +x and its handles towards -x."""
    rng = k.seeded("wheelbarrow")
    b = Part("Wheelbarrow")
    axle, r = Vector((0.66, 0.24, 0.0)), 0.24
    for s in (1, -1):  # shafts, legs
        b.beam((-0.80, 0.60, s * 0.27), (0.70, 0.25, s * 0.085), 0.045, 0.060, "Wood", 0.0, "ab", tone=k.vary(rng, 0.10, 0.02))
        b.tube([(-0.92, 0.628, s * 0.285), (-0.78, 0.596, s * 0.268)], 0.021, "Wood", 6, "ab", tone=0.85)
        b.beam((-0.26, 0.45, s * 0.215), (-0.33, 0.0, s * 0.250), 0.045, 0.055, "Wood", 0.0, "b", up=(1, 0, 0), tone=0.9)
        b.beam((-0.30, 0.24, s * 0.235), (0.02, 0.40, s * 0.180), 0.016, 0.026, "Iron", 0.0)
        b.box((axle.x - 0.035, axle.x + 0.035), (0.205, 0.275), (s * 0.095 - 0.012, s * 0.095 + 0.012), "Iron", 0.0, "")
    # Tray: floor and flared sides, each a board with thickness
    lo = [(-0.42, 0.500), (0.34, 0.345)]                                   # floor line, (x, y) at the back and front
    f = [Vector((lo[0][0], lo[0][1], -0.22)), Vector((lo[0][0], lo[0][1], 0.22)), Vector((lo[1][0], lo[1][1], 0.15)), Vector((lo[1][0], lo[1][1], -0.15))]
    u = [Vector((-0.52, 0.775, -0.36)), Vector((-0.52, 0.775, 0.36)), Vector((0.52, 0.700, 0.27)), Vector((0.52, 0.700, -0.27))]
    heart = sum(f + u, Vector((0, 0, 0))) / 8
    b._facing(f, "Door", None, Vector((0, 1, 0)), 0.6)
    b._facing([p - Vector((0, 0.02, 0)) for p in f], "Door", None, Vector((0, -1, 0)), 0.7)
    for i in range(4):
        j = (i + 1) % 4
        middle = (f[i] + f[j] + u[i] + u[j]) / 4
        out = Vector((middle.x - heart.x, 0, middle.z - heart.z))
        out = out.normalized() * 0.011
        for way, tone in ((1, None), (-1, 0.62)):
            for t0, t1 in ((0.0, 0.5), (0.5, 1.0)):  # two boards high
                q = [f[i].lerp(u[i], t0) + out * way, f[j].lerp(u[j], t0) + out * way, f[j].lerp(u[j], t1) + out * way, f[i].lerp(u[i], t1) + out * way]
                b._facing(q, "Door", None, out * way, tone or k.vary(rng, 0.14, 0.02))
        b._facing([u[i] + out, u[j] + out, u[j] - out, u[i] - out], "Door", None, Vector((0, 1, 0)), 1.0)
        b.beam(f[i] + (f[i] - heart) * 0.02, u[i] + (u[i] - heart) * 0.02, 0.028, 0.028, "Iron", 0.0, "b")
    # Straw left in it
    heap = [[(0.50 + 0.16 * math.sin(math.pi * p / 4) * math.sin(math.pi * q / 3) + rng.uniform(-0.02, 0.02)) for q in range(4)] for p in range(5)]
    b.grid(lambda a, c: (k.lerp(-0.45, 0.40, a), heap[round(a * 4)][round(c * 3)] + 0.10 - 0.06 * a, k.lerp(0.255, -0.255, c) * (1 - 0.24 * a)), 4, 3, "Straw",
           tone=lambda a, c: 0.78 + 0.9 * (heap[round(a * 4)][round(c * 3)] - 0.5))
    # Wheel
    with b.at(axle, (90, 0, 0)):  # local y is now the axle
        n = 14
        b.lathe([(r - 0.045, -0.020), (r, -0.022), (r, 0.022), (r - 0.045, 0.020), (r - 0.045, -0.020)], "StripeA", n, 40)
        b.lathe([(r, -0.024), (r + 0.010, -0.024), (r + 0.010, 0.024), (r, 0.024)], "Steel", n, 40)
        b.lathe([(0.0, -0.060), (0.034, -0.060), (0.044, 0.0), (0.034, 0.060), (0.0, 0.060)], "StripeA", 8, 40)
        b.tube([(0, -0.12, 0), (0, 0.12, 0)], 0.012, "Steel", 5, "ab", up=(1, 0, 0))
        for i in range(7):
            c, d = k.polar(1.0, 360 * i / 7)
            b.beam((c * 0.03, 0, d * 0.03), (c * (r - 0.03), 0, d * (r - 0.03)), 0.026, 0.026, "StripeA", 0.0, up=(0, 1, 0))
    k.shade_by_occlusion([b], 0.8, reach=0.6)
    k.write("wheelbarrow", [b], 800)


MODELS = {"barn_stall": barn_stall, "barn_end": barn_end, "hay_bale": hay_bale, "bucket": bucket, "lantern": lantern,
          "saddle_rack": saddle_rack, "wheelbarrow": wheelbarrow}

if __name__ == "__main__":
    k.run(MODELS)
