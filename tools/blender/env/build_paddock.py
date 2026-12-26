"""What stands round the paddocks of the three meets (Blender 4.0).

blender --background --factory-startup --python tools/blender/env/build_paddock.py [-- saddling_cinder fence_alder ...]
Axes and shapes: see envkit.py. x = 0 is the middle, z = 0 the front, and the ring lies at +z.

`saddling_*` is the row of open stalls in which the horses are saddled: four on each side of a gate with a clock, in the
manner of the stand of its track. `fence_*` is one panel of the fence the people lean on, `PANEL` metres long with the post
at its left end. The middle of the ring has an iron fountain at Cinder Creek, a round bench for a tree at Alder Point, and
a plinth at Old Meridian, on which the game puts a horse of bronze.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import envkit as k
import foliage
from build_stand import bracket, cresting, finial, valance
from build_stands import around, band, bricks, flag, hipped, lantern, lattice, panel, window
from envkit import Part, courses, lean

BAY, GATE, DEEP = 3.5, 5.2, 4.6       # a stall, the gate in the middle, and how far back they go
PANEL = 3.0


def bays():
    """The middle of every stall, from left to right."""
    return [s * (GATE / 2 + (i + 0.5) * BAY) for s, i in ((-1, 3), (-1, 2), (-1, 1), (-1, 0), (1, 0), (1, 1), (1, 2), (1, 3))]


END = GATE / 2 + 4 * BAY              # half the length of the whole


def finish(name, parts, budget, reach=1.8):
    k.shade_by_occlusion(parts, 0.95, reach=reach)
    k.write(name, parts, budget)


# --------------------------------------------------------------------------------------------------------- parts of walls

def course(part, rng, low, high, a, b, z, mat, cell, value):
    """One course of a wall from low = (x0, x1) at height a to high = (x0, x1) at height b, in stones."""
    wide = max(low[1] - low[0], high[1] - high[0])
    if wide < 0.03:
        return
    n = max(1, round(wide / cell))
    shift = 0.5 * rng.random()
    cuts = [0.0] + [min(0.98, (j + shift) / n) for j in range(1, n)] + [1.0]
    for s0, s1 in zip(cuts, cuts[1:]):
        part.face([(k.lerp(*low, s0), a, z), (k.lerp(*low, s1), a, z), (k.lerp(*high, s1), b, z), (k.lerp(*high, s0), b, z)], mat, tone=k.vary(rng, value, 0.03))


def arched(part, rng, x0, x1, y0, y1, half, spring, z=0.0, mat="Brick", row=0.34, cell=0.8, value=0.17, middle=0.0):
    """A wall facing +z with an arched way through its middle."""
    def edge(y):
        return half if y <= spring else math.sqrt(max(0.0, half * half - (y - spring) ** 2))

    stops = [y0]
    while stops[-1] < y1 - 0.02:       # a joint at the springing and one at the crown keep the arch clean
        nxt = stops[-1] + row
        for joint in (spring, spring + half, y1):
            if stops[-1] < joint - 0.02 and nxt > joint - 0.10:
                nxt = joint
                break
        stops.append(nxt)
    for a, b in zip(stops, stops[1:]):
        if a >= spring + half - 0.01:
            course(part, rng, (x0, x1), (x0, x1), a, b, z, mat, cell, value)
            continue
        ea, eb = edge(a), edge(b)
        course(part, rng, (x0, middle - ea), (x0, middle - eb), a, b, z, mat, cell, value)
        course(part, rng, (middle + ea, x1), (middle + eb, x1), a, b, z, mat, cell, value)


def ring(part, x, spring, half, wide, z0, z1, mat, steps=12, inside_mat=None):
    """The stones round the head of an arch."""
    inner, outer = k.arc(x, spring, half, half, 0, 180, steps), k.arc(x, spring, half + wide, half + wide, 0, 180, steps)
    part.ribbon(inner, outer, (z0, z1), mat, back=False, outside=z1 > 0.01, inside_mat=inside_mat)


def pitched(part, rng, x0, x1, eave, front, back, ridge, count, mat, cell=0.9):
    """A roof of two slopes whose ridge runs along x."""
    middle = (front + back) / 2
    for turn, z in ((0, front), (180, back)):
        out = abs(z - middle)
        length = math.hypot(ridge - eave, out)
        with part.at((0, 0, 0), (0, turn, 0)):
            a, b = (x0, x1) if turn == 0 else (-x1, -x0)
            with part.at((0, eave, z if turn == 0 else -z), (lean((ridge - eave) / out), 0, 0)):
                courses(part, rng, length, lambda v: a, lambda v: b, count, cell, mat=mat)


def stall(part, rng, x, wall, board, floor="Dirt", high=3.4, rail="Black"):
    """The inside of one open stall: back wall, boarded sides, a manger rail and a bucket."""
    a, b = x - BAY / 2, x + BAY / 2
    bricks(part, rng, a, b, 0, high, -DEEP + 0.3, wall, 0.5, 1.2, 0.12)
    part.face([(a, 0.01, 0.0), (b, 0.01, 0.0), (b, 0.01, -DEEP + 0.3), (a, 0.01, -DEEP + 0.3)], floor, tone=0.88)
    part.face([(a, high, -DEEP + 0.3), (b, high, -DEEP + 0.3), (b, high, -0.3), (a, high, -0.3)], "Wood", tone=0.55)
    for side in (a, b):
        for turn in (90, -90):
            if (turn == 90) != (side == a):
                continue
            with part.at((side + (0.06 if side == a else -0.06), 0, 0), (0, turn, 0)):
                z0, z1 = (0.3, DEEP - 0.3) if turn == 90 else (-DEEP + 0.3, -0.3)
                for i in range(6):
                    p, q = k.lerp(z0, z1, i / 6), k.lerp(z0, z1, (i + 1) / 6)
                    panel(part, p, q, 0.0, 2.05, 0.0, board, k.vary(rng, 0.12, 0.02))
                panel(part, z0, z1, 2.05, high, 0.0, wall, 0.86)
                part.box((z0, z1), (2.02, 2.12), (-0.02, 0.05), rail, 0.0, "xXz")


# ------------------------------------------------------------------------------------------------ Cinder Creek: brick arches

def saddling_cinder():
    """Brick arches with iron fans under a slate roof, and a gabled gate with the clock."""
    rng = k.seeded("saddling_cinder")
    house = Part("SaddlingCinder")
    half, spring, top = 1.34, 2.20, 4.30
    for n, x in enumerate(bays()):
        with house.at((x, 0, 0)):
            arched(house, rng, -BAY / 2, BAY / 2, 0.45, top, half, spring)
            for s in (-1, 1):
                a, b = sorted((s * half, s * BAY / 2))
                house.box((a, b), (0, 0.45), (-0.45, 0.07), "Limestone", 0.02, "yz" + ("X" if s > 0 else "x"))
                house.box((min(s * (half - 0.05), s * BAY / 2), max(s * (half - 0.05), s * BAY / 2)), (spring - 0.16, spring + 0.02), (-0.45, 0.10), "Limestone", 0.02, "z" + ("X" if s > 0 else "x"))
                with house.at((s * half, 0, 0), (0, -90 * s, 0)):      # the sides of the way through
                    lo, hi = (-0.45, 0.0) if s < 0 else (0.0, 0.45)
                    panel(house, lo, hi, 0.45, spring - 0.16, 0.0, "Brick", 0.84)
            ring(house, 0.0, spring, half, 0.26, -0.45, 0.07, "Limestone", inside_mat="Brick")
            # The keystone, and over it the plate for the number
            house.box((-0.15, 0.15), (spring + half - 0.04, spring + half + 0.36), (0.0, 0.14), "Limestone", 0.02, "z")
            with house.at((0, 3.92, 0.135), (90, 0, 0)):
                house.lathe([(0.27, 0.0), (0.26, 0.05), (0.0, 0.05)], "Trim", 14, 30)
            # Iron spokes in the head of the arch
            house.box((-half, half), (spring - 0.05, spring + 0.03), (-0.24, -0.18), "Black", 0.0, "xX")
            for t in (30, 60, 90, 120, 150):
                (x0, y0), (x1, y1) = k.polar(0.36, t), k.polar(half, t)
                house.beam((x0, spring + y0, -0.21), (x1, spring + y1, -0.21), 0.045, 0.05, "Black", 0.0)
            inner, outer = k.arc(0, spring, 0.32, 0.32, 0, 180, 8), k.arc(0, spring, 0.38, 0.38, 0, 180, 8)
            house.ribbon(inner, outer, (-0.24, -0.18), "Black")
        stall(house, rng, x, "White", "Iron", high=3.9)
        if n not in (3, 4):                  # one on every pier between two arches
            lantern(house, x + (BAY / 2 if n < 3 else -BAY / 2), 2.75, 0.02)
    # The eaves, and the roof on both sides of the gate
    for a, b in ((-END, -GATE / 2), (GATE / 2, END)):
        house.box((a - (0.12 if a < 0 else 0), b + (0.12 if a > 0 else 0)), (top, top + 0.24), (-DEEP, 0.16), "Limestone", 0.03, "y" + ("X" if a < 0 else "x"))
        for i in range(round((b - a) / 0.5)):
            c = a + 0.25 + i * 0.5
            house.box((c - 0.09, c + 0.09), (top - 0.16, top), (0.0, 0.13), "Limestone", 0.0, "zY")
        pitched(house, rng, a - (0.25 if a < 0 else 0), b + (0.25 if a > 0 else 0), top + 0.22, 0.32, -DEEP - 0.3, 6.35, 7, "Slate")
        cresting(house, a, b, 6.36, -DEEP / 2 + 0.01, 0.7)
    # The ends
    for s in (-1, 1):
        with house.at((s * END, 0, -DEEP / 2), (0, 90 * s, 0)):
            bricks(house, rng, -DEEP / 2, DEEP / 2, 0.0, top + 0.24, 0.0, cell=0.9)
            house.face([(-DEEP / 2 - 0.1, top + 0.22, 0.02), (DEEP / 2 + 0.1, top + 0.22, 0.02), (0, 6.30, 0.02)], "Brick", tone=0.92)
            window(house, 0.0, 1.5, 3.4, 0.62, 0.0, bars=(1, 2), bar="Black", light=1.2)
    bricks_back(house, rng, "Brick", top)
    # The gate
    x0, x1, z0, z1 = -GATE / 2, GATE / 2, -DEEP - 0.25, 0.55
    wide, foot, high = 1.62, 2.55, 5.55
    with house.at((0, 0, z1)):
        arched(house, rng, x0, x1, 0.45, high, wide, foot)
        ring(house, 0.0, foot, wide, 0.32, -0.5, 0.08, "Limestone", 14, "Brick")
        house.box((-0.18, 0.18), (foot + wide - 0.04, foot + wide + 0.46), (0, 0.16), "Limestone", 0.02, "z")
        for s in (-1, 1):
            a, b = sorted((s * wide, s * x1))
            house.box((a, b), (0, 0.45), (-0.5, 0.08), "Limestone", 0.02, "yz")
            house.box((min(s * (wide - 0.05), s * (x1 + 0.06)), max(s * (wide - 0.05), s * (x1 + 0.06))), (foot - 0.18, foot + 0.02), (-0.5, 0.11), "Limestone", 0.02, "z")
            a, b = sorted((s * (x1 - 0.36), s * (x1 + 0.03)))
            house.box((a, b), (0.45, high), (0.0, 0.07), "Limestone", 0.0, "zyY", 0.97)
        house.box((x0 - 0.12, x1 + 0.12), (high, high + 0.22), (-0.3, 0.16), "Limestone", 0.03, "")
        # Its gable, with a clock
        peak = high + 0.22 + 2.45
        house.plate([(x0, high + 0.22), (x1, high + 0.22), (0.0, peak)], (-0.3, 0.0), "Brick", back=False, edge=False, tone=0.95)
        for s in (-1, 1):
            house.beam((s * (x1 + 0.22), high + 0.10, -0.05), (0.0, peak + 0.16, -0.05), 0.42, 0.18, "Limestone", 0.02, "ab", up=(0, 1, 0))
        with house.at((0, high + 1.02, 0.0), (90, 0, 0)):
            house.lathe([(0.70, 0.0), (0.69, 0.10), (0.54, 0.09)], "Limestone", 18, 30)
            house.lathe([(0.54, 0.04), (0.0, 0.04)], "White", 18, 30)
        clock(house, 0.0, high + 1.02, 0.06, 0.50)
    side_walls(house, rng, x0, x1, z0, z1, 4.3, high + 0.1, "Brick")
    ridge_back(house, rng, x0 - 0.28, x1 + 0.28, z1 + 0.10, z0 - 0.2, high + 0.10, peak + 0.10, 8, "Slate")
    soffit(house, x0 - 0.28, x1 + 0.28, z0 - 0.2, z1 - 0.3, high + 0.09, "Limestone")
    passage(house, rng, wide, foot, z0, z1, "White", "Limestone")
    for x in (x0 + 0.10, x1 - 0.10):
        finial(house, (x, high + 0.22, z1 - 0.12), 0.75, 6)
    finial(house, (0, peak + 0.18, z1 - 0.05), 0.95, 6)
    finish("saddling_cinder", [house], 8200)


def bricks_back(part, rng, mat, top):
    """The back of the row, seen by nobody but the sun."""
    with part.at((0, 0, -DEEP), (0, 180, 0)):
        panel(part, -END, -GATE / 2, 0, top + 0.24, 0.0, mat, 0.9)
        panel(part, GATE / 2, END, 0, top + 0.24, 0.0, mat, 0.9)


def side_walls(part, rng, x0, x1, z0, z1, low, high, mat, cell=0.9):
    """The walls of the gate over the roofs beside it, and before them."""
    for half, out in around(part, x0, x1, z0, z1, "rl"):
        bricks(part, rng, -half, half, low, high, out, mat, cell=cell)
        for s in (-1, 1):
            a, b = sorted((s * half, s * (half - 0.55)))
            panel(part, a, b, 0.0, low, out, mat, 0.92)
    with part.at(((x0 + x1) / 2, 0, z0), (0, 180, 0)):
        panel(part, (x0 - x1) / 2, (x1 - x0) / 2, low, high, 0.0, mat, 0.9)


def soffit(part, x0, x1, z0, z1, y, mat, tone=0.62):
    """The underside of a roof that reaches over the walls."""
    part.face([(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)], mat, tone=tone)


def ridge_back(part, rng, x0, x1, front, back, eave, ridge, count, mat):
    """A roof of two slopes whose ridge runs along z."""
    half = (x1 - x0) / 2
    length = math.hypot(half, ridge - eave)
    for turn, a, b in ((90, -front, -back), (-90, back, front)):
        with part.at(((x0 + x1) / 2, 0, 0), (0, turn, 0)):
            with part.at((0, eave, half), (lean((ridge - eave) / half), 0, 0)):
                lo, hi = min(a, b), max(a, b)
                courses(part, rng, length, lambda v, p=lo: p, lambda v, q=hi: q, count, 0.9, mat=mat)


def passage(part, rng, wide, foot, z0, z1, wall, floor):
    """The way through the gate, light at its far end."""
    part.face([(-wide, 0.012, z1), (wide, 0.012, z1), (wide, 0.012, z0), (-wide, 0.012, z0)], floor, tone=0.85)
    for s in (-1, 1):
        with part.at((s * wide, 0, 0), (0, -90 * s, 0)):
            lo, hi = sorted((s * z1, s * z0))
            panel(part, lo, hi, 0.0, foot, 0.0, wall, 0.82)
    line = k.arc(0, foot, wide, wide, 0, 180, 10)
    for (xa, ya), (xb, yb) in zip(line, line[1:]):
        part.face([(xa, ya, z0), (xa, ya, z1 - 0.5), (xb, yb, z1 - 0.5), (xb, yb, z0)], wall, tone=0.74)


def clock(part, x, y, z, r, mat="Black"):
    """Hours round the edge and two hands: ten minutes to post."""
    for i in range(12):
        (ax, ay), (bx, by) = k.polar(r * 0.80, 30 * i), k.polar(r * 0.96, 30 * i)
        part.beam((x + ax, y + ay, z), (x + bx, y + by, z), 0.05 if i % 3 else 0.075, 0.02, mat, 0.0)
    for turn, long, thick in ((62, 0.50, 0.085), (-30, 0.76, 0.055)):
        (ax, ay), (bx, by) = k.polar(-0.12 * r, turn), k.polar(long * r, turn)
        part.beam((x + ax, y + ay, z + 0.02), (x + bx, y + by, z + 0.02), thick, 0.025, mat, 0.0, "ab")


# -------------------------------------------------------------------------------------------- Alder Point: a white veranda

def post(part, x, z, top, wide=0.17, mat="White"):
    part.box((x - wide / 2, x + wide / 2), (0.0, top), (z - wide / 2, z + wide / 2), mat, 0.02, "yY", along="y")
    part.box((x - wide * 0.85, x + wide * 0.85), (0.0, 0.34), (z - wide * 0.85, z + wide * 0.85), mat, 0.02, "y")
    part.box((x - wide * 0.80, x + wide * 0.80), (top - 0.20, top - 0.10), (z - wide * 0.80, z + wide * 0.80), mat, 0.0, "")


def saddling_alder():
    """Boarded stalls behind a white veranda, a roof of grey-blue shingles, and a gate with a lantern on its roof."""
    rng = k.seeded("saddling_alder")
    house = Part("SaddlingAlder")
    front, eave = 1.55, 3.05
    for n, x in enumerate(bays()):
        stall(house, rng, x, "White", "Navy", "Dirt", 3.1, "White")
        # The plate for the number hangs under the edge of the veranda
        for s in (-1, 1):
            house.beam((x + s * 0.15, 2.62, front + 0.30), (x + s * 0.15, 2.36, front + 0.30), 0.03, 0.03, "Navy", 0.0, "ab")
        with house.at((x, 2.16, front + 0.27), (90, 0, 0)):
            house.lathe([(0.27, 0.0), (0.27, 0.06), (0.0, 0.06)], "Navy", 14, 30)
            house.lathe([(0.0, 0.0), (0.27, 0.0)], "Navy", 14, 30)
        # Over the way in: a beam, and the open halves of a door
        with house.at((x, 0, 0)):
            for s in (-1, 1):
                a, b = sorted((s * (BAY / 2 - 0.36), s * BAY / 2))
                for i in range(3):
                    panel(house, k.lerp(a, b, i / 3), k.lerp(a, b, (i + 1) / 3), 0.0, 3.35, 0.0, "White", k.vary(rng, 0.08, 0.02))
                with house.at((s * (BAY / 2 - 0.36), 0, 0), (0, -90 * s, 0)):
                    lo, hi = (-0.3, 0.0) if s < 0 else (0.0, 0.3)
                    panel(house, lo, hi, 0.0, 2.6, 0.0, "White", 0.85)
            house.box((-BAY / 2 + 0.36, BAY / 2 - 0.36), (2.58, 3.35), (-0.3, 0.0), "White", 0.0, "xXYz", 0.96)
            for s in (-1, 1):
                with house.at((s * (BAY / 2 - 0.36), 0, 0.02), (0, s * 14, 0)):
                    a, b = sorted((0.0, s * 0.62))
                    house.box((a, b), (0.10, 1.35), (0.0, 0.06), "Navy", 0.02, "z")
                    for sy in (0.24, 0.72, 1.20):
                        house.box((a + 0.05, b - 0.05), (sy - 0.05, sy + 0.05), (0.06, 0.085), "White", 0.0, "z")
        # The veranda: a post at every wall, brackets, and boards cut to scallops
        for s in ((-1, 1) if n in (3, 7) else (-1,)):
            px = x + s * BAY / 2
            if abs(px) < GATE / 2 + 0.1:
                px += 0.16 * (1 if px > 0 else -1)
            if abs(px) > END - 0.1:
                px -= 0.12 * (1 if px > 0 else -1)
            post(house, px, front, eave)
            for t in (0, 180):
                if abs(px + (0.5 if t == 0 else -0.5)) > END or abs(px + (0.5 if t == 0 else -0.5)) < GATE / 2:
                    continue
                with house.at((px, eave - 0.08, front), (0, t, 0)):
                    bracket(house, 0.72, 0.62, 0.05, 5, True, "White")
    for a, b in ((-END, -GATE / 2), (GATE / 2, END)):
        house.box((a, b), (eave - 0.08, eave + 0.12), (front - 0.09, front + 0.09), "White", 0.0, "")
        with house.at((0, eave - 0.02, front + 0.30)):
            valance(house, a - 0.05, b + 0.05, 0.0, 0.42, 0.24, back=True, ends="xX")
        # The roof breaks once: flat over the veranda, steeper over the stalls
        with house.at((0, eave + 0.13, front + 0.34), (lean(0.30), 0, 0)):
            courses(house, rng, math.hypot(1.62, 0.49), lambda v: a - 0.2, lambda v: b + 0.2, 3, 0.8, mat="Shingle")
        pitched(house, rng, a - 0.2, b + 0.2, eave + 0.60, front - 1.30, -DEEP - 0.3, 5.75, 6, "Shingle", 0.8)
        house.box((a - 0.2, b + 0.2), (5.70, 5.82), (-2.42, -2.18), "White", 0.0, "y")
        house.face([(a, eave + 0.10, front - 0.05), (a, eave + 0.48, 0.0), (b, eave + 0.48, 0.0), (b, eave + 0.10, front - 0.05)], "White", tone=0.70)
        # The floor of the veranda
        house.face([(a, 0.014, front + 0.3), (b, 0.014, front + 0.3), (b, 0.014, 0), (a, 0.014, 0)], "Stone", tone=0.98)
    for s in (-1, 1):
        with house.at((s * END, 0, -DEEP / 2), (0, 90 * s, 0)):
            for i in range(10):
                p, q = k.lerp(-DEEP / 2, DEEP / 2, i / 10), k.lerp(-DEEP / 2, DEEP / 2, (i + 1) / 10)
                panel(house, p, q, 0.0, eave + 0.62, 0.0, "White", k.vary(rng, 0.08, 0.02))
            house.face([(-DEEP / 2 - 0.2, eave + 0.60, 0.02), (DEEP / 2 + 0.2, eave + 0.60, 0.02), (-0.05, 5.68, 0.02)], "White", tone=0.95)
            window(house, 0.0, 1.35, 2.85, 0.55, 0.0, frame="Navy", arched=False, bars=(1, 2), bar="White", light=1.2)
    with house.at((0, 0, -DEEP), (0, 180, 0)):
        panel(house, -END, END, 0, eave + 0.62, 0.0, "White", 0.92)
    # The gate: four posts under a hipped roof with a lantern on it
    x0, x1, z0, z1, top = -GATE / 2, GATE / 2, -DEEP - 0.2, front + 0.75, 4.45
    for x in (x0 + 0.20, x1 - 0.20):
        for z in (z1 - 0.2, 0.0):
            post(house, x, z, top, 0.24)
        with house.at((x, top - 0.06, z1 - 0.2), (0, 0 if x < 0 else 180, 0)):
            bracket(house, 1.05, 0.95, 0.06, 6, True, "White")
    house.box((x0, x1), (top - 0.10, top + 0.26), (z1 - 0.32, z1 - 0.08), "White", 0.02, "")
    for s in (-1, 1):
        a, b = sorted((s * (GATE / 2 - 0.08), s * (GATE / 2 - 0.30)))
        house.box((a, b), (top - 0.10, top + 0.26), (z0, z1 - 0.1), "White", 0.0, "")
        with house.at((s * (GATE / 2 - 0.10), 0, 0), (0, 90 * s, 0)):
            lo, hi = sorted((s * 0.05, s * -z0))
            lo, hi = (-0.02, DEEP + 0.1) if s < 0 else (0.02, DEEP + 0.1)
            with house.at((0, 0, 0), scale=(1 if s > 0 else -1, 1, 1)):
                for i in range(8):
                    p, q = k.lerp(lo, hi, i / 8), k.lerp(lo, hi, (i + 1) / 8)
                    panel(house, p, q, 0.0, top, 0.0, "White", k.vary(rng, 0.08, 0.02))
                    with house.at((0, 0, -0.2), (0, 180, 0)):
                        panel(house, -q, -p, 0.0, top, 0.0, "White", 0.86)
    with house.at((0, top - 0.02, z1 + 0.10)):
        valance(house, x0 - 0.18, x1 + 0.18, 0.0, 0.44, 0.26, back=True, ends="xX")
    hipped(house, rng, x0 - 0.45, x1 + 0.45, z0 - 0.35, z1 + 0.45, top + 0.24, 2.15, 6, "Shingle", 0.8)
    soffit(house, x0 - 0.45, x1 + 0.45, z0 - 0.35, z1 + 0.45, top + 0.23, "White", 0.78)
    y = top + 1.72
    middle = (z0 + z1) / 2
    band(house, -0.72, 0.72, middle - 0.72, middle + 0.72, y - 0.35, y + 0.20, 0.06, "White", 0.0)
    for half, out in around(house, -0.62, 0.62, middle - 0.62, middle + 0.62):
        panel(house, -half, half, y + 0.20, y + 1.35, out, "White", 0.96)
        window(house, 0.0, y + 0.40, y + 1.15, 0.30, out, frame="White", bars=(1, 1), pane="Pane", width=0.07, light=1.7, steps=6, sill=False)
    band(house, -0.62, 0.62, middle - 0.62, middle + 0.62, y + 1.35, y + 1.52, 0.14, "White", 0.0)
    hipped(house, rng, -0.80, 0.80, middle - 0.80, middle + 0.80, y + 1.50, 1.05, 4, "Shingle", 0.5)
    cloth = flag(house, 0.0, middle, y + 2.45, 1.7, (1.5, 0.72))
    house.face([(x0 + 0.3, 0.016, z1), (x1 - 0.3, 0.016, z1), (x1 - 0.3, 0.016, z0), (x0 + 0.3, 0.016, z0)], "Stone", tone=0.98)
    # A clock hangs in the gate, and flowers stand along the veranda
    with house.at((0, top - 0.62, z1 - 0.2), (90, 0, 0)):
        house.lathe([(0.52, -0.08), (0.52, 0.08), (0.44, 0.10)], "Navy", 18, 30)
        house.lathe([(0.44, 0.07), (0.0, 0.07)], "White", 18, 30)
    clock(house, 0.0, top - 0.62, z1 - 0.10, 0.42, "Navy")
    for x in (-15.0, -11.5, -8.0, -4.6, 4.6, 8.0, 11.5, 15.0):
        house.box((x - 0.62, x + 0.62), (0.0, 0.42), (front + 0.28, front + 0.70), "Navy", 0.02, "y")
        for dx in (-0.38, 0.0, 0.38):
            foliage.posy(house, rng, (x + dx, 0.40, front + 0.49), 0.30, 0.42, 12, ["#D9705C", "#FBF7EC", "#EBC468"], 0.075, 7)
    finish("saddling_alder", [house, cloth], 13800)


# --------------------------------------------------------------------------------------------- Old Meridian: a stone arcade

def tub(part, rng, x, z):
    """A clipped bay tree in a stone tub."""
    with part.at((x, 0, z)):
        part.lathe([(0.26, 0.0), (0.30, 0.05), (0.33, 0.46), (0.37, 0.50), (0.37, 0.56), (0.30, 0.56)], "Limestone", 10, 40)
        part.lathe([(0.04, 0.5), (0.04, 1.10)], "Bark", 5, 60)
        part.ball((0, 1.42, 0), 0.44, "Hedge", 10, 6, tone=lambda y, a: k.times((0.95, 1.0, 0.9), 0.80 + 0.22 * k.smooth((y + 0.3) / 0.7)))


def saddling_meridian():
    """A limestone arcade with a balustrade and a copper roof, and a gate like a small triumphal arch."""
    rng = k.seeded("saddling_meridian")
    house = Part("SaddlingMeridian")
    half, spring, top = 1.30, 2.42, 4.32
    for n, x in enumerate(bays()):
        with house.at((x, 0, 0)):
            arched(house, rng, -BAY / 2, BAY / 2, 0.5, top, half, spring, mat="Limestone", row=0.46, cell=1.1, value=0.10)
            for s in (-1, 1):
                a, b = sorted((s * half, s * BAY / 2))
                house.box((a, b), (0, 0.5), (-0.5, 0.08), "Limestone", 0.02, "yz" + ("X" if s > 0 else "x"), 0.92)
                house.box((min(s * (half - 0.06), s * BAY / 2), max(s * (half - 0.06), s * BAY / 2)), (spring - 0.20, spring), (-0.5, 0.12), "Limestone", 0.02, "z" + ("X" if s > 0 else "x"))
                with house.at((s * half, 0, 0), (0, -90 * s, 0)):
                    lo, hi = (-0.5, 0.0) if s < 0 else (0.0, 0.5)
                    panel(house, lo, hi, 0.5, spring - 0.20, 0.0, "Limestone", 0.80)
                # Half a pilaster at each edge of the bay: two of them make one
                a, b = sorted((s * (BAY / 2 - 0.19), s * BAY / 2))
                house.box((a, b), (0.5, top), (0.0, 0.10), "Limestone", 0.0, "zyY" + ("X" if s > 0 else "x"), 1.0)
            ring(house, 0.0, spring, half, 0.24, -0.5, 0.06, "Limestone", 12, "Limestone")
            house.box((-0.17, 0.17), (spring + half - 0.10, spring + half + 0.42), (0.0, 0.18), "Limestone", 0.03, "z")
            with house.at((0, 4.86, 0.16), (90, 0, 0)):                   # the plate for the number, on the parapet
                house.lathe([(0.29, 0.0), (0.28, 0.05), (0.0, 0.05)], "Trim", 14, 30)
        stall(house, rng, x, "Limestone", "Door", high=4.0, rail="Brass")
        if n in (0, 1, 2, 5, 6, 7):
            tub(house, rng, x + (BAY / 2 if n < 3 else -BAY / 2), 0.75)
    for a, b in ((-END, -GATE / 2), (GATE / 2, END)):
        out = (0.14 if a < 0 else 0, 0.14 if a > 0 else 0)
        house.box((a - out[0], b + out[1]), (top, top + 0.16), (-DEEP, 0.18), "Limestone", 0.03, "y")
        house.box((a - out[0], b + out[1]), (top + 0.16, top + 0.28), (-DEEP, 0.28), "Limestone", 0.03, "y")
        # A parapet, open between solid blocks over the arches
        base, crown = top + 0.28, top + 1.02
        house.box((a, b), (crown - 0.13, crown), (-0.22, 0.20), "Limestone", 0.02, "")
        count = round((b - a) / BAY)
        for i in range(count):
            c = a + (i + 0.5) * BAY
            house.box((c - 0.50, c + 0.50), (base, crown - 0.13), (-0.16, 0.15), "Limestone", 0.0, "yY")
            for edge in ((a + i * BAY) + (0 if i else 0.16), ):
                house.box((edge - 0.16, edge + 0.16), (base, crown - 0.13), (-0.18, 0.17), "Limestone", 0.0, "yY")
            for s in (-1, 1):
                for j in range(3):
                    px = c + s * (0.72 + 0.27 * j)
                    with house.at((px, base, 0)):
                        house.lathe([(0.075, 0.0), (0.045, 0.08), (0.085, 0.28), (0.045, 0.50), (0.07, 0.61)], "Limestone", 6, 50)
        house.box((b - 0.32, b), (base, crown - 0.13), (-0.18, 0.17), "Limestone", 0.0, "yY")
        pitched(house, rng, a, b, top + 0.30, -0.55, -DEEP - 0.1, 6.05, 5, "Copper", 0.7)
    for s in (-1, 1):
        with house.at((s * END, 0, -DEEP / 2), (0, 90 * s, 0)):
            bricks(house, rng, -DEEP / 2, DEEP / 2, 0.0, top, 0.0, "Limestone", 0.46, 1.1, 0.10)
            house.face([(-DEEP / 2 - 0.1, top + 0.28, 0.0), (DEEP / 2 - 0.5, top + 0.28, 0.0), (-0.28, 6.0, 0.0)], "Limestone", tone=0.95)
            window(house, 0.0, 1.5, 3.5, 0.60, 0.0, bars=(1, 2), light=1.2)
    with house.at((0, 0, -DEEP), (0, 180, 0)):
        panel(house, -END, END, 0, top + 0.3, 0.0, "Limestone", 0.9)
    # The gate
    x0, x1, z0, z1 = -GATE / 2, GATE / 2, -DEEP - 0.25, 0.75
    wide, foot, high = 1.55, 2.75, 5.70
    with house.at((0, 0, z1)):
        arched(house, rng, x0, x1, 0.5, high, wide, foot, mat="Limestone", row=0.46, cell=1.1, value=0.10)
        ring(house, 0.0, foot, wide, 0.34, -0.6, 0.08, "Limestone", 14)
        house.box((-0.20, 0.20), (foot + wide - 0.10, foot + wide + 0.56), (0, 0.22), "Limestone", 0.03, "z")
        for s in (-1, 1):
            a, b = sorted((s * wide, s * (x1 + 0.05)))
            house.box((a, b), (0, 0.5), (-0.6, 0.10), "Limestone", 0.02, "yz", 0.92)
            house.box((min(s * (wide - 0.06), s * x1), max(s * (wide - 0.06), s * x1)), (foot - 0.20, foot), (-0.6, 0.10), "Limestone", 0.02, "z")
            for c in (s * (x1 - 0.27),):                                   # a column on each side
                with house.at((c, 0.0, 0.30)):
                    house.box((-0.26, 0.26), (0.0, 0.62), (-0.30, 0.26), "Limestone", 0.02, "yz")
                    house.lathe([(0.23, 0.62), (0.23, 0.72), (0.18, 0.80), (0.185, 2.6), (0.155, 4.98), (0.19, 5.05), (0.20, 5.16)], "Limestone", 12, 40)
                    house.box((-0.25, 0.25), (5.16, 5.30), (-0.30, 0.25), "Limestone", 0.02, "yz")
        for y0, y1, grow in ((5.30, 5.62, 0.50), (5.62, 5.78, 0.60), (5.78, 5.92, 0.72)):
            house.box((x0 - 0.05 - (grow - 0.5), x1 + 0.05 + (grow - 0.5)), (y0, y1), (-0.4, grow + 0.05), "Limestone", 0.02, "")
        # Pediment with a wreath
        peak = 7.25
        house.plate([(x0 - 0.05, 5.92), (x1 + 0.05, 5.92), (0.0, peak)], (-0.3, 0.30), "Limestone", back=False, edge=False, tone=0.93)
        for s in (-1, 1):
            house.beam((s * (x1 + 0.30), 5.94, 0.10), (0.0, peak + 0.13, 0.10), 1.05, 0.17, "Limestone", 0.02, "ab")
        with house.at((0, 6.42, 0.30), (90, 0, 0)):
            house.lathe([(0.42, 0.0), (0.41, 0.09), (0.31, 0.08)], "Brass", 16, 30)
            house.lathe([(0.31, 0.04), (0.0, 0.04)], "White", 16, 30)
        clock(house, 0.0, 6.42, 0.36, 0.29)
    side_walls(house, rng, x0, x1, z0, z1, 4.3, 5.80, "Limestone", 1.1)
    ridge_back(house, rng, x0 - 0.3, x1 + 0.3, z1 - 0.2, z0 - 0.2, 5.86, peak + 0.02, 6, "Copper")
    soffit(house, x0 - 0.3, x1 + 0.3, z0 - 0.2, z1 - 0.4, 5.85, "Limestone")
    passage(house, rng, wide, foot, z0, z1, "Limestone", "Limestone")
    for x in (-END + 0.16, END - 0.16, -GATE / 2 - 0.6, GATE / 2 + 0.6):                          # urns
        with house.at((x, top + 1.02, 0.0)):
            house.lathe([(0.16, 0.0), (0.16, 0.06), (0.07, 0.12), (0.08, 0.20), (0.24, 0.38), (0.27, 0.56), (0.22, 0.62), (0.25, 0.68), (0.0, 0.66)], "Limestone", 10, 40)
    finish("saddling_meridian", [house], 10600)


# --------------------------------------------------------------------------------------------------------------- fences

def fence_cinder():
    """Iron railings on a low brick wall, with a brick post."""
    rng = k.seeded("fence_cinder")
    fence = Part("Fence")
    a, b = -PANEL / 2, PANEL / 2
    for turn in (0, 180):
        with fence.at((0, 0, 0), (0, turn, 0)):
            bricks(fence, rng, a, b, 0, 0.32, 0.13, row=0.16, cell=0.45)
    fence.box((a, b), (0.32, 0.40), (-0.17, 0.17), "Limestone", 0.02, "xXy", along="x")
    for y in (0.52, 1.06):
        fence.box((a, b), (y, y + 0.045), (-0.02, 0.02), "Black", 0.0, "xX")
    for i in range(14):
        x = k.lerp(a + 0.30, b, (i + 0.5) / 14)
        fence.box((x - 0.013, x + 0.013), (0.40, 1.16), (-0.013, 0.013), "Black", 0.0, "yY")
        with fence.at((x, 1.16, 0)):
            fence.lathe([(0.012, 0.0), (0.030, 0.04), (0.0, 0.13)], "Black", 4, 60)
    band(fence, a, a + 0.30, -0.15, 0.15, 0.0, 1.22, 0.0, "Brick", 0.0, "yY")
    fence.box((a - 0.05, a + 0.35), (1.22, 1.30), (-0.20, 0.20), "Limestone", 0.02, "")
    with fence.at((a + 0.15, 1.30, 0)):
        fence.lathe([(0.10, 0.0), (0.05, 0.05), (0.13, 0.15), (0.10, 0.26), (0.0, 0.30)], "Limestone", 8, 50)
    k.shade_by_occlusion([fence], 0.9, reach=0.8)
    k.write("fence_cinder", [fence], 900)


def fence_alder():
    """White boards crossed between two rails."""
    rng = k.seeded("fence_alder")
    fence = Part("Fence")
    a, b = -PANEL / 2, PANEL / 2
    for y in (0.20, 0.98):
        fence.box((a, b), (y, y + 0.10), (-0.035, 0.035), "White", 0.015, "xX", k.vary(rng, 0.04, 0.01), along="x")
    fence.box((a, b), (1.08, 1.12), (-0.075, 0.075), "White", 0.012, "xX", along="x")
    for i in range(2):
        x0, x1 = k.lerp(a + 0.12, b, i / 2), k.lerp(a + 0.12, b, (i + 1) / 2)
        for p, q, z in (((x0, 0.30), (x1, 0.98), 0.012), ((x0, 0.98), (x1, 0.30), -0.012)):
            fence.beam((*p, z), (*q, z), 0.035, 0.085, "White", 0.0)
        if i:
            fence.box((x0 - 0.045, x0 + 0.045), (0.0, 1.08), (-0.045, 0.045), "White", 0.0, "yY")
    fence.box((a, a + 0.15), (0.0, 1.26), (-0.075, 0.075), "White", 0.015, "y", along="y")
    fence.box((a - 0.025, a + 0.175), (1.26, 1.31), (-0.10, 0.10), "Navy", 0.012, "")
    k.shade_by_occlusion([fence], 0.9, reach=0.8)
    k.write("fence_alder", [fence], 700)


def fence_meridian():
    """A clipped hedge between limestone posts, with a rail on it to lean on."""
    rng = k.seeded("fence_meridian")
    fence = Part("Fence")
    a, b = -PANEL / 2, PANEL / 2

    def tone(u, v):
        return k.times((0.92, 1.0, 0.86), rng.uniform(0.72, 0.98))

    line = [(-0.27, 0.0), (-0.29, 0.45), (-0.26, 0.86), (-0.16, 0.95), (0.16, 0.95), (0.26, 0.86), (0.29, 0.45), (0.27, 0.0)]

    def spot(u, v):
        x = k.lerp(a + 0.2, b, u)
        i = min(len(line) - 2, int(v * (len(line) - 1)))
        t = v * (len(line) - 1) - i
        z, y = k.lerp(line[i][0], line[i + 1][0], t), k.lerp(line[i][1], line[i + 1][1], t)
        return x, y + 0.025 * math.sin(x * 9 + z * 14), z + 0.02 * math.sin(x * 13 + y * 7)

    fence.grid(spot, 12, 7, "Hedge", tone=tone, flip=True)
    band(fence, a, a + 0.42, -0.21, 0.21, 0.0, 1.10, 0.0, "Limestone", 0.02, "yY")
    fence.box((a - 0.05, a + 0.47), (0.0, 0.16), (-0.26, 0.26), "Limestone", 0.02, "y")
    fence.box((a - 0.06, a + 0.48), (1.10, 1.21), (-0.27, 0.27), "Limestone", 0.03, "")
    with fence.at((a + 0.21, 1.21, 0)):
        fence.lathe([(0.17, 0.0), (0.08, 0.05), (0.19, 0.20), (0.15, 0.34), (0.0, 0.40)], "Limestone", 10, 50)
    fence.box((a + 0.4, b), (1.02, 1.07), (-0.03, 0.03), "Black", 0.0, "xX")
    fence.box(((a + b) / 2 - 0.02, (a + b) / 2 + 0.02), (0.6, 1.02), (-0.02, 0.02), "Black", 0.0, "yY")
    k.shade_by_occlusion([fence], 0.9, reach=0.8)
    k.write("fence_meridian", [fence], 900)


# ------------------------------------------------------------------------------------------------ the middle of the ring

def fountain():
    """Two iron bowls over a round basin of stone."""
    part = Part("Fountain")
    part.lathe([(1.62, 0.0), (1.62, 0.14), (1.50, 0.20), (1.50, 0.50), (1.62, 0.56), (1.62, 0.66), (1.32, 0.66), (1.30, 0.40)], "Limestone", 24, 35)
    part.lathe([(1.31, 0.46), (0.0, 0.46)], "Pane", 24, 35, tone=1.25)
    part.lathe([(0.34, 0.40), (0.30, 0.62), (0.12, 0.74), (0.09, 1.02), (0.16, 1.12), (0.10, 1.22), (0.20, 1.34), (0.78, 1.46), (0.90, 1.55), (0.86, 1.57), (0.70, 1.50), (0.0, 1.49)], "Black", 20, 40)
    part.lathe([(0.10, 1.49), (0.07, 1.72), (0.12, 1.80), (0.07, 1.90), (0.14, 2.00), (0.42, 2.09), (0.48, 2.15), (0.44, 2.16), (0.0, 2.12)], "Black", 16, 40)
    part.lathe([(0.05, 2.12), (0.04, 2.30), (0.10, 2.38), (0.09, 2.48), (0.0, 2.62)], "Brass", 10, 50)
    finish("fountain", [part], 1700, 1.2)


def tree_bench():
    """A white bench round the foot of a tree."""
    rng = k.seeded("tree_bench")
    part = Part("TreeBench")
    sides, near, far = 8, 0.78, 1.26
    for i in range(sides):
        with part.at((0, 0, 0), (0, 360 / sides * i, 0)):
            t = math.tan(math.pi / sides)
            for j in range(4):
                r0, r1 = k.lerp(near, far, j / 4), k.lerp(near, far, (j + 0.86) / 4)
                y0, y1 = 0.44, 0.475
                part.face([(-r1 * t, y1, r1), (r1 * t, y1, r1), (r0 * t, y1, r0), (-r0 * t, y1, r0)], "White", tone=k.vary(rng, 0.07, 0.02))
                part.face([(-r1 * t, y0, r1), (r1 * t, y0, r1), (r1 * t, y1, r1), (-r1 * t, y1, r1)], "White", tone=0.92)
            for y in (0.66, 0.82, 0.98):       # the back, leaning toward the trunk
                r = near - 0.02 - (y - 0.5) * 0.18
                part.box((-r * t, r * t), (y, y + 0.10), (r - 0.03, r), "White", 0.0, "xX", k.vary(rng, 0.06, 0.02))
            part.box((far * t - 0.04, far * t + 0.04), (0.0, 0.44), (far - 0.12, far - 0.04), "White", 0.0, "yY")
            r = near - 0.06
            part.beam((r * t, 0.0, r + 0.05), (r * t * 0.86, 1.10, r * 0.86), 0.07, 0.07, "White", 0.0, "b")
    finish("tree_bench", [part], 900, 1.0)


def plinth():
    """A limestone block with steps, for a statue. Its top is 1.9 m up."""
    part = Part("Plinth")
    for y0, y1, x, z, tone in ((0.0, 0.18, 1.75, 1.10, 0.94), (0.18, 0.36, 1.55, 0.90, 0.97), (0.36, 0.56, 1.36, 0.72, 1.0)):
        part.box((-x, x), (y0, y1), (-z, z), "Limestone", 0.03, "y", tone)
    part.box((-1.22, 1.22), (0.56, 1.66), (-0.58, 0.58), "Limestone", 0.02, "yY")
    for y0, y1, grow in ((1.66, 1.74, 0.05), (1.74, 1.84, 0.13), (1.84, 1.90, 0.08)):
        part.box((-1.22 - grow, 1.22 + grow), (y0, y1), (-0.58 - grow, 0.58 + grow), "Limestone", 0.02, "")
    for turn in (0, 180):
        with part.at((0, 0, 0), (0, turn, 0)):
            part.box((-0.62, 0.62), (0.90, 1.34), (0.58, 0.61), "Brass", 0.01, "z")
    finish("plinth", [part], 700, 1.2)


MODELS = {"saddling_cinder": saddling_cinder, "saddling_alder": saddling_alder, "saddling_meridian": saddling_meridian,
          "fence_cinder": fence_cinder, "fence_alder": fence_alder, "fence_meridian": fence_meridian,
          "fountain": fountain, "tree_bench": tree_bench, "plinth": plinth}

if __name__ == "__main__":
    k.run(MODELS)
