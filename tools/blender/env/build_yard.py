"""The stable yard, as it is seen from the lawn before it (Blender 4.0).

blender --background --factory-startup --python tools/blender/env/build_yard.py [-- yard_stall_a trough ...]
Axes and shapes: see envkit.py. z = 0 is the wall with the doors, the lawn lies in front of it (+z).

`yard_stall_*` is one stall front, `WIDE` metres wide with its x = 0 in the middle of the doorway, a plain board over it on
which the game hangs the name, and the roof. `a` has a basket of flowers on its right post, `b` a lantern. `yard_door` hangs
in it: `DoorLow` is the lower half, shut, and turns about its left edge; two shutters stand in place of the upper half,
folded back, and `ShutterL` and `ShutterR` turn about the edges of the doorway (172 and -172 degrees shut them). `yard_end`
closes the row on the right, mirrored on the left. `yard_loft` stands on the roof in the middle and carries the barn's name.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import envkit as k
import foliage
from build_barn import lower_leaf, siding, weathervane
from build_stands import lantern
from envkit import Part, Vector, courses, lean

WIDE = 2.4
HALF = WIDE / 2
DOOR, SILL, HEAD = 0.60, 1.30, 2.40   # half the width of the opening, and the open upper half of the door
FASCIA = (2.52, 3.34)                 # the board for the name
EAVE, EAVE_Y = 0.62, 3.40             # where the roof ends in front
RIDGE, PITCH = -3.1, 0.44
DEEP = -3.3                           # the back of the stall
BLOOMS = ["#FFFFFF", "#F1EAEA", "#DDD2D2", "#FFFFFF", "#EFE2C8"]


def top(z):
    """Height of the roof over z."""
    return EAVE_Y + (EAVE - (z if z > RIDGE else 2 * RIDGE - z)) * PITCH


def finish(name, parts, budget, tile=0.0, reach=1.5, strength=0.92):
    k.shade_by_occlusion(parts, strength, tile=tile, reach=reach)
    k.write(name, parts, budget)


# ---------------------------------------------------------------------------------------------------------- the row

def roof(part, rng, x0, x1, back=True):
    length = math.hypot(EAVE - RIDGE, (EAVE - RIDGE) * PITCH)
    with part.at((0, top(EAVE) + 0.05, EAVE), (lean(PITCH), 0, 0)):
        courses(part, rng, length, lambda v: x0, lambda v: x1, 9, 0.6, 0.040)
    if back:
        with part.at((0, top(EAVE) + 0.05, 2 * RIDGE - EAVE), (lean(PITCH), 180, 0)):
            courses(part, rng, length, lambda v: -x1, lambda v: -x0, 3, 1.2, 0.040)
    part.box((x0, x1), (EAVE_Y - 0.12, EAVE_Y + 0.06), (EAVE - 0.03, EAVE + 0.03), "Trim", 0.0, "xX")
    part.face([(x0, EAVE_Y - 0.02, EAVE - 0.03), (x0, EAVE_Y + 0.10, 0.0), (x1, EAVE_Y + 0.10, 0.0), (x1, EAVE_Y - 0.02, EAVE - 0.03)], "Wood", tone=0.8)
    y = top(RIDGE) + 0.05
    part.box((x0, x1), (y - 0.02, y + 0.09), (RIDGE - 0.10, RIDGE + 0.10), "Trim", 0.03, "xXy", along="x")


def pilaster(part, x, side):
    """Half of the post between two stalls."""
    a, b = sorted((x, x - side * 0.09))
    skip = "X" if side > 0 else "x"
    part.box((a, b), (0, 0.22), (0, 0.13), "Stone", 0.0, skip + "zy")
    part.box((a, b), (0.22, FASCIA[1]), (0, 0.10), "Trim", 0.0, skip + "zyY")
    a, b = sorted((x, x - side * 0.13))
    part.box((a, b), (FASCIA[0] - 0.14, FASCIA[0] - 0.05), (0, 0.17), "Trim", 0.0, skip + "z")


def shutter(name, rng, s):
    """One half of the upper door, folded back against the wall. s: -1 on the left of the opening, 1 on the right."""
    part = Part(name, (s * DOOR, 0, 0.055))
    w, y0, y1 = 0.52, SILL + 0.02, HEAD - 0.02
    a, b = sorted((s * (DOOR + 0.015), s * (DOOR + w)))
    n = 3
    for i in range(n):
        u, v = k.lerp(a, b, i / n) + 0.004, k.lerp(a, b, (i + 1) / n) - 0.004
        part.box((u, v), (y0, y1), (0.052, 0.088), "Door", 0.0, "", k.vary(rng, 0.10, 0.02))
    for y in (y0 + 0.09, y1 - 0.21):
        part.box((a + 0.02, b - 0.02), (y, y + 0.12), (0.088, 0.110), "Trim", 0.0, "z")
    p, q = ((a + 0.06, y0 + 0.21), (b - 0.06, y1 - 0.21)) if s > 0 else ((b - 0.06, y0 + 0.21), (a + 0.06, y1 - 0.21))
    part.beam((p[0], p[1], 0.099), (q[0], q[1], 0.099), 0.018, 0.09, "Trim", 0.0, skip="X")
    return part


def inside_of_the_leaf(low):
    """The lower half of the door from behind, for when it stands open."""
    x0, x1, y0, y1, z = -DOOR + 0.01, DOOR - 0.01, 0.07, 1.285, -0.004
    for i in range(5):
        a, b = k.lerp(x0, x1, i / 5), k.lerp(x0, x1, (i + 1) / 5)
        low.face([(b, y0, z), (a, y0, z), (a, y1, z), (b, y1, z)], "Door", tone=0.82 + 0.05 * (i % 2))
    for y in (y0 + 0.02, y1 - 0.16):
        low.box((x0 + 0.01, x1 - 0.01), (y, y + 0.14), (z - 0.024, z), "Trim", 0.0, "Z")
    low.beam((x0 + 0.10, y0 + 0.17, z - 0.013), (x1 - 0.10, y1 - 0.17, z - 0.013), 0.022, 0.10, "Trim", 0.0, skip="x")


def basket(part, rng, x, z):
    """Flowers in a basket that hangs from an iron arm."""
    part.tube([(x, 2.42, 0.09), (x, 2.50, 0.24), (x, 2.46, z)], 0.016, "Iron", 5)
    for t in (0, 120, 240):
        c, s = k.polar(0.17, t)
        part.tube([(x, 2.46, z), (x + c, 2.02, z + s)], 0.006, "Iron", 3)
    with part.at((x, 1.78, z)):
        part.lathe([(0.0, 0.0), (0.12, 0.03), (0.19, 0.12), (0.21, 0.22)], "Straw", 9, 40, tone=0.55)
    foliage.posy(part, rng, (x, 1.98, z), 0.29, 0.26, 30, BLOOMS, 0.058)


def stall(kind):
    """kind: "a", "b", or "door" for what hangs in both."""
    rng = k.seeded("yard_stall")
    part = Part("YardStall")
    edge = DOOR + 0.09
    # The wall on both sides of the door, and its frame
    for x0, x1 in ((-HALF + 0.09, -edge), (edge, HALF - 0.09)):
        part.box((x0, x1), (0, 0.22), (0, 0.06), "Stone", 0.0, "xXyz", k.vary(rng, 0.08, 0.02))
        siding(part, rng, x0, x1, 0.22, FASCIA[0], joint=False)
    for s, skip in ((-1, "x"), (1, "X")):
        a, b = sorted((s * DOOR, s * edge))
        part.box((a, b), (0, HEAD), (0, 0.05), "Trim", 0.0, "zyY")
        part._facing([(s * DOOR, 0, 0.0), (s * DOOR, 0, -0.14), (s * DOOR, HEAD, -0.14), (s * DOOR, HEAD, 0.0)], "Trim", None, Vector((-s, 0, 0)), 0.8)
        pilaster(part, s * HALF, s)
    part.box((-edge - 0.03, edge + 0.03), (HEAD, FASCIA[0]), (0, 0.075), "Trim", 0.0, "z")
    part.face([(-DOOR, HEAD, 0.0), (-DOOR, HEAD, -0.14), (DOOR, HEAD, -0.14), (DOOR, HEAD, 0.0)], "Trim", tone=0.6)
    # The board for the name: upright planks between two ledges
    for i in range(6):
        a, b = k.lerp(-HALF + 0.09, HALF - 0.09, i / 6), k.lerp(-HALF + 0.09, HALF - 0.09, (i + 1) / 6)
        part.face([(a, FASCIA[0], 0.03), (b, FASCIA[0], 0.03), (b, FASCIA[1], 0.03), (a, FASCIA[1], 0.03)], "Siding", tone=k.vary(rng, 0.14, 0.03, 0.94))
    part.box((-HALF, HALF), (FASCIA[0] - 0.05, FASCIA[0] + 0.03), (0, 0.13), "Trim", 0.0, "xXz")
    part.box((-HALF, HALF), (FASCIA[1] - 0.05, FASCIA[1] + 0.10), (0, 0.12), "Trim", 0.0, "xXz")
    roof(part, rng, -HALF, HALF)
    # Inside: boards that lose themselves in the dark, and straw
    for i in range(5):
        a, b = 2.7 * i / 5, 2.7 * (i + 1) / 5
        for s in (1, -1):
            x = s * (HALF - 0.05)
            part._facing([(x, a, -0.14), (x, a, DEEP), (x, b, DEEP), (x, b, -0.14)], "Siding", None, Vector((-s, 0, 0)), k.vary(rng, 0.16, 0.03, 0.62))
        part.face([(-HALF, a, DEEP), (HALF, a, DEEP), (HALF, b, DEEP), (-HALF, b, DEEP)], "Siding", tone=k.vary(rng, 0.16, 0.03, 0.46))
    part.face([(-HALF, 2.7, -0.14), (-HALF, 2.7, DEEP), (HALF, 2.7, DEEP), (HALF, 2.7, -0.14)], "Wood", tone=0.40)
    part.face([(-HALF, 0.03, -0.14), (HALF, 0.03, -0.14), (HALF, 0.03, DEEP), (-HALF, 0.03, DEEP)], "Straw", tone=0.7)
    # A bucket on the left of the door and a halter on the right, at a height for people
    with part.at((-0.90, 0.72, 0.17)):
        part.lathe([(0.0, 0.0), (0.115, 0.0), (0.150, 0.30), (0.138, 0.30), (0.10, 0.05), (0.0, 0.05)], "Door", 10, 40)
        part.tube([(-0.145, 0.29, 0), (-0.10, 0.44, 0), (0, 0.50, -0.05), (0.10, 0.44, 0), (0.145, 0.29, 0)], 0.008, "Steel", 4)
    loop = [(0.90 + 0.10 * math.sin(t), 0.92 - 0.24 * math.cos(t), 0.075) for t in (math.pi * i / 6 for i in range(13))]
    part.strap(loop, 0.028, 0.010, "Leather")
    part.strap([(0.88, 0.80, 0.085), (0.90, 0.50, 0.080), (0.93, 0.40, 0.075)], 0.024, 0.010, "Leather")
    part.box((0.80, 1.00), (1.14, 1.20), (0.024, 0.075), "Trim", 0.0, "z")
    # On the right post
    if kind == "a":
        basket(part, rng, HALF, 0.42)
    else:
        lantern(part, HALF, 1.70, 0.10)
    low = lower_leaf()
    doors = [low, shutter("ShutterL", rng, -1), shutter("ShutterR", rng, 1)]
    k.shade_by_occlusion([part] + doors, 0.92, tile=WIDE, reach=1.5)
    inside_of_the_leaf(low)                                  # seen only in the open air: no shade from the wall on it
    if kind == "door":
        k.write("yard_door", doors, 600)
    else:
        k.write("yard_stall_" + kind, [part], 1600)


def yard_end():
    """The right end of the row: its corner post, the gable wall and the edge of the roof."""
    rng = k.seeded("yard_end")
    part = Part("YardEnd")
    part.box((0.0, 0.09), (0, 0.22), (0, 0.13), "Stone", 0.0, "xzy")
    part.box((0.0, 0.09), (0.22, FASCIA[1]), (0, 0.10), "Trim", 0.0, "xzyY")
    with part.at((0.09, 0, 0), (0, 90, 0)):                    # the gable wall, seen from beyond the end
        wide = -2 * RIDGE
        siding(part, rng, 0.0, wide, 0.0, EAVE_Y, joint=True)
        n = 6
        for i in range(n):
            a, b = i / n, (i + 1) / n
            ya, yb = EAVE_Y + a * (top(RIDGE) - EAVE_Y), EAVE_Y + b * (top(RIDGE) - EAVE_Y)
            part.face([(a * wide / 2, ya, 0.01), (wide - a * wide / 2, ya, 0.01), (wide - b * wide / 2, yb, 0.01), (b * wide / 2, yb, 0.01)], "Siding", tone=k.vary(rng, 0.16, 0.03))
    out = 0.46
    roof(part, rng, 0.0, out)
    for z0, z1 in ((EAVE, RIDGE), (2 * RIDGE - EAVE, RIDGE)):   # the boards along the slope
        part.beam((out, top(z0) - 0.03, z0), (out, top(z1) - 0.03, z1), 0.05, 0.22, "Trim", 0.0)
    with part.at((out, top(RIDGE) + 0.10, RIDGE)):
        part.lathe([(0.05, -0.2), (0.05, 0.10), (0.10, 0.16), (0.10, 0.26), (0.03, 0.38), (0.0, 0.50)], "Trim", 7, 50)
    finish("yard_end", [part], 700)


def yard_loft():
    """A gable over the middle of the row with a hay door under a hoist. The game hangs the barn's name below the door, at 3.96 to
    4.60 metres. x = 0, z = 0 is the wall under it."""
    rng = k.seeded("yard_loft")
    part = Part("YardLoft")
    half, foot, eave, peak, front = 2.10, EAVE_Y + 0.05, 4.42, 5.92, 0.10
    # Upright boards up to the slopes
    n = 14
    for i in range(n):
        a, b = k.lerp(-half, half, i / n), k.lerp(-half, half, (i + 1) / n)
        ya, yb = (peak - abs(x) / half * (peak - eave) for x in (a, b))
        part.face([(a, foot, front), (b, foot, front), (b, yb, front), (a, ya, front)], "Siding", tone=k.vary(rng, 0.16, 0.03))
    # Its hay door, open in the middle of the gable
    part.box((-0.38, 0.38), (4.72, 5.36), (front, front + 0.03), "Wood", 0.0, "z", 0.28)
    for a, b in ((-0.46, -0.38), (0.38, 0.46)):
        part.box((a, b), (4.66, 5.42), (front, front + 0.06), "Trim", 0.0, "z")
    for a, b in ((4.64, 4.72), (5.36, 5.44)):
        part.box((-0.46, 0.46), (a, b), (front, front + 0.06), "Trim", 0.0, "z")
    part.ball((0.04, 4.82, front + 0.05), 0.19, "Straw", 9, 5, squash=0.75)
    part.ball((-0.20, 4.78, front + 0.05), 0.14, "Straw", 8, 4, squash=0.7, tone=0.9)
    # The roof of the gable runs back into the big one
    rise = (peak - eave) / half
    for s in (1, -1):
        reach = half + 0.20
        ye = peak - reach * rise
        steps = 6
        for i in range(steps):
            u, v = i / steps, (i + 1) / steps
            xa, xb = s * reach * (1 - u), s * reach * (1 - v)
            ya, yb = k.lerp(ye, peak, u) + 0.05, k.lerp(ye, peak, v) + 0.05
            back_a, back_b = EAVE - (ya - EAVE_Y) / PITCH, EAVE - (yb - EAVE_Y) / PITCH
            quad = [(xa, ya, front + 0.42), (xa, ya, back_a), (xb, yb, back_b), (xb, yb, front + 0.42)]
            part._facing(quad, "Roof", None, Vector((s * rise, 1, 0)), k.vary(rng, 0.12, 0.025))
        part.beam((s * reach, ye - 0.02, front + 0.42), (0, peak - 0.02, front + 0.42), 0.05, 0.17, "Trim", 0.0)
        part._facing([(s * reach, ye - 0.04, front + 0.42), (0, peak - 0.04, front + 0.42), (0, peak - 0.04, front), (s * reach, ye - 0.04, front)], "Wood", None, Vector((0, -1, 0)), 0.7)
    part.beam((0, 5.62, front - 0.3), (0, 5.62, front + 0.95), 0.09, 0.12, "Wood", 0.0)          # the hoist
    part.tube([(0, 5.56, front + 0.84), (0, 5.26, front + 0.84)], 0.012, "Iron", 4)
    part.tube([(0, 5.26, front + 0.84), (0.05, 5.20, front + 0.84), (0.0, 5.14, front + 0.84), (-0.05, 5.18, front + 0.84)], 0.012, "Iron", 4)
    finish("yard_loft", [part], 1200)


def yard_vane():
    """The trotting horse for the ridge."""
    part = Part("YardVane")
    vane = weathervane(part, 0, 0, 0)
    finish("yard_vane", [part, vane], 500)


# --------------------------------------------------------------------------------------------------- what stands about

def trough():
    """A stone trough with a pump."""
    rng = k.seeded("trough")
    part = Part("Trough")
    old = (0.66, 0.70, 0.64)                                  # weathered stone
    part.box((-0.95, 0.95), (0.0, 0.10), (-0.42, 0.42), "Stone", 0.02, "y", k.times(old, 0.85))
    for z0, z1 in ((-0.36, -0.26), (0.26, 0.36)):
        for i in range(3):
            a, b = k.lerp(-0.85, 0.85, i / 3), k.lerp(-0.85, 0.85, (i + 1) / 3)
            # The ends that touch are left out: Blender cannot bear two faces in the same place.
            part.box((a, b), (0.10, 0.62), (z0, z1), "Stone", 0.0, "y" + ("x" if i else "") + ("X" if i < 2 else ""), k.times(old, k.vary(rng, 0.20, 0.03)))
    for x0, x1 in ((-0.85, -0.74), (0.74, 0.85)):
        part.box((x0, x1), (0.10, 0.62), (-0.26, 0.26), "Stone", 0.0, "yzZ", k.times(old, k.vary(rng, 0.08, 0.02)))
    part.face([(-0.74, 0.54, 0.26), (0.74, 0.54, 0.26), (0.74, 0.54, -0.26), (-0.74, 0.54, -0.26)], "Pane", tone=0.75)
    with part.at((0.0, 0, -0.55)):
        part.lathe([(0.11, 0.0), (0.11, 0.06), (0.06, 0.10), (0.06, 0.98), (0.09, 1.02), (0.09, 1.10), (0.03, 1.20), (0.0, 1.26)], "Door", 9, 40)
        part.tube([(0, 0.86, 0.04), (0, 0.90, 0.20), (0, 0.84, 0.32), (0, 0.76, 0.33)], 0.026, "Door", 6)
        part.tube([(0, 1.06, -0.05), (0, 1.12, -0.22), (0, 0.72, -0.34)], 0.016, "Door", 5)
    finish("trough", [part], 900)


def flower_tub():
    """Half a barrel full of flowers."""
    rng = k.seeded("flower_tub")
    part = Part("FlowerTub")
    part.lathe([(0.24, 0.0), (0.33, 0.20), (0.34, 0.42), (0.30, 0.42)], "Wood", 12, 40, tone=lambda y, a: 0.9)
    for y in (0.08, 0.32):
        r = 0.275 if y < 0.2 else 0.345
        part.lathe([(r, y), (r + 0.004, y + 0.045)], "Iron", 12, 60)
    foliage.posy(part, rng, (0, 0.46, 0), 0.46, 0.40, 64, BLOOMS, 0.075, sides=11)
    finish("flower_tub", [part], 1400)


def pumpkins():
    """A heap of pumpkins by a sheaf of corn, for the fall."""
    rng = k.seeded("pumpkins")
    part = Part("Pumpkins")

    def pumpkin(x, y, z, r, colour):
        def spot(u, v):
            rib = 1.0 - 0.10 * abs(math.cos(7 * math.pi * u))
            ring = r * math.sin(math.pi * v) ** 0.8 * rib if 0 < v < 1 else 0.0
            c, s = k.polar(ring, -360 * u)
            return x + c, y + r * 0.76 * (1 - math.cos(math.pi * v)), z + s

        part.grid(spot, 14, 6, "Petal", wrap=True, tone=lambda u, v: k.times(k.rgb(colour), 0.80 + 0.20 * abs(math.sin(7 * math.pi * u))))
        part.tube([(x, y + r * 1.46, z), (x + 0.02, y + r * 1.70, z), (x + 0.06, y + r * 1.80, z + 0.02)], r * 0.11, "Leaf", 5, tone=0.7)

    for x, y, z, r, tone in ((0.0, 0.0, 0.20, 0.26, "#E07A1F"), (0.48, 0.0, 0.10, 0.21, "#D9691A"), (-0.46, 0.0, 0.14, 0.22, "#E98B2C"), (0.24, 0.0, 0.56, 0.16, "#E9A24A"),
                             (-0.22, 0.0, 0.58, 0.17, "#D8641B"), (0.05, 0.36, 0.06, 0.18, "#EC9333"), (0.74, 0.0, 0.42, 0.13, "#EFE0B8")):
        pumpkin(x, y, z, r, tone)
    # The sheaf behind them
    for i in range(26):
        a = 2 * math.pi * i / 26 + rng.uniform(-0.1, 0.1)
        r0, r1 = rng.uniform(0.10, 0.30), rng.uniform(0.18, 0.46)
        foot, tie, tip = (0.0 + r0 * math.cos(a), 0.0, -0.42 + r0 * math.sin(a)), (0.05 * math.cos(a), 1.05, -0.42 + 0.05 * math.sin(a)), (r1 * math.cos(a), rng.uniform(1.65, 2.0), -0.42 + r1 * math.sin(a))
        part.strap([foot, tie, tip], 0.075, 0.012, "Straw", tone=k.vary(rng, 0.25, 0.05))
    with part.at((0, 0, -0.42)):
        part.lathe([(0.09, 0.98), (0.115, 1.04), (0.09, 1.10)], "Leather", 8, 40)
    finish("pumpkins", [part], 2600, reach=0.8)


MODELS = {"yard_stall_a": lambda: stall("a"), "yard_stall_b": lambda: stall("b"), "yard_door": lambda: stall("door"),
          "yard_end": yard_end, "yard_loft": yard_loft, "yard_vane": yard_vane, "trough": trough,
          "flower_tub": flower_tub, "pumpkins": pumpkins}

if __name__ == "__main__":
    k.run(MODELS)
