"""Old timber and iron grandstand in 12 m modules: a plain one to repeat and a pavilion for the ends (Blender 4.0).

blender --background --factory-startup --python tools/blender/env/build_stand.py [-- grandstand_mid grandstand_end]
Axes and shapes: see envkit.py. x = 0 is the middle of the module, z = 0 its front wall, and the track is at +z.

`grandstand_end` is the right-hand end (its outer side is +x). The left-hand end is the same piece mirrored, scale x -1.
Iron columns stand 4 m apart: at -2 and 2, and one shared by two modules on every joint (each holds half of it).
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import envkit as k
from envkit import Part, courses, lean

HALF = 6.0
DECK, WALK = 1.55, 1.70               # height and depth of the walkway along the front
ROWS, TREAD, RISE = 9, 0.80, 0.40     # the seating steps
AISLE = 0.62                          # half the width of the stairs in the middle of the module
TOP = DECK + ROWS * RISE              # the promenade behind the last row
SEATS_END = -(WALK + ROWS * TREAD)
FRONT_LINE, BACK_LINE, REAR = -1.35, SEATS_END - 0.45, -11.2
PLATE = 8.15                          # underside of the beam on the columns
EAVE_Y, EAVE_Z = 7.20, 1.10           # the front edge of the roof
PITCH = 0.55
RIDGE_Z = -5.5
RIDGE_Y = EAVE_Y + (EAVE_Z - RIDGE_Z) * PITCH
REAR_EAVE_Z = -12.1
THICK = 0.14

BURGUNDY, CREAM, GREEN = "#8A2433", "#F8EED8", "#2E5A3E"


def row(i):
    """(height, front) of seating step i, counted from 0."""
    return DECK + (i + 1) * RISE, -(WALK + i * TREAD)


def roof_y(z):
    return EAVE_Y + (EAVE_Z - z) * PITCH if z > RIDGE_Z else RIDGE_Y - (RIDGE_Z - z) * PITCH


# -------------------------------------------------------------------------------------------------- repeated details

def column(part, x, z, foot, top, half=0, sides=8, plain=False):
    """A slim cast-iron column. half: -1 or 1 keeps only that side of it, for a column on the joint of two modules."""
    span = {0: (0, 360), 1: (-90, 90), -1: (90, 270)}[half]
    count = sides if half == 0 else sides // 2
    with part.at((x, 0, z)):
        if plain:
            part.lathe([(0.10, foot), (0.085, foot + 0.5), (0.075, top - 0.12), (0.12, top)], "Iron", count, 40, span)
            return
        part.lathe([(0.19, foot), (0.19, foot + 0.34), (0.112, foot + 0.50), (0.080, top - 0.52)], "Iron", count, 30, span)
        part.lathe([(0.080, top - 0.52), (0.118, top - 0.48), (0.090, top - 0.42), (0.175, top - 0.16), (0.175, top)],
                   "Trim", count, 40, span)


def bracket(part, reach, drop, thick=0.055, steps=4, ring=True, mat="Iron"):
    """A curved iron bracket in the corner between a column (x = 0) and the beam above it (y = 0)."""
    outer = [(reach - x, -drop + y) for x, y in k.arc(0, 0, reach, drop, 0, 90, steps)]
    inner = [(reach - x, -drop + y) for x, y in k.arc(0, 0, reach - 0.085, drop - 0.085, 0, 90, steps)]
    part.ribbon(inner, outer, (-thick / 2, thick / 2), mat, crease=80, ends="ab")
    if ring:
        r = 0.115 * drop
        c = (0.27 * reach, -0.27 * drop)
        a, b = k.arc(*c, r, r, 0, 360, 6), k.arc(*c, r - 0.035, r - 0.035, 0, 360, 6)
        part.ribbon(b, a, (-0.004, 0.004), mat, inside=False, outside=False)


def outrigger(part, x, half):
    """The curved iron arm that reaches forward from a column to carry the eave."""
    top, reach, drop = roof_y(0.72) - 0.30, 2.0, 1.25
    a, b = {0: (-0.03, 0.03), 1: (0.0, 0.03), -1: (-0.03, 0.0)}[half]
    with part.at((x, top, FRONT_LINE + 0.07), (0, -90, 0)):
        outer = [(reach - u, -drop + v) for u, v in k.arc(0, 0, reach, drop, 0, 90, 5)]
        inner = [(reach - u, -drop + v) for u, v in k.arc(0, 0, reach - 0.08, drop - 0.08, 0, 90, 5)]
        part.ribbon(inner, outer, (-b, -a), "Iron", crease=80, ends="b")


def valance(part, x0, x1, y, width=0.5, drop=0.26, back=False, ends=""):
    """The painted board along an eave, cut into scallops. Faces +z at z = 0."""
    n = max(1, round((x1 - x0) / width))
    w = (x1 - x0) / n
    part.box((x0, x1), (y, y + 0.17), (-0.06, 0.03), "Trim", 0.018, "z" + "".join(c for c in "xX" if c not in ends), along="x")
    for i in range(n):
        a = x0 + i * w
        edge = [(a + w / 2 + w / 2 * c, y - drop * 0.35 - drop * 0.65 * s) for c, s in
                (k.polar(1.0, t) for t in (0, 40, 90, 140, 180))]
        shape = [(px, py, 0.0) for px, py in edge[::-1]] + [(a + w, y, 0.0), (a, y, 0.0)]
        part.face(shape, "Trim", tone=[0.86] * 5 + [0.78] * 2)
        if back:
            part.face([(px, py, -0.015) for px, py, _ in shape[::-1]], "Trim", tone=0.72)
    part.face([(x1, y - drop * 0.35, -0.02), (x0, y - drop * 0.35, -0.02), (x0, y + 0.17, -0.02), (x1, y + 0.17, -0.02)], "Trim", tone=0.8)


def finial(part, position, size=1.0, sides=8):
    with part.at(position, scale=(size, size, size)):
        part.lathe([(0.10, 0.0), (0.13, 0.05), (0.06, 0.13), (0.055, 0.30), (0.15, 0.42), (0.165, 0.52), (0.10, 0.64),
                    (0.035, 0.76), (0.0, 1.15)], "Trim", sides, 55)


def pennant(part, foot, length, height, wave=0.12, steps=6):
    """A swallow-tailed flag flying towards +x; foot is the top of its hoist. Both sides are modelled."""
    x0, y0, z0 = foot

    def spot(u, v, lift=0.0):
        narrow = 1 - 0.50 * u
        cut = 0.24 * length * (abs(v - 0.5) * 2 - 1) if u == 1 else 0
        return (x0 + u * length + cut, y0 - height / 2 + (v - 0.5) * height * narrow - 0.10 * length * u * u,
                z0 + wave * math.sin(u * 6.0) * (0.35 + u) + lift)

    def tone(u, v):
        return k.times(k.rgb(CREAM if v == 0.5 else BURGUNDY), 0.90 + 0.10 * math.cos(u * 6.0 + 0.6))

    for flip in (False, True):
        part.grid(lambda u, v, d=(-0.004 if flip else 0.0): spot(u, v, d), steps, 4, "Bunting", tone=tone, flip=flip,
                  sheet=part.new_sheet())


def fan(part, radius, pleats=10):
    """Pleated half-round bunting, hung from its middle at the origin and facing +z."""
    rings = [(0.0, None), (0.42, GREEN), (0.74, CREAM), (1.0, BURGUNDY)]
    lines = []
    for i in range(pleats + 1):
        a = 180 + 180 * i / pleats
        fold = 0.055 if i % 2 else 0.0
        lines.append([(radius * r * (1.03 if (i % 2 and r == 1.0) else 1.0), a, fold * r) for r, _ in rings])

    def at(i, j):
        r, a, z = lines[i][j]
        c, s = k.polar(r, a)
        return c, s, z + 0.012

    for i in range(pleats):
        for j in range(3):
            colour = k.rgb(rings[j + 1][1])
            side = 0.96 if i % 2 else 0.86
            part.face([at(i, j), at(i, j + 1), at(i + 1, j + 1), at(i + 1, j)], "Bunting",
                      tone=[k.times(colour, side * s) for s in (0.90, 1.0, 1.0, 0.90)])
    c = part.new_sheet()
    part.face([at(i, 3)[:2] + (0.004,) for i in range(pleats, -1, -1)], "Bunting", tone=k.times(k.rgb(BURGUNDY), 0.75), sheet=c)


# ---------------------------------------------------------------------------------------------------- the lower part

def base(part, rng, end=False):
    """Front wall, walkway, balustrade, seating steps and benches: the same in both modules."""
    left, right = -HALF, HALF
    # Front wall: stone footing, painted boards with battens, a moulded edge to the deck
    open_end = "x" if end else "xX"
    part.box((left, right + (0.07 if end else 0)), (0, 0.30), (-0.1, 0.07), "Stone", 0.03, open_end + "yz", 0.95, along="x")
    boards = 24
    w = (right - left) / boards
    for i in range(boards):
        x = left + i * w
        part.face([(x, 0.30, 0), (x + w, 0.30, 0), (x + w, 1.38, 0), (x, 1.38, 0)], "Seat", tone=k.vary(rng, 0.10, 0.015))
        if i % 4:
            part.box((x - 0.025, x + 0.025), (0.30, 1.38), (0, 0.028), "Trim", 0.0, "zyY", 0.96)
    part.box((left, right + (0.08 if end else 0)), (1.36, DECK), (-0.05, 0.13), "Trim", 0.03, open_end + "z", along="x")
    for i in range(7):  # pilasters under the newel posts, every 2 m
        x = left + i * 2.0
        a, b, skip = x - 0.15, x + 0.15, "zyY"
        if i == 0:
            a, skip = x, skip + "x"
        elif i == 6 and not end:
            b, skip = x, skip + "X"
        if i == 6 and end:
            part.box((a, x + 0.055), (0.30, 1.37), (-0.15, 0.055), "Trim", 0.0, "yYx")
        else:
            part.box((a, b), (0.30, 1.37), (0, 0.055), "Trim", 0.012, skip, along="y")
        # Newel posts
        a, b = (x if i == 0 else x - 0.075), (x if (i == 6 and not end) else x + 0.075)
        hidden = ("x" if i == 0 else "") + ("X" if (i == 6 and not end) else "")
        part.box((a, b), (DECK, 2.60), (-0.055, 0.095), "Trim", 0.014, hidden + "yY", along="y")
        grow_a, grow_b = (0 if i == 0 else 0.03), (0 if (i == 6 and not end) else 0.03)
        part.box((a - grow_a, b + grow_b), (2.60, 2.66), (-0.085, 0.125), "Trim", 0.0, hidden + "y")
    # Walkway and balustrade
    part.face([(left, DECK, 0.1), (right, DECK, 0.1), (right, DECK, -WALK), (left, DECK, -WALK)], "Wood", tone=0.95)
    part.box((left, right), (2.47, 2.55), (-0.045, 0.085), "Trim", 0.02, "xX", along="x")
    part.box((left, right), (1.70, 1.76), (-0.015, 0.055), "Trim", 0.0, "xX")
    for i in range(6):
        for j in range(8):
            x = left + i * 2.0 + 0.075 + (2.0 - 0.15) * (j + 0.5) / 8
            part.box((x - 0.022, x + 0.022), (1.76, 2.47), (0.0, 0.042), "Trim", 0.0, "yY", 0.97)
    for x in (-4, 0, 4):
        with part.at((x, 2.50, 0.10)):
            fan(part, 1.12)
    seating(part, rng, end)


def seating(part, rng, end=False, bench="Seat", riser="Trim", rear="Seat"):
    """The steps with their benches, the promenade behind them and the rear wall. Every stand has the same, so that the
    game can seat people in all of them."""
    left, right = -HALF, HALF
    cuts = [left, -AISLE, AISLE, right]
    for i in range(ROWS):
        y, z = row(i)
        for a, b in zip(cuts, cuts[1:]):
            part.face([(a, y - RISE, z), (b, y - RISE, z), (b, y, z), (a, y, z)], riser, tone=0.80)
            part.face([(a, y, z), (b, y, z), (b, y, z - TREAD), (a, y, z - TREAD)], "Wood", tone=k.vary(rng, 0.05, 0.01, 0.95))
        # Half-steps in the aisle
        part.box((-AISLE + 0.02, AISLE - 0.02), (y - RISE, y - RISE / 2), (z - 0.01, z + 0.36), "Wood", 0.0, "yz", 0.9)
        # Benches: a seat and a back on iron legs, left and right of the aisle
        for a, b, hidden in ((left, -AISLE, "x"), (AISLE, right, "" if end else "X")):
            if end and hidden == "":
                b = right - 0.16
            part.box((a, b), (y + 0.42, y + 0.47), (z - 0.70, z - 0.34), bench, 0.015, hidden + "z", k.vary(rng, 0.08, 0.01), along="x")
            part.box((a, b), (y + 0.62, y + 0.90), (z - 0.745, z - 0.71), bench, 0.0, hidden + "y", k.vary(rng, 0.08, 0.01))
            for j in range(2):
                x = a + (b - a) * (j + 0.5) / 2
                part.box((x - 0.03, x + 0.03), (y, y + 0.42), (z - 0.66, z - 0.40), "Iron", 0.0, "yYz")
    # Promenade behind the last row
    part.face([(left, TOP, SEATS_END), (right, TOP, SEATS_END), (right, TOP, REAR), (left, TOP, REAR)], "Wood", tone=0.9)
    # Rear wall, seen only from behind and over the seats; open between the posts above it
    wall = TOP + 1.08
    for i in range(6):
        x = left + i * 2.0
        part.face([(x + 2, 0, REAR), (x, 0, REAR), (x, wall, REAR), (x + 2, wall, REAR)], rear, tone=k.vary(rng, 0.08, 0.01))
        part.box((x + 0.94, x + 1.06), (0, wall), (REAR - 0.03, REAR), riser, 0.0, "yYZ")
    part.face([(left, TOP, REAR + 0.06), (right, TOP, REAR + 0.06), (right, wall, REAR + 0.06), (left, wall, REAR + 0.06)], riser, tone=0.86)
    part.box((left, right), (wall, wall + 0.07), (REAR - 0.05, REAR + 0.11), riser, 0.0, "xX")
    part.box((left, right), (TOP - 0.10, TOP + 0.05), (REAR - 0.05, REAR), riser, 0.0, "xXZ")


def frame_line(part, x, half, tall=None):
    """The iron and timber on one column line: columns, the truss above and the rear post."""
    column(part, x, FRONT_LINE, DECK, PLATE, half)
    column(part, x, BACK_LINE, TOP, PLATE, half, 6, plain=True)
    a, b = {0: (x - 0.075, x + 0.075), 1: (x, x + 0.075), -1: (x - 0.075, x)}[half]
    hidden = {0: "", 1: "x", -1: "X"}[half]
    part.box((a, b), (TOP + 1.1, roof_y(REAR) - 0.1), (REAR, REAR + 0.14), "Trim", 0.0, hidden + "yY")


def timber(part, x, half, p, q, height, width=0.15, mat="Wood", tone=0.92, skip=None):
    """A truss member in the plane of a column line, from (y, z) to (y, z). Its ends are open."""
    a, b = {0: (x - width / 2, x + width / 2), 1: (x, x + width / 2), -1: (x - width / 2, x)}[half]
    d = k.Vector((0, q[0] - p[0], q[1] - p[1])).normalized()
    n = k.Vector((0, -d.z, d.y)) * (height / 2)
    if n.y < 0:
        n = -n
    p, q = k.Vector((0, *p)), k.Vector((0, *q))
    if d.z > 0:
        p, q = q, p
    corners = []
    for i in range(8):  # bit 0: x, bit 1: up, bit 2: towards +z
        base_point = p if i & 4 else q
        corners.append(k.Vector((b if i & 1 else a, 0, 0)) + base_point + (n if i & 2 else -n))
    part.block(corners, mat, 0.0, skip or {0: "zZ", 1: "zZx", -1: "zZX"}[half], tone)


def truss(part, x, half):
    under = THICK + 0.10
    timber(part, x, half, (roof_y(0.95) - under, 0.95), (RIDGE_Y - under, RIDGE_Z), 0.20)
    timber(part, x, half, (RIDGE_Y - under, RIDGE_Z), (roof_y(REAR_EAVE_Z + 0.15) - under, REAR_EAVE_Z + 0.15), 0.20)
    timber(part, x, half, (PLATE + 0.36, FRONT_LINE), (PLATE + 0.36, BACK_LINE), 0.20)
    timber(part, x, half, (PLATE + 0.45, RIDGE_Z + 0.001), (RIDGE_Y - under, RIDGE_Z), 0.16)
    for side in (1, -1):
        z = RIDGE_Z + side * 2.1
        timber(part, x, half, (PLATE + 0.50, RIDGE_Z + side * 0.1), (roof_y(z) - under - 0.05, z), 0.13)


def beams(part, x0, x1):
    """Beams that run from column line to column line."""
    part.box((x0, x1), (PLATE, PLATE + 0.27), (FRONT_LINE - 0.09, FRONT_LINE + 0.09), "Trim", 0.02, "xX", along="x")
    part.box((x0, x1), (PLATE, PLATE + 0.24), (BACK_LINE - 0.07, BACK_LINE + 0.07), "Trim", 0.0, "xX")
    y = roof_y(REAR) - 0.12
    part.box((x0, x1), (y - 0.20, y), (REAR - 0.02, REAR + 0.14), "Trim", 0.0, "xX")


def rear_fascia(part, x0, x1):
    y = roof_y(REAR_EAVE_Z)
    part.box((x0, x1), (y - 0.20, y + 0.05), (REAR_EAVE_Z - 0.03, REAR_EAVE_Z + 0.05), "Trim", 0.0, "xXY")


def ceiling(part, rng, end, boards=9, corners=()):
    """Painted boards under both slopes, from the joint at -x to end(z). corners: where that end changes direction."""
    for z0, z1 in ((EAVE_Z, RIDGE_Z), (RIDGE_Z, REAR_EAVE_Z)):
        for i in range(boards):
            a, b = k.lerp(z0, z1, i / boards), k.lerp(z0, z1, (i + 1) / boards)
            right = [b] + [z for z in corners if b < z < a] + [a]
            part.face([(-HALF, roof_y(z) - THICK, z) for z in (a, b)] + [(end(z), roof_y(z) - THICK, z) for z in right],
                      "Trim", tone=k.vary(rng, 0.10, 0.015, 0.92))


# ------------------------------------------------------------------------------------------------------- the modules

def small_gable(part, rng):
    """The gable in the middle of a plain module: rises from the eave and runs back into the main roof."""
    half, rise, z = 1.85, 1.62, EAVE_Z + 0.02
    pitch = rise / half
    with part.at((0, EAVE_Y + 0.12, z)):
        part.face([(-half, 0, 0), (half, 0, 0), (0, rise, 0)], "Trim", tone=0.93)
        ray = 9
        for i in range(ray):  # a sunrise
            a, b = (k.polar(0.98, 180 - 180 * j / ray) for j in (i, i + 1))
            part.face([(0, 0.05, 0.012), (b[0], b[1] + 0.05, 0.012), (a[0], a[1] + 0.05, 0.012)], "Seat" if i % 2 == 0 else "Trim")
        half_disc = k.arc(0, 0.05, 0.26, 0.26, 0, 180, 6)
        part.plate(half_disc, (0.012, 0.05), "Trim", back=False, hide=(6,))
        reach = 0.32
        for s in (1, -1):
            part.beam((s * (half + reach), -reach * pitch, 0.10), (-s * 0.02, rise + 0.05, 0.10), 0.09, 0.24, "Trim", 0.0, "a")
        length = math.hypot(half + reach, (half + reach) * pitch)
        c = math.cos(math.atan(pitch))
        for yaw, sign in ((90, 1), (-90, -1)):
            def back(v):  # how far back a point v up the slope meets the main roof
                return (v * math.sin(math.atan(pitch)) - reach * pitch + 0.12) / PITCH + 0.25
            with part.at((sign * (half + reach), -reach * pitch + 0.10, 0.10), (lean(pitch), yaw, 0)):
                if sign > 0:
                    courses(part, rng, length, lambda v: 0.0, back, 4, 1.4)
                else:
                    courses(part, rng, length, lambda v: -back(v), lambda v: 0.0, 4, 1.4)
        finial(part, (0, rise + 0.12, 0.10), 0.78, 7)


def grandstand_mid():
    rng = k.seeded("grandstand_mid")
    stand = Part("GrandstandMid")
    base(stand, rng)
    for x, half in ((-HALF, 1), (-2, 0), (2, 0), (HALF, -1)):
        frame_line(stand, x, half)
        truss(stand, x, half)
        for side in (1, -1):
            if half in (0, side):
                with stand.at((x + side * 0.07, PLATE, FRONT_LINE), scale=(side, 1, 1)):
                    bracket(stand, 1.35, 1.35)
        outrigger(stand, x, half)
    beams(stand, -HALF, HALF)
    ceiling(stand, rng, lambda z: HALF)
    slope = math.hypot(EAVE_Z - RIDGE_Z, RIDGE_Y - EAVE_Y)
    with stand.at((0, EAVE_Y, EAVE_Z + 0.10), (lean(PITCH), 0, 0)):
        courses(stand, rng, slope + 0.11, lambda v: -HALF, lambda v: HALF, 12, 1.5)
    with stand.at((0, roof_y(REAR_EAVE_Z), REAR_EAVE_Z), (lean(PITCH), 180, 0)):
        courses(stand, rng, slope, lambda v: -HALF, lambda v: HALF, 7, 3.0)
    with stand.at((0, 0, EAVE_Z + 0.03)):
        valance(stand, -HALF, HALF, EAVE_Y - 0.12)
    ridge(stand, -HALF, HALF)
    rear_fascia(stand, -HALF, HALF)
    small_gable(stand, rng)
    k.shade_by_occlusion([stand], 0.95, tile=2 * HALF, reach=2.6)
    k.write("grandstand_mid", [stand], 5000)


def ridge(part, x0, x1):
    """Ridge roll with iron cresting."""
    part.box((x0, x1), (RIDGE_Y, RIDGE_Y + 0.14), (RIDGE_Z - 0.10, RIDGE_Z + 0.10), "Trim", 0.05, "xXy", along="x")
    cresting(part, x0, x1, RIDGE_Y + 0.13, RIDGE_Z)


def cresting(part, x0, x1, y, z, pitch=0.75):
    n = max(1, round((x1 - x0) / pitch))
    for i in range(n):
        x = x0 + (i + 0.5) * (x1 - x0) / n
        part.plate([(x - 0.05, y), (x + 0.05, y), (x + 0.11, y + 0.19), (x, y + 0.40), (x - 0.11, y + 0.19)],
                   (z - 0.005, z + 0.005), "Iron", edge=False)


# The pavilion of the end module: its own steep roof runs from front to back over the outer two bays.
MID, SPAN = 2.0, 4.0                       # its middle, and from there to its column lines
STEEP = 1.08
PEAK = PLATE + 0.30 + SPAN * STEEP + THICK
LAP = 0.62                                 # overhang at the sides
FACE, BROW = -1.24, 1.32                   # the boarded gable, and the open one hung in front of it
TAIL = -12.0


def steep_y(x):
    return PEAK - abs(x - MID) * STEEP


def pavilion_roof(part, rng):
    angle = math.atan(STEEP)
    height = (SPAN + LAP) / math.cos(angle)
    count = 9

    def level(v):
        return PEAK - (SPAN + LAP) * STEEP + v * math.sin(angle)

    # The outer slope is whole; the inner one shows only where it stands clear of the main roof.
    with part.at((MID + SPAN + LAP, level(0), 0), (lean(STEEP), 90, 0)):
        courses(part, rng, height, lambda v: 0.06 - BROW, lambda v: -TAIL - 0.04, count, 1.5)

    split = (RIDGE_Y - level(0)) / math.sin(angle)       # up to here the inner slope is cut by the valleys, above it is whole
    with part.at((MID - SPAN - LAP, level(0), 0), (lean(STEEP), -90, 0)):
        courses(part, rng, split, lambda v: RIDGE_Z + (RIDGE_Y - level(v)) / PITCH + 0.05, lambda v: BROW - 0.06, 5, 1.5)
        courses(part, rng, split, lambda v: TAIL + 0.04, lambda v: max(TAIL + 0.04, RIDGE_Z - (RIDGE_Y - level(v)) / PITCH), 5, 2.0)
    with part.at((MID - SPAN - LAP + split * math.cos(angle), RIDGE_Y, 0), (lean(STEEP), -90, 0)):
        courses(part, rng, height - split, lambda v: TAIL + 0.04, lambda v: BROW - 0.06, 4, 1.5)
    # Boards underneath. On the inner side they stop at the valleys, so the pavilion opens into the main roof.
    front, rear = BROW - 0.05, TAIL + 0.05

    def board(side, xa, xb, za, zb):
        """One board from xa down to xb; za and zb are its two ends at each edge."""
        ya, yb = steep_y(xa) - THICK, steep_y(xb) - THICK
        pts = [(xa, ya, za[0]), (xb, yb, zb[0]), (xb, yb, zb[1]), (xa, ya, za[1])]
        part.face(pts if side < 0 else pts[::-1], "Trim", tone=k.vary(rng, 0.10, 0.015, 0.92))

    def valley(x):
        """Where the slope over x comes out of the main roof, at the front and at the rear."""
        drop = max(0.0, RIDGE_Y - steep_y(x)) / PITCH
        return min(front, RIDGE_Z + drop), max(rear, RIDGE_Z - drop)

    wide = SPAN + LAP
    for i in range(5):
        board(1, MID + wide * i / 5, MID + wide * (i + 1) / 5, (front, rear), (front, rear))
    clear = (PEAK - RIDGE_Y) / STEEP       # above the main ridge the inner side is whole
    stops = [0.0, clear / 2, clear, k.lerp(clear, wide, 1 / 3), k.lerp(clear, wide, 2 / 3), wide]
    for a, b in zip(stops, stops[1:]):
        xa, xb = MID - a, MID - b
        if b <= clear:
            board(-1, xa, xb, (front, rear), (front, rear))
            continue
        (fa, ra), (fb, rb) = valley(xa), valley(xb)
        board(-1, xa, xb, (front, fa), (front, fb))
        board(-1, xa, xb, (ra, rear), (rb, rear))
    x = MID - wide                         # the short eaves at the foot of the inner slope
    for za, zb in ((valley(x)[0], front), (rear, valley(x)[1])):
        part.face([(x, steep_y(x) - THICK, za), (x, steep_y(x) - THICK, zb), (x, steep_y(x) + 0.02, zb), (x, steep_y(x) + 0.02, za)], "Trim", tone=0.9)
    part.box((MID - 0.09, MID + 0.09), (PEAK - 0.02, PEAK + 0.13), (TAIL, BROW), "Trim", 0.045, "y", along="z")
    with part.at((MID, 0, 0), (0, 90, 0)):
        cresting(part, -0.9, 4.3, PEAK + 0.12, 0.0)


def pavilion_gable(part, rng):
    """The boarded gable between the arches and the roof, and the open timber one at the edge of the eave."""
    base_y = PLATE + 0.27
    half = SPAN + 0.02
    top = steep_y(MID) - THICK
    y0 = steep_y(MID + half) - THICK
    boards = 14
    for i in range(boards):
        a, b = -half + 2 * half * i / boards, -half + 2 * half * (i + 1) / boards
        ya, yb = top - abs(a) * STEEP, top - abs(b) * STEEP
        part.face([(MID + a, base_y, FACE), (MID + b, base_y, FACE), (MID + b, max(yb, base_y), FACE), (MID + a, max(ya, base_y), FACE)],
                  "Trim", tone=k.vary(rng, 0.09, 0.012, 0.97))
    for z, tone, turn in ((FACE - 0.08, 0.85, -1), (REAR + 0.08, 0.85, 1), (REAR, 0.92, -1)):  # inside, and the rear gable
        triangle = [(MID - half, base_y, z), (MID + half, base_y, z), (MID, top, z)]
        part.face(triangle[::turn], "Trim", tone=tone)
    part.box((MID - half, MID + half), (base_y - 0.05, base_y + 0.05), (FACE - 0.03, FACE + 0.05), "Trim", 0.0, "xXz")
    part.face([(MID - half, base_y, REAR + 0.08), (MID - half, base_y, REAR), (MID + half, base_y, REAR), (MID + half, base_y, REAR + 0.08)], "Trim", tone=0.7)
    # Round window with a sunrise of glazing bars
    with part.at((MID, base_y + 1.42, FACE), (90, 0, 0)):
        part.lathe([(0.78, 0.0), (0.76, 0.09), (0.62, 0.06)], "Seat", 16, 30)
        part.lathe([(0.62, 0.03), (0.0, 0.03)], "Iron", 16, 30, tone=0.75)
    for i in range(4):
        c, s = k.polar(0.62, 45 * i)
        u, v = -s / 0.62 * 0.028, c / 0.62 * 0.028
        x, y, z = MID, base_y + 1.42, FACE + 0.045
        part.face([(x - c - u, y - s - v, z), (x + c - u, y + s - v, z), (x + c + u, y + s + v, z), (x - c + u, y - s + v, z)], "Trim")
    # The open gable: barge boards, collar, king post and curved braces
    z = BROW - 0.06
    foot = SPAN + LAP + 0.04
    for s in (1, -1):
        part.beam((MID + s * foot, steep_y(MID + foot) - 0.06, z), (MID - s * 0.02, PEAK - 0.02, z), 0.10, 0.34, "Trim", 0.0, "a")
        c = (MID, PEAK - 3.18)
        outer = [(c[0] + s * x, c[1] + y) for x, y in k.arc(0, 0, 2.02, 2.02, 0, 74, 5)]
        inner = [(c[0] + s * x, c[1] + y) for x, y in k.arc(0, 0, 1.86, 1.86, 0, 74, 5)]
        part.ribbon(inner, outer, (z - 0.04, z + 0.04), "Trim", crease=80, ends="b")
        part.beam((MID + s * foot, steep_y(MID + foot) - 0.06, TAIL + 0.03), (MID - s * 0.02, PEAK - 0.02, TAIL + 0.03), 0.08, 0.30, "Trim", 0.0, "a")
    collar = PEAK - 3.18
    part.box((MID - 2.75, MID + 2.75), (collar - 0.11, collar + 0.11), (z - 0.05, z + 0.05), "Trim", 0.0, "xX")
    part.box((MID - 0.08, MID + 0.08), (collar - 0.45, PEAK - 0.2), (z - 0.06, z + 0.06), "Trim", 0.0, "Y")
    finial(part, (MID, PEAK + 0.05, z), 1.0, 7)


def side_wall(part, rng):
    """The outer side of the end module: boards up to the height of a parapet that climbs with the seats."""
    x = HALF

    def parapet(z):  # z counts back from the front wall
        return DECK + 1.0 + max(0.0, min(ROWS * RISE, (z - WALK) * RISE / TREAD + RISE))

    stops = [0.0, 0.85, WALK - TREAD] + [WALK + i * TREAD for i in range(ROWS + 1)] + [-REAR - 1.15, -REAR]
    with part.at((x, 0, 0), (0, 90, 0)):  # now local x runs back along the wall and z looks outwards
        for a, b in zip(stops, stops[1:]):
            part.face([(a, 0.30, 0), (b, 0.30, 0), (b, parapet(b), 0), (a, parapet(a), 0)], "Seat", tone=k.vary(rng, 0.10, 0.015))
            part.face([(b, 0.30, -0.10), (a, 0.30, -0.10), (a, parapet(a), -0.10), (b, parapet(b), -0.10)], "Trim", tone=0.88)
            part.box((b - 0.03, b + 0.03), (0.30, parapet(b)), (0, 0.03), "Trim", 0.0, "zyY", 0.96)
            p, q = k.Vector((a, parapet(a) + 0.03, -0.05)), k.Vector((b, parapet(b) + 0.03, -0.05))
            part.beam(p, q, 0.20, 0.08, "Trim", 0.0)
        part.box((0, -REAR), (0, 0.30), (-0.1, 0.07), "Stone", 0.0, "xyz", 0.95)


def grandstand_end():
    rng = k.seeded("grandstand_end")
    stand = Part("GrandstandEnd")
    base(stand, rng, end=True)
    side_wall(stand, rng)
    for x, half in ((-HALF, 1), (-2, 0), (2, 0), (HALF, 0)):
        frame_line(stand, x, half)
        for side in (1, -1):
            if half in (0, side) and not (x == HALF and side == 1):
                with stand.at((x + side * 0.07, PLATE, FRONT_LINE), scale=(side, 1, 1)):
                    bracket(stand, 1.35, 1.35)
        if x < -2:
            truss(stand, x, half)
            outrigger(stand, x, half)
    beams(stand, -HALF, HALF)
    # Columns, beam and brackets down the open side
    middle = (FRONT_LINE + BACK_LINE) / 2
    column(stand, HALF, middle, DECK + 3.4, PLATE, 0, 6, plain=True)
    stand.box((HALF - 0.08, HALF + 0.08), (PLATE, PLATE + 0.27), (REAR, FRONT_LINE), "Trim", 0.0, "zZ")
    for z, sides in ((FRONT_LINE, (-1,)), (middle, (1, -1)), (BACK_LINE, (1,))):
        for side in sides:
            with stand.at((HALF, PLATE, z + side * 0.07), (0, -90, 0), (side, 1, 1)):
                bracket(stand, 1.35, 1.35, ring=False, steps=4)

    # The main roof runs on until it dies into the pavilion
    def meets(y):
        return MID - max(0.0, (PEAK - y)) / STEEP

    slope = math.hypot(EAVE_Z - RIDGE_Z, RIDGE_Y - EAVE_Y)
    rise = math.sin(math.atan(PITCH))
    with stand.at((0, EAVE_Y, EAVE_Z + 0.10), (lean(PITCH), 0, 0)):
        courses(stand, rng, slope + 0.11, lambda v: -HALF, lambda v: max(-2.42, meets(EAVE_Y + v * rise) + 0.12), 12, 1.5)
    with stand.at((0, roof_y(REAR_EAVE_Z), REAR_EAVE_Z), (lean(PITCH), 180, 0)):
        courses(stand, rng, slope, lambda v: -max(-2.42, meets(roof_y(REAR_EAVE_Z) + v * rise) + 0.12), lambda v: HALF, 7, 3.0)
    start = (RIDGE_Y - steep_y(-2.42)) / PITCH      # the valleys start this far in front of the ridge and behind it
    ceiling(stand, rng, lambda z: max(-2.42, meets(roof_y(z))), 6, (RIDGE_Z + start, RIDGE_Z - start))
    ridge(stand, -HALF, meets(RIDGE_Y) + 0.05)
    rear_fascia(stand, -HALF, -2.42)
    timber(stand, -2.42, 0, (roof_y(1.12) - 0.05, 1.12), (roof_y(-0.58) - 0.05, -0.58), 0.24, 0.07, "Trim", 1.0, "z")
    timber(stand, -2.42, 0, (roof_y(-10.42) - 0.05, -10.42), (roof_y(REAR_EAVE_Z) - 0.05, REAR_EAVE_Z), 0.24, 0.07, "Trim", 1.0, "Z")
    with stand.at((0, 0, EAVE_Z + 0.03)):
        valance(stand, -HALF, -2.42, EAVE_Y - 0.12, ends="X")
    pavilion_roof(stand, rng)
    pavilion_gable(stand, rng)
    top = k.cupola(stand, rng, (MID, PEAK, -5.4), 0.72, 0.75)
    with stand.at((MID, top, -5.4)):
        stand.lathe([(0.030, 0.0), (0.022, 2.35), (0.070, 2.40), (0.0, 2.52)], "Trim", 5, 60)
    flag = Part("Pennant", (MID, top + 2.25, -5.4))        # a node of its own on the axis of the pole: it turns with the wind
    pennant(flag, (MID + 0.03, top + 2.25, -5.4), 2.0, 0.95)
    with stand.at((MID + SPAN + LAP - 0.04, 0, 0), (0, 90, 0)):
        valance(stand, -BROW + 0.1, -TAIL, steep_y(MID + SPAN + LAP) - 0.20, 0.95, 0.30, back=True, ends="xX")
    k.shade_by_occlusion([stand, flag], 0.95, reach=2.6)
    k.write("grandstand_end", [stand, flag], 5000)


MODELS = {"grandstand_mid": grandstand_mid, "grandstand_end": grandstand_end}

if __name__ == "__main__":
    k.run(MODELS)
