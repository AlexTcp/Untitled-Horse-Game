"""The pavilion where horses are sold (Blender 4.0).

blender --background --factory-startup --python tools/blender/env/build_sales.py [-- sales_wall sales_rostrum ...]
Axes and shapes: see envkit.py.

It has eight sides, `WIDE` metres each, round a ring of sand; the middle of the ring is the middle of the house, and the
walls stand `REACH` metres from it. `sales_wall` and `sales_door` are one side each, seen from inside: x = 0 is its middle,
z = 0 the face of the wall, and the ring lies at +z. `sales_door` has the great door through which the horses come, slid
open. `sales_post` stands in a corner between two sides and carries a beam of the roof to the middle. `sales_rostrum` is
the high desk of the auctioneer before the back wall, with a board over it on which the game writes the lot and its price.
`sales_wheel` hangs over the ring: a cart wheel with eight lamps, x = z = 0 its middle, y = 0 its rim. `sales_kerb` is the
padded edge of the ring, and `sales_stand` one eighth-and-a-bit of the steps for the buyers, round the middle of the ring at
the origin and symmetrical to +z.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import envkit as k
from envkit import Part, Vector

WIDE = 8.4
HALF = WIDE / 2
REACH = HALF / math.tan(math.radians(22.5))
RAIL, BEAM, PLATE, RIDGE = 1.45, 4.10, 6.05, 9.30      # heights: panels, the beam over the boards, the wall's top, the roof's
KERB = 5.0                                             # radius of the ring
STAND = (5.95, 39.0, 3)                                # where the buyers' steps begin, how many degrees they take, and how many there are
STEP, TREAD = 0.30, 0.95


def finish(name, parts, budget, reach=1.6, strength=0.95, floor=True):
    k.shade_by_occlusion(parts, strength, reach=reach, floor=floor)
    k.write(name, parts, budget)


# ------------------------------------------------------------------------------------------------------------ the walls

def boards(part, rng, x0, x1, y0, y1, z=0.0, mat="Siding", wide=0.30, tone=0.92):
    """Upright boards, with a dark line between them."""
    n = max(1, round((x1 - x0) / wide))
    for i in range(n):
        a, b = k.lerp(x0, x1, i / n), k.lerp(x0, x1, (i + 1) / n)
        part.face([(a + 0.012, y0, z), (b - 0.012, y0, z), (b - 0.012, y1, z), (a + 0.012, y1, z)], mat, tone=k.vary(rng, 0.20, 0.04, tone))
        part.face([(b - 0.012, y0, z - 0.012), (b + 0.012, y0, z - 0.012), (b + 0.012, y1, z - 0.012), (b - 0.012, y1, z - 0.012)], mat, tone=0.38)


def panels(part, rng, x0, x1, n, y1=RAIL):
    """Painted panels up to the height of a horse's chest, with a brass rail on top."""
    part.box((x0, x1), (0.0, 0.20), (0.0, 0.07), "Panel", 0.0, "xXyz")
    part.face([(x0, 0.20, 0.0), (x1, 0.20, 0.0), (x1, y1, 0.0), (x0, y1, 0.0)], "Door", tone=0.80)
    for y in (0.26, y1 - 0.16):
        part.box((x0, x1), (y, y + 0.13), (0.004, 0.045), "Door", 0.0, "xXz")
    for i in range(n + 1):
        x = k.lerp(x0 + 0.06, x1 - 0.06, i / n)
        part.box((x - 0.06, x + 0.06), (0.392, y1 - 0.162), (0.004, 0.044), "Door", 0.0, "yYz", k.vary(rng, 0.06, 0.01))
    part.box((x0, x1), (y1 - 0.02, y1 + 0.05), (0.0, 0.11), "Wood", 0.012, "xXz", along="x")
    part.tube([(x0, y1 + 0.02, 0.17), (x1, y1 + 0.02, 0.17)], 0.024, "Brass", 6)
    for i in range(n):
        x = k.lerp(x0, x1, (i + 0.5) / n)
        part.box((x - 0.018, x + 0.018), (y1 - 0.005, y1 + 0.035), (0.112, 0.165), "Brass", 0.0, "zZ")


