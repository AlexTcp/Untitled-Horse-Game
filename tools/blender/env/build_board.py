"""The board with the names of the leading trainers, which stands by the paddock of every track (Blender 4.0).

blender --background --factory-startup --python tools/blender/env/build_board.py [-- board board_plank ...]
Axes and shapes: see envkit.py. The board stands on y = 0 and faces +z; z = 0 is the painted face.

`board` is the stand: posts, a face with a curved head (node `Face`, on which the game paints), a frame, and under the
names a slate for the visitors (node `Slate`) with a ledge for the chalk. What hangs on it comes in pieces, with the hook
in the origin: `board_plank` for a name, `board_edge` for the brass round yours, `board_tile` for a number, and
`board_hook` for the wall. `paint_pots` stand where somebody is painting.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import envkit as k
from envkit import Part

# The face: half its width, its foot, where the head begins to rise, and the top of it. `NamesBoard.cs` knows them too.
HALF, FOOT, SHOULDER, CROWN = 1.17, 0.24, 2.47, 2.87
SLATE = (0.302, 0.640)                # foot and top of the slate
PLANK = (1.10, 0.156)                 # width and height of a name
TILE = (0.128, 0.142)                 # and of a number


def finish(name, parts, budget, reach=0.7, strength=0.9, floor=True):
    k.shade_by_occlusion(parts, strength, reach=reach, floor=floor)
    k.write(name, parts, budget)


def head(x, half=1.10):
    """Height of the upper edge: level at the shoulders, and between them an arch with a soft foot, wide enough for a line of letters."""
    return SHOULDER + (CROWN - SHOULDER) * max(0.0, 1.0 - (x / half) ** 2) ** 1.35


def outline(steps=28):
    """Round the face, anticlockwise from its lower left corner."""
    hill = [1.10 * math.cos(math.pi * i / steps) for i in range(steps + 1)]
    return [(-HALF, FOOT), (HALF, FOOT), (HALF, SHOULDER)] + [(x, head(x)) for x in hill] + [(-HALF, SHOULDER)]


def notched(w, h, r, steps=4):
    """A sign with hollow corners, hanging from y = 0, anticlockwise from its lower left corner."""
    x, points = w / 2, []
    for cx, cy, start in ((-x, -h, 90), (x, -h, 180), (x, 0.0, 270), (-x, 0.0, 360)):
        for i in range(steps + 1):
            a = math.radians(start - 90 * i / steps)
            points.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return points


def sign(part, w, h, r, depth, mat, bevel, edge):
    """A plate with a bevelled rim: front at z = depth."""
    outer = notched(w, h, r)
    inner = [(x * (1 - 2 * bevel / w), (y + h / 2) * (1 - 2 * bevel / h) - h / 2) for x, y in outer]
    part.plate(inner, (0.0, depth), mat, back=False, edge=False)
    n = len(outer)
    for i in range(n):
        j = (i + 1) % n
        (ax, ay), (bx, by), (cx, cy), (dx, dy) = outer[i], outer[j], inner[j], inner[i]
        part.face([(ax, ay, depth - bevel * 0.8), (bx, by, depth - bevel * 0.8), (cx, cy, depth), (dx, dy, depth)], edge)
    part.plate(outer, (0.0, depth - bevel * 0.8), edge, back=True, front=False)


def eye(part, x, r=0.0095, y=0.004, z=0.008):
    """The ring by which a piece hangs."""
    part.tube([(x + r * math.cos(a), y + r * math.sin(a), z) for a in (2 * math.pi * i / 10 for i in range(10))], 0.0021, "Brass", 5, closed=True, up=(0, 0, 1))


# ---------------------------------------------------------------------------------------------------------------- the board

def board():
    rng = k.seeded("board")
    stand, face, slate = Part("Stand"), Part("Face"), Part("Slate")
    rim = outline()
    face.plate(rim, (-0.03, 0.0), "Panel", back=False, edge=False)
    stand.plate(rim, (-0.05, -0.03), "Wood", back=True, front=False, edge=False, tone=0.8)
    # The frame, a bead of brass inside it, and a cap that keeps the rain off its head
    ring = [(x, y, 0.0) for x, y in rim]
    stand.sweep(ring, [(0.010, -0.05), (0.010, 0.020), (-0.004, 0.030), (-0.014, 0.030), (-0.024, 0.044), (-0.052, 0.044), (-0.062, 0.034), (-0.062, -0.05)], "Frame", up=(0, 0, 1), closed=True, crease=30.0)
    inside = [(x * (1 - 0.030 / HALF), k.lerp(y, 1.4, 0.022), 0.0) for x, y in rim]
    stand.sweep(inside, [(-0.005, 0.0005), (0.005, 0.0005), (0.0035, 0.0065), (-0.0035, 0.0065)], "Brass", up=(0, 0, 1), closed=True, crease=60.0)
    top = [(x, y + 0.066, -0.004) for x, y in rim[2:]]
    stand.sweep([(HALF + 0.070, SHOULDER + 0.066, -0.004)] + top[1:-1] + [(-HALF - 0.070, SHOULDER + 0.066, -0.004)], [(-0.070, 0.0), (0.066, 0.0), (0.072, 0.010), (0.060, 0.022), (-0.060, 0.022), (-0.070, 0.012)], "Trim", up=(0, 1, 0), ends="ab", crease=40.0)
    # Two posts on stones, with a ball on each
    for s in (-1, 1):
        x = s * (HALF + 0.062 + 0.058)
        stand.box((x - 0.056, x + 0.056), (0.10, SHOULDER + 0.17), (-0.068, 0.044), "Frame", 0.010, "y", along="y")
        stand.box((x - 0.085, x + 0.085), (0.0, 0.098), (-0.097, 0.073), "Limestone", 0.014, "y")
        stand.box((x - 0.078, x + 0.078), (SHOULDER + 0.172, SHOULDER + 0.200), (-0.090, 0.066), "Trim", 0.008, "")
        with stand.at((x, SHOULDER + 0.202, -0.012)):
            stand.lathe([(0.030, 0.0), (0.022, 0.014), (0.024, 0.026)], "Brass", 12, 30)
            stand.ball((0, 0.066, 0), 0.046, "Brass", 14, 9)
        for y in (0.62, 1.40, 2.18):   # bolts
            with stand.at((x, y, 0.044), (90, 0, 0)):
                stand.lathe([(0.013, 0.0), (0.011, 0.006), (0.0, 0.007)], "Brass", 8, 30)
    stand.box((-HALF - 0.062, HALF + 0.062), (0.085, FOOT - 0.064), (-0.045, 0.012), "Frame", 0.008, "xX")
    # The slate of the visitors, on battens, and its ledge
    a, b = SLATE
    slate.face([(-1.085, a, 0.014), (1.085, a, 0.014), (1.085, b, 0.014), (-1.085, b, 0.014)], "Black", tone=1.0)
    for lo, hi in ((b, b + 0.022), (a - 0.020, a)):
        stand.box((-1.107, 1.107), (lo, hi), (0.0005, 0.030), "Wood", 0.005, "z", 1.05)
    for s in (-1, 1):
        x0, x1 = sorted((s * 1.085, s * 1.107))
        stand.box((x0, x1), (a + 0.0005, b - 0.0005), (0.0005, 0.030), "Wood", 0.0, "zyY", 1.05, along="y")
    stand.box((-1.107, 1.107), (a - 0.040, a - 0.0205), (0.0005, 0.086), "Wood", 0.004, "z", 1.05)
    shelf = a - 0.0203
    for x, long, turn, mat in ((-0.62, 0.075, 8, "White"), (-0.52, 0.052, -20, "White"), (-0.44, 0.030, 40, "Petal"), (0.71, 0.066, 14, "White")):
        c, d = math.cos(math.radians(turn)) * long / 2, math.sin(math.radians(turn)) * long / 2
        stand.tube([(x - c, shelf + 0.0062, 0.058 + d), (x + c, shelf + 0.0062, 0.058 - d)], 0.006, mat, 7, ends="ab")
    with stand.at((0.86, shelf, 0.056), (0, 11, 0)):       # a felt to wipe it
        stand.box((-0.060, 0.060), (0.0, 0.020), (-0.020, 0.020), "Black", 0.003, "y", 1.4)
        stand.box((-0.062, 0.062), (0.0202, 0.036), (-0.022, 0.022), "Wood", 0.004, "y", 1.1)
    finish("board", [stand, face, slate], 5200)


# ------------------------------------------------------------------------------------------------------- what hangs on it

def board_plank():
    part = Part("Plank")
    sign(part, *PLANK, 0.017, 0.022, "Plate", 0.0045, "Plate")
    for s in (-1, 1):
        eye(part, s * 0.45)
    finish("board_plank", [part], 460, reach=0.2, strength=0.3, floor=False)


def board_edge():
    """A strip of brass round the name, and a horseshoe nail in each corner."""
    part = Part("Edge")
    w, h = PLANK
    ring = [(x, y, 0.022) for x, y in notched(w - 0.008, h - 0.008, 0.017)]
    part.sweep(ring, [(-0.006, -0.012), (0.006, -0.012), (0.0045, 0.0035), (-0.0045, 0.0035)], "Brass", up=(0, 0, 1), closed=True, crease=50.0)
    finish("board_edge", [part], 420, reach=0.2, strength=0.2, floor=False)


def board_tile():
    part = Part("Tile")
    sign(part, *TILE, 0.010, 0.010, "Plate", 0.0028, "Plate")
    eye(part, 0.0, y=0.002, z=0.005)
    finish("board_tile", [part], 260, reach=0.2, strength=0.3, floor=False)


def board_hook():
    part = Part("Hook")
    with part.at((0, 0.004, 0), (90, 0, 0)):
        part.lathe([(0.0085, 0.0), (0.0075, 0.0025), (0.0, 0.003)], "Brass", 8, 30)
    part.tube([(0, 0.004, 0.002), (0, 0.003, 0.014), (0, -0.004, 0.023), (0, -0.007, 0.031), (0, 0.001, 0.038), (0, 0.010, 0.038)], 0.0026, "Brass", 6, ends="b")
    finish("board_hook", [part], 110, reach=0.1, strength=0.2, floor=False)


def paint_pots():
    """Three tins with paint in them, a brush across one, and a rag."""
    rng = k.seeded("paint_pots")
    part = Part("PaintPots")
    for x, z, r, h, mat in ((0.0, 0.0, 0.070, 0.135, "Panel"), (0.165, 0.045, 0.058, 0.110, "Pad"), (0.075, 0.150, 0.050, 0.095, "Trim")):
        with part.at((x, 0, z), (0, rng.uniform(0, 90), 0)):
            part.lathe([(r, 0.0), (r, 0.008), (r * 0.97, 0.012), (r * 0.97, h * 0.30)], "Steel", 14, 25)
            part.lathe([(r * 0.975, h * 0.30), (r * 0.975, h * 0.80)], mat, 14, 25, tone=1.15)
            part.lathe([(r * 0.97, h * 0.80), (r * 0.97, h - 0.008), (r * 1.03, h - 0.004), (r * 1.03, h), (r * 0.90, h), (r * 0.90, h - 0.016)], "Steel", 14, 25)
            part.lathe([(r * 0.90, h - 0.0165), (0.0, h - 0.016)], mat, 14, 60, tone=1.5)
    part.beam((-0.075, 0.140, 0.035), (0.105, 0.146, -0.045), 0.012, 0.009, "Wood", 0.003, ends="ab", tone=1.2)
    part.beam((0.106, 0.1465, -0.0455), (0.150, 0.148, -0.065), 0.022, 0.010, "Panel", 0.0, ends="ab", tone=1.6)
    finish("paint_pots", [part], 1100, reach=0.3, strength=0.8)


k.run({"board": board, "board_plank": board_plank, "board_edge": board_edge, "board_tile": board_tile, "board_hook": board_hook, "paint_pots": paint_pots})
