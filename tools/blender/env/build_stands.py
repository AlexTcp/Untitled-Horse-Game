"""The stands of the three meets, each in 12 m modules like the old one of build_stand.py (Blender 4.0).

blender --background --factory-startup --python tools/blender/env/build_stands.py [-- cinder_mid alder_end ...]
Axes and shapes: see envkit.py. x = 0 is the middle of the module, z = 0 its front wall, and the track is at +z.

Cinder Creek is brick and iron under a row of arched roofs, like the railway station of the town. Alder Point has white
verandas, a striped awning and a terrace on the roof with parasols. Old Meridian is of limestone, with a gallery over the
lower seats, a slate mansard and a clock tower in the middle. All of them have the seating of build_stand.py, so the game
fills them the same way. `*_end` is the right-hand end with its tower outside of the module (its outer side is +x); the
left-hand end is the same piece mirrored.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_stand as old
import envkit as k
import foliage
from build_stand import DECK, FRONT_LINE, HALF, REAR, TOP, WALK, column, fan, finial, pennant, seating
from envkit import Part, courses, lean

WALL = TOP + 1.08                     # top of the rear wall that the seating brings with it


# ------------------------------------------------------------------------------------------------------ masonry

def panel(part, x0, x1, y0, y1, z, mat, tone=1.0):
    part.face([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], mat, tone=tone)


def bricks(part, rng, x0, x1, y0, y1, z=0.0, mat="Brick", row=0.40, cell=1.2, value=0.17):
    """A wall facing +z, laid in courses of which no two stones are quite alike."""
    count, n = max(1, round((y1 - y0) / row)), max(1, round((x1 - x0) / cell))
    for i in range(count):
        a, b = k.lerp(y0, y1, i / count), k.lerp(y0, y1, (i + 1) / count)
        cuts = [0.0] + [(j + 0.5 * (i % 2)) / n for j in range(1 - i % 2, n)] + [1.0]
        for s0, s1 in zip(cuts, cuts[1:]):
            panel(part, k.lerp(x0, x1, s0), k.lerp(x0, x1, s1), a, b, z, mat, k.vary(rng, value, 0.03))


def around(part, x0, x1, z0, z1, sides="frbl"):
    """Stand before each side of a block in turn: yields (half the side's width, how far out it is) with +z outward."""
    hx, hz = (x1 - x0) / 2, (z1 - z0) / 2
    for side, turn, half, out in (("f", 0, hx, hz), ("r", 90, hz, hx), ("b", 180, hx, hz), ("l", -90, hz, hx)):
        if side in sides:
            with part.at(((x0 + x1) / 2, 0, (z0 + z1) / 2), (0, turn, 0)):
                yield half, out


def band(part, x0, x1, z0, z1, y0, y1, grow, mat="Limestone", bevel=0.03, skip=""):
    """A course of stone that runs round a block and stands out by `grow`."""
    part.box((x0 - grow, x1 + grow), (y0, y1), (z0 - grow, z1 + grow), mat, bevel, skip)


def opening(x, y0, y1, half, arched, steps=8):
    """The outline of a door or window, from its right foot over the top to its left foot."""
    if not arched:
        return [(x + half, y0), (x + half, y1), (x - half, y1), (x - half, y0)]
    return [(x + half, y0)] + k.arc(x, y1 - half, half, half, 0, 180, steps) + [(x - half, y0)]


def window(part, x, y0, y1, half, z, frame="Limestone", arched=True, bars=(1, 2), pane="Pane", width=0.14, deep=0.10,
           light=1.0, steps=8, sill=True, bar=None):
    """A window or door on a wall facing +z at z: the pane, a frame that stands out, bars and a sill."""
    inner, outer = opening(x, y0, y1, half, arched, steps), opening(x, y0, y1 + width, half + width, arched, steps)
    part.plate(inner, (z, z + 0.02), pane, back=False, edge=False, tone=light)
    part.ribbon(inner, outer, (z, z + deep), frame, back=False)
    straight = y1 - half if arched else y1
    for i in range(1, bars[0] + 1):
        px = x - half + 2 * half * i / (bars[0] + 1)
        top = straight + math.sqrt(max(0.0, half * half - (px - x) ** 2)) if arched else y1
        part.box((px - 0.028, px + 0.028), (y0, top), (z + 0.02, z + 0.055), bar or frame, 0.0, "zyY")
    for i in range(1, bars[1] + 1):
        py = y0 + (straight - y0) * i / (bars[1] + (0 if arched else 1))
        part.box((x - half, x + half), (py - 0.025, py + 0.025), (z + 0.02, z + 0.05), bar or frame, 0.0, "zxX")
    if sill:
        part.box((x - half - width - 0.06, x + half + width + 0.06), (y0 - 0.13, y0), (z, z + deep + 0.08), frame, 0.0, "z")


def hipped(part, rng, x0, x1, z0, z1, y, height, count, mat, cell=1.1):
    """A steep roof of four slopes that meet in one point."""
    for half, out in around(part, x0, x1, z0, z1):
        pitch = height / out
        length = math.hypot(height, out)
        with part.at((0, y, out), (lean(pitch), 0, 0)):
            courses(part, rng, length, lambda v: -half * (1 - v / length), lambda v: half * (1 - v / length), count, cell, mat=mat)


def flag(part, x, z, foot, tall, size=(2.0, 0.95)):
    """A pole on a roof. Returns its flag, a node of its own that the game turns with the wind."""
    with part.at((x, foot, z)):
        part.lathe([(0.045, 0.0), (0.028, tall), (0.08, tall + 0.05), (0.0, tall + 0.18)], "Brass", 5, 60)
    cloth = Part("Pennant", (x, foot + tall - 0.1, z))
    pennant(cloth, (x + 0.03, foot + tall - 0.1, z), *size)
    return cloth


def rows_of(part, left, right, y0, y1, z, count, thick, mat, tone=0.97):
    """Upright bars, `count` of them between left and right."""
    for i in range(count):
        x = k.lerp(left, right, (i + 0.5) / count)
        part.box((x - thick / 2, x + thick / 2), (y0, y1), (z - thick / 2, z + thick / 2), mat, 0.0, "yY", tone)


def finish(name, parts, budget, tiled):
    k.shade_by_occlusion(parts, 0.95, reach=2.6, **({"tile": 2 * HALF} if tiled else {}))
    k.write(name, parts, budget)


# ------------------------------------------------------------------------------------ Cinder Creek: brick and iron

SPRING, SWELL = 7.75, 2.80            # where the arched roofs begin, and how much higher their crown is
BROW, TAIL = 1.25, -12.1


def rib(grow=0.0, steps=12, half=HALF, swell=SWELL, foot=SPRING):
    """Points of the arch from left to right, `grow` metres outside of the roof line, with the way out at each."""
    r = (half * half + swell * swell) / (2 * swell)
    wide = math.degrees(math.asin(half / r))
    out = []
    for i in range(steps + 1):
        s, c = math.sin(math.radians(k.lerp(-wide, wide, i / steps))), math.cos(math.radians(k.lerp(-wide, wide, i / steps)))
        out.append(((r + grow) * s, foot + swell - r + (r + grow) * c, (s, c, 0)))
    return out


def vault(part, rng):
    """The arched roof of one module: lapped iron sheets with two rows of skylights, boarded and ribbed inside."""
    steps, sheets = 12, 11
    top, low = rib(0.0), rib(-0.15)
    for j in range(sheets):
        z0, z1 = k.lerp(BROW, TAIL, j / sheets), k.lerp(BROW, TAIL, (j + 1) / sheets)
        for i in range(steps):
            (xa, ya, na), (xb, yb, nb) = top[i], top[i + 1]
            light = i in (4, 7) and 1 < j < sheets - 2
            lift = 0.07 if light else 0.035 * (j % 2)
            part.face([(xa, ya + lift, z0), (xb, yb + lift, z0), (xb, yb + lift, z1), (xa, ya + lift, z1)], "Pane" if light else "Sheet",
                      [na, nb, nb, na], tone=k.vary(rng, 0.14, 0.02, 1.0 if light else (1.0, 0.92)[j % 2]))
            (xa, ya, na), (xb, yb, nb) = low[i], low[i + 1]
            part.face([(xa, ya, z1), (xb, yb, z1), (xb, yb, z0), (xa, ya, z0)], "White", [tuple(-c for c in n) for n in (na, nb, nb, na)], tone=k.vary(rng, 0.10, 0.02, 0.90))
    for z in (-1.4, -5.6, -9.8):
        inner, outer = rib(-0.42), rib(-0.15)
        part.ribbon([p[:2] for p in inner], [p[:2] for p in outer], (z - 0.06, z + 0.06), "Black", outside=False)


def fanlight(part, rng):
    """The front of the arch: an iron rib, and glass between spokes that run out from a horseshoe."""
    inner, outer = rib(-0.34), rib(0.10)
    part.ribbon([p[:2] for p in inner], [p[:2] for p in outer], (BROW - 0.10, BROW + 0.06), "Black")
    edge = rib(0.16)
    part.ribbon([p[:2] for p in outer], [p[:2] for p in edge], (BROW - 0.12, BROW + 0.10), "White", inside=False)
    r = (HALF * HALF + SWELL * SWELL) / (2 * SWELL) - 0.34
    off = SPRING - (SPRING + SWELL - r - 0.34)

    def reach(degrees):
        s = math.sin(math.radians(degrees)) * off
        return -s + math.sqrt(s * s - off * off + r * r)

    z, hub, spokes = BROW - 0.06, 1.15, 12
    stops = [k.lerp(4, 176, i / spokes) for i in range(spokes + 1)]
    for a, b in zip(stops, stops[1:]):
        for f0, f1 in ((0.0, 0.52), (0.52, 1.0)):
            ring = []
            for t, f in ((a, f0), (a, f1), (b, f1), (b, f0)):
                far = k.lerp(hub, reach(t), f)
                c, s = k.polar(far, t)
                ring.append((c, SPRING + 0.05 + s, z))
            warm = rng.random() < 0.22
            part.face(ring, "Pane", tone=(1.9, 1.55, 0.95) if warm else k.vary(rng, 0.22, 0.04, 1.35))
    for t in stops:
        (x0, y0), (x1, y1) = k.polar(hub, t), k.polar(reach(t), t)
        part.beam((x0, SPRING + 0.05 + y0, z + 0.03), (x1, SPRING + 0.05 + y1, z + 0.03), 0.07, 0.07, "Black", 0.0)
    for f in (0.0, 0.52):
        line = [k.polar(k.lerp(hub, reach(t), f), t) for t in stops]
        line = [(x, SPRING + 0.05 + y) for x, y in line]
        part.ribbon([(x * (1 - 0.035 / max(0.4, abs(x))), y - 0.045) for x, y in line], line, (z, z + 0.07), "Black", back=False)
    half_disc = [(x, SPRING + 0.05 + y) for x, y in k.arc(0, 0, hub, hub, 0, 180, 10)]
    part.plate(half_disc, (z, z + 0.02), "White", back=False, edge=False, tone=0.95)
    inner, outer = (k.arc(0.0, SPRING + 0.58, wide, tall, -55, 235, 10) for wide, tall in ((0.27, 0.30), (0.45, 0.48)))
    part.ribbon(inner, outer, (z + 0.02, z + 0.08), "Brass", back=False, ends="ab")
    # The girder it stands on
    lo, hi = SPRING - 0.62, SPRING + 0.06
    for y0, y1 in ((lo, lo + 0.11), (hi - 0.12, hi)):
        part.box((-HALF, HALF), (y0, y1), (BROW - 0.16, BROW + 0.05), "Black", 0.0, "xX")
    n = 14
    for i in range(n):
        x0, x1 = k.lerp(-HALF, HALF, i / n), k.lerp(-HALF, HALF, (i + 1) / n)
        for a, b in (((x0, lo + 0.1), (x1, hi - 0.1)), ((x0, hi - 0.1), (x1, lo + 0.1))):
            part.beam((*a, BROW - 0.05), (*b, BROW - 0.05), 0.05, 0.06, "Black", 0.0, skip="yY")


def pier(part, rng, x, half):
    """The brick pier between two arches. half: -1 or 1 keeps only that side of it, for a joint of two modules."""
    a, b = {1: (x, x + 0.52), -1: (x - 0.52, x), 0: (x - 0.52, x + 0.52)}[half]
    z0, z1 = -0.80, 0.42
    sides = "f" + {1: "r", -1: "l", 0: "rl"}[half] + "b"
    for wide, out in around(part, a, b, z0, z1, sides):
        bricks(part, rng, -wide, wide, 0.5, 6.86, out, cell=0.6)
    hidden = {1: "x", -1: "X", 0: ""}[half]
    lift = 0.07
    lo, hi = (a if half == 1 else a - lift), (b if half == -1 else b + lift)
    for y0, y1, more in ((0.0, 0.5, 0.0), (DECK - 0.17, DECK + 0.02, 0.0), (6.86, 7.13, 0.02), (7.13, SPRING + 0.16, 0.10)):
        part.box((lo - (more if half != 1 else 0), hi + (more if half != -1 else 0)), (y0, y1), (z0 - lift, z1 + lift + more), "Limestone", 0.03, hidden + ("y" if y0 == 0 else ""))


def lantern(part, x, y, z):
    """An iron lamp on an arm."""
    part.beam((x, y + 0.62, z), (x, y + 0.62, z + 0.52), 0.05, 0.05, "Black", 0.0, "b")
    with part.at((x, y, z + 0.46)):
        part.box((-0.13, 0.13), (0.02, 0.40), (-0.13, 0.13), "Flame", 0.0, "yY")
        part.box((-0.16, 0.16), (-0.03, 0.03), (-0.16, 0.16), "Black", 0.0)
        for turn in range(4):
            with part.at((0, 0, 0), (0, 90 * turn, 0)):
                part.face([(-0.19, 0.40, 0.19), (0.19, 0.40, 0.19), (0, 0.62, 0)], "Black")
                part.box((-0.145, -0.115), (0.02, 0.40), (0.115, 0.145), "Black", 0.0, "yY")


def cinder(part, rng, end):
    """What every module of the brick stand has."""
    # The front: brick with low arched windows, and an iron railing over it
    x0, x1 = -HALF + 0.52, HALF - 0.52
    bricks(part, rng, x0, x1, 0.34, DECK - 0.17, 0.0)
    part.box((x0, x1), (0, 0.34), (-0.1, 0.07), "Limestone", 0.03, "xXyz", along="x")
    part.box((x0, x1), (DECK - 0.17, DECK), (-0.1, 0.12), "Limestone", 0.03, "xXz", along="x")
    for x in (-4.1, -1.4, 1.4, 4.1):
        window(part, x, 0.46, 1.24, 0.50, 0.0, bars=(3, 0), pane="Black", steps=6, sill=False, width=0.12)
    part.face([(-HALF, DECK, 0.1), (HALF, DECK, 0.1), (HALF, DECK, -WALK), (-HALF, DECK, -WALK)], "Limestone", tone=0.86)
    for y0, y1 in ((1.66, 1.71), (2.36, 2.41), (2.54, 2.61)):
        part.box((x0, x1), (y0, y1), (-0.03, 0.03), "Black", 0.0, "xX")
    rows_of(part, x0, x1, 1.71, 2.54, 0.0, 44, 0.028, "Black")
    for x in (-2.75, 0.0, 2.75):
        part.box((x - 0.05, x + 0.05), (DECK, 2.70), (-0.05, 0.05), "Black", 0.0, "y")
        with part.at((x, 2.70, 0)):
            part.lathe([(0.03, 0.0), (0.075, 0.07), (0.0, 0.20)], "Brass", 6, 60)
    seating(part, rng, end, "Wood", "Limestone", "Brick")
    for x, half in ((-HALF, 1), (HALF, -1)):
        pier(part, rng, x, half)
    lantern(part, -HALF, 4.3, 0.42)
    finial(part, (-HALF, SPRING + 0.16, -0.19), 0.85, 6)
    # The back wall up to the roof, with a half-round window under the crown
    bricks(part, rng, -HALF, HALF, WALL, SPRING, REAR + 0.06)
    for turn, z in ((0, REAR + 0.06), (180, REAR)):
        with part.at((0, 0, z), (0, turn, 0)):
            line = [p[:2] for p in rib(-0.15)]
            part.plate([(HALF, SPRING - 0.02)] + line[::-1][1:-1] + [(-HALF, SPRING - 0.02)], (-0.02, 0.0), "Brick", back=False, edge=False, tone=0.95)
            window(part, 0.0, SPRING - 0.10, SPRING + 1.95, 2.05, 0.0, bars=(3, 0), steps=10, sill=False, light=1.5, bar="Black")
    with part.at((0, 0, REAR), (0, 180, 0)):
        bricks(part, rng, -HALF, HALF, WALL, SPRING, 0.0)
    vault(part, rng)
    fanlight(part, rng)


def cinder_mid():
    rng = k.seeded("cinder_mid")
    stand = Part("CinderMid")
    cinder(stand, rng, False)
    finish("cinder_mid", [stand], 7000, True)


def cinder_end():
    """The end of the brick stand: a side wall with tall windows, and a square tower beside it."""
    rng = k.seeded("cinder_end")
    stand = Part("CinderEnd")
    cinder(stand, rng, True)
    with stand.at((HALF, 0, 0), (0, 90, 0)):          # local x runs back along the wall, z looks outwards
        bricks(stand, rng, 0.0, -REAR, 0.34, SPRING - 0.2, 0.0)
        stand.box((0.0, -REAR), (0, 0.34), (-0.1, 0.07), "Limestone", 0.0, "xyz")
        stand.box((-0.4, -REAR + 0.9), (SPRING - 0.2, SPRING + 0.10), (-0.3, 0.16), "Limestone", 0.03, "")
        for x in (6.6, 9.3):
            window(stand, x, 2.9, 6.5, 0.72, 0.0, bars=(1, 3), bar="Black", light=1.4)
        stand.face([(-REAR, DECK, -0.12), (0.0, DECK, -0.12), (0.0, SPRING, -0.12), (-REAR, SPRING, -0.12)], "White", tone=0.82)
    x0, x1, z0, z1 = HALF + 0.02, HALF + 4.62, -5.2, -0.6
    band(stand, x0, x1, z0, z1, 0.0, 0.6, 0.10, skip="y")
    for (lo, hi), side_cell in (((0.6, 7.45), 1.0), ((7.8, 11.7), 1.0), ((12.0, 14.7), 1.0)):
        for half, out in around(stand, x0, x1, z0, z1):
            bricks(stand, rng, -half, half, lo, hi, out, cell=side_cell)
            for s in (-1, 1):            # quoins
                a, b = sorted((s * half, s * (half - 0.42)))
                stand.box((a, b), (lo, hi), (out, out + 0.07), "Limestone", 0.0, "zyY", 0.97)
    band(stand, x0, x1, z0, z1, 7.45, 7.8, 0.13)
    band(stand, x0, x1, z0, z1, 11.7, 12.0, 0.13)
    for half, out in around(stand, x0, x1, z0, z1, "frb"):
        window(stand, 0.0, 2.3, 6.6, 0.92, out, bars=(1, 4), bar="Black", light=1.4, width=0.20)
        with stand.at((0, 9.75, out), (90, 0, 0)):
            stand.lathe([(1.22, 0.0), (1.20, 0.12), (0.98, 0.10)], "Limestone", 16, 30)
            stand.lathe([(0.98, 0.03), (0.0, 0.03)], "Pane", 16, 30, tone=1.4)
        for t in range(4):
            c, s = k.polar(0.98, 45 * t)
            stand.beam((-c, 9.75 - s, out + 0.05), (c, 9.75 + s, out + 0.05), 0.05, 0.05, "Black", 0.0)
        for x in (-0.95, 0.95):
            window(stand, x, 12.35, 14.25, 0.55, out, bars=(0, 5), pane="Black", steps=6, width=0.13)
    for half, out in around(stand, x0, x1, z0, z1):   # corbels under the cornice
        for i in range(6):
            x = k.lerp(-half, half, (i + 0.5) / 6)
            stand.box((x - 0.12, x + 0.12), (14.42, 14.72), (out, out + 0.24), "Limestone", 0.0, "zY")
    band(stand, x0, x1, z0, z1, 14.7, 15.15, 0.34)
    hipped(stand, rng, x0 - 0.42, x1 + 0.42, z0 - 0.42, z1 + 0.42, 15.15, 5.0, 8, "Slate")
    cloth = flag(stand, (x0 + x1) / 2, (z0 + z1) / 2, 19.95, 2.5)
    finish("cinder_end", [stand, cloth], 9500, False)


# ------------------------------------------------------------------------------- Alder Point: white verandas by the lake

LEDGE, TERRACE = 7.25, 7.62           # the beam over the posts, and the floor on top of it
LIP = 0.90                            # the front edge of the terrace
HOUSE, EAVE = -7.20, 10.72            # the front of the upper house, and the height of its eave
NAVY, SNOW, SUN, CORAL = "#2C4168", "#FBF7EC", "#EBC468", "#D9705C"


def lattice(part, x0, x1, y0, y1, z, step, wide, mat):
    """Laths crossed on the slant, cut off at the edges of a rectangle."""
    w, h = x1 - x0, y1 - y0
    for way in (1, -1):
        c = -h + step / 2
        while c < w:
            t0, t1 = max(0.0, -c), min(h, w - c)
            if t1 - t0 > 0.05:
                a, b = (c + t0, t0), (c + t1, t1)
                if way < 0:
                    a, b = (w - a[0], a[1]), (w - b[0], b[1])
                n = (wide / 2 * 0.707 * way, wide / 2 * 0.707)
                lift = 0.012 if way > 0 else 0.0
                part._facing([(x0 + a[0] + n[0], y0 + a[1] - n[1], z + lift), (x0 + b[0] + n[0], y0 + b[1] - n[1], z + lift),
                              (x0 + b[0] - n[0], y0 + b[1] + n[1], z + lift), (x0 + a[0] - n[0], y0 + a[1] + n[1], z + lift)],
                             mat, None, k.Vector((0, 0, 1)), 1.0 if way > 0 else 0.9)
            c += step


def parasol(part, x, z, y, colours, turn=0.0):
    """A striped parasol, open."""
    with part.at((x, y, z), (0, turn, 0)):
        part.lathe([(0.03, 0.0), (0.025, 2.62)], "White", 4, 60)
        rim, tip, drop = 1.50, 2.66, 0.50
        for i in range(8):
            (ax, az), (bx, bz) = k.polar(rim, 45 * i), k.polar(rim, 45 * (i + 1))
            a, b = (ax, tip - drop, -az), (bx, tip - drop, -bz)
            tone = k.rgb(colours[i % 2])
            part.face([a, b, (0, tip, 0)], "Bunting", tone=tone)
            part.face([b, a, (0, tip - 0.03, 0)], "Bunting", tone=k.times(tone, 0.62))
            low = (a[0] * 1.01, a[1] - 0.17, a[2] * 1.01), (b[0] * 1.01, b[1] - 0.17, b[2] * 1.01)
            part.face([low[0], low[1], b, a], "Bunting", tone=k.times(tone, 0.94))


def alder(part, rng, end):
    """What every module of the white stand has."""
    left, right = -HALF, HALF
    # The front: laths over a dark ground between white posts
    part.box((left, right), (0, 0.26), (-0.1, 0.07), "Limestone", 0.03, "xXyz", along="x")
    panel(part, left, right, 0.26, DECK - 0.14, 0.0, "Navy", 0.80)
    part.box((left, right), (DECK - 0.16, DECK), (-0.05, 0.13), "White", 0.03, "xXz", along="x")
    for i in range(6):
        x = left + 2 * i
        lattice(part, x + 0.12, x + 1.88, 0.40, DECK - 0.26, 0.02, 0.27, 0.075, "White")
        for y0, y1 in ((0.26, 0.40), (DECK - 0.27, DECK - 0.15)):
            part.box((x, x + 2), (y0, y1), (0, 0.05), "White", 0.0, "xXz")
    for i in range(7):
        x = left + 2 * i
        a, b = (x if i == 0 else x - 0.12), (x if i == 6 else x + 0.12)
        hidden = ("x" if i == 0 else "") + ("X" if i == 6 else "")
        part.box((a, b), (0.26, DECK - 0.14), (0, 0.07), "White", 0.0, hidden + "zyY")
        a, b = (x if i == 0 else x - 0.07), (x if i == 6 else x + 0.07)
        part.box((a, b), (DECK, 2.60), (-0.05, 0.09), "White", 0.0, hidden + "y")
    part.face([(left, DECK, 0.1), (right, DECK, 0.1), (right, DECK, -WALK), (left, DECK, -WALK)], "Wood", tone=1.1)
    part.box((left, right), (2.47, 2.56), (-0.05, 0.09), "Navy", 0.02, "xX", along="x")
    part.box((left, right), (1.68, 1.74), (-0.02, 0.05), "White", 0.0, "xX")
    rows_of(part, left, right, 1.74, 2.47, 0.02, 48, 0.042, "White")
    for x in (-4, 0, 4):                                # boxes of flowers on the railing
        part.box((x - 0.85, x + 0.85), (1.98, 2.26), (0.10, 0.42), "White", 0.02, "z")
        for dx in (-0.42, 0.42):
            with part.at((x + dx, 2.24, 0.26), (0, 0, 0), (1.55, 1.0, 0.75)):
                foliage.posy(part, rng, (0, 0, 0), 0.28, 0.34, 9, ("#5E7FC0", "#F6EBD0", "#E58A9B"), 0.105, 7)
    seating(part, rng, end, "White", "White", "White")
    # Posts with curved brackets, a frieze of spindles between them
    for x, half in ((left, 1), (-2, 0), (2, 0), (right, -1)):
        a, b = {0: (x - 0.09, x + 0.09), 1: (x, x + 0.09), -1: (x - 0.09, x)}[half]
        hidden = {0: "", 1: "x", -1: "X"}[half]
        part.box((a, b), (DECK, LEDGE), (FRONT_LINE - 0.09, FRONT_LINE + 0.09), "White", 0.0, hidden + "yY")
        for y0, y1, more in ((DECK, DECK + 0.45, 0.05), (6.02, 6.14, 0.05), (LEDGE - 0.16, LEDGE, 0.06)):
            part.box((a - (more if half != 1 else 0), b + (more if half != -1 else 0)), (y0, y1), (FRONT_LINE - 0.09 - more, FRONT_LINE + 0.09 + more), "White", 0.0, hidden)
        part.box((a, b), (TOP, LEDGE), (REAR + 1.9, REAR + 2.08), "White", 0.0, hidden + "yY")
        for side in (1, -1):
            if half in (0, side):
                with part.at((x + side * 0.09, 6.42, FRONT_LINE), scale=(side, 1, 1)):
                    old.bracket(part, 1.15, 1.15, mat="White")
    for a in (-6, -2, 2):
        for y0, y1 in ((6.40, 6.47), (6.92, 6.98)):
            part.box((a + 0.09, a + 3.91), (y0, y1), (FRONT_LINE - 0.03, FRONT_LINE + 0.03), "White", 0.0, "xX")
        rows_of(part, a + 0.09, a + 3.91, 6.47, 6.92, FRONT_LINE, 13, 0.04, "White")
    # The striped awning
    top, low, stripes = (LEDGE + 0.05, LIP), (6.42, 2.45), 24
    for i in range(stripes):
        x0, x1 = k.lerp(left, right, i / stripes), k.lerp(left, right, (i + 1) / stripes)
        tone = k.rgb((NAVY, SNOW)[i % 2])
        part.face([(x0, low[0], low[1]), (x1, low[0], low[1]), (x1, *top), (x0, *top)], "Bunting", tone=tone)
        part.face([(x1, low[0] - 0.02, low[1]), (x0, low[0] - 0.02, low[1]), (x0, top[0] - 0.02, top[1]), (x1, top[0] - 0.02, top[1])], "Bunting", tone=k.times(tone, 0.72))
        mid = (x0 + x1) / 2
        for flip in (1, -1):
            part.face([(x0, low[0], low[1]), (x0, low[0] - 0.20, low[1]), (mid, low[0] - 0.33, low[1]), (x1, low[0] - 0.20, low[1]), (x1, low[0], low[1])][::flip],
                      "Bunting", tone=k.times(tone, 0.95 if flip > 0 else 0.7), sheet=part.new_sheet())
    for x in (-4, 0, 4):
        part.beam((x, 5.9, FRONT_LINE + 0.1), (x, low[0] + 0.02, low[1] - 0.05), 0.05, 0.05, "White", 0.0)
    # The terrace on top
    part.box((left, right), (LEDGE, TERRACE), (REAR - 0.9, LIP), "White", 0.0, "xXyz")
    part.box((left, right), (TERRACE - 0.15, TERRACE + 0.03), (LIP - 0.1, LIP + 0.10), "Navy", 0.02, "xXz", along="x")
    n = 9
    for i in range(n):
        z0, z1 = k.lerp(LIP, REAR - 0.9, i / n), k.lerp(LIP, REAR - 0.9, (i + 1) / n)
        part.face([(left, LEDGE, z1), (right, LEDGE, z1), (right, LEDGE, z0), (left, LEDGE, z0)], "White", tone=k.vary(rng, 0.10, 0.015, 0.92))
    part.face([(left, TERRACE + 0.02, LIP), (right, TERRACE + 0.02, LIP), (right, TERRACE + 0.02, HOUSE), (left, TERRACE + 0.02, HOUSE)], "Wood", tone=1.25)
    part.box((left, right), (8.56, 8.64), (LIP - 0.18, LIP - 0.06), "Navy", 0.0, "xX")
    part.box((left, right), (7.78, 7.83), (LIP - 0.15, LIP - 0.09), "White", 0.0, "xX")
    rows_of(part, left, right, 7.83, 8.56, LIP - 0.12, 40, 0.042, "White")
    for x in (-4, 0, 4):
        part.box((x - 0.10, x + 0.10), (TERRACE, 8.74), (LIP - 0.22, LIP - 0.02), "White", 0.0, "y")
        with part.at((x, 8.74, LIP - 0.12)):
            part.lathe([(0.05, 0.0), (0.12, 0.10), (0.10, 0.20), (0.0, 0.26)], "Brass", 6, 80)
    for x, z, colours, turn in ((-4.4, -1.3, (NAVY, SNOW), 10), (0.2, -1.0, (CORAL, SNOW), 25), (4.2, -1.4, (NAVY, SNOW), 5), (-2.0, -4.3, (SUN, SNOW), 0), (2.4, -4.5, (NAVY, SNOW), 30)):
        parasol(part, x, z, TERRACE, colours, turn)
    # The upper house: tall windows with shutters under a roof of grey-blue shingles
    for i in range(12):
        panel(part, left + i, left + i + 1, TERRACE, EAVE, HOUSE, "White", k.vary(rng, 0.07, 0.01))
    for i in range(6):
        x = left + 2 * i + 1
        window(part, x, TERRACE + 0.12, 10.05, 0.46, HOUSE, "White", False, (1, 3), light=1.5, width=0.09, deep=0.08, sill=False)
        for s in (-1, 1):
            part.box((x + s * 0.74 - 0.17, x + s * 0.74 + 0.17), (TERRACE + 0.12, 10.05), (HOUSE, HOUSE + 0.05), "Navy", 0.0, "z")
    with part.at((0, 0, REAR - 0.4), (0, 180, 0)):
        for i in range(6):
            panel(part, left + 2 * i, left + 2 * i + 2, WALL, EAVE, 0.0, "White", k.vary(rng, 0.07, 0.01))
            window(part, left + 2 * i + 1, 8.3, 10.0, 0.42, 0.0, "White", False, (1, 2), light=1.4, width=0.09)
    front, ridge_z, back = -6.45, -9.4, -12.35
    ridge_y = EAVE + 2.45
    pitch = (ridge_y - EAVE) / (front - ridge_z)
    slope = math.hypot(ridge_y - EAVE, front - ridge_z)
    for z, turn in ((front, 0), (back, 180)):
        with part.at((0, EAVE, z), (lean(pitch), turn, 0)):
            courses(part, rng, slope, lambda v: left, lambda v: right, 7, 1.0, mat="Shingle")
        with part.at((0, 0, z), (0, turn, 0)):
            old.valance(part, left, right, EAVE - 0.16, 0.5, 0.20)
    part.face([(left, EAVE - 0.03, HOUSE), (right, EAVE - 0.03, HOUSE), (right, EAVE - 0.03, front), (left, EAVE - 0.03, front)], "White", tone=0.85)
    part.box((left, right), (ridge_y - 0.04, ridge_y + 0.10), (ridge_z - 0.10, ridge_z + 0.10), "White", 0.0, "xXy")
    # A dormer with a round-headed window
    base = EAVE + 0.42
    z = front - 0.42 / pitch + 0.10
    with part.at((0, 0, z)):
        part.face([(-0.95, base - 0.35, 0), (0.95, base - 0.35, 0), (0.95, base + 0.85, 0), (0, base + 1.75, 0), (-0.95, base + 0.85, 0)], "White")
        window(part, 0.0, base - 0.05, base + 1.15, 0.42, 0.0, "White", bars=(1, 1), light=1.5, width=0.08, steps=6)
        for s in (-1, 1):
            tri = [(s * 0.95, base - 0.35, 0), (s * 0.95, base + 0.85, 0), (s * 0.95, base + 0.85, -1.6)]
            part.face(tri[::-s], "White", tone=0.9)
            roof = [(s * 1.10, base + 0.74, 0.12), (0, base + 1.80, 0.12), (0, base + 1.80, -2.6), (s * 1.10, base + 0.74, -1.5)]
            part.face(roof[::-s], "Shingle", tone=0.95)
            part.beam((s * 1.10, base + 0.72, 0.10), (0, base + 1.78, 0.10), 0.05, 0.12, "White", 0.0, "a")


def alder_mid():
    rng = k.seeded("alder_mid")
    stand = Part("AlderMid")
    alder(stand, rng, False)
    finish("alder_mid", [stand], 8500, True)


def alder_end():
    """The end of the white stand, with an eight-sided tower under a bell-shaped roof."""
    rng = k.seeded("alder_end")
    stand = Part("AlderEnd")
    alder(stand, rng, True)
    with stand.at((HALF, 0, 0), (0, 90, 0)):
        for i in range(8):
            a, b = k.lerp(0, -REAR, i / 8), k.lerp(0, -REAR, (i + 1) / 8)
            panel(stand, a, b, 0.26, LEDGE, 0.0, "White", k.vary(rng, 0.07, 0.01))
        stand.box((0, -REAR), (0, 0.26), (-0.1, 0.07), "Limestone", 0.0, "xyz")
        for x in (7.6, 9.9):
            window(stand, x, 2.6, 5.4, 0.55, 0.0, "White", False, (1, 3), light=1.4, width=0.10)
        stand.face([(-REAR, DECK, -0.1), (0, DECK, -0.1), (0, LEDGE, -0.1), (-REAR, LEDGE, -0.1)], "White", tone=0.85)
        a, b, mid = -HOUSE, 11.6, 9.4                      # the gable of the upper house
        stand.face([(a, TERRACE, 0), (b, TERRACE, 0), (b, EAVE, 0), (mid, EAVE + 2.40, 0), (a, EAVE, 0)], "White", tone=0.97)
        window(stand, mid, 8.6, 10.4, 0.5, 0.0, "White", bars=(1, 2), light=1.4, width=0.10)
    cx, cz, wide = HALF + 2.95, -3.5, 2.85                 # the middle of the tower, and out to its sides
    side = wide * math.tan(math.radians(22.5))
    with stand.at((cx, 0, cz)):
        for i in range(8):
            with stand.at((0, 0, 0), (0, 45 * i, 0)):
                stand.box((-side - 0.03, side + 0.03), (0, 0.5), (wide - 0.3, wide + 0.08), "Limestone", 0.0, "xXyz")
                panel(stand, -side, side, 0.5, 9.1, wide, "White", k.vary(rng, 0.05, 0.01))
                if i in (4, 5, 6):                       # the sides that meet the stand
                    continue
                window(stand, 0.0, 1.9, 4.7, 0.60, wide, "White", False, (1, 3), light=1.4, width=0.11)
                window(stand, 0.0, 6.0, 8.5, 0.60, wide, "White", True, (1, 2), light=1.4, width=0.11)
                for s in (-1, 1):
                    stand.box((s * 0.86 - 0.12, s * 0.86 + 0.12), (1.9, 4.7), (wide, wide + 0.05), "Navy", 0.0, "z")
            with stand.at((0, 0, 0), (0, 45 * i, 0)):
                for y0, y1, grow in ((5.15, 5.45, 0.12), (9.0, 9.35, 0.55)):
                    w = (wide + grow) * math.tan(math.radians(22.5))
                    stand.box((-w, w), (y0, y1), (wide - 0.2, wide + grow), "White", 0.0, "xXz")
                w = (wide + 0.42) * math.tan(math.radians(22.5))
                stand.box((-w, w), (10.12, 10.20), (wide + 0.36, wide + 0.48), "Navy", 0.0, "xX")
                rows_of(stand, -w, w, 9.35, 10.12, wide + 0.42, 7, 0.042, "White")
                w = (wide - 0.1) * math.tan(math.radians(22.5))
                stand.box((-w - 0.02, w + 0.02), (11.35, 11.75), (wide - 0.25, wide - 0.05), "White", 0.0, "xXz")
                with stand.at((w, 11.33, wide - 0.15), scale=(-1, 1, 1)):
                    old.bracket(stand, 0.75, 0.75, 0.05, 3, False, mat="White")
                with stand.at((-w, 11.33, wide - 0.15)):
                    old.bracket(stand, 0.75, 0.75, 0.05, 3, False, mat="White")
                stand.box((-w - 0.09, -w + 0.09), (9.35, 11.4), (wide - 0.24, wide - 0.06), "White", 0.0, "yY")
        stand.lathe([(3.4, 9.36), (0.0, 9.36)], "Wood", 8, 30, (22.5, 382.5), 1.2)
        stand.lathe([(0.0, 11.40), (3.3, 11.40)], "White", 8, 30, (22.5, 382.5), 0.85)
        bell = [(3.62, 11.62), (3.50, 11.80), (2.72, 12.45), (1.92, 13.45), (1.25, 14.80), (0.68, 16.35), (0.26, 17.7), (0.0, 18.0)]
        for i in range(8):
            for (r0, y0), (r1, y1) in zip(bell, bell[1:]):
                a, b = 22.5 + 45 * i, 67.5 + 45 * i
                ring = [(r0, y0, a), (r0, y0, b), (r1, y1, b), (r1, y1, a)]
                pts = [(k.polar(r, t)[0], y, -k.polar(r, t)[1]) for r, y, t in ring]
                stand.face(pts if r1 > 0 else pts[:3], "Shingle", tone=k.vary(rng, 0.12, 0.02))
        finial(stand, (0, 17.85, 0), 0.8, 6)
    cloth = flag(stand, cx, cz, 18.5, 2.2)
    finish("alder_end", [stand, cloth], 11500, False)


# -------------------------------------------------------------------------------- Old Meridian: limestone and slate

GALLERY = 7.35                        # the floor of the upper gallery, and its rows
UPPER_ROWS, UPPER_FIRST, UPPER_RISE, UPPER_TREAD = 3, 0.55, 0.45, 0.90
BACK_Z = -4.2                         # the wall behind it
CORNICE = 11.20
FOOT, BRINK = 12.15, 15.60            # the mansard: its foot, and its upper edge
WINE = "#7E2230"


def baluster(part, x, y, z, tall):
    with part.at((x, y, z)):
        part.lathe([(0.075, 0.0), (0.10, 0.12 * tall), (0.115, 0.32 * tall), (0.05, 0.72 * tall), (0.085, tall)], "Limestone", 5, 100)


def meridian(part, rng, end, plain=False):
    """What every module of the great stand has. plain: only what shows on either side of the tower."""
    left, right = -HALF, HALF
    part.box((left, right), (0, 0.40), (-0.1, 0.10), "Limestone", 0.03, "xXyz", 0.94, along="x")
    bricks(part, rng, left, right, 0.40, DECK - 0.20, 0.0, "Limestone", 0.33, 1.0, 0.13)
    part.box((left, right), (DECK - 0.20, DECK), (-0.05, 0.18), "Limestone", 0.04, "xXz", along="x")
    part.face([(left, DECK, 0.1), (right, DECK, 0.1), (right, DECK, -WALK), (left, DECK, -WALK)], "Limestone", tone=0.88)
    for i in range(7):
        x = left + 2 * i
        a, b = (x if i == 0 else x - 0.17), (x if i == 6 else x + 0.17)
        hidden = ("x" if i == 0 else "") + ("X" if i == 6 else "")
        part.box((a, b), (0.40, DECK - 0.20), (0, 0.09), "Limestone", 0.0, hidden + "zyY", 1.03)
        part.box((a, b), (DECK, 2.58), (-0.12, 0.14), "Limestone", 0.0, hidden + "yY")
    part.box((left, right), (2.47, 2.63), (-0.15, 0.17), "Limestone", 0.03, "xX", along="x")
    part.box((left, right), (DECK, 1.68), (-0.10, 0.12), "Limestone", 0.0, "xXy")
    for i in range(6):
        for j in range(5):
            baluster(part, left + 2 * i + 0.17 + 1.66 * (j + 0.5) / 5, 1.68, 0.01, 0.79)
    for x in (-4, 0, 4):
        with part.at((x, 2.50, 0.17)):
            fan(part, 1.12)
    seating(part, rng, end, "Seat", "Limestone", "Limestone")
    # Lower columns and the gallery they carry
    for x, half in ((left, 1), (-2, 0), (2, 0), (right, 0 if end else -1)):
        column(part, x, FRONT_LINE, DECK, 6.90, half)
        column(part, x, -9.2, TOP, 6.90, half, 6, plain=True)
        for side in (1, -1):
            if half in (0, side) and not (end and x == right and side == 1):
                with part.at((x + side * 0.07, 6.90, FRONT_LINE), scale=(side, 1, 1)):
                    old.bracket(part, 1.20, 1.20)
    n = 8
    for i in range(n):
        z0, z1 = k.lerp(0.45, REAR - 0.5, i / n), k.lerp(0.45, REAR - 0.5, (i + 1) / n)
        part.face([(left, 6.90, z1), (right, 6.90, z1), (right, 6.90, z0), (left, 6.90, z0)], "Trim", tone=k.vary(rng, 0.10, 0.015, 0.94))
    part.box((left, right), (6.88, 7.28), (0.2, 0.50), "Limestone", 0.0, "xXz")
    part.box((left, right), (7.28, 7.46), (0.1, 0.64), "Limestone", 0.03, "xXz", along="x")
    for i in range(24):                                     # teeth under the edge
        x = left + (i + 0.5) / 2
        part.box((x - 0.10, x + 0.10), (7.12, 7.28), (0.50, 0.60), "Limestone", 0.0, "zY", 0.95)
    # The parapet of the gallery: wine-red panels with brass roundels
    part.box((left, right), (7.46, 8.30), (0.22, 0.42), "Limestone", 0.0, "xXy")
    part.box((left, right), (8.30, 8.42), (0.14, 0.50), "Limestone", 0.02, "xX", along="x")
    for i in range(6):
        x = left + 2 * i
        panel(part, x + 0.18, x + 1.82, 7.60, 8.18, 0.44, "Roof", 1.05)
        with part.at((x + 1, 7.89, 0.44), (90, 0, 0)):
            part.lathe([(0.20, 0.0), (0.17, 0.05), (0.0, 0.05)], "Brass", 10, 30)
    for i in range(UPPER_ROWS):
        y, z = GALLERY + UPPER_RISE * (i + 1), -(UPPER_FIRST + UPPER_TREAD * i)
        part.face([(left, y - UPPER_RISE, z), (right, y - UPPER_RISE, z), (right, y, z), (left, y, z)], "Limestone", tone=0.85)
        part.face([(left, y, z), (right, y, z), (right, y, z - UPPER_TREAD), (left, y, z - UPPER_TREAD)], "Wood", tone=0.95)
        part.box((left, right), (y + 0.42, y + 0.48), (z - 0.78, z - 0.40), "Seat", 0.0, "xX")
        part.box((left, right), (y + 0.62, y + 0.90), (z - 0.85, z - 0.81), "Seat", 0.0, "xXy")
    part.face([(left, GALLERY, 0.3), (right, GALLERY, 0.3), (right, GALLERY, -UPPER_FIRST), (left, GALLERY, -UPPER_FIRST)], "Wood", tone=0.9)
    # The club rooms behind it
    bricks(part, rng, left, right, 8.6, CORNICE, BACK_Z, "Limestone", 0.55, 1.6, 0.10)
    for i in range(6):
        window(part, left + 2 * i + 1, 8.75, 10.85, 0.58, BACK_Z, "Trim", bars=(1, 2), light=1.6, width=0.12, sill=False)
    for x, half in ((left, 1), (-2, 0), (2, 0), (right, 0 if end else -1)):
        column(part, x, 0.32, 8.42, CORNICE, half)
        for side in (1, -1):
            if half in (0, side) and not (end and x == right and side == 1):
                with part.at((x + side * 0.07, CORNICE, 0.32), scale=(side, 1, 1)):
                    old.bracket(part, 0.95, 0.95, ring=False)
    part.face([(left, CORNICE, BACK_Z), (right, CORNICE, BACK_Z), (right, CORNICE, 0.4), (left, CORNICE, 0.4)], "Trim", tone=0.95)
    part.box((left, right), (CORNICE, 11.80), (0.0, 0.55), "Limestone", 0.0, "xXz")
    part.box((left, right), (11.80, FOOT), (-0.2, 0.95), "Limestone", 0.05, "xXz", along="x")
    for i in range(24):
        x = left + (i + 0.5) / 2
        part.box((x - 0.10, x + 0.10), (11.58, 11.80), (0.55, 0.78), "Limestone", 0.0, "zY", 0.95)
    # The mansard with its dormers
    z0, z1 = 0.55, -1.45
    pitch = (BRINK - FOOT) / (z0 - z1)
    slope = math.hypot(BRINK - FOOT, z0 - z1)
    with part.at((0, FOOT, z0), (lean(pitch), 0, 0)):
        courses(part, rng, slope, lambda v: left, lambda v: right, 8, 0.85, mat="Slate")
    part.box((left, right), (BRINK - 0.04, BRINK + 0.16), (z1 - 0.14, z1 + 0.14), "Copper", 0.05, "xXy", along="x")
    old.cresting(part, left, right, BRINK + 0.14, z1)
    part.face([(left, BRINK, z1), (right, BRINK, z1), (right, BRINK + 0.5, -5.8), (left, BRINK + 0.5, -5.8)], "Sheet")
    part.face([(left, BRINK + 0.5, -5.8), (right, BRINK + 0.5, -5.8), (right, BRINK, -10.2), (left, BRINK, -10.2)], "Sheet", tone=0.95)
    with part.at((0, 0, REAR - 0.5), (0, 180, 0)):
        for i in range(6):
            bricks(part, rng, left + 2 * i, left + 2 * i + 2, WALL, FOOT, 0.0, "Limestone", 0.9, 1.0, 0.10)
            for y0, y1 in ((7.9, 9.4), (10.0, 11.4)):
                window(part, left + 2 * i + 1, y0, y1, 0.45, 0.0, bars=(1, 2), arched=False, width=0.10)
        with part.at((0, FOOT, 0.2), (lean(1.9), 0, 0)):
            courses(part, rng, slope, lambda v: left, lambda v: right, 6, 2.0, mat="Slate")
    if plain:
        return
    for x in (-3.0, 3.0):
        dormer(part, x, FOOT + 0.35, z0, pitch)
    with part.at((0, FOOT + 1.75, z0 - 1.35 / pitch), (90, 0, 0)):      # a round window between them
        part.lathe([(0.62, -0.6), (0.62, 0.0), (0.58, 0.10), (0.44, 0.08)], "Copper", 14, 30)
        part.lathe([(0.44, 0.0), (0.0, 0.0)], "Pane", 14, 30, tone=1.5)


def dormer(part, x, y, z, pitch, half=0.86, tall=2.15):
    """A round-headed window that stands out of the mansard under a copper hood."""
    front = z + 0.02
    with part.at((x, 0, 0)):
        outline = [(half, y)] + k.arc(0, y + tall - half, half, half, 0, 180, 8) + [(-half, y)]
        part.plate(outline, (front - 0.02, front), "Limestone", back=False, edge=False)
        window(part, 0.0, y + 0.28, y + tall - 0.30, half - 0.32, front, "Limestone", bars=(1, 2), light=1.6, width=0.12)
        hood_in, hood_out = opening(0, y + 0.02, y + tall, half, True), opening(0, y + 0.02, y + tall + 0.13, half + 0.13, True)
        part.ribbon(hood_in, hood_out, (front - 0.05, front + 0.16), "Copper", back=False, outside=False)
        line = [(px, py) for px, py in hood_out]
        for (ax, ay), (bx, by) in zip(line, line[1:]):
            da, db = (ay - FOOT) / pitch, (by - FOOT) / pitch           # how far back the slope is at this height
            pts = [(ax, ay, front + 0.16), (ax, ay, z - da - 0.1), (bx, by, z - db - 0.1), (bx, by, front + 0.16)]
            out = k.Vector(((ax + bx) / 2, (ay + by) / 2 - (y + tall - half), 0))
            part._facing(pts, "Copper" if min(ay, by) > y + tall - half - 0.05 else "Limestone", None, out, 0.98)
        part.box((-half - 0.12, half + 0.12), (y - 0.10, y + 0.02), (front - 0.3, front + 0.2), "Limestone", 0.0, "z")


def meridian_mid():
    rng = k.seeded("meridian_mid")
    stand = Part("MeridianMid")
    meridian(stand, rng, False)
    finish("meridian_mid", [stand], 9500, True)


def square_dome(part, rng, x0, x1, z0, z1, levels, mat, rows=2):
    """A roof of four curved slopes. levels: (share of the full width, height), from the eave to the top."""
    for half, out in around(part, x0, x1, z0, z1):
        for (f0, y0), (f1, y1) in zip(levels, levels[1:]):
            for r in range(rows):
                a, b = k.lerp(f0, f1, r / rows), k.lerp(f0, f1, (r + 1) / rows)
                ya, yb = k.lerp(y0, y1, r / rows), k.lerp(y0, y1, (r + 1) / rows)
                n = 5
                for i in range(n):
                    s0, s1 = -1 + 2 * i / n, -1 + 2 * (i + 1) / n
                    part.face([(half * a * s0, ya, out * a), (half * a * s1, ya, out * a), (half * b * s1, yb, out * b), (half * b * s0, yb, out * b)], mat, tone=k.vary(rng, 0.13, 0.02))


def meridian_end():
    """The end of the great stand: a pavilion of three storeys under a square dome."""
    rng = k.seeded("meridian_end")
    stand = Part("MeridianEnd")
    meridian(stand, rng, True)
    x0, x1, z0, z1 = HALF + 0.05, HALF + 6.05, -5.4, 0.9
    band(stand, x0, x1, z0, z1, 0.0, 0.9, 0.12, skip="y")
    for lo, hi in ((0.9, 6.9), (7.3, 11.8)):
        for half, out in around(stand, x0, x1, z0, z1):
            bricks(stand, rng, -half, half, lo, hi, out, "Limestone", 0.48, 1.25, 0.13)
            for s in (-1, 1):
                a, b = sorted((s * half, s * (half - 0.55)))
                stand.box((a, b), (lo, hi), (out, out + 0.09), "Limestone", 0.0, "zyY", 1.04)
    band(stand, x0, x1, z0, z1, 6.9, 7.3, 0.20)
    band(stand, x0, x1, z0, z1, 11.8, 12.3, 0.42)
    band(stand, x0, x1, z0, z1, 12.3, 12.65, 0.20)
    with stand.at((HALF, 0, 0), (0, 90, 0)):                # the side of the stand behind the pavilion
        bricks(stand, rng, -z0, -REAR + 0.5, 0.0, FOOT, 0.02, "Limestone", 0.6, 1.4, 0.12)
        for y0, y1 in ((2.4, 5.0), (8.4, 10.8)):
            window(stand, 8.6, y0, y1, 0.65, 0.02, bars=(1, 3), light=1.5)
        stand.face([(-REAR, DECK, -0.12), (0, DECK, -0.12), (0, 6.9, -0.12), (-REAR, 6.9, -0.12)], "Trim", tone=0.85)
        stand.face([(-BACK_Z, GALLERY, -0.12), (0.3, GALLERY, -0.12), (0.3, CORNICE, -0.12), (-BACK_Z, CORNICE, -0.12)], "Trim", tone=0.9)
        stand.face([(-0.55, FOOT, 0.02), (10.9, FOOT, 0.02), (10.2, BRINK, 0.02), (1.45, BRINK, 0.02)], "Slate", tone=0.95)
    for half, out in around(stand, x0, x1, z0, z1, "frb"):
        window(stand, 0.0, 1.2, 5.9, 1.10, out, bars=(2, 4), light=1.5, width=0.34, steps=10, sill=False)
        for x in (-1.35, 1.35):
            window(stand, x, 7.95, 10.95, 0.62, out, bars=(1, 3), light=1.6, width=0.18)
        with stand.at((0, 0, out)):
            with stand.at((0, 7.55, 0.20)):
                fan(stand, 1.0)
    square_dome(stand, rng, x0, x1, z0, z1, ((1.0, 12.65), (0.97, 13.9), (0.88, 15.4), (0.72, 16.9), (0.50, 18.1), (0.36, 18.5)), "Slate")
    for half, out in around(stand, x0, x1, z0, z1, "frb"):   # a copper-hooded window in each slope
        with stand.at((0, 13.35, out * 0.985), (90, 0, 0)):
            stand.lathe([(0.78, -1.2), (0.78, 0.05), (0.72, 0.17), (0.54, 0.12)], "Copper", 14, 30)
            stand.lathe([(0.54, 0.04), (0.0, 0.04)], "Pane", 14, 30, tone=1.6)
    cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
    band(stand, cx - 1.08, cx + 1.08, cz - 1.13, cz + 1.13, 18.45, 18.75, 0.10, "Copper")
    old.cresting(stand, cx - 1.1, cx + 1.1, 18.74, cz + 1.1, 0.55)
    old.cresting(stand, cx - 1.1, cx + 1.1, 18.74, cz - 1.1, 0.55)
    finial(stand, (cx, 18.7, cz), 1.1, 6)
    cloth = flag(stand, cx, cz, 19.6, 3.2, (2.6, 1.25))
    finish("meridian_end", [stand, cloth], 13000, False)


CLOCK_Y, CLOCK_R = 16.95, 1.80


def meridian_tower():
    """The clock tower. It takes the place of the middle module; what shows of the stand on either side stays. The game
    hangs the hands on the four faces, which are at the height CLOCK_Y."""
    rng = k.seeded("meridian_tower")
    stand = Part("MeridianTower")
    meridian(stand, rng, False, plain=True)
    x0, x1, z0, z1 = -3.7, 3.7, -5.8, 1.6
    band(stand, x0, x1, z0, z1, 0.0, 1.0, 0.18, skip="y")
    for lo, hi in ((1.0, 7.3), (7.8, 13.3)):
        for half, out in around(stand, x0, x1, z0, z1):
            bricks(stand, rng, -half, half, lo, hi, out, "Limestone", 0.50, 1.3, 0.13)
            for s in (-1, 1):
                a, b = sorted((s * half, s * (half - 0.75)))
                stand.box((a, b), (lo, hi), (out, out + 0.12), "Limestone", 0.0, "zyY", 1.04)
    band(stand, x0, x1, z0, z1, 7.3, 7.8, 0.26)
    band(stand, x0, x1, z0, z1, 13.3, 13.6, 0.22)
    band(stand, x0, x1, z0, z1, 13.6, 14.0, 0.50)
    for index, (half, out) in enumerate(around(stand, x0, x1, z0, z1)):
        if index == 0:                                      # the great door, with a swag over it
            window(stand, 0.0, 0.0, 6.2, 1.75, out, bars=(1, 0), pane="Black", width=0.55, deep=0.22, steps=14, sill=False, bar="Wood")
            for s in (-1, 1):
                stand.box((s * 0.88 - 0.82, s * 0.88 + 0.82), (0.05, 3.6), (out, out + 0.08), "Door", 0.0, "z")
                for y0, y1 in ((0.35, 1.6), (1.85, 3.35)):
                    stand.box((s * 0.88 - 0.55, s * 0.88 + 0.55), (y0, y1), (out + 0.08, out + 0.11), "Door", 0.0, "z", 1.25)
            with stand.at((0, 7.55, out + 0.27)):
                fan(stand, 1.5)
        for x in (-1.75, 0.0, 1.75):
            window(stand, x, 8.35, 11.95, 0.55, out, bars=(1, 4), light=1.6, width=0.18)
        stand.box((-2.9, 2.9), (12.40, 13.22), (out, out + 0.10), "Limestone", 0.0, "z", 1.06)          # the slab with the name
    c0, c1, d0, d1 = -3.15, 3.15, -5.25, 1.05               # the storey of the clock
    for half, out in around(stand, c0, c1, d0, d1):
        bricks(stand, rng, -half, half, 14.0, 19.7, out, "Limestone", 0.50, 1.3, 0.12)
        for s in (-1, 1):
            a, b = sorted((s * half, s * (half - 0.60)))
            stand.box((a, b), (14.0, 19.7), (out, out + 0.12), "Limestone", 0.0, "zyY", 1.04)
        with stand.at((0, CLOCK_Y, out), (90, 0, 0)):
            stand.lathe([(CLOCK_R + 0.42, 0.0), (CLOCK_R + 0.38, 0.20), (CLOCK_R + 0.12, 0.24)], "Limestone", 24, 30)
            stand.lathe([(CLOCK_R + 0.12, 0.22), (CLOCK_R, 0.16)], "Brass", 24, 30)
            stand.lathe([(CLOCK_R, 0.10), (0.0, 0.10)], "White", 24, 30, tone=1.05)
        for h in range(12):
            a = math.radians(30 * h)
            s, c = math.sin(a), math.cos(a)
            near, far = CLOCK_R * (0.70 if h % 3 == 0 else 0.78), CLOCK_R * 0.93
            wide = 0.085 if h % 3 == 0 else 0.05
            stand.face([(s * near - c * wide, CLOCK_Y + c * near + s * wide, out + 0.115), (s * near + c * wide, CLOCK_Y + c * near - s * wide, out + 0.115),
                        (s * far + c * wide, CLOCK_Y + c * far - s * wide, out + 0.115), (s * far - c * wide, CLOCK_Y + c * far + s * wide, out + 0.115)], "Black", tone=0.7)
    for x in (x0 + 0.1, x1 - 0.1):                          # urns on the corners below
        for z in (z0 + 0.1, z1 - 0.1):
            with stand.at((x, 14.0, z)):
                stand.lathe([(0.28, 0.0), (0.28, 0.3), (0.14, 0.42), (0.36, 0.85), (0.40, 1.05), (0.18, 1.25), (0.0, 1.65)], "Limestone", 8, 45)
    band(stand, c0, c1, d0, d1, 19.7, 20.0, 0.20)
    band(stand, c0, c1, d0, d1, 20.0, 20.4, 0.45)
    b0, b1, e0, e1 = -2.65, 2.65, -4.75, 0.55               # the belfry
    for half, out in around(stand, b0, b1, e0, e1):
        bricks(stand, rng, -half, half, 20.4, 24.3, out, "Limestone", 0.50, 1.3, 0.12)
        window(stand, 0.0, 20.9, 23.8, 1.15, out, bars=(0, 7), pane="Black", width=0.28, deep=0.16, steps=10, bar="Copper")
        for s in (-1, 1):
            a, b = sorted((s * half, s * (half - 0.50)))
            stand.box((a, b), (20.4, 24.3), (out, out + 0.12), "Limestone", 0.0, "zyY", 1.04)
    band(stand, b0, b1, e0, e1, 24.3, 24.85, 0.42)
    cz = (e0 + e1) / 2
    with stand.at((0, 0, cz)):
        stand.lathe([(2.62, 24.85), (2.66, 25.5), (2.48, 26.5), (2.05, 27.5), (1.40, 28.3), (0.80, 28.7), (0.80, 28.9)], "Copper", 16, 40)
        for i in range(8):                                  # ribs
            with stand.at((0, 0, 0), (0, 45 * i + 22.5, 0)):
                line = [(0, 24.85, 2.66), (0, 25.5, 2.70), (0, 26.5, 2.52), (0, 27.5, 2.09), (0, 28.3, 1.43)]
                stand.sweep(line, [(-0.06, -0.05), (0.06, -0.05), (0.06, 0.05), (-0.06, 0.05)], "Copper", up=(1, 0, 0), tone=0.86)
        stand.lathe([(0.62, 28.9), (0.62, 30.2), (0.86, 30.3), (0.80, 30.5), (0.45, 30.95), (0.10, 31.4), (0.0, 31.5)], "Copper", 8, 40)
        for i in range(8):
            with stand.at((0, 0, 0), (0, 45 * i, 0)):
                window(stand, 0.0, 29.05, 30.1, 0.13, 0.575, "Copper", bars=(0, 0), pane="Black", width=0.03, deep=0.04, steps=4, sill=False)
    cloth = flag(stand, 0.0, cz, 31.3, 3.6, (3.4, 1.7))
    finish("meridian_tower", [stand, cloth], 15000, False)


MODELS = {"cinder_mid": cinder_mid, "cinder_end": cinder_end, "alder_mid": alder_mid, "alder_end": alder_end,
          "meridian_mid": meridian_mid, "meridian_end": meridian_end, "meridian_tower": meridian_tower}

if __name__ == "__main__":
    k.run(MODELS)