def window(part, x0, x1, y0, y1):
    """High up: four panes across and two up."""
    part.face([(x0, y0, -0.09), (x1, y0, -0.09), (x1, y1, -0.09), (x0, y1, -0.09)], "Pane", unshaded=True)
    for a, b, c, d in ((x0 - 0.08, x0, y0 - 0.08, y1 + 0.08), (x1, x1 + 0.08, y0 - 0.08, y1 + 0.08)):
        part.box((a, b), (c, d), (-0.10, 0.05), "Wood", 0.0, "z")
    for c, d in ((y0 - 0.08, y0), (y1, y1 + 0.08)):
        part.box((x0 + 0.002, x1 - 0.002), (c, d), (-0.10, 0.05), "Wood", 0.0, "xXz")
    for i in (1, 2, 3):
        x = k.lerp(x0, x1, i / 4)
        part.box((x - 0.018, x + 0.018), (y0 + 0.002, y1 - 0.002), (-0.085, -0.045), "Wood", 0.0, "yYz")
    y = (y0 + y1) / 2
    part.box((x0 + 0.002, x1 - 0.002), (y - 0.018, y + 0.018), (-0.083, -0.050), "Wood", 0.0, "xXz")


def above(part, rng):
    """Every side from the beam up: windows between boards, and the boards of the roof that rises to the middle."""
    part.box((-HALF, HALF), (BEAM, BEAM + 0.30), (-0.02, 0.16), "Wood", 0.02, "xXz", 0.82, along="x")
    low, high = BEAM + 0.30, PLATE - 0.02
    cuts = [-HALF, -3.55, -1.45, -1.05, 1.05, 1.45, 3.55, HALF]
    for i in range(0, 8, 2):
        boards(part, rng, cuts[i], cuts[i + 1], low, high, tone=0.72)
    for i in (1, 3, 5):
        window(part, cuts[i] + 0.08, cuts[i + 1] - 0.08, low + 0.22, high - 0.20)
        for y0, y1 in ((low, low + 0.138), (high - 0.118, high)):
            part.face([(cuts[i], y0, 0.0), (cuts[i + 1], y0, 0.0), (cuts[i + 1], y1, 0.0), (cuts[i], y1, 0.0)], "Siding", tone=0.62)
    part.box((-HALF, HALF), (PLATE, PLATE + 0.32), (-0.02, 0.22), "Wood", 0.02, "xXz", 0.75, along="x")
    # The roof from below, in boards that run round the house
    rows = 9
    for i in range(rows):
        a, b = i / rows, (i + 1) / rows
        y0, y1 = k.lerp(PLATE + 0.32, RIDGE, a), k.lerp(PLATE + 0.32, RIDGE, b)
        z0, z1 = REACH * a, REACH * b
        w0, w1 = HALF * (1 - a), HALF * (1 - b)
        points = [(-w0, y0, z0), (w0, y0, z0), (w1, y1, z1), (-w1, y1, z1)] if w1 > 0.01 else [(-w0, y0, z0), (w0, y0, z0), (0, y1, z1)]
        part._facing(points, "Siding", None, Vector((0, -1, 0.3)), k.vary(rng, 0.16, 0.03, 0.55))


def side():
    rng = k.seeded("sales_wall")
    part = Part("SalesWall")
    panels(part, rng, -HALF, HALF, 8)
    boards(part, rng, -HALF, HALF, RAIL + 0.05, BEAM)
    above(part, rng)
    finish("sales_wall", [part], 3200)


def door():
    """The way in. Behind it a passage with straw on the floor, and the evening."""
    rng = k.seeded("sales_door")
    part = Part("SalesDoor")
    w, top = 1.75, 3.45
    for x0, x1, n in ((-HALF, -w - 0.16, 2), (w + 0.16, HALF, 2)):
        panels(part, rng, x0, x1, n)
        boards(part, rng, x0, x1, RAIL + 0.05, BEAM)
    boards(part, rng, -w - 0.16, w + 0.16, top + 0.17, BEAM)
    for a, b in ((-w - 0.16, -w), (w, w + 0.16)):
        part.box((a, b), (0.0, top + 0.16), (-0.12, 0.08), "Trim", 0.0, "yz", 0.90)
    part.box((-w + 0.002, w - 0.002), (top, top + 0.16), (-0.12, 0.08), "Trim", 0.0, "xXz", 0.90)
    # The passage
    deep = -3.2
    for s in (-1, 1):
        for i in range(8):
            a, b = k.lerp(0, top, i / 8), k.lerp(0, top, (i + 1) / 8)
            part._facing([(s * w, a, -0.12), (s * w, a, deep), (s * w, b, deep), (s * w, b, -0.12)], "Siding", None, Vector((-s, 0, 0)), k.vary(rng, 0.2, 0.03, 0.62))
    part.face([(-w, top, -0.12), (-w, top, deep), (w, top, deep), (w, top, -0.12)], "Wood", tone=0.45)
    part.face([(-w, 0.012, 0.0), (w, 0.012, 0.0), (w, 0.012, deep), (-w, 0.012, deep)], "Straw", tone=0.55)
    # The evening, outside: the game lights it
    part.face([(-w, 0, deep), (w, 0, deep), (w, top, deep), (-w, top, deep)], "Pane", unshaded=True)
    # The door, pushed aside on its rail
    part.box((-HALF + 0.1, w + 0.3), (top + 0.27, top + 0.33), (0.09, 0.14), "Iron", 0.0, "z")
    a, b = -HALF + 0.12, -w - 0.20
    part.box((a, b), (0.06, top + 0.20), (0.115, 0.165), "Door", 0.0, "", 0.95)
    for y in (0.10, 1.70, top + 0.02):
        part.box((a + 0.01, b - 0.01), (y, y + 0.15), (0.166, 0.195), "Trim", 0.0, "z", 0.92)
    for x in (a + 0.01, b - 0.15):
        for y0, y1 in ((0.252, 1.698), (1.852, top + 0.018)):
            part.box((x, x + 0.14), (y0, y1), (0.166, 0.194), "Trim", 0.0, "yYz", 0.92)
    for y0, y1 in ((0.27, 1.68), (1.87, top)):
        part.beam((a + 0.17, y0, 0.180), (b - 0.17, y1, 0.180), 0.024, 0.13, "Trim", 0.0, skip="X", tone=0.92)
    for x in (a + 0.3, b - 0.3):
        with part.at((x, top + 0.36, 0.118), (90, 0, 0)):
            part.lathe([(0.0, 0.0), (0.075, 0.0), (0.075, 0.04), (0.0, 0.04)], "Black", 10, 40)
        part.box((x - 0.02, x + 0.02), (top + 0.20, top + 0.36), (0.166, 0.176), "Black", 0.0, "z")
    above(part, rng)
    finish("sales_door", [part], 3600)


def post():
    """In a corner: the timber that carries the roof, with a lamp on it. The ring lies at +z."""
    rng = k.seeded("sales_post")
    part = Part("SalesPost")
    part.box((-0.21, 0.21), (0.0, 0.34), (-0.20, 0.24), "Stone", 0.03, "yz")
    part.box((-0.16, 0.16), (0.342, PLATE + 0.3), (-0.16, 0.18), "Wood", 0.025, "yYz", 0.95, along="y")
    corner = REACH / math.cos(math.radians(22.5))
    rise = (RIDGE - PLATE - 0.32) / corner
    part.beam((0, PLATE + 0.26, -0.05), (0, PLATE + 0.26 + rise * (corner - 0.9), corner - 0.9), 0.22, 0.34, "Wood", 0.02, "b", tone=0.80)
    # A tie across, and a brace under it
    part.beam((0, PLATE - 0.05, 0.19), (0, PLATE - 0.05, 3.3), 0.18, 0.24, "Wood", 0.02, "b", tone=0.86)
    part.beam((0, 4.25, 0.185), (0, PLATE - 0.20, 1.75), 0.14, 0.18, "Wood", 0.015, tone=0.92)
    part.beam((0, PLATE + 0.08, 3.05), (0, PLATE + 0.18 + rise * 3.05, 3.05), 0.16, 0.18, "Wood", 0.015, tone=0.86, up=(0, 0, 1))
    lamp(part, 0.0, 3.05, 0.18)
    finish("sales_post", [part], 900)


def lamp(part, x, y, z):
    """A stable lamp on a short arm."""
    part.tube([(x, y + 0.52, z), (x, y + 0.60, z + 0.16), (x, y + 0.52, z + 0.32)], 0.016, "Black", 6)
    with part.at((x, y, z + 0.32)):
        part.lathe([(0.0, 0.0), (0.10, 0.0), (0.11, 0.05), (0.075, 0.07)], "Brass", 10, 40)
        part.lathe([(0.072, 0.072), (0.100, 0.15), (0.090, 0.27), (0.062, 0.33)], "Flame", 10, 180)
        part.lathe([(0.070, 0.332), (0.115, 0.36), (0.050, 0.43), (0.045, 0.48), (0.0, 0.50)], "Brass", 10, 40)


# ------------------------------------------------------------------------------------------------------------ the desk

def cabinet(part, rng, x0, x1, y0, y1, z, insets):
    """The front of a desk: a timber frame round green panels with a brass line in them."""
    part.box((x0, x1), (y0, y1), (z - 0.60, z), "Wood", 0.0, "yYzZ", 0.62)
    n = insets
    for y in (y0, y1 - 0.15):
        part.box((x0, x1), (y, y + 0.15), (z - 0.02, z + 0.035), "Wood", 0.008, "xXz", 0.74, along="x")
    for i in range(n + 1):
        x = k.lerp(x0 + 0.075, x1 - 0.075, i / n)
        part.box((x - 0.075, x + 0.075), (y0 + 0.152, y1 - 0.152), (z - 0.02, z + 0.034), "Wood", 0.008, "yYz", k.vary(rng, 0.08, 0.02, 0.74), along="y")
    for i in range(n):
        a, b = k.lerp(x0 + 0.075, x1 - 0.075, i / n) + 0.075, k.lerp(x0 + 0.075, x1 - 0.075, (i + 1) / n) - 0.075
        c, d = y0 + 0.15, y1 - 0.15
        part.face([(a, c, z - 0.012), (b, c, z - 0.012), (b, d, z - 0.012), (a, d, z - 0.012)], "Door", tone=0.86)
        m = 0.07
        for p, q in (((a + m, c + m), (b - m, c + m)), ((b - m, c + m), (b - m, d - m)), ((b - m, d - m), (a + m, d - m)), ((a + m, d - m), (a + m, c + m))):
            part.beam((*p, z - 0.004), (*q, z - 0.004), 0.016, 0.016, "Brass", 0.0)


def horseshoe(part, x, y, z, r, mat="Brass"):
    """Open side up, as it has to hang."""
    path = [(x + math.sin(a) * r * (1.0 - 0.10 * abs(a) ** 2 / 6), y - math.cos(a) * r * 1.12, z) for a in [math.radians(-150 + 300 * i / 18) for i in range(19)]]
    part.sweep(path, [(-0.030, -0.095 * r / 0.42), (0.030, -0.095 * r / 0.42), (0.030, 0.095 * r / 0.42), (-0.030, 0.095 * r / 0.42)], mat, up=(0, 0, 1), ends="ab")
    for a in (-95, -65, -35, 35, 65, 95):
        t = math.radians(a)
        px, py = x + math.sin(t) * r * 0.99, y - math.cos(t) * r * 1.12
        part.box((px - 0.014, px + 0.014), (py - 0.014, py + 0.014), (z + 0.031 * 1.0 + 0.066 * r / 0.42, z + 0.034 + 0.066 * r / 0.42), "Black", 0.0, "z")


def desk_lamp(part, x, y, z):
    """Brass, with a green shade."""
    with part.at((x, y, z)):
        part.lathe([(0.0, 0.0), (0.085, 0.0), (0.075, 0.025), (0.014, 0.04), (0.012, 0.27), (0.0, 0.27)], "Brass", 9, 40)
        part.box((-0.16, 0.16), (0.262, 0.272), (-0.05, 0.05), "Flame", 0.0, "Y")
        part.grid(lambda u, v: (-0.17 + 0.34 * u, 0.268 + 0.085 * math.sin(math.pi * v), 0.085 * math.cos(math.pi * v)), 1, 6, "Iron", tone=1.4)
        part.grid(lambda u, v: (0.17 - 0.34 * u, 0.264 + 0.080 * math.sin(math.pi * v), 0.080 * math.cos(math.pi * v)), 1, 6, "Trim", tone=0.9)


def rostrum():
    rng = k.seeded("sales_rostrum")
    part = Part("SalesRostrum")
    # A step all along, and a runner of plants to keep the horses off the wood
    part.box((-2.85, 2.85), (0.0, 0.24), (-1.70, 0.42), "Panel", 0.02, "yz")
    cabinet(part, rng, -1.20, 1.20, 0.242, 2.30, 0.24, 1)
    part.box((-1.30, 1.30), (2.302, 2.40), (-0.35, 0.36), "Wood", 0.02, "z", 0.86)
    part.box((-1.32, 1.32), (2.402, 2.425), (-0.36, 0.38), "Brass", 0.0, "yz")
    horseshoe(part, 0.0, 1.31, 0.25, 0.46)
    for s in (-1, 1):
        x0, x1 = sorted((s * 1.202, s * 2.70))
        cabinet(part, rng, x0, x1, 0.242, 1.62, 0.02, 2)
        a, b = sorted((s * 1.204, s * 2.78))
        part.box((a, b), (1.622, 1.71), (-0.50, 0.12), "Wood", 0.02, "z", 0.86)
        desk_lamp(part, s * 2.35, 1.712, -0.16)
        # The side of the middle desk over the low one
        part._facing([(s * 1.20, 1.712, -0.36), (s * 1.20, 1.712, 0.24), (s * 1.20, 2.30, 0.24), (s * 1.20, 2.30, -0.36)], "Wood", None, Vector((s, 0, 0)), 0.70)
    # The slope he reads from, a lamp and a microphone
    part.face([(-0.42, 2.44, 0.26), (0.42, 2.44, 0.26), (0.42, 2.62, -0.10), (-0.42, 2.62, -0.10)], "Wood", tone=0.92)
    part.box((-0.42, 0.42), (2.426, 2.445), (0.25, 0.275), "Wood", 0.0, "yz")
    for s in (-1, 1):
        part._facing([(s * 0.42, 2.426, 0.26), (s * 0.42, 2.44, 0.26), (s * 0.42, 2.62, -0.10), (s * 0.42, 2.426, -0.10)], "Wood", None, Vector((s, 0, 0)), 0.8)
    part.face([(-0.17, 2.468, 0.222), (0.17, 2.468, 0.222), (0.17, 2.596, -0.034), (-0.17, 2.596, -0.034)], "Plate", tone=1.0)
    desk_lamp(part, 0.92, 2.426, 0.02)
    part.tube([(-0.62, 2.43, 0.10), (-0.62, 2.62, 0.10), (-0.56, 2.80, 0.08), (-0.40, 2.90, 0.04)], 0.012, "Black", 6)
    part.ball((-0.37, 2.905, 0.035), 0.042, "Black", 8, 5)
    # What they stand on
    part.face([(-1.20, 1.25, 0.20), (1.20, 1.25, 0.20), (1.20, 1.25, -1.62), (-1.20, 1.25, -1.62)], "Wood", tone=0.7)
    for s in (-1, 1):
        a, b = sorted((s * 1.20, s * 2.70))
        part.face([(a, 0.75, 0.0), (b, 0.75, 0.0), (b, 0.75, -1.62), (a, 0.75, -1.62)], "Wood", tone=0.7)
    # The panel behind it, with columns and a gable
    y1 = 4.66
    part.box((-2.85, 2.85), (0.242, y1), (-1.80, -1.70), "Wood", 0.0, "yYz", 0.70)
    for i in range(1, 9):
        x = k.lerp(-2.85, 2.85, i / 9)
        part.box((x - 0.010, x + 0.010), (0.25, 3.18), (-1.699, -1.690), "Panel", 0.0, "yYz")
    for x in (-2.72, -1.52, 1.52, 2.72):
        part.box((x - 0.13, x + 0.13), (0.245, 0.50), (-1.698, -1.54), "Wood", 0.012, "yz", 0.92)
        part.box((x - 0.10, x + 0.10), (0.502, y1 - 0.20), (-1.698, -1.58), "Wood", 0.015, "yYz", 0.96, along="y")
        part.box((x - 0.13, x + 0.13), (y1 - 0.198, y1 - 0.10), (-1.698, -1.55), "Brass", 0.0, "z")
        part.box((x - 0.15, x + 0.15), (y1 - 0.098, y1 - 0.002), (-1.698, -1.52), "Wood", 0.0, "z", 0.92)
    # The board for the lot, dark, in a frame
    part.face([(-1.36, 3.28, -1.655), (1.36, 3.28, -1.655), (1.36, 4.30, -1.655), (-1.36, 4.30, -1.655)], "Panel", tone=0.62)
    for a, b, c, d in ((-1.36, 1.36, 3.20, 3.278), (-1.36, 1.36, 4.302, 4.38)):
        part.box((a, b), (c, d), (-1.698, -1.60), "Brass", 0.0, "z")
    # The entablature with the name of the house, and the gable over it
    part.box((-3.05, 3.05), (y1, y1 + 0.52), (-1.86, -1.50), "Panel", 0.0, "z")
    part.box((-3.12, 3.12), (y1 + 0.522, y1 + 0.62), (-1.90, -1.42), "Wood", 0.012, "z", 0.95)
    part.box((-3.12, 3.12), (y1 - 0.07, y1 - 0.002), (-1.698, -1.46), "Brass", 0.0, "z")
    tip, foot = y1 + 1.72, y1 + 0.622
    part.plate([(-2.95, foot), (2.95, foot), (0.0, tip - 0.10)], (-1.80, -1.62), "Door", back=False, edge=False, tone=0.75)
    for s in (-1, 1):
        part.beam((s * 3.16, foot + 0.045, -1.64), (0.0, tip + 0.03, -1.64), 0.44, 0.10, "Wood", 0.0, tone=0.95, up=(0, 1, 0))
        part.beam((s * 2.90, foot + 0.02, -1.415), (0.0, tip - 0.035, -1.415), 0.02, 0.035, "Brass", 0.0)
    horseshoe(part, 0.0, foot + 0.44, -1.60, 0.27)
    # Boxes with flowers at the foot
    import foliage
    for s in (-1, 1):
        a, b = sorted((s * 1.45, s * 2.55))
        part.box((a, b), (0.242, 0.50), (0.08, 0.38), "Wood", 0.012, "yY", 0.90)
        part.face([(a, 0.47, 0.38), (b, 0.47, 0.38), (b, 0.47, 0.08), (a, 0.47, 0.08)], "Soil")
        for i in range(4):
            foliage.posy(part, rng, (k.lerp(a, b, (i + 0.5) / 4), 0.52, 0.23), 0.17, 0.15, 14, ["#F6ECD8", "#C94A52", "#F2D9B0", "#A32C3B"], 0.052)
    finish("sales_rostrum", [part], 7200, reach=1.2)


# --------------------------------------------------------------------------------------------------- lamp, ring and steps

def wheel():
    """A cart wheel with lamps, as wide as a horse is long."""
    rng = k.seeded("sales_wheel")
    part = Part("SalesWheel")
    r = 1.24
    part.lathe([(r - 0.09, 0.0), (r, 0.0), (r, 0.13), (r - 0.09, 0.13), (r - 0.09, 0.0)], "Wood", 32, 40, tone=0.95)
    part.lathe([(r + 0.002, 0.02), (r + 0.014, 0.02), (r + 0.014, 0.12), (r + 0.002, 0.12)], "Black", 32, 40)
    part.lathe([(0.0, -0.10), (0.10, -0.08), (0.17, 0.0), (0.17, 0.14), (0.10, 0.24), (0.0, 0.26)], "Wood", 14, 40, tone=0.85)
    for i in range(12):
        c, s = k.polar(1.0, 30 * i + 7.5)
        part.beam((c * 0.16, 0.07, s * 0.16), (c * (r - 0.09), 0.07, s * (r - 0.09)), 0.055, 0.07, "Wood", 0.0, tone=k.vary(rng, 0.12, 0.02))
    for i in range(8):
        c, s = k.polar(r - 0.05, 45 * i)
        with part.at((c, 0.0, s)):
            part.lathe([(0.0, -0.20), (0.045, -0.185), (0.062, -0.13), (0.050, -0.08), (0.028, -0.05)], "Flame", 9, 180)
            part.lathe([(0.030, -0.062), (0.150, -0.075), (0.120, -0.045), (0.040, -0.002), (0.0, 0.0)], "Iron", 12, 60, tone=1.2)
    for i in range(4):
        c, s = k.polar(1.0, 90 * i + 45)
        part.tube([(c * (r - 0.05), 0.14, s * (r - 0.05)), (0.0, 1.75, 0.0)], 0.012, "Black", 5)
    part.tube([(0, 1.72, 0), (0, 4.6, 0)], 0.016, "Black", 6)
    finish("sales_wheel", [part], 3400, floor=False)


def kerb():
    """The padded edge of the ring."""
    part = Part("SalesKerb")
    steps = 60
    part.lathe([(KERB + 0.18, 0.0), (KERB + 0.18, 0.21)], "Wood", steps, 40, tone=0.8)
    part.lathe([(KERB + 0.20, 0.205), (KERB + 0.215, 0.26), (KERB + 0.17, 0.335), (KERB + 0.06, 0.37), (KERB - 0.06, 0.37), (KERB - 0.17, 0.335), (KERB - 0.215, 0.26), (KERB - 0.20, 0.205)], "Pad", steps, 80)
    part.lathe([(KERB - 0.18, 0.21), (KERB - 0.18, 0.0)], "Wood", steps, 40, tone=0.8)
    # Brass where the leather is joined
    for i in range(12):
        with part.at((0, 0, 0), (0, 30 * i + 15, 0)):
            rows = [(KERB + 0.225, 0.20), (KERB + 0.235, 0.26), (KERB + 0.185, 0.345), (KERB + 0.06, 0.382), (KERB - 0.06, 0.382), (KERB - 0.185, 0.345), (KERB - 0.235, 0.26), (KERB - 0.225, 0.20)]
            for (ra, ya), (rb, yb) in zip(rows, rows[1:]):
                part.face([(-0.035, ya, ra), (0.035, ya, ra), (0.035, yb, rb), (-0.035, yb, rb)], "Brass")
    finish("sales_kerb", [part], 2600, reach=0.6)


def spot(r, degrees, y):
    a = math.radians(degrees)
    return Vector((math.sin(a) * r, y, math.cos(a) * r))


def stand():
    """Steps for the buyers behind a panelled barrier, and a rail to lean on."""
    rng = k.seeded("sales_stand")
    part = Part("SalesStand")
    first, wide, rows = STAND
    n = 6
    cuts = [-wide / 2 + wide * i / n for i in range(n + 1)]
    inner = first + 0.10
    for row in range(rows):
        r0, y = inner + 0.02 + row * TREAD, (row + 1) * STEP - 0.10
        r1 = r0 + TREAD + (0.35 if row == rows - 1 else 0)
        for a, b in zip(cuts, cuts[1:]):
            # Boards round the ring: three to a step
            for i in range(3):
                p, q = k.lerp(r0, r1, i / 3), k.lerp(r0, r1, (i + 1) / 3)
                part._facing([spot(p, a, y), spot(p, b, y), spot(q, b, y), spot(q, a, y)], "Wood", None, Vector((0, 1, 0)), k.vary(rng, 0.18, 0.03, 0.80))
            if row:
                part._facing([spot(r0, a, y - STEP), spot(r0, b, y - STEP), spot(r0, b, y), spot(r0, a, y)], "Panel", None, -spot(1, (a + b) / 2, 0), 0.9)
    for end in (0, -1):
        for row in range(rows):
            r0, y = inner + 0.02 + row * TREAD, (row + 1) * STEP - 0.10
            a = cuts[end]
            part._facing([spot(r0, a, 0), spot(r0 + TREAD, a, 0), spot(r0 + TREAD, a, y), spot(r0, a, y)], "Panel", None, spot(1, a + (90 if end else -90), 0), 0.8)
    # The barrier: panels between posts, a rail of wood and one of brass
    top = 1.02
    for a, b in zip(cuts, cuts[1:]):
        for r, sign, tone in ((first, -1, 0.92), (first + 0.08, 1, 0.70)):
            part._facing([spot(r, a, 0), spot(r, b, 0), spot(r, b, top), spot(r, a, top)], "Door", None, spot(sign, (a + b) / 2, 0), tone)
        for y0, y1 in ((0.0, 0.16), (top - 0.13, top - 0.01)):
            part._facing([spot(first - 0.03, a, y0), spot(first - 0.03, b, y0), spot(first - 0.03, b, y1), spot(first - 0.03, a, y1)], "Wood", None, -spot(1, (a + b) / 2, 0), 0.82)
            part._facing([spot(first - 0.03, a, y1), spot(first - 0.03, b, y1), spot(first, b, y1), spot(first, a, y1)], "Wood", None, Vector((0, 1, 0)), 0.82)
        m = 0.9
        p, q = a + m, b - m
        for c, d, e, f in ((p, 0.25, q, 0.25), (q, 0.25, q, 0.80), (q, 0.80, p, 0.80), (p, 0.80, p, 0.25)):
            part.beam(spot(first - 0.004, c, d), spot(first - 0.004, e, f), 0.016, 0.016, "Brass", 0.0, up=(0, 1, 0) if d == f else (1, 0, 0))
    for a in cuts:
        with part.at((0, 0, 0), (0, a, 0)):
            part.box((-0.05, 0.05), (0.162, top - 0.132), (first - 0.045, first - 0.001), "Wood", 0.008, "yYZ", 0.88, along="y")
    line = [cuts[0] + (cuts[-1] - cuts[0]) * i / 12 for i in range(13)]
    part.sweep([spot(first + 0.04, a, top + 0.035) for a in line], [(-0.11, -0.035), (0.11, -0.035), (0.11, 0.035), (-0.11, 0.035)], "Wood", ends="ab", tone=0.95)
    part.tube([spot(first - 0.02, a, top + 0.17) for a in line], 0.022, "Brass", 7, "ab")
    for a in cuts:
        p = spot(first - 0.02, a, 0)
        part.box((p.x - 0.013, p.x + 0.013), (top + 0.072, top + 0.15), (p.z - 0.013, p.z + 0.013), "Brass", 0.0, "yY")
    finish("sales_stand", [part], 1500, reach=1.0)


MODELS = {"sales_wall": side, "sales_door": door, "sales_post": post, "sales_rostrum": rostrum, "sales_wheel": wheel, "sales_kerb": kerb, "sales_stand": stand}

if __name__ == "__main__":
    k.run(MODELS)
